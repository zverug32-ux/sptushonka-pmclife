namespace PMC.Life.Server.Models;

/// <summary>
/// Root document for PMC Life persistent state.
/// Schema changes must be migrated and backed up before the version is advanced.
/// </summary>
public sealed class PopulationState
{
    public const int CurrentSchemaVersion = 7;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastWorldSimulationUtc { get; set; } = DateTimeOffset.UnixEpoch;

    public Dictionary<string, PmcCareer> Careers { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> SourceIndex { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, PmcRaidEvent> EventLedger { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, PmcRelationship> Relationships { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, PmcSquad> Squads { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, PmcPlayerWorldState> PlayerWorlds { get; set; } = new(StringComparer.Ordinal);
    public List<PmcWorldEvent> WorldEvents { get; set; } = [];
}
