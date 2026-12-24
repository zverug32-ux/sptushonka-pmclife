using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
        public string CareerId { get; set; } = string.Empty;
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
        public string LeaderCareerId { get; set; } = string.Empty;
        public double Cohesion { get; set; }
        public double Reputation { get; set; }
        public double Popularity { get; set; }
        public double RankingScore { get; set; }
        public double SurvivalRate { get; set; }
        public long ObservedOperations { get; set; }
        public long SimulatedOperations { get; set; }
        public long ObservedKills { get; set; }
        public long SimulatedKills { get; set; }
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
        public string RaidId { get; set; } = string.Empty;
        public string OccurredUtc { get; set; } = string.Empty;
    }

    private sealed class WorldEventDto
    {
        public string Id { get; set; } = string.Empty;
        public string EventType { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string CareerNickname { get; set; } = string.Empty;
        public string SquadName { get; set; } = string.Empty;
        public string Side { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public int KillCount { get; set; }
        public string OccurredUtc { get; set; } = string.Empty;
    }

    private sealed class NemesisDto
    {
        public string Status { get; set; } = string.Empty;
        public bool HasEncounteredNemesis { get; set; }
        public bool CurrentNemesisRevealed { get; set; }
        public string FirstContactUtc { get; set; } = string.Empty;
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
        public int Experience { get; set; }
        public long PmcKills { get; set; }
        public long UsecKills { get; set; }
        public long BearKills { get; set; }
        public long ScavKills { get; set; }
        public long PlayerKills { get; set; }
        public long DeathsToPlayer { get; set; }
        public long NearExtracts { get; set; }
        public long TotalLootValue { get; set; }
        public long TotalPlaytimeSeconds { get; set; }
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
        public long ObservedSharedRaids { get; set; }
        public long SimulatedSharedRaids { get; set; }
        public long KillsByThisCareer { get; set; }
        public long KillsByOther { get; set; }
        public double Affinity { get; set; }
        public double Rivalry { get; set; }
        public string Status { get; set; } = "NEUTRAL";
    }

    private sealed class CareerMilestoneDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string AwardedUtc { get; set; } = string.Empty;
    }

    private sealed class RaidHistoryDto
    {
        public string RaidId { get; set; } = string.Empty;
        public string Map { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public int ExperienceGained { get; set; }
        public int PmcKills { get; set; }
        public int ScavKills { get; set; }
        public bool KilledByPlayer { get; set; }
        public bool NearExtract { get; set; }
        public long LootValue { get; set; }
        public int ActiveSeconds { get; set; }
        public string OccurredUtc { get; set; } = string.Empty;
    }

    private sealed class CareerDetailDto
    {
        public CareerSummaryDto Career { get; set; } = new();
        public Dictionary<string, double> Traits { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, double> SkillProgress { get; set; } = new(StringComparer.Ordinal);
        public CareerMilestoneDto[] Milestones { get; set; } = [];
        public RaidHistoryDto[] RecentRaidHistory { get; set; } = [];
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

    private enum NetworkTab { Overview, Squads, WorldActivity, Population, Nemesis }
    private enum CareerDossierTab { Relationships, Progression, RaidHistory }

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
    private readonly List<NetworkTab> _navTabs = [];

    private GameObject? _canvasObject;
    private GameObject? _windowObject;
    private GameObject? _ownedEventSystem;
    private RectTransform? _pageRoot;
    private TextMeshProUGUI? _headerStatus;
    private OverviewDto _overview = new();
    private SquadRankingDto[] _squads = [];
    private WorldEventDto[] _worldEvents = [];
    private NemesisDto _nemesis = new();
    private CareerDetailDto? _selectedCareer;
    private string _selectedCareerId = string.Empty;
    private CareerDossierTab _careerDossierTab = CareerDossierTab.Relationships;
    private string _operativeSearch = string.Empty;
    private int _operativeOffset;
    private string _squadSearch = string.Empty;
    private int _squadOffset;
    private bool _pendingSquadSearchRender;
    private string _worldEventSearch = string.Empty;
    private int _worldEventOffset;
    private string _worldEventSourceFilter = "ALL";
    private bool _pendingWorldActivityRender;
    private string _selectedSquadId = string.Empty;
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

        bool searchFieldFocused = EventSystem.current?.currentSelectedGameObject?.GetComponent<TMP_InputField>() != null;
        if (_open && Input.GetKeyDown(KeyCode.Escape) && !searchFieldFocused)
            SetOpen(false);

        if (_open && (_pendingSquadSearchRender || _pendingWorldActivityRender))
        {
            _pendingSquadSearchRender = false;
            _pendingWorldActivityRender = false;
            RenderPage();
        }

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
        CreateText(header, "Header Subtitle", "CONTRACTOR INTELLIGENCE  /  PERSISTENT WORLD DATABASE", 9, TextMuted, 88, 46, 560, 16, false);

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
        image.color = new Color(0.032f, 0.041f, 0.043f, 1f);
        image.raycastTarget = false;

        CreateText(sidebar, "Nav Caption", "INTELLIGENCE", 9, TextMuted, 22, 28, 170, 18, true);
        CreateImage(sidebar, "Nav Rule", 22, 56, 176, 1, Border);

        var tabs = new[]
        {
            ("OVERVIEW", "01", NetworkTab.Overview),
            ("SQUADS", "02", NetworkTab.Squads),
            ("WORLD ACTIVITY", "03", NetworkTab.WorldActivity),
            ("OPERATIVES", "04", NetworkTab.Population),
            ("NEMESIS", "05", NetworkTab.Nemesis)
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
                () => SelectTab(tabs[index].Item3),
                false
            );
            _navButtons.Add(button);
            _navTabs.Add(tabs[i].Item3);
            _navIndicators.Add(button.GetComponent<Image>());
            _navLabels.Add(button.GetComponentInChildren<TextMeshProUGUI>());

            if (tabs[i].Item3 == NetworkTab.Nemesis)
                button.gameObject.SetActive(_nemesis.HasEncounteredNemesis);
        }

        CreateImage(sidebar, "Sidebar Footer Rule", 22, 714, 176, 1, Border);
        CreateText(sidebar, "Node Label", "DATABASE NODE", 9, TextMuted, 22, 735, 170, 16, true);
        CreateText(sidebar, "Node Value", "LOCAL  /  SPT 5.0", 11, Accent, 22, 755, 176, 18, true);
        CreateText(sidebar, "Client Version", "PMC LIFE CLIENT  0.3.8", 8, TextMuted, 22, 785, 176, 16, false);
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
        if (tab == NetworkTab.Nemesis && !_nemesis.HasEncounteredNemesis)
            tab = NetworkTab.Overview;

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
            bool visible = _navTabs[i] != NetworkTab.Nemesis || _nemesis.HasEncounteredNemesis;
            _navButtons[i].gameObject.SetActive(visible);

            bool selected = _navTabs[i] == _tab;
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
            string querySegment = string.IsNullOrWhiteSpace(_operativeSearch)
                ? string.Empty
                : EncodeBase64Url(_operativeSearch.Trim()) + "/";
            string overviewJson = RequestHandler.GetJson(
                $"/pmclife/dashboard/{_operativeOffset}/10/{querySegment}"
            );
            string squadJson = RequestHandler.GetJson("/pmclife/squads");
            string worldEventsJson = RequestHandler.GetJson("/pmclife/world-events");
            string nemesisJson = RequestHandler.GetJson("/pmclife/nemesis");

            _overview = JsonSerializer.Deserialize<OverviewDto>(overviewJson, _jsonOptions) ?? new OverviewDto();
            _squads = JsonSerializer.Deserialize<SquadRankingDto[]>(squadJson, _jsonOptions) ?? [];
            _worldEvents = JsonSerializer.Deserialize<WorldEventDto[]>(worldEventsJson, _jsonOptions) ?? [];
            _nemesis = JsonSerializer.Deserialize<NemesisDto>(nemesisJson, _jsonOptions) ?? new NemesisDto();
            if (_tab == NetworkTab.Nemesis && !_nemesis.HasEncounteredNemesis)
                _tab = NetworkTab.Overview;
            RefreshNavigation();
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
            case NetworkTab.WorldActivity:
                BuildWorldActivityPage();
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
        BuildPageHeading("NETWORK OVERVIEW", "LIVE CONTRACTOR INTELLIGENCE  /  OBSERVED AND SIMULATED RECORDS REMAIN SEPARATE");

        float cardWidth = 316;
        float[] xs = [0, 338, 676, 1014];
        MetricCard("TOTAL CAREERS", Number(_overview.TotalCareers), "PERSISTENT PMC IDENTITIES", xs[0], 76, cardWidth, Accent);
        MetricCard("SPAWNED CAREERS", Number(_overview.SpawnedCareers), "SEEN IN AT LEAST ONE RAID", xs[1], 76, cardWidth, Usec);
        MetricCard("SQUADS", Number(_overview.SquadCount), "PERSISTENT GROUPS", xs[2], 76, cardWidth, Amber);
        MetricCard("OBSERVED RAIDS", Number(_overview.ObservedRaids), "PLAYER-WORLD TELEMETRY", xs[3], 76, cardWidth, Bear);

        var ranking = CreatePanel(_pageRoot!, "Squad Leaderboard Panel", 0, 204, 790, 330, PanelRaised);
        PanelHeading(ranking, "SQUAD LEADERBOARD", "TOP PERFORMING PERSISTENT GROUPS", 18);
        if (_squads.Length == 0)
        {
            EmptyState(ranking, "NO SQUAD DATA", "Persistent groups will appear as PMC careers enter the world.", 42, 88, 700, 190);
        }
        else
        {
            foreach (var item in _squads.Take(3))
            {
                int row = Array.IndexOf(_squads, item);
                float y = 66 + row * 78;
                var itemPanel = CreatePanel(ranking, "Squad Row " + item.Rank, 16, y, 758, 66, PanelSoft, false);
                CreateText(itemPanel, "Rank", item.Rank.ToString("00"), 17, Accent, 14, 14, 44, 32, true, TextAlignmentOptions.MidlineLeft);
                CreateText(itemPanel, "Squad Name", item.Squad?.Name ?? "UNKNOWN SQUAD", 14, TextMain, 64, 8, 390, 23, true);
                string side = item.Squad?.Side?.ToUpperInvariant() ?? "UNKNOWN";
                CreateText(itemPanel, "Squad Meta", $"{side}   /   {item.Squad?.MemberCount ?? 0} MEMBERS   /   SURVIVAL {item.SurvivalRate:0}%", 9, TextMuted, 65, 36, 420, 17, false);
                CreateText(itemPanel, "Squad Score", item.Score.ToString("0.0"), 19, Amber, 650, 11, 88, 28, true, TextAlignmentOptions.MidlineRight);
                CreateText(itemPanel, "Score Label", "NETWORK SCORE", 8, TextMuted, 630, 39, 108, 13, false, TextAlignmentOptions.MidlineRight);
            }
        }

        var intelligence = CreatePanel(_pageRoot!, "Network Intelligence Panel", 810, 204, 524, 330, PanelRaised);
        if (_nemesis.HasEncounteredNemesis)
        {
            PanelHeading(intelligence, "PERSONAL RIVAL", "A CONTACT RECORDED IN YOUR RAID HISTORY", 17);
            BuildNemesisSummary(intelligence, 16, 70, 492, 330);
        }
        else
        {
            PanelHeading(intelligence, "WORLD ACTIVITY", "THE POPULATION CONTINUES BETWEEN YOUR RAIDS", 17);
            BuildWorldStatusSummary(intelligence);
        }

        BuildRecentContactsPanel();
    }

    private void BuildWorldStatusSummary(RectTransform parent)
    {
        if (_worldEvents.Length == 0)
        {
            MiniMetric(parent, "SIMULATED PMC", Number(_overview.SimulatedCareers), 18, 82, 220);
            MiniMetric(parent, "RELATIONSHIPS", Number(_overview.RelationshipCount), 254, 82, 220);
            MiniMetric(parent, "OBSERVED PMC KILLS", Number(_overview.ObservedPmcKills), 18, 166, 220);
            MiniMetric(parent, "OBSERVED LOSSES", Number(_overview.ObservedDeaths), 254, 166, 220);
            CreateText(parent, "World Activity Note",
                "Off-screen operations advance independently. Real raid outcomes remain separate from simulated activity.",
                10, TextMuted, 20, 254, 480, 48, false);
            return;
        }

        for (int i = 0; i < _worldEvents.Length && i < 3; i++)
        {
            var item = _worldEvents[i];
            float y = 82 + i * 72;
            Color sourceColor = EventSourceColor(item.Source);
            CreateText(parent, "Activity Source " + i, item.Source.ToUpperInvariant(), 8, sourceColor, 18, y, 92, 16, true);
            CreateText(parent, "Activity Title " + i, item.Title, 10, TextMain, 116, y - 2, 370, 19, true);
            CreateText(parent, "Activity Description " + i, item.Description, 8, TextMuted, 116, y + 22, 370, 16, false);
            CreateText(parent, "Activity Time " + i, FormatLastSeen(item.OccurredUtc), 7, TextMuted, 116, y + 42, 370, 14, false);
            if (i < 2)
                CreateImage(parent, "Activity Divider " + i, 18, y + 62, 480, 1, Border);
        }
    }

    private void BuildWorldActivityPage()
    {
        BuildPageHeading("WORLD ACTIVITY", "A PERSISTENT EVENT LOG  /  VIRTUAL OPERATIONS AND CONFIRMED RAID OUTCOMES");

        int simulated = _worldEvents.Count(item => item.Source.Equals("Simulated", StringComparison.OrdinalIgnoreCase));
        int observed = _worldEvents.Count(item => item.Source.Equals("Observed", StringComparison.OrdinalIgnoreCase));
        MetricCard("RECENT EVENTS", Number(_worldEvents.Length), "LATEST PERSISTENT RECORDS", 0, 76, 316, Accent);
        MetricCard("SIMULATED", Number(simulated), "OFF-SCREEN OPERATIONS", 338, 76, 316, Amber);
        MetricCard("OBSERVED", Number(observed), "PLAYER-WORLD TELEMETRY", 676, 76, 316, Usec);
        MetricCard("ACTIVE SQUADS", Number(_overview.SquadCount), "CURRENT NETWORK", 1014, 76, 316, Bear);

        var timeline = CreatePanel(_pageRoot!, "World Activity Timeline", 0, 204, 850, 528, PanelRaised);
        var filteredEvents = _worldEvents
            .Where(item => _worldEventSourceFilter == "ALL"
                || item.Source.Equals(_worldEventSourceFilter, StringComparison.OrdinalIgnoreCase))
            .Where(item =>
            {
                if (string.IsNullOrWhiteSpace(_worldEventSearch))
                    return true;

                string term = _worldEventSearch.Trim();
                return item.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.SquadName.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.CareerNickname.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.EventType.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || item.Side.Contains(term, StringComparison.OrdinalIgnoreCase);
            })
            .ToArray();

        if (_worldEventOffset >= filteredEvents.Length)
            _worldEventOffset = Math.Max(0, ((filteredEvents.Length - 1) / 7) * 7);

        PanelHeading(timeline, "EVENT TIMELINE", $"{filteredEvents.Length:N0} MATCHING EVENTS  /  NEWEST FIRST", 15);
        CreateSearchInput(timeline, "World Event Search", "SEARCH EVENT / SQUAD / OPERATIVE", 278, 14, 270, 32, _worldEventSearch, SearchWorldEvents);
        CreateButton(timeline, "Clear World Event Search", "CLEAR", 556, 14, 66, 32, () => SearchWorldEvents(string.Empty), false);
        CreateButton(timeline, "World Events All", "ALL", 632, 14, 58, 32, () => SetWorldEventFilter("ALL"), _worldEventSourceFilter == "ALL");
        CreateButton(timeline, "World Events Observed", "OBS", 696, 14, 62, 32, () => SetWorldEventFilter("OBSERVED"), _worldEventSourceFilter == "OBSERVED");
        CreateButton(timeline, "World Events Simulated", "SIM", 764, 14, 66, 32, () => SetWorldEventFilter("SIMULATED"), _worldEventSourceFilter == "SIMULATED");

        var pageEvents = filteredEvents.Skip(_worldEventOffset).Take(7).ToArray();
        if (filteredEvents.Length == 0)
        {
            EmptyState(timeline, "NO MATCHING WORLD EVENTS",
                "Try another search or switch between observed and simulated records.",
                40, 100, 770, 280);
        }
        else
        {
            for (int i = 0; i < pageEvents.Length; i++)
            {
                var item = pageEvents[i];
                float y = 66 + i * 56;
                var row = CreatePanel(timeline, "World Event " + i, 16, y, 818, 50, PanelSoft, false);
                Color sourceColor = EventSourceColor(item.Source);
                CreateText(row, "Event Source", item.Source.ToUpperInvariant(), 8, sourceColor, 12, 14, 94, 20, true);
                CreateText(row, "Event Title", item.Title, 10, TextMain, 112, 5, 530, 19, true);
                CreateText(row, "Event Description", item.Description, 8, TextMuted, 112, 26, 530, 16, false);
                CreateText(row, "Event Time", FormatLastSeen(item.OccurredUtc), 7, TextMuted, 652, 14, 154, 18, false, TextAlignmentOptions.MidlineRight);
            }
        }

        int first = pageEvents.Length == 0 ? 0 : _worldEventOffset + 1;
        int last = pageEvents.Length == 0 ? 0 : _worldEventOffset + pageEvents.Length;
        CreateText(timeline, "World Event Page", $"{first:N0}-{last:N0}  /  {filteredEvents.Length:N0}", 8, TextMuted, 310, 490, 220, 20, false, TextAlignmentOptions.Center);
        var previousEventsButton = CreateButton(timeline, "World Events Previous", "←  PREVIOUS", 18, 482, 140, 30, () =>
        {
            if (_worldEventOffset >= 7)
            {
                _worldEventOffset -= 7;
                RenderPage();
            }
        }, false);
        previousEventsButton.interactable = _worldEventOffset >= 7;
        var nextEventsButton = CreateButton(timeline, "World Events Next", "NEXT  →", 692, 482, 140, 30, () =>
        {
            if (_worldEventOffset + 7 < filteredEvents.Length)
            {
                _worldEventOffset += 7;
                RenderPage();
            }
        }, false);
        nextEventsButton.interactable = _worldEventOffset + 7 < filteredEvents.Length;

        var intelligence = CreatePanel(_pageRoot!, "World Activity Intelligence", 870, 204, 464, 528, PanelRaised);
        PanelHeading(intelligence, "WORLD INTELLIGENCE", "EVENT SOURCE BREAKDOWN", 15);
        MiniMetric(intelligence, "SIMULATED EVENTS", Number(simulated), 20, 88, 196);
        MiniMetric(intelligence, "OBSERVED EVENTS", Number(observed), 236, 88, 196);
        MiniMetric(intelligence, "PMC KILLS LOGGED", Number(_worldEvents.Sum(item => item.KillCount)), 20, 174, 196);
        MiniMetric(intelligence, "SQUADS TRACKED", Number(_overview.SquadCount), 236, 174, 196);

        int usecEvents = _worldEvents.Count(item => item.Side.Equals("usec", StringComparison.OrdinalIgnoreCase));
        int bearEvents = _worldEvents.Count(item => item.Side.Equals("bear", StringComparison.OrdinalIgnoreCase));
        CreateText(intelligence, "Faction Activity Label", "FACTION ACTIVITY", 9, TextMuted, 20, 266, 420, 18, true);
        CreateText(intelligence, "USEC Activity", $"USEC  /  {usecEvents:N0} EVENTS", 9, Usec, 20, 294, 200, 18, true);
        CreateText(intelligence, "BEAR Activity", $"BEAR  /  {bearEvents:N0} EVENTS", 9, Bear, 236, 294, 200, 18, true);
        CreateImage(intelligence, "World Activity Divider", 20, 328, 424, 1, Border);
        CreateText(intelligence, "World Activity Note",
            "SIMULATED records describe off-screen operations. OBSERVED records come from accepted in-game telemetry. The two sources are never merged into one performance statistic.",
            9, TextMuted, 20, 350, 420, 104, false);
    }

    private void SearchWorldEvents(string value)
    {
        _worldEventSearch = value?.Trim() ?? string.Empty;
        _worldEventOffset = 0;
        _pendingWorldActivityRender = true;
    }

    private void SetWorldEventFilter(string source)
    {
        _worldEventSourceFilter = source;
        _worldEventOffset = 0;
        _pendingWorldActivityRender = true;
    }

    private static Color EventSourceColor(string source) =>
        source.Equals("Simulated", StringComparison.OrdinalIgnoreCase) ? Amber : Accent;



    private void BuildRecentContactsPanel()
    {
        var panel = CreatePanel(_pageRoot!, "Recent Contacts Panel", 0, 552, 1334, 180, PanelRaised);
        PanelHeading(panel, "RECENT OPERATIVES", "IDENTITIES MOST RECENTLY OBSERVED IN YOUR RAIDS  /  SELECT TO OPEN DOSSIER", 15);

        var contacts = _overview.Careers.Where(career => career.HasSpawned).Take(4).ToArray();
        if (contacts.Length == 0)
        {
            EmptyState(panel, "NO OPERATIVES OBSERVED YET", "PMC dossiers populate as persistent identities are encountered in raids.", 70, 72, 1190, 88);
            return;
        }

        for (int i = 0; i < contacts.Length; i++)
        {
            var career = contacts[i];
            float x = 18 + i * 326;
            string buttonName = "Recent Contact " + career.Id;
            CreateButton(panel, buttonName, string.Empty, x, 72, 315, 92, () => OpenCareer(career.Id), false);
            var card = panel.Find(buttonName) as RectTransform;
            if (card == null) continue;
            card.GetComponent<Image>().color = PanelSoft;
            CreateImage(card, "Faction Stripe", 0, 0, 3, 92, FactionColor(career.Side));
            CreateText(card, "Contact Name", career.Nickname, 12, TextMain, 16, 10, 270, 22, true);
            CreateText(card, "Contact Meta", $"{career.Side.ToUpperInvariant()}  /  LEVEL {career.Level}  /  {career.Archetype.ToUpperInvariant()}",
                8, TextMuted, 16, 36, 280, 16, false);
            CreateText(card, "Contact Last Seen", FormatLastSeen(career.LastSeenUtc), 8, Accent, 16, 62, 280, 16, true);
        }
    }

    private static string FormatLastSeen(string value) =>
        DateTimeOffset.TryParse(value, out var parsed)
            ? parsed.ToLocalTime().ToString("dd MMM yyyy  HH:mm")
            : "LAST SEEN RECENTLY";

    private static string FormatDuration(long seconds)
    {
        TimeSpan duration = TimeSpan.FromSeconds(Math.Max(0L, seconds));
        return duration.TotalHours >= 1
            ? $"{(long)duration.TotalHours}H {duration.Minutes:D2}M"
            : $"{duration.Minutes}M {duration.Seconds:D2}S";
    }



    private void BuildNemesisSummary(RectTransform parent, float x, float y, float width, float height)
    {
        bool currentRevealed = _nemesis.CurrentNemesisRevealed
            && !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname);
        string status = currentRevealed
            ? "IDENTITY CONFIRMED  /  ACTIVE RIVAL"
            : "RIVAL ARCHIVE  /  REPLACEMENT NOT YET IDENTIFIED";
        string name = currentRevealed
            ? _nemesis.CurrentNemesisNickname
            : !string.IsNullOrWhiteSpace(_nemesis.LastNemesisNickname)
                ? "LAST RIVAL  /  " + _nemesis.LastNemesisNickname
                : "PERSONAL RIVAL";

        CreateText(parent, "Nemesis Status", status, 9, currentRevealed ? Accent : Amber, x + 2, y, width - 4, 18, true);
        CreateText(parent, "Nemesis Name", name, 21, TextMain, x + 2, y + 28, width - 4, 36, true);
        string identity = currentRevealed
            ? $"{_nemesis.CurrentNemesisSide.ToUpperInvariant()}   /   LEVEL {_nemesis.CurrentNemesisLevel}"
            : "A new identity remains undisclosed until its first in-raid contact.";
        CreateText(parent, "Nemesis Identity", identity, 9, TextMuted, x + 3, y + 66, width - 6, 20, false);

        CreateImage(parent, "Nemesis Divider", x + 2, y + 94, width - 4, 1, Border);
        CreateText(parent, "Heat Label", "PLAYER HEAT", 9, TextMuted, x + 2, y + 106, 150, 18, true);
        CreateText(parent, "Heat Value", $"{_nemesis.PlayerHeat:0.0} / 100", 12, Amber, width - 120, y + 102, 112, 24, true, TextAlignmentOptions.MidlineRight);
        ProgressBar(parent, "Heat", x + 2, y + 132, width - 4, 8, _nemesis.PlayerHeat / 100.0, Amber);

        float metricY = y + 148;
        float metricW = (width - 16) / 3;
        MiniMetric(parent, "ENCOUNTERS", Number(_nemesis.Encounters), x, metricY, metricW);
        MiniMetric(parent, "RIVAL KILLS", Number(_nemesis.NemesisKillsOfPlayer), x + metricW + 8, metricY, metricW);
        MiniMetric(parent, "DEFEATS", Number(_nemesis.NemesisDeathsByPlayer), x + (metricW + 8) * 2, metricY, metricW);

        string firstContact = string.IsNullOrWhiteSpace(_nemesis.FirstContactUtc)
            ? "FIRST CONTACT RECORDED"
            : "FIRST CONTACT  /  " + FormatLastSeen(_nemesis.FirstContactUtc);
        CreateText(parent, "Nemesis First Contact", firstContact, 8, TextMuted, x + 2, height - 27, width - 4, 18, false);
    }



    private void BuildSquadsPage()
    {
        BuildPageHeading("SQUAD INTELLIGENCE", "PERSISTENT GROUPS  /  OBSERVED PERFORMANCE IS SEPARATE FROM WORLD SIMULATION");
        MetricCard("REGISTERED SQUADS", Number(_overview.SquadCount), "CURRENT PERSISTENT GROUPS", 0, 76, 316, Accent);
        MetricCard("OBSERVED OPERATIONS", Number(_squads.Sum(x => x.ObservedOperations)), "CONFIRMED IN-GAME RECORDS", 338, 76, 316, Usec);
        MetricCard("SIMULATED OPERATIONS", Number(_squads.Sum(x => x.SimulatedOperations)), "OFF-SCREEN WORLD ACTIVITY", 676, 76, 316, Amber);
        MetricCard("OBSERVED PMC KILLS", Number(_squads.Sum(x => x.ObservedKills)), "GROUP COMBAT RECORDS", 1014, 76, 316, Bear);

        var directory = CreatePanel(_pageRoot!, "Squad Directory", 0, 204, 850, 528, PanelRaised);
        var filteredSquads = _squads
            .Where(item =>
            {
                if (string.IsNullOrWhiteSpace(_squadSearch))
                    return true;

                string term = _squadSearch.Trim();
                var squad = item.Squad;
                return (squad?.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (squad?.Side?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (squad?.Members?.Any(member =>
                        member.Nickname.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || member.Role.Contains(term, StringComparison.OrdinalIgnoreCase)) ?? false);
            })
            .ToArray();

        if (_squadOffset >= filteredSquads.Length)
            _squadOffset = Math.Max(0, ((filteredSquads.Length - 1) / 7) * 7);

        PanelHeading(directory, "NETWORK RANKING", $"{filteredSquads.Length:N0} MATCHING GROUPS  /  SELECT TO INSPECT", 15);
        CreateSearchInput(directory, "Squad Search", "SEARCH SQUAD / FACTION / MEMBER", 460, 14, 280, 32, _squadSearch, SearchSquads);
        CreateButton(directory, "Clear Squad Search", "CLEAR", 750, 14, 82, 32, () => SearchSquads(string.Empty), false);

        CreateText(directory, "Column Rank", "RANK", 8, TextMuted, 20, 54, 48, 18, true);
        CreateText(directory, "Column Squad", "SQUAD / MEMBERS", 8, TextMuted, 78, 54, 340, 18, true);
        CreateText(directory, "Column Faction", "FACTION", 8, TextMuted, 430, 54, 80, 18, true);
        CreateText(directory, "Column Score", "SCORE", 8, TextMuted, 530, 54, 70, 18, true);
        CreateText(directory, "Column Survival", "SURVIVAL", 8, TextMuted, 620, 54, 80, 18, true);
        CreateText(directory, "Column Ops", "OPS", 8, TextMuted, 735, 54, 70, 18, true);

        var pageSquads = filteredSquads.Skip(_squadOffset).Take(7).ToArray();
        if (filteredSquads.Length == 0)
        {
            EmptyState(directory, "NO SQUADS FOUND", "Try another squad name, faction or operative.", 50, 110, 750, 280);
            _selectedSquadId = string.Empty;
        }
        else
        {
            var selected = pageSquads.FirstOrDefault(item =>
                string.Equals(item.Squad?.Id, _selectedSquadId, StringComparison.Ordinal))
                ?? pageSquads.FirstOrDefault();
            _selectedSquadId = selected?.Squad?.Id ?? string.Empty;

            for (int index = 0; index < pageSquads.Length; index++)
            {
                var item = pageSquads[index];
                string squadId = item.Squad?.Id ?? string.Empty;
                float y = 82 + index * 54;
                string rowName = "Squad Select " + squadId;
                CreateButton(directory, rowName, string.Empty, 14, y, 822, 48,
                    () =>
                    {
                        _selectedSquadId = squadId;
                        RenderPage();
                    }, false);
                var row = directory.Find(rowName) as RectTransform;
                if (row == null) continue;
                row.GetComponent<Image>().color = squadId == _selectedSquadId
                    ? new Color(0.11f, 0.15f, 0.13f, 1f)
                    : PanelSoft;

                CreateText(row, "Rank", item.Rank.ToString("00"), 13, Accent, 12, 9, 42, 28, true);
                string members = item.Squad?.Members is { Length: > 0 }
                    ? string.Join("  /  ", item.Squad.Members.Take(3).Select(member => member.Nickname))
                    : $"{item.Squad?.MemberCount ?? 0} members";
                CreateText(row, "Squad Name", item.Squad?.Name ?? "UNKNOWN", 10, TextMain, 64, 4, 345, 18, true);
                CreateText(row, "Squad Members", members, 8, TextMuted, 64, 24, 350, 15, false);
                string side = item.Squad?.Side?.ToUpperInvariant() ?? "—";
                CreateText(row, "Faction", side, 8, FactionColor(side), 420, 12, 84, 20, true);
                CreateText(row, "Score", item.Score.ToString("0.0"), 11, Amber, 520, 11, 72, 22, true);
                CreateText(row, "Survival", $"{item.SurvivalRate:0}%", 9, TextMain, 616, 12, 76, 20, true);
                CreateText(row, "Operations", $"{item.ObservedOperations + item.SimulatedOperations:N0}", 9, TextMain, 735, 12, 68, 20, false);
            }
        }

        int first = filteredSquads.Length == 0 ? 0 : _squadOffset + 1;
        int last = _squadOffset + pageSquads.Length;
        CreateText(directory, "Squad Page", $"{first:N0}-{last:N0}  /  {filteredSquads.Length:N0}", 8, TextMuted, 310, 490, 220, 20, false, TextAlignmentOptions.Center);
        var previousSquadButton = CreateButton(directory, "Squad Previous", "←  PREVIOUS", 18, 482, 140, 30, () =>
        {
            if (_squadOffset >= 7)
            {
                _squadOffset -= 7;
                RenderPage();
            }
        }, false);
        previousSquadButton.interactable = _squadOffset >= 7;
        var nextSquadButton = CreateButton(directory, "Squad Next", "NEXT  →", 692, 482, 140, 30, () =>
        {
            if (_squadOffset + 7 < filteredSquads.Length)
            {
                _squadOffset += 7;
                RenderPage();
            }
        }, false);
        nextSquadButton.interactable = _squadOffset + 7 < filteredSquads.Length;

        var dossier = CreatePanel(_pageRoot!, "Selected Squad Dossier", 870, 204, 464, 528, PanelRaised);
        PanelHeading(dossier, "SQUAD DOSSIER", "PERSISTENT GROUP RECORD", 15);
        var selectedItem = filteredSquads.FirstOrDefault(item =>
            string.Equals(item.Squad?.Id, _selectedSquadId, StringComparison.Ordinal));
        var squad = selectedItem?.Squad;
        if (selectedItem is null || squad is null)
        {
            EmptyState(dossier, "SELECT A SQUAD", "Choose a group from the network ranking to inspect its roster and record.", 24, 100, 416, 280);
            return;
        }

        CreateText(dossier, "Selected Squad Name", squad.Name, 18, TextMain, 20, 76, 424, 30, true);
        CreateText(dossier, "Selected Squad Faction", $"{squad.Side.ToUpperInvariant()}  /  RANK #{selectedItem.Rank:00}",
            9, FactionColor(squad.Side), 22, 108, 420, 18, true);

        MiniMetric(dossier, "NETWORK SCORE", selectedItem.Score.ToString("0.0"), 20, 138, 196);
        MiniMetric(dossier, "POPULARITY", selectedItem.Popularity.ToString("0"), 236, 138, 196);
        MiniMetric(dossier, "OBSERVED OPS", Number(squad.ObservedOperations), 20, 222, 196);
        MiniMetric(dossier, "SIMULATED OPS", Number(squad.SimulatedOperations), 236, 222, 196);

        CreateText(dossier, "Cohesion Label", "COHESION", 8, TextMuted, 20, 308, 110, 16, true);
        CreateText(dossier, "Cohesion Value", $"{squad.Cohesion:0}", 8, TextMain, 380, 308, 64, 16, true, TextAlignmentOptions.MidlineRight);
        ProgressBar(dossier, "Cohesion", 20, 328, 424, 7, squad.Cohesion / 100.0, Accent);
        CreateText(dossier, "Reputation Label", "REPUTATION", 8, TextMuted, 20, 346, 110, 16, true);
        CreateText(dossier, "Reputation Value", $"{squad.Reputation:0}", 8, TextMain, 380, 346, 64, 16, true, TextAlignmentOptions.MidlineRight);
        ProgressBar(dossier, "Reputation", 20, 366, 424, 7, squad.Reputation / 100.0, Amber);

        string leader = squad.Members.FirstOrDefault(member => member.CareerId == squad.LeaderCareerId)?.Nickname
            ?? "LEADER NOT IDENTIFIED";
        CreateText(dossier, "Squad Leader", "LEADER  /  " + leader, 9, TextMain, 20, 388, 420, 18, true);
        for (int i = 0; i < squad.Members.Length && i < 4; i++)
        {
            var member = squad.Members[i];
            float y = 414 + i * 25;
            CreateText(dossier, "Member " + i, member.Nickname, 8, TextMuted, 24, y, 260, 18, false);
            CreateText(dossier, "Member Role " + i, $"{member.Role.ToUpperInvariant()}  /  LV.{member.Level}",
                8, Accent, 280, y, 164, 18, false, TextAlignmentOptions.MidlineRight);
        }
    }

    private void SearchSquads(string value)
    {
        _squadSearch = value?.Trim() ?? string.Empty;
        _squadOffset = 0;
        _selectedSquadId = string.Empty;
        _pendingSquadSearchRender = true;
    }

    private void BuildNemesisPage()
    {
        if (!_nemesis.HasEncounteredNemesis)
        {
            BuildOverviewPage();
            return;
        }

        BuildPageHeading("PERSONAL NEMESIS", "A PERSISTENT RIVAL  /  ONE CAREER  /  A HISTORY THAT SURVIVES THE RAID");
        var rival = CreatePanel(_pageRoot!, "Nemesis Dossier", 0, 76, 820, 284, PanelRaised);
        PanelHeading(rival, "RIVAL DOSSIER", "PLAYER-SPECIFIC IDENTITY RECORD", 18);

        bool currentRevealed = _nemesis.CurrentNemesisRevealed
            && !string.IsNullOrWhiteSpace(_nemesis.CurrentNemesisNickname);
        string rivalName = currentRevealed
            ? _nemesis.CurrentNemesisNickname
            : !string.IsNullOrWhiteSpace(_nemesis.LastNemesisNickname)
                ? "LAST RIVAL  /  " + _nemesis.LastNemesisNickname
                : "RIVAL IDENTITY WITHHELD";
        CreateText(rival, "Rival Status",
            currentRevealed ? "IDENTITY CONFIRMED  /  ACTIVE RIVAL" : _nemesis.Status.ToUpperInvariant(),
            9, currentRevealed ? Accent : Amber, 22, 72, 740, 18, true);
        CreateText(rival, "Rival Name", rivalName, 26, TextMain, 22, 103, 740, 44, true);
        string identity = currentRevealed
            ? $"{_nemesis.CurrentNemesisSide.ToUpperInvariant()}  /  LEVEL {_nemesis.CurrentNemesisLevel}"
            : "A replacement identity remains hidden until its first in-raid contact.";
        CreateText(rival, "Rival Identity", identity, 10, TextMuted, 24, 151, 760, 22, false);
        CreateImage(rival, "Dossier Rule", 22, 184, 776, 1, Border);
        string firstContact = string.IsNullOrWhiteSpace(_nemesis.FirstContactUtc)
            ? "FIRST CONTACT  /  NOT YET RECORDED"
            : "FIRST CONTACT  /  " + FormatLastSeen(_nemesis.FirstContactUtc);
        CreateText(rival, "First Contact", firstContact, 9, Accent, 24, 198, 760, 20, true);
        CreateText(rival, "Rival Record", _nemesis.NemesisDefeatedByPlayer
            ? "RIVAL DEFEATED  /  CAREER RETIRED"
            : currentRevealed
                ? "ACTIVE RIVAL  /  IDENTITY PERSISTENT ACROSS ENCOUNTERS"
                : "PREVIOUS RIVAL ARCHIVED  /  REPLACEMENT NOT YET ENCOUNTERED",
            8, Amber, 24, 230, 760, 18, true);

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
        PanelHeading(panel, "PERSISTENT CAREER REGISTRY", $"{_overview.MatchingCareers:N0} MATCHING IDENTITIES", 16);
        CreateSearchInput(
            panel,
            "Operative Search",
            "SEARCH NAME / ID / FACTION / SQUAD",
            790,
            14,
            390,
            32,
            _operativeSearch,
            SearchOperatives
        );
        CreateButton(panel, "Clear Operative Search", "CLEAR", 1190, 14, 120, 32, () => SearchOperatives(string.Empty), false);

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

        int first = _overview.Careers.Length == 0 ? 0 : _operativeOffset + 1;
        int last = _overview.Careers.Length == 0 ? 0 : _operativeOffset + _overview.Careers.Length;
        CreateText(panel, "Roster Page", $"{first:N0}-{last:N0}  /  {_overview.MatchingCareers:N0}", 8, TextMuted, 520, 622, 280, 20, false, TextAlignmentOptions.Center);
        var previousRosterButton = CreateButton(panel, "Roster Previous", "←  PREVIOUS", 18, 618, 150, 30, () =>
        {
            if (_operativeOffset >= 10)
            {
                _operativeOffset -= 10;
                Refresh();
            }
        }, false);
        previousRosterButton.interactable = _operativeOffset >= 10;
        var nextRosterButton = CreateButton(panel, "Roster Next", "NEXT  →", 1160, 618, 150, 30, () =>
        {
            if (_operativeOffset + 10 < _overview.MatchingCareers)
            {
                _operativeOffset += 10;
                Refresh();
            }
        }, false);
        nextRosterButton.interactable = _operativeOffset + 10 < _overview.MatchingCareers;
    }

    private void SearchOperatives(string value)
    {
        _operativeSearch = value?.Trim() ?? string.Empty;
        _operativeOffset = 0;
        _nextRefresh = 0;
    }

    private static string EncodeBase64Url(string value) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private void OpenCareer(string careerId)
    {
        if (string.IsNullOrWhiteSpace(careerId)) return;
        try
        {
            string json = RequestHandler.GetJson("/pmclife/career/" + Uri.EscapeDataString(careerId));
            _selectedCareer = JsonSerializer.Deserialize<CareerDetailDto>(json, _jsonOptions);
            _selectedCareerId = careerId;
            _careerDossierTab = CareerDossierTab.Relationships;
            _tab = NetworkTab.Population;
            RefreshNavigation();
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
        string careerStatus = career.Retired ? "RETIRED IDENTITY" : career.HasSpawned ? "PERSISTENT OPERATIVE" : "UNOBSERVED CAREER";
        CreateText(_pageRoot!, "Career Subtitle",
            $"{career.Side.ToUpperInvariant()}  /  {career.Archetype.ToUpperInvariant()}  /  LEVEL {career.Level}  /  {careerStatus}",
            9, career.Retired ? Amber : TextMuted, 212, 36, 920, 18, false);

        MetricCard("OBSERVED RAIDS", Number(career.Raids), $"{career.Survived:N0} SURVIVED  /  {career.Deaths:N0} LOST", 0, 76, 316, Accent);
        MetricCard("SURVIVAL RATE", $"{career.SurvivalRate:0.0}%", $"CURRENT STREAK {career.CurrentSurvivalStreak}", 338, 76, 316, Usec);
        MetricCard("PMC KILLS", Number(career.PmcKills), $"K/D {career.KillDeathRatio:0.00}  /  PLAYER KILLS {career.PlayerKills:N0}", 676, 76, 316, Amber);
        MetricCard("CAREER EXPERIENCE", Number(career.Experience), $"LEVEL {career.Level}  /  {career.MilestoneCount:N0} MILESTONES", 1014, 76, 316, Bear);

        var bio = CreatePanel(_pageRoot!, "Career Biography", 0, 204, 650, 210, PanelRaised);
        PanelHeading(bio, "CAREER PROFILE", career.Retired ? "RETIRED IDENTITY" : "PERSISTENT IDENTITY", 16);
        CreateText(bio, "Career Biography Text",
            string.IsNullOrWhiteSpace(career.Biography) ? "No biography recorded." : career.Biography,
            11, TextMain, 20, 70, 610, 74, false);
        CreateText(bio, "Career Experience Detail", $"CAREER XP  /  {career.Experience:N0}", 8, Accent, 20, 160, 185, 18, true);
        TimeSpan playtime = TimeSpan.FromSeconds(Math.Max(0L, career.TotalPlaytimeSeconds));
        CreateText(bio, "Career Playtime Detail", $"OBSERVED TIME  /  {(long)playtime.TotalHours}H {playtime.Minutes:D2}M",
            8, TextMuted, 222, 160, 190, 18, true);
        CreateText(bio, "Career Loot Detail", $"LOOT RECORDED  /  ₽{career.TotalLootValue:N0}",
            8, Amber, 426, 160, 205, 18, true);

        var squad = CreatePanel(_pageRoot!, "Career Squad", 670, 204, 664, 210, PanelRaised);
        PanelHeading(squad, "SQUAD ASSIGNMENT", _selectedCareer.Squad?.Name ?? "NO PERSISTENT SQUAD", 16);
        if (_selectedCareer.Squad?.Members is { Length: > 0 })
        {
            CreateText(squad, "Career Squad Faction",
                $"{_selectedCareer.Squad.Side.ToUpperInvariant()}  /  {_selectedCareer.Squad.MemberCount} MEMBERS  /  COHESION {_selectedCareer.Squad.Cohesion:0}",
                8, Accent, 20, 64, 620, 16, true);
            for (int i = 0; i < _selectedCareer.Squad.Members.Length && i < 4; i++)
            {
                var member = _selectedCareer.Squad.Members[i];
                float y = 88 + i * 27;
                CreateText(squad, "Member " + i, member.Nickname, 9, TextMain, 20, y, 300, 20, true);
                CreateText(squad, "Member Role " + i, $"{member.Role.ToUpperInvariant()}  /  LEVEL {member.Level}",
                    8, TextMuted, 350, y, 280, 20, false, TextAlignmentOptions.MidlineRight);
            }
        }
        else
        {
            CreateText(squad, "No Squad Members", "This career is not currently assigned to a squad.",
                10, TextMuted, 20, 82, 600, 28, false);
        }

        CreateButton(_pageRoot!, "Career Relationships Tab", "RELATIONSHIPS",
            0, 434, 190, 32, () => SelectCareerDossierTab(CareerDossierTab.Relationships),
            _careerDossierTab == CareerDossierTab.Relationships);
        CreateButton(_pageRoot!, "Career Progression Tab", "TRAITS & SKILLS",
            202, 434, 190, 32, () => SelectCareerDossierTab(CareerDossierTab.Progression),
            _careerDossierTab == CareerDossierTab.Progression);
        CreateButton(_pageRoot!, "Career Raid History Tab", "RAID HISTORY",
            404, 434, 190, 32, () => SelectCareerDossierTab(CareerDossierTab.RaidHistory),
            _careerDossierTab == CareerDossierTab.RaidHistory);

        var detailPanel = CreatePanel(_pageRoot!, "Career Dossier Detail", 0, 478, 1334, 254, PanelRaised);
        switch (_careerDossierTab)
        {
            case CareerDossierTab.Progression:
                BuildCareerProgressionPanel(detailPanel);
                break;
            case CareerDossierTab.RaidHistory:
                BuildCareerHistoryPanel(detailPanel);
                break;
            default:
                BuildCareerRelationshipsPanel(detailPanel);
                break;
        }
    }

    private void SelectCareerDossierTab(CareerDossierTab tab)
    {
        _careerDossierTab = tab;
        RenderPage();
    }

    private void BuildCareerProgressionPanel(RectTransform panel)
    {
        PanelHeading(panel, "PERSONALITY & DEVELOPMENT", "STABLE PERSONALITY TRAITS  /  OBSERVED CAREER SKILL PROGRESSION", 15);
        var traits = CreatePanel(panel, "Career Traits Panel", 16, 68, 410, 174, PanelSoft, false);
        var skills = CreatePanel(panel, "Career Skills Panel", 438, 68, 410, 174, PanelSoft, false);
        var milestones = CreatePanel(panel, "Career Milestones Panel", 860, 68, 458, 174, PanelSoft, false);
        PanelHeading(traits, "PERSONALITY", "GENERATED CHARACTER PROFILE", 11);
        PanelHeading(skills, "SKILL TRACKS", "OBSERVED RAID PROGRESSION", 11);
        PanelHeading(milestones, "CAREER MILESTONES", $"{_selectedCareer!.Milestones.Length:N0} RECORDED AWARDS", 11);

        var traitItems = (_selectedCareer!.Traits ?? new Dictionary<string, double>())
            .OrderByDescending(item => item.Value).Take(5).ToArray();
        if (traitItems.Length == 0)
            EmptyState(traits, "NO TRAITS RECORDED", "Personality data is unavailable.", 12, 72, 386, 80);
        else
        {
            for (int i = 0; i < traitItems.Length; i++)
            {
                var item = traitItems[i];
                float y = 64 + i * 21;
                double percentage = Math.Clamp(item.Value * 100.0, 0, 100);
                CreateText(traits, "Trait Name " + i, item.Key.Replace('_', ' ').ToUpperInvariant(), 8, TextMain, 12, y, 220, 14, true);
                CreateText(traits, "Trait Value " + i, $"{percentage:0}%", 8, Accent, 340, y, 54, 14, true, TextAlignmentOptions.MidlineRight);
                ProgressBar(traits, "Trait " + i, 12, y + 15, 382, 4, percentage / 100.0, Accent);
            }
        }

        var skillItems = (_selectedCareer!.SkillProgress ?? new Dictionary<string, double>())
            .OrderByDescending(item => item.Value).Take(5).ToArray();
        if (skillItems.Length == 0)
            EmptyState(skills, "NO SKILL PROGRESSION", "Skills advance through observed raid activity.", 12, 72, 386, 80);
        else
        {
            for (int i = 0; i < skillItems.Length; i++)
            {
                var item = skillItems[i];
                float y = 64 + i * 21;
                double percentage = Math.Clamp(item.Value, 0, 100);
                CreateText(skills, "Skill Name " + i, item.Key.Replace('_', ' ').ToUpperInvariant(), 8, TextMain, 12, y, 220, 14, true);
                CreateText(skills, "Skill Value " + i, $"{percentage:0.0}%", 8, Accent, 340, y, 54, 14, true, TextAlignmentOptions.MidlineRight);
                ProgressBar(skills, "Skill " + i, 12, y + 15, 382, 4, percentage / 100.0, Accent);
            }
        }

        var awards = (_selectedCareer!.Milestones ?? [])
            .OrderByDescending(item => DateTimeOffset.TryParse(item.AwardedUtc, out var date) ? date : DateTimeOffset.MinValue)
            .Take(4).ToArray();
        if (awards.Length == 0)
            EmptyState(milestones, "NO MILESTONES YET", "Awards are recorded as the operative reaches career goals.", 12, 72, 434, 80);
        else
        {
            for (int i = 0; i < awards.Length; i++)
            {
                var item = awards[i];
                float y = 64 + i * 27;
                CreateText(milestones, "Milestone Name " + i, item.Name.ToUpperInvariant(), 8, Amber, 12, y, 430, 14, true);
                CreateText(milestones, "Milestone Description " + i, item.Description, 7, TextMuted, 12, y + 13, 430, 12, false);
            }
        }
    }

    private void BuildCareerHistoryPanel(RectTransform panel)
    {
        PanelHeading(panel, "RECENT RAID HISTORY", "OBSERVED IN-GAME RECORDS ONLY  /  NEWEST FIRST", 15);
        var raids = (_selectedCareer!.RecentRaidHistory ?? [])
            .OrderByDescending(item => DateTimeOffset.TryParse(item.OccurredUtc, out var date) ? date : DateTimeOffset.MinValue)
            .Take(5).ToArray();
        if (raids.Length == 0)
        {
            EmptyState(panel, "NO OBSERVED RAIDS YET",
                "The career history is populated only after accepted in-game raid telemetry.", 40, 82, 1250, 130);
            return;
        }

        CreateText(panel, "Raid History Column Map", "LOCATION / RESULT", 7, TextMuted, 22, 62, 250, 14, true);
        CreateText(panel, "Raid History Column Combat", "COMBAT", 7, TextMuted, 300, 62, 160, 14, true);
        CreateText(panel, "Raid History Column XP", "CAREER XP", 7, TextMuted, 482, 62, 100, 14, true);
        CreateText(panel, "Raid History Column Time", "TIME", 7, TextMuted, 602, 62, 90, 14, true);
        CreateText(panel, "Raid History Column Loot", "LOOT", 7, TextMuted, 720, 62, 140, 14, true);
        CreateText(panel, "Raid History Column Notes", "NOTES / RECORDED", 7, TextMuted, 882, 62, 420, 14, true);

        for (int i = 0; i < raids.Length; i++)
        {
            var item = raids[i];
            float y = 82 + i * 31;
            var row = CreatePanel(panel, "Raid History Row " + i, 16, y, 1302, 27, PanelSoft, false);
            Color outcomeColor = item.Outcome.Equals("Survived", StringComparison.OrdinalIgnoreCase)
                ? Accent : item.Outcome.Equals("Died", StringComparison.OrdinalIgnoreCase) ? Bear : Amber;
            CreateText(row, "Raid Map", item.Map.ToUpperInvariant(), 8, TextMain, 10, 5, 116, 17, true);
            CreateText(row, "Raid Outcome", item.Outcome.ToUpperInvariant(), 7, outcomeColor, 132, 5, 118, 17, true);
            CreateText(row, "Raid Combat", $"PMC {item.PmcKills:N0}  /  SCAV {item.ScavKills:N0}", 8, TextMuted, 284, 5, 170, 17, false);
            CreateText(row, "Raid XP", $"+{item.ExperienceGained:N0}", 8, Accent, 466, 5, 92, 17, true);
            CreateText(row, "Raid Duration", FormatDuration(item.ActiveSeconds), 8, TextMain, 586, 5, 92, 17, false);
            CreateText(row, "Raid Loot", $"₽{item.LootValue:N0}", 8, Amber, 704, 5, 145, 17, false);
            string notes = string.Join("  /  ", new[]
            {
                item.KilledByPlayer ? "KILLED BY PLAYER" : string.Empty,
                item.NearExtract ? "NEAR EXTRACT" : string.Empty,
                FormatLastSeen(item.OccurredUtc)
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
            CreateText(row, "Raid Notes", notes, 7, TextMuted, 866, 5, 420, 17, false);
        }
    }

    private void BuildCareerRelationshipsPanel(RectTransform panel)
    {
        PanelHeading(panel, "KNOWN RELATIONSHIPS",
            $"{_selectedCareer!.Relationships.Length:N0} RECORDED CONNECTIONS  /  OBSERVED AND SIMULATED HISTORY SEPARATED", 15);
        if (_selectedCareer.Relationships.Length == 0)
        {
            EmptyState(panel, "NO CONNECTIONS YET",
                "Co-raid and combat events will build a persistent relationship history.", 80, 78, 1160, 140);
            return;
        }

        foreach (var relation in _selectedCareer.Relationships.Take(4))
        {
            int index = Array.IndexOf(_selectedCareer.Relationships, relation);
            float y = 68 + index * 42;
            var row = CreatePanel(panel, "Relationship " + index, 18, y, 1298, 36, PanelSoft, false);
            CreateText(row, "Relationship Name", relation.OtherNickname, 9, TextMain, 12, 8, 250, 20, true);
            Color statusColor = relation.Status switch
            {
                "ALLY" => Accent,
                "RIVAL" or "CONFLICT" => Amber,
                "HOSTILE" => new Color(0.70f, 0.48f, 0.53f, 1f),
                _ => TextMuted,
            };
            CreateText(row, "Relationship Status", relation.Status, 8, statusColor, 270, 8, 90, 20, true);
            CreateText(row, "Relationship Shared Raids",
                $"RAIDS {relation.SharedRaids:N0}  /  OBS {relation.ObservedSharedRaids:N0}  /  SIM {relation.SimulatedSharedRaids:N0}",
                7, TextMuted, 370, 8, 310, 20, false);
            CreateText(row, "Relationship Affinity", $"AFFINITY  {relation.Affinity:0}", 8, Accent, 700, 8, 145, 20, true);
            CreateText(row, "Relationship Rivalry", $"RIVALRY  {relation.Rivalry:0}", 8, Amber, 870, 8, 145, 20, true);
            CreateText(row, "Relationship Kills", $"{relation.KillsByThisCareer:N0} : {relation.KillsByOther:N0}", 8, TextMain, 1110, 8, 160, 20, false, TextAlignmentOptions.MidlineRight);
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
        float availableWidth = Math.Max(120, parent.rect.width - 36);
        CreateText(parent, "Panel Title", title, titleSize, TextMain, 18, 12, availableWidth, 26, true);
        CreateText(parent, "Panel Subtitle", subtitle, 8, TextMuted, 19, 38, availableWidth, 15, false);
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

    private TMP_InputField CreateSearchInput(
        Transform parent,
        string name,
        string placeholderValue,
        float x,
        float y,
        float width,
        float height,
        string initialValue,
        Action<string> onSubmit
    )
    {
        var root = CreateRect(parent, name, x, y, width, height);
        var background = root.gameObject.AddComponent<Image>();
        background.sprite = WhiteSprite;
        background.color = PanelSoft;
        background.raycastTarget = true;

        var input = root.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = background;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = 64;
        input.caretColor = Accent;
        input.selectionColor = new Color(0.35f, 0.48f, 0.36f, 0.35f);

        var viewport = CreateRect(root, "Text Viewport", 10, 2, width - 20, height - 4);
        viewport.gameObject.AddComponent<RectMask2D>();
        var text = CreateText(viewport, "Input Text", string.Empty, 10, TextMain, 0, 0, width - 20, height - 4, false, TextAlignmentOptions.MidlineLeft);
        var placeholder = CreateText(viewport, "Input Placeholder", placeholderValue, 9, TextMuted, 0, 0, width - 20, height - 4, false, TextAlignmentOptions.MidlineLeft);
        input.textViewport = viewport;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.text = initialValue ?? string.Empty;
        input.onEndEdit.AddListener(value => onSubmit(value));
        AddOutline(root.gameObject, Border);
        return input;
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
