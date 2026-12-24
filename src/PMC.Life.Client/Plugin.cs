using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using SPTushonka.Reflection.Patching;

namespace PMC.Life.Client;

[BepInPlugin("com.pmclife.client", "PMC Life Client", "0.3.5")]
[BepInDependency("com.sptushonka.core")]
public sealed class Plugin : BasePlugin
{
    private static ManualLogSource? _logger;
    internal static void Trace(string message) => _logger?.LogInfo("[PMC Life] " + message);
    internal static void Report(string message) => _logger?.LogWarning("[PMC Life] " + message);

    public override void Load()
    {
        _logger = Log;
        AddComponent<PmcNetworkOverlay>();
        EnablePatch(new RaidStartedPatch());
        EnablePatch(new PlayerRegisteredPatch());
        EnablePatch(new PlayerUnregisteredPatch());
        EnablePatch(new WorldDisposedPatch());
        EnablePatch(new PlayerKilledPatch());
        EnablePatch(new PersistentPmcWaveGroupPatch());
        ModulePatch.Summarise("PMC Life Client");
        Trace("IL2CPP client observer loaded. Waiting for raid start.");
        Trace("PMC Network interface ready. Press Pause in game to open it.");
    }

    private static void EnablePatch(ModulePatch patch)
    {
        try { patch.Enable(); }
        catch (Exception ex) { Report($"Could not enable {patch.GetType().Name}: {ex}"); }
    }
}
