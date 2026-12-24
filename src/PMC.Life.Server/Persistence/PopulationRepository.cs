using System.Reflection;
using System.Text.Json;
using PMC.Life.Server.Models;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;

namespace PMC.Life.Server.Persistence;

[Injectable(InjectionType.Singleton)]
public sealed class PopulationRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly ModHelper _modHelper;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private string? _populationPath;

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

        if (State.SchemaVersion != PopulationState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Unsupported PMC Life schema {State.SchemaVersion}; expected {PopulationState.CurrentSchemaVersion}."
            );
        }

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
            State.UpdatedUtc = DateTimeOffset.UtcNow;

            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 16 * 1024,
                options: FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, State, JsonOptions, cancellationToken);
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
}
