using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Deterministic squad ranking and popularity projection. Observed and simulated activity
/// remain separate in the returned metrics so the UI can label both honestly.
/// </summary>
public static class SquadRankingEngine
{
    public static (double Score, double Popularity, double SurvivalRate, long Operations, long Kills) Calculate(
        PmcSquad squad,
        IReadOnlyCollection<PmcCareer> members
    )
    {
        long operations = squad.ObservedOperations + squad.SimulatedOperations;
        long survivals = squad.ObservedSurvivals + squad.SimulatedSurvivals;
        long losses = squad.ObservedLosses + squad.SimulatedLosses;
        long kills = squad.ObservedKills + squad.SimulatedKills;
        double survivalRate = survivals + losses > 0
            ? survivals * 100.0 / (survivals + losses)
            : 50.0;

        double activityScore = 100 * (1 - Math.Exp(-operations / 12.0));
        double combatScore = 100 * (1 - Math.Exp(-kills / 18.0));
        double reputationScore = Math.Clamp(50 + squad.Reputation * 0.5, 0, 100);
        double cohesionScore = Math.Clamp(squad.Cohesion, 0, 100);
        double score = Math.Clamp(
            survivalRate * 0.30
                + combatScore * 0.25
                + activityScore * 0.20
                + cohesionScore * 0.15
                + reputationScore * 0.10,
            0,
            100
        );

        double exposure = squad.ObservedOperations * 1.6
            + squad.SimulatedOperations * 0.45
            + squad.ObservedKills * 0.35
            + squad.SimulatedKills * 0.15
            + members.Count * 0.8;
        double popularity = Math.Clamp(100 * (1 - Math.Exp(-exposure / 20.0)), 0, 100);

        return (Math.Round(score, 1), Math.Round(popularity, 1), Math.Round(survivalRate, 1), operations, kills);
    }
}
