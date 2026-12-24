using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Read-only projections for the local PMC Life dashboard.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PmcLifeDashboardService
{
    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounters;

    public PmcLifeDashboardService(
        PopulationRepository repository,
        EncounterRepository encounters
    )
    {
        _repository = repository;
        _encounters = encounters;
    }

    public PmcLifeDashboardOverview GetOverview(PmcLifeDashboardRequest request)
    {
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            IEnumerable<PmcCareer> query = state.Careers.Values;

            if (!string.IsNullOrWhiteSpace(request.Query))
            {
                string term = request.Query.Trim();
                query = query.Where(career =>
                    career.Nickname.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || career.SourceNickname.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || career.Id.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || career.Side.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || career.Archetype.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || career.Biography.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrWhiteSpace(career.SquadId)
                        && state.Squads.TryGetValue(career.SquadId, out var squad)
                        && squad.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                );
            }

            int matching = query.Count();
            int offset = Math.Clamp(request.Offset, 0, 100_000);
            int limit = Math.Clamp(request.Limit, 1, 100);

            return new PmcLifeDashboardOverview
            {
                TotalCareers = state.Careers.Count,
                SpawnedCareers = state.Careers.Values.Count(career => career.HasSpawned),
                SimulatedCareers = state.Careers.Values.Count(career => career.SimulatedRaids > 0),
                ObservedRaids = state.Careers.Values.Sum(career => career.Raids),
                ObservedPmcKills = state.Careers.Values.Sum(career => career.PmcKills),
                ObservedDeaths = state.Careers.Values.Sum(career => career.Deaths),
                SquadCount = state.Squads.Values.Count(squad => !squad.Disbanded),
                RelationshipCount = state.Relationships.Count,
                EncounterCount = _encounters.Encounters.Count,
                MatchingCareers = matching,
                Careers = query
                    .OrderByDescending(career => career.HasSpawned)
                    .ThenByDescending(career => career.LastSeenUtc)
                    .Skip(offset)
                    .Take(limit)
                    .Select(ToSummary)
                    .ToList(),
            };
        }
    }

    public List<PmcLifeSquadRanking> GetSquadRankings()
    {
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            var ranked = state.Squads.Values
                .Where(squad => !squad.Disbanded && squad.MemberCareerIds.Count > 0)
                .Select(squad =>
                {
                    var members = squad.MemberCareerIds
                        .Where(state.Careers.ContainsKey)
                        .Select(id => state.Careers[id])
                        .ToList();
                    var metrics = SquadRankingEngine.Calculate(squad, members);
                    return new { Squad = squad, Metrics = metrics };
                })
                .OrderByDescending(item => item.Metrics.Score)
                .ThenByDescending(item => item.Metrics.Popularity)
                .ThenBy(item => item.Squad.Name, StringComparer.OrdinalIgnoreCase)
                .Take(1000)
                .ToList();

            return ranked.Select((item, index) => new PmcLifeSquadRanking
            {
                Rank = index + 1,
                Score = item.Metrics.Score,
                Popularity = item.Metrics.Popularity,
                SurvivalRate = item.Metrics.SurvivalRate,
                ObservedOperations = item.Squad.ObservedOperations,
                SimulatedOperations = item.Squad.SimulatedOperations,
                ObservedKills = item.Squad.ObservedKills,
                SimulatedKills = item.Squad.SimulatedKills,
                Squad = ToSquadSummary(item.Squad, state.Careers),
            }).ToList();
        }
    }

    public PmcLifeNemesisSummary GetNemesis(string playerProfileId)
    {
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (!state.PlayerWorlds.TryGetValue(playerProfileId, out var world))
                return new PmcLifeNemesisSummary { Status = "Awaiting player activity" };

            state.Careers.TryGetValue(world.NemesisCareerId, out var assigned);
            bool currentRevealed = assigned is not null && NemesisRules.IsCurrentRivalRevealed(world);
            bool hasEncountered = NemesisRules.HasEverBeenEncountered(world);
            var current = currentRevealed ? assigned : null;

            DateTimeOffset eligible = world.NextSpawnCheckUtc > world.NemesisCooldownUntilUtc
                ? world.NextSpawnCheckUtc
                : world.NemesisCooldownUntilUtc;
            DateTimeOffset? firstContact = assigned is null
                ? world.NemesisFirstContactUtc > DateTimeOffset.UnixEpoch
                    ? world.NemesisFirstContactUtc
                    : null
                : currentRevealed
                    ? world.NemesisFirstContactUtc >= world.NemesisAssignedUtc
                        && world.NemesisFirstContactUtc > DateTimeOffset.UnixEpoch
                            ? world.NemesisFirstContactUtc
                            : world.LastNemesisEncounterUtc >= world.NemesisAssignedUtc
                                && world.LastNemesisEncounterUtc > DateTimeOffset.UnixEpoch
                                    ? world.LastNemesisEncounterUtc
                                    : null
                    : null;

            string status = current is not null
                ? "Active"
                : assigned is not null
                    ? hasEncountered ? "Replacement awaiting contact" : "Awaiting first contact"
                    : world.NemesisDefeatedByPlayer
                        ? "Defeated — replacement pending"
                        : !string.IsNullOrWhiteSpace(world.LastNemesisOutcome)
                            ? "Rival lost — replacement pending"
                            : world.PlayerLevel < 10
                                ? "Locked until level 10"
                                : "Not yet identified";

            return new PmcLifeNemesisSummary
            {
                Status = status,
                HasEncounteredNemesis = hasEncountered,
                CurrentNemesisRevealed = currentRevealed,
                FirstContactUtc = firstContact,
                PlayerLevel = world.PlayerLevel,
                PlayerHeat = Math.Round(world.PlayerHeat, 1),
                CurrentNemesisCareerId = current?.Id ?? string.Empty,
                CurrentNemesisNickname = current?.Nickname ?? string.Empty,
                CurrentNemesisSide = current?.Side ?? string.Empty,
                CurrentNemesisLevel = current?.Level ?? 0,
                LastNemesisNickname = NemesisRules.IsNemesisIdentityRevealed(world, world.LastNemesisCareerId)
                    ? world.LastNemesisNickname
                    : string.Empty,
                LastNemesisOutcome = world.LastNemesisOutcome,
                NemesisDefeatedByPlayer = world.NemesisDefeatedByPlayer,
                Encounters = world.NemesisEncounters,
                NemesisKillsOfPlayer = world.NemesisKillsOfPlayer,
                NemesisDeathsByPlayer = world.NemesisDeathsByPlayer,
                NextSpawnEligibleUtc = eligible > DateTimeOffset.UnixEpoch ? eligible : null,
                History = world.History
                    .Where(item => NemesisRules.IsNemesisIdentityRevealed(world, item.CareerId))
                    .OrderByDescending(item => item.OccurredUtc)
                    .Take(20)
                    .ToList(),
            };
        }
    }



    public List<PmcLifeWorldEventSummary> GetWorldEvents(int limit = 30)
    {
        lock (_repository.SyncRoot)
        {
            return _repository.State.WorldEvents
                .OrderByDescending(item => item.OccurredUtc)
                .Take(Math.Clamp(limit, 1, 100))
                .Select(item => new PmcLifeWorldEventSummary
                {
                    Id = item.Id,
                    EventType = item.EventType,
                    Source = item.Source,
                    RaidId = item.RaidId,
                    CareerNickname = item.CareerNickname,
                    SquadName = item.SquadName,
                    Side = item.Side,
                    Title = item.Title,
                    Description = item.Description,
                    Outcome = item.Outcome,
                    KillCount = item.KillCount,
                    OccurredUtc = item.OccurredUtc,
                })
                .ToList();
        }
    }

    public PmcLifeCareerDetail? GetCareer(string careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId))
        {
            return null;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (!state.Careers.TryGetValue(careerId, out var career))
            {
                return null;
            }

            var squad = state.Squads.Values.FirstOrDefault(item =>
                !item.Disbanded && item.MemberCareerIds.Contains(career.Id, StringComparer.Ordinal)
            );

            var relationships = state.Relationships.Values
                .Where(item => item.CareerAId == career.Id || item.CareerBId == career.Id)
                .Select(item =>
                {
                    bool isA = item.CareerAId == career.Id;
                    string otherId = isA ? item.CareerBId : item.CareerAId;
                    state.Careers.TryGetValue(otherId, out var otherCareer);

                    return new PmcLifeRelationshipSummary
                    {
                        OtherCareerId = otherId,
                        OtherNickname = otherCareer?.Nickname ?? "Unknown PMC",
                        SharedRaids = item.SharedRaids,
                        ObservedSharedRaids = Math.Max(item.ObservedSharedRaids, item.SharedRaids - item.SimulatedSharedRaids),
                        SimulatedSharedRaids = item.SimulatedSharedRaids,
                        KillsByThisCareer = isA ? item.KillsByA : item.KillsByB,
                        KillsByOther = isA ? item.KillsByB : item.KillsByA,
                        Affinity = item.Affinity,
                        Rivalry = item.Rivalry,
                        Status = PmcRelationshipRules.GetStatus(item),
                    };
                })
                .OrderByDescending(item => item.Rivalry + item.Affinity)
                .Take(50)
                .ToList();

            return new PmcLifeCareerDetail
            {
                Career = ToSummary(career),
                Traits = new Dictionary<string, double>(career.Traits, StringComparer.Ordinal),
                SkillProgress = new Dictionary<string, double>(career.SkillProgress, StringComparer.Ordinal),
                Milestones = career.Milestones.OrderByDescending(item => item.AwardedUtc).ToList(),
                RecentRaidHistory = career.RecentRaidHistory
                    .OrderByDescending(item => item.OccurredUtc)
                    .Take(100)
                    .ToList(),
                Squad = squad is null ? null : ToSquadSummary(squad, state.Careers),
                Relationships = relationships,
            };
        }
    }

    private static PmcLifeCareerSummary ToSummary(PmcCareer career)
    {
        return new PmcLifeCareerSummary
        {
            Id = career.Id,
            Nickname = career.Nickname,
            Side = career.Side,
            Archetype = career.Archetype,
            Biography = career.Biography,
            Level = career.Level,
            Experience = career.Experience,
            Raids = career.Raids,
            Survived = career.Survived,
            Deaths = career.Deaths,
            SurvivalRate = career.Raids > 0 ? Math.Round(career.Survived * 100.0 / career.Raids, 1) : 0,
            KillDeathRatio = career.Deaths > 0 ? Math.Round(career.PmcKills / (double)career.Deaths, 2) : career.PmcKills,
            PmcKills = career.PmcKills,
            UsecKills = career.UsecKills,
            BearKills = career.BearKills,
            ScavKills = career.ScavKills,
            PlayerKills = career.PlayerKills,
            DeathsToPlayer = career.DeathsToPlayer,
            NearExtracts = career.NearExtracts,
            TotalLootValue = career.TotalLootValue,
            TotalPlaytimeSeconds = career.TotalPlaytimeSeconds,
            CurrentSurvivalStreak = career.CurrentSurvivalStreak,
            BestSurvivalStreak = career.BestSurvivalStreak,
            SimulatedRaids = career.SimulatedRaids,
            MilestoneCount = career.Milestones.Count,
            HasSpawned = career.HasSpawned,
            Retired = career.Retired,
            LastSeenUtc = career.LastSeenUtc,
            SquadId = career.SquadId,
        };
    }

    private static PmcLifeSquadSummary ToSquadSummary(PmcSquad squad, Dictionary<string, PmcCareer> careers)
    {
        return new PmcLifeSquadSummary
        {
            Id = squad.Id,
            Name = squad.Name,
            Side = squad.Side,
            LeaderCareerId = squad.LeaderCareerId,
            MemberCount = squad.MemberCareerIds.Count,
            Members = squad.MemberCareerIds
                .Where(careers.ContainsKey)
                .Select(id =>
                {
                    var member = careers[id];
                    return new PmcLifeSquadMemberSummary
                    {
                        CareerId = member.Id,
                        Nickname = member.Nickname,
                        Role = squad.Roles.GetValueOrDefault(member.Id, "Rifleman"),
                        Level = member.Level,
                    };
                })
                .ToList(),
            Cohesion = squad.Cohesion,
            Reputation = squad.Reputation,
            ObservedOperations = squad.ObservedOperations,
            SimulatedOperations = squad.SimulatedOperations,
            ObservedKills = squad.ObservedKills,
            SimulatedKills = squad.SimulatedKills,
            Popularity = SquadRankingEngine.Calculate(squad, squad.MemberCareerIds.Where(careers.ContainsKey).Select(id => careers[id]).ToList()).Popularity,
            RankingScore = SquadRankingEngine.Calculate(squad, squad.MemberCareerIds.Where(careers.ContainsKey).Select(id => careers[id]).ToList()).Score,
            SurvivalRate = SquadRankingEngine.Calculate(squad, squad.MemberCareerIds.Where(careers.ContainsKey).Select(id => careers[id]).ToList()).SurvivalRate,
        };
    }
}
