namespace PMC.Life.Server.Models;

/// <summary>
/// A durable career achievement awarded once when a progression condition is met.
/// </summary>
public sealed class PmcCareerMilestone
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTimeOffset AwardedUtc { get; set; } = DateTimeOffset.UtcNow;
}
