using System.Security.Cryptography;
using System.Text;

namespace PMC.Life.Server.Runtime;

public static class PersistentSquadGroupIdRules
{
    public static string Build(string sessionId, string squadId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            throw new ArgumentException("Session ID is required.", nameof(sessionId));
        if (string.IsNullOrWhiteSpace(squadId))
            throw new ArgumentException("Squad ID is required.", nameof(squadId));

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"pmclife-group:{sessionId}:{squadId}"));
        return Convert.ToHexString(hash.AsSpan(0, 12)).ToLowerInvariant();
    }
}
