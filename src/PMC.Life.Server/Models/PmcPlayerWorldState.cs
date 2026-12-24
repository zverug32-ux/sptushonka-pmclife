namespace PMC.Life.Server.Models;

/// <summary>
/// Player-specific world state. The key is the stable SPT profile/session MongoId.
/// Nemesis state is deliberately independent for each local player profile.
/// </summary>
public sealed class PmcPlayerWorldState
{
    public string PlayerProfileId { get; set; } = string.Empty;
    public int PlayerLevel { get; set; } = 1;
    public string PlayerSide { get; set; } = string.Empty;
    public double PlayerHeat { get; set; }
    public string NemesisCareerId { get; set; } = string.Empty;
    public string NemesisSide { get; set; } = string.Empty;
    public bool CurrentNemesisRevealed { get; set; }
    public string LastNemesisCareerId { get; set; } = string.Empty;
    public string LastNemesisNickname { get; set; } = string.Empty;
    public bool LastNemesisRevealed { get; set; }
    public string LastNemesisOutcome { get; set; } = string.Empty;
    public bool NemesisDefeatedByPlayer { get; set; }
    public long NemesisEncounters { get; set; }
    public long NemesisKillsOfPlayer { get; set; }
    public long NemesisDeathsByPlayer { get; set; }
    public long NemesisSpawnCount { get; set; }
    public int SpawnChecks { get; set; }
    public DateTimeOffset NemesisAssignedUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset LastNemesisSpawnUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset LastNemesisEncounterUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset NemesisFirstContactUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset LastSpawnCheckUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset NextSpawnCheckUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset NemesisCooldownUntilUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<PmcNemesisHistoryEntry> History { get; set; } = [];
}
