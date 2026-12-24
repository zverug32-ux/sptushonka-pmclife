using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Applies validated raid outcomes in batches. The population event ledger is authoritative;
/// encounter outcome markers are saved afterwards and repaired from the ledger on startup.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class RaidOutcomeService
{
    private const int MaximumEventLedgerEntries = 50_000;
    private const int MinimumEncounterAccountId = 1_500_000_000;
    private const int MaximumEncounterAccountId = 2_000_000_000;

    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounters;
    private readonly CareerProgressionService _progressionService;
    private readonly SquadService _squadService;
    private readonly ISptLogger<RaidOutcomeService> _logger;

    public RaidOutcomeService(
        PopulationRepository repository,
        EncounterRepository encounters,
        CareerProgressionService progressionService,
        SquadService squadService,
        ISptLogger<RaidOutcomeService> logger
    )
    {
        _repository = repository;
        _encounters = encounters;
        _progressionService = progressionService;
        _squadService = squadService;
        _logger = logger;
    }

    public bool Apply(PmcRaidOutcomeReport report) => ApplyBatch([report]) == 1;

    public int ApplyBatch(IReadOnlyCollection<PmcRaidOutcomeReport> reports)
    {
        if (reports.Count == 0 || reports.Count > 256)
            return 0;

        var encountersToPersist = new Dictionary<int, PmcEncounter>();
        int applied = 0;

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            foreach (var report in reports)
            {
                if (!IsValid(report) || state.EventLedger.ContainsKey(report.EventId))
                    continue;

                if (
                    !_encounters.Encounters.TryGetValue(report.EncounterAccountId, out var encounter)
                    || encounter.OutcomeApplied
                    || encounter.SessionId != report.SessionId
                    || encounter.RuntimeProfileId != report.RuntimeProfileId
                    || (!string.IsNullOrWhiteSpace(encounter.RaidId) && encounter.RaidId != report.RaidId)
                    || !state.Careers.TryGetValue(encounter.CareerId, out var career)
                )
                    continue;

                career.Raids++;
                career.PmcKills += report.PmcKills;
                career.ScavKills += report.ScavKills;
                career.UsecKills += report.UsecKills;
                career.BearKills += report.BearKills;
                if (report.KilledPlayer) career.PlayerKills++;
                if (report.KilledByPlayer) career.DeathsToPlayer++;
                if (report.NearExtract) career.NearExtracts++;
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

                int experienceDelta = _progressionService.ApplyObservedRaid(career, encounter, report);
                _squadService.RecordObservedOutcome(state, career, encounter, report);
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
                    KillDelta = report.PmcKills,
                    Outcome = report.Outcome,
                });

                state.Squads.TryGetValue(career.SquadId, out var observedSquad);
                string outcomeTitle = report.Outcome switch
                {
                    "Survived" => $"{career.Nickname} returned from a raid",
                    "Died" => $"{career.Nickname} was lost in a raid",
                    "RunThrough" => $"{career.Nickname} completed a run-through",
                    "Left" => $"{career.Nickname} left a raid",
                    _ => $"{career.Nickname} was last seen in a raid",
                };
                PmcWorldEventRules.Record(state, new PmcWorldEvent
                {
                    Id = "observed-raid:" + report.EventId,
                    EventType = "RaidOutcome",
                    Source = "Observed",
                    RaidId = report.RaidId,
                    CareerId = career.Id,
                    CareerNickname = career.Nickname,
                    SquadId = career.SquadId,
                    SquadName = observedSquad?.Name ?? string.Empty,
                    Side = career.Side,
                    Title = outcomeTitle,
                    Description = $"{report.PmcKills} PMC kills · {report.ScavKills} SCAV kills · {report.ActiveSeconds}s active",
                    Outcome = report.Outcome,
                    KillCount = report.PmcKills,
                    OccurredUtc = report.OccurredUtc,
                });

                encountersToPersist[encounter.AccountId] = encounter;
                applied++;
            }

            TrimEventLedger(state.EventLedger);
        }

        if (applied == 0)
            return 0;

        // One population snapshot per raid report, not one full write per PMC.
        // The event ledger is authoritative if an encounter-file write fails.
        try
        {
            _repository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] Failed to save the population after applying {applied} raid outcome(s). {ex}");
            throw;
        }

        lock (_repository.SyncRoot)
        {
            foreach (var encounter in encountersToPersist.Values)
            {
                try
                {
                    _encounters.Save(encounter);
                }
                catch (Exception ex)
                {
                    _logger.Warning(
                        $"[PMC Life] Outcome for encounter {encounter.AccountId} is in the population event ledger, " +
                        $"but its encounter marker could not be saved; startup reconciliation will repair it. {ex.Message}"
                    );
                }
            }
        }

        return applied;
    }

    private static bool IsValid(PmcRaidOutcomeReport report)
    {
        return !string.IsNullOrWhiteSpace(report.EventId)
            && report.EventId.Length <= 128
            && Guid.TryParseExact(report.RaidId, "N", out _)
            && report.EncounterAccountId is >= MinimumEncounterAccountId and < MaximumEncounterAccountId
            && report.ExperienceGained is >= 0 and <= 100_000
            && report.PmcKills is >= 0 and <= 512
            && report.ScavKills is >= 0 and <= 1_024
            && report.UsecKills is >= 0 and <= 512
            && report.BearKills is >= 0 and <= 512
            && report.UsecKills + report.BearKills <= report.PmcKills
            && report.LootValue is >= 0 and <= 100_000_000
            && report.ActiveSeconds is >= 0 and <= 21_600
            && report.Outcome is "Survived" or "Died" or "Missing" or "Left" or "RunThrough"
            && MongoId.IsValidMongoId(report.SessionId)
            && MongoId.IsValidMongoId(report.RuntimeProfileId);
    }

    private static void TrimEventLedger(Dictionary<string, PmcRaidEvent> ledger)
    {
        if (ledger.Count <= MaximumEventLedgerEntries)
            return;

        foreach (string key in ledger
            .OrderBy(pair => pair.Value.OccurredUtc)
            .Take(ledger.Count - MaximumEventLedgerEntries)
            .Select(pair => pair.Key)
            .ToArray())
            ledger.Remove(key);
    }
}
