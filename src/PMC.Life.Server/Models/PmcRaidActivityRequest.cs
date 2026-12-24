using SPTarkov.Server.Core.Models.Utils;

namespace PMC.Life.Server.Models;

/// <summary>
/// Cumulative, session-bound activity report from the optional PMC Life client observer.
/// Repeated reports are expected; the server applies only monotonic deltas and one final outcome.
/// </summary>
public sealed class PmcRaidActivityRequest : IRequestData
{
    public int ProtocolVersion { get; set; } = 1;
    public string RaidId { get; set; } = string.Empty;
    public string Map { get; set; } = string.Empty;
    public bool RaidEnded { get; set; }
    public int PlayerLevel { get; set; } = 1;
    public string PlayerSide { get; set; } = string.Empty;
    public List<PmcBotActivity> Bots { get; set; } = [];
}

public sealed class PmcBotActivity
{
    public int AccountId { get; set; }
    public string RuntimeProfileId { get; set; } = string.Empty;
    public int ActiveSeconds { get; set; }
    public int ExperienceGained { get; set; }
    public bool Finished { get; set; }
    public bool Died { get; set; }
    public bool Extracted { get; set; }
    public int PmcKills { get; set; }
    public int ScavKills { get; set; }
    public int UsecKills { get; set; }
    public int BearKills { get; set; }
    public bool KilledByPlayer { get; set; }
    public bool KilledPlayer { get; set; }
    public bool ContactedPlayer { get; set; }
    public bool NearExtract { get; set; }
    public long LootValue { get; set; }
    public List<int> KilledPmcAccountIds { get; set; } = [];
}
