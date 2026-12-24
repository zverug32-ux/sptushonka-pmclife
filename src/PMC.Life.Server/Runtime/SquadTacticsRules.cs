using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

public readonly record struct SquadTacticsModifiers(
    double OperationChanceBonus,
    double SurvivalChanceBonus,
    double KillChanceBonus
);

/// <summary>
/// Converts persistent squad leadership, personality and role composition into bounded
/// modifiers for deterministic off-screen operations. It never changes observed raid data.
/// </summary>
public static class SquadTacticsRules
{
    public static SquadTacticsModifiers Calculate(PmcSquad squad, IReadOnlyCollection<PmcCareer> members)
    {
        if (members.Count == 0)
            return default;

        PmcCareer leader = members.FirstOrDefault(member => member.Id == squad.LeaderCareerId)
            ?? members.OrderBy(member => member.Id, StringComparer.Ordinal).First();

        double teamwork = members.Average(member => Trait(member, "teamwork"));
        double discipline = members.Average(member => Trait(member, "discipline"));
        double caution = members.Average(member => Trait(member, "caution"));
        double aggression = members.Average(member => Trait(member, "aggression"));
        double leaderQuality = (Trait(leader, "teamwork") + Trait(leader, "discipline")) / 2.0;

        double assault = Ratio(squad, members, "Assault");
        double support = Ratio(squad, members, "Support");
        double scout = Ratio(squad, members, "Scout");
        double veteran = Ratio(squad, members, "Veteran");

        double operationBonus = Math.Clamp(
            (teamwork - 0.5) * 0.04
                + (leaderQuality - 0.5) * 0.06
                + veteran * 0.025
                + scout * 0.015,
            -0.05,
            0.09
        );

        double survivalBonus = Math.Clamp(
            (discipline - 0.5) * 0.035
                + (caution - 0.5) * 0.035
                + support * 0.05
                + scout * 0.02
                + veteran * 0.015,
            -0.05,
            0.12
        );

        double killBonus = Math.Clamp(
            (aggression - 0.5) * 0.03
                + assault * 0.055
                + veteran * 0.015,
            -0.03,
            0.09
        );

        return new SquadTacticsModifiers(operationBonus, survivalBonus, killBonus);
    }

    public static string DescribeComposition(PmcSquad squad, IReadOnlyCollection<PmcCareer> members)
    {
        return string.Join(
            ", ",
            members
                .Select(member => ResolveRole(squad, member))
                .GroupBy(role => role, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => $"{group.Count()} {group.Key.ToLowerInvariant()}")
        );
    }

    private static double Ratio(PmcSquad squad, IReadOnlyCollection<PmcCareer> members, string role)
    {
        int count = members.Count(member =>
            ResolveRole(squad, member).Equals(role, StringComparison.OrdinalIgnoreCase));
        return count / (double)members.Count;
    }

    private static string ResolveRole(PmcSquad squad, PmcCareer member)
    {
        if (squad.Roles is not null
            && squad.Roles.TryGetValue(member.Id, out string? assignedRole)
            && !string.IsNullOrWhiteSpace(assignedRole)
            && !assignedRole.Equals("Leader", StringComparison.OrdinalIgnoreCase))
        {
            return assignedRole;
        }

        return member.Archetype switch
        {
            "Veteran" => "Veteran",
            "Aggressive" => "Assault",
            "Survivor" => "Support",
            "Rookie" => "Scout",
            _ => "Rifleman",
        };
    }

    private static double Trait(PmcCareer career, string name)
    {
        if (career.Traits is null || !career.Traits.TryGetValue(name, out double value))
            return 0.5;

        return Math.Clamp(value, 0, 1);
    }
}
