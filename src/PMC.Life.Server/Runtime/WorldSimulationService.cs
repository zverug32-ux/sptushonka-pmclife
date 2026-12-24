using System.Security.Cryptography;
using System.Text;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Advances a lightweight off-screen world simulation. Simulated counters are kept separate
/// from observed in-game counters so synthetic activity is never presented as confirmed telemetry.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class WorldSimulationService
{
    private const int MaximumCatchUpDays = 30;
    private readonly PopulationRepository _repository;

    public WorldSimulationService(PopulationRepository repository)
    {
        _repository = repository;
    }

    public (int DaysAdvanced, int SimulatedRaids) Advance(DateTimeOffset now)
    {
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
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

                cursor = cursor.AddDays(1);
                daysAdvanced++;
            }

            state.LastWorldSimulationUtc = cursor;
            return (daysAdvanced, raids);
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
