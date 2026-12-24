using HarmonyLib;
using PMC.Life.Server.Patches;
using PMC.Life.Server.Runtime;
using PMC.Life.Server.Persistence;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Bots;

namespace PMC.Life.Server.Runtime;

[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public sealed class PmcLifeStartup : IOnLoad, IDisposable
{
    private readonly ISptLogger<PmcLifeStartup> _logger;
    private readonly PopulationRepository _populationRepository;
    private readonly PopulationService _populationService;
    private readonly EncounterRepository _encounterRepository;
    private readonly WorldSimulationService _worldSimulationService;
    private readonly PmcProfileService _profileService;
    private readonly SquadService _squadService;

    private Harmony? _harmony;
    private Timer? _checkpointTimer;
    private int _generatedPmcs;
    private int _checkpointRunning;

    public PmcLifeStartup(
        ISptLogger<PmcLifeStartup> logger,
        PopulationRepository populationRepository,
        PopulationService populationService,
        EncounterRepository encounterRepository,
        WorldSimulationService worldSimulationService,
        PmcProfileService profileService,
        SquadService squadService
    )
    {
        _logger = logger;
        _populationRepository = populationRepository;
        _populationService = populationService;
        _encounterRepository = encounterRepository;
        _worldSimulationService = worldSimulationService;
        _profileService = profileService;
        _squadService = squadService;
    }

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        await _populationRepository.LoadAsync(cancellationToken);
        _encounterRepository.Load();
        int reconciledEncounters = _encounterRepository.Reconcile(_populationRepository.State);
        _populationService.RebuildIndex();
        int identityChanges = _populationService.InitializeIdentities();
        int seededCareers = _populationService.SeedFromNamePools();
        int prunedEncounters = _populationService.PruneOldEncounters(DateTimeOffset.UtcNow);
        int squadRepairs = _squadService.Repair();
        var simulation = _worldSimulationService.Advance(DateTimeOffset.UtcNow);

        if (reconciledEncounters > 0 || identityChanges > 0 || seededCareers > 0 || squadRepairs > 0 || simulation.DaysAdvanced > 0)
        {
            await _populationRepository.SaveAsync(cancellationToken);
        }

        if (prunedEncounters > 0)
        {
            _logger.Info($"[PMC Life] Pruned {prunedEncounters} expired encounter aliases.");
        }

        if (simulation.SimulatedRaids > 0)
        {
            _logger.Info($"[PMC Life] World simulation advanced {simulation.DaysAdvanced} day(s): {simulation.SimulatedRaids} off-screen raids.");
        }

        _harmony = new Harmony("com.zverug32.pmclife.server");

        if (!BotGenerationPatch.TryInstall(_harmony, OnPmcGenerated))
        {
            _harmony.UnpatchSelf();
            _harmony = null;
            _logger.Warning("[PMC Life] SPT 5.0 PMC generation hook was not found. Native bot generation remains unchanged.");
            return;
        }

        if (ProfilePatch.TryInstall(_harmony, _profileService))
        {
            _logger.Info("[PMC Life] Native PMC profile search and view integration installed.");
        }
        else
        {
            _logger.Warning("[PMC Life] Native profile search/view hooks were not found. Persistent generation remains enabled.");
        }

        _checkpointTimer = new Timer(
            Checkpoint,
            null,
            TimeSpan.FromSeconds(30),
            TimeSpan.FromSeconds(30)
        );

        _logger.Info(
            $"[PMC Life] Initialized. Persistent careers: {_populationRepository.State.Careers.Count} ({seededCareers} new callsigns seeded; {identityChanges} identities repaired). Encounters loaded: {_encounterRepository.Encounters.Count} ({reconciledEncounters} reconciled); squads: {_populationRepository.State.Squads.Count}. PMC identity observer installed."
        );
    }

    private void OnPmcGenerated(BotBase bot, BotGenerationDetails details, MongoId sessionId)
    {
        try
        {
            string sessionKey = sessionId.ToString();
            bool shouldSave = _populationService.RecordGenerated(bot, details, sessionId);
            string side = bot.Info?.Side ?? string.Empty;
            string nickname = bot.Info?.Nickname ?? string.Empty;
            bool squadChanged = !string.IsNullOrWhiteSpace(side)
                && !string.IsNullOrWhiteSpace(nickname)
                && _squadService.AssignIfEligible(side, nickname, bot.Info?.GroupId, sessionKey);

            bool persistentGroupAssigned = !string.IsNullOrWhiteSpace(side)
                && !string.IsNullOrWhiteSpace(nickname)
                && _squadService.TryAssignPersistentGroupId(bot, sessionKey);
            if (persistentGroupAssigned)
            {
                if (bot.Aid is int accountId && bot.Info?.GroupId is string groupId)
                    _populationService.UpdateEncounterGroupId(accountId, sessionKey, groupId);

                squadChanged |= _squadService.AssignIfEligible(
                    side,
                    nickname,
                    bot.Info?.GroupId,
                    sessionKey
                );
            }

            if (shouldSave || squadChanged || persistentGroupAssigned)
            {
                SaveImmediately();
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] Could not update a generated PMC career. Native bot data was retained. {ex}");
            return;
        }

        int count = Interlocked.Increment(ref _generatedPmcs);
        if (count <= 3)
        {
            string nickname = bot.Info?.Nickname ?? "unknown";
            string side = bot.Info?.Side ?? "unknown";
            string map = details.Location ?? "unknown";
            _logger.Info($"[PMC Life] Generated PMC #{count}: {nickname} ({side}) on {map}; encounter AID={bot.Aid}.");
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
        ProfilePatch.Clear();
        _harmony?.UnpatchSelf();
        _harmony = null;
    }
}
