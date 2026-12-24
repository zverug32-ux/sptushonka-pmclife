namespace PMC.Life.Server.Models;

/// <summary>
/// Compact, observed raid history entry. Synthetic world simulation is never written here.
/// </summary>
public sealed class PmcRaidHistoryEntry
{
    public string RaidId { get; set; } = string.Empty;
    public string Map { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public int ExperienceGained { get; set; }
    public int PmcKills { get; set; }
    public int ScavKills { get; set; }
    public bool KilledByPlayer { get; set; }
    public bool NearExtract { get; set; }
    public long LootValue { get; set; }
    public int ActiveSeconds { get; set; }
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
}
