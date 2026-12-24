using System.Security.Cryptography;
using System.Text;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Owns player-specific persistent Nemesis selection and encounter history.
/// It only selects an existing PMC identity for a generated bot; it never changes SAIN behaviour.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class NemesisService
{
    private const int MaximumHistoryEntries = 50;
    private const int MaximumEventLedgerEntries = 50_000;
    private readonly PopulationRepository _repository;

    public NemesisService(PopulationRepository repository)
    {
        _repository = repository;
    }

    public bool RecordPlayerProgress(string playerProfileId, int playerLevel, string playerSide)
    {
        if (!MongoId.IsValidMongoId(playerProfileId) || playerLevel is < 1 or > 79)
            return false;

        lock (_repository.SyncRoot)
        {
            var worlds = _repository.State.PlayerWorlds;
            if (!worlds.TryGetValue(playerProfileId, out var world))
            {
                world = new PmcPlayerWorldState { PlayerProfileId = playerProfileId };
                worlds.Add(playerProfileId, world);
            }

            bool levelChanged = playerLevel > world.PlayerLevel;
            bool validSide = playerSide.Equals("Usec", StringComparison.OrdinalIgnoreCase)
                || playerSide.Equals("Bear", StringComparison.OrdinalIgnoreCase);
            bool sideChanged = validSide && !world.PlayerSide.Equals(playerSide, StringComparison.OrdinalIgnoreCase);
            if (!levelChanged && !sideChanged) return false;

            if (levelChanged)
            {
                world.PlayerLevel = playerLevel;
                world.PlayerHeat = Math.Max(world.PlayerHeat, NemesisRules.CalculatePlayerHeat(playerLevel));
            }
            if (validSide) world.PlayerSide = playerSide;
            world.UpdatedUtc = DateTimeOffset.UtcNow;
            return true;
        }
    }

    /// <summary>
    /// Called after SPT has generated a PMC. At most one spawn roll is made per cooldown window.
    /// On success the generated bot receives the existing persistent Nemesis career identity.
    /// </summary>
    public string? TryGetSpawnCareerId(
        string playerProfileId,
        string side,
        DateTimeOffset now,
        out bool stateChanged
    )
    {
        stateChanged = false;
        if (!MongoId.IsValidMongoId(playerProfileId)
            || !(side.Equals("Usec", StringComparison.OrdinalIgnoreCase)
                || side.Equals("Bear", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (!state.PlayerWorlds.TryGetValue(playerProfileId, out var world)
                || world.PlayerLevel < 10
                || (!string.IsNullOrWhiteSpace(world.PlayerSide)
                    && world.PlayerSide.Equals(side, StringComparison.OrdinalIgnoreCase))
                || now < world.NemesisCooldownUntilUtc
                || now < world.NextSpawnCheckUtc)
            {
                return null;
            }

            PmcCareer? currentNemesis = null;
            if (!string.IsNullOrWhiteSpace(world.NemesisCareerId))
            {
                if (!state.Careers.TryGetValue(world.NemesisCareerId, out currentNemesis) || currentNemesis.Retired)
                {
                    world.NemesisCareerId = string.Empty;
                    world.NemesisSide = string.Empty;
                    world.CurrentNemesisRevealed = false;
                    stateChanged = true;
                    return null;
                }

                if (!currentNemesis.Side.Equals(side, StringComparison.OrdinalIgnoreCase))
                    return null;
            }

            world.SpawnChecks++;
            world.LastSpawnCheckUtc = now;
            double chance = NemesisRules.CalculateSpawnChance(world.PlayerLevel, world.PlayerHeat);
            bool selected = StableRoll($"{playerProfileId}:nemesis-spawn:{world.SpawnChecks}") < chance;
            world.NextSpawnCheckUtc = now.Add(selected ? TimeSpan.FromHours(2) : TimeSpan.FromMinutes(15));
            stateChanged = true;
            if (!selected) return null;

            if (currentNemesis is null)
            {
                var reservedCareerIds = state.PlayerWorlds.Values
                    .Where(other => other.PlayerProfileId != playerProfileId)
                    .Select(other => other.NemesisCareerId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .ToHashSet(StringComparer.Ordinal);

                var candidates = state.Careers.Values
                    .Where(career => !career.Retired
                        && career.Side.Equals(side, StringComparison.OrdinalIgnoreCase)
                        && !reservedCareerIds.Contains(career.Id))
                    .OrderBy(career => StableRoll($"{playerProfileId}:nemesis-candidate:{world.SpawnChecks}:{career.Id}"))
                    .ToList();

                if (candidates.Count == 0) return null;

                currentNemesis = candidates[0];
                NemesisRules.AssignCurrentRival(world, currentNemesis.Id, currentNemesis.Side, now);
            }

            world.NemesisSpawnCount++;
            world.LastNemesisSpawnUtc = now;
            world.UpdatedUtc = now;
            return currentNemesis.Id;
        }
    }

    public bool IsCurrentNemesis(string playerProfileId, string careerId)
    {
        lock (_repository.SyncRoot)
        {
            return _repository.State.PlayerWorlds.TryGetValue(playerProfileId, out var world)
                && world.NemesisCareerId == careerId;
        }
    }

    /// <summary>
    /// Records a contact reported by the client proximity/combat observer. Merely sharing a raid
    /// is not sufficient to reveal the rival.
    /// </summary>
    public bool RecordContact(
        string playerProfileId,
        string raidId,
        string careerId,
        string nickname,
        DateTimeOffset occurredUtc
    )
    {
        if (!MongoId.IsValidMongoId(playerProfileId)
            || !Guid.TryParseExact(raidId, "N", out _)
            || string.IsNullOrWhiteSpace(careerId))
            return false;

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (!state.PlayerWorlds.TryGetValue(playerProfileId, out var world)
                || world.NemesisCareerId != careerId
                || !state.Careers.TryGetValue(careerId, out var career))
                return false;

            return RecordContactLocked(state, world, career, raidId, occurredUtc);
        }
    }

    public bool RecordEncounter(
        string playerProfileId,
        string raidId,
        string careerId,
        string nickname,
        string outcome,
        bool contactedPlayer,
        bool killedByPlayer,
        bool killedPlayer,
        DateTimeOffset occurredUtc
    )
    {
        if (!MongoId.IsValidMongoId(playerProfileId)
            || !Guid.TryParseExact(raidId, "N", out _)
            || string.IsNullOrWhiteSpace(careerId))
        {
            return false;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (!state.PlayerWorlds.TryGetValue(playerProfileId, out var world)
                || world.NemesisCareerId != careerId
                || state.EventLedger.ContainsKey($"{raidId}:nemesis:{careerId}"))
            {
                return false;
            }

            if (!state.Careers.TryGetValue(careerId, out var career))
                return false;

            if (NemesisRules.ShouldRevealOnContact(contactedPlayer, killedByPlayer, killedPlayer))
                RecordContactLocked(state, world, career, raidId, occurredUtc);
            if (killedPlayer)
            {
                world.NemesisKillsOfPlayer++;
                world.PlayerHeat = Math.Clamp(world.PlayerHeat + 5, 0, 100);
            }

            bool died = outcome == "Died" || killedByPlayer;
            string eventName = "Encounter";
            if (died)
            {
                career.Retired = true;
                world.LastNemesisCareerId = career.Id;
                world.LastNemesisNickname = career.Nickname;
                world.LastNemesisRevealed = NemesisRules.IsCurrentRivalRevealed(world);
                world.NemesisDefeatedByPlayer = killedByPlayer;
                world.LastNemesisOutcome = killedByPlayer ? "Defeated by player" : "Killed during raid";
                world.NemesisCareerId = string.Empty;
                world.NemesisSide = string.Empty;
                world.CurrentNemesisRevealed = false;
                world.NemesisCooldownUntilUtc = occurredUtc.AddDays(killedByPlayer ? 3 : 7);
                world.NemesisDeathsByPlayer += killedByPlayer ? 1 : 0;
                world.PlayerHeat = Math.Clamp(world.PlayerHeat + (killedByPlayer ? 10 : 3), 0, 100);
                eventName = killedByPlayer ? "Defeated" : "Lost";
            }
            else
            {
                world.LastNemesisOutcome = killedPlayer ? "Killed player" : outcome;
            }

            AddHistory(world, new PmcNemesisHistoryEntry
            {
                CareerId = career.Id,
                Nickname = nickname,
                RaidId = raidId,
                Event = eventName,
                Outcome = outcome,
                KilledPlayer = killedPlayer,
                KilledByPlayer = killedByPlayer,
                OccurredUtc = occurredUtc,
            });

            string eventId = $"{raidId}:nemesis:{careerId}";
            state.EventLedger[eventId] = new PmcRaidEvent
            {
                EventId = eventId,
                RaidId = raidId,
                EventType = "NemesisEncounter",
                CareerId = career.Id,
                OccurredUtc = occurredUtc,
                Outcome = outcome,
            };

            TrimEventLedger(state.EventLedger);
            world.UpdatedUtc = occurredUtc;
            return true;
        }
    }

    private static bool RecordContactLocked(
        PopulationState state,
        PmcPlayerWorldState world,
        PmcCareer career,
        string raidId,
        DateTimeOffset occurredUtc
    )
    {
        string eventId = $"{raidId}:nemesis-contact:{career.Id}";
        if (state.EventLedger.ContainsKey(eventId))
            return false;

        bool firstContactForRival = !NemesisRules.IsCurrentRivalRevealed(world);
        world.CurrentNemesisRevealed = true;
        world.NemesisEncounters++;
        world.LastNemesisEncounterUtc = occurredUtc;
        if (world.NemesisFirstContactUtc <= DateTimeOffset.UnixEpoch
            || world.NemesisFirstContactUtc < world.NemesisAssignedUtc)
        {
            world.NemesisFirstContactUtc = occurredUtc;
        }

        string eventName = firstContactForRival ? "First Contact" : "Encounter";
        string outcome = firstContactForRival
            ? "First in-raid contact confirmed"
            : "Rival encountered in raid";

        AddHistory(world, new PmcNemesisHistoryEntry
        {
            CareerId = career.Id,
            Nickname = career.Nickname,
            RaidId = raidId,
            Event = eventName,
            Outcome = outcome,
            OccurredUtc = occurredUtc,
        });

        state.EventLedger[eventId] = new PmcRaidEvent
        {
            EventId = eventId,
            RaidId = raidId,
            EventType = firstContactForRival ? "NemesisFirstContact" : "NemesisContact",
            CareerId = career.Id,
            OccurredUtc = occurredUtc,
            Outcome = outcome,
        };

        PmcWorldEventRules.Record(state, new PmcWorldEvent
        {
            Id = eventId,
            EventType = firstContactForRival ? "NemesisFirstContact" : "NemesisContact",
            Source = "Observed",
            RaidId = raidId,
            CareerId = career.Id,
            CareerNickname = career.Nickname,
            Side = career.Side,
            Title = firstContactForRival ? "Personal rival encountered" : "Personal rival contact renewed",
            Description = $"{career.Nickname} entered the player's contact range or exchanged combat with the player.",
            Outcome = outcome,
            OccurredUtc = occurredUtc,
        });

        TrimEventLedger(state.EventLedger);
        world.UpdatedUtc = occurredUtc;
        return true;
    }

    private static void AddHistory(PmcPlayerWorldState world, PmcNemesisHistoryEntry entry)
    {
        world.History.Add(entry);
        if (world.History.Count > MaximumHistoryEntries)
            world.History.RemoveRange(0, world.History.Count - MaximumHistoryEntries);
    }

    private static void TrimEventLedger(Dictionary<string, PmcRaidEvent> ledger)
    {
        if (ledger.Count <= MaximumEventLedgerEntries) return;
        foreach (string key in ledger
            .OrderBy(pair => pair.Value.OccurredUtc)
            .Take(ledger.Count - MaximumEventLedgerEntries)
            .Select(pair => pair.Key)
            .ToArray())
        {
            ledger.Remove(key);
        }
    }

    private static double StableRoll(string seed)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        uint value = BitConverter.ToUInt32(hash, 0);
        return value / (double)uint.MaxValue;
    }
}
