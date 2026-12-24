using SPTarkov.Server.Core.Models.Utils;

namespace PMC.Life.Server.Models;

public sealed class PmcLifeDashboardRequest : IRequestData
{
    public string Query { get; set; } = string.Empty;
    public string CareerId { get; set; } = string.Empty;
    public int Offset { get; set; }
    public int Limit { get; set; } = 50;
}
