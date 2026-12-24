# Implemented systems — PMC Life 0.13.7 / Client 0.3.8

## Runtime flow

```text
SPT startup
  ├─ BotCallsigns loads its name pools
  └─ PMC Life PostLoad + 100
       ├─ acquire Data/population.lock
       ├─ migrate Data/population.json to schema v7 (backup first)
       ├─ load Data/encounters/*.json
       ├─ reconcile interrupted career/encounter writes
       ├─ reserve player/career/encounter AIDs
       ├─ repair stable career identity records
       ├─ seed missing careers from USEC/BEAR PMC name pools
       ├─ repair squad references
       ├─ advance deterministic PMC and squad simulations
       ├─ install bot generation postfix
       └─ install native profile search/view hooks

PMC generation
  ├─ resolve career by faction + source callsign
  ├─ capture or restore appearance
  ├─ allocate encounter AID
  ├─ persist encounter file
  └─ assign encounter AID to BotBase.Aid

Client activity
  ├─ observe registered PMC bots
  ├─ collect cumulative active time, deaths and kill links
  ├─ persist cumulative encounter snapshots before raid finalization
  ├─ POST /pmclife/activity with encounter AID + runtime profile ID
  ├─ server validates SPT session, encounter AID and runtime profile ID
  ├─ confirmed death/extraction closes an outcome; despawn alone does not
  ├─ final raid snapshot resolves remaining unknown PMCs as Missing
  └─ batched outcome commit updates career XP, skills, milestones and history

Local dashboard
  ├─ wwwroot static page
  ├─ GET /pmclife/dashboard for search and population summary
  ├─ GET /pmclife/career for career details
  ├─ GET /pmclife/squads for the observed/simulated squad leaderboard
  └─ GET /pmclife/nemesis for the current player's rival status
```

## Identity layers

| Layer | Lifetime | Purpose |
|---|---|---|
| CareerId | Permanent | Internal PMC career key |
| ProfileId | Permanent | EFT-facing MongoId for profile search/view |
| Career AccountId | Permanent | Stable AID returned in profile search |
| Encounter AID | One generated spawn, retained 30 days | Runtime profile alias assigned to BotBase.Aid |
| RuntimeProfileId | One generated spawn | Validates that a report refers to the same generated bot |
| SessionId | Player session | Restricts encounter alias and activity report access |

The source identity key remains normalized faction + callsign. This is reliable only while SPT's within-raid unique-name handling prevents same-faction duplicates.

## Data storage

- `Data/population.json`: careers, source index, event ledger, relationships, squads, per-player world/Nemesis state and simulation clock.
- `Data/population.json.schema-v1.bak` through `.schema-v5.bak`: pre-migration backups.
- `Data/population.lock`: exclusive writer lock.
- `Data/encounters/{AID}.json`: one record per generated spawn, including equipment/customization and cumulative raid activity, pruned after 30 days.

Population writes use serialized snapshots and atomic replacement. Encounter writes are per-file and durable before publishing the AID to SPT. Startup reconciliation repairs a career if the process stops after writing an encounter but before the population snapshot.

## Domain systems

### Career

Observed progression and statistics are separate from synthetic simulation counters. Archetype, biography and personality traits are generated deterministically and do not reroll on server restart. Career progression stores skill progress, one-time milestones and the latest 100 observed raid-history entries.

### World simulation

The daily simulator processes only PMCs that have spawned at least once, and never simulates days before a PMC's first observed spawn. It uses deterministic per-career/per-day rolls, has a bounded 30-day catch-up window, and records synthetic raids/survival/deaths/kills/XP separately.

### Squads

Every spawned PMC is assigned to exactly one uniquely named same-faction persistent squad. When SPT supplies a native GroupId, PMC Life correlates bots generated in the same actual SPT group into one persistent squad for that session. Squads have up to four members, leader/role assignments, cohesion, reputation and persistent identity. Their off-screen operations are simulated independently of individual PMC simulations. Operation readiness, survival and combat output respond to the leader's teamwork/discipline and the squad's Support, Scout, Assault and Veteran role mix. This affects simulated world outcomes only; it does not modify SAIN or in-raid combat. Observed group outcomes are counted only when SPT supplies a native GroupId. A deterministic ranking projection combines activity, survival, combat, cohesion and reputation; popularity measures exposure, not combat power. This records observed group composition; it does not yet force future SPT group-spawn decisions.

