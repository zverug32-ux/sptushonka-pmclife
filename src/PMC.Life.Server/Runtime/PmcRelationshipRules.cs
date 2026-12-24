using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

public static class PmcRelationshipRules
{
    public static void ApplyCombat(PmcRelationship relationship, string attackerCareerId, DateTimeOffset occurredUtc)
    {
        if (relationship.CareerAId == attackerCareerId)
            relationship.KillsByA++;
        else
            relationship.KillsByB++;

        relationship.Rivalry = Math.Clamp(relationship.Rivalry + 20, 0, 100);
        relationship.Affinity = Math.Clamp(relationship.Affinity - 12, -100, 100);
        relationship.LastInteractionUtc = occurredUtc;
    }

    public static void ApplyCoRaid(PmcRelationship relationship, DateTimeOffset occurredUtc, bool simulated = false)
    {
        relationship.SharedRaids++;
        if (simulated)
            relationship.SimulatedSharedRaids++;
        else
            relationship.ObservedSharedRaids++;
        relationship.Affinity = Math.Clamp(relationship.Affinity + 3, -100, 100);
        relationship.Rivalry = Math.Clamp(relationship.Rivalry - 2, 0, 100);
        relationship.LastInteractionUtc = occurredUtc;
    }
}
