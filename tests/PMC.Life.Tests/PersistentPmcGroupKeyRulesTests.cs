using PMC.Life.Client;
using Xunit;

namespace PMC.Life.Tests;

public sealed class PersistentPmcGroupKeyRulesTests
{
    [Fact]
    public void SamePersistentSquadReusesGroupAcrossDifferentSpawnWaves()
    {
        string? first = PersistentPmcGroupKeyRules.Build(
            "0123456789abcdef01234567", new IntPtr(101), "pmcUSEC", "Customs", true);
        string? second = PersistentPmcGroupKeyRules.Build(
            "0123456789abcdef01234567", new IntPtr(202), "pmcUSEC", "Customs", false);

        Assert.NotNull(first);
        Assert.Equal(first, second);
    }

    [Fact]
    public void DifferentPersistentSquadsDoNotMergeInsideOneSpawnWave()
    {
        string? first = PersistentPmcGroupKeyRules.Build(
            "0123456789abcdef01234567", new IntPtr(101), "pmcUSEC", "Customs", true);
        string? second = PersistentPmcGroupKeyRules.Build(
            "fedcba9876543210fedcba98", new IntPtr(101), "pmcUSEC", "Customs", true);

        Assert.NotNull(first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void MissingPersistentIdentityFallsBackToTheNativeSpawnWave()
    {
        string? first = PersistentPmcGroupKeyRules.Build(
            string.Empty, new IntPtr(101), "pmcUSEC", "Customs", true);
        string? sameWave = PersistentPmcGroupKeyRules.Build(
            null, new IntPtr(101), "pmcUSEC", "Customs", true);
        string? otherWave = PersistentPmcGroupKeyRules.Build(
            null, new IntPtr(202), "pmcUSEC", "Customs", true);

        Assert.NotNull(first);
        Assert.Equal(first, sameWave);
        Assert.NotEqual(first, otherWave);
    }

    [Fact]
    public void ZeroGroupIdIsNotTreatedAsPersistentIdentity()
    {
        string? grouped = PersistentPmcGroupKeyRules.Build(
            "000000000000000000000000", new IntPtr(101), "pmcUSEC", "Customs", true);
        string? ungrouped = PersistentPmcGroupKeyRules.Build(
            "000000000000000000000000", new IntPtr(101), "pmcUSEC", "Customs", false);

        Assert.StartsWith("wave:", grouped);
        Assert.Null(ungrouped);
    }

    [Fact]
    public void PersistentGroupIsScopedToRoleAndZone()
    {
        const string groupId = "0123456789abcdef01234567";
        string? customsUsec = PersistentPmcGroupKeyRules.Build(groupId, IntPtr.Zero, "pmcUSEC", "Customs", false);
        string? woodsUsec = PersistentPmcGroupKeyRules.Build(groupId, IntPtr.Zero, "pmcUSEC", "Woods", false);
        string? customsBear = PersistentPmcGroupKeyRules.Build(groupId, IntPtr.Zero, "pmcBEAR", "Customs", false);

        Assert.NotEqual(customsUsec, woodsUsec);
        Assert.NotEqual(customsUsec, customsBear);
    }
}
