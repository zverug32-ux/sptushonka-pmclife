using System.Text.Json.Nodes;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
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
    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounterRepository;
    private readonly JsonUtil _jsonUtil;

    public PmcProfileService(
        PopulationRepository repository,
        EncounterRepository encounterRepository,
        JsonUtil jsonUtil
    )
    {
        _repository = repository;
        _encounterRepository = encounterRepository;
        _jsonUtil = jsonUtil;
    }

    public List<SearchFriendResponse> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 64)
        {
            return [];
        }

        lock (_repository.SyncRoot)
        {
            return _repository.State.Careers.Values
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
                    return null;
                }

                encounter = foundEncounter;
                _repository.State.Careers.TryGetValue(encounter.CareerId, out career);
            }

            if (
                career is null
                || !career.HasSpawned
                || !MongoId.IsValidMongoId(career.ProfileId)
            )
            {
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
            int experience = accountId == career.AccountId ? career.Experience : encounter?.GeneratedExperience ?? career.Experience;
            JsonObject equipment = ParseEquipment(encounter?.EquipmentJson);
            JsonObject? customizationSnapshot = ParseCustomization(encounter?.CustomizationJson);
            string? head = GetValidAppearanceId(career.Head, customizationSnapshot, "Head");
            string? body = GetValidAppearanceId(career.Body, customizationSnapshot, "Body");
            string? feet = GetValidAppearanceId(career.Feet, customizationSnapshot, "Feet");
            string? hands = GetValidAppearanceId(career.Hands, customizationSnapshot, "Hands");
            string? voice = GetValidAppearanceId(career.Voice, customizationSnapshot, "Voice");

            // The game client deserializes every customization field as EFT.MongoID.
            // If any required ID is missing, let SPT handle the request instead of sending
            // an incomplete PMC profile that the client cannot parse.
            if (head is null || body is null || feet is null || hands is null || voice is null)
            {
                return null;
            }

            var counters = new JsonArray();
            AddCounter(counters, career.Raids, "Sessions", "Pmc");
            AddCounter(counters, career.Survived, "ExitStatus", "Survived", "Pmc");
            AddCounter(counters, career.Deaths, "Deaths");
            AddCounter(counters, career.PmcKills, "KilledPmc");
            AddCounter(counters, career.ScavKills, "KilledScav");
            AddCounter(counters, career.PlayerKills, "PmcLife", "PlayerKills");
            AddCounter(counters, career.DeathsToPlayer, "PmcLife", "DeathsToPlayer");
            AddCounter(counters, career.NearExtracts, "PmcLife", "NearExtracts");
            AddCounter(counters, career.TotalLootValue, "PmcLife", "LootValue");
            AddCounter(counters, career.TotalPlaytimeSeconds, "OnlineTime");
            AddCounter(counters, career.SimulatedRaids, "PmcLife", "SimulatedRaids");
            AddCounter(counters, career.SimulatedSurvived, "PmcLife", "SimulatedSurvived");
            AddCounter(counters, career.SimulatedDeaths, "PmcLife", "SimulatedDeaths");
            AddCounter(counters, career.Milestones.Count, "PmcLife", "Milestones");

            var response = new JsonObject
            {
                ["id"] = career.ProfileId,
                ["aid"] = displayedAid,
                ["info"] = new JsonObject
                {
                    ["nickname"] = career.Nickname,
                    ["side"] = career.Side,
                    ["experience"] = experience,
                    ["PrestigeLevel"] = 0,
                    ["memberCategory"] = (int)MemberCategory.Default,
                    ["SelectedMemberCategory"] = (int)MemberCategory.Default,
                    ["bannedState"] = false,
                    ["bannedUntil"] = 0,
                    ["registrationDate"] = career.CreatedUtc.ToUnixTimeSeconds(),
                },
                ["customization"] = new JsonObject
                {
                    ["head"] = head,
                    ["body"] = body,
                    ["feet"] = feet,
                    ["hands"] = hands,
                    ["voice"] = voice,
                },
                ["skills"] = new JsonObject
                {
                    ["Common"] = new JsonArray(),
                    ["Mastering"] = new JsonArray(),
                    ["Points"] = 0,
                },
                ["equipment"] = equipment,
                ["achievements"] = new JsonObject(),
                ["favoriteItems"] = new JsonArray(),
                ["pmcStats"] = new JsonObject
                {
                    ["eft"] = new JsonObject
                    {
                        ["totalInGameTime"] = career.TotalPlaytimeSeconds,
                        ["overAllCounters"] = new JsonObject { ["Items"] = counters },
                    },
                },
                ["scavStats"] = new JsonObject
                {
                    ["eft"] = new JsonObject
                    {
                        ["totalInGameTime"] = 0,
                        ["overAllCounters"] = new JsonObject { ["Items"] = new JsonArray() },
                    },
                },
                ["hideout"] = new JsonObject
                {
                    ["areas"] = new JsonArray(),
                    ["production"] = new JsonObject(),
                    ["improvements"] = new JsonObject(),
                    ["hideoutCounters"] = new JsonObject(),
                    ["mannequinPoses"] = new JsonObject(),
                    ["customization"] = new JsonObject(),
                },
                ["customizationStash"] = "",
                ["hideoutAreaStashes"] = new JsonObject(),
                ["items"] = new JsonArray(),
            };

            return _jsonUtil.Deserialize<GetOtherProfileResponse>(response.ToJsonString());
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

        string camelCaseName = char.ToLowerInvariant(propertyName[0]) + propertyName[1..];
        foreach (string key in new[] { propertyName, camelCaseName })
        {
            if (
                snapshot.TryGetPropertyValue(key, out JsonNode? node)
                && node is JsonValue jsonValue
                && jsonValue.TryGetValue<string>(out string? value)
            )
            {
                return value;
            }
        }

        return null;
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
            ["Id"] = "000000000000000000000000",
            ["Items"] = new JsonArray(),
        };
    }

    private static void AddCounter(JsonArray counters, long value, params string[] key)
    {
        counters.Add(new JsonObject
        {
            ["Key"] = new JsonArray(key.Select(part => (JsonNode?)JsonValue.Create(part)).ToArray()),
            ["Value"] = value,
        });
    }
}
