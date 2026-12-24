using System.Security.Cryptography;
using System.Text;
using PMC.Life.Server.Models;
using PMC.Life.Server.Persistence;
using SPTarkov.DI.Annotations;

namespace PMC.Life.Server.Runtime;

/// <summary>
/// Builds and maintains persistent PMC squads from careers that have actually spawned.
/// Squad membership is world metadata for now; it does not yet force SPT to spawn a squad together.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SquadService
{
    private static readonly string[] SquadNames =
    [
        "Grey Wolves", "Northstar", "Black Tide", "Iron Ward",
        "Raven Cell", "Dustline", "Silent Company", "Cold Echo",
        "Stone Vipers", "Night Relay", "Redoubt", "Long Watch"
    ];

    private readonly PopulationRepository _repository;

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
            foreach (var squad in state.Squads.Values.ToArray())
            {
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

    public bool AssignIfEligible(string side, string nickname)
    {
        if (string.IsNullOrWhiteSpace(side) || string.IsNullOrWhiteSpace(nickname))
        {
            return false;
        }

        string sourceKey = BuildKey(side, nickname);
        lock (_repository.SyncRoot)
        {
            var state = _repository.State;
            if (
                !state.SourceIndex.TryGetValue(sourceKey, out string? careerId)
                || !state.Careers.TryGetValue(careerId, out var career)
                || !career.HasSpawned
                || career.Retired
                || !string.IsNullOrWhiteSpace(career.SquadId)
            )
            {
                return false;
            }

            // Not every PMC belongs to a formal squad. This choice is stable across restarts.
            if (StableRoll(career.Id + ":squad-interest") >= 0.32)
            {
                return false;
            }

            var squad = state.Squads.Values
                .Where(s => !s.Disbanded && s.Side == career.Side && s.MemberCareerIds.Count < 4)
                .OrderByDescending(s => s.MemberCareerIds.Count)
                .ThenBy(s => s.CreatedUtc)
                .FirstOrDefault();

            if (squad is null)
            {
                string id = Guid.NewGuid().ToString("N");
                squad = new PmcSquad
                {
                    Id = id,
                    Name = PickSquadName(id),
                    Side = career.Side,
                    CreatedUtc = DateTimeOffset.UtcNow,
                    LastActiveUtc = DateTimeOffset.UtcNow,
                    Cohesion = 35 + StableRoll(id + ":cohesion") * 45,
                };
                state.Squads.Add(squad.Id, squad);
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
            return true;
        }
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

    private static string BuildKey(string side, string nickname) =>
        side.Trim().ToUpperInvariant() + ":" + nickname.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();

    private static string RoleFor(string archetype) => archetype switch
    {
        "Veteran" => "Leader",
        "Aggressive" => "Assault",
        "Survivor" => "Support",
        "Rookie" => "Scout",
        _ => "Rifleman",
    };

    private static string PickSquadName(string seed)
    {
        int index = (int)(StableRoll(seed + ":name") * SquadNames.Length);
        return SquadNames[Math.Min(index, SquadNames.Length - 1)];
    }

    private static double StableRoll(string seed)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        uint value = BitConverter.ToUInt32(hash, 0);
        return value / (double)uint.MaxValue;
    }
}
