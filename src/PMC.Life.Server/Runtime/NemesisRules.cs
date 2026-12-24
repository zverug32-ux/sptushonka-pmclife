using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Pure balancing rules for the player-specific Nemesis system.
/// The rival is a persistent identity; spawn frequency scales gradually with player progression.
/// </summary>
public static class NemesisRules
{
    public static double CalculatePlayerHeat(int playerLevel)
    {
        int level = Math.Clamp(playerLevel, 1, 79);
        return Math.Clamp((level - 1) * 1.25, 0, 85);
    }

    public static double CalculateSpawnChance(int playerLevel, double playerHeat)
    {
        if (playerLevel < 10) return 0;

        double progression = (Math.Clamp(playerLevel, 1, 79) - 10) * 0.0018;
        double notoriety = Math.Clamp(playerHeat, 0, 100) * 0.0003;
        return Math.Clamp(0.025 + progression + notoriety, 0, 0.15);
    }

    public static bool ShouldRevealOnContact(bool contactedPlayer, bool killedByPlayer, bool killedPlayer) =>
        contactedPlayer || killedByPlayer || killedPlayer;

    public static bool ShouldRecordOutcome(
        bool isNemesis,
        string outcome,
        bool contactedPlayer,
        bool killedByPlayer,
        bool killedPlayer
    ) =>
        isNemesis
        && (outcome.Equals("Died", StringComparison.OrdinalIgnoreCase)
            || ShouldRevealOnContact(contactedPlayer, killedByPlayer, killedPlayer));

    public static void AssignCurrentRival(PmcPlayerWorldState world, string careerId, string side, DateTimeOffset assignedUtc)
    {
        world.NemesisCareerId = careerId;
        world.NemesisSide = side;
        world.NemesisAssignedUtc = assignedUtc;
        world.NemesisFirstContactUtc = DateTimeOffset.UnixEpoch;
        world.CurrentNemesisRevealed = false;
        world.NemesisDefeatedByPlayer = false;
    }

    public static bool HasEverBeenEncountered(PmcPlayerWorldState world) =>
        world.NemesisEncounters > 0;

    public static bool IsNemesisIdentityRevealed(PmcPlayerWorldState world, string careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId))
            return false;

        if (world.NemesisCareerId.Equals(careerId, StringComparison.Ordinal))
            return IsCurrentRivalRevealed(world);

        if (world.LastNemesisCareerId.Equals(careerId, StringComparison.Ordinal) && world.LastNemesisRevealed)
            return true;

        // Preserve archive visibility for older saves that predate LastNemesisRevealed.
        return world.History.Any(entry =>
            entry.CareerId.Equals(careerId, StringComparison.Ordinal)
            && (entry.Event.Equals("First Contact", StringComparison.OrdinalIgnoreCase)
                || entry.Event.Equals("Encounter", StringComparison.OrdinalIgnoreCase)
                || entry.Event.Equals("Defeated", StringComparison.OrdinalIgnoreCase)));
    }

    public static bool IsCurrentRivalRevealed(PmcPlayerWorldState world) =>
        world.CurrentNemesisRevealed
        || (world.NemesisEncounters > 0
            && world.LastNemesisEncounterUtc > DateTimeOffset.UnixEpoch
            && world.LastNemesisEncounterUtc >= world.NemesisAssignedUtc);
}
