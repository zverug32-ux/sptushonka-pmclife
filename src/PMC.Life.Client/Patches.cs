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
        PersistentPmcGroupPatch.Reset();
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
        PersistentPmcGroupPatch.Reset();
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
internal sealed class PersistentPmcGroupPatch : ModulePatch
{
    private static readonly Dictionary<string, (BotsGroup Group, int Number, int MemberCount)> Groups
        = new(StringComparer.OrdinalIgnoreCase);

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

            var wave = bot.SpawnProfileData?.SpawnParams?.ShallBeGroup;
            string zoneName = zone.NameZone ?? string.Empty;
            string profileGroupId = bot.Profile?.Info?.GroupId ?? string.Empty;
            string? key = PersistentPmcGroupKeyRules.Build(
                profileGroupId,
                wave?.Pointer ?? IntPtr.Zero,
                role.Value.ToString(),
                zoneName,
                wave?.Group == true
            );

            if (key is null)
                return true;

            int requestedTargetCount = wave?.Group == true
                ? Math.Max(1, wave.StartCount)
                : 1;

            if (Groups.TryGetValue(key, out var existing))
            {
                int memberCount = existing.MemberCount + 1;
                existing.Group.TargetMembersCount = Math.Max(
                    existing.Group.TargetMembersCount,
                    Math.Max(requestedTargetCount, memberCount)
                );
                Groups[key] = (existing.Group, existing.Number, memberCount);
                __result = existing.Group;

                string source = PersistentPmcGroupKeyRules.HasGroupId(profileGroupId)
                    ? $"persistent group {profileGroupId[..Math.Min(8, profileGroupId.Length)]}"
                    : $"spawn wave #{existing.Number}";
                Plugin.Trace($"PMC {source} joined native group #{existing.Number}: {bot.Profile?.Nickname} ({zoneName}, members {memberCount}).");
                return false;
            }

            var group = __instance.CreateNewGroup(bot, zone, true);
            if (group == null)
                return true;

            group.TargetMembersCount = requestedTargetCount;
            int number = ++_nextGroupNumber;
            Groups[key] = (group, number, 1);
            __result = group;

            string createdFrom = PersistentPmcGroupKeyRules.HasGroupId(profileGroupId)
                ? $"persistent group {profileGroupId[..Math.Min(8, profileGroupId.Length)]}"
                : $"spawn wave #{number}";
            Plugin.Trace($"PMC {createdFrom} created native group #{number}: {bot.Profile?.Nickname} ({zoneName}, target {requestedTargetCount}).");
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Report($"PMC group assignment failed; falling back to native SPT grouping: {ex.Message}");
            return true;
        }
    }
}
