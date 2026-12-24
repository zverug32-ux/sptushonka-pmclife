namespace PMC.Life.Server.Models;

public sealed class PmcLifeDashboardOverview
{
    public int TotalCareers { get; set; }
    public int SpawnedCareers { get; set; }
    public int SimulatedCareers { get; set; }
    public long ObservedRaids { get; set; }
    public long ObservedPmcKills { get; set; }
    public long ObservedDeaths { get; set; }
    public int SquadCount { get; set; }
    public int RelationshipCount { get; set; }
    public int EncounterCount { get; set; }
    public int MatchingCareers { get; set; }
    public List<PmcLifeCareerSummary> Careers { get; set; } = [];
}

public sealed class PmcLifeCareerSummary
{
    public string Id { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string Archetype { get; set; } = string.Empty;
    public string Biography { get; set; } = string.Empty;
    public int Level { get; set; }
    public int Experience { get; set; }
    public long Raids { get; set; }
    public long Survived { get; set; }
    public long Deaths { get; set; }
    public double SurvivalRate { get; set; }
    public double KillDeathRatio { get; set; }
    public long PmcKills { get; set; }
    public long UsecKills { get; set; }
    public long BearKills { get; set; }
    public long ScavKills { get; set; }
    public long PlayerKills { get; set; }
    public long DeathsToPlayer { get; set; }
    public long NearExtracts { get; set; }
    public long TotalLootValue { get; set; }
    public long TotalPlaytimeSeconds { get; set; }
    public int CurrentSurvivalStreak { get; set; }
    public int BestSurvivalStreak { get; set; }
    public long SimulatedRaids { get; set; }
    public int MilestoneCount { get; set; }
    public bool HasSpawned { get; set; }
    public bool Retired { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; }
    public string SquadId { get; set; } = string.Empty;
}

public sealed class PmcLifeSquadSummary
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string LeaderCareerId { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public List<PmcLifeSquadMemberSummary> Members { get; set; } = [];
    public double Cohesion { get; set; }
    public double Reputation { get; set; }
}

public sealed class PmcLifeSquadMemberSummary
{
    public string CareerId { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int Level { get; set; }
}

public sealed class PmcLifeRelationshipSummary
{
    public string OtherCareerId { get; set; } = string.Empty;
    public string OtherNickname { get; set; } = string.Empty;
    public long SharedRaids { get; set; }
    public long KillsByThisCareer { get; set; }
    public long KillsByOther { get; set; }
    public double Affinity { get; set; }
    public double Rivalry { get; set; }
}

public sealed class PmcLifeCareerDetail
{
    public PmcLifeCareerSummary Career { get; set; } = new();
    public Dictionary<string, double> Traits { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> SkillProgress { get; set; } = new(StringComparer.Ordinal);
    public List<PmcCareerMilestone> Milestones { get; set; } = [];
    public List<PmcRaidHistoryEntry> RecentRaidHistory { get; set; } = [];
    public PmcLifeSquadSummary? Squad { get; set; }
    public List<PmcLifeRelationshipSummary> Relationships { get; set; } = [];
}
