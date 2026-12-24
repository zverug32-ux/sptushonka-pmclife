using System.Security.Cryptography;
using System.Text;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Maintains persistent PMC squads, correlates native SPT groups and assigns a stable profile
/// GroupId to returning members when SPT leaves it unset. It does not alter TeamId or choose spawn slots.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SquadService
{
    private const string ZeroGroupId = "000000000000000000000000";

    private static readonly string[] SquadNames =
    [
        "Grey Wolves", "Northstar", "Blue Ridge", "Iron Ward",
        "Raven Cell", "Dustline", "Silent Company", "Cold Echo",
        "Stone Vipers", "Night Relay", "Redoubt", "Long Watch"
    ];

    private readonly PopulationRepository _repository;
    private readonly Dictionary<string, string> _activeGroupAssignments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _activeSquadGroupIds = new(StringComparer.Ordinal);

    public SquadService(PopulationRepository repository)
    {
        _repository = repository;
    }

    public int Repair()
    {
        int changes = 0;
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            var usedSquadNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var squad in state.Squads.Values.OrderBy(item => item.CreatedUtc).ThenBy(item => item.Id).ToArray())
            {
                if (string.IsNullOrWhiteSpace(squad.Name) || !usedSquadNames.Add(squad.Name))
                {
                    squad.Name = PickSquadName(squad.Id);
                    while (!usedSquadNames.Add(squad.Name))
                    {
                        squad.Name += "X";
                    }
                    changes++;
                }
                squad.MemberCareerIds = squad.MemberCareerIds
                    .Where(id => state.Careers.TryGetValue(id, out var career) && !career.Retired && career.Side == squad.Side)
                    .Distinct(StringComparer.Ordinal)
                    .Take(4)
                    .ToList();

                foreach (string careerId in squad.MemberCareerIds)
                {
                    if (state.Careers[careerId].SquadId != squad.Id)
                    {
                        state.Careers[careerId].SquadId = squad.Id;
                        changes++;
                    }
                }

                foreach (string careerId in state.Careers.Values
                    .Where(c => c.SquadId == squad.Id && !squad.MemberCareerIds.Contains(c.Id, StringComparer.Ordinal))
                    .Select(c => c.Id)
                    .ToArray())
                {
                    state.Careers[careerId].SquadId = string.Empty;
                    changes++;
                }

                if (squad.MemberCareerIds.Count == 0)
                {
                    state.Squads.Remove(squad.Id);
                    changes++;
                    continue;
                }

                if (!squad.MemberCareerIds.Contains(squad.LeaderCareerId, StringComparer.Ordinal))
                {
                    squad.LeaderCareerId = squad.MemberCareerIds[0];
                    squad.Roles[squad.LeaderCareerId] = "Leader";
                    changes++;
                }
            }

            return changes;
        }
    }

    public bool TryAssignPersistentGroupId(BotBase bot, string sessionId)
    {
        if (bot.Info is null
            || string.IsNullOrWhiteSpace(bot.Info.Side)
            || string.IsNullOrWhiteSpace(bot.Info.Nickname)
            || string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        string currentGroupId = bot.Info.GroupId ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(currentGroupId)
            && !currentGroupId.Equals(ZeroGroupId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            string sourceKey = PmcIdentityKey.Build(bot.Info.Side, bot.Info.Nickname);
            if (!state.SourceIndex.TryGetValue(sourceKey, out string? careerId)
                || !state.Careers.TryGetValue(careerId, out var career)
                || string.IsNullOrWhiteSpace(career.SquadId)
                || !state.Squads.TryGetValue(career.SquadId, out var squad)
                || squad.Disbanded)
            {
                return false;
            }

            string squadKey = $"{sessionId}:{squad.Id}";
            if (!_activeSquadGroupIds.TryGetValue(squadKey, out string? groupId))
            {
                groupId = PersistentSquadGroupIdRules.Build(sessionId, squad.Id);
                _activeSquadGroupIds[squadKey] = groupId;
            }

            string groupKey = $"{sessionId}:{groupId}";
            _activeGroupAssignments[groupKey] = squad.Id;
            bot.Info.GroupId = groupId;

            if (_activeGroupAssignments.Count > 1024)
            {
                _activeGroupAssignments.Clear();
                _activeSquadGroupIds.Clear();
                _activeGroupAssignments[groupKey] = squad.Id;
                _activeSquadGroupIds[squadKey] = groupId;
            }

            return true;
        }
    }

    public bool AssignIfEligible(string side, string nickname, string? sptGroupId, string sessionId)
    {
        if (string.IsNullOrWhiteSpace(side) || string.IsNullOrWhiteSpace(nickname))
        {
            return false;
        }

        string sourceKey = PmcIdentityKey.Build(side, nickname);
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (
                !state.SourceIndex.TryGetValue(sourceKey, out string? careerId)
                || !state.Careers.TryGetValue(careerId, out var career)
                || !career.HasSpawned
                || career.Retired
            )
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(sptGroupId)
                && !sptGroupId.Equals(ZeroGroupId, StringComparison.OrdinalIgnoreCase))
            {
                return AssignObservedGroup(career, sptGroupId, sessionId);
            }

            if (!string.IsNullOrWhiteSpace(career.SquadId))
            {
                return false;
            }

            var existingSquad = state.Squads.Values
                .Where(s => !s.Disbanded && s.Side == career.Side && s.MemberCareerIds.Count < 4)
                .OrderByDescending(s => s.MemberCareerIds.Count)
                .ThenBy(s => s.CreatedUtc)
                .FirstOrDefault();

            var squad = existingSquad ?? CreateSquad(career);
            AddMember(squad, career);
            return true;
        }
    }

    private bool AssignObservedGroup(PmcCareer career, string sptGroupId, string sessionId)
    {
        var state = _repository.State;
        string groupKey = sessionId + ":" + sptGroupId;

        if (_activeGroupAssignments.TryGetValue(groupKey, out string? assignedSquadId))
        {
            if (string.IsNullOrWhiteSpace(assignedSquadId)
                || !state.Squads.TryGetValue(assignedSquadId, out var assignedSquad)
                || assignedSquad.Disbanded
                || assignedSquad.Side != career.Side)
            {
                if (!string.IsNullOrWhiteSpace(career.SquadId)
                    && state.Squads.TryGetValue(career.SquadId, out var previousAssignment))
                {
                    previousAssignment.MemberCareerIds.Remove(career.Id);
                    previousAssignment.Roles.Remove(career.Id);
                }

                var replacementSquad = CreateSquad(career);
                AddMember(replacementSquad, career);
                _activeGroupAssignments[groupKey] = replacementSquad.Id;
                _activeSquadGroupIds.TryAdd($"{sessionId}:{replacementSquad.Id}", sptGroupId);
                return true;
            }

            _activeSquadGroupIds.TryAdd($"{sessionId}:{assignedSquad.Id}", sptGroupId);
            if (career.SquadId == assignedSquad.Id)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(career.SquadId)
                && state.Squads.TryGetValue(career.SquadId, out var previousSquad))
            {
                previousSquad.MemberCareerIds.Remove(career.Id);
                previousSquad.Roles.Remove(career.Id);
            }

            if (assignedSquad.MemberCareerIds.Count >= 4)
            {
                var overflowSquad = CreateSquad(career);
                AddMember(overflowSquad, career);
                _activeGroupAssignments[groupKey] = overflowSquad.Id;
                _activeSquadGroupIds.TryAdd($"{sessionId}:{overflowSquad.Id}", sptGroupId);
                return true;
            }

            AddMember(assignedSquad, career);
            return true;
        }

        // If this PMC already belongs to a persistent squad, correlate the native SPT
        // group with it. Otherwise create a squad for this group; every spawned PMC is assigned.
        if (!string.IsNullOrWhiteSpace(career.SquadId)
            && state.Squads.TryGetValue(career.SquadId, out var currentSquad)
            && !currentSquad.Disbanded
            && currentSquad.Side == career.Side
            && currentSquad.MemberCareerIds.Count < 4)
        {
            _activeGroupAssignments[groupKey] = currentSquad.Id;
            _activeSquadGroupIds.TryAdd($"{sessionId}:{currentSquad.Id}", sptGroupId);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(career.SquadId)
            && state.Squads.TryGetValue(career.SquadId, out var fullSquad))
        {
            fullSquad.MemberCareerIds.Remove(career.Id);
            fullSquad.Roles.Remove(career.Id);
        }

        var createdSquad = CreateSquad(career);
        AddMember(createdSquad, career);
        _activeGroupAssignments[groupKey] = createdSquad.Id;
        _activeSquadGroupIds.TryAdd($"{sessionId}:{createdSquad.Id}", sptGroupId);

        if (_activeGroupAssignments.Count > 1024)
        {
            _activeGroupAssignments.Clear();
            _activeSquadGroupIds.Clear();
            _activeGroupAssignments[groupKey] = createdSquad.Id;
            _activeSquadGroupIds[$"{sessionId}:{createdSquad.Id}"] = sptGroupId;
        }

        return true;
    }

    private PmcSquad CreateSquad(PmcCareer career)
    {
        string id = Guid.NewGuid().ToString("N");
        var squad = new PmcSquad
        {
            Id = id,
            Name = PickSquadName(id),
            Side = career.Side,
            CreatedUtc = DateTimeOffset.UtcNow,
            LastActiveUtc = DateTimeOffset.UtcNow,
            Cohesion = 35 + StableRoll(id + ":cohesion") * 45,
        };
        _repository.State.Squads.Add(squad.Id, squad);
        return squad;
    }

    private static void AddMember(PmcSquad squad, PmcCareer career)
    {
        if (squad.MemberCareerIds.Contains(career.Id, StringComparer.Ordinal))
        {
            return;
        }

        squad.MemberCareerIds.Add(career.Id);
        squad.Roles[career.Id] = RoleFor(career.Archetype);
        if (string.IsNullOrWhiteSpace(squad.LeaderCareerId))
        {
            squad.LeaderCareerId = career.Id;
            squad.Roles[career.Id] = "Leader";
        }

        squad.LastActiveUtc = DateTimeOffset.UtcNow;
        career.SquadId = squad.Id;
    }

    public void RecordObservedOutcome(
        PopulationState state,
        PmcCareer career,
        PmcEncounter encounter,
        PmcRaidOutcomeReport report
    )
    {
        if (string.IsNullOrWhiteSpace(encounter.SptGroupId)
            || encounter.SptGroupId.Equals(ZeroGroupId, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(career.SquadId)
            || !state.Squads.TryGetValue(career.SquadId, out var squad)
            || squad.Disbanded)
        {
            return;
        }

        string operationEventId = $"{report.RaidId}:squad-operation:{squad.Id}";
        if (!state.EventLedger.ContainsKey(operationEventId))
        {
            squad.ObservedOperations++;
            state.EventLedger[operationEventId] = new PmcRaidEvent
            {
                EventId = operationEventId,
                RaidId = report.RaidId,
                EventType = "SquadObservedOperation",
                CareerId = career.Id,
                OccurredUtc = report.OccurredUtc,
            };
        }

        squad.ObservedKills += report.PmcKills;
        if (report.KilledPlayer) squad.ObservedPlayerKills++;
        if (report.Outcome == "Survived")
        {
            squad.ObservedSurvivals++;
            squad.Reputation += 1.0;
            squad.Cohesion = Math.Clamp(squad.Cohesion + 0.15, 0, 100);
        }
        else if (report.Outcome == "Died")
        {
            squad.ObservedLosses++;
            squad.Reputation -= 1.5;
            squad.Cohesion = Math.Clamp(squad.Cohesion - 0.5, 0, 100);
        }

        squad.Reputation = Math.Clamp(
            squad.Reputation + report.PmcKills * 0.65 + (report.KilledPlayer ? 1.5 : 0),
            -100,
            100
        );
        squad.LastObservedUtc = report.OccurredUtc;
        squad.LastActiveUtc = report.OccurredUtc;
    }

    public PmcSquad? GetForCareer(string careerId)
    {
        lock (_repository.SyncRoot)
        {
            if (!_repository.State.Careers.TryGetValue(careerId, out var career))
            {
                return null;
            }

            return !string.IsNullOrWhiteSpace(career.SquadId)
                ? _repository.State.Squads.GetValueOrDefault(career.SquadId)
                : null;
        }
    }

    private static string RoleFor(string archetype) => archetype switch
    {
        "Veteran" => "Veteran",
        "Aggressive" => "Assault",
        "Survivor" => "Support",
        "Rookie" => "Scout",
        _ => "Rifleman",
    };

    private static string PickSquadName(string seed)
    {
        int index = (int)(StableRoll(seed + ":name") * SquadNames.Length);
        string baseName = SquadNames[Math.Min(index, SquadNames.Length - 1)];
        string suffix = seed.Length >= 6 ? seed[..6].ToUpperInvariant() : seed.ToUpperInvariant();
        return $"{baseName} {suffix}";
    }

    private static double StableRoll(string seed)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        uint value = BitConverter.ToUInt32(hash, 0);
        return value / (double)uint.MaxValue;
    }
}
