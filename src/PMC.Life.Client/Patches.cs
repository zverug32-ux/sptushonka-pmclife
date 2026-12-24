using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace PMC.Life.Client;

internal sealed class RaidStartedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted))!;

    [PatchPostfix]
    private static void Postfix(GameWorld __instance)
    {
        if (__instance.MainPlayer?.IsYourPlayer != true) return;
        RaidActivity.Start(__instance, Guid.NewGuid().ToString("N"));
        __instance.gameObject.AddComponent<RaidObserverComponent>();
    }
}

internal sealed class PlayerRegisteredPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GameWorld), nameof(GameWorld.RegisterPlayer), new[] { typeof(IPlayer) })!;

    [PatchPostfix]
    private static void Postfix(IPlayer __0) => RaidActivity.PlayerRegistered(__0);
}

internal sealed class PlayerUnregisteredPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GameWorld), nameof(GameWorld.UnregisterPlayer), new[] { typeof(IPlayer) })!;

    [PatchPrefix]
    private static void Prefix(IPlayer __0) => RaidActivity.PlayerUnregistered(__0);
}

internal sealed class WorldDisposedPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GameWorld), nameof(GameWorld.Dispose))!;

    [PatchPrefix]
    private static void Prefix() => RaidActivity.WorldDisposed();
}

internal sealed class PlayerKilledPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(Player), nameof(Player.OnBeenKilledByAggressor))!;

    [PatchPrefix]
    private static void Prefix(Player __instance, IPlayer aggressor) =>
        RaidActivity.PlayerKilled(__instance, aggressor);
}
