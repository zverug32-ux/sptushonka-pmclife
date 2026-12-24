using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;

namespace PMC.Life.Server;

public sealed class ModMetadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "com.zverug32.pmclife";
    public string Name { get; init; } = "PMC Life";
    public string Author { get; init; } = "zverug32-ux";
    public List<string>? Contributors { get; init; }
    public Version Version { get; init; } = new("0.13.3");
    public Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, Range>? ModDependencies { get; init; } =
        new() { ["com.harmonyzt.botcallsigns"] = new(">=3.0.0 <4.0.0") };
    public string? Url { get; init; } = "https://github.com/zverug32-ux/sptushonka-pmclife";
    public string License { get; init; } = "UNLICENSED";

    public string? WWWRootUrl { get; init; } = "pmclife-files";
    public string? HomePage { get; init; } = "/pmclife-files/index.html";
    public string? HomePageDescription { get; init; } = "View persistent PMC careers, encounters and population activity.";
}
