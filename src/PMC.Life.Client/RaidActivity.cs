using System.Reflection;
using EFT;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SPT.Common.Http;
using UnityEngine;

namespace PMC.Life.Client;

/// <summary>
/// Observes PMC bot spawns, deaths and bot-to-bot kills. Reports cumulative snapshots to the
/// server; server-side encounter/session validation and event IDs make retries idempotent.
/// </summary>
internal static class RaidActivity
{
    private sealed class Observation
    {
        public int AccountId;
        public string RuntimeProfileId = string.Empty;
        public Player? Player;
        public float Started;
        public float? Stopped;
        public bool Died;
        public bool Extracted;
        public bool KilledByPlayer;
        public bool KilledPlayer;
        public bool NearExtract;
        public int PmcKills;
        public int ScavKills;
        public int UsecKills;
        public int BearKills;
        public long LootValue;
        public readonly HashSet<int> KilledPmcAccountIds = [];
    }

    private const int MinimumAccountId = 1_500_000_000;
    private const int MaximumAccountId = 2_000_000_000;
    private static readonly Dictionary<string, Observation> Bots = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Deaths = new(StringComparer.Ordinal);
    private static string _raidId = string.Empty;
    private static string _map = string.Empty;
    private static bool _observing;
    private static float _nextUpload;
    private static GameWorld? _world;
    private static Task _pending = Task.CompletedTask;

    internal static void Start(GameWorld world, string raidId)
    {
        End();
        Bots.Clear();
        Deaths.Clear();
        _raidId = raidId;
        _map = world.LocationId ?? string.Empty;
        _world = world;
        _observing = true;
        _nextUpload = Time.realtimeSinceStartup + 45;

        foreach (IPlayer player in world.RegisteredPlayers)
        {
            Register(player);
        }

        Plugin.Trace($"Raid observer started on {_map}; initial PMC count: {Bots.Count}.");
    }

    internal static void PlayerRegistered(IPlayer __0)
    {
        if (_observing)
        {
            Register(__0);
        }
    }

    internal static void PlayerUnregistered(IPlayer __0)
    {
        if (_observing && Bots.TryGetValue(__0.ProfileId, out Observation? bot))
        {
            CheckDead(bot);
            bot.Extracted |= HasSuccessfulExit(bot.Player);
            bot.Stopped ??= Time.realtimeSinceStartup;
        }
    }

    internal static void WorldDisposed()
    {
        End();
    }

    private static void Register(IPlayer player)
    {
        try
        {
            if (
                !_observing
                || player is not Player bot
                || !bot.IsAI
                || bot.Profile.Side is not (EPlayerSide.Bear or EPlayerSide.Usec)
                || Bots.ContainsKey(bot.ProfileId)
                || bot.HealthController?.IsAlive != true
                || !int.TryParse(bot.Profile.AccountId, out int accountId)
                || accountId is < MinimumAccountId or >= MaximumAccountId
                || Bots.Count >= 256
            )
            {
                return;
            }

            Bots.Add(bot.ProfileId, new Observation
            {
                AccountId = accountId,
                RuntimeProfileId = bot.ProfileId,
                Player = bot,
                Started = Time.realtimeSinceStartup,
            });
        }
        catch (Exception ex)
        {
            Plugin.Report("Could not register a PMC encounter: " + ex.Message);
        }
    }

    internal static void PlayerKilled(Player victim, IPlayer aggressor, bool alreadyFound)
    {
        if (
            !_observing
            || alreadyFound
            || ReferenceEquals(aggressor, victim)
            || !Deaths.Add(victim.ProfileId)
        )
        {
            return;
        }

        if (Bots.TryGetValue(victim.ProfileId, out Observation? dead))
        {
            dead.Died = true;
            dead.Stopped ??= Time.realtimeSinceStartup;
            if (aggressor is Player { IsYourPlayer: true })
            {
                dead.KilledByPlayer = true;
            }
        }

        if (aggressor is Player killer && Bots.TryGetValue(killer.ProfileId, out Observation? killerBot))
        {
            if (victim.IsYourPlayer)
            {
                killerBot.KilledPlayer = true;
            }
            else if (victim.Profile.Side == EPlayerSide.Savage)
            {
                killerBot.ScavKills++;
            }
            else if (victim.Profile.Side is EPlayerSide.Bear or EPlayerSide.Usec)
            {
                killerBot.PmcKills++;
                if (victim.Profile.Side == EPlayerSide.Usec)
                {
                    killerBot.UsecKills++;
                }
                else
                {
                    killerBot.BearKills++;
                }

                if (int.TryParse(victim.Profile.AccountId, out int victimAccountId)
                    && victimAccountId is >= MinimumAccountId and < MaximumAccountId)
                {
                    killerBot.KilledPmcAccountIds.Add(victimAccountId);
                }
            }
        }

        if (victim.IsYourPlayer)
        {
            End();
        }
    }

