using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace PMC.Life.Server.Integrations;

/// <summary>
/// BotCallsigns edits BotTable.Types["usec"/"bear"], while SPT 5.0's PMC
/// name generator reads PmcConfig.PmcNames. Bridge the populated lists so
/// the dependency's callsigns are actually used by PMC generation.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 50)]
public sealed class BotCallsignsIntegration : IOnLoad
{
    private readonly ISptLogger<BotCallsignsIntegration> _logger;
    private readonly BotTable _botTable;
    private readonly PmcConfig _pmcConfig;

    public BotCallsignsIntegration(
        ISptLogger<BotCallsignsIntegration> logger,
        BotTable botTable,
        PmcConfig pmcConfig
    )
    {
        _logger = logger;
        _botTable = botTable;
        _pmcConfig = pmcConfig;
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        ImportFactionNames("usec");
        ImportFactionNames("bear");

        return Task.CompletedTask;
    }

    private void ImportFactionNames(string faction)
    {
        if (!_botTable.Types.TryGetValue(faction, out var botType) || botType.FirstNames is null)
        {
            _logger.Warning($"[PMC Life] BotCallsigns did not provide a {faction} name list. SPT's original PMC names will be retained.");
            return;
        }

        if (!_pmcConfig.PmcNames.TryGetValue(faction, out var pmcNamePool))
        {
            _logger.Warning($"[PMC Life] SPT's PMC name pool for {faction} was not found. BotCallsigns names could not be applied.");
            return;
        }

        var names = botType.FirstNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            _logger.Warning($"[PMC Life] BotCallsigns returned an empty {faction} name list. SPT's original PMC names will be retained.");
            return;
        }

        int previousCount = pmcNamePool.FirstNames.Count;
        pmcNamePool.FirstNames = names;

        _logger.Info(
            $"[PMC Life] Imported {names.Count} unique BotCallsigns names for {faction.ToUpperInvariant()} PMCs (replaced {previousCount} SPT names)."
        );
    }
}
