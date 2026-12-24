using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Maintains a persistent roster keyed by faction and source nickname.
/// Every name in SPT's configured PMC pools is seeded as a career at startup.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PopulationService
{
    private readonly PopulationRepository _repository;
    private readonly PmcConfig _pmcConfig;

    public PopulationService(PopulationRepository repository, PmcConfig pmcConfig)
    {
        _repository = repository;
        _pmcConfig = pmcConfig;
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

                state.SourceIndex.TryAdd(BuildKey(career.Side, career.SourceNickname), career.Id);
            }
        }
    }

    /// <summary>
    /// Creates a persistent career for every configured PMC callsign not already in the roster.
    /// This makes a callsign map to the same career across separate raids and server restarts.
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
                    string sourceKey = BuildKey(side, sourceNickname);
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
                        Level = 1,
                        Experience = 0,
                        HasSpawned = false,
                        CreatedUtc = now,
                        LastSeenUtc = DateTimeOffset.UnixEpoch,
                    };

                    state.Careers.Add(career.Id, career);
                    state.SourceIndex[sourceKey] = career.Id;
                    created++;
                }
            }
        }

        return created;
    }

    /// <returns>True when a new persistent career was created.</returns>
    public bool ObserveGenerated(BotBase bot)
    {
        var info = bot.Info;
        if (
            info is null
            || string.IsNullOrWhiteSpace(info.Nickname)
            || string.IsNullOrWhiteSpace(info.Side)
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
        string sourceKey = BuildKey(side, sourceNickname);

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            DateTimeOffset now = DateTimeOffset.UtcNow;

            if (
                state.SourceIndex.TryGetValue(sourceKey, out string? careerId)
                && state.Careers.TryGetValue(careerId, out var existing)
            )
            {
                bool firstSpawn = !existing.HasSpawned;
                existing.LastSeenUtc = now;
                existing.HasSpawned = true;
                existing.Experience = Math.Max(existing.Experience, info.Experience ?? 0);
                existing.Level = Math.Max(existing.Level, info.Level ?? 1);

                CaptureMissingAppearance(existing, bot);
                ApplyAppearance(existing, bot);
                info.Nickname = existing.Nickname;
                info.LowerNickname = existing.Nickname.ToLowerInvariant();
                return firstSpawn;
            }

            var career = new PmcCareer
            {
                SourceNickname = sourceNickname,
                Nickname = sourceNickname,
                Side = side,
                Experience = info.Experience ?? 0,
                Level = info.Level ?? 1,
                HasSpawned = true,
                CreatedUtc = now,
                LastSeenUtc = now,
            };

            CaptureMissingAppearance(career, bot);

            state.Careers.Add(career.Id, career);
            state.SourceIndex[sourceKey] = career.Id;

            info.Nickname = career.Nickname;
            info.LowerNickname = career.Nickname.ToLowerInvariant();
            return true;
        }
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

    private static string BuildKey(string side, string nickname)
    {
        return side.Trim().ToLowerInvariant() + ":" + nickname.Trim().ToLowerInvariant();
    }
}
