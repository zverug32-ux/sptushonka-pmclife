using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Utils;

namespace PMC.Life.Server.Routers;

/// <summary>
/// Read-only JSON endpoints consumed by the bundled local dashboard.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.Routers)]
public sealed class PmcLifeDashboardRouter : StaticRouter
{
    public PmcLifeDashboardRouter(
        JsonUtil jsonUtil,
        PmcLifeDashboardService dashboardService
    )
        : base(
            jsonUtil,
            [
                new RouteAction<PmcLifeDashboardRequest>(
                    "/pmclife/dashboard",
                    (url, info, sessionId, output, cancellationToken) =>
                        ValueTask.FromResult(jsonUtil.Serialize(dashboardService.GetOverview(info)) ?? "{}")
                ),
                new RouteAction<PmcLifeDashboardRequest>(
                    "/pmclife/career",
                    (url, info, sessionId, output, cancellationToken) =>
                        ValueTask.FromResult(jsonUtil.Serialize(dashboardService.GetCareer(info.CareerId)) ?? "null")
                ),
            ]
        )
    {
    }
}
