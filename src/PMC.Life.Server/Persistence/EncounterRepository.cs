using System.Security.Cryptography;
using System.Text.Json;
using PMC.Life.Server.Models;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;

namespace PMC.Life.Server.Persistence;

/// <summary>
/// One JSON file per live encounter alias. This keeps high-frequency bot generation
/// from rewriting the full population document for every PMC spawn.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class EncounterRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
    };

    private readonly ModHelper _modHelper;
    private readonly ISptLogger<EncounterRepository> _logger;
    private readonly Dictionary<int, PmcEncounter> _encounters = new();
    private string? _directory;

    public EncounterRepository(ModHelper modHelper, ISptLogger<EncounterRepository> logger)
    {
        _modHelper = modHelper;
        _logger = logger;
    }

    public IReadOnlyDictionary<int, PmcEncounter> Encounters => _encounters;

    public void Load()
    {
        string modDirectory = _modHelper.GetAbsolutePathToModFolder(typeof(EncounterRepository).Assembly);
        _directory = Path.Combine(modDirectory, "Data", "encounters");
        Directory.CreateDirectory(_directory);

        foreach (string file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            try
            {
                var encounter = JsonSerializer.Deserialize<PmcEncounter>(File.ReadAllText(file), JsonOptions);
                if (
                    encounter is null
                    || encounter.AccountId is < 1_500_000_000 or >= 2_000_000_000
                    || Path.GetFileNameWithoutExtension(file) != encounter.AccountId.ToString()
                    || string.IsNullOrWhiteSpace(encounter.CareerId)
                    || !SPTarkov.Server.Core.Models.Common.MongoId.IsValidMongoId(encounter.SessionId)
                    || !SPTarkov.Server.Core.Models.Common.MongoId.IsValidMongoId(encounter.RuntimeProfileId)
                )
                {
                    throw new InvalidDataException("Encounter data failed validation.");
                }

                if (!_encounters.TryAdd(encounter.AccountId, encounter))
                {
                    throw new InvalidDataException($"Duplicate encounter account ID {encounter.AccountId}.");
                }
            }
            catch (Exception ex)
            {
                _logger.Warning($"[PMC Life] Ignoring unreadable encounter file {Path.GetFileName(file)}: {ex.Message}");
            }
        }
    }

    public void Save(PmcEncounter encounter)
    {
        if (_directory is null)
        {
            throw new InvalidOperationException("Encounter repository has not been initialized.");
        }

        string path = Path.Combine(_directory, encounter.AccountId + ".json");
        string temporaryPath = path + ".tmp";
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(encounter, JsonOptions);

        try
        {
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, path, overwrite: true);
            _encounters[encounter.AccountId] = encounter;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    /// <summary>
    /// Repairs the two-file commit boundary between population state and encounter files.
    /// The population event ledger is authoritative if a process stopped after saving it
    /// but before updating the per-encounter file.
    /// </summary>
    public int Reconcile(PopulationState state)
    {
        int repaired = 0;
        var outcomes = state.EventLedger.Values
            .Where(item => item.EventType == "RaidOutcome" && item.EncounterAccountId > 0)
            .GroupBy(item => item.EncounterAccountId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(item => item.OccurredUtc).First());

        foreach (var encounter in _encounters.Values.ToArray())
        {
            if (state.Careers.TryGetValue(encounter.CareerId, out var career))
            {
                if (!career.HasSpawned)
                {
                    career.HasSpawned = true;
                    career.FirstSpawnUtc = encounter.GeneratedUtc;
                    career.LastSeenUtc = encounter.GeneratedUtc;
                    repaired++;
                }
                else if (career.FirstSpawnUtc <= DateTimeOffset.UnixEpoch)
                {
                    career.FirstSpawnUtc = career.LastSeenUtc > DateTimeOffset.UnixEpoch
                        ? career.LastSeenUtc
                        : encounter.GeneratedUtc;
                    repaired++;
                }
            }

            if (
                outcomes.TryGetValue(encounter.AccountId, out var outcome)
                && !encounter.OutcomeApplied
            )
            {
                encounter.OutcomeApplied = true;
                encounter.Outcome = outcome.Outcome;
                encounter.EndedUtc = outcome.OccurredUtc;
                Save(encounter);
                repaired++;
            }
        }

        return repaired;
    }

    public int Prune(DateTimeOffset now, TimeSpan retention)
    {
        if (_directory is null)
        {
            throw new InvalidOperationException("Encounter repository has not been initialized.");
        }

        int removed = 0;
        foreach (var encounter in _encounters.Values.ToArray())
        {
            if (now - encounter.GeneratedUtc <= retention)
            {
                continue;
            }

            _encounters.Remove(encounter.AccountId);
            string path = Path.Combine(_directory, encounter.AccountId + ".json");
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            removed++;
        }

        return removed;
    }

    public static int AllocateAccountId(HashSet<int> allocated)
    {
        int accountId;
        do
        {
            accountId = RandomNumberGenerator.GetInt32(1_500_000_000, 2_000_000_000);
        } while (!allocated.Add(accountId));

        return accountId;
    }

    public static string NewProfileId(HashSet<string> allocated)
    {
        string id;
        do
        {
            id = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
        } while (!allocated.Add(id));

        return id;
    }
}
