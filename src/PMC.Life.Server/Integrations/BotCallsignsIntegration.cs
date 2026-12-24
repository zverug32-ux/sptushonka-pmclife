using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PMC.Life.Server.Models;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace PMC.Life.Server.Integrations;

/// <summary>
/// Reads the same faction-specific JSON sources that BotCallsigns loads,
/// then merges them into SPT 5.0's PMC-specific name pools.
/// This avoids relying on a second DI resolution of BotTable.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 50)]
public sealed class BotCallsignsIntegration : IOnLoad
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ISptLogger<BotCallsignsIntegration> _logger;
    private readonly PmcConfig _pmcConfig;
    private readonly ModHelper _modHelper;

    public BotCallsignsIntegration(
        ISptLogger<BotCallsignsIntegration> logger,
        PmcConfig pmcConfig,
        ModHelper modHelper
    )
    {
        _logger = logger;
        _pmcConfig = pmcConfig;
        _modHelper = modHelper;
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            string ownModPath = _modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
            string? modsDirectory = Directory.GetParent(ownModPath)?.FullName;

            if (string.IsNullOrWhiteSpace(modsDirectory) || !Directory.Exists(modsDirectory))
            {
                _logger.Error("[PMC Life] Could not locate the SPT mods directory. BotCallsigns names were not imported.");
                return Task.CompletedTask;
            }

            string? botCallsignsDirectory = Directory
                .GetDirectories(modsDirectory)
                .FirstOrDefault(path =>
                    Path.GetFileName(path).Equals("BotCallsigns", StringComparison.OrdinalIgnoreCase)
                );

            if (botCallsignsDirectory is null)
            {
                _logger.Error("[PMC Life] Required BotCallsigns folder was not found. Check the dependency installation.");
                return Task.CompletedTask;
            }

            string namesDirectory = Path.Combine(botCallsignsDirectory, "nameData");
            string configPath = Path.Combine(botCallsignsDirectory, "config.json");
            var config = ReadJson<BotCallsignsConfig>(configPath) ?? new BotCallsignsConfig();

            var userNames = config.EnableUserDefinedNames
                ? ReadJson<UserDefinedNames>(Path.Combine(namesDirectory, "userDefinedNames.json"))
                : null;

            ImportFactionNames(
                "usec",
                Path.Combine(namesDirectory, "usec_new.json"),
                userNames?.UsecNames,
                config.IncludeDefaultNames
            );

            ImportFactionNames(
                "bear",
                Path.Combine(namesDirectory, "bear_new.json"),
                userNames?.BearNames,
                config.IncludeDefaultNames
            );
        }
        catch (Exception ex)
        {
            _logger.Error($"[PMC Life] BotCallsigns name import failed. SPT's original PMC names will be retained. {ex}");
        }

        return Task.CompletedTask;
    }

    private void ImportFactionNames(
        string faction,
        string sourcePath,
        IEnumerable<string>? userDefinedNames,
        bool includeSptDefaults
    )
    {
        if (!_pmcConfig.PmcNames.TryGetValue(faction, out var pmcNamePool))
        {
            _logger.Warning($"[PMC Life] SPT's PMC name pool for {faction} was not found. BotCallsigns names could not be applied.");
            return;
        }

        var source = ReadJson<CallsignNameFile>(sourcePath);
        if (source?.Names is null || source.Names.Count == 0)
        {
            _logger.Warning($"[PMC Life] BotCallsigns source file for {faction} was missing or empty. SPT's original PMC names will be retained.");
            return;
        }

        var names = new List<string>();

        if (includeSptDefaults)
        {
            names.AddRange(pmcNamePool.FirstNames);
        }

        names.AddRange(source.Names);
        if (userDefinedNames is not null)
        {
            names.AddRange(userDefinedNames);
        }

        var uniqueNames = names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (uniqueNames.Count == 0)
        {
            _logger.Warning($"[PMC Life] BotCallsigns produced no usable {faction} names. SPT's original PMC names will be retained.");
            return;
        }

        int previousCount = pmcNamePool.FirstNames.Count;
        pmcNamePool.FirstNames = uniqueNames;

        _logger.Info(
            $"[PMC Life] Imported {source.Names.Count} BotCallsigns names for {faction.ToUpperInvariant()} PMCs. Unique PMC pool: {uniqueNames.Count} (was {previousCount}; SPT defaults: {(includeSptDefaults ? "included" : "excluded")})."
        );
    }

    private static T? ReadJson<T>(string path)
    {
        if (!File.Exists(path))
        {
            return default;
        }

        string json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    private sealed class CallsignNameFile
    {
        [JsonPropertyName("Names")]
        public List<string> Names { get; set; } = [];
    }

    private sealed class BotCallsignsConfig
    {
        public bool IncludeDefaultNames { get; set; } = true;
        public bool EnableUserDefinedNames { get; set; } = true;
    }

    private sealed class UserDefinedNames
    {
        public List<string> UsecNames { get; set; } = [];
        public List<string> BearNames { get; set; } = [];
    }
}
