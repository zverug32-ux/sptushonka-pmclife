namespace PMC.Life.Server.Models;

public sealed class PmcRaidActivityResponse
{
    public int ProtocolVersion { get; set; } = 1;
    public bool Accepted { get; set; }
    public int AcceptedBots { get; set; }
    public int RejectedBots { get; set; }
    public int OutcomesApplied { get; set; }
    public int RelationshipsApplied { get; set; }
    public int PersistedEncounters { get; set; }
    public int PersistenceFailures { get; set; }
    public string Message { get; set; } = string.Empty;
}
