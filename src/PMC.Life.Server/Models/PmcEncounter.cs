namespace PMC.Life.Server.Models;

/// <summary>
/// A temporary EFT-facing alias for one spawn of a persistent PMC career.
/// A new alias is allocated for every generated encounter; the career identity remains stable.
/// </summary>
public sealed class PmcEncounter
{
    public int AccountId { get; set; }
    public string CareerId { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
    public string RuntimeProfileId { get; set; } = string.Empty;
    public string Map { get; set; } = string.Empty;
    public string SptGroupId { get; set; } = string.Empty;
    public bool IsNemesis { get; set; }
    public DateTimeOffset GeneratedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastActivityReportUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public int GeneratedLevel { get; set; } = 1;
    public int GeneratedExperience { get; set; }
    public int GeneratedPrestige { get; set; }
    public string EquipmentJson { get; set; } = string.Empty;
    public string CustomizationJson { get; set; } = string.Empty;
    public string CustomizationStash { get; set; } = string.Empty;
    public string RaidId { get; set; } = string.Empty;
    public int LastReportedActiveSeconds { get; set; }
    public int LastReportedExperienceGained { get; set; }
    public int LastReportedPmcKills { get; set; }
    public int LastReportedScavKills { get; set; }
    public int LastReportedUsecKills { get; set; }
    public int LastReportedBearKills { get; set; }
    public bool LastReportedDied { get; set; }
    public bool LastReportedExtracted { get; set; }
    public bool LastReportedFinished { get; set; }
    public bool LastReportedKilledByPlayer { get; set; }
    public bool LastReportedKilledPlayer { get; set; }
    public bool LastReportedNearExtract { get; set; }
    public long LastReportedLootValue { get; set; }
    public bool OutcomeApplied { get; set; }
    public string Outcome { get; set; } = "Unknown";
    public DateTimeOffset? EndedUtc { get; set; }
}
