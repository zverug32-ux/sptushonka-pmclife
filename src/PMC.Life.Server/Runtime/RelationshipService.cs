using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Records idempotent combat and co-raid events and turns them into persistent pair relationships.
/// This service is ready for the future authoritative raid-observation adapter.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class RelationshipService
{
    private const int MaximumEventLedgerEntries = 50_000;
    private readonly PopulationRepository _repository;

    public RelationshipService(PopulationRepository repository)
    {
        _repository = repository;
    }

    public bool RecordCombat(
        string eventId,
        string raidId,
        string attackerCareerId,
        string victimCareerId,
        DateTimeOffset occurredUtc
    )
    {
        if (!IsValidEvent(eventId, raidId) || attackerCareerId == victimCareerId)
        {
            return false;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (state.EventLedger.ContainsKey(eventId))
            {
                return false;
            }

            if (
                !state.Careers.TryGetValue(attackerCareerId, out var attacker)
                || !state.Careers.TryGetValue(victimCareerId, out var victim)
            )
            {
                return false;
            }

            var relationship = GetOrCreate(state.Relationships, attackerCareerId, victimCareerId, occurredUtc);
            PmcRelationshipRules.ApplyCombat(relationship, attackerCareerId, occurredUtc);

            state.EventLedger.Add(eventId, new PmcRaidEvent
            {
                EventId = eventId,
                RaidId = raidId,
                EventType = "CombatKill",
                CareerId = attackerCareerId,
                OtherCareerId = victimCareerId,
                OccurredUtc = occurredUtc,
                KillDelta = 1,
            });

            var attackerSquad = state.Squads.GetValueOrDefault(attacker.SquadId);
            PmcWorldEventRules.Record(state, new PmcWorldEvent
            {
                Id = "relationship:" + eventId,
                EventType = "CombatKill",
                Source = "Observed",
                RaidId = raidId,
                CareerId = attacker.Id,
                CareerNickname = attacker.Nickname,
                SquadId = attacker.SquadId,
                SquadName = attackerSquad?.Name ?? string.Empty,
                Side = attacker.Side,
                Title = $"{attacker.Nickname} eliminated {victim.Nickname}",
                Description = "A recorded PMC kill increased rivalry between the two operatives.",
                Outcome = "Rivalry increased",
                KillCount = 1,
                OccurredUtc = occurredUtc,
            });

            TrimEventLedger(state.EventLedger);
            return true;
        }
    }

    public bool RecordCoRaid(
        string eventId,
        string raidId,
        string firstCareerId,
        string secondCareerId,
        DateTimeOffset occurredUtc
    )
    {
        if (!IsValidEvent(eventId, raidId) || firstCareerId == secondCareerId)
        {
            return false;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (state.EventLedger.ContainsKey(eventId))
            {
                return false;
            }

            if (!state.Careers.TryGetValue(firstCareerId, out var firstCareer)
                || !state.Careers.TryGetValue(secondCareerId, out var secondCareer))
            {
                return false;
            }

            var relationship = GetOrCreate(state.Relationships, firstCareerId, secondCareerId, occurredUtc);
            PmcRelationshipRules.ApplyCoRaid(relationship, occurredUtc);

            state.EventLedger.Add(eventId, new PmcRaidEvent
            {
                EventId = eventId,
                RaidId = raidId,
                EventType = "CoRaid",
                CareerId = firstCareerId,
                OtherCareerId = secondCareerId,
                OccurredUtc = occurredUtc,
            });

            var sharedSquad = firstCareer.SquadId == secondCareer.SquadId
                ? state.Squads.GetValueOrDefault(firstCareer.SquadId)
                : null;
            PmcWorldEventRules.Record(state, new PmcWorldEvent
            {
                Id = "relationship:" + eventId,
                EventType = "CoRaid",
                Source = "Observed",
                RaidId = raidId,
                CareerId = firstCareer.Id,
                CareerNickname = firstCareer.Nickname,
                SquadId = sharedSquad?.Id ?? string.Empty,
                SquadName = sharedSquad?.Name ?? string.Empty,
                Side = firstCareer.Side,
                Title = $"{firstCareer.Nickname} and {secondCareer.Nickname} operated together",
                Description = "Shared an observed SPT group; affinity increased.",
                Outcome = "Co-Raid",
                OccurredUtc = occurredUtc,
            });

            TrimEventLedger(state.EventLedger);
            return true;
        }
    }

    private static PmcRelationship GetOrCreate(
        Dictionary<string, PmcRelationship> relationships,
        string firstCareerId,
        string secondCareerId,
        DateTimeOffset now
    )
    {
        bool firstIsA = string.CompareOrdinal(firstCareerId, secondCareerId) < 0;
        string careerA = firstIsA ? firstCareerId : secondCareerId;
        string careerB = firstIsA ? secondCareerId : firstCareerId;
        string key = BuildKey(careerA, careerB);

        if (!relationships.TryGetValue(key, out var relationship))
        {
            relationship = new PmcRelationship
            {
                CareerAId = careerA,
                CareerBId = careerB,
                FirstInteractionUtc = now,
                LastInteractionUtc = now,
            };
            relationships.Add(key, relationship);
        }

        return relationship;
    }

    private static string BuildKey(string careerAId, string careerBId) => careerAId + ":" + careerBId;

    private static bool IsValidEvent(string eventId, string raidId) =>
        !string.IsNullOrWhiteSpace(eventId)
        && eventId.Length <= 128
        && !string.IsNullOrWhiteSpace(raidId)
        && raidId.Length <= 128;

    private static void TrimEventLedger(Dictionary<string, PmcRaidEvent> ledger)
    {
        if (ledger.Count <= MaximumEventLedgerEntries)
        {
            return;
        }

        foreach (string key in ledger
            .OrderBy(pair => pair.Value.OccurredUtc)
            .Take(ledger.Count - MaximumEventLedgerEntries)
            .Select(pair => pair.Key)
            .ToArray())
        {
            ledger.Remove(key);
        }
    }
}
