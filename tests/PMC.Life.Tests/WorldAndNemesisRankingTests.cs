using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using Xunit;

namespace PMC.Life.Tests;

public sealed class PmcRelationshipRulesTests
{
    [Fact]
    public void CoRaidBuildsAffinityAndSharedRaidHistory()
    {
        var relationship = new PmcRelationship
        {
            CareerAId = "career-a",
            CareerBId = "career-b",
            Affinity = 10,
            Rivalry = 20,
        };
        var now = DateTimeOffset.Parse("2026-12-24T12:00:00Z");

        PmcRelationshipRules.ApplyCoRaid(relationship, now);

        Assert.Equal(1, relationship.SharedRaids);
        Assert.Equal(1, relationship.ObservedSharedRaids);
        Assert.Equal(0, relationship.SimulatedSharedRaids);
        Assert.Equal(13, relationship.Affinity);
        Assert.Equal(18, relationship.Rivalry);
        Assert.Equal(now, relationship.LastInteractionUtc);
    }

    [Fact]
    public void SimulatedCoRaidBuildsAffinityWithoutInflatingObservedRaids()
    {
        var relationship = new PmcRelationship
        {
            CareerAId = "career-a",
            CareerBId = "career-b",
        };
        var now = DateTimeOffset.Parse("2026-12-24T12:00:00Z");

        PmcRelationshipRules.ApplyCoRaid(relationship, now, simulated: true);

        Assert.Equal(1, relationship.SharedRaids);
        Assert.Equal(0, relationship.ObservedSharedRaids);
        Assert.Equal(1, relationship.SimulatedSharedRaids);
        Assert.Equal(3, relationship.Affinity);
    }

    [Fact]
    public void RelationshipStatusMovesFromKnownToAllyWithRepeatedCoRaids()
    {
        var relationship = new PmcRelationship();
        var now = DateTimeOffset.Parse("2026-12-24T12:00:00Z");

        PmcRelationshipRules.ApplyCoRaid(relationship, now);
        Assert.Equal("KNOWN", PmcRelationshipRules.GetStatus(relationship));

        for (int i = 0; i < 14; i++)
            PmcRelationshipRules.ApplyCoRaid(relationship, now.AddMinutes(i + 1));

        Assert.Equal("ALLY", PmcRelationshipRules.GetStatus(relationship));
    }

    [Fact]
    public void RelationshipStatusMovesThroughConflictRivalAndHostile()
    {
        var relationship = new PmcRelationship { CareerAId = "a", CareerBId = "b" };
        var now = DateTimeOffset.Parse("2026-12-24T12:00:00Z");

        PmcRelationshipRules.ApplyCombat(relationship, "a", now);
        Assert.Equal("CONFLICT", PmcRelationshipRules.GetStatus(relationship));

        PmcRelationshipRules.ApplyCombat(relationship, "a", now.AddMinutes(1));
        Assert.Equal("RIVAL", PmcRelationshipRules.GetStatus(relationship));

        PmcRelationshipRules.ApplyCombat(relationship, "a", now.AddMinutes(2));
        Assert.Equal("HOSTILE", PmcRelationshipRules.GetStatus(relationship));
    }

    [Fact]
    public void CombatBuildsRivalryAndTracksAttackerDirection()
    {
        var relationship = new PmcRelationship
        {
            CareerAId = "career-a",
            CareerBId = "career-b",
            Affinity = 15,
        };
        var now = DateTimeOffset.Parse("2026-12-24T12:00:00Z");

        PmcRelationshipRules.ApplyCombat(relationship, "career-b", now);

        Assert.Equal(1, relationship.KillsByB);
        Assert.Equal(20, relationship.Rivalry);
        Assert.Equal(3, relationship.Affinity);
        Assert.Equal(now, relationship.LastInteractionUtc);
    }
}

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

public sealed class NemesisContactRevealRulesTests
{
    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, false, false, false)]
    public void NemesisIsRevealedOnlyAfterContactOrCombat(
        bool contactedPlayer,
        bool killedByPlayer,
        bool killedPlayer,
        bool expected
    )
    {
        Assert.Equal(
            expected,
            NemesisRules.ShouldRevealOnContact(contactedPlayer, killedByPlayer, killedPlayer)
        );
    }
}

public sealed class PersistentSquadGroupIdRulesTests
{
    [Fact]
    public void GroupIdIsStableAndValidForSameSessionAndSquad()
    {
        string first = PersistentSquadGroupIdRules.Build("0123456789abcdef01234567", "squad-grey-wolves");
        string second = PersistentSquadGroupIdRules.Build("0123456789abcdef01234567", "squad-grey-wolves");

        Assert.Equal(first, second);
        Assert.Equal(24, first.Length);
        Assert.True(SPTarkov.Server.Core.Models.Common.MongoId.IsValidMongoId(first));
    }

