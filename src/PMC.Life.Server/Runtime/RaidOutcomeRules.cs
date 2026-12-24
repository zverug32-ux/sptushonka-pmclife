using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Pure rules shared by raid ingestion and automated tests.
/// A bot despawning is not proof that its raid ended or that it died.
/// </summary>
public static class RaidOutcomeRules
{
    public static string? ResolveOutcome(bool died, bool extracted, bool raidEnded)
    {
        if (died) return "Died";
        if (extracted) return "Survived";
        return raidEnded ? "Missing" : null;
    }

    /// <summary>
    /// PMC Life career XP is an internal progression score, not native EFT XP.
    /// The optional client observer does not currently expose exact AI PMC XP.
    /// </summary>
    public static int CalculateCareerExperience(PmcRaidOutcomeReport report)
    {
        if (report.ExperienceGained > 0)
            return Math.Clamp(report.ExperienceGained, 0, 100_000);

        int activeSeconds = Math.Clamp(report.ActiveSeconds, 0, 21_600);
        int pmcKills = Math.Clamp(report.PmcKills, 0, 512);
        int scavKills = Math.Clamp(report.ScavKills, 0, 1_024);
        int timeExperience = Math.Min(600, activeSeconds / 15);
        int combatExperience = pmcKills * 150 + scavKills * 30;
        int outcomeExperience = report.Outcome switch
        {
            "Survived" => 200,
            "Died" => 75,
            "RunThrough" => 50,
            "Missing" => 25,
            "Left" => 10,
            _ => 0,
        };
        int playerKillBonus = report.KilledPlayer ? 100 : 0;
        long total = 25L + timeExperience + combatExperience + outcomeExperience + playerKillBonus;
        return (int)Math.Clamp(total, 25L, 10_000L);
    }
}
