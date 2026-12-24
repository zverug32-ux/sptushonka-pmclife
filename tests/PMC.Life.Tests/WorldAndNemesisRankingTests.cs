using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using Xunit;

namespace PMC.Life.Tests;

public sealed class NemesisRulesTests
{
    [Fact]
    public void NemesisDoesNotAppearBeforeLevelTen()
    {
        Assert.Equal(0, NemesisRules.CalculateSpawnChance(1, 0));
        Assert.Equal(0, NemesisRules.CalculateSpawnChance(9, 20));
        Assert.True(NemesisRules.CalculateSpawnChance(10, 10) > 0);
    }

    [Fact]
    public void NemesisSpawnChanceGrowsWithProgressionAndHeat()
    {
        double early = NemesisRules.CalculateSpawnChance(10, 10);
        double later = NemesisRules.CalculateSpawnChance(35, 45);
        double high = NemesisRules.CalculateSpawnChance(79, 100);

        Assert.True(later > early);
        Assert.True(high > later);
        Assert.InRange(high, 0, 0.15);
    }

    [Fact]
    public void PlayerHeatGrowsWithLevelAndIsBounded()
    {
        Assert.Equal(0, NemesisRules.CalculatePlayerHeat(1));
        Assert.True(NemesisRules.CalculatePlayerHeat(40) > NemesisRules.CalculatePlayerHeat(20));
        Assert.Equal(85, NemesisRules.CalculatePlayerHeat(79));
    }
}

public sealed class NemesisVisibilityRulesTests
{
    [Fact]
    public void AssignedRivalIsHiddenUntilAnInRaidContactIsRecorded()
    {
        var world = new PmcPlayerWorldState
        {
            NemesisCareerId = "assigned-rival",
            NemesisAssignedUtc = DateTimeOffset.Parse("2026-12-24T10:00:00Z"),
        };

        Assert.False(NemesisRules.HasEverBeenEncountered(world));
        Assert.False(NemesisRules.IsCurrentRivalRevealed(world));
    }

    [Fact]
    public void FirstContactRevealsTheCurrentRival()
    {
        var assigned = DateTimeOffset.Parse("2026-12-24T10:00:00Z");
        var world = new PmcPlayerWorldState
        {
            NemesisCareerId = "assigned-rival",
            NemesisAssignedUtc = assigned,
            NemesisEncounters = 1,
            LastNemesisEncounterUtc = assigned.AddMinutes(2),
            CurrentNemesisRevealed = true,
        };

        Assert.True(NemesisRules.HasEverBeenEncountered(world));
        Assert.True(NemesisRules.IsCurrentRivalRevealed(world));
    }

    [Fact]
    public void ReplacementRemainsHiddenUntilItsOwnFirstContact()
    {
        var previousContact = DateTimeOffset.Parse("2026-12-20T10:00:00Z");
        var replacementAssigned = previousContact.AddDays(4);
        var world = new PmcPlayerWorldState
        {
            NemesisCareerId = "replacement-rival",
            NemesisEncounters = 3,
            LastNemesisEncounterUtc = previousContact,
            NemesisAssignedUtc = replacementAssigned,
            CurrentNemesisRevealed = false,
        };

        Assert.True(NemesisRules.HasEverBeenEncountered(world));
        Assert.False(NemesisRules.IsCurrentRivalRevealed(world));
    }

    [Fact]
    public void ExistingSaveRetainsPreviouslyRevealedCurrentRival()
    {
        var assigned = DateTimeOffset.Parse("2026-12-20T10:00:00Z");
        var world = new PmcPlayerWorldState
        {
            NemesisCareerId = "legacy-rival",
            NemesisEncounters = 2,
            NemesisAssignedUtc = assigned,
            LastNemesisEncounterUtc = assigned.AddHours(1),
            CurrentNemesisRevealed = false,
        };

        Assert.True(NemesisRules.IsCurrentRivalRevealed(world));
    }
}

public sealed class SquadRankingEngineTests
{
    [Fact]
    public void RankingUsesObservedAndSimulatedSquadActivity()
    {
        PmcSquad squad = new()
        {
            Cohesion = 70,
            Reputation = 20,
            ObservedOperations = 5,
            ObservedSurvivals = 4,
            ObservedLosses = 1,
            ObservedKills = 8,
            SimulatedOperations = 10,
            SimulatedSurvivals = 7,
            SimulatedLosses = 3,
            SimulatedKills = 12,
        };

        var result = SquadRankingEngine.Calculate(squad, []);

        Assert.InRange(result.Score, 0, 100);
        Assert.InRange(result.Popularity, 0, 100);
        Assert.Equal(73.3, result.SurvivalRate);
        Assert.Equal(15, result.Operations);
        Assert.Equal(20, result.Kills);
    }

    [Fact]
    public void PopularityIncreasesWithMoreActivity()
    {
        PmcSquad quiet = new() { Cohesion = 50 };
        PmcSquad active = new() { Cohesion = 50, ObservedOperations = 30, ObservedKills = 20 };
        var quietResult = SquadRankingEngine.Calculate(quiet, []);
        var activeResult = SquadRankingEngine.Calculate(active, []);

        Assert.True(activeResult.Popularity > quietResult.Popularity);
        Assert.True(activeResult.Score > quietResult.Score);
    }
}
