using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Persistence/locking adapter for the pure deterministic world simulation engine.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class WorldSimulationService
{
    private readonly PopulationRepository _repository;

    public WorldSimulationService(PopulationRepository repository)
    {
        _repository = repository;
    }

    public (int DaysAdvanced, int SimulatedRaids) Advance(DateTimeOffset now)
    {
        lock (_repository.SyncRoot)
        {
            return WorldSimulationEngine.Advance(_repository.State, now);
        }
    }
}
