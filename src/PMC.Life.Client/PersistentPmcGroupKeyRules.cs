namespace PMC.Life.Client;

internal static class PersistentPmcGroupKeyRules
{
    private const string ZeroGroupId = "000000000000000000000000";

    internal static bool HasGroupId(string? groupId) =>
        !string.IsNullOrWhiteSpace(groupId)
        && !groupId.Equals(ZeroGroupId, StringComparison.OrdinalIgnoreCase);

    internal static string? Build(
        string? profileGroupId,
        IntPtr wavePointer,
        string role,
        string zoneName,
        bool shallBeGroup
    )
    {
        string normalizedRole = (role ?? string.Empty).Trim().ToLowerInvariant();
        string normalizedZone = (zoneName ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedRole.Length == 0)
            return null;

        if (HasGroupId(profileGroupId))
        {
            return $"profile:{profileGroupId!.Trim().ToLowerInvariant()}:{normalizedRole}:{normalizedZone}";
        }

        if (!shallBeGroup)
            return null;

        return $"wave:{wavePointer.ToInt64():X}:{normalizedRole}:{normalizedZone}";
    }
}
