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
    private readonly ProfileHelper _profileHelper;

    public RaidOutcomeService(
        PopulationRepository repository,
        EncounterRepository encounters,
        ProfileHelper profileHelper
    )
    {
        _repository = repository;
        _encounters = encounters;
        _profileHelper = profileHelper;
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
            || report.ActiveSeconds is < 0 or > 21_600
            || report.Outcome is not ("Survived" or "Died" or "Missing" or "Left" or "RunThrough")
            || !MongoId.IsValidMongoId(report.SessionId)
            || !MongoId.IsValidMongoId(report.RuntimeProfileId)
        )
        {
            return false;
        }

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
            career.Experience = (int)Math.Clamp((long)career.Experience + experienceDelta, 0, int.MaxValue);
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

            career.Level = CalculateLevel(career.Experience);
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

            _encounters.Save(encounter);
            return true;
        }
    }

    private int CalculateLevel(int experience)
    {
        int maxLevel = _profileHelper.GetMaxLevel();
        int level = 1;

        for (int candidate = 2; candidate <= maxLevel; candidate++)
        {
            int required = _profileHelper.GetExperience(candidate) ?? int.MaxValue;
            if (experience < required)
            {
                break;
            }

            level = candidate;
        }

        return level;
    }
}
