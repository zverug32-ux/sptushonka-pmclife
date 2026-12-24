const state = { query: "", offset: 0, limit: 50, total: 0, selectedId: null, overview: null };
const $ = (id) => document.getElementById(id);
const number = (value) => Number(value || 0).toLocaleString();
const formatDuration = (value) => {
  const seconds = Math.max(0, Number(value) || 0);
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  return hours > 0 ? `${hours}h ${minutes}m` : `${minutes}m`;
};
const escapeText = (value) => String(value ?? "");
let searchTimer = null;

function encodePathValue(value) {
  const bytes = new TextEncoder().encode(value);
  let binary = "";
  for (const byte of bytes) binary += String.fromCharCode(byte);
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

async function get(path) {
  const response = await fetch(path, {
    method: "GET",
    // SPT returns plain JSON instead of its compressed/shuffled game-client response frame.
    headers: { "responsecompressed": "0" },
    credentials: "same-origin",
    cache: "no-store"
  });
  if (!response.ok) throw new Error(`HTTP ${response.status} ${response.statusText}`);
  return response.json();
}

function setStatus(message, isError = false) {
  $("status").textContent = message;
  $("status").style.color = isError ? "#d39b9b" : "";
}

async function loadOverview() {
  setStatus("Loading PMC population…");
  try {
    const encodedQuery = encodePathValue(state.query);
    const data = await get(`/pmclife/dashboard/${state.offset}/${state.limit}/${encodedQuery}`);
    state.overview = data;
    state.total = data.MatchingCareers || 0;
    $("total-careers").textContent = number(data.TotalCareers);
    $("spawned-careers").textContent = number(data.SpawnedCareers);
    $("observed-raids").textContent = number(data.ObservedRaids);
    $("pmc-kills").textContent = number(data.ObservedPmcKills);
    $("deaths").textContent = number(data.ObservedDeaths);
    $("squads").textContent = number(data.SquadCount);
    $("relationships").textContent = number(data.RelationshipCount);
    $("encounters").textContent = number(data.EncounterCount);
    $("matching").textContent = `${number(state.total)} matching careers · ${number(data.SimulatedCareers)} simulated`;
    renderRoster(data.Careers || []);
    loadNetwork();
    const pages = Math.max(1, Math.ceil(state.total / state.limit));
    $("page-label").textContent = `Page ${Math.floor(state.offset / state.limit) + 1} of ${pages}`;
    $("previous").disabled = state.offset <= 0;
    $("next").disabled = state.offset + state.limit >= state.total;
    setStatus("Population loaded.");
  } catch (error) {
    setStatus("Could not load PMC Life data: " + error.message, true);
    $("roster-body").innerHTML = '<tr><td colspan="6" class="empty">Dashboard API unavailable. Check that the PMC Life server mod loaded.</td></tr>';
  }
}


async function loadNetwork() {
  try {
    const [squads, nemesis] = await Promise.all([
      get("/pmclife/squads"),
      get("/pmclife/nemesis")
    ]);
    renderSquadRankings(squads || []);
    renderNemesis(nemesis || {});
  } catch (error) {
    $("squad-ranking").textContent = "Network data unavailable: " + error.message;
    $("nemesis-card").textContent = "Nemesis data unavailable.";
  }
}

function renderSquadRankings(items) {
  const root = $("squad-ranking");
  root.replaceChildren();
  if (!items.length) {
    const empty = document.createElement("p");
    empty.className = "empty";
    empty.textContent = "No squad ranking data yet. Squads appear as persistent PMC groups are encountered.";
    root.append(empty);
    return;
  }

  for (const item of items) {
    const row = document.createElement("article");
    row.className = "ranking-row";
    const rank = document.createElement("span");
    rank.className = "ranking-rank";
    rank.textContent = String(item.Rank || "—").padStart(2, "0");
    const content = document.createElement("div");
    content.className = "ranking-content";
    const title = document.createElement("strong");
    title.textContent = item.Squad?.Name || "Unknown squad";
    const meta = document.createElement("small");
    meta.textContent = `${String(item.Squad?.Side || "Unknown").toUpperCase()} · ${number(item.Squad?.MemberCount)} members · popularity ${Number(item.Popularity || 0).toFixed(1)}`;
    const bar = document.createElement("div");
    bar.className = "ranking-bar";
    const fill = document.createElement("i");
    fill.style.width = Math.max(0, Math.min(100, Number(item.Score) || 0)) + "%";
    bar.append(fill);
    const activity = document.createElement("small");
    activity.className = "ranking-activity";
    activity.textContent = `Score ${Number(item.Score || 0).toFixed(1)} · observed ops ${number(item.ObservedOperations)} · simulated ops ${number(item.SimulatedOperations)} · observed kills ${number(item.ObservedKills)} · simulated kills ${number(item.SimulatedKills)}`;
    content.append(title, meta, bar, activity);
    row.append(rank, content);
    root.append(row);
  }
}

function renderNemesis(data) {
  const root = $("nemesis-card");
  root.replaceChildren();
  const status = document.createElement("span");
  status.className = "pill";
  status.textContent = data.Status || "Not identified";
  root.append(status);

  const rival = document.createElement("div");
  rival.className = "nemesis-name";
  rival.textContent = data.CurrentNemesisNickname
    ? data.CurrentNemesisNickname + " · " + String(data.CurrentNemesisSide || "").toUpperCase()
    : data.LastNemesisNickname
      ? "Last rival: " + data.LastNemesisNickname
      : "No personal rival identified yet";
  root.append(rival);

  const heatLabel = document.createElement("div");
  heatLabel.className = "heat-label";
  heatLabel.textContent = `Player level ${number(data.PlayerLevel)} · Heat ${Number(data.PlayerHeat || 0).toFixed(1)} / 100`;
  root.append(heatLabel);
  const heat = document.createElement("div");
  heat.className = "heat-bar";
  const heatFill = document.createElement("i");
  heatFill.style.width = Math.max(0, Math.min(100, Number(data.PlayerHeat) || 0)) + "%";
  heat.append(heatFill);
  root.append(heat);

  const stats = document.createElement("div");
  stats.className = "nemesis-stats";
  for (const [label, value] of [
    ["Encounters", data.Encounters],
    ["Rival kills player", data.NemesisKillsOfPlayer],
    ["Player defeats rival", data.NemesisDeathsByPlayer]
  ]) {
    const cell = document.createElement("div");
    const caption = document.createElement("small"); caption.textContent = label;
    const strong = document.createElement("strong"); strong.textContent = number(value);
    cell.append(caption, strong); stats.append(cell);
  }
  root.append(stats);

  if (data.LastNemesisOutcome) {
    const last = document.createElement("p");
    last.className = "network-note";
    last.textContent = "Last outcome: " + data.LastNemesisOutcome;
    root.append(last);
  }
  if (data.NextSpawnEligibleUtc) {
    const next = document.createElement("small");
    next.className = "muted";
    next.textContent = "Next spawn check: " + new Date(data.NextSpawnEligibleUtc).toLocaleString();
    root.append(next);
  }
  if (Array.isArray(data.History) && data.History.length) {
    const history = document.createElement("div");
    history.className = "nemesis-history";
    for (const event of data.History.slice(0, 5)) {
      const line = document.createElement("small");
      line.textContent = `${event.Nickname}: ${event.Event} · ${event.Outcome || "—"}`;
      history.append(line);
    }
    root.append(history);
  }
}

function renderRoster(careers) {
  const body = $("roster-body");
  body.replaceChildren();
  if (!careers.length) {
    const row = document.createElement("tr");
    const cell = document.createElement("td");
    cell.colSpan = 6;
    cell.className = "empty";
    cell.textContent = "No matching PMC careers.";
    row.append(cell);
    body.append(row);
    return;
  }
  for (const career of careers) {
    const row = document.createElement("tr");
    if (career.Id === state.selectedId) row.classList.add("selected");
    row.addEventListener("click", () => loadCareer(career.Id));
    const name = document.createElement("td");
    name.className = "name-cell";
    name.textContent = career.Nickname || "Unknown";
    const side = document.createElement("td");
    const tag = document.createElement("span");
    tag.className = "side " + String(career.Side || "").toLowerCase();
    tag.textContent = String(career.Side || "—").toUpperCase();
    side.append(tag);
    const level = document.createElement("td"); level.textContent = number(career.Level);
    const raids = document.createElement("td"); raids.textContent = number(career.Raids);
    const kills = document.createElement("td"); kills.textContent = number(career.PmcKills);
    const archetype = document.createElement("td"); archetype.className = "muted"; archetype.textContent = career.Archetype || "—";
    [name, side, level, raids, kills, archetype].forEach(cell => row.append(cell));
    body.append(row);
  }
}

async function loadCareer(careerId) {
  state.selectedId = careerId;
  renderRoster(state.overview?.Careers || []);
  try {
    const detail = await get(`/pmclife/career/${encodeURIComponent(careerId)}`);
    if (!detail || !detail.Career) throw new Error("Career not found");
    renderDetail(detail);
  } catch (error) {
    setStatus("Could not load career: " + error.message, true);
  }
}

function addMetric(container, label, value) {
  const node = document.createElement("div");
  node.className = "metric";
  const caption = document.createElement("span"); caption.textContent = label;
  const strong = document.createElement("strong"); strong.textContent = typeof value === "number" ? number(value) : String(value ?? "—");
  node.append(caption, strong); container.append(node);
}

function section(title) {
  const node = document.createElement("section"); node.className = "detail-section";
  const heading = document.createElement("h3"); heading.textContent = title;
  node.append(heading); return node;
}

function renderDetail(detail) {
  const career = detail.Career;
  const root = $("detail"); root.replaceChildren();
  const header = document.createElement("div"); header.className = "detail-header";
  const name = document.createElement("div");
  const h = document.createElement("h2"); h.textContent = career.Nickname;
  const sub = document.createElement("p"); sub.textContent = `${career.Side} · ${career.Archetype} · Level ${career.Level}`;
  name.append(h, sub); header.append(name);
  const pill = document.createElement("span"); pill.className = "pill"; pill.textContent = career.HasSpawned ? "Encountered" : "Roster only";
  header.append(pill); root.append(header);

  const bio = section("Biography");
  const text = document.createElement("p"); text.className = "bio"; text.textContent = career.Biography || "No biography recorded.";
  bio.append(text); root.append(bio);

  const stats = section("Observed career");
  const grid = document.createElement("div"); grid.className = "metric-grid";
  [["Level", career.Level], ["Career XP", career.Experience], ["Raids", career.Raids], ["Survived", career.Survived], ["Deaths", career.Deaths], ["Survival rate", `${Number(career.SurvivalRate || 0).toFixed(1)}%`], ["PMC kills", career.PmcKills], ["USEC kills", career.UsecKills], ["BEAR kills", career.BearKills], ["Scav kills", career.ScavKills], ["K/D", Number(career.KillDeathRatio || 0).toFixed(2)], ["Player kills", career.PlayerKills], ["Deaths to player", career.DeathsToPlayer], ["Playtime", formatDuration(career.TotalPlaytimeSeconds)], ["Current streak", career.CurrentSurvivalStreak], ["Best streak", career.BestSurvivalStreak], ["Near extracts", career.NearExtracts], ["Loot value", career.TotalLootValue], ["Milestones", career.MilestoneCount]].forEach(([label,value]) => addMetric(grid,label,value));
  stats.append(grid); root.append(stats);

  const skills = section("Career skills");
  const skillsMap = detail.SkillProgress || {};
  for (const [label,value] of Object.entries(skillsMap)) {
    const row = document.createElement("div"); row.className = "bar-row";
    const caption = document.createElement("span"); caption.textContent = label;
    const bar = document.createElement("div"); bar.className = "bar";
    const fill = document.createElement("i"); fill.style.width = Math.max(0,Math.min(100,Number(value)||0)) + "%"; bar.append(fill);
    const score = document.createElement("b"); score.textContent = Math.round(Number(value)||0);
    row.append(caption,bar,score); skills.append(row);
  }
  if (!Object.keys(skillsMap).length) skills.append(document.createTextNode("No skill progression yet."));
  root.append(skills);

  const traits = section("Personality traits");
  const pills = document.createElement("div"); pills.className = "pills";
  for (const [label,value] of Object.entries(detail.Traits || {})) {
    const node = document.createElement("span"); node.className = "pill"; node.textContent = `${label}: ${Math.round(Number(value)*100)}`;
    pills.append(node);
  }
  traits.append(pills); root.append(traits);

  if (detail.Squad) {
    const squad = section("Squad");
    const line = document.createElement("p"); line.className = "bio";
    line.textContent = `${detail.Squad.Name} · ${detail.Squad.Side} · ${detail.Squad.MemberCount} members · cohesion ${Math.round(detail.Squad.Cohesion)}`;
    squad.append(line);
    const members = document.createElement("div"); members.className = "pills";
    for (const member of detail.Squad.Members || []) {
      const node = document.createElement("span"); node.className = "pill";
      node.textContent = `${member.Nickname} · ${member.Role} · Lv.${member.Level}`;
      members.append(node);
    }
    squad.append(members); root.append(squad);
  }

  const milestones = section("Milestones");
  const milestonePills = document.createElement("div"); milestonePills.className = "pills";
  for (const item of detail.Milestones || []) {
    const node = document.createElement("span"); node.className = "pill"; node.textContent = item.Name;
    node.title = item.Description || ""; milestonePills.append(node);
  }
  if (!milestonePills.childElementCount) milestonePills.textContent = "No milestones yet.";
  milestones.append(milestonePills); root.append(milestones);

  const relations = section("Relationships");
  const relationList = document.createElement("div"); relationList.className = "history";
  for (const item of detail.Relationships || []) {
    const node = document.createElement("div"); node.className = "history-item";
    const left = document.createElement("div");
    const strong = document.createElement("strong"); strong.textContent = item.OtherNickname;
    const small = document.createElement("small"); small.textContent = `Shared raids: ${number(item.SharedRaids)} · Rivalry: ${Math.round(item.Rivalry)} · Affinity: ${Math.round(item.Affinity)}`;
    left.append(strong,small);
    const right = document.createElement("small"); right.textContent = `${number(item.KillsByThisCareer)} : ${number(item.KillsByOther)}`;
    node.append(left,right); relationList.append(node);
  }
  if (!relationList.childElementCount) relationList.textContent = "No recorded relationships.";
  relations.append(relationList); root.append(relations);

  const history = section("Recent raid history");
  const historyList = document.createElement("div"); historyList.className = "history";
  for (const item of (detail.RecentRaidHistory || []).slice(0,10)) {
    const node = document.createElement("div"); node.className = "history-item";
    const left = document.createElement("div");
    const strong = document.createElement("strong"); strong.textContent = `${item.Map || "Unknown map"} · ${item.Outcome}`;
    const small = document.createElement("small"); small.textContent = `${new Date(item.OccurredUtc).toLocaleString()} · ${formatDuration(item.ActiveSeconds)} · +${number(item.ExperienceGained)} career XP`;
    left.append(strong,small);
    const right = document.createElement("small"); right.textContent = `PMC ${number(item.PmcKills)} · Scav ${number(item.ScavKills)}`;
    node.append(left,right); historyList.append(node);
  }
  if (!historyList.childElementCount) historyList.textContent = "No observed raid history yet.";
  history.append(historyList); root.append(history);
}

$("refresh").addEventListener("click", loadOverview);
$("search").addEventListener("input", (event) => {
  clearTimeout(searchTimer);
  searchTimer = setTimeout(() => {
    state.query = event.target.value;
    state.offset = 0;
    loadOverview();
  }, 250);
});
$("previous").addEventListener("click", () => { state.offset = Math.max(0,state.offset-state.limit); loadOverview(); });
$("next").addEventListener("click", () => { state.offset += state.limit; loadOverview(); });
loadOverview();
