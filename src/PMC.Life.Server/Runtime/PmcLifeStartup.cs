using HarmonyLib;
using PMC.Life.Server.Patches;
using PMC.Life.Server.Persistence;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;

namespace PMC.Life.Server.Runtime;

[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public sealed class PmcLifeStartup : IOnLoad, IDisposable
{
    private readonly ISptLogger<PmcLifeStartup> _logger;
    private readonly PopulationRepository _populationRepository;
    private readonly PopulationService _populationService;

    private Harmony? _harmony;
    private Timer? _checkpointTimer;
    private int _observedPmcs;
    private int _checkpointRunning;

    public PmcLifeStartup(
        ISptLogger<PmcLifeStartup> logger,
        PopulationRepository populationRepository,
        PopulationService populationService
    )
    {
        _logger = logger;
        _populationRepository = populationRepository;
        _populationService = populationService;
    }

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        await _populationRepository.LoadAsync(cancellationToken);
        _populationService.RebuildIndex();
        int seededCareers = _populationService.SeedFromNamePools();
        if (seededCareers > 0)
        {
            await _populationRepository.SaveAsync(cancellationToken);
        }

        _harmony = new Harmony("com.zverug32.pmclife.server");

        if (!BotGenerationPatch.TryInstall(_harmony, OnPmcGenerated))
        {
            _harmony.UnpatchSelf();
            _harmony = null;
            _logger.Warning("[PMC Life] SPT 5.0 PMC generation hook was not found. Native bot generation remains unchanged.");
            return;
        }

        _checkpointTimer = new Timer(
            Checkpoint,
            null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(30)
        );

        _logger.Info(
            $"[PMC Life] Initialized. Persistent careers: {_populationRepository.State.Careers.Count} ({seededCareers} new callsigns seeded). PMC identity observer installed."
        );
    }

    private void OnPmcGenerated(BotBase bot, BotGenerationDetails details)
    {
        try
        {
            bool shouldSave = _populationService.ObserveGenerated(bot);
            if (shouldSave)
            {
                SaveImmediately();
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] Could not update a generated PMC career. Native bot data was retained. {ex}");
            return;
        }

        int count = Interlocked.Increment(ref _observedPmcs);
        if (count <= 3)
        {
            string nickname = bot.Info?.Nickname ?? "unknown";
            string side = bot.Info?.Side ?? "unknown";
            string map = details.Location ?? "unknown";
            _logger.Info($"[PMC Life] Observed PMC #{count}: {nickname} ({side}) on {map}.");
        }
    }

    private void Checkpoint(object? state)
    {
        if (Interlocked.Exchange(ref _checkpointRunning, 1) != 0)
        {
            return;
        }

        _ = SaveCheckpointAsync();
    }

    private async Task SaveCheckpointAsync()
    {
        try
        {
            await _populationRepository.SaveAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] Population checkpoint failed; in-memory changes are retained. {ex}");
        }
        finally
        {
            Interlocked.Exchange(ref _checkpointRunning, 0);
        }
    }

    private void SaveImmediately()
    {
        try
        {
            _populationRepository.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] Could not immediately persist a new PMC career. {ex}");
        }
    }

    public void Dispose()
    {
        _checkpointTimer?.Dispose();
        _checkpointTimer = null;

        SaveImmediately();

        BotGenerationPatch.Clear();
        _harmony?.UnpatchSelf();
        _harmony = null;
    }
}
