namespace PMC.Life.Server.Models;

/// <summary>
/// Idempotent domain event. EventId is supplied by the observing adapter and must be stable on retry.
/// </summary>
public sealed class PmcRaidEvent
{
    public string EventId { get; set; } = string.Empty;
    public string RaidId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string CareerId { get; set; } = string.Empty;
    public string OtherCareerId { get; set; } = string.Empty;
    public int EncounterAccountId { get; set; }
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
    public int ExperienceDelta { get; set; }
    public int KillDelta { get; set; }
    public string Outcome { get; set; } = string.Empty;
}
