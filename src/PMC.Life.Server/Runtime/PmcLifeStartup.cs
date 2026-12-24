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
    private Harmony? _harmony;
    private int _observedPmcs;

    public PmcLifeStartup(
        ISptLogger<PmcLifeStartup> logger,
        PopulationRepository populationRepository
    )
    {
        _logger = logger;
        _populationRepository = populationRepository;
    }

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        await _populationRepository.LoadAsync(cancellationToken);

        _harmony = new Harmony("com.zverug32.pmclife.server");

        if (!BotGenerationPatch.TryInstall(_harmony, OnPmcGenerated))
        {
            _harmony.UnpatchSelf();
            _harmony = null;
            _logger.Warning("[PMC Life] SPT 5.0 PMC generation hook was not found. Native bot generation remains unchanged.");
            return;
        }

        _logger.Info(
            $"[PMC Life] Initialized. Population records: {_populationRepository.State.Careers.Count}. PMC generation observer installed."
        );
    }

    private void OnPmcGenerated(BotBase bot, BotGenerationDetails details)
    {
        int count = Interlocked.Increment(ref _observedPmcs);

        if (count <= 3)
        {
            string nickname = bot.Info?.Nickname ?? "unknown";
            string side = bot.Info?.Side ?? "unknown";
            string map = details.Location ?? "unknown";

            _logger.Info($"[PMC Life] Observed PMC #{count}: {nickname} ({side}) on {map}.");
        }
    }

    public void Dispose()
    {
        BotGenerationPatch.Clear();
        _harmony?.UnpatchSelf();
        _harmony = null;
    }
}
