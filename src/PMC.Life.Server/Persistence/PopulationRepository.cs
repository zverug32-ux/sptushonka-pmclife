using System.Text.Json;
using PMC.Life.Server.Models;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;

namespace PMC.Life.Server.Persistence;

[Injectable(InjectionType.Singleton)]
public sealed class PopulationRepository : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly ModHelper _modHelper;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    internal object SyncRoot { get; } = new();
    private string? _populationPath;
    private FileStream? _ownershipLock;

    public PopulationState State { get; private set; } = new();

    public PopulationRepository(ModHelper modHelper)
    {
        _modHelper = modHelper;
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        string modDirectory = _modHelper.GetAbsolutePathToModFolder(typeof(PopulationRepository).Assembly);
        string dataDirectory = Path.Combine(modDirectory, "Data");
        Directory.CreateDirectory(dataDirectory);

        // Prevent two server processes from writing the same population directory.
        _ownershipLock = new FileStream(
            Path.Combine(dataDirectory, "population.lock"),
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None
        );

        _populationPath = Path.Combine(dataDirectory, "population.json");

        if (File.Exists(_populationPath))
        {
            string json = await File.ReadAllTextAsync(_populationPath, cancellationToken);
            State = JsonSerializer.Deserialize<PopulationState>(json, JsonOptions)
                ?? throw new InvalidDataException("PMC Life population file is empty or invalid.");
        }
        else
        {
            State = new PopulationState();
        }

        if (State.SchemaVersion >= 1 && State.SchemaVersion < PopulationState.CurrentSchemaVersion)
        {
            int previousVersion = State.SchemaVersion;
            string backupPath = _populationPath + $".schema-v{previousVersion}.bak";
            if (!File.Exists(backupPath))
            {
                File.Copy(_populationPath, backupPath, overwrite: false);
            }

            State.EventLedger ??= new Dictionary<string, PmcRaidEvent>(StringComparer.Ordinal);
            State.Relationships ??= new Dictionary<string, PmcRelationship>(StringComparer.Ordinal);
            State.Squads ??= new Dictionary<string, PmcSquad>(StringComparer.Ordinal);
            State.PlayerWorlds ??= new Dictionary<string, PmcPlayerWorldState>(StringComparer.Ordinal);
            if (State.LastWorldSimulationUtc <= DateTimeOffset.UnixEpoch)
            {
                State.LastWorldSimulationUtc = DateTimeOffset.UtcNow;
            }

            State.SchemaVersion = PopulationState.CurrentSchemaVersion;
            await SaveAsync(cancellationToken);
        }
        else if (State.SchemaVersion != PopulationState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Unsupported PMC Life schema {State.SchemaVersion}; expected {PopulationState.CurrentSchemaVersion}. Existing data was not modified."
            );
        }

        State.PlayerWorlds ??= new Dictionary<string, PmcPlayerWorldState>(StringComparer.Ordinal);
        State.WorldEvents ??= [];

        if (!File.Exists(_populationPath))
        {
            await SaveAsync(cancellationToken);
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (_populationPath is null)
        {
            throw new InvalidOperationException("Population repository has not been initialized.");
        }

        await _saveGate.WaitAsync(cancellationToken);
        string temporaryPath = _populationPath + ".tmp";

        try
        {
            byte[] snapshot;
            lock (SyncRoot)
            {
                State.UpdatedUtc = DateTimeOffset.UtcNow;
                snapshot = JsonSerializer.SerializeToUtf8Bytes(State, JsonOptions);
            }

            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16 * 1024,
                options: FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(snapshot, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _populationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }

            _saveGate.Release();
        }
    }

    public void Dispose()
    {
        _ownershipLock?.Dispose();
        _ownershipLock = null;
    }
}
