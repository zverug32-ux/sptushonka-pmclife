# PMC Life — project context

Last updated: 2026-12-24

This file is the hand-off note for future work in this repository. Read it before making code or architecture changes. Update it whenever a meaningful decision, implementation, or blocker changes.

## 1. Goal

Build **PMC Life**, a standalone mod targeting **SPT 5.0.0**, that simulates a persistent military and social population inside Tarkov.

Every significant PMC has a stable identity, appearance, biography, personality, career, raid history, progression and relationships. Squads have persistent members, leaders, roles, reputation, activity and histories; the world simulates events independently of the player. A player-specific Nemesis is revealed only after an in-raid contact, and its death is permanent. The long-term goal includes recruiting and commanding the player's own squad.

Fundamental boundaries: SAIN remains external combat AI; PMC Life owns identity, history and world simulation. Do not modify SAIN. Black Division is explicitly out of current scope. Observed and simulated activity remain separate.

The project is developed in this chat and tracked in this GitHub repository.

## 2. Repository boundaries

- This repository: `zverug32-ux/sptushonka-pmclife`.
- **SPTushonka Radar is a separate project.** Do not add a dependency on it or mix its code, issues, or release plan into PMC Life.
- The original PBT repository is a read-only reference: [harmonyzt/Harmony_Profiles](https://github.com/harmonyzt/Harmony_Profiles). Do not modify it.
- **BotCallsigns is a required runtime dependency** for PMC Life: [harmonyzt/BotCallsigns, SPT-5.0 branch](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0). Its mod GUID is `com.harmonyzt.botcallsigns`, version `3.0.0`.
- Gravity and SAIN are external mods. Do not fork, rewrite, or modify their code as part of PMC Life. Any integration must happen through clearly defined compatibility boundaries.
- Do not claim SPT 5.0.0 compatibility until the project builds and is tested against the actual 5.0.0 assemblies/runtime.

## 3. Reference project: PBT

PBT is a substantial reference implementation, not just a profile-persistence example. Its current source tree contains 104 files and is split into server and client projects.

Verified source facts from the inspected `main` branch:

- PBT version in its metadata: `2.0.1`.
- Server project target: `net10.0`.
- Client project target: `netstandard2.1`.
- PBT metadata declares SPT compatibility `~4.1.6`.
- PBT metadata declares dependency `com.acidphantasm.progressivebotsystem >=2.5.0 <3.0.0`.
- PBT contains an APBS integration/adapter; it must not be assumed compatible with our target stack.
- The PBT server is built around a singleton `PopulationStore`, SPT dependency injection, Harmony patches, and custom HTTP routes.
- Population data uses versioned JSON models. The inspected `Population` model has schema version 12; career assets and encounter data are stored separately.
- PBT's client plugin observes raid activity and sends reports to its server component.

Important licensing note: PBT's `ModMetadata` declares `MIT`, but no root `LICENSE` file was present in the inspected repository tree. Verify the actual licence and attribution requirements before copying or adapting source files. Until then, treat PBT as an architectural/API reference, not as code cleared for reuse.

## 4. PBT subsystem map

The following systems were identified in the source audit:

| Area | PBT source | Responsibility |
|---|---|---|
| Population core | `PopulationStore.cs`, `Models/Population.cs` | Persistent careers, account identity, population initialization, encounters |
| Persistence | `CareerFiles.cs`, `AtomicFile.cs` | Versioned JSON, per-career assets, atomic writes/checkpoints |
| Identity | `AccountIdentity.cs`, `Nicknames.cs`, `NotableNames.cs` | Stable bot identities and names |
| Simulation | `Simulation.cs`, `Rhythm.cs`, `World.cs` | Online/offline state, daily activity, raid schedule, world simulation |
| Progression | `Progression.cs`, `Development.cs`, `Prestige.cs` | XP, levels, skills, hideout development, prestige |
| Raid history | `RaidObservations.cs`, `Stories.cs` | Raid observations, outcomes, deaths, survival, post-raid stories |
| Social | `Social.cs`, `Squads.cs`, `FriendGifts.cs`, `Favorites.cs` | Friendships, groups, gifts and social state |
| Profile/quests | `PlayerProfiles.cs`, `Quests.cs`, `Showcase.cs` | Career profile presentation, quest progression, showcases |
| Bot generation | `Patches/ServerPatches.cs`, `Apbs/ApbsIntegration.cs` | Persistent career assignment during bot generation; APBS-specific bridge |
| Client telemetry/UI | `PBT.Client/Plugin.cs`, `RaidActivity.cs`, `UI/*` | Raid activity collection, client hooks and UI |
| Web interface | `PBT.Server/Web/*`, `PBT.Server/wwwroot/*` | PBT's own server web surface |

This is a map of the reference source, not a commitment to port every feature.

## 5. Confirmed PBT integration and compatibility risks

1. **SPT API:** the main PBT server hooks for bot generation, profile search/view and achievement statistics still exist in the inspected SPT 5.0 source. See `docs/SPT_5_COMPATIBILITY.md` for exact signatures.
2. **Concrete PBT breaks:** `Store/Quests.cs` uses the removed `Quest.QuestName` property; several PBT files look up PMC bot types using the old `usec`/`bear` keys. SPT 5.0 uses `pmcusec`/`pmcbear`.
3. **APBS coupling:** PBT declares APBS as a mod dependency and contains reflection/Harmony adapters for APBS 2.x. Do not carry it over as a hard dependency.
4. **Client/server split:** PBT has a BepInEx client plugin. SPT 5.0 is IL2CPP/BepInXDX; do not port the old client plugin as-is. First prove what telemetry the server cannot provide.
5. **Persistence safety:** PMC Life needs explicit schema migrations, backup/restore behaviour, and safe handling of interrupted writes before persistent data is released.
6. **License:** confirm the source repository's actual licence before copying code.

## 6. PMC Life architecture

The first implementation is deliberately server-only. The initial vertical slice observes PMC generation and establishes persistent storage. The broader design remains:

- **BotCallsigns integration:** require BotCallsigns 3.x and bridge its USEC/BEAR lists from `BotTable.Types` into SPT 5.0's actual `PmcConfig.PmcNames` pools. BotCallsigns' own code does not write those PMC-specific pools directly.
- **Domain/Core:** PMC identity, career, traits/archetype, statistics, progression and life-cycle state. Keep this layer independent of SPT classes where practical.
- **Population service:** create, index, select, retire and restore persistent PMC careers.
- **SPT 5.0.0 adapter:** connect the domain to the actual bot-generation pipeline, profile creation, raid lifecycle and server DI/router APIs.
- **Raid observation adapter:** collect only the events needed to update persistent careers. Prefer server-authoritative data; add a client bridge only where server APIs cannot provide reliable information.
- **Simulation service:** advance offline/online time, activity schedules, raid outcomes and progression without requiring every PMC to be physically spawned.
- **Persistence service:** versioned storage, migrations, atomic writes, backups and recovery.
- **Optional later systems:** relationships, squads, stories, quests, hideout progression and profile presentation.

Do not lock in exact classes, interfaces, database technology, or patch points until the SPT 5.0.0 API has been inspected.

## 7. Development principles

- Port behaviour selectively; do not blindly copy the 104-file PBT codebase.
- Keep the first build small and testable.
- Separate simulation rules from SPT integration code.
- Prefer stable IDs over names as keys.
- Make event processing idempotent so retries cannot double-count raids, kills, deaths or XP.
- Treat persistence migrations as first-class code.
- Log failures clearly and preserve native SPT behaviour when an optional integration is unavailable.
- Never silently delete or overwrite a user's existing population data.
- Keep Gravity, SAIN and SPTushonka Radar outside PMC Life's codebase.

## 8. Milestones

### M0 — Audit and compatibility
- Finish mapping PBT's core flows and dependencies.
- Inspect SPT 5.0.0 server/client assemblies and supported mod interfaces.
- Confirm source licensing.
- Produce a compatibility matrix and choose the minimal feature set.

### M1 — Minimal persistent PMC
- Create the SPT 5.0.0 project skeleton.
- Implement stable PMC identity and career records.
- Integrate with the verified bot-generation path.
- Persist and restore records safely.
- Prove that the same PMC identity can recur across raids.

### M2 — Raid outcomes and career progression
- Capture reliable raid outcomes.
- Update deaths, survival, kills and activity without double-counting.
- Add tested progression rules and migrations.

### M3 — Life simulation
- Add offline/online schedules, activity states and simulated raids.
- Ensure simulated history remains internally consistent with observed in-game events.

### M4 — Social and extended features
- Evaluate friendships, squads, stories, quests, hideout and other PBT systems.
- Add only features that fit the agreed PMC Life design and SPT 5.0.0 compatibility.

### M5 — Packaging and release
- Build against the target runtime.
- Test fresh install, upgrade, restart, interrupted save and recovery.
- Produce a clean installable release package and user documentation.

## 9. Current status and next action

**Current target version:** PMC Life 0.13.7, SPT 5.0.0, .NET 10 server + optional .NET 10 IL2CPP client observer.

**Implemented in GitHub:**
- Required BotCallsigns 3.x integration and 3552-call-sign roster seeding in the user's confirmed runtime.
- Stable internal CareerId, EFT-facing ProfileId and stable career AccountId for each PMC.
- Separate random encounter AID for every generated spawn; encounter file is persisted before assigning `BotBase.Aid`.
- Appearance capture/restoration and per-encounter equipment/customization snapshots.
- Native SPT profile search/view hooks with latest encounter equipment.
- Population schema v7 with v1-v6 backup migrations, atomic snapshots, exclusive data lock, per-encounter files and startup crash reconciliation.
- Career archetypes, personality traits, biographies, skill progression, milestones and 100-entry observed raid history.
- Deterministic off-screen simulation with first-spawn gating and strict separation from observed stats.
- Every spawned PMC is assigned to one uniquely named persistent same-faction squad of up to four members. When SPT provides `BotBase.Info.GroupId`, PMC Life correlates bots from the same native SPT group into the same persistent squad for that session. Observed outcomes and deterministic off-screen squad operations are tracked separately; ranking score and popularity are calculated from both, without conflating the two data sources.
- Persistent relationship model and idempotent combat/co-raid events.
- Server activity endpoint `/pmclife/activity`, cumulative report validation, encounter/session/runtime-profile checks, durable per-encounter activity snapshots, kill-link relationship updates and batched idempotent final raid outcomes. Despawn alone no longer finalizes an outcome; unknown PMCs become Missing only on the final raid snapshot.
- Deterministic internal career XP rewards when exact native EFT XP is unavailable; observed level progression, five skill tracks, new combat/time/loot milestones and 100-entry raid history.
- Dashboard career summaries expose faction kills, survival rate, K/D, playtime, streaks, player kills, near-extracts and loot value; native EFT profile responses now use the current career XP rather than spawn-time XP.
- Optional SPT 5.0 IL2CPP client observer source in `src/PMC.Life.Client`, using BepInXDX `BasePlugin`, `SPTushonka.Reflection.Patching.ModulePatch`, and `SPTushonka.Common.Http.RequestHandler`. It tracks PMC spawns, active time, deaths, PMC/scav kills and kill links; reports the local player's level for Nemesis progression; extraction status is used only if exposed by the client profile. Exact SPT XP/loot is not yet captured. The client project targets `net10.0` and restores the official SPT 5.0 package set via root `nuget.config`; CI builds and packages the client separately.
- Bundled read-only `wwwroot` dashboard with population search and career detail views, including actual squad member rosters.
- Dashboard browser API uses GET path routes and `responsecompressed: 0`; SPT 5 shuffles every POST/PUT body before routing, so plain browser JSON POST requests are not compatible even with `requestcompressed: 0`.
- Native PMC profile search exposes careers with complete customization ObjectIds. Profile views now construct SPT's typed `GetOtherProfileResponse` directly, include the dogtag field, send a valid customization-stash ObjectId, and log search/view outcomes. Missing required appearance IDs still fall through to SPT rather than being sent to the client.
- Forty-nine automated domain test cases are defined for CI before packaging.

**Server/client build/test status:** PMC Life 0.13.7 server and PMC Life Client 0.3.8 are committed on `main`. GitHub Actions run #51674356084 passed the 0.13.7 Release server build, SPT 5.0 IL2CPP client restore/build, all 49 domain test cases, and separate installable PMC-Life-0.13.7 and PMC-Life-Client-0.3.8 ZIP artifacts. Artifacts expire after 7 days and are available from the [successful workflow run](https://github.com/zverug32-ux/sptushonka-pmclife/actions/runs/51674356084). The Pause-key PMC Network UI is built with Unity Canvas/uGUI and TextMeshPro; the old IMGUI window is removed. Client 0.3.8 adds persistent GroupId-based native squad grouping; Client 0.3.7 added Relationships, Traits & Skills, and Raid History subviews to each operative dossier, and Escape closes the panel unless a search field is focused. The client builds against the SP-Tushonka NuGet feed and does not require the user's local game DLLs to compile.

**Client build status:** the client is compiled in CI against the SP-Tushonka SPT 5.0 NuGet package set and published as a separate ZIP. Local build with `scripts/build-client.ps1` remains available. Its runtime behaviour has not yet been verified in the user's game.

**Current runtime findings (2026-12-24):** the user's server log confirmed the dashboard GET endpoints work, PMC Life initialized with 3,552 persistent careers, and the first raid generated three PMC encounter records. The server received `/client/game/profile/search` and `/client/profile/view`. The client initially logged `Data Processing Error` for `/client/profile/view`. PMC Life 0.10.3 changed the response to SPT's typed profile model, included dogtag and a valid customization-stash ID, and added explicit server-side search/view diagnostics. The user then confirmed in-game that the profile opens with no errors and shared a screenshot showing the BEAR PMC model and equipment rendering correctly. The screenshot shows level 7 and 35,161 XP, while raids, survival, deaths, kills, achievements and favorites are still zero/empty.

**Verified in game:** native profile search/view opens without errors and the PMC character/equipment render. **Build verified, runtime unverified:** the IL2CPP client observer compiles and is packaged by CI, but has not yet been installed/launched in the user's game. Raid activity, extraction outcomes, stats, progression, kill links and persistent squad behaviour still require a joint raid test. The 0.10.4 server-side changes passed CI but have not yet been tested in-game. The uploaded log's Gravity report says one PMC spawned, while PMC Life's generation hook logged three generated PMC profiles; `PrepareAndGenerateBot` is a generation callback, not proof that every generated profile actually spawned. The current identity resolution still uses faction + callsign, so a same-faction duplicate name generated by a third-party mod bypassing SPT's unique-name cache remains ambiguous.

**PMC Network / Nemesis implementation (2026-12-24):** commits `1282577`, `2b9fe23`, `d6035c1`, `f63b32a`, `534f301`, `cae483b`, `ff49757`, `21847ec`, `2f6cca5` and `2bdac8a` add schema v7 per-player world state, opposing-faction Nemesis selection, cooldown-limited persistent rival assignment on generated PMC identities, player-level/faction telemetry, permanent retirement on Nemesis death, squad observed/simulated operation counters, deterministic squad operations, ranking/popularity calculations, and local dashboard views. GitHub Actions run #51659678820 passed all 19 tests and published server/client packages. Black Division is explicitly out of scope. SAIN is not modified; Nemesis currently reuses an ordinary PMC identity and therefore receives normal SAIN behaviour. The local dashboard and Pause-key in-game Canvas interface expose the network data. Live spawn-frequency, in-raid rival behaviour and the new UI still require runtime verification.

**PMC Network / World Activity update (server 0.13.7, client 0.3.8):** PMC Network has Overview, Squads, World Activity, Operatives and a gated Nemesis tab. The World Activity feed is backed by a bounded 500-record history with idempotent event IDs. It includes Simulated / SquadOperation and Simulated / CoRaid events, Observed / RaidOutcome and Observed / NemesisContact events, plus Observed / CombatKill and Observed / CoRaid social events. GET /pmclife/world-events returns the newest records. Simulated and observed sources remain separate.

**Searchable Operatives registry:** the in-game roster has a TMP_InputField search and 10-entry pagination. Search covers nickname, source nickname, career ID, faction, archetype, biography and persistent squad name. The client sends UTF-8 search terms as Base64URL path segments to the existing SPT dashboard route. The server returns the filtered total count and requested page. Search state persists when opening and closing operative dossiers.

**Searchable Squad Network:** server returns up to 1,000 ranked squads. In-game directory supports search by squad name, faction, member nickname and role, seven results per page, previous/next controls and selected-squad dossier. The selected squad dossier shows score, popularity, observed/simulated operations, cohesion, reputation, leader and member roles.

**Searchable World Activity:** the event timeline supports text search across event title, description, squad name, operative nickname, event type and faction. Filters are ALL / OBSERVED / SIMULATED, seven events per page, newest first. The client applies filters locally to the retained event history.

**Relationship status:** each career relationship summary has a derived status. HOSTILE at rivalry >= 60; RIVAL at >= 30; ALLY at affinity >= 45 if no higher rivalry state applies; CONFLICT at rivalry >= 10; KNOWN after any shared raid when no stronger state applies; otherwise NEUTRAL. These labels do not replace affinity/rivalry or observed/simulated raid counters.

**Persistent squad GroupId bridge (server 0.13.0):** after normal SPT group correlation, a generated PMC with an empty or all-zero profile GroupId receives a deterministic 24-hex GroupId derived from the SPT profile session and persistent squad ID. Returning members of the same squad therefore receive the same profile GroupId. A native non-zero SPT GroupId is never overwritten; TeamId, side/faction and equipment are untouched. The generated ID is written back to the encounter record for later telemetry. This does not force additional bots to spawn or choose spawn slots; whether SPT's in-game group controller treats the shared profile GroupId as a native cohesive squad still requires a live raid test.

**Persistent native PMC grouping (client 0.3.8):** PersistentPmcGroupPatch hooks BotSpawner.GetGroupAndSetEnemies. A non-zero profile GroupId is now the primary key, scoped by PMC role and BotZone. Members of one persistent squad can therefore reuse the same native BotsGroup when they appear in separate waves in the same zone. If the profile has no persistent GroupId, the previous ShallBeGroupParams.Pointer key remains as a fallback; bots with neither identity nor group-wave instruction use native SPT grouping. The patch updates TargetMembersCount as members join and clears its map at raid start/world disposal. It does not choose spawn points or force SPT's profile selection; live raid validation is required. SAIN is not modified.

**Strict Nemesis contact gate (server 0.13.1 / client 0.3.2):** same-raid presence alone does not reveal the current rival. The client sets ContactedPlayer when the bot is within 22m of the player in any direction, or within 60m inside the player's 65-degree forward cone. Direct combat also counts. The flag is cumulative for the raid and sent through telemetry. The server unlocks the rival only on ContactedPlayer, KilledByPlayer or KilledPlayer. An unencountered Nemesis that dies off-screen is retired without disclosing its identity. The Nemesis tab stays hidden before the first revealed contact; previously discovered rival history remains available.

The WorldEvents collection and relationship counters are additive to schema v7; existing saves initialize missing collections and new counters to zero. World events retain the newest 500 entries. Tests cover idempotency, retention, deterministic simulated squad operations, relationship progression, deterministic valid profile GroupIds, Nemesis contact gating and relationship status thresholds.

Server version is 0.13.7; client version is 0.3.8. GitHub Actions run #51674356084 passed both builds and all 49 domain test cases. Installable server and client artifacts are published and expire after 7 days. Black Division remains out of scope. SAIN remains unmodified.

**Next implementation priorities:**
1. Install Server 0.13.7 and Client 0.3.8; test the PMC Network overview, squad pages, operative dossier tabs, Pause toggle and Escape close in SPT 5.0.
2. Runtime-test Nemesis first-contact reveal, replacement timestamp reset, off-screen death retirement and archive identity filtering.
3. Verify that observed raid history, skill progression, traits and milestones update correctly after real raids.
4. Runtime-test native PMC wave grouping and persistent GroupId assignment. Do not claim that persistent squads choose their own spawn composition yet.
5. Re-share the Scene1 interface screenshot if an exact visual match is expected; the reference image was not found in the Library or retrieved prior context.
6. Investigate how SPT selects persistent PMC careers for each ShallBeGroup wave, then implement persistent squad-aware spawn composition.
7. Expand social simulation with inter-squad rivalries, loyalty and relationship consequences; role-aware off-screen squad tactics are now implemented.
8. Design and implement the player's own recruitable and commandable squad.

Do not claim a bot was visually seen: contact is currently an approximation based on proximity/forward cone or direct combat, not a confirmed line-of-sight raycast. Do not modify SAIN or introduce Black Division into the current scope.

## 10. Instructions for a future assistant

When continuing this project:

1. Read this file, `docs/PBT_SOURCE_AUDIT.md`, `docs/SPT_5_COMPATIBILITY.md`, `docs/IDENTITY_MODEL.md`, and `docs/BUILD_AND_INSTALL.md` first.
2. Inspect the current GitHub branch and latest commits; do not assume the documented state is still current.
3. Continue in `zverug32-ux/sptushonka-pmclife` on the `main` branch; never use the Radar repository for PMC Life.
4. Use the original PBT repository as a reference only and verify licensing before copying code.
5. Keep confirmed facts, proposals and unresolved questions clearly separated.
6. Update this file after important architectural decisions, completed milestones, API discoveries or blockers.


**PMC Network dossier update (server 0.13.6 / client 0.3.7):** the Operatives dossier now exposes Relationships, Traits & Skills, and Raid History as separate views. The client consumes the existing server detail payload for stable personality traits, five skill tracks, milestone awards and the latest five observed raids. The UI also closes with Escape when a search field is not focused. The sidebar client version is corrected to 0.3.7.

**Nemesis replacement timestamp fix (server 0.13.6):** assigning a new Nemesis resets the current rival's first-contact timestamp and reveal flag. Previous rival history and cumulative encounter counters remain intact. The Nemesis tab remains available after the player's first-ever rival contact so the archive can be revisited, but a newly assigned rival's identity and contact date remain hidden until that specific rival is encountered. One regression test covers timestamp reset.


**Off-screen Nemesis death handling (server 0.13.6):** a Nemesis that dies during a raid is retired even if the player never contacted it. The server records the terminal outcome without setting CurrentNemesisRevealed; the rival's identity remains hidden in PMC Network until an actual proximity/combat contact has been recorded. Unseen survival and Missing outcomes do not retire the rival. A domain regression test covers these cases.


**Nemesis archive identity gate (server 0.13.6):** the Nemesis API now filters archived identities per career. An unseen rival that dies off-screen is retired without its nickname or history leaking into PMC Network, even if the player previously discovered another Nemesis. Previously discovered rival dossiers remain visible. Legacy saves can infer reveal state from their existing contact history. A regression test covers both hidden unseen rivals and visible previously discovered rivals.


**Squad tactics in world simulation (server 0.13.7):** off-screen squad operations now account for the squad leader's teamwork and discipline and the roster's role mix. Support/Scout/Veteran roles improve simulated survival, Assault/Veteran roles improve simulated combat output, and leadership/teamwork/discipline affect operation readiness. These are deterministic probability modifiers; observed raid statistics remain separate and SAIN/in-raid combat are untouched. Four pure-domain regression tests cover role, leadership and neutral fallback behaviour.
