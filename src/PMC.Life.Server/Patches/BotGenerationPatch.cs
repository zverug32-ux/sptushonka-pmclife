using System.Reflection;
using HarmonyLib;
using SPTarkov.Server.Core.Generators.Bot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;

namespace PMC.Life.Server.Patches;

/// <summary>
/// Hooks the native SPT 5.0 PMC generation entry point. The callback may assign a persistent
/// profile GroupId before the bot is handed back to the spawner, but never changes TeamId, side or gear.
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
