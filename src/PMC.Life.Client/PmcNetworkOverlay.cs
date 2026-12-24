using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BepInEx;
using SPTushonka.Common.Http;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PMC.Life.Client;

/// <summary>
/// Native Unity UI for the persistent PMC Network.
/// The old IMGUI debug window is intentionally not used.
/// </summary>
public sealed class PmcNetworkOverlay : MonoBehaviour
{
    private sealed class SquadMemberDto
    {
        public string Nickname { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public int Level { get; set; }
    }

    private sealed class SquadDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Side { get; set; } = string.Empty;
        public int MemberCount { get; set; }
        public double Cohesion { get; set; }
        public double Reputation { get; set; }
        public SquadMemberDto[] Members { get; set; } = [];
    }

    private sealed class SquadRankingDto
    {
        public int Rank { get; set; }
        public double Score { get; set; }
        public double Popularity { get; set; }
        public double SurvivalRate { get; set; }
        public long ObservedOperations { get; set; }
        public long SimulatedOperations { get; set; }
        public long ObservedKills { get; set; }
        public long SimulatedKills { get; set; }
        public SquadDto Squad { get; set; } = new();
    }

    private sealed class NemesisHistoryDto
    {
        public string Nickname { get; set; } = string.Empty;
        public string Event { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public string OccurredUtc { get; set; } = string.Empty;
    }

    private sealed class NemesisDto
    {
        public string Status { get; set; } = string.Empty;
        public int PlayerLevel { get; set; }
        public double PlayerHeat { get; set; }
        public string CurrentNemesisNickname { get; set; } = string.Empty;
        public string CurrentNemesisSide { get; set; } = string.Empty;
        public int CurrentNemesisLevel { get; set; }
        public string LastNemesisNickname { get; set; } = string.Empty;
        public string LastNemesisOutcome { get; set; } = string.Empty;
        public bool NemesisDefeatedByPlayer { get; set; }
        public long Encounters { get; set; }
        public long NemesisKillsOfPlayer { get; set; }
        public long NemesisDeathsByPlayer { get; set; }
        public NemesisHistoryDto[] History { get; set; } = [];
    }

    private sealed class CareerSummaryDto
    {
        public string Id { get; set; } = string.Empty;
        public string Nickname { get; set; } = string.Empty;
        public string Side { get; set; } = string.Empty;
        public string Archetype { get; set; } = string.Empty;
        public string Biography { get; set; } = string.Empty;
        public int Level { get; set; }
        public long Raids { get; set; }
        public long Survived { get; set; }
        public long Deaths { get; set; }
        public double SurvivalRate { get; set; }
        public double KillDeathRatio { get; set; }
        public long PmcKills { get; set; }
        public long ScavKills { get; set; }
        public long PlayerKills { get; set; }
        public long DeathsToPlayer { get; set; }
        public int CurrentSurvivalStreak { get; set; }
        public int BestSurvivalStreak { get; set; }
        public long SimulatedRaids { get; set; }
        public int MilestoneCount { get; set; }
        public bool HasSpawned { get; set; }
        public bool Retired { get; set; }
        public string LastSeenUtc { get; set; } = string.Empty;
    }

    private sealed class RelationshipDto
    {
        public string OtherCareerId { get; set; } = string.Empty;
        public string OtherNickname { get; set; } = string.Empty;
        public long SharedRaids { get; set; }
        public long KillsByThisCareer { get; set; }
        public long KillsByOther { get; set; }
        public double Affinity { get; set; }
        public double Rivalry { get; set; }
    }

    private sealed class CareerDetailDto
    {
        public CareerSummaryDto Career { get; set; } = new();
        public SquadDto? Squad { get; set; }
        public RelationshipDto[] Relationships { get; set; } = [];
    }

    private sealed class OverviewDto
    {
        public int TotalCareers { get; set; }
        public int SpawnedCareers { get; set; }
        public int SimulatedCareers { get; set; }
        public long ObservedRaids { get; set; }
        public long ObservedPmcKills { get; set; }
        public long ObservedDeaths { get; set; }
        public int SquadCount { get; set; }
        public int RelationshipCount { get; set; }
        public int EncounterCount { get; set; }
        public int MatchingCareers { get; set; }
        public CareerSummaryDto[] Careers { get; set; } = [];
    }

    private enum NetworkTab { Overview, Squads, Nemesis, Population }

    private static readonly Color Backdrop = new(0.012f, 0.018f, 0.021f, 0.86f);
    private static readonly Color Panel = new(0.045f, 0.057f, 0.060f, 1f);
    private static readonly Color PanelRaised = new(0.070f, 0.083f, 0.084f, 1f);
    private static readonly Color PanelSoft = new(0.087f, 0.100f, 0.098f, 1f);
    private static readonly Color Border = new(0.19f, 0.22f, 0.21f, 1f);
    private static readonly Color TextMain = new(0.88f, 0.90f, 0.86f, 1f);
    private static readonly Color TextMuted = new(0.53f, 0.58f, 0.55f, 1f);
    private static readonly Color Accent = new(0.66f, 0.73f, 0.61f, 1f);
    private static readonly Color AccentDim = new(0.24f, 0.32f, 0.26f, 1f);
    private static readonly Color Amber = new(0.77f, 0.66f, 0.43f, 1f);
    private static readonly Color Bear = new(0.72f, 0.57f, 0.43f, 1f);
    private static readonly Color Usec = new(0.52f, 0.69f, 0.61f, 1f);
    private static Sprite? _whiteSprite;

