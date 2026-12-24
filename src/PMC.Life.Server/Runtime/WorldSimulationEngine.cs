using System.Security.Cryptography;
using System.Text;
using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Pure deterministic world simulation engine. Kept separate from SPT DI/persistence
/// so its time and progression rules can be tested without launching a server.
/// </summary>
public static class WorldSimulationEngine
{
    private const int MaximumCatchUpDays = 30;

    public static (int DaysAdvanced, int SimulatedRaids) Advance(PopulationState state, DateTimeOffset now)
    {
        DateTimeOffset cursor = state.LastWorldSimulationUtc;

        if (cursor <= DateTimeOffset.UnixEpoch)
        {
            state.LastWorldSimulationUtc = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
            return (0, 0);
        }

        cursor = new DateTimeOffset(cursor.UtcDateTime.Date, TimeSpan.Zero);
        DateTimeOffset latestDayToProcess = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        int daysAvailable = Math.Max(0, (int)(latestDayToProcess - cursor).TotalDays);
        if (daysAvailable <= 0)
        {
            return (0, 0);
        }

        if (daysAvailable > MaximumCatchUpDays)
        {
            cursor = latestDayToProcess.AddDays(-MaximumCatchUpDays);
        }

        int daysAdvanced = 0;
        int raids = 0;

        while (cursor < latestDayToProcess)
        {
            foreach (var career in state.Careers.Values)
            {
                if (career.Retired || !career.HasSpawned)
                {
                    continue;
                }

                // Never simulate a character before the day it first appeared in-game.
                if (career.FirstSpawnUtc > cursor)
                {
                    career.LastSimulationUtc = cursor.AddDays(1);
                    continue;
                }

                string dayKey = cursor.ToString("yyyy-MM-dd");
                double activityChance = ActivityChance(career.Archetype);
                if (StableRoll(career.Id + ":raid:" + dayKey) >= activityChance)
                {
                    career.LastSimulationUtc = cursor.AddDays(1);
                    continue;
                }

                career.SimulatedRaids++;
                raids++;

                bool survived = StableRoll(career.Id + ":outcome:" + dayKey) < career.SurvivalRating;
                int level = Math.Max(1, career.Level);
                if (survived)
                {
                    career.SimulatedSurvived++;
                    career.SimulatedSurvivalStreak++;
                    career.SimulatedBestSurvivalStreak = Math.Max(
                        career.SimulatedBestSurvivalStreak,
                        career.SimulatedSurvivalStreak
                    );
                    career.SimulatedExperience += 350 + level * 28;
                }
                else
                {
                    career.SimulatedDeaths++;
                    career.SimulatedSurvivalStreak = 0;
                    career.SimulatedExperience += 100 + level * 8;
                }

                double killRoll = StableRoll(career.Id + ":kills:" + dayKey);
                int kills = killRoll < career.AggressionRating * 0.18
                    ? 2
                    : killRoll < career.AggressionRating * 0.52 ? 1 : 0;
                career.SimulatedPmcKills += kills;
                career.LastSimulationUtc = cursor.AddDays(1);
            }

            AdvanceSquads(state, cursor);
            cursor = cursor.AddDays(1);
            daysAdvanced++;
        }

        state.LastWorldSimulationUtc = cursor;
        return (daysAdvanced, raids);
    }

