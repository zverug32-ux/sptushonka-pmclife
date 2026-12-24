using System.Text.Json.Nodes;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Utils;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Exposes persistent PMC careers through SPT's native profile search and view endpoints.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PmcProfileService
{
    private const string ZeroMongoId = "000000000000000000000000";

    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounterRepository;
    private readonly JsonUtil _jsonUtil;
    private readonly ISptLogger<PmcProfileService> _logger;

    public PmcProfileService(
        PopulationRepository repository,
        EncounterRepository encounterRepository,
        JsonUtil jsonUtil,
        ISptLogger<PmcProfileService> logger
    )
    {
        _repository = repository;
        _encounterRepository = encounterRepository;
        _jsonUtil = jsonUtil;
        _logger = logger;
    }

    public List<SearchFriendResponse> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 64)
        {
            return [];
        }

        lock (_repository.SyncRoot)
        {
            var results = _repository.State.Careers.Values
                // Roster-only careers have no in-game appearance yet; keep them in the web roster,
                // but don't expose them through the game's profile viewer until they have spawned.
                .Where(c => !c.Retired && c.HasSpawned && (
                    c.Nickname.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || c.SourceNickname.Contains(query, StringComparison.OrdinalIgnoreCase)
                ))
                .Where(HasCompleteAppearance)
                .OrderByDescending(c => c.Nickname.Equals(query, StringComparison.OrdinalIgnoreCase))
                .ThenBy(c => c.Nickname, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Side, StringComparer.Ordinal)
                .Take(50)
                .Where(c => MongoId.IsValidMongoId(c.ProfileId) && c.AccountId > 0)
                .Select(c => new SearchFriendResponse
                {
                    Id = new MongoId(c.ProfileId),
                    Aid = c.AccountId,
                    Info = new UserDialogDetails
                    {
                        Nickname = c.Nickname,
                        Side = c.Side,
                        Level = c.Level,
                        PrestigeLevel = 0,
                        PrestigeGameMode = "regular",
                        MemberCategory = MemberCategory.Default,
                        SelectedMemberCategory = MemberCategory.Default,
                    },
                })
                .ToList();

            _logger.Info($"[PMC Life] Native PMC profile search for '{query}' returned {results.Count} result(s).");
            return results;
        }
    }

    public GetOtherProfileResponse? View(int accountId, MongoId sessionId)
    {
        lock (_repository.SyncRoot)
        {
            PmcCareer? career = _repository.State.Careers.Values.FirstOrDefault(c => c.AccountId == accountId);
            PmcEncounter? encounter = null;

            if (career is null && _encounterRepository.Encounters.TryGetValue(accountId, out var foundEncounter))
            {
                if (!string.Equals(foundEncounter.SessionId, sessionId.ToString(), StringComparison.Ordinal))
                {
                    _logger.Warning($"[PMC Life] Native profile view rejected encounter alias AID={accountId}: session mismatch.");
                    return null;
                }

                encounter = foundEncounter;
                _repository.State.Careers.TryGetValue(encounter.CareerId, out career);
            }

            if (career is null)
            {
                _logger.Warning($"[PMC Life] Native profile view has no matching career for AID={accountId}.");
                return null;
            }

            if (!career.HasSpawned || !MongoId.IsValidMongoId(career.ProfileId))
            {
                _logger.Warning($"[PMC Life] Native profile view skipped for {career.Nickname}: career is not viewable yet.");
                return null;
            }

            if (encounter is null)
            {
                encounter = _encounterRepository.Encounters.Values
                    .Where(e => e.CareerId == career.Id)
                    .OrderByDescending(e => e.GeneratedUtc)
                    .FirstOrDefault();
            }

            int displayedAid = accountId == career.AccountId ? career.AccountId : encounter?.AccountId ?? career.AccountId;
            // The persistent career XP is authoritative for every encounter alias. Using the
            // spawn-time snapshot here would make progression invisible in the native profile.
            int experience = career.Experience;
            JsonObject? customizationSnapshot = ParseCustomization(encounter?.CustomizationJson);

            string? head = GetValidAppearanceId(career.Head, customizationSnapshot, "Head");
            string? body = GetValidAppearanceId(career.Body, customizationSnapshot, "Body");
            string? feet = GetValidAppearanceId(career.Feet, customizationSnapshot, "Feet");
            string? hands = GetValidAppearanceId(career.Hands, customizationSnapshot, "Hands");
            string? voice = GetValidAppearanceId(career.Voice, customizationSnapshot, "Voice");

            // The game client deserializes these values as EFT.MongoID.
            // Never send an empty or malformed appearance ID.
            if (head is null || body is null || feet is null || hands is null || voice is null)
            {
                _logger.Warning(
                    $"[PMC Life] Native profile view skipped for {career.Nickname}: incomplete appearance " +
                    $"(head={head is not null}, body={body is not null}, feet={feet is not null}, " +
                    $"hands={hands is not null}, voice={voice is not null})."
                );
                return null;
            }

            string dogtag = GetValidAppearanceId(null, customizationSnapshot, "DogTag") ?? ZeroMongoId;
            string customizationStash = MongoId.IsValidMongoId(encounter?.CustomizationStash)
                ? encounter!.CustomizationStash
                : ZeroMongoId;

            JsonObject equipmentSnapshot = ParseEquipment(encounter?.EquipmentJson);
            OtherProfileEquipment equipment =
                _jsonUtil.Deserialize<OtherProfileEquipment>(equipmentSnapshot.ToJsonString())
                ?? new OtherProfileEquipment { Id = ZeroMongoId, Items = [] };

            if (!MongoId.IsValidMongoId(equipment.Id))
            {
                equipment.Id = ZeroMongoId;
            }

            equipment.Items ??= [];

            List<CounterKeyValue> counters = [];
            AddCounter(counters, career.Raids, "Sessions", "Pmc");
            AddCounter(counters, career.Survived, "ExitStatus", "Survived", "Pmc");
            AddCounter(counters, career.Deaths, "Deaths");
            AddCounter(counters, career.PmcKills, "KilledPmc");
            AddCounter(counters, career.ScavKills, "KilledScav");
            AddCounter(counters, career.UsecKills, "PmcLife", "UsecKills");
            AddCounter(counters, career.BearKills, "PmcLife", "BearKills");
            AddCounter(counters, career.PlayerKills, "PmcLife", "PlayerKills");
            AddCounter(counters, career.DeathsToPlayer, "PmcLife", "DeathsToPlayer");
            AddCounter(counters, career.NearExtracts, "PmcLife", "NearExtracts");
            AddCounter(counters, career.TotalLootValue, "PmcLife", "LootValue");
            AddCounter(counters, career.TotalPlaytimeSeconds, "OnlineTime");
            AddCounter(counters, career.SimulatedRaids, "PmcLife", "SimulatedRaids");
            AddCounter(counters, career.SimulatedSurvived, "PmcLife", "SimulatedSurvived");
            AddCounter(counters, career.SimulatedDeaths, "PmcLife", "SimulatedDeaths");
            AddCounter(counters, career.Milestones.Count, "PmcLife", "Milestones");

            // Match SPT's native GetOtherProfileResponse model instead of round-tripping
            // a hand-built partial JSON object. The client expects the full profile shape,
            // including dogtag and a valid customization-stash ObjectId.
            var response = new GetOtherProfileResponse
            {
                Id = new MongoId(career.ProfileId),
                Aid = displayedAid,
                Info = new OtherProfileInfo
                {
                    Nickname = career.Nickname,
                    Side = career.Side,
                    Experience = experience,
                    MemberCategory = (int)MemberCategory.Default,
                    BannedState = false,
                    BannedUntil = 0,
                    RegistrationDate = career.CreatedUtc.ToUnixTimeSeconds(),
                },
                Customization = new OtherProfileCustomization
                {
                    Head = head,
                    Body = body,
                    Feet = feet,
                    Hands = hands,
                    Dogtag = dogtag,
                    Voice = voice,
                },
                Skills = new Skills
                {
                    Common = [],
                    Mastering = [],
                    Points = 0,
                },
                Equipment = equipment,
                Achievements = new Dictionary<MongoId, long>(),
                FavoriteItems = [],
                PmcStats = new OtherProfileStats
                {
                    Eft = new OtherProfileSubStats
                    {
                        TotalInGameTime = career.TotalPlaytimeSeconds,
                        OverAllCounters = new OverallCounters { Items = counters },
                    },
                },
                ScavStats = new OtherProfileStats
                {
                    Eft = new OtherProfileSubStats
                    {
                        TotalInGameTime = 0,
                        OverAllCounters = new OverallCounters { Items = [] },
                    },
                },
                Hideout = new Hideout
                {
                    Areas = [],
                    Production = new Dictionary<MongoId, Production?>(),
                    Improvements = new Dictionary<MongoId, HideoutImprovement>(),
                    HideoutCounters = new HideoutCounters(),
                    Seed = BuildHideoutSeed(career),
                    MannequinPoses = new Dictionary<MongoId, MongoId>(),
                    SptUpdateLastRunTimestamp = 0,
                    Customization = new Dictionary<string, MongoId>(),
                },
                CustomizationStash = customizationStash,
                HideoutAreaStashes = new Dictionary<string, MongoId>(),
                Items = [],
            };

            _logger.Info(
                $"[PMC Life] Served native PMC profile: {career.Nickname} ({career.Side}), AID={displayedAid}."
            );
            return response;
        }
    }

    private bool HasCompleteAppearance(PmcCareer career)
    {
        var encounter = _encounterRepository.Encounters.Values
            .Where(item => item.CareerId == career.Id)
            .OrderByDescending(item => item.GeneratedUtc)
            .FirstOrDefault();
        JsonObject? snapshot = ParseCustomization(encounter?.CustomizationJson);

        return GetValidAppearanceId(career.Head, snapshot, "Head") is not null
            && GetValidAppearanceId(career.Body, snapshot, "Body") is not null
            && GetValidAppearanceId(career.Feet, snapshot, "Feet") is not null
            && GetValidAppearanceId(career.Hands, snapshot, "Hands") is not null
            && GetValidAppearanceId(career.Voice, snapshot, "Voice") is not null;
    }

    private static JsonObject? ParseCustomization(string? customizationJson)
    {
        if (string.IsNullOrWhiteSpace(customizationJson))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(customizationJson) as JsonObject;
        }
        catch
        {
            // A malformed optional appearance snapshot must not break profile viewing.
            return null;
        }
    }

    private static string? GetValidAppearanceId(
        string? careerValue,
        JsonObject? customizationSnapshot,
        string propertyName
    )
    {
        if (IsValidMongoId(careerValue))
        {
            return careerValue;
        }

        string? snapshotValue = ReadCustomizationValue(customizationSnapshot, propertyName);
        return IsValidMongoId(snapshotValue) ? snapshotValue : null;
    }

    private static bool IsValidMongoId(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) && MongoId.IsValidMongoId(value);
    }

    private static string? ReadCustomizationValue(JsonObject? snapshot, string propertyName)
    {
        if (snapshot is null)
        {
            return null;
        }

        foreach (var pair in snapshot)
        {
            if (
                pair.Key.Equals(propertyName, StringComparison.OrdinalIgnoreCase)
                && pair.Value is JsonValue jsonValue
                && jsonValue.TryGetValue<string>(out string? value)
            )
            {
                return value;
            }
        }

        return null;
    }

    private static string BuildHideoutSeed(PmcCareer career)
    {
        if (Guid.TryParse(career.Id, out Guid careerGuid))
        {
            return careerGuid.ToString("N");
        }

        return MongoId.IsValidMongoId(career.ProfileId)
            ? career.ProfileId + "00000000"
            : "00000000000000000000000000000000";
    }

    private static JsonObject ParseEquipment(string? equipmentJson)
    {
        if (!string.IsNullOrWhiteSpace(equipmentJson))
        {
            try
            {
                if (JsonNode.Parse(equipmentJson) is JsonObject equipment && equipment["Items"] is JsonArray)
                {
                    return (JsonObject)equipment.DeepClone();
                }
            }
            catch
            {
                // A malformed optional encounter snapshot must not break profile viewing.
            }
        }

        return new JsonObject
        {
            ["Id"] = ZeroMongoId,
            ["Items"] = new JsonArray(),
        };
    }

    private static void AddCounter(List<CounterKeyValue> counters, long value, params string[] key)
    {
        counters.Add(new CounterKeyValue
        {
            Key = new HashSet<string>(key, StringComparer.Ordinal),
            Value = value,
        });
    }
}
