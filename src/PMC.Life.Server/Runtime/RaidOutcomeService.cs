using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Applies a single validated raid outcome exactly once. The service is intentionally not
/// wired to client telemetry yet; only a future trusted observer should submit these reports.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class RaidOutcomeService
{
    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounters;
    private readonly CareerProgressionService _progressionService;

    public RaidOutcomeService(
        PopulationRepository repository,
        EncounterRepository encounters,
        CareerProgressionService progressionService
    )
    {
        _repository = repository;
        _encounters = encounters;
        _progressionService = progressionService;
    }

    public bool Apply(PmcRaidOutcomeReport report)
    {
        if (
            string.IsNullOrWhiteSpace(report.EventId)
            || report.EventId.Length > 128
            || string.IsNullOrWhiteSpace(report.RaidId)
            || report.RaidId.Length > 128
            || report.ExperienceGained is < 0 or > 100_000
            || report.PmcKills is < 0 or > 512
            || report.ScavKills is < 0 or > 1024
            || report.UsecKills is < 0 or > 512
            || report.BearKills is < 0 or > 512
            || report.LootValue is < 0 or > 100_000_000
            || report.ActiveSeconds is < 0 or > 21_600
            || report.Outcome is not ("Survived" or "Died" or "Missing" or "Left" or "RunThrough")
            || !MongoId.IsValidMongoId(report.SessionId)
            || !MongoId.IsValidMongoId(report.RuntimeProfileId)
        )
        {
            return false;
        }

        PmcEncounter? encounterToPersist = null;

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (state.EventLedger.ContainsKey(report.EventId))
            {
                return false;
            }

            if (
                !_encounters.Encounters.TryGetValue(report.EncounterAccountId, out var encounter)
                || encounter.OutcomeApplied
                || encounter.SessionId != report.SessionId
                || encounter.RuntimeProfileId != report.RuntimeProfileId
                || !state.Careers.TryGetValue(encounter.CareerId, out var career)
            )
            {
                return false;
            }

            int experienceDelta = report.ExperienceGained;
            int killDelta = report.PmcKills;
            career.Raids++;
            career.PmcKills += killDelta;
            career.ScavKills += report.ScavKills;
            career.UsecKills += report.UsecKills;
            career.BearKills += report.BearKills;
            if (report.KilledPlayer)
            {
                career.PlayerKills++;
            }
            if (report.KilledByPlayer)
            {
                career.DeathsToPlayer++;
            }
            if (report.NearExtract)
            {
                career.NearExtracts++;
            }
            career.TotalLootValue += report.LootValue;
            career.TotalPlaytimeSeconds += report.ActiveSeconds;
            career.LastSeenUtc = report.OccurredUtc;

            switch (report.Outcome)
            {
                case "Survived":
                    career.Survived++;
                    career.CurrentSurvivalStreak++;
                    career.BestSurvivalStreak = Math.Max(career.BestSurvivalStreak, career.CurrentSurvivalStreak);
                    break;
                case "Died":
                    career.Deaths++;
                    career.CurrentSurvivalStreak = 0;
                    break;
                case "Missing":
                case "Left":
                case "RunThrough":
                    career.CurrentSurvivalStreak = 0;
                    break;
            }

            _progressionService.ApplyObservedRaid(career, encounter, report);
            encounter.OutcomeApplied = true;
            encounter.Outcome = report.Outcome;
            encounter.EndedUtc = report.OccurredUtc;

            state.EventLedger.Add(report.EventId, new PmcRaidEvent
            {
                EventId = report.EventId,
                RaidId = report.RaidId,
                EventType = "RaidOutcome",
                CareerId = career.Id,
                EncounterAccountId = encounter.AccountId,
                OccurredUtc = report.OccurredUtc,
                ExperienceDelta = experienceDelta,
                KillDelta = killDelta,
                Outcome = report.Outcome,
            });

            encounterToPersist = encounter;
        }

        try
        {
            // Persist the authoritative career/event ledger first. If the process stops
            // before the encounter file is updated, startup reconciliation repairs the alias.
            _repository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
            if (encounterToPersist is not null)
            {
                lock (_repository.SyncRoot)
                {
                    _encounters.Save(encounterToPersist);
                }
            }

            return true;
        }
        catch
        {
            // The in-memory state remains checkpointable. The event ID keeps retries idempotent.
            return false;
        }
    }

}
