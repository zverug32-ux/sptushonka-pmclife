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