    private static void CheckDead(Observation bot)
    {
        try
        {
            if (!bot.Died && bot.Player?.HealthController is { IsAlive: false })
            {
                bot.Died = true;
                bot.Stopped ??= Time.realtimeSinceStartup;
            }
        }
        catch
        {
            // The player object may already be disposed during world teardown.
        }
    }

    private static bool HasSuccessfulExit(Player? player)
    {
        if (player?.Profile?.Info is not object info)
        {
            return false;
        }

        try
        {
            PropertyInfo? property = info.GetType().GetProperty("ExitStatus");
            string? status = property?.GetValue(info)?.ToString();
            return status is "Survived" or "Runner";
        }
        catch
        {
            return false;
        }
    }

    internal static void Tick()
    {
        if (!_observing || Time.realtimeSinceStartup < _nextUpload || !_pending.IsCompleted)
        {
            return;
        }

        _nextUpload = Time.realtimeSinceStartup + 45;
        if (_world is not null)
        {
            foreach (IPlayer player in _world.RegisteredPlayers)
            {
                Register(player);
            }
        }

        Flush(raidEnded: false);
    }

    internal static void End()
    {
        if (!_observing)
        {
            return;
        }

        _observing = false;
        _world = null;
        foreach (Observation bot in Bots.Values)
        {
            CheckDead(bot);
            bot.Extracted |= HasSuccessfulExit(bot.Player);
            bot.Stopped ??= Time.realtimeSinceStartup;
        }

        Flush(raidEnded: true);
        Plugin.Trace($"Raid observer ended. Tracked PMC encounters: {Bots.Count}.");
    }

    private static void Flush(bool raidEnded)
    {
        if (Bots.Count == 0 || string.IsNullOrWhiteSpace(_raidId))
        {
            return;
        }

        var entries = new JArray();
        foreach (Observation bot in Bots.Values)
        {
            CheckDead(bot);
            int activeSeconds = Math.Clamp(
                (int)((bot.Stopped ?? Time.realtimeSinceStartup) - bot.Started),
                0,
                21_600
            );

            entries.Add(new JObject
            {
                ["AccountId"] = bot.AccountId,
                ["RuntimeProfileId"] = bot.RuntimeProfileId,
                ["ActiveSeconds"] = activeSeconds,
                ["ExperienceGained"] = 0,
                ["Finished"] = bot.Stopped.HasValue,
                ["Died"] = bot.Died,
                ["Extracted"] = bot.Extracted,
                ["PmcKills"] = bot.PmcKills,
                ["ScavKills"] = bot.ScavKills,
                ["UsecKills"] = bot.UsecKills,
                ["BearKills"] = bot.BearKills,
                ["KilledByPlayer"] = bot.KilledByPlayer,
                ["KilledPlayer"] = bot.KilledPlayer,
                ["NearExtract"] = bot.NearExtract,
                ["LootValue"] = bot.LootValue,
                ["KilledPmcAccountIds"] = new JArray(bot.KilledPmcAccountIds),
            });
        }

        string payload = new JObject
        {
            ["ProtocolVersion"] = 1,
            ["RaidId"] = _raidId,
            ["Map"] = _map,
            ["RaidEnded"] = raidEnded,
            ["Bots"] = entries,
        }.ToString(Formatting.None);

        _pending = SendAfter(_pending, payload);
    }

    private static async Task SendAfter(Task previous, string payload)
    {
        await previous;
        try
        {
            string responseJson = await RequestHandler.PostJsonAsync("/pmclife/activity", payload);
            JObject response = JObject.Parse(responseJson);
            if (response.Value<int>("ProtocolVersion") != 1 || response.Value<bool?>("Accepted") != true)
            {
                Plugin.Report("SPT server rejected a PMC Life activity report: " + responseJson);
                return;
            }

            Plugin.Trace(
                $"Activity report accepted: {response.Value<int>("AcceptedBots")} PMC(s), " +
                $"{response.Value<int>("OutcomesApplied")} final outcome(s), " +
                $"{response.Value<int>("RelationshipsApplied")} relationship event(s)."
            );
        }
        catch (Exception ex)
        {
            Plugin.Report("PMC Life activity upload failed; a later cumulative report will retry: " + ex.Message);
        }
    }
}