### Personal Nemesis

Player level is reported by the optional client observer. A per-profile heat value grows with progression and notable Nemesis encounters. Starting at level 10, the server makes cooldown-limited spawn checks while SPT generates PMCs. On a successful roll, one existing PMC career is selected as that player's persistent rival and its identity/appearance is applied to the generated bot. The rival's death retires that career; a replacement is not eligible until a cooldown expires. This is identity selection only: PMC Life does not modify SAIN's decision-making or combat parameters. Actual spawn frequency and player-profile/session identity still require live runtime verification.

### Relationships

Relationships use a canonical sorted career pair. Co-raid events increase affinity; combat events increase rivalry and directional kill counts. The event ledger uses event IDs as idempotency keys. Kill links from the optional client observer feed combat relationship events.

### Raid telemetry and outcomes

The optional BepInEx client observer sends cumulative reports to the static `/pmclife/activity` route. `PmcRaidActivityService` validates the SPT session, encounter AID, runtime profile ID and raid GUID. It processes cumulative kill/time counters, idempotent kill links and final outcomes.

`RaidOutcomeService` updates observed counters, career XP, five skill tracks, milestones and history exactly once per encounter. All final outcomes from one client report are applied in a single population snapshot rather than one full write per PMC. Population state is saved before encounter outcome markers; startup reconciliation repairs any marker if the process stops between writes. Cumulative encounter telemetry is separately persisted as reports arrive.

The client observer is session-bound but not cryptographically signed; it is intended for local single-player SPT. Exact native EFT XP and loot value are not yet reported. PMC Life derives internal career XP from observed time, kills and outcomes; this is not native EFT XP. A bot is marked Survived only when the client profile exposes a successful exit status. A despawn/unregister alone is not final; unknown outcomes become Missing only at the final raid snapshot.

### Native profile integration

Profile search returns persistent career AccountIds. Profile view accepts either a stable career AccountId or a session-scoped encounter AID. It includes the latest saved encounter equipment snapshot; hideout, skills, quests and achievements remain future work.

### Local dashboard

The server package includes a read-only `wwwroot` dashboard. It uses GET routes `/pmclife/dashboard`, `/pmclife/career`, `/pmclife/squads` and `/pmclife/nemesis` to search careers and display stats, biography, traits, skill progress, milestones, squad, relationships and recent raid history. It does not mutate population data. The dashboard is a development/management surface. The client plugin also provides a native Unity Canvas PMC Network interface on Pause, using the same read-only server endpoints.

## Automated domain tests

The CI workflow runs nineteen tests before packaging: case-insensitive identity keys, Unicode normalization, deterministic simulation, first-spawn gating, separation of synthetic and observed stats, retired/unspawned filtering, the 30-day catch-up cap, raid outcome finalization, and career XP reward rules.

## Optional client observer

The client source is in `src/PMC.Life.Client`. It targets `net10.0` and uses the SPT 5.0 IL2CPP package set (`BepInEx.Unity.IL2CPP`, `EscapeFromTushonka.GameLibs` and `SPTushonka.Modules`) from the SP-Tushonka NuGet feed. It uses `BasePlugin`, SPT `ModulePatch` hooks and `SPTushonka.Common.Http.RequestHandler`. GitHub Actions now builds the client against those packages and publishes a separate client ZIP; this verifies compilation, not in-game behaviour.

## Deliberate non-goals for this version

- No dependency on SPTushonka Radar.
- No modification/fork of Gravity or SAIN.
- No hard APBS dependency.
- No PBT code copied into this repository.
- No claim of live raid correctness until tested in the actual SPT 5.0.0 runtime.


## In-game PMC Network — client 0.2.0

