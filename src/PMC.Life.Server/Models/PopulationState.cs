namespace PMC.Life.Server.Models;

/// <summary>
/// Root document for PMC Life persistent state.
/// Keep schema changes explicit and add migrations before changing the version.
/// </summary>
public sealed class PopulationState
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public Dictionary<string, PmcCareer> Careers { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> SourceIndex { get; set; } = new(StringComparer.Ordinal);
}
