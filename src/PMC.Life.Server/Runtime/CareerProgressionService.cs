using PMC.Life.Server.Models;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Profile;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Applies observed raid progression, skill growth and one-time career milestones.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class CareerProgressionService
{
    private const int MaximumHistoryEntries = 100;
    private readonly ProfileHelper _profileHelper;

    public CareerProgressionService(ProfileHelper profileHelper)
    {
        _profileHelper = profileHelper;
    }

    /// <returns>The career XP awarded for this raid (not necessarily native EFT XP).</returns>
    public int ApplyObservedRaid(PmcCareer career, PmcEncounter encounter, PmcRaidOutcomeReport report)
    {
        int earnedExperience = RaidOutcomeRules.CalculateCareerExperience(report);
        career.Experience = (int)Math.Clamp((long)career.Experience + earnedExperience, 0, int.MaxValue);
        career.Level = Math.Max(career.Level, CalculateLevel(career.Experience));

        career.SkillProgress["marksmanship"] = ClampSkill(
            career.SkillProgress.GetValueOrDefault("marksmanship")
                + report.PmcKills * 0.75
                + (report.KilledPlayer ? 1.5 : 0)
        );
        career.SkillProgress["endurance"] = ClampSkill(
            career.SkillProgress.GetValueOrDefault("endurance") + report.ActiveSeconds / 900.0
        );
        career.SkillProgress["fieldcraft"] = ClampSkill(
            career.SkillProgress.GetValueOrDefault("fieldcraft")
                + (report.Outcome == "Survived" ? 1.25 : 0.25)
        );
        career.SkillProgress["awareness"] = ClampSkill(
            career.SkillProgress.GetValueOrDefault("awareness")
                + 0.2
                + report.PmcKills * 0.1
                + report.ScavKills * 0.02
        );
        career.SkillProgress["scavenging"] = ClampSkill(
            career.SkillProgress.GetValueOrDefault("scavenging")
                + report.ScavKills * 0.5
                + report.LootValue / 100_000.0
        );

        career.RecentRaidHistory.Add(new PmcRaidHistoryEntry
        {
            RaidId = report.RaidId,
            Map = encounter.Map,
            Outcome = report.Outcome,
            ExperienceGained = earnedExperience,
            PmcKills = report.PmcKills,
            ScavKills = report.ScavKills,
            KilledByPlayer = report.KilledByPlayer,
            NearExtract = report.NearExtract,
            LootValue = report.LootValue,
            ActiveSeconds = report.ActiveSeconds,
            OccurredUtc = report.OccurredUtc,
        });

        if (career.RecentRaidHistory.Count > MaximumHistoryEntries)
        {
            career.RecentRaidHistory.RemoveRange(
                0,
                career.RecentRaidHistory.Count - MaximumHistoryEntries
            );
        }

        EvaluateMilestones(career, report.OccurredUtc);
        return earnedExperience;
    }

    private int CalculateLevel(int experience)
    {
        int maxLevel = _profileHelper.GetMaxLevel();
        int level = 1;
        for (int candidate = 2; candidate <= maxLevel; candidate++)
        {
            int required = _profileHelper.GetExperience(candidate) ?? int.MaxValue;
            if (experience < required) break;
            level = candidate;
        }
        return level;
    }

    private static double ClampSkill(double value) => Math.Clamp(value, 0, 100);

    private static void EvaluateMilestones(PmcCareer career, DateTimeOffset now)
    {
        Award(career, "first_raid", "First Contract", "Completed the first recorded raid.", "Career", career.Raids >= 1, now);
        Award(career, "first_survival", "Made It Out", "Survived the first recorded raid.", "Survival", career.Survived >= 1, now);
        Award(career, "survivor_5", "Hard to Kill", "Survived five recorded raids.", "Survival", career.Survived >= 5, now);
        Award(career, "survivor_25", "Escape Artist", "Survived twenty-five recorded raids.", "Survival", career.Survived >= 25, now);
        Award(career, "streak_5", "On a Roll", "Reached a five-raid survival streak.", "Survival", career.BestSurvivalStreak >= 5, now);
        Award(career, "hunter_5", "PMC Hunter", "Recorded five PMC kills.", "Combat", career.PmcKills >= 5, now);
        Award(career, "hunter_25", "Dangerous", "Recorded twenty-five PMC kills.", "Combat", career.PmcKills >= 25, now);
        Award(career, "scavenger_10", "Scav Cleaner", "Recorded ten scav kills.", "Combat", career.ScavKills >= 10, now);
        Award(career, "first_player_kill", "Contract Killer", "Recorded the first player kill.", "Combat", career.PlayerKills >= 1, now);
        Award(career, "time_1h", "Long Haul", "Spent one hour in observed raids.", "Career", career.TotalPlaytimeSeconds >= 3_600, now);
        Award(career, "loot_100k", "Well Supplied", "Accumulated loot worth 100,000 roubles.", "Economy", career.TotalLootValue >= 100_000, now);
        Award(career, "veteran_10", "Veteran", "Completed ten recorded raids.", "Career", career.Raids >= 10, now);
        Award(career, "level_10", "Experienced", "Reached level 10.", "Progression", career.Level >= 10, now);
        Award(career, "level_25", "Seasoned", "Reached level 25.", "Progression", career.Level >= 25, now);
    }

    private static void Award(
        PmcCareer career,
        string id,
        string name,
        string description,
        string category,
        bool condition,
        DateTimeOffset now
    )
    {
        if (!condition || career.Milestones.Any(m => m.Id == id)) return;
        career.Milestones.Add(new PmcCareerMilestone
        {
            Id = id,
            Name = name,
            Description = description,
            Category = category,
            AwardedUtc = now,
        });
    }
}
