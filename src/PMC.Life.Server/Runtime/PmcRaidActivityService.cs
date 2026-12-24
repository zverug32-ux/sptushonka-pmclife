using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Accepts cumulative raid activity from the PMC Life client observer. Every report is bound
/// to the SPT session, runtime profile ID and one-time encounter AID. Cumulative values are
/// monotonic, and final outcomes are applied through the idempotent outcome service.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PmcRaidActivityService
{
    private const int MaximumBotsPerReport = 256;
    private const int MinimumEncounterAccountId = 1_500_000_000;
    private const int MaximumEncounterAccountId = 2_000_000_000;

    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounters;
    private readonly RaidOutcomeService _outcomes;
    private readonly RelationshipService _relationships;
    private readonly NemesisService _nemesisService;
    private readonly ISptLogger<PmcRaidActivityService> _logger;

    public PmcRaidActivityService(
        PopulationRepository repository,
        EncounterRepository encounters,
        RaidOutcomeService outcomes,
        RelationshipService relationships,
        NemesisService nemesisService,
        ISptLogger<PmcRaidActivityService> logger
    )
    {
        _repository = repository;
        _encounters = encounters;
        _outcomes = outcomes;
        _relationships = relationships;
        _nemesisService = nemesisService;
        _logger = logger;
    }

    public PmcRaidActivityResponse Process(PmcRaidActivityRequest request, MongoId sessionId)
    {
        var response = new PmcRaidActivityResponse();
        if (
            request.ProtocolVersion != 1
            || !Guid.TryParseExact(request.RaidId, "N", out _)
            || request.Map is null
            || request.Map.Length > 64
            || request.Bots is null
            || request.Bots.Count > MaximumBotsPerReport
            || request.PlayerLevel is < 1 or > 79
            || request.PlayerSide is null
            || request.PlayerSide.Length > 8
            || (!string.IsNullOrWhiteSpace(request.PlayerSide)
                && !request.PlayerSide.Equals("Usec", StringComparison.OrdinalIgnoreCase)
                && !request.PlayerSide.Equals("Bear", StringComparison.OrdinalIgnoreCase))
        )
        {
            response.Message = "Invalid activity protocol, raid ID, map or bot count.";
            return response;
        }

        var pendingOutcomes = new List<PmcRaidOutcomeReport>();
        var pendingEncounterSaves = new Dictionary<int, PmcEncounter>();
        var pendingKills = new HashSet<(string EventId, string AttackerCareerId, string VictimCareerId)>();
        var pendingNemesisContacts = new List<(string CareerId, string Nickname)>();
        var pendingNemesisOutcomes = new List<(string CareerId, string Nickname, string Outcome, bool ContactedPlayer, bool KilledByPlayer, bool KilledPlayer, DateTimeOffset OccurredUtc)>();
        string session = sessionId.ToString();
        bool playerWorldChanged = _nemesisService.RecordPlayerProgress(session, request.PlayerLevel, request.PlayerSide);

        foreach (var bot in request.Bots)
        {
            if (bot is null || !IsValidBotReport(bot))
            {
                response.RejectedBots++;
                continue;
            }

            PmcRaidOutcomeReport? outcome = null;
            lock (_repository.SyncRoot)
            {
                if (
                    !_encounters.Encounters.TryGetValue(bot.AccountId, out var encounter)
                    || encounter.SessionId != session
                    || encounter.RuntimeProfileId != bot.RuntimeProfileId
                    || encounter.OutcomeApplied
                    || (!string.IsNullOrWhiteSpace(encounter.RaidId) && encounter.RaidId != request.RaidId)
                )
                {
                    response.RejectedBots++;
                    continue;
                }

                encounter.RaidId = request.RaidId;
                encounter.LastActivityReportUtc = DateTimeOffset.UtcNow;
                encounter.LastReportedActiveSeconds = Math.Max(encounter.LastReportedActiveSeconds, bot.ActiveSeconds);
                encounter.LastReportedExperienceGained = Math.Max(encounter.LastReportedExperienceGained, bot.ExperienceGained);
                encounter.LastReportedPmcKills = Math.Max(encounter.LastReportedPmcKills, bot.PmcKills);
                encounter.LastReportedScavKills = Math.Max(encounter.LastReportedScavKills, bot.ScavKills);
                encounter.LastReportedUsecKills = Math.Max(encounter.LastReportedUsecKills, bot.UsecKills);
                encounter.LastReportedBearKills = Math.Max(encounter.LastReportedBearKills, bot.BearKills);
                encounter.LastReportedDied |= bot.Died;
                encounter.LastReportedExtracted |= bot.Extracted;
                encounter.LastReportedFinished |= bot.Finished;
                encounter.LastReportedKilledByPlayer |= bot.KilledByPlayer;
                encounter.LastReportedKilledPlayer |= bot.KilledPlayer;
                encounter.LastReportedNearExtract |= bot.NearExtract;
                encounter.LastReportedLootValue = Math.Max(encounter.LastReportedLootValue, bot.LootValue);
                pendingEncounterSaves[encounter.AccountId] = encounter;

                if (encounter.IsNemesis
                    && (bot.ContactedPlayer || bot.KilledByPlayer || bot.KilledPlayer)
                    && _repository.State.Careers.TryGetValue(encounter.CareerId, out var encounteredNemesis))
                {
                    pendingNemesisContacts.Add((encounter.CareerId, encounteredNemesis.Nickname));
                }

                // Unregister/despawn is not a final outcome. A PMC can be removed from the
                // active world before the raid ends; only death, confirmed extraction, or the
                // final raid snapshot can close its career entry.
                string? finalOutcome = RaidOutcomeRules.ResolveOutcome(
                    encounter.LastReportedDied,
                    encounter.LastReportedExtracted,
                    request.RaidEnded
                );

                if (finalOutcome is not null)
                {
                    outcome = new PmcRaidOutcomeReport
                    {
                        EventId = $"{request.RaidId}:outcome:{bot.AccountId}",
                        RaidId = request.RaidId,
                        EncounterAccountId = encounter.AccountId,
                        SessionId = encounter.SessionId,
                        RuntimeProfileId = encounter.RuntimeProfileId,
                        Outcome = finalOutcome,
                        ExperienceGained = encounter.LastReportedExperienceGained,
                        PmcKills = encounter.LastReportedPmcKills,
                        ScavKills = encounter.LastReportedScavKills,
                        UsecKills = encounter.LastReportedUsecKills,
                        BearKills = encounter.LastReportedBearKills,
                        KilledByPlayer = encounter.LastReportedKilledByPlayer,
                        KilledPlayer = encounter.LastReportedKilledPlayer,
                        NearExtract = encounter.LastReportedNearExtract,
                        LootValue = encounter.LastReportedLootValue,
                        ActiveSeconds = encounter.LastReportedActiveSeconds,
                        OccurredUtc = DateTimeOffset.UtcNow,
                    };

                    if (NemesisRules.ShouldRecordOutcome(
                            encounter.IsNemesis,
                            outcome.Outcome,
                            bot.ContactedPlayer,
                            outcome.KilledByPlayer,
                            outcome.KilledPlayer
                        )
                        && _repository.State.Careers.TryGetValue(encounter.CareerId, out var nemesisCareer))
                    {
                        pendingNemesisOutcomes.Add((
                            encounter.CareerId,
                            nemesisCareer.Nickname,
                            outcome.Outcome,
                            bot.ContactedPlayer,
                            outcome.KilledByPlayer,
                            outcome.KilledPlayer,
                            outcome.OccurredUtc
                        ));
                    }
                }

                foreach (int victimAccountId in (bot.KilledPmcAccountIds ?? [])
                    .Distinct()
                    .Take(128))
                {
                    if (
                        victimAccountId is < MinimumEncounterAccountId or >= MaximumEncounterAccountId
                        || !_encounters.Encounters.TryGetValue(victimAccountId, out var victim)
                        || victim.AccountId == encounter.AccountId
                        || victim.SessionId != session
                        || (!string.IsNullOrWhiteSpace(victim.RaidId) && victim.RaidId != request.RaidId)
                    )
                    {
                        continue;
                    }

                    victim.RaidId = request.RaidId;
                    pendingEncounterSaves[victim.AccountId] = victim;
                    pendingKills.Add((
                        $"{request.RaidId}:kill:{encounter.AccountId}:{victim.AccountId}",
                        encounter.CareerId,
                        victim.CareerId
                    ));
                }

                response.AcceptedBots++;
            }

            if (outcome is not null)
                pendingOutcomes.Add(outcome);
        }

        var pendingCoRaids = new HashSet<(string EventId, string FirstCareerId, string SecondCareerId)>();
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            var observedGroups = pendingEncounterSaves.Values
                .Where(encounter => encounter.RaidId == request.RaidId
                    && !string.IsNullOrWhiteSpace(encounter.SptGroupId)
                    && !encounter.SptGroupId.Equals("000000000000000000000000", StringComparison.OrdinalIgnoreCase))
                .GroupBy(encounter => encounter.SptGroupId, StringComparer.Ordinal);

            foreach (var group in observedGroups)
            {
                string[] memberIds = group
                    .Select(encounter => encounter.CareerId)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray();

                for (int i = 0; i < memberIds.Length; i++)
                {
                    if (!state.Careers.TryGetValue(memberIds[i], out var first))
                        continue;

                    for (int j = i + 1; j < memberIds.Length; j++)
                    {
                        if (!state.Careers.TryGetValue(memberIds[j], out var second)
                            || !first.Side.Equals(second.Side, StringComparison.OrdinalIgnoreCase))
                            continue;

                        string eventId = $"{request.RaidId}:co-raid:{first.Id}:{second.Id}";
                        pendingCoRaids.Add((eventId, first.Id, second.Id));
                    }
                }
            }
        }

        foreach (var contact in pendingNemesisContacts
            .GroupBy(item => item.CareerId, StringComparer.Ordinal)
            .Select(group => group.First()))
        {
            playerWorldChanged |= _nemesisService.RecordContact(
                session,
                request.RaidId,
                contact.CareerId,
                contact.Nickname,
                DateTimeOffset.UtcNow
            );
        }

        foreach (var nemesisOutcome in pendingNemesisOutcomes)
        {
            playerWorldChanged |= _nemesisService.RecordEncounter(
                session,
                request.RaidId,
                nemesisOutcome.CareerId,
                nemesisOutcome.Nickname,
                nemesisOutcome.Outcome,
                nemesisOutcome.ContactedPlayer,
                nemesisOutcome.KilledByPlayer,
                nemesisOutcome.KilledPlayer,
                nemesisOutcome.OccurredUtc
            );
        }

        // Keep cumulative telemetry durable even before a final raid outcome arrives.
        lock (_repository.SyncRoot)
        {
            foreach (var encounter in pendingEncounterSaves.Values)
            {
                try
                {
                    _encounters.Save(encounter);
                    response.PersistedEncounters++;
                }
                catch (Exception ex)
                {
                    response.PersistenceFailures++;
                    _logger.Error($"[PMC Life] Could not persist activity for encounter {encounter.AccountId}. {ex}");
                }
            }
        }

        foreach (var kill in pendingKills)
        {
            if (_relationships.RecordCombat(
                kill.EventId,
                request.RaidId,
                kill.AttackerCareerId,
                kill.VictimCareerId,
                DateTimeOffset.UtcNow
            ))
                response.RelationshipsApplied++;
        }

        foreach (var coRaid in pendingCoRaids)
        {
            if (_relationships.RecordCoRaid(
                coRaid.EventId,
                request.RaidId,
                coRaid.FirstCareerId,
                coRaid.SecondCareerId,
                DateTimeOffset.UtcNow
            ))
                response.RelationshipsApplied++;
        }

        if (pendingOutcomes.Count > 0)
        {
            try
            {
                response.OutcomesApplied = _outcomes.ApplyBatch(pendingOutcomes);
                if (response.OutcomesApplied == 0 && (playerWorldChanged || response.RelationshipsApplied > 0))
                    _repository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                response.PersistenceFailures++;
                _logger.Error($"[PMC Life] Could not commit {pendingOutcomes.Count} raid outcome(s). {ex}");
                if (response.RelationshipsApplied > 0 || playerWorldChanged)
                {
                    try
                    {
                        _repository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
                    }
                    catch (Exception saveException)
                    {
                        response.PersistenceFailures++;
                        _logger.Error($"[PMC Life] Could not persist relationship changes after an outcome failure. {saveException}");
                    }
                }
            }
        }
        else if (response.RelationshipsApplied > 0 || playerWorldChanged)
        {
            try
            {
                _repository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                response.PersistenceFailures++;
                _logger.Error($"[PMC Life] Could not persist PMC combat relationships. {ex}");
            }
        }

        response.Accepted = (response.AcceptedBots > 0 && response.PersistenceFailures == 0)
            || request.Bots.Count == 0;
        response.Message = response.Accepted
            ? "PMC Life activity accepted."
            : "Activity was rejected or could not be fully persisted.";
        return response;
    }

    private static bool IsValidBotReport(PmcBotActivity bot)
    {
        return bot.AccountId is >= MinimumEncounterAccountId and < MaximumEncounterAccountId
            && MongoId.IsValidMongoId(bot.RuntimeProfileId)
            && bot.ActiveSeconds is >= 0 and <= 21_600
            && bot.ExperienceGained is >= 0 and <= 100_000
            && bot.PmcKills is >= 0 and <= 512
            && bot.ScavKills is >= 0 and <= 1_024
            && bot.UsecKills is >= 0 and <= 512
            && bot.BearKills is >= 0 and <= 512
            && bot.UsecKills + bot.BearKills <= bot.PmcKills
            && bot.LootValue is >= 0 and <= 100_000_000
            && (bot.KilledPmcAccountIds?.Count ?? 0) <= 128
            && (bot.KilledPmcAccountIds?.Count ?? 0) <= bot.PmcKills;
    }
}
