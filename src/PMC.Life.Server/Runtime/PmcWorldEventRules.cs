using PMC.Life.Server.Models;

namespace PMC.Life.Server.Runtime;

public static class PmcWorldEventRules
{
    public const int MaximumWorldEvents = 500;

    public static bool Record(PopulationState state, PmcWorldEvent worldEvent)
    {
        state.WorldEvents ??= [];
        if (string.IsNullOrWhiteSpace(worldEvent.Id)
            || state.WorldEvents.Any(existing => existing.Id == worldEvent.Id))
        {
            return false;
        }

        state.WorldEvents.Add(worldEvent);
        if (state.WorldEvents.Count > MaximumWorldEvents)
        {
            var removeIds = state.WorldEvents
                .OrderBy(item => item.OccurredUtc)
                .Take(state.WorldEvents.Count - MaximumWorldEvents)
                .Select(item => item.Id)
                .ToHashSet(StringComparer.Ordinal);
            state.WorldEvents.RemoveAll(item => removeIds.Contains(item.Id));
        }

        return true;
    }
}
