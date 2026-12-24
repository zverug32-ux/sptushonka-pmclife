namespace PMC.Life.Server.Models;

/// <summary>
/// Persistent social group. Member careers remain independently identifiable and can outlive a squad.
/// </summary>
public sealed class PmcSquad
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Side { get; set; } = string.Empty;
    public string LeaderCareerId { get; set; } = string.Empty;
    public List<string> MemberCareerIds { get; set; } = [];
    public Dictionary<string, string> Roles { get; set; } = new(StringComparer.Ordinal);
    public double Cohesion { get; set; } = 50;
    public double Reputation { get; set; }
    public long SimulatedOperations { get; set; }
    public long SimulatedSurvivals { get; set; }
    public long SimulatedLosses { get; set; }
    public long SimulatedKills { get; set; }
    public long ObservedOperations { get; set; }
    public long ObservedSurvivals { get; set; }
    public long ObservedLosses { get; set; }
    public long ObservedKills { get; set; }
    public long ObservedPlayerKills { get; set; }
    public DateTimeOffset LastObservedUtc { get; set; } = DateTimeOffset.UnixEpoch;
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastActiveUtc { get; set; } = DateTimeOffset.UtcNow;
    public bool Disbanded { get; set; }
}
