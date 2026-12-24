using System.Text;

namespace PMC.Life.Server.Models;

/// <summary>
/// Canonical source key shared by population indexing and squad assignment.
/// </summary>
public static class PmcIdentityKey
{
    public static string Build(string side, string nickname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(side);
        ArgumentException.ThrowIfNullOrWhiteSpace(nickname);

        return side.Trim().ToUpperInvariant()
            + ":"
            + nickname.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