    private static void AdvanceSquads(PopulationState state, DateTimeOffset day)
    {
        string dayKey = day.ToString("yyyy-MM-dd");
        foreach (var squad in state.Squads.Values)
        {
            if (squad.Disbanded) continue;

            var members = squad.MemberCareerIds
                .Where(state.Careers.ContainsKey)
                .Select(id => state.Careers[id])
                .Where(career => !career.Retired && career.HasSpawned)
                .ToList();

            if (members.Count < 2) continue;

            double averageAggression = members.Average(career => career.AggressionRating);
            double averageSurvival = members.Average(career => career.SurvivalRating);
            SquadTacticsModifiers tactics = SquadTacticsRules.Calculate(squad, members);
            double operationChance = Math.Clamp(
                0.18 + squad.Cohesion / 100.0 * 0.20 + averageAggression * 0.18
                    + tactics.OperationChanceBonus,
                0.15,
                0.65
            );

            if (StableRoll(squad.Id + ":squad-operation:" + dayKey) >= operationChance)
                continue;

            squad.SimulatedOperations++;
            bool survived = StableRoll(squad.Id + ":squad-outcome:" + dayKey)
                < Math.Clamp(
                    averageSurvival * (0.75 + squad.Cohesion / 400.0) + tactics.SurvivalChanceBonus,
                    0.05,
                    0.95
                );
            double killRoll = StableRoll(squad.Id + ":squad-kills:" + dayKey);
            double twoKillThreshold = Math.Clamp(
                averageAggression * 0.12 + tactics.KillChanceBonus * 0.35,
                0,
                0.35
            );
            double oneKillThreshold = Math.Clamp(
                averageAggression * 0.42 + tactics.KillChanceBonus,
                twoKillThreshold,
                0.80
            );
            int kills = killRoll < twoKillThreshold
                ? 2
                : killRoll < oneKillThreshold ? 1 : 0;

            squad.SimulatedKills += kills;
            if (survived)
            {
                squad.SimulatedSurvivals++;
                squad.Reputation += 0.45;
                squad.Cohesion = Math.Clamp(squad.Cohesion + 0.1, 0, 100);
            }
            else
            {
                squad.SimulatedLosses++;
                squad.Reputation -= 0.65;
                squad.Cohesion = Math.Clamp(squad.Cohesion - 0.35, 0, 100);
            }

            squad.Reputation = Math.Clamp(squad.Reputation + kills * 0.2, -100, 100);
            squad.LastActiveUtc = day.AddDays(1);

            var leader = state.Careers.TryGetValue(squad.LeaderCareerId, out var leaderCareer)
                ? leaderCareer
                : members[0];
            string outcome = survived ? "Survived" : "Losses";
            string roleSummary = SquadTacticsRules.DescribeComposition(squad, members);
            PmcWorldEventRules.Record(state, new PmcWorldEvent
            {
                Id = $"sim-squad:{squad.Id}:{dayKey}",
                EventType = "SquadOperation",
                Source = "Simulated",
                RaidId = "SIM-" + dayKey,
                CareerId = leader.Id,
                CareerNickname = leader.Nickname,
                SquadId = squad.Id,
                SquadName = squad.Name,
                Side = squad.Side,
                Title = survived ? $"{squad.Name} completed an operation" : $"{squad.Name} suffered losses",
                Description = $"{members.Count} operatives deployed ({roleSummary}) · {kills} PMC kills · {outcome}",
                Outcome = outcome,
                KillCount = kills,
                OccurredUtc = day.AddDays(1),
            });

            for (int i = 0; i < members.Count; i++)
            {
                for (int j = i + 1; j < members.Count; j++)
                {
                    var first = members[i];
                    var second = members[j];
                    string careerAId = string.CompareOrdinal(first.Id, second.Id) <= 0 ? first.Id : second.Id;
                    string careerBId = string.CompareOrdinal(first.Id, second.Id) <= 0 ? second.Id : first.Id;
                    string relationshipKey = $"{careerAId}:{careerBId}";

                    if (!state.Relationships.TryGetValue(relationshipKey, out var relationship))
                    {
                        relationship = new PmcRelationship
                        {
                            CareerAId = careerAId,
                            CareerBId = careerBId,
                            FirstInteractionUtc = day.AddDays(1),
                            LastInteractionUtc = day.AddDays(1),
                        };
                        state.Relationships[relationshipKey] = relationship;
                    }

                    string eventId = $"sim-co-raid:{squad.Id}:{dayKey}:{careerAId}:{careerBId}";
                    if (PmcWorldEventRules.Record(state, new PmcWorldEvent
                    {
                        Id = eventId,
                        EventType = "CoRaid",
                        Source = "Simulated",
                        RaidId = "SIM-" + dayKey,
                        CareerId = careerAId,
                        CareerNickname = state.Careers[careerAId].Nickname,
                        SquadId = squad.Id,
                        SquadName = squad.Name,
                        Side = squad.Side,
                        Title = $"{state.Careers[careerAId].Nickname} and {state.Careers[careerBId].Nickname} operated together",
                        Description = "Shared a simulated squad operation; affinity increased.",
                        Outcome = "Simulated Co-Raid",
                        OccurredUtc = day.AddDays(1),
                    }))
                    {
                        PmcRelationshipRules.ApplyCoRaid(relationship, day.AddDays(1), simulated: true);
                    }
                }
            }
        }
    }

    private static double ActivityChance(string archetype) => archetype switch
    {
        "Rookie" => 0.28,
        "Casual" => 0.42,
        "Aggressive" => 0.78,
        "Survivor" => 0.38,
        "Veteran" => 0.62,
        _ => 0.4,
    };

    private static double StableRoll(string seed)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        uint value = BitConverter.ToUInt32(hash, 0);
        return value / (double)uint.MaxValue;
    }
}
