using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Resolves generated PMCs to persistent careers.
/// The first prototype uses faction + source nickname as its matching key.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PopulationService
{
    private readonly PopulationRepository _repository;

    public PopulationService(PopulationRepository repository)
    {
        _repository = repository;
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

            if (
                state.SourceIndex.TryGetValue(sourceKey, out string? careerId)
                && state.Careers.TryGetValue(careerId, out var existing)
            )
            {
                existing.LastSeenUtc = DateTimeOffset.UtcNow;
                existing.Experience = Math.Max(existing.Experience, info.Experience ?? 0);
                existing.Level = Math.Max(existing.Level, info.Level ?? 1);

                ApplyAppearance(existing, bot);
                info.Nickname = existing.Nickname;
                info.LowerNickname = existing.Nickname.ToLowerInvariant();
                return false;
            }

            var career = new PmcCareer
            {
                SourceNickname = sourceNickname,
                Nickname = sourceNickname,
                Side = side,
                Experience = info.Experience ?? 0,
                Level = info.Level ?? 1,
                CreatedUtc = DateTimeOffset.UtcNow,
                LastSeenUtc = DateTimeOffset.UtcNow,
            };

            CaptureAppearance(career, bot);

            state.Careers.Add(career.Id, career);
            state.SourceIndex[sourceKey] = career.Id;

            info.Nickname = career.Nickname;
            info.LowerNickname = career.Nickname.ToLowerInvariant();
            return true;
        }
    }

    private static void CaptureAppearance(PmcCareer career, BotBase bot)
    {
        var appearance = bot.Customization;
        if (appearance is null)
        {
            return;
        }

        career.Head = appearance.Head?.ToString() ?? string.Empty;
        career.Body = appearance.Body?.ToString() ?? string.Empty;
        career.Feet = appearance.Feet?.ToString() ?? string.Empty;
        career.Hands = appearance.Hands?.ToString() ?? string.Empty;
        career.Voice = appearance.Voice?.ToString() ?? string.Empty;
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
