using System;
using System.Linq;
using System.Text.Json;
using BepInEx;
using SPTushonka.Common.Http;
using UnityEngine;

namespace PMC.Life.Client;

/// <summary>
/// Lightweight in-game read-only view of the persistent PMC Network.
/// Press Pause to toggle. The server remains the source of truth for rankings and Nemesis state.
/// </summary>
public sealed class PmcNetworkOverlay : MonoBehaviour
{
    private sealed class SquadDto
    {
        public string Name { get; set; } = string.Empty;
        public string Side { get; set; } = string.Empty;
        public int MemberCount { get; set; }
    }

    private sealed class SquadRankingDto
    {
        public int Rank { get; set; }
        public double Score { get; set; }
        public double Popularity { get; set; }
        public long ObservedOperations { get; set; }
        public long SimulatedOperations { get; set; }
        public long ObservedKills { get; set; }
        public long SimulatedKills { get; set; }
        public SquadDto Squad { get; set; } = new();
    }

    private sealed class NemesisDto
    {
        public string Status { get; set; } = string.Empty;
        public int PlayerLevel { get; set; }
        public double PlayerHeat { get; set; }
        public string CurrentNemesisNickname { get; set; } = string.Empty;
        public string CurrentNemesisSide { get; set; } = string.Empty;
        public string LastNemesisNickname { get; set; } = string.Empty;
        public string LastNemesisOutcome { get; set; } = string.Empty;
        public long Encounters { get; set; }
        public long NemesisKillsOfPlayer { get; set; }
        public long NemesisDeathsByPlayer { get; set; }
    }

    public PmcNetworkOverlay(IntPtr pointer) : base(pointer) { }

    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private Rect _window = new(80, 80, 620, 560);
    private Vector2 _scroll;
    private SquadRankingDto[] _squads = [];
    private NemesisDto _nemesis = new();
    private string _error = string.Empty;
    private bool _open;
    private bool _refreshing;
    private float _nextRefresh;

    public void Update()
    {
        if (Input.GetKeyDown(KeyCode.Pause))
        {
            _open = !_open;
            if (_open) Refresh();
        }

        if (_open && !_refreshing && Time.unscaledTime >= _nextRefresh)
            Refresh();
    }

    public void OnGUI()
    {
        if (!_open) return;
        _window = GUI.Window(0x504D43, _window, (GUI.WindowFunction)DrawWindow, "PMC NETWORK  |  PAUSE to close");
    }

    private void DrawWindow(int id)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("SQUAD LEADERBOARD", GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Refresh", GUILayout.Width(85))) Refresh();
        if (GUILayout.Button("Close", GUILayout.Width(70))) _open = false;
        GUILayout.EndHorizontal();

        if (!string.IsNullOrWhiteSpace(_error))
            GUILayout.Label("Network error: " + _error);

        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(270));
        if (_squads.Length == 0)
        {
            GUILayout.Label("No squad ranking data yet.");
        }
        else
        {
            foreach (SquadRankingDto squad in _squads.Take(12))
            {
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"#{squad.Rank:00}  {squad.Squad?.Name ?? "Unknown squad"}", GUILayout.ExpandWidth(true));
                GUILayout.Label($"SCORE  {squad.Score:0.0}", GUILayout.Width(105));
                GUILayout.EndHorizontal();
                GUILayout.Label(
                    $"{squad.Squad?.Side?.ToUpperInvariant() ?? "UNKNOWN"}  |  {squad.Squad?.MemberCount ?? 0} members  |  popularity {squad.Popularity:0.0}"
                );
                GUILayout.Label(
                    $"Observed ops {squad.ObservedOperations}  ·  Simulated ops {squad.SimulatedOperations}  ·  Observed kills {squad.ObservedKills}  ·  Simulated kills {squad.SimulatedKills}"
                );
                GUILayout.EndVertical();
            }
        }
        GUILayout.EndScrollView();

        GUILayout.Space(8);
        GUILayout.Label("PERSONAL NEMESIS");
        GUILayout.BeginVertical("box");
        GUILayout.Label(string.IsNullOrWhiteSpace(_nemesis.Status) ? "No rival data" : _nemesis.Status);
        string rival = !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
            ? $"{_nemesis.CurrentNemesisNickname}  ·  {_nemesis.CurrentNemesisSide.ToUpperInvariant()}"
            : !string.IsNullOrWhiteSpace(_nemesis.LastNemesisNickname)
                ? "Last rival: " + _nemesis.LastNemesisNickname
                : "No personal rival identified yet";
        GUILayout.Label(rival);
        GUILayout.Label($"Player level {_nemesis.PlayerLevel}  ·  Heat {_nemesis.PlayerHeat:0.0} / 100");
        GUILayout.Label(
            $"Encounters {_nemesis.Encounters}  ·  Rival kills player {_nemesis.NemesisKillsOfPlayer}  ·  Player defeats rival {_nemesis.NemesisDeathsByPlayer}"
        );
        if (!string.IsNullOrWhiteSpace(_nemesis.LastNemesisOutcome))
            GUILayout.Label("Last outcome: " + _nemesis.LastNemesisOutcome);
        GUILayout.EndVertical();

        GUILayout.Label("Observed and simulated records are kept separate. SAIN remains untouched.");
        GUI.DragWindow(new Rect(0, 0, 10000, 24));
    }

    private void Refresh()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            string squadJson = RequestHandler.GetJson("/pmclife/squads");
            string nemesisJson = RequestHandler.GetJson("/pmclife/nemesis");
            _squads = JsonSerializer.Deserialize<SquadRankingDto[]>(squadJson, _jsonOptions) ?? [];
            _nemesis = JsonSerializer.Deserialize<NemesisDto>(nemesisJson, _jsonOptions) ?? new NemesisDto();
            _error = string.Empty;
            Plugin.Trace($"PMC Network refreshed: {_squads.Length} squad(s), Nemesis status {_nemesis.Status}.");
        }
        catch (Exception ex)
        {
            _error = ex.Message.Length > 120 ? ex.Message[..120] : ex.Message;
            Plugin.Report("PMC Network refresh failed: " + ex.Message);
        }
        finally
        {
            _refreshing = false;
            _nextRefresh = Time.unscaledTime + 30;
        }
    }
}