    public PmcNetworkOverlay(IntPtr pointer) : base(pointer) { }

    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly List<Button> _navButtons = [];
    private readonly List<Image> _navIndicators = [];
    private readonly List<TextMeshProUGUI> _navLabels = [];

    private GameObject? _canvasObject;
    private GameObject? _windowObject;
    private GameObject? _ownedEventSystem;
    private RectTransform? _pageRoot;
    private TextMeshProUGUI? _headerStatus;
    private OverviewDto _overview = new();
    private SquadRankingDto[] _squads = [];
    private NemesisDto _nemesis = new();
    private CareerDetailDto? _selectedCareer;
    private string _selectedCareerId = string.Empty;
    private string _error = string.Empty;
    private NetworkTab _tab;
    private bool _open;
    private bool _refreshing;
    private bool _cursorStateSaved;
    private bool _previousCursorVisible;
    private CursorLockMode _previousCursorLock;
    private float _nextRefresh;

    private static Sprite WhiteSprite
    {
        get
        {
            if (_whiteSprite == null)
                _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }
    }

    private void Awake()
    {
        BuildInterface();
        SetOpen(false);
        Plugin.Trace("PMC Network native Unity interface created.");
    }

    public void Update()
    {
        if (Input.GetKeyDown(KeyCode.Pause))
            SetOpen(!_open);

        if (_open && !_refreshing && Time.unscaledTime >= _nextRefresh)
            Refresh();
    }

    private void OnDestroy()
    {
        RestoreCursor();
        if (_canvasObject != null)
            Destroy(_canvasObject);
        if (_ownedEventSystem != null)
            Destroy(_ownedEventSystem);
    }

    private void BuildInterface()
    {
        _canvasObject = new GameObject("PMC Life Network Canvas");
        _canvasObject.AddComponent<RectTransform>();
        _canvasObject.transform.SetParent(transform, false);

        Canvas canvas = _canvasObject.AddComponent<Canvas>();
        _canvasObject.AddComponent<CanvasScaler>();
        _canvasObject.AddComponent<GraphicRaycaster>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 32000;

        CanvasScaler scaler = _canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _windowObject = new GameObject("PMC Network Backdrop");
        _windowObject.AddComponent<RectTransform>();
        _windowObject.AddComponent<Image>();
        _windowObject.transform.SetParent(_canvasObject.transform, false);
        RectTransform backdropRect = (RectTransform)_windowObject.transform;
        Stretch(backdropRect);
        Image backdropImage = _windowObject.GetComponent<Image>();
        backdropImage.sprite = WhiteSprite;
        backdropImage.color = Backdrop;

        RectTransform window = CreateRect(_windowObject.transform, "Network Window");
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(1600, 900);
        var windowImage = window.gameObject.AddComponent<Image>();
        windowImage.sprite = WhiteSprite;
        windowImage.color = Panel;
        AddOutline(window.gameObject, Border);

        BuildHeader(window);
        BuildSidebar(window);

        _pageRoot = CreateRect(window, "Page Content");
        Stretch(_pageRoot, 244, 24, 24, 106);

        SelectTab(NetworkTab.Overview);
    }

    private void BuildHeader(RectTransform window)
    {
        var header = CreateRect(window, "Header", 0, 0, 1600, 82);
        var image = header.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = new Color(0.055f, 0.067f, 0.068f, 1f);
        image.raycastTarget = false;

        CreateImage(header, "Brand Mark", 24, 18, 46, 46, AccentDim);
        CreateText(header, "Brand Initials", "PMC", 15, TextMain, 24, 18, 46, 46, true, TextAlignmentOptions.Center);
        CreateText(header, "Header Title", "PMC NETWORK", 21, TextMain, 86, 15, 320, 28, true);
        CreateText(header, "Header Subtitle", "PERSISTENT CONTRACTOR INTELLIGENCE", 9, TextMuted, 88, 46, 420, 16, false);

        _headerStatus = CreateText(header, "Header Status", "LOCAL NODE  /  CONNECTING", 10, TextMuted, 1010, 30, 250, 22, false, TextAlignmentOptions.MidlineRight);

        CreateButton(header, "Refresh Button", "↻  REFRESH", 1280, 20, 138, 42, Refresh, false);
        CreateButton(header, "Close Button", "CLOSE  ×", 1430, 20, 146, 42, () => SetOpen(false), true);
        CreateImage(header, "Header Divider", 0, 81, 1600, 1, Border);
    }

    private void BuildSidebar(RectTransform window)
    {
        var sidebar = CreateRect(window, "Navigation", 0, 82, 220, 818);
        var image = sidebar.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = new Color(0.035f, 0.045f, 0.047f, 1f);
        image.raycastTarget = false;

        CreateText(sidebar, "Nav Caption", "COMMAND", 9, TextMuted, 22, 28, 170, 18, true);
        CreateImage(sidebar, "Nav Rule", 22, 56, 176, 1, Border);

        var tabs = new[]
        {
            ("OVERVIEW", "01", NetworkTab.Overview),
            ("SQUADS", "02", NetworkTab.Squads),
            ("NEMESIS", "03", NetworkTab.Nemesis),
            ("POPULATION", "04", NetworkTab.Population)
        };

        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var button = CreateButton(
                sidebar,
                "Nav " + tabs[i].Item1,
                tabs[i].Item2 + "     " + tabs[i].Item1,
                12,
                82 + i * 58,
                196,
                48,
                () => SelectTab((NetworkTab)index),
                false
            );
            _navButtons.Add(button);
            _navIndicators.Add(button.GetComponent<Image>());
            _navLabels.Add(button.GetComponentInChildren<TextMeshProUGUI>());
        }

