namespace PMC.Life.Server.Models;

/// <summary>
/// Long-lived PMC identity and career. Runtime bot/profile IDs are encounter-scoped.
/// </summary>
public sealed class PmcCareer
{
    // Internal stable identity. ProfileId is the 24-character EFT-facing identity.
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProfileId { get; set; } = string.Empty;
    public int AccountId { get; set; }

    public string SourceNickname { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string Archetype { get; set; } = "Rookie";
    public string Biography { get; set; } = string.Empty;
    public string SquadId { get; set; } = string.Empty;
    public Dictionary<string, double> Traits { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> SkillProgress { get; set; } = new(StringComparer.Ordinal);
    public List<PmcCareerMilestone> Milestones { get; set; } = [];
    public List<PmcRaidHistoryEntry> RecentRaidHistory { get; set; } = [];

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset FirstSpawnUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset LastSimulationUtc { get; set; } = DateTimeOffset.UnixEpoch;

    // Observed in-game progression.
    public int Experience { get; set; }
    public int Level { get; set; } = 1;
    public long Raids { get; set; }
    public long Survived { get; set; }
    public long Deaths { get; set; }
    public long PmcKills { get; set; }
    public long ScavKills { get; set; }
    public long UsecKills { get; set; }
    public long BearKills { get; set; }
    public long PlayerKills { get; set; }
    public long DeathsToPlayer { get; set; }
    public long NearExtracts { get; set; }
    public long TotalLootValue { get; set; }
    public long TotalPlaytimeSeconds { get; set; }
    public int CurrentSurvivalStreak { get; set; }
    public int BestSurvivalStreak { get; set; }

    // Personality parameters are generated once and remain stable.
    public double SurvivalRating { get; set; } = 0.5;
    public double AggressionRating { get; set; } = 0.5;

    // Off-screen simulation is deliberately kept separate from observed game statistics.
    public long SimulatedRaids { get; set; }
    public long SimulatedSurvived { get; set; }
    public long SimulatedDeaths { get; set; }
    public long SimulatedPmcKills { get; set; }
    public long SimulatedExperience { get; set; }
    public int SimulatedSurvivalStreak { get; set; }
    public int SimulatedBestSurvivalStreak { get; set; }

    public bool Retired { get; set; }
    public bool HasSpawned { get; set; }

    public string Head { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Feet { get; set; } = string.Empty;
    public string Hands { get; set; } = string.Empty;
    public string Voice { get; set; } = string.Empty;
}
