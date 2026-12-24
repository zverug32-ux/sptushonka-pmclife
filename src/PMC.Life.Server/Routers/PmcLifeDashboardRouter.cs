using System.Text;
using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Utils;

namespace PMC.Life.Server.Routers;

/// <summary>
/// Read-only JSON endpoints consumed by the bundled local dashboard.
/// GET is intentional: SPT 5 shuffles every POST/PUT body before routing.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.Routers)]
public sealed class PmcLifeDashboardRouter : DynamicRouter
{
    public PmcLifeDashboardRouter(
        JsonUtil jsonUtil,
        PmcLifeDashboardService dashboardService
    )
        : base(
            jsonUtil,
            [
                new RouteAction<EmptyRequestData>(
                    "/pmclife/dashboard",
                    (url, info, sessionId, output, cancellationToken) =>
                    {
                        var request = ParseDashboardRequest(url);
                        return ValueTask.FromResult(
                            jsonUtil.Serialize(dashboardService.GetOverview(request)) ?? "{}"
                        );
                    }
                ),
                new RouteAction<EmptyRequestData>(
                    "/pmclife/squads",
                    (url, info, sessionId, output, cancellationToken) =>
                    {
                        return ValueTask.FromResult(
                            jsonUtil.Serialize(dashboardService.GetSquadRankings()) ?? "[]"
                        );
                    }
                ),
                new RouteAction<EmptyRequestData>(
                    "/pmclife/nemesis",
                    (url, info, sessionId, output, cancellationToken) =>
                    {
                        return ValueTask.FromResult(
                            jsonUtil.Serialize(dashboardService.GetNemesis(sessionId.ToString())) ?? "{}"
                        );
                    }
                ),
                new RouteAction<EmptyRequestData>(
                    "/pmclife/world-events",
                    (url, info, sessionId, output, cancellationToken) =>
                    {
                        return ValueTask.FromResult(
                            jsonUtil.Serialize(dashboardService.GetWorldEvents()) ?? "[]"
                        );
                    }
                ),
                new RouteAction<EmptyRequestData>(
                    "/pmclife/career",
                    (url, info, sessionId, output, cancellationToken) =>
                    {
                        var careerId = GetRouteValue(url, "career");
                        return ValueTask.FromResult(
                            jsonUtil.Serialize(dashboardService.GetCareer(careerId)) ?? "null"
                        );
                    }
                ),
            ]
        )
    {
    }

    private static PmcLifeDashboardRequest ParseDashboardRequest(string url)
    {
        var segments = url.Split('/', StringSplitOptions.RemoveEmptyEntries);
        int routeIndex = Array.IndexOf(segments, "dashboard");

        int offset = ReadIntSegment(segments, routeIndex + 1, 0);
        int limit = ReadIntSegment(segments, routeIndex + 2, 50);
        string query = routeIndex >= 0 && routeIndex + 3 < segments.Length
            ? DecodeBase64Url(segments[routeIndex + 3])
            : string.Empty;

        return new PmcLifeDashboardRequest
        {
            Query = query,
            Offset = offset,
            Limit = limit,
        };
    }

    private static int ReadIntSegment(string[] segments, int index, int fallback)
    {
        return index >= 0 && index < segments.Length && int.TryParse(segments[index], out int value)
            ? value
            : fallback;
    }

    private static string GetRouteValue(string url, string routeName)
    {
        var segments = url.Split('/', StringSplitOptions.RemoveEmptyEntries);
        int routeIndex = Array.IndexOf(segments, routeName);

        return routeIndex >= 0 && routeIndex + 1 < segments.Length
            ? segments[routeIndex + 1]
            : string.Empty;
    }

    private static string DecodeBase64Url(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length % 4 == 1)
        {
            return string.Empty;
        }

        string base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
        }
        catch (FormatException)
        {
            return string.Empty;
        }
    }
}
