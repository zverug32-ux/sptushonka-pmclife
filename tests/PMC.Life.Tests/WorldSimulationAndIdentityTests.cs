using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using Xunit;

namespace PMC.Life.Tests;

public sealed class PmcIdentityKeyTests
{
    [Fact]
    public void Build_IsCaseInsensitiveForFactionAndNickname()
    {
        Assert.Equal(PmcIdentityKey.Build("usec", "Alpha"), PmcIdentityKey.Build("USEC", "ALPHA"));
    }

    [Fact]
    public void Build_NormalizesUnicodeBeforeIndexing()
    {
        Assert.Equal(PmcIdentityKey.Build("bear", "Cafe\u0301"), PmcIdentityKey.Build("BEAR", "Café"));
    }
}

public sealed class WorldSimulationEngineTests
{
    [Fact]
    public void Advance_IsDeterministicForSamePopulationAndDates()
    {
        PopulationState first = CreateState();
        PopulationState second = CreateState();
        DateTimeOffset now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

        var firstResult = WorldSimulationEngine.Advance(first, now);
        var secondResult = WorldSimulationEngine.Advance(second, now);

        Assert.Equal(firstResult, secondResult);
        Assert.Equal(first.Careers["career-1"].SimulatedRaids, second.Careers["career-1"].SimulatedRaids);
        Assert.Equal(first.Careers["career-1"].SimulatedExperience, second.Careers["career-1"].SimulatedExperience);
        Assert.Equal(first.Careers["career-2"].SimulatedDeaths, second.Careers["career-2"].SimulatedDeaths);
    }

    [Fact]
    public void Advance_DoesNotSimulateBeforeFirstObservedSpawn()
    {
        PopulationState state = new()
        {
            LastWorldSimulationUtc = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero),
        };
        state.Careers.Add("late-spawn", new PmcCareer
        {
            Id = "late-spawn",
            HasSpawned = true,
            FirstSpawnUtc = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero),
            Archetype = "Aggressive",
            SurvivalRating = 0.9,
            AggressionRating = 0.9,
        });

        var result = WorldSimulationEngine.Advance(
            state,
            new DateTimeOffset(2026, 12, 23, 23, 0, 0, TimeSpan.Zero)
        );

        Assert.Equal(3, result.DaysAdvanced);
        Assert.Equal(0, result.SimulatedRaids);
        Assert.Equal(0, state.Careers["late-spawn"].SimulatedRaids);
    }

    [Fact]
    public void Advance_KeepsSyntheticStatisticsSeparateFromObservedStatistics()
    {
        PopulationState state = CreateState();
        PmcCareer career = state.Careers["career-1"];
        long observedRaids = career.Raids;
        long observedSurvivals = career.Survived;
        long observedDeaths = career.Deaths;
        long observedKills = career.PmcKills;
        int observedExperience = career.Experience;

        WorldSimulationEngine.Advance(
            state,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)
        );

        Assert.Equal(observedRaids, career.Raids);
        Assert.Equal(observedSurvivals, career.Survived);
        Assert.Equal(observedDeaths, career.Deaths);
        Assert.Equal(observedKills, career.PmcKills);
        Assert.Equal(observedExperience, career.Experience);
    }

    [Fact]
    public void Advance_SkipsRetiredAndNeverSpawnedCareers()
    {
        PopulationState state = CreateState();
        state.Careers["retired"] = new PmcCareer
        {
            Id = "retired",
            Retired = true,
            HasSpawned = true,
            FirstSpawnUtc = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        };
        state.Careers["not-spawned"] = new PmcCareer
        {
            Id = "not-spawned",
            HasSpawned = false,
            FirstSpawnUtc = DateTimeOffset.UnixEpoch,
        };

        WorldSimulationEngine.Advance(
            state,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)
        );

        Assert.Equal(0, state.Careers["retired"].SimulatedRaids);
        Assert.Equal(0, state.Careers["not-spawned"].SimulatedRaids);
    }

    [Fact]
    public void Advance_CapsOfflineCatchUpToThirtyDays()
    {
        PopulationState state = CreateState();
        state.LastWorldSimulationUtc = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

        var result = WorldSimulationEngine.Advance(
            state,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)
        );

        Assert.Equal(30, result.DaysAdvanced);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero), state.LastWorldSimulationUtc);
    }

    [Fact]
    public void Advance_RecordsSimulatedSquadOperationsInWorldEventHistory()
    {
        PopulationState state = CreateState();
        state.Careers["career-1"].AggressionRating = 0.9;
        state.Careers["career-2"].AggressionRating = 0.9;
        state.Squads.Add("squad-0", new PmcSquad
        {
            Id = "squad-0",
            Name = "Grey Wolves",
            Side = "USEC",
            LeaderCareerId = "career-1",
            MemberCareerIds = ["career-1", "career-2"],
            Cohesion = 100,
        });

        WorldSimulationEngine.Advance(
            state,
            new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero)
        );

        Assert.Contains(state.WorldEvents, item =>
            item.Source == "Simulated"
            && item.EventType == "SquadOperation"
            && item.SquadId == "squad-0"
            && item.SquadName == "Grey Wolves");
        var relationship = Assert.Single(state.Relationships.Values);
        Assert.Equal(1, relationship.SharedRaids);
        Assert.Equal(0, relationship.ObservedSharedRaids);
        Assert.Equal(1, relationship.SimulatedSharedRaids);
    }

    private static PopulationState CreateState()
    {
        PopulationState state = new()
        {
            LastWorldSimulationUtc = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero),
        };

        state.Careers.Add("career-1", new PmcCareer
        {
            Id = "career-1",
            HasSpawned = true,
            FirstSpawnUtc = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            Archetype = "Aggressive",
            SurvivalRating = 0.72,
            AggressionRating = 0.84,
            Raids = 7,
            Survived = 3,
            Deaths = 2,
            PmcKills = 9,
            Experience = 1234,
            Level = 8,
        });

        state.Careers.Add("career-2", new PmcCareer
        {
            Id = "career-2",
            HasSpawned = true,
            FirstSpawnUtc = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            Archetype = "Survivor",
            SurvivalRating = 0.8,
            AggressionRating = 0.25,
        });

        return state;
    }
}
