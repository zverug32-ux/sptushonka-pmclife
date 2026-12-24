using System.Reflection;
using System.Collections.Generic;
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
        PersistentPmcWaveGroupPatch.Reset();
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
    private static void Prefix()
    {
        PersistentPmcWaveGroupPatch.Reset();
        RaidActivity.WorldDisposed();
    }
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
/// Creates one native BotsGroup per SPT PMC spawn wave. SPT's default zone/side/role lookup can
/// merge separate PMC waves while earlier members are still activating; ShallBeGroupParams is
/// the stable per-wave key during that activation sequence.
/// </summary>
internal sealed class PersistentPmcWaveGroupPatch : ModulePatch
{
    private static readonly Dictionary<IntPtr, (ShallBeGroupParams Key, BotsGroup Group, int Number, WildSpawnType Role, string ZoneName)> Groups
        = new();

    private static int _nextGroupNumber;

    internal static void Reset()
    {
        Groups.Clear();
        _nextGroupNumber = 0;
    }

    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(BotSpawner), nameof(BotSpawner.GetGroupAndSetEnemies))!;

    [PatchPrefix]
    private static bool Prefix(BotSpawner __instance, BotOwner bot, BotZone zone, ref BotsGroup __result)
    {
        try
        {
            if (bot == null || zone == null)
                return true;

            var role = bot.Profile?.Info?.Settings?.Role;
            if (role is null || (role.Value != WildSpawnType.pmcUSEC && role.Value != WildSpawnType.pmcBEAR))
                return true;

            var squad = bot.SpawnProfileData?.SpawnParams?.ShallBeGroup;
            if (squad == null || !squad.Group)
                return true;

            IntPtr key = squad.Pointer;
            string zoneName = zone.NameZone ?? string.Empty;

            if (Groups.TryGetValue(key, out var existing)
                && existing.Role == role.Value
                && string.Equals(existing.ZoneName, zoneName, StringComparison.OrdinalIgnoreCase))
            {
                __result = existing.Group;
                Plugin.Trace($"PMC wave joined native group #{existing.Number}: {bot.Profile?.Nickname} ({zoneName}).");
                return false;
            }

            var group = __instance.CreateNewGroup(bot, zone, true);
            if (group == null)
                return true;

            group.TargetMembersCount = squad.StartCount;
            int number = ++_nextGroupNumber;
            Groups[key] = (squad, group, number, role.Value, zoneName);
            __result = group;
            Plugin.Trace($"PMC wave created native group #{number}: {bot.Profile?.Nickname} ({zoneName}, target {squad.StartCount}).");
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Report($"PMC wave grouping failed; falling back to native SPT grouping: {ex.Message}");
            return true;
        }
    }
}