- Native Unity Canvas interface; the old IMGUI debug window is not used.
- Overview shows persistent population metrics, the top squad ranking, world activity and recently observed operatives.
- Squad ranking rows are selectable and open a squad dossier with leader, members, cohesion, reputation, observed operations and simulated operations.
- Operative cards open the persistent career dossier.
- The Nemesis navigation item and its overview panel are absent until telemetry records the rival in one of the player's raids.
- The server records first contact from the first accepted cumulative report containing the current Nemesis encounter. This means the rival was present in the same raid and observed by the client bridge; it does not claim that the player visually spotted the bot.
- After a rival has been revealed once, the archive remains available. A replacement rival remains undisclosed until its own first in-raid contact.
- Existing schema-v7 saves remain compatible. The visibility rule uses the stored reveal flag and encounter timestamps to recognize an already encountered current rival from an older save.


## World Activity — server 0.12.0 / client 0.3.0

- Persistent world-event history is capped at the newest 500 records and deduplicated by event ID.
- Simulated squad operations generate events with squad, faction, outcome and kill snapshots.
- Observed raid outcomes generate separate events from accepted in-game telemetry.
- Nemesis first contact generates a distinct observed event.
- The in-game World Activity tab shows the newest records and source breakdown.
- The Overview panel shows the latest world events when available.
- Event sources remain distinct: Simulated is off-screen world activity; Observed is a confirmed in-game telemetry record.
- The event history is an additive schema-v7 field. Existing saves initialize an empty history and continue to load without a schema bump.


## Persistent social relationships — server 0.12.1 / client 0.3.1

- When two persistent PMC careers are observed in the same valid SPT group during a raid, PMC Life records an observed shared-raid relationship.
- Real PMC kills strengthen rivalry and reduce affinity.
- Off-screen simulated squad operations strengthen relationships between persistent squad members.
- Shared raid totals retain separate observed and simulated counters. Older schema-v7 saves treat legacy shared-raid counts as observed; new simulated activity does not erase that history.
- Relationship events appear in World Activity and the operative career dossier.
- Co-raid matching ignores empty and all-zero SPT group identifiers and requires matching PMC sides.


## Persistent squad group identity bridge — server 0.13.0 / client 0.3.1

- When a generated PMC has no native SPT GroupId (empty or all-zero), PMC Life assigns a deterministic 24-hex profile GroupId derived from the SPT profile session and persistent squad ID.
- Returning members of the same persistent squad receive the same profile GroupId.
- Native non-zero SPT GroupIds are preserved. TeamId, faction/side, gear and spawn selection are not changed.
- The synthetic GroupId is written back to the encounter record so later raid telemetry can correlate the same group.
- The bridge does not force additional bots to spawn or choose spawn slots. Whether SPT's in-game group controller treats the shared profile GroupId as a native cohesive squad still requires a live raid test.


## Strict Nemesis contact gate — server 0.13.1 / client 0.3.2

- The client observer still records all active PMC identities, but a raid presence alone does not unlock Nemesis.
- A contact flag is set when the bot is within 22m of the player in any direction, or within 60m and within a 65-degree angle from the player's forward direction.
- Direct combat also marks contact: the player kills the bot or the bot kills the player.
- The contact flag is cumulative for the raid and is sent with normal activity telemetry.
- The server reveals the current Nemesis only when contact or direct combat is confirmed. An unencountered Nemesis that dies off-screen does not disclose its identity.
- The first-contact timestamp and Nemesis tab remain hidden until the gate is satisfied.


## Searchable operative registry — server 0.13.2 / client 0.3.3

- The in-game Operatives tab supports server-side search across nickname, source nickname, career ID, faction, archetype, biography and persistent squad name.
- Search terms are UTF-8 encoded into a Base64URL route segment for SPT 5 routing compatibility.
- Results are paginated in 10-career pages with previous/next controls and a clear-search action.
- Matching count reflects the full filtered result set, not just the current page.


## Relationship status classification — server 0.13.3 / client 0.3.4

Each operative dossier now translates numeric affinity and rivalry into a readable relationship state:
- HOSTILE: rivalry >= 60
- RIVAL: rivalry >= 30
- ALLY: affinity >= 45 (when the higher rivalry states do not apply)
- CONFLICT: rivalry >= 10
- KNOWN: at least one shared raid or simulated squad operation
- NEUTRAL: no meaningful current relationship score

The status is derived from persisted relationship values; it does not replace the underlying numeric affinity, rivalry or source-separated raid counters.


