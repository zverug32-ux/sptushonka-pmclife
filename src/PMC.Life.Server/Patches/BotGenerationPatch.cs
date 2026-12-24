using System.Reflection;
using HarmonyLib;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;

namespace PMC.Life.Server.Patches;

/// <summary>
/// Observes the native SPT 5.0 PMC generation entry point.
/// This first patch is observational only: it does not change bot identity, gear or runtime IDs.
/// </summary>
internal static class BotGenerationPatch
{
    private static Action<BotBase, BotGenerationDetails, MongoId>? _onGenerated;

    public static bool TryInstall(Harmony harmony, Action<BotBase, BotGenerationDetails, MongoId> onGenerated)
    {
        MethodInfo? target = AccessTools.Method(
            typeof(BotGenerator),
            nameof(BotGenerator.PrepareAndGenerateBot),
            [typeof(MongoId), typeof(BotGenerationDetails)]
        );

        if (target?.ReturnType != typeof(BotBase))
        {
            return false;
        }

        _onGenerated = onGenerated;
        harmony.Patch(
            target,
            postfix: new HarmonyMethod(typeof(BotGenerationPatch), nameof(AfterGenerated))
        );

        return true;
    }

    private static void AfterGenerated(BotBase __result, MongoId sessionId, BotGenerationDetails botGenerationDetails)
    {
        if (__result is null || !botGenerationDetails.IsPmc || botGenerationDetails.IsPlayerScav)
        {
            return;
        }

        _onGenerated?.Invoke(__result, botGenerationDetails, sessionId);
    }

    public static void Clear()
    {
        _onGenerated = null;
    }
}
