namespace PMC.Life.Server.Models;

/// <summary>
/// Validated input from a future server-authoritative raid observation adapter.
/// Runtime profile/session fields prevent a stale alias from being rebound to another encounter.
/// </summary>
public sealed class PmcRaidOutcomeReport
{
    public string EventId { get; set; } = string.Empty;
    public string RaidId { get; set; } = string.Empty;
    public int EncounterAccountId { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string RuntimeProfileId { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public int ExperienceGained { get; set; }
    public int PmcKills { get; set; }
    public int ActiveSeconds { get; set; }
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
}
