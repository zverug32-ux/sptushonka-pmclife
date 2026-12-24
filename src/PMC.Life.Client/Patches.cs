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


/// <summary>
/// Reuses an active native SPT BotsGroup when a returning PMC carries the same persistent profile GroupId.
/// SPT's default group lookup is primarily zone/side/role based; this bridge lets PMC Life's stable squad
/// identity participate in the native group lookup without replacing SAIN or constructing custom AI.
/// </summary>
internal sealed class PersistentSquadGroupPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(BotSpawner), nameof(BotSpawner.GetGroupAndSetEnemies))!;

    [PatchPrefix]
    private static bool Prefix(BotOwner bot, BotZone zone, ref BotsGroup __result)
    {
        try
        {
            string? groupId = bot?.Profile?.Info?.GroupId;
            if (string.IsNullOrWhiteSpace(groupId) || zone == null)
                return true;

            if (!BotSpawner.Groups.TryGetValue(groupId, out BotsGroup group) || group == null || !group.IsActive)
                return true;

            if (group.BotZone == null
                || !string.Equals(group.BotZone.NameZone, zone.NameZone, StringComparison.OrdinalIgnoreCase))
                return true;

            __result = group;
            Plugin.Trace($"Persistent squad group reused: {groupId} ({zone.NameZone}).");
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Report($"Persistent squad group lookup failed; using native SPT grouping: {ex.Message}");
            return true;
        }
    }
}
