using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Owns persistent PMC identity, name-pool seeding and per-spawn encounter aliases.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PopulationService
{
    private readonly PopulationRepository _repository;
    private readonly EncounterRepository _encounterRepository;
    private readonly PmcConfig _pmcConfig;
    private readonly SaveServer _saveServer;
    private readonly JsonUtil _jsonUtil;
    private readonly NemesisService _nemesisService;
    private readonly HashSet<int> _allocatedAccountIds = new();
    private readonly HashSet<string> _allocatedProfileIds = new(StringComparer.OrdinalIgnoreCase);

    public PopulationService(
        PopulationRepository repository,
        EncounterRepository encounterRepository,
        PmcConfig pmcConfig,
        SaveServer saveServer,
        JsonUtil jsonUtil,
        NemesisService nemesisService
    )
    {
        _repository = repository;
        _encounterRepository = encounterRepository;
        _pmcConfig = pmcConfig;
        _saveServer = saveServer;
        _jsonUtil = jsonUtil;
        _nemesisService = nemesisService;
    }

    public void RebuildIndex()
    {
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            state.SourceIndex.Clear();

            foreach (var career in state.Careers.Values)
            {
                if (string.IsNullOrWhiteSpace(career.Side) || string.IsNullOrWhiteSpace(career.SourceNickname))
                {
                    continue;
                }

                state.SourceIndex.TryAdd(PmcIdentityKey.Build(career.Side, career.SourceNickname), career.Id);
            }
        }
    }

    /// <summary>
    /// Reserves player and previously persisted PMC account IDs, then repairs identities
    /// for careers created by schema 1 (which had no EFT-facing profile/account IDs).
    /// </summary>
    public int InitializeIdentities()
    {
        int changed = 0;

        lock (_repository.SyncRoot)
        {
            _allocatedAccountIds.Clear();
            _allocatedProfileIds.Clear();

            foreach (var profile in _saveServer.GetProfiles().Values)
            {
                if (profile.ProfileInfo?.Aid is int playerAid)
                {
                    _allocatedAccountIds.Add(playerAid);
                }
            }

            foreach (var career in _repository.State.Careers.Values)
            {
                if (career.AccountId > 0 && !_allocatedAccountIds.Add(career.AccountId))
                {
                    throw new InvalidDataException($"PMC account ID collision detected for career {career.Id}.");
                }

                if (
                    !string.IsNullOrWhiteSpace(career.ProfileId)
                    && MongoId.IsValidMongoId(career.ProfileId)
                    && !_allocatedProfileIds.Add(career.ProfileId)
                )
                {
                    throw new InvalidDataException($"PMC profile ID collision detected for career {career.Id}.");
                }
            }

            foreach (var encounter in _encounterRepository.Encounters.Values)
            {
                if (!_allocatedAccountIds.Add(encounter.AccountId))
                {
                    throw new InvalidDataException($"PMC encounter account ID collision detected: {encounter.AccountId}.");
                }
            }

            foreach (var career in _repository.State.Careers.Values)
            {
                if (career.AccountId <= 0)
                {
                    career.AccountId = EncounterRepository.AllocateAccountId(_allocatedAccountIds);
                    changed++;
                }

                if (string.IsNullOrWhiteSpace(career.ProfileId) || !MongoId.IsValidMongoId(career.ProfileId))
                {
                    career.ProfileId = EncounterRepository.NewProfileId(_allocatedProfileIds);
                    changed++;
                }

                if (string.IsNullOrWhiteSpace(career.Archetype))
                {
                    career.Archetype = PickArchetype(career.Id);
                    changed++;
                }

                if (career.SurvivalRating is < 0.05 or > 0.95)
                {
                    career.SurvivalRating = 0.2 + StableRoll(career.Id + ":survival") * 0.6;
                    changed++;
                }

                if (career.AggressionRating is < 0.05 or > 0.95)
                {
                    career.AggressionRating = 0.2 + StableRoll(career.Id + ":aggression") * 0.6;
                    changed++;
                }

                if (career.Traits is null || career.Traits.Count == 0)
                {
                    career.Traits = BuildTraits(career);
                    changed++;
                }

                if (string.IsNullOrWhiteSpace(career.Biography))
                {
                    career.Biography = BuildBiography(career);
                    changed++;
                }

                if (career.SkillProgress is null)
                {
                    career.SkillProgress = new Dictionary<string, double>(StringComparer.Ordinal);
                    changed++;
                }

                if (career.Milestones is null)
                {
                    career.Milestones = [];
                    changed++;
                }

                if (career.RecentRaidHistory is null)
                {
                    career.RecentRaidHistory = [];
                    changed++;
                }

                if (career.HasSpawned && career.FirstSpawnUtc <= DateTimeOffset.UnixEpoch)
                {
                    career.FirstSpawnUtc = career.LastSeenUtc > DateTimeOffset.UnixEpoch
                        ? career.LastSeenUtc
                        : career.CreatedUtc;
                    changed++;
                }
            }
        }

        return changed;
    }

    /// <summary>
    /// Creates a persistent career for every configured PMC callsign not already in the roster.
    /// </summary>
    public int SeedFromNamePools()
    {
        int created = 0;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;

            foreach (var (faction, namePool) in _pmcConfig.PmcNames)
            {
                string side;
                if (faction.Equals("usec", StringComparison.OrdinalIgnoreCase))
                {
                    side = "Usec";
                }
                else if (faction.Equals("bear", StringComparison.OrdinalIgnoreCase))
                {
                    side = "Bear";
                }
                else
                {
                    continue;
                }

                var names = namePool.FirstNames
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(name => name.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase);

                foreach (string sourceNickname in names)
                {
                    string sourceKey = PmcIdentityKey.Build(side, sourceNickname);
                    if (
                        state.SourceIndex.TryGetValue(sourceKey, out string? existingId)
                        && state.Careers.ContainsKey(existingId)
                    )
                    {
                        continue;
                    }

                    var career = new PmcCareer
                    {
                        SourceNickname = sourceNickname,
                        Nickname = sourceNickname,
                        Side = side,
                        ProfileId = EncounterRepository.NewProfileId(_allocatedProfileIds),
                        AccountId = EncounterRepository.AllocateAccountId(_allocatedAccountIds),
                        Archetype = PickArchetype(sourceNickname + ":" + side),
                        SurvivalRating = 0.2 + StableRoll(sourceNickname + ":" + side + ":survival") * 0.6,
                        AggressionRating = 0.2 + StableRoll(sourceNickname + ":" + side + ":aggression") * 0.6,
                        Traits = BuildTraitsFromSeed(sourceNickname + ":" + side),
                        Level = 1,
                        Experience = 0,
                        HasSpawned = false,
                        CreatedUtc = now,
                        LastSeenUtc = DateTimeOffset.UnixEpoch,
                    };

                    career.Biography = BuildBiography(career);
                    state.Careers.Add(career.Id, career);
                    state.SourceIndex[sourceKey] = career.Id;
                    created++;
                }
            }
        }

        return created;
    }

    /// <summary>
    /// Observes one native PMC generation, restores its career appearance, creates a unique
    /// encounter alias, persists that alias, and only then publishes it through BotBase.Aid.
    /// </summary>
    /// <returns>True when the population document needs an immediate save.</returns>
    public bool UpdateEncounterGroupId(int accountId, string sessionId, string groupId)
    {
        if (accountId < 1_500_000_000
            || accountId >= 2_000_000_000
            || !MongoId.IsValidMongoId(sessionId)
            || !MongoId.IsValidMongoId(groupId))
        {
            return false;
        }

        lock (_repository.SyncRoot)
        {
            if (!_encounterRepository.Encounters.TryGetValue(accountId, out var encounter)
                || !encounter.SessionId.Equals(sessionId, StringComparison.Ordinal))
            {
                return false;
            }

            if (encounter.SptGroupId.Equals(groupId, StringComparison.Ordinal))
                return false;

            encounter.SptGroupId = groupId;
            _encounterRepository.Save(encounter);
            return true;
        }
    }

    public bool RecordGenerated(BotBase bot, BotGenerationDetails details, MongoId sessionId)
    {
        var info = bot.Info;
        if (
            info is null
            || string.IsNullOrWhiteSpace(info.Nickname)
            || string.IsNullOrWhiteSpace(info.Side)
            || bot.Id is null
        )
        {
            return false;
        }

        string side = info.Side.Trim();
        if (
            !side.Equals("Usec", StringComparison.OrdinalIgnoreCase)
            && !side.Equals("Bear", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        string sourceNickname = info.Nickname.Trim();
        string sourceKey = PmcIdentityKey.Build(side, sourceNickname);

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            DateTimeOffset now = DateTimeOffset.UtcNow;
            bool newCareer = false;

            string? forcedNemesisCareerId = _nemesisService.TryGetSpawnCareerId(
                sessionId.ToString(),
                side,
                now,
                out bool nemesisStateChanged
            );
            PmcCareer? career = null;
            bool isNemesis = false;

            if (!string.IsNullOrWhiteSpace(forcedNemesisCareerId)
                && state.Careers.TryGetValue(forcedNemesisCareerId, out var selectedNemesis)
                && !selectedNemesis.Retired
                && selectedNemesis.Side.Equals(side, StringComparison.OrdinalIgnoreCase))
            {
                career = selectedNemesis;
                isNemesis = true;
            }

            if (career is null
                && state.SourceIndex.TryGetValue(sourceKey, out string? existingCareerId)
                && state.Careers.TryGetValue(existingCareerId, out var existingCareer)
                && !existingCareer.Retired)
            {
                career = existingCareer;
            }

            if (career is null)
            {
                career = new PmcCareer
                {
                    SourceNickname = sourceNickname,
                    Nickname = sourceNickname,
                    Side = side,
                    ProfileId = EncounterRepository.NewProfileId(_allocatedProfileIds),
                    AccountId = EncounterRepository.AllocateAccountId(_allocatedAccountIds),
                    Archetype = PickArchetype(sourceKey),
                    SurvivalRating = 0.2 + StableRoll(sourceKey + ":survival") * 0.6,
                    AggressionRating = 0.2 + StableRoll(sourceKey + ":aggression") * 0.6,
                    Traits = BuildTraitsFromSeed(sourceKey),
                    Experience = info.Experience ?? 0,
                    Level = info.Level ?? 1,
                    HasSpawned = false,
                    CreatedUtc = now,
                    LastSeenUtc = DateTimeOffset.UnixEpoch,
                };

                career.Biography = BuildBiography(career);
                state.Careers.Add(career.Id, career);
                state.SourceIndex[sourceKey] = career.Id;
                newCareer = true;
            }

            if (!isNemesis && _nemesisService.IsCurrentNemesis(sessionId.ToString(), career.Id))
            {
                isNemesis = true;
            }

            bool firstSpawn = !career.HasSpawned;
            if (firstSpawn)
            {
                career.FirstSpawnUtc = now;
            }

            career.LastSeenUtc = now;
            career.HasSpawned = true;
            career.Experience = Math.Max(career.Experience, info.Experience ?? 0);
            career.Level = Math.Max(career.Level, info.Level ?? 1);

            CaptureMissingAppearance(career, bot);
            ApplyAppearance(career, bot);
            info.Nickname = career.Nickname;
            info.LowerNickname = career.Nickname.ToLowerInvariant();

            int encounterAccountId = EncounterRepository.AllocateAccountId(_allocatedAccountIds);
            var encounter = new PmcEncounter
            {
                AccountId = encounterAccountId,
                CareerId = career.Id,
                SessionId = sessionId.ToString(),
                RuntimeProfileId = bot.Id.Value.ToString(),
                SptGroupId = bot.Info?.GroupId ?? string.Empty,
                IsNemesis = isNemesis,
                Map = details.Location ?? "unknown",
                GeneratedUtc = now,
                GeneratedLevel = info.Level ?? career.Level,
                GeneratedExperience = info.Experience ?? career.Experience,
                GeneratedPrestige = info.PrestigeLevel ?? 0,
                EquipmentJson = BuildEquipmentSnapshot(bot),
                CustomizationJson = _jsonUtil.Serialize(bot.Customization) ?? string.Empty,
                CustomizationStash = bot.Inventory?.HideoutCustomizationStashId?.ToString() ?? string.Empty,
            };

            // Save the alias before it becomes visible to SPT/client profile requests.
            _encounterRepository.Save(encounter);
            bot.Aid = encounterAccountId;

            return newCareer || firstSpawn || nemesisStateChanged || isNemesis;
        }
    }

    public int PruneOldEncounters(DateTimeOffset now)
    {
        lock (_repository.SyncRoot)
        {
            return _encounterRepository.Prune(now, TimeSpan.FromDays(30));
        }
    }

    private string BuildEquipmentSnapshot(BotBase bot)
    {
        if (bot.Inventory?.Equipment is null || bot.Inventory.Items is null)
        {
            return string.Empty;
        }

        string itemsJson = _jsonUtil.Serialize(bot.Inventory.Items) ?? "[]";
        var snapshot = new JsonObject
        {
            ["Id"] = bot.Inventory.Equipment.Value.ToString(),
            ["Items"] = JsonNode.Parse(itemsJson) ?? new JsonArray(),
        };

        return snapshot.ToJsonString();
    }

    private static void CaptureMissingAppearance(PmcCareer career, BotBase bot)
    {
        var appearance = bot.Customization;
        if (appearance is null)
        {
            return;
        }

        career.Head = string.IsNullOrWhiteSpace(career.Head) ? appearance.Head?.ToString() ?? string.Empty : career.Head;
        career.Body = string.IsNullOrWhiteSpace(career.Body) ? appearance.Body?.ToString() ?? string.Empty : career.Body;
        career.Feet = string.IsNullOrWhiteSpace(career.Feet) ? appearance.Feet?.ToString() ?? string.Empty : career.Feet;
        career.Hands = string.IsNullOrWhiteSpace(career.Hands) ? appearance.Hands?.ToString() ?? string.Empty : career.Hands;
        career.Voice = string.IsNullOrWhiteSpace(career.Voice) ? appearance.Voice?.ToString() ?? string.Empty : career.Voice;
    }

    private static void ApplyAppearance(PmcCareer career, BotBase bot)
    {
        var appearance = bot.Customization;
        if (appearance is null)
        {
            return;
        }

        if (MongoId.IsValidMongoId(career.Head))
        {
            appearance.Head = new MongoId(career.Head);
        }

        if (MongoId.IsValidMongoId(career.Body))
        {
            appearance.Body = new MongoId(career.Body);
        }

        if (MongoId.IsValidMongoId(career.Feet))
        {
            appearance.Feet = new MongoId(career.Feet);
        }

        if (MongoId.IsValidMongoId(career.Hands))
        {
            appearance.Hands = new MongoId(career.Hands);
        }

        if (MongoId.IsValidMongoId(career.Voice))
        {
            appearance.Voice = new MongoId(career.Voice);
        }
    }

    private static string PickArchetype(string seed)
    {
        string[] archetypes = ["Rookie", "Casual", "Aggressive", "Survivor", "Veteran"];
        int index = (int)(StableRoll(seed + ":archetype") * archetypes.Length);
        return archetypes[Math.Min(index, archetypes.Length - 1)];
    }

    private static Dictionary<string, double> BuildTraits(PmcCareer career) =>
        BuildTraitsFromSeed(career.Id);

    private static Dictionary<string, double> BuildTraitsFromSeed(string seed) => new(StringComparer.Ordinal)
    {
        ["caution"] = StableRoll(seed + ":trait:caution"),
        ["aggression"] = StableRoll(seed + ":trait:aggression"),
        ["teamwork"] = StableRoll(seed + ":trait:teamwork"),
        ["discipline"] = StableRoll(seed + ":trait:discipline"),
        ["curiosity"] = StableRoll(seed + ":trait:curiosity"),
    };

    private static string BuildBiography(PmcCareer career)
    {
        string faction = career.Side == "Bear" ? "BEAR" : "USEC";
        string style = career.Archetype switch
        {
            "Rookie" => "still learning to survive beyond the first contact",
            "Casual" => "prefers measured routes and avoids unnecessary fights",
            "Aggressive" => "known for taking initiative when contact begins",
            "Survivor" => "values extraction and survival over chasing every fight",
            "Veteran" => "experienced, disciplined and difficult to surprise",
            _ => "keeps a low profile",
        };

        return $"{faction} contractor. {style}.";
    }

    private static double StableRoll(string seed)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        uint value = BitConverter.ToUInt32(hash, 0);
        return value / (double)uint.MaxValue;
    }
}