    [Fact]
    public void DifferentSquadsReceiveDifferentGroupIds()
    {
        string first = PersistentSquadGroupIdRules.Build("0123456789abcdef01234567", "squad-a");
        string second = PersistentSquadGroupIdRules.Build("0123456789abcdef01234567", "squad-b");

        Assert.NotEqual(first, second);
    }
}

public sealed class PmcWorldEventRulesTests
{
    [Fact]
    public void RecordIsIdempotentByEventId()
    {
        var state = new PopulationState();
        var first = new PmcWorldEvent
        {
            Id = "event-1",
            EventType = "SquadOperation",
            Source = "Simulated",
            OccurredUtc = DateTimeOffset.Parse("2026-12-24T10:00:00Z"),
        };

        Assert.True(PmcWorldEventRules.Record(state, first));
        Assert.False(PmcWorldEventRules.Record(state, new PmcWorldEvent
        {
            Id = "event-1",
            EventType = "Duplicate",
        }));
        Assert.Single(state.WorldEvents);
    }

    [Fact]
    public void EventHistoryRetainsOnlyTheNewestFiveHundredRecords()
    {
        var state = new PopulationState();
        var start = DateTimeOffset.Parse("2026-12-01T00:00:00Z");

        for (int i = 0; i < 505; i++)
        {
            PmcWorldEventRules.Record(state, new PmcWorldEvent
            {
                Id = $"event-{i}",
                EventType = "SquadOperation",
                Source = "Simulated",
                OccurredUtc = start.AddMinutes(i),
            });
        }

        Assert.Equal(500, state.WorldEvents.Count);
        Assert.DoesNotContain(state.WorldEvents, item => item.Id == "event-0");
        Assert.Contains(state.WorldEvents, item => item.Id == "event-504");
    }
}

public sealed class NemesisOutcomeRulesTests
{
    [Fact]
    public void UnseenNemesisDeathIsRecordedWithoutRevealingTheIdentity()
    {
        Assert.True(NemesisRules.ShouldRecordOutcome(true, "Died", false, false, false));
        Assert.False(NemesisRules.ShouldRecordOutcome(true, "Survived", false, false, false));
        Assert.False(NemesisRules.ShouldRecordOutcome(true, "Missing", false, false, false));
        Assert.True(NemesisRules.ShouldRecordOutcome(true, "Survived", true, false, false));
        Assert.False(NemesisRules.ShouldRecordOutcome(false, "Died", false, false, false));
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
    public void AssigningReplacementResetsTheFirstContactTimestampForTheNewRival()
    {
        var previousContact = DateTimeOffset.Parse("2026-12-20T10:00:00Z");
        var replacementAssigned = previousContact.AddDays(4);
        var world = new PmcPlayerWorldState
        {
            NemesisCareerId = "previous-rival",
            NemesisFirstContactUtc = previousContact,
            NemesisAssignedUtc = previousContact.AddDays(-1),
            CurrentNemesisRevealed = true,
            NemesisEncounters = 2,
        };

        NemesisRules.AssignCurrentRival(world, "replacement-rival", "Usec", replacementAssigned);

        Assert.Equal("replacement-rival", world.NemesisCareerId);
        Assert.Equal("Usec", world.NemesisSide);
        Assert.Equal(replacementAssigned, world.NemesisAssignedUtc);
        Assert.Equal(DateTimeOffset.UnixEpoch, world.NemesisFirstContactUtc);
        Assert.False(world.CurrentNemesisRevealed);
        Assert.True(NemesisRules.HasEverBeenEncountered(world));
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
    public void UnseenOffscreenRivalIsHiddenFromNemesisArchiveButKnownRivalsRemainVisible()
    {
        var world = new PmcPlayerWorldState
        {
            LastNemesisCareerId = "unseen-rival",
            LastNemesisNickname = "HiddenName",
            LastNemesisRevealed = false,
            History =
            [
                new PmcNemesisHistoryEntry
                {
                    CareerId = "unseen-rival",
                    Nickname = "HiddenName",
                    Event = "Lost",
                },
                new PmcNemesisHistoryEntry
                {
                    CareerId = "known-rival",
                    Nickname = "KnownName",
                    Event = "First Contact",
                },
            ],
        };

        Assert.False(NemesisRules.IsNemesisIdentityRevealed(world, "unseen-rival"));
        Assert.True(NemesisRules.IsNemesisIdentityRevealed(world, "known-rival"));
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
