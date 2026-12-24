using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using EFT;
using SPTushonka.Common.Http;
using UnityEngine;

namespace PMC.Life.Client;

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
        public bool ContactedPlayer;
        public bool NearExtract;
        public int PmcKills;
        public int ScavKills;
        public int UsecKills;
        public int BearKills;
        public long LootValue;
        public readonly HashSet<int> KilledPmcAccountIds = [];
    }

    private sealed class ActivityReport
    {
        public int ProtocolVersion { get; set; } = 1;
        public string RaidId { get; set; } = string.Empty;
        public string Map { get; set; } = string.Empty;
        public bool RaidEnded { get; set; }
        public int PlayerLevel { get; set; } = 1;
        public string PlayerSide { get; set; } = string.Empty;
        public List<BotActivityReport> Bots { get; set; } = [];
    }

    private sealed class BotActivityReport
    {
        public int AccountId { get; set; }
        public string RuntimeProfileId { get; set; } = string.Empty;
        public int ActiveSeconds { get; set; }
        public int ExperienceGained { get; set; }
        public bool Finished { get; set; }
        public bool Died { get; set; }
        public bool Extracted { get; set; }
        public int PmcKills { get; set; }
        public int ScavKills { get; set; }
        public int UsecKills { get; set; }
        public int BearKills { get; set; }
        public bool KilledByPlayer { get; set; }
        public bool KilledPlayer { get; set; }
        public bool ContactedPlayer { get; set; }
        public bool NearExtract { get; set; }
        public long LootValue { get; set; }
        public List<int> KilledPmcAccountIds { get; set; } = [];
    }

    private const int MinimumAccountId = 1_500_000_000;
    private const int MaximumAccountId = 2_000_000_000;
    private static readonly Dictionary<string, Observation> Bots = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Deaths = new(StringComparer.Ordinal);
    private static string _raidId = string.Empty;
    private static string _map = string.Empty;
    private static int _playerLevel = 1;
    private static string _playerSide = string.Empty;
    private static bool _observing;
    private const float NemesisContactRadius = 60f;
    private const float NemesisCloseContactRadius = 22f;
    private const float NemesisContactViewAngle = 65f;
    private static float _nextUpload;
    private static float _nextContactCheck;
    private static GameWorld? _world;
    private static Task _pending = Task.CompletedTask;

    internal static void Start(GameWorld world, string raidId)
    {
        End();
        Bots.Clear();
        Deaths.Clear();
        _raidId = raidId;
        _map = world.LocationId ?? string.Empty;
        _playerLevel = ReadPlayerLevel(world.MainPlayer);
        _playerSide = ReadPlayerSide(world.MainPlayer);
        _world = world;
        _observing = true;
        _nextUpload = Time.realtimeSinceStartup + 45;
        _nextContactCheck = Time.realtimeSinceStartup;
        foreach (IPlayer player in world.RegisteredPlayers) Register(player);
        UpdatePlayerContacts();
        Plugin.Trace($"Raid observer started on {_map}; initial PMC count: {Bots.Count}.");
    }

    internal static void PlayerRegistered(IPlayer player)
    {
        if (_observing) Register(player);
    }

    internal static void PlayerUnregistered(IPlayer player)
    {
        if (_observing && Bots.TryGetValue(player.ProfileId, out Observation? bot))
        {
            CheckDead(bot);
            bot.Extracted |= HasSuccessfulExit(bot.Player);
            bot.Stopped ??= Time.realtimeSinceStartup;
        }
    }

    internal static void WorldDisposed() => End();

    private static void Register(IPlayer player)
    {
        try
        {
            if (!_observing
                || player is not Player bot
                || !bot.IsAI
                || bot.Profile.Side is not (EPlayerSide.Bear or EPlayerSide.Usec)
                || Bots.ContainsKey(bot.ProfileId)
                || bot.HealthController?.IsAlive != true
                || !int.TryParse(bot.Profile.AccountId, out int accountId)
                || accountId is < MinimumAccountId or >= MaximumAccountId
                || Bots.Count >= 256)
                return;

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

    internal static void PlayerKilled(Player victim, IPlayer aggressor)
    {
        if (!_observing || aggressor is null || ReferenceEquals(aggressor, victim) || !Deaths.Add(victim.ProfileId))
            return;

        if (Bots.TryGetValue(victim.ProfileId, out Observation? dead))
        {
            dead.ContactedPlayer = true;
            dead.Died = true;
            dead.Stopped ??= Time.realtimeSinceStartup;
            if (aggressor is Player { IsYourPlayer: true }) dead.KilledByPlayer = true;
        }

        if (aggressor is Player killer && Bots.TryGetValue(killer.ProfileId, out Observation? killerBot))
        {
            killerBot.ContactedPlayer = true;
            if (victim.IsYourPlayer) killerBot.KilledPlayer = true;
            else if (victim.Profile.Side == EPlayerSide.Savage) killerBot.ScavKills++;
            else if (victim.Profile.Side is EPlayerSide.Bear or EPlayerSide.Usec)
            {
                killerBot.PmcKills++;
                if (victim.Profile.Side == EPlayerSide.Usec) killerBot.UsecKills++;
                else killerBot.BearKills++;

                if (int.TryParse(victim.Profile.AccountId, out int victimAccountId)
                    && victimAccountId is >= MinimumAccountId and < MaximumAccountId)
                    killerBot.KilledPmcAccountIds.Add(victimAccountId);
            }
        }

        if (victim.IsYourPlayer) End();
    }

    private static void UpdatePlayerContacts()
    {
        try
        {
            if (_world?.MainPlayer is not Player mainPlayer
                || mainPlayer.HealthController?.IsAlive != true)
                return;

            Vector3 playerPosition = mainPlayer.transform.position;
            foreach (Observation observation in Bots.Values)
            {
                if (observation.ContactedPlayer
                    || observation.Player is not Player bot
                    || bot.HealthController?.IsAlive != true)
                    continue;

                try
                {
                    Vector3 direction = bot.transform.position - playerPosition;
                    float distanceSquared = direction.sqrMagnitude;
                    if (distanceSquared <= NemesisCloseContactRadius * NemesisCloseContactRadius
                        || (distanceSquared <= NemesisContactRadius * NemesisContactRadius
                            && Vector3.Angle(mainPlayer.transform.forward, direction) <= NemesisContactViewAngle))
                    {
                        observation.ContactedPlayer = true;
                        Plugin.Trace($"Player contact registered with PMC {observation.RuntimeProfileId}.");
                    }
                }
                catch
                {
                    // A bot can be disposed while the world is unloading.
                }
            }
        }
        catch
        {
            // Contact checks are best-effort; the raid observer must never interrupt a raid.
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
        catch { /* The player object may already be disposed during world teardown. */ }
    }

    private static bool HasSuccessfulExit(Player? player)
    {
        if (player?.Profile?.Info is not object info) return false;
        try
        {
            PropertyInfo? property = info.GetType().GetProperty("ExitStatus");
            string? status = property?.GetValue(info)?.ToString();
            return status is "Survived" or "Runner";
        }
        catch { return false; }
    }

    internal static void Tick()
    {
        if (!_observing) return;
        if (_world is not null)
        {
            _playerLevel = ReadPlayerLevel(_world.MainPlayer);
            _playerSide = ReadPlayerSide(_world.MainPlayer);
        }

        if (Time.realtimeSinceStartup >= _nextContactCheck)
        {
            _nextContactCheck = Time.realtimeSinceStartup + 1f;
            UpdatePlayerContacts();
        }

        if (Time.realtimeSinceStartup < _nextUpload || !_pending.IsCompleted) return;
        _nextUpload = Time.realtimeSinceStartup + 45;
        if (_world is not null)
        {
            foreach (IPlayer player in _world.RegisteredPlayers) Register(player);
        }
        Flush(raidEnded: false);
    }

    internal static void End()
    {
        if (!_observing) return;
        UpdatePlayerContacts();
        if (_world is not null)
        {
            _playerLevel = ReadPlayerLevel(_world.MainPlayer);
            _playerSide = ReadPlayerSide(_world.MainPlayer);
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
        if (Bots.Count == 0 || string.IsNullOrWhiteSpace(_raidId)) return;

        var report = new ActivityReport
        {
            RaidId = _raidId,
            Map = _map,
            RaidEnded = raidEnded,
            PlayerLevel = _playerLevel,
            PlayerSide = _playerSide,
            Bots = Bots.Values.Select(bot =>
            {
                CheckDead(bot);
                int activeSeconds = Math.Clamp((int)((bot.Stopped ?? Time.realtimeSinceStartup) - bot.Started), 0, 21_600);
                return new BotActivityReport
                {
                    AccountId = bot.AccountId,
                    RuntimeProfileId = bot.RuntimeProfileId,
                    ActiveSeconds = activeSeconds,
                    ExperienceGained = 0,
                    Finished = bot.Stopped.HasValue,
                    Died = bot.Died,
                    Extracted = bot.Extracted,
                    PmcKills = bot.PmcKills,
                    ScavKills = bot.ScavKills,
                    UsecKills = bot.UsecKills,
                    BearKills = bot.BearKills,
                    KilledByPlayer = bot.KilledByPlayer,
                    KilledPlayer = bot.KilledPlayer,
                    ContactedPlayer = bot.ContactedPlayer,
                    NearExtract = bot.NearExtract,
                    LootValue = bot.LootValue,
                    KilledPmcAccountIds = bot.KilledPmcAccountIds.ToList(),
                };
            }).ToList(),
        };

        _pending = SendAfter(_pending, JsonSerializer.Serialize(report));
    }

    private static async Task SendAfter(Task previous, string payload)
    {
        try { await previous.ConfigureAwait(false); }
        catch { /* Still attempt the newer cumulative snapshot. */ }

        try
        {
            string responseJson = await RequestHandler.PostJsonAsync("/pmclife/activity", payload);
            using JsonDocument response = JsonDocument.Parse(responseJson);
            JsonElement root = response.RootElement;
            bool accepted = root.TryGetProperty("Accepted", out JsonElement acceptedValue)
                && acceptedValue.ValueKind == JsonValueKind.True;
            int protocol = root.TryGetProperty("ProtocolVersion", out JsonElement protocolValue)
                && protocolValue.TryGetInt32(out int parsedProtocol) ? parsedProtocol : 0;

            if (protocol != 1 || !accepted)
            {
                Plugin.Report("SPT server rejected a PMC Life activity report: " + responseJson);
                return;
            }

            Plugin.Trace($"Activity report accepted: {ReadInt(root, "AcceptedBots")} PMC(s), "
                + $"{ReadInt(root, "OutcomesApplied")} final outcome(s), "
                + $"{ReadInt(root, "RelationshipsApplied")} relationship event(s).");
        }
        catch (Exception ex)
        {
            Plugin.Report("PMC Life activity upload failed; a later cumulative report will retry: " + ex.Message);
        }
    }

    private static int ReadPlayerLevel(Player? player)
    {
        try
        {
            object? info = player?.Profile?.Info;
            PropertyInfo? property = info?.GetType().GetProperty("Level");
            object? value = property?.GetValue(info);
            return value is null ? _playerLevel : Math.Clamp(Convert.ToInt32(value), 1, 79);
        }
        catch
        {
            return _playerLevel;
        }
    }

    private static string ReadPlayerSide(Player? player)
    {
        try
        {
            string? side = player?.Profile?.Side.ToString();
            return side is "Bear" or "Usec" ? side : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static int ReadInt(JsonElement root, string propertyName) =>
        root.TryGetProperty(propertyName, out JsonElement value) && value.TryGetInt32(out int result) ? result : 0;
}