## Searchable squad ranking and World Activity — server 0.13.4 / client 0.3.5

- The squad ranking endpoint returns up to 1,000 ranked groups so the in-game directory can browse the persistent network rather than only the top eight.
- The Squads tab supports client-side search by squad name, faction, member nickname and role, with seven entries per page and a selected-squad dossier.
- The World Activity timeline supports text search across event title, description, squad, operative, event type and faction.
- World Activity has source filters for ALL, OBSERVED and SIMULATED, with seven events per page.
- Previous/next controls are disabled at page boundaries. Search state is applied after input focus is released so clear/filter controls are not destroyed by the input field's end-edit event.


## Persistent native PMC grouping — client 0.3.8

- Hooks SPT's `BotSpawner.GetGroupAndSetEnemies` method.
- A non-zero profile GroupId is the primary group key, scoped by PMC role and BotZone. This lets members of one persistent squad rejoin the same native BotsGroup across separate spawn waves in the same zone.
- When no persistent GroupId is available, the client falls back to the shared ShallBeGroupParams pointer for the original per-wave grouping behaviour.
- Bots with neither a persistent GroupId nor a ShallBeGroup wave use native SPT grouping unchanged.
- The native group's TargetMembersCount grows as persistent members join and respects the SPT wave's StartCount when it is available.
- The map is reset at raid start and world disposal.
- This groups already-selected profiles; it does not yet choose persistent squad members for SPT's spawn cache or force spawn composition. Runtime validation is still required. SAIN is not modified.


## Operative dossier expansion — server 0.13.5 / client 0.3.7

- The in-game Operatives dossier now has dedicated Relationships, Traits & Skills, and Raid History views.
- Traits are rendered as stable character-profile attributes; skill tracks are displayed as observed progression values with progress bars.
- Milestones show the most recent career awards and descriptions.
- Raid History displays the latest five observed raids with map, outcome, PMC/scav kills, career XP, active duration, loot value, near-extract/player-death notes and timestamp.
- The dossier now consumes the existing server career-detail fields rather than leaving traits, skills, milestones and raid history unused by the client.
- Escape closes PMC Network unless a TMP search field is focused. Pause continues to toggle the interface.

## Nemesis replacement contact timestamp — server 0.13.5

- Assigning a replacement rival resets the current-rival first-contact timestamp and reveal flag without erasing the previous rival's history.
- The Nemesis panel does not show a replacement's identity or first-contact date until that specific replacement has been encountered.
- The archived previous rival retains its history; a replacement gets its own first-contact timestamp.
- A regression test verifies that assigning a replacement does not inherit the previous rival's first-contact timestamp.


## Off-screen Nemesis terminal outcomes — server 0.13.6

- A Nemesis final death outcome is processed even when the client observer never registered proximity contact or combat.
- The server retires the persistent rival career and starts the replacement cooldown, but does not set CurrentNemesisRevealed.
- An unseen rival's death therefore affects the world state without exposing its identity in PMC Network.
- Survived or Missing outcomes without contact do not create an encounter reveal or retire the rival.
- A regression test verifies the terminal-outcome gate.


## Nemesis archive identity gate — server 0.13.6

- The Nemesis dashboard response filters history by whether that specific career identity was revealed.
- An unseen rival killed off-screen remains hidden even if the player has previously discovered a different rival and the Nemesis tab is already unlocked.
- Previously encountered rivals remain in the archive; legacy save histories can reconstruct reveal state from contact/encounter entries.
- A regression test covers both the hidden unseen identity and the retained known rival archive.


## Role-aware squad tactics — server 0.13.7

- Squad operation readiness receives deterministic modifiers from average teamwork, leader teamwork/discipline, and Veteran/Scout representation.
- Simulated survival receives modifiers from discipline, caution, and Support/Scout/Veteran representation.
- Simulated combat output receives modifiers from aggression and Assault/Veteran representation.
- A member assigned the Leader role still contributes their underlying archetype to the combat-role mix.
- World Activity descriptions include the operation's role composition.
- These modifiers affect only off-screen squad simulation. They do not alter observed raid data, SPT's bot selection, SAIN, or in-raid AI.
