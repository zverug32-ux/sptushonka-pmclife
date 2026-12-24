using PMC.Life.Server.Models;
using PMC.Life.Server.Runtime;
using Xunit;

namespace PMC.Life.Tests;

public sealed class SquadTacticsRulesTests
{
    [Fact]
    public void SupportScoutAndVeteranRolesImproveSimulatedSurvival()
    {
        var members = CreateMembers();
        var tactical = CreateSquad(
            members,
            ("leader", "Leader"),
            ("support", "Support"),
            ("scout", "Scout"),
            ("assault", "Assault")
        );
        var plain = CreateSquad(
            members,
            ("leader", "Leader"),
            ("support", "Rifleman"),
            ("scout", "Rifleman"),
            ("assault", "Rifleman")
        );

        Assert.True(
            SquadTacticsRules.Calculate(tactical, members).SurvivalChanceBonus
            > SquadTacticsRules.Calculate(plain, members).SurvivalChanceBonus
        );
    }

    [Fact]
    public void AssaultRoleImprovesSimulatedCombatOutput()
    {
        var members = CreateMembers();
        var assault = CreateSquad(
            members,
            ("leader", "Leader"),
            ("support", "Assault"),
            ("scout", "Assault"),
            ("assault", "Assault")
        );
        var support = CreateSquad(
            members,
            ("leader", "Leader"),
            ("support", "Support"),
            ("scout", "Support"),
            ("assault", "Support")
        );

        Assert.True(
            SquadTacticsRules.Calculate(assault, members).KillChanceBonus
            > SquadTacticsRules.Calculate(support, members).KillChanceBonus
        );
    }

    [Fact]
    public void LeaderTeamworkAndDisciplineImproveOperationReadiness()
    {
        var members = CreateMembers();
        members[0].Traits["teamwork"] = 0.95;
        members[0].Traits["discipline"] = 0.95;
        var capableLeader = CreateSquad(members, ("leader", "Leader"), ("support", "Rifleman"), ("scout", "Rifleman"), ("assault", "Rifleman"));
        double capableLeaderBonus = SquadTacticsRules.Calculate(capableLeader, members).OperationChanceBonus;

        members[0].Traits["teamwork"] = 0.05;
        members[0].Traits["discipline"] = 0.05;
        var weakLeader = CreateSquad(members, ("leader", "Leader"), ("support", "Rifleman"), ("scout", "Rifleman"), ("assault", "Rifleman"));
        double weakLeaderBonus = SquadTacticsRules.Calculate(weakLeader, members).OperationChanceBonus;

        Assert.True(capableLeaderBonus > weakLeaderBonus);
    }

    [Fact]
    public void MissingTraitsAndRolesUseNeutralSafeDefaults()
    {
        var members = new List<PmcCareer>
        {
            new() { Id = "leader", Archetype = "Casual", Traits = new Dictionary<string, double>() },
            new() { Id = "member", Archetype = "Casual", Traits = new Dictionary<string, double>() },
        };
        var squad = new PmcSquad
        {
            LeaderCareerId = "leader",
            Roles = new Dictionary<string, string>
            {
                ["leader"] = "Leader",
                ["member"] = "Rifleman",
            },
        };

        SquadTacticsModifiers modifiers = SquadTacticsRules.Calculate(squad, members);

        Assert.Equal(0, modifiers.OperationChanceBonus);
        Assert.Equal(0, modifiers.SurvivalChanceBonus);
        Assert.Equal(0, modifiers.KillChanceBonus);
        Assert.Equal("2 rifleman", SquadTacticsRules.DescribeComposition(squad, members));
    }

    private static List<PmcCareer> CreateMembers() =>
    [
        CreateMember("leader", "Veteran"),
        CreateMember("support", "Survivor"),
        CreateMember("scout", "Rookie"),
        CreateMember("assault", "Aggressive"),
    ];

    private static PmcCareer CreateMember(string id, string archetype) => new()
    {
        Id = id,
        Archetype = archetype,
        Traits = new Dictionary<string, double>
        {
            ["teamwork"] = 0.5,
            ["discipline"] = 0.5,
            ["caution"] = 0.5,
            ["aggression"] = 0.5,
        },
    };

    private static PmcSquad CreateSquad(
        IReadOnlyCollection<PmcCareer> members,
        params (string CareerId, string Role)[] roles
    ) => new()
    {
        LeaderCareerId = "leader",
        Roles = roles.ToDictionary(item => item.CareerId, item => item.Role, StringComparer.Ordinal),
        MemberCareerIds = members.Select(member => member.Id).ToList(),
    };
}
