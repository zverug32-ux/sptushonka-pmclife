namespace PMC.Life.Server.Models;

/// <summary>
/// Directional relationship state stored under a canonical, sorted career-pair key.
/// </summary>
public sealed class PmcRelationship
{
    public string CareerAId { get; set; } = string.Empty;
    public string CareerBId { get; set; } = string.Empty;
    public long SharedRaids { get; set; }
    public long ObservedSharedRaids { get; set; }
    public long SimulatedSharedRaids { get; set; }
    public long KillsByA { get; set; }
    public long KillsByB { get; set; }
    public double Affinity { get; set; }
    public double Rivalry { get; set; }
    public DateTimeOffset FirstInteractionUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastInteractionUtc { get; set; } = DateTimeOffset.UtcNow;
}
