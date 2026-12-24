using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using EFT;
using HarmonyLib;

namespace PMC.Life.Client;

[BepInPlugin("com.pmclife.client", "PMC Life Client", "0.1.0")]
[BepInDependency("com.SPT.core", BepInDependency.DependencyFlags.HardDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private Harmony? _harmony;
    private static ManualLogSource? _log;

    internal static void Trace(string message) => _log?.LogInfo("[PMC Life] " + message);
    internal static void Report(string message) => _log?.LogWarning("[PMC Life] " + message);

    private void Awake()
    {
        _log = Logger;
        try
        {
            MethodInfo? start = AccessTools.Method(typeof(GameWorld), nameof(GameWorld.OnGameStarted));
            MethodInfo? register = AccessTools.Method(typeof(GameWorld), nameof(GameWorld.RegisterPlayer), [typeof(IPlayer)]);
            MethodInfo? unregister = AccessTools.Method(typeof(GameWorld), nameof(GameWorld.UnregisterPlayer), [typeof(IPlayer)]);
            MethodInfo? dispose = AccessTools.Method(typeof(GameWorld), nameof(GameWorld.Dispose), Type.EmptyTypes);
            MethodInfo? killed = AccessTools.Method(typeof(Player), nameof(Player.OnBeenKilledByAggressor));

            if (start is null || register is null || unregister is null || dispose is null || killed is null)
            {
                throw new MissingMethodException("One or more SPT 5.0 raid observation hooks were not found.");
            }

            _harmony = new Harmony("com.pmclife.client");
            _harmony.Patch(start, postfix: new HarmonyMethod(typeof(Plugin), nameof(GameStarted)));
            _harmony.Patch(register, postfix: new HarmonyMethod(typeof(RaidActivity), nameof(PlayerRegistered)));
            _harmony.Patch(unregister, prefix: new HarmonyMethod(typeof(RaidActivity), nameof(PlayerUnregistered)));
            _harmony.Patch(dispose, prefix: new HarmonyMethod(typeof(RaidActivity), nameof(WorldDisposed)));
            _harmony.Patch(killed, prefix: new HarmonyMethod(typeof(RaidActivity), nameof(PlayerKilled)));

            Trace("Client observer loaded. Waiting for raid start.");
        }
        catch (Exception ex)
        {
            _harmony?.UnpatchSelf();
            _harmony = null;
            Report("Client observer could not install its SPT hooks: " + ex);
        }
    }

    private void Update()
    {
        RaidActivity.Tick();
    }

    private void OnDestroy()
    {
        RaidActivity.End();
        _harmony?.UnpatchSelf();
        _harmony = null;
    }

    private static void GameStarted(GameWorld __instance)
    {
        if (__instance.MainPlayer?.IsYourPlayer != true)
        {
            return;
        }

        RaidActivity.Start(__instance, Guid.NewGuid().ToString("N"));
    }
}