        CreateImage(sidebar, "Sidebar Footer Rule", 22, 714, 176, 1, Border);
        CreateText(sidebar, "Node Label", "DATABASE NODE", 9, TextMuted, 22, 735, 170, 16, true);
        CreateText(sidebar, "Node Value", "LOCAL  /  SPT 5.0", 11, Accent, 22, 755, 176, 18, true);
        CreateText(sidebar, "Client Version", "PMC LIFE CLIENT  0.1.5", 8, TextMuted, 22, 785, 176, 16, false);
        CreateImage(window, "Sidebar Divider", 219, 82, 1, 818, Border);
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null || _ownedEventSystem != null) return;

        _ownedEventSystem = new GameObject("PMC Life Event System");
        _ownedEventSystem.AddComponent<EventSystem>();
        _ownedEventSystem.AddComponent<StandaloneInputModule>();
        DontDestroyOnLoad(_ownedEventSystem);
        Plugin.Trace("No EventSystem was active when the interface opened; created a fallback UI event system.");
    }

    private void SetOpen(bool open)
    {
        if (_open == open && _windowObject != null && _windowObject.activeSelf == open)
            return;

        _open = open;
        if (_windowObject != null)
            _windowObject.SetActive(open);

        if (open)
        {
            EnsureEventSystem();
            _previousCursorVisible = Cursor.visible;
            _previousCursorLock = Cursor.lockState;
            _cursorStateSaved = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Refresh();
        }
        else
        {
            RestoreCursor();
        }
    }

    private void RestoreCursor()
    {
        if (!_cursorStateSaved) return;
        Cursor.lockState = _previousCursorLock;
        Cursor.visible = _previousCursorVisible;
        _cursorStateSaved = false;
    }

    private void SelectTab(NetworkTab tab)
    {
        _tab = tab;
        if (tab != NetworkTab.Population)
        {
            _selectedCareer = null;
            _selectedCareerId = string.Empty;
        }

        RefreshNavigation();
        RenderPage();
    }

    private void RefreshNavigation()
    {
        for (int i = 0; i < _navButtons.Count; i++)
        {
            bool selected = i == (int)_tab;
            var colors = _navButtons[i].colors;
            colors.normalColor = selected ? new Color(0.12f, 0.16f, 0.13f, 1f) : new Color(0.055f, 0.068f, 0.068f, 1f);
            colors.highlightedColor = selected ? new Color(0.15f, 0.19f, 0.15f, 1f) : new Color(0.10f, 0.12f, 0.11f, 1f);
            colors.pressedColor = AccentDim;
            _navButtons[i].colors = colors;
            _navIndicators[i].color = selected ? AccentDim : new Color(0.055f, 0.068f, 0.068f, 1f);
            _navLabels[i].color = selected ? TextMain : TextMuted;
        }
    }

    private void Refresh()
    {
        if (_refreshing) return;
        _refreshing = true;

        try
        {
            string overviewJson = RequestHandler.GetJson("/pmclife/dashboard/0/24/");
            string squadJson = RequestHandler.GetJson("/pmclife/squads");
            string nemesisJson = RequestHandler.GetJson("/pmclife/nemesis");

            _overview = JsonSerializer.Deserialize<OverviewDto>(overviewJson, _jsonOptions) ?? new OverviewDto();
            _squads = JsonSerializer.Deserialize<SquadRankingDto[]>(squadJson, _jsonOptions) ?? [];
            _nemesis = JsonSerializer.Deserialize<NemesisDto>(nemesisJson, _jsonOptions) ?? new NemesisDto();
            _error = string.Empty;

            if (_headerStatus != null)
            {
                _headerStatus.text = $"LOCAL NODE  /  ONLINE  /  {_overview.TotalCareers:N0} CAREERS";
                _headerStatus.color = Accent;
            }

            Plugin.Trace($"PMC Network UI refreshed: {_overview.TotalCareers} careers, {_squads.Length} squads, Nemesis {_nemesis.Status}.");
        }
        catch (Exception ex)
        {
            _error = ex.Message.Length > 140 ? ex.Message[..140] : ex.Message;
            if (_headerStatus != null)
            {
                _headerStatus.text = "LOCAL NODE  /  OFFLINE";
                _headerStatus.color = Amber;
            }
            Plugin.Report("PMC Network UI refresh failed: " + ex.Message);
        }
        finally
        {
            _refreshing = false;
            _nextRefresh = Time.unscaledTime + 30f;
            if (_open) RenderPage();
        }
    }

    private void RenderPage()
    {
        if (_pageRoot == null) return;
        ClearChildren(_pageRoot);

        switch (_tab)
        {
            case NetworkTab.Overview:
                BuildOverviewPage();
                break;
            case NetworkTab.Squads:
                BuildSquadsPage();
                break;
            case NetworkTab.Nemesis:
                BuildNemesisPage();
                break;
            case NetworkTab.Population:
                if (_selectedCareer != null) BuildCareerPage();
                else BuildPopulationPage();
                break;
        }

        if (!string.IsNullOrWhiteSpace(_error))
        {
            CreateText(_pageRoot, "Network Error", "NETWORK ERROR  /  " + _error, 10, Amber, 0, 744, 1320, 22, false);
        }
    }

    private void BuildOverviewPage()
    {
        BuildPageHeading("NETWORK OVERVIEW", "GLOBAL POPULATION STATUS  /  OBSERVED AND SIMULATED RECORDS REMAIN SEPARATE");

        float cardWidth = 316;
        float[] xs = [0, 338, 676, 1014];
        MetricCard("TOTAL CAREERS", Number(_overview.TotalCareers), "PERSISTENT PMC IDENTITIES", xs[0], 76, cardWidth, Accent);
        MetricCard("SPAWNED CAREERS", Number(_overview.SpawnedCareers), "SEEN IN AT LEAST ONE RAID", xs[1], 76, cardWidth, Usec);
        MetricCard("SQUADS", Number(_overview.SquadCount), "PERSISTENT GROUPS", xs[2], 76, cardWidth, Amber);
        MetricCard("OBSERVED RAIDS", Number(_overview.ObservedRaids), "PLAYER-WORLD TELEMETRY", xs[3], 76, cardWidth, Bear);

        var ranking = CreatePanel(_pageRoot!, "Squad Leaderboard Panel", 0, 204, 790, 528, PanelRaised);
        PanelHeading(ranking, "SQUAD LEADERBOARD", "TOP PERFORMING PERSISTENT GROUPS", 18);
        if (_squads.Length == 0)
        {
            EmptyState(ranking, "NO SQUAD DATA", "Squads will appear as persistent PMC groups are generated and observed.", 56, 100, 670, 280);
        }
        else
        {
            foreach (var item in _squads.Take(6))
            {
                int row = Array.IndexOf(_squads, item);
                float y = 62 + row * 73;
                var itemPanel = CreatePanel(ranking, "Squad Row " + item.Rank, 16, y, 758, 64, PanelSoft, false);
                CreateText(itemPanel, "Rank", item.Rank.ToString("00"), 17, Accent, 14, 14, 44, 32, true, TextAlignmentOptions.MidlineLeft);
                CreateText(itemPanel, "Squad Name", item.Squad?.Name ?? "UNKNOWN SQUAD", 14, TextMain, 64, 8, 390, 23, true);
                string side = item.Squad?.Side?.ToUpperInvariant() ?? "UNKNOWN";
                CreateText(itemPanel, "Squad Meta", $"{side}   /   {item.Squad?.MemberCount ?? 0} MEMBERS   /   SURVIVAL {item.SurvivalRate:0}%", 9, TextMuted, 65, 34, 420, 17, false);
                CreateText(itemPanel, "Squad Score", item.Score.ToString("0.0"), 19, Amber, 650, 11, 88, 28, true, TextAlignmentOptions.MidlineRight);
                CreateText(itemPanel, "Score Label", "NETWORK SCORE", 8, TextMuted, 630, 39, 108, 13, false, TextAlignmentOptions.MidlineRight);
            }
        }

        var nemesisPanel = CreatePanel(_pageRoot!, "Nemesis Summary Panel", 810, 204, 524, 528, PanelRaised);
        PanelHeading(nemesisPanel, "PERSONAL NEMESIS", "PLAYER-SPECIFIC RIVAL STATUS", 18);
        BuildNemesisSummary(nemesisPanel, 16, 70, 492, 440);
    }

    private void BuildNemesisSummary(RectTransform parent, float x, float y, float width, float height)
    {
        string status = string.IsNullOrWhiteSpace(_nemesis.Status) ? "AWAITING PLAYER ACTIVITY" : _nemesis.Status.ToUpperInvariant();
        CreateText(parent, "Nemesis Status", status, 9, _nemesis.CurrentNemesisNickname.Length > 0 ? Accent : Amber, x + 2, y, width - 4, 18, true);

        string name = !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
            ? _nemesis.CurrentNemesisNickname
            : !string.IsNullOrWhiteSpace(_nemesis.LastNemesisNickname)
                ? _nemesis.LastNemesisNickname
                : "NO RIVAL IDENTIFIED";
        CreateText(parent, "Nemesis Name", name, 25, TextMain, x + 2, y + 34, width - 4, 42, true);
        string identity = !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
            ? $"{_nemesis.CurrentNemesisSide.ToUpperInvariant()}   /   LEVEL {_nemesis.CurrentNemesisLevel}"
            : "RIVAL SELECTION BEGINS AT PLAYER LEVEL 10";
        CreateText(parent, "Nemesis Identity", identity, 10, TextMuted, x + 3, y + 78, width - 6, 20, false);

        CreateImage(parent, "Nemesis Divider", x + 2, y + 114, width - 4, 1, Border);
        CreateText(parent, "Heat Label", "PLAYER HEAT", 9, TextMuted, x + 2, y + 132, 150, 18, true);
        CreateText(parent, "Heat Value", $"{_nemesis.PlayerHeat:0.0} / 100", 13, Amber, width - 120, y + 128, 112, 24, true, TextAlignmentOptions.MidlineRight);
        ProgressBar(parent, "Heat", x + 2, y + 158, width - 4, 8, _nemesis.PlayerHeat / 100.0, Amber);

        float metricY = y + 194;
        float metricW = (width - 16) / 3;
        MiniMetric(parent, "ENCOUNTERS", Number(_nemesis.Encounters), x, metricY, metricW);
        MiniMetric(parent, "RIVAL KILLS", Number(_nemesis.NemesisKillsOfPlayer), x + metricW + 8, metricY, metricW);
        MiniMetric(parent, "DEFEATS", Number(_nemesis.NemesisDeathsByPlayer), x + (metricW + 8) * 2, metricY, metricW);

        CreateText(parent, "Nemesis Note", _nemesis.NemesisDefeatedByPlayer
            ? "The rival career has been retired. A replacement becomes eligible after the cooldown."
            : "The rival retains a persistent career identity. Its history follows it between raids.", 10, TextMuted, x + 2, metricY + 92, width - 4, 58, false);
        CreateButton(parent, "Open Nemesis", "OPEN NEMESIS DOSSIER  →", x + 2, height - 50, width - 4, 38, () => SelectTab(NetworkTab.Nemesis), false);
    }

    private void BuildSquadsPage()
    {
        BuildPageHeading("SQUAD INTELLIGENCE", "PERSISTENT GROUPS  /  OBSERVED PERFORMANCE IS SEPARATE FROM WORLD SIMULATION");
        MetricCard("REGISTERED SQUADS", Number(_overview.SquadCount), "CURRENT PERSISTENT GROUPS", 0, 76, 316, Accent);
        MetricCard("OBSERVED OPERATIONS", Number(_squads.Sum(x => x.ObservedOperations)), "CONFIRMED IN-GAME RECORDS", 338, 76, 316, Usec);
        MetricCard("SIMULATED OPERATIONS", Number(_squads.Sum(x => x.SimulatedOperations)), "OFF-SCREEN WORLD ACTIVITY", 676, 76, 316, Amber);
        MetricCard("OBSERVED PMC KILLS", Number(_squads.Sum(x => x.ObservedKills)), "GROUP COMBAT RECORDS", 1014, 76, 316, Bear);

        var panel = CreatePanel(_pageRoot!, "Squad Directory", 0, 204, 1334, 528, PanelRaised);
        PanelHeading(panel, "NETWORK RANKING", $"{_squads.Length:N0} GROUPS  /  RANKED BY COMPOSITE PERFORMANCE", 16);

        CreateText(panel, "Column Rank", "RANK", 8, TextMuted, 20, 54, 60, 18, true);
        CreateText(panel, "Column Squad", "SQUAD / MEMBERS", 8, TextMuted, 92, 54, 430, 18, true);
        CreateText(panel, "Column Side", "FACTION", 8, TextMuted, 620, 54, 110, 18, true);
        CreateText(panel, "Column Score", "SCORE", 8, TextMuted, 780, 54, 90, 18, true);
        CreateText(panel, "Column Survival", "SURVIVAL", 8, TextMuted, 900, 54, 100, 18, true);
        CreateText(panel, "Column Ops", "OPERATIONS", 8, TextMuted, 1040, 54, 120, 18, true);
        CreateText(panel, "Column Popularity", "POPULARITY", 8, TextMuted, 1190, 54, 110, 18, true);

        if (_squads.Length == 0)
        {
            EmptyState(panel, "NO SQUADS REGISTERED", "Persistent groups are created as PMC identities enter the world.", 80, 110, 1160, 280);
            return;
        }

        foreach (var item in _squads.Take(8))
        {
            int index = Array.IndexOf(_squads, item);
            float y = 82 + index * 54;
            var row = CreatePanel(panel, "Squad Directory Row " + item.Rank, 14, y, 1306, 48, PanelSoft, false);
            CreateText(row, "Rank", item.Rank.ToString("00"), 14, Accent, 12, 9, 48, 28, true);
            string members = item.Squad?.Members is { Length: > 0 }
                ? string.Join("  /  ", item.Squad.Members.Take(4).Select(m => m.Nickname))
                : $"{item.Squad?.MemberCount ?? 0} members";
            CreateText(row, "Squad Name", item.Squad?.Name ?? "UNKNOWN", 11, TextMain, 78, 4, 450, 18, true);
            CreateText(row, "Squad Members", members, 8, TextMuted, 78, 24, 470, 15, false);
            string side = item.Squad?.Side?.ToUpperInvariant() ?? "—";
            CreateText(row, "Faction", side, 9, FactionColor(side), 606, 11, 120, 22, true);
            CreateText(row, "Score", item.Score.ToString("0.0"), 13, Amber, 770, 9, 100, 24, true);
            CreateText(row, "Survival", $"{item.SurvivalRate:0}%", 11, TextMain, 900, 10, 90, 22, true);
            CreateText(row, "Operations", $"{item.ObservedOperations:N0} / {item.SimulatedOperations:N0}", 10, TextMain, 1035, 10, 130, 22, false);
            CreateText(row, "Popularity", $"{item.Popularity:0}", 11, Accent, 1200, 10, 80, 22, true);
        }
    }

    private void BuildNemesisPage()
    {
        BuildPageHeading("PERSONAL NEMESIS", "A PERSISTENT RIVAL  /  ONE CAREER  /  A HISTORY THAT SURVIVES THE RAID");
        var rival = CreatePanel(_pageRoot!, "Nemesis Dossier", 0, 76, 820, 284, PanelRaised);
        PanelHeading(rival, "RIVAL DOSSIER", "PLAYER-SPECIFIC IDENTITY RECORD", 18);

        string rivalName = !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
            ? _nemesis.CurrentNemesisNickname
            : !string.IsNullOrWhiteSpace(_nemesis.LastNemesisNickname)
                ? _nemesis.LastNemesisNickname
                : "NO RIVAL IDENTIFIED";
        CreateText(rival, "Rival Status", string.IsNullOrWhiteSpace(_nemesis.Status) ? "AWAITING PLAYER ACTIVITY" : _nemesis.Status.ToUpperInvariant(), 9, Accent, 22, 72, 740, 18, true);
        CreateText(rival, "Rival Name", rivalName, 30, TextMain, 22, 103, 740, 48, true);
        string identity = !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
            ? $"{_nemesis.CurrentNemesisSide.ToUpperInvariant()}  /  LEVEL {_nemesis.CurrentNemesisLevel}"
            : "The network has not assigned a personal rival yet.";
        CreateText(rival, "Rival Identity", identity, 11, TextMuted, 24, 158, 740, 22, false);
        CreateImage(rival, "Dossier Rule", 22, 194, 776, 1, Border);
        CreateText(rival, "Rival Record", _nemesis.NemesisDefeatedByPlayer
            ? "RIVAL DEFEATED  /  CAREER RETIRED"
            : !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname)
                ? "ACTIVE RIVAL  /  IDENTITY PERSISTENT ACROSS ENCOUNTERS"
                : "RIVAL SELECTION UNLOCKS AT PLAYER LEVEL 10", 9, Amber, 24, 211, 760, 20, true);

        var player = CreatePanel(_pageRoot!, "Player Heat Panel", 840, 76, 494, 284, PanelRaised);
        PanelHeading(player, "PLAYER PROFILE", "NEMESIS SELECTION PARAMETERS", 18);
        CreateText(player, "Player Level Label", "PLAYER LEVEL", 10, TextMuted, 22, 78, 180, 18, true);
        CreateText(player, "Player Level Value", _nemesis.PlayerLevel.ToString(), 27, TextMain, 22, 104, 170, 44, true);
        CreateText(player, "Heat Label", "HEAT", 10, TextMuted, 248, 78, 160, 18, true);
        CreateText(player, "Heat Value", $"{_nemesis.PlayerHeat:0.0}", 27, Amber, 248, 104, 170, 44, true);
        ProgressBar(player, "Player Heat", 22, 164, 450, 10, _nemesis.PlayerHeat / 100.0, Amber);
        CreateText(player, "Nemesis Encounters", $"ENCOUNTERS  {_nemesis.Encounters:N0}", 10, TextMain, 22, 194, 210, 22, true);
        CreateText(player, "Nemesis Kills", $"RIVAL KILLS  {_nemesis.NemesisKillsOfPlayer:N0}", 10, TextMain, 248, 194, 210, 22, true);
        CreateText(player, "Nemesis Deaths", $"PLAYER DEFEATS  {_nemesis.NemesisDeathsByPlayer:N0}", 10, TextMuted, 22, 230, 430, 20, false);

        var history = CreatePanel(_pageRoot!, "Nemesis History", 0, 380, 1334, 352, PanelRaised);
        PanelHeading(history, "ENCOUNTER HISTORY", "THE RIVAL'S STORY  /  MOST RECENT EVENTS", 16);
        if (_nemesis.History.Length == 0)
        {
            EmptyState(history, "NO ENCOUNTERS RECORDED", "Nemesis history will populate as the rival is encountered and outcomes are confirmed.", 90, 80, 1120, 180);
            return;
        }

        foreach (var item in _nemesis.History.Take(5))
        {
            int index = Array.IndexOf(_nemesis.History, item);
            float y = 60 + index * 54;
            var row = CreatePanel(history, "Nemesis History Row " + index, 18, y, 1298, 46, PanelSoft, false);
            CreateText(row, "History Index", (index + 1).ToString("00"), 12, Accent, 12, 8, 40, 26, true);
            CreateText(row, "History Event", string.IsNullOrWhiteSpace(item.Event) ? "ENCOUNTER" : item.Event.ToUpperInvariant(), 10, TextMain, 70, 6, 230, 18, true);
            CreateText(row, "History Outcome", item.Outcome, 9, TextMuted, 70, 24, 900, 16, false);
            CreateText(row, "History Nickname", item.Nickname, 9, Amber, 1030, 12, 240, 20, true, TextAlignmentOptions.MidlineRight);
        }
    }

    private void BuildPopulationPage()
    {
        BuildPageHeading("PMC POPULATION", "CAREER REGISTRY  /  SELECT AN IDENTITY TO OPEN ITS DOSSIER");
        var panel = CreatePanel(_pageRoot!, "Population Roster", 0, 76, 1334, 656, PanelRaised);
        PanelHeading(panel, "PERSISTENT CAREER REGISTRY", $"{_overview.MatchingCareers:N0} MATCHING IDENTITIES  /  SHOWING LATEST 24", 16);

        CreateText(panel, "Roster Header PMC", "PMC IDENTITY", 9, TextMuted, 24, 54, 420, 18, true);
        CreateText(panel, "Roster Header Faction", "FACTION", 9, TextMuted, 600, 54, 100, 18, true);
        CreateText(panel, "Roster Header Level", "LEVEL", 9, TextMuted, 750, 54, 70, 18, true);
        CreateText(panel, "Roster Header Raids", "RAIDS", 9, TextMuted, 870, 54, 70, 18, true);
        CreateText(panel, "Roster Header Kills", "PMC KILLS", 9, TextMuted, 980, 54, 100, 18, true);
        CreateText(panel, "Roster Header Survival", "SURVIVAL", 9, TextMuted, 1130, 54, 110, 18, true);

        if (_overview.Careers.Length == 0)
        {
            EmptyState(panel, "NO CAREER RECORDS", "The population registry is empty or the server endpoint is unavailable.", 100, 120, 1120, 200);
            return;
        }

        foreach (var career in _overview.Careers.Take(10))
        {
            int index = Array.IndexOf(_overview.Careers, career);
            float y = 82 + index * 54;
            CreateButton(panel, "Career Row " + career.Id, string.Empty, 14, y, 1306, 48, () => OpenCareer(career.Id), false);
            var row = panel.Find("Career Row " + career.Id) as RectTransform;
            if (row == null) continue;
            var rowImage = row.GetComponent<Image>();
            rowImage.color = PanelSoft;
            CreateText(row, "Career Name", career.Nickname, 12, TextMain, 18, 5, 430, 20, true);
            CreateText(row, "Career Archetype", career.Archetype.ToUpperInvariant(), 8, TextMuted, 18, 26, 430, 14, false);
            string side = career.Side.ToUpperInvariant();
            CreateText(row, "Career Faction", side, 9, FactionColor(side), 585, 11, 100, 20, true);
            CreateText(row, "Career Level", career.Level.ToString(), 11, TextMain, 750, 10, 70, 22, true);
            CreateText(row, "Career Raids", career.Raids.ToString("N0"), 10, TextMain, 870, 10, 70, 22, false);
            CreateText(row, "Career Kills", career.PmcKills.ToString("N0"), 10, TextMain, 980, 10, 100, 22, false);
            CreateText(row, "Career Survival", $"{career.SurvivalRate:0}%", 10, Accent, 1130, 10, 110, 22, true);
        }
    }

    private void OpenCareer(string careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId)) return;
        try
        {
            string json = RequestHandler.GetJson("/pmclife/career/" + Uri.EscapeDataString(careerId));
            _selectedCareer = JsonSerializer.Deserialize<CareerDetailDto>(json, _jsonOptions);
            _selectedCareerId = careerId;
            if (_selectedCareer?.Career == null)
            {
                _error = "Career details were not returned by the server.";
                return;
            }
            _error = string.Empty;
            RenderPage();
        }
        catch (Exception ex)
        {
            _error = ex.Message.Length > 140 ? ex.Message[..140] : ex.Message;
            Plugin.Report("PMC career dossier request failed: " + ex.Message);
            RenderPage();
        }
    }

    private void BuildCareerPage()
    {
        if (_selectedCareer?.Career is not CareerSummaryDto career)
        {
            BuildPopulationPage();
            return;
        }

        CreateButton(_pageRoot!, "Back To Population", "←  BACK TO POPULATION", 0, 0, 190, 34, () =>
        {
            _selectedCareer = null;
            _selectedCareerId = string.Empty;
            RenderPage();
        }, false);
        CreateText(_pageRoot!, "Career Title", career.Nickname, 22, TextMain, 210, 0, 560, 34, true);
        CreateText(_pageRoot!, "Career Subtitle", $"{career.Side.ToUpperInvariant()}  /  {career.Archetype.ToUpperInvariant()}  /  LEVEL {career.Level}", 9, TextMuted, 212, 36, 620, 18, false);

        MetricCard("RAIDS", Number(career.Raids), "OBSERVED ENCOUNTERS", 0, 76, 316, Accent);
        MetricCard("SURVIVAL RATE", $"{career.SurvivalRate:0.0}%", $"{career.Survived:N0} SURVIVED", 338, 76, 316, Usec);
        MetricCard("PMC KILLS", Number(career.PmcKills), $"K/D {career.KillDeathRatio:0.00}", 676, 76, 316, Amber);
        MetricCard("DEATHS", Number(career.Deaths), $"BEST STREAK {career.BestSurvivalStreak}", 1014, 76, 316, Bear);

        var bio = CreatePanel(_pageRoot!, "Career Biography", 0, 204, 650, 210, PanelRaised);
        PanelHeading(bio, "CAREER PROFILE", career.Retired ? "RETIRED IDENTITY" : "PERSISTENT IDENTITY", 16);
        CreateText(bio, "Career Biography Text", string.IsNullOrWhiteSpace(career.Biography) ? "No biography recorded." : career.Biography, 11, TextMain, 20, 70, 610, 115, false);

        var squad = CreatePanel(_pageRoot!, "Career Squad", 670, 204, 664, 210, PanelRaised);
        PanelHeading(squad, "SQUAD ASSIGNMENT", _selectedCareer.Squad?.Name ?? "NO PERSISTENT SQUAD", 16);
        if (_selectedCareer.Squad?.Members is { Length: > 0 })
        {
            for (int i = 0; i < _selectedCareer.Squad.Members.Length; i++)
            {
                var member = _selectedCareer.Squad.Members[i];
                float y = 64 + i * 32;
                CreateText(squad, "Member " + i, member.Nickname, 10, TextMain, 20, y, 300, 22, true);
                CreateText(squad, "Member Role " + i, $"{member.Role.ToUpperInvariant()}  /  LEVEL {member.Level}", 8, TextMuted, 350, y, 270, 22, false, TextAlignmentOptions.MidlineRight);
            }
        }
        else
        {
            CreateText(squad, "No Squad Members", "This career is not currently assigned to a squad.", 10, TextMuted, 20, 82, 600, 28, false);
        }

        var relationships = CreatePanel(_pageRoot!, "Career Relationships", 0, 434, 1334, 298, PanelRaised);
        PanelHeading(relationships, "KNOWN RELATIONSHIPS", $"{_selectedCareer.Relationships.Length:N0} RECORDED CONNECTIONS", 16);
        if (_selectedCareer.Relationships.Length == 0)
        {
            EmptyState(relationships, "NO CONNECTIONS YET", "Co-raid and combat events will build a persistent relationship history.", 80, 70, 1160, 150);
            return;
        }

        foreach (var relation in _selectedCareer.Relationships.Take(4))
        {
            int index = Array.IndexOf(_selectedCareer.Relationships, relation);
            float y = 60 + index * 52;
            var row = CreatePanel(relationships, "Relationship " + index, 18, y, 1298, 44, PanelSoft, false);
            CreateText(row, "Relationship Name", relation.OtherNickname, 10, TextMain, 14, 10, 320, 22, true);
            CreateText(row, "Relationship Shared Raids", $"SHARED RAIDS  {relation.SharedRaids:N0}", 8, TextMuted, 380, 10, 180, 22, false);
            CreateText(row, "Relationship Affinity", $"AFFINITY  {relation.Affinity:0}", 8, Accent, 640, 10, 140, 22, true);
            CreateText(row, "Relationship Rivalry", $"RIVALRY  {relation.Rivalry:0}", 8, Amber, 840, 10, 140, 22, true);
            CreateText(row, "Relationship Kills", $"{relation.KillsByThisCareer:N0} : {relation.KillsByOther:N0}", 9, TextMain, 1120, 10, 140, 22, false, TextAlignmentOptions.MidlineRight);
        }
    }

    private void BuildPageHeading(string title, string subtitle)
    {
        CreateText(_pageRoot!, "Page Title", title, 19, TextMain, 0, 0, 900, 30, true);
        CreateText(_pageRoot!, "Page Subtitle", subtitle, 8, TextMuted, 2, 36, 1300, 18, false);
        CreateImage(_pageRoot!, "Page Heading Rule", 0, 61, 1334, 1, Border);
    }

    private void MetricCard(string label, string value, string note, float x, float y, float width, Color accent)
    {
        var card = CreatePanel(_pageRoot!, "Metric " + label, x, y, width, 108, PanelRaised);
        CreateImage(card, "Metric Accent", 0, 0, 3, 108, accent);
        CreateText(card, "Metric Label", label, 8, TextMuted, 18, 13, width - 36, 16, true);
        CreateText(card, "Metric Value", value, 25, TextMain, 18, 34, width - 36, 38, true);
        CreateText(card, "Metric Note", note, 8, TextMuted, 18, 80, width - 36, 15, false);
    }

    private void MiniMetric(RectTransform parent, string label, string value, float x, float y, float width)
    {
        var card = CreatePanel(parent, "Mini Metric " + label, x, y, width, 76, PanelSoft, false);
        CreateText(card, "Mini Label", label, 7, TextMuted, 8, 10, width - 16, 14, true);
        CreateText(card, "Mini Value", value, 17, TextMain, 8, 32, width - 16, 26, true);
    }

    private void PanelHeading(RectTransform parent, string title, string subtitle, float titleSize)
    {
        CreateText(parent, "Panel Title", title, titleSize, TextMain, 18, 12, 720, 26, true);
        CreateText(parent, "Panel Subtitle", subtitle, 8, TextMuted, 19, 38, 900, 15, false);
        CreateImage(parent, "Panel Heading Divider", 18, 58, parent.rect.width - 36, 1, Border);
    }

    private void EmptyState(RectTransform parent, string title, string description, float x, float y, float width, float height)
    {
        CreateText(parent, "Empty State Title", title, 12, TextMuted, x, y, width, 26, true, TextAlignmentOptions.Center);
        CreateText(parent, "Empty State Description", description, 9, TextMuted, x + 20, y + 34, width - 40, Math.Max(38, height - 34), false, TextAlignmentOptions.Center);
    }

    private void ProgressBar(RectTransform parent, string name, float x, float y, float width, float height, double value, Color fillColor)
    {
        var track = CreateImage(parent, name + " Track", x, y, width, height, new Color(0.16f, 0.19f, 0.18f, 1f));
        var fill = CreateRect(track.transform, name + " Fill");
        fill.anchorMin = new Vector2(0, 0);
        fill.anchorMax = new Vector2(Mathf.Clamp01((float)value), 1);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
        var image = fill.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = fillColor;
        image.raycastTarget = false;
    }

    private RectTransform CreatePanel(Transform parent, string name, float x, float y, float width, float height, Color color, bool outline = true)
    {
        var rect = CreateRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = color;
        image.raycastTarget = false;
        if (outline) AddOutline(rect.gameObject, Border);
        return rect;
    }

    private Image CreateImage(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var rect = CreateRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI CreateText(
        Transform parent,
        string name,
        string value,
        float size,
        Color color,
        float x,
        float y,
        float width,
        float height,
        bool bold = false,
        TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        var rect = CreateRect(parent, name, x, y, width, height);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.alignment = alignment;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private Button CreateButton(
        Transform parent,
        string name,
        string label,
        float x,
        float y,
        float width,
        float height,
        Action onClick,
        bool prominent)
    {
        var rect = CreateRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = WhiteSprite;
        image.color = prominent ? AccentDim : PanelSoft;
        image.raycastTarget = true;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.82f, 0.88f, 0.79f, 1f);
        colors.pressedColor = new Color(0.68f, 0.76f, 0.65f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(new Action(onClick));

        if (!string.IsNullOrWhiteSpace(label))
            CreateText(rect, "Button Label", label, 9, prominent ? TextMain : TextMuted, 8, 2, width - 16, height - 4, true, TextAlignmentOptions.Center);
        AddOutline(rect.gameObject, Border);
        return button;
    }

    private static void AddOutline(GameObject target, Color color)
    {
        var outline = target.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(1, -1);
        outline.useGraphicAlpha = true;
    }

    private static RectTransform CreateRect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = CreateRect(parent, name);
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform CreateRect(Transform parent, string name)
    {
        var gameObject = new GameObject(name);
        gameObject.AddComponent<RectTransform>();
        gameObject.transform.SetParent(parent, false);
        return (RectTransform)gameObject.transform;
    }

    private static void Stretch(RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void ClearChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
            Destroy(root.GetChild(i).gameObject);
    }

    private static string Number(long value) => value.ToString("N0");

    private static Color FactionColor(string side)
    {
        return side.Equals("USEC", StringComparison.OrdinalIgnoreCase) ? Usec
            : side.Equals("BEAR", StringComparison.OrdinalIgnoreCase) ? Bear
            : TextMuted;
    }
}
