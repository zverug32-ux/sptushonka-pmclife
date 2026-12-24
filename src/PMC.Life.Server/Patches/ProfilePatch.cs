using System.Reflection;
using HarmonyLib;
using PMC.Life.Server.Runtime;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace PMC.Life.Server.Patches;

/// <summary>
/// Adds persistent PMC careers to the native profile search and profile view endpoints.
/// Unknown IDs fall through to SPT's original implementation.
/// </summary>
internal static class ProfilePatch
{
    private static PmcProfileService? _profiles;

    public static bool TryInstall(Harmony harmony, PmcProfileService profiles)
    {
        MethodInfo? search = AccessTools.Method(
            typeof(ProfileController),
            nameof(ProfileController.SearchProfiles),
            [typeof(SearchProfilesRequestData), typeof(MongoId)]
        );
        MethodInfo? view = AccessTools.Method(
            typeof(ProfileController),
            nameof(ProfileController.GetOtherProfile),
            [typeof(MongoId), typeof(GetOtherProfileRequest)]
        );

        if (
            search?.ReturnType != typeof(List<SearchFriendResponse>)
            || view?.ReturnType != typeof(GetOtherProfileResponse)
        )
        {
            return false;
        }

        _profiles = profiles;
        harmony.Patch(
            search,
            postfix: new HarmonyMethod(typeof(ProfilePatch), nameof(AfterSearch))
        );
        harmony.Patch(
            view,
            prefix: new HarmonyMethod(typeof(ProfilePatch), nameof(BeforeView))
        );

        return true;
    }

    private static void AfterSearch(
        SearchProfilesRequestData __0,
        MongoId __1,
        ref List<SearchFriendResponse> __result
    )
    {
        try
        {
            var additions = _profiles?.Search(__0.Nickname ?? string.Empty) ?? [];
            var existingAids = (__result ?? []).Where(x => x.Aid.HasValue).Select(x => x.Aid!.Value).ToHashSet();
            __result = (__result ?? [])
                .Concat(additions.Where(x => x.Aid.HasValue && !existingAids.Contains(x.Aid.Value)))
                .Take(100)
                .ToList();
        }
        catch
        {
            // Profile search must never break SPT's native result.
        }
    }

    private static bool BeforeView(
        MongoId __0,
        GetOtherProfileRequest __1,
        ref GetOtherProfileResponse __result
    )
    {
        try
        {
            if (
                int.TryParse(__1.AccountId, out int accountId)
                && _profiles?.View(accountId, __0) is GetOtherProfileResponse profile
            )
            {
                __result = profile;
                return false;
            }
        }
        catch
        {
            // Unknown or invalid PMC profile requests fall through to SPT.
        }

        return true;
    }

    public static void Clear()
    {
        _profiles = null;
    }
}
