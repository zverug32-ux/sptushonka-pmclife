namespace PMC.Life.Server.Models;

/// <summary>
/// Persistent identity and career state for one simulated PMC.
/// Raid-specific runtime profile and inventory identifiers belong to an Encounter, not this model.
/// </summary>
public sealed class PmcCareer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string SourceNickname { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string Archetype { get; set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;

    public int Experience { get; set; }
    public int Level { get; set; } = 1;

    public long Raids { get; set; }
    public long Survived { get; set; }
    public long Deaths { get; set; }
    public long PmcKills { get; set; }

    public bool Retired { get; set; }
    public bool HasSpawned { get; set; }

    public string Head { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Feet { get; set; } = string.Empty;
    public string Hands { get; set; } = string.Empty;
    public string Voice { get; set; } = string.Empty;
}
