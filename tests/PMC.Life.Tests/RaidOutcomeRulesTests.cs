using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using Xunit;

namespace PMC.Life.Tests;

public sealed class RaidOutcomeRulesTests
{
    [Fact]
    public void DespawnWithoutDeathOrRaidEnd_DoesNotFinalizeCareer()
    {
        Assert.Null(RaidOutcomeRules.ResolveOutcome(died: false, extracted: false, raidEnded: false));
    }

    [Fact]
    public void ConfirmedDeath_TakesPrecedenceOverOtherFlags()
    {
        Assert.Equal("Died", RaidOutcomeRules.ResolveOutcome(died: true, extracted: true, raidEnded: true));
    }

    [Fact]
    public void ConfirmedExtraction_IsSurvivalBeforeRaidEnd()
    {
        Assert.Equal("Survived", RaidOutcomeRules.ResolveOutcome(died: false, extracted: true, raidEnded: false));
    }

    [Fact]
    public void UnknownOutcome_BecomesMissingOnlyAtRaidEnd()
    {
        Assert.Equal("Missing", RaidOutcomeRules.ResolveOutcome(died: false, extracted: false, raidEnded: true));
    }

    [Fact]
    public void CareerExperience_IsDeterministicAndUsesObservedActivity()
    {
        var report = new PmcRaidOutcomeReport
        {
            Outcome = "Survived",
            ActiveSeconds = 900,
            PmcKills = 2,
            ScavKills = 3,
            KilledPlayer = true,
        };
        Assert.Equal(775, RaidOutcomeRules.CalculateCareerExperience(report));
        Assert.Equal(775, RaidOutcomeRules.CalculateCareerExperience(report));
    }

    [Fact]
    public void CareerExperience_UsesExplicitExperienceWhenAvailable()
    {
        var report = new PmcRaidOutcomeReport
        {
            ExperienceGained = 1_234,
            Outcome = "Died",
            ActiveSeconds = 1_800,
            PmcKills = 5,
        };
        Assert.Equal(1_234, RaidOutcomeRules.CalculateCareerExperience(report));
    }

    [Fact]
    public void CareerExperience_IsCappedForExtremeReports()
    {
        var report = new PmcRaidOutcomeReport
        {
            Outcome = "Survived",
            ActiveSeconds = 21_600,
            PmcKills = 512,
            ScavKills = 1_024,
            KilledPlayer = true,
        };
        Assert.Equal(10_000, RaidOutcomeRules.CalculateCareerExperience(report));
    }
}
