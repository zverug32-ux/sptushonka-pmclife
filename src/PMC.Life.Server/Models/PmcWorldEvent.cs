namespace PMC.Life.Server.Models;

/// <summary>
/// Player-facing record of a meaningful event in the persistent PMC world.
/// Events retain name snapshots so the timeline stays readable after retirement or disbanding.
/// </summary>
public sealed class PmcWorldEvent
{
    public string Id { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string RaidId { get; set; } = string.Empty;
    public string CareerId { get; set; } = string.Empty;
    public string CareerNickname { get; set; } = string.Empty;
    public string SquadId { get; set; } = string.Empty;
    public string SquadName { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public int KillCount { get; set; }
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
}
