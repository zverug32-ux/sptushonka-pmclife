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
                || !state.Careers.ContainsKey(victimCareerId)
            )
            {
                return false;
            }

            var relationship = GetOrCreate(state.Relationships, attackerCareerId, victimCareerId, occurredUtc);
            bool attackerIsA = relationship.CareerAId == attackerCareerId;
            if (attackerIsA)
            {
                relationship.KillsByA++;
            }
            else
            {
                relationship.KillsByB++;
            }

            relationship.Rivalry = Math.Clamp(relationship.Rivalry + 20, 0, 100);
            relationship.Affinity = Math.Clamp(relationship.Affinity - 12, -100, 100);
            relationship.LastInteractionUtc = occurredUtc;
            attacker.PmcKills++;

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

            if (!state.Careers.ContainsKey(firstCareerId) || !state.Careers.ContainsKey(secondCareerId))
            {
                return false;
            }

            var relationship = GetOrCreate(state.Relationships, firstCareerId, secondCareerId, occurredUtc);
            relationship.SharedRaids++;
            relationship.Affinity = Math.Clamp(relationship.Affinity + 3, -100, 100);
            relationship.Rivalry = Math.Clamp(relationship.Rivalry - 2, 0, 100);
            relationship.LastInteractionUtc = occurredUtc;

            state.EventLedger.Add(eventId, new PmcRaidEvent
            {
                EventId = eventId,
                RaidId = raidId,
                EventType = "CoRaid",
                CareerId = firstCareerId,
                OtherCareerId = secondCareerId,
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
