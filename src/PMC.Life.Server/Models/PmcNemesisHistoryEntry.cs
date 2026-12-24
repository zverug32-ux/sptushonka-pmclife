namespace PMC.Life.Server.Models;

public sealed class PmcNemesisHistoryEntry
{
    public string CareerId { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string RaidId { get; set; } = string.Empty;
    public string Event { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public bool KilledPlayer { get; set; }
    public bool KilledByPlayer { get; set; }
    public DateTimeOffset OccurredUtc { get; set; } = DateTimeOffset.UtcNow;
}
