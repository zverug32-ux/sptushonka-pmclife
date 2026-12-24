# PMC Life — project context

Last updated: 2026-12-24

This file is the hand-off note for future work in this repository. Read it before making code or architecture changes. Update it whenever a meaningful decision, implementation, or blocker changes.

## 1. Goal

Build **PMC Life**, a standalone mod targeting **SPT 5.0.0**, centred on a persistent simulated population of PMC characters.

A PMC should have a stable identity and a continuing career rather than being an anonymous, disposable bot on every encounter. The intended direction includes persistent profiles, raid history, progression, life-cycle simulation, and eventually social relationships and squads.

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

**Implemented in GitHub:**
- `src/PMC.Life.Server/` .NET 10 server project pinned to stable SPTushonka packages `5.0.0`.
- SPT `IModMetadata` and DI startup class.
- Version-1 population/career models and a persistent source index.
- JSON population repository with an exclusive lock file, synchronized snapshots and atomic replacement.
- Verified Harmony postfix on `BotGenerator.PrepareAndGenerateBot(MongoId, BotGenerationDetails)`.
- First identity prototype: resolves by faction + source nickname, captures/reapplies head/body/feet/hands/voice IDs, and retains the highest observed level/experience.
- New careers are saved immediately; a 30-second checkpoint and shutdown save persist later changes.
- PMC Life metadata now requires BotCallsigns GUID `com.harmonyzt.botcallsigns` in version range `>=3.0.0 <4.0.0`.
- `Integrations/BotCallsignsIntegration.cs` runs at `PostLoad + 50`, after BotCallsigns (`PostLoad + 1`) and before population startup (`PostLoad + 100`). Version 0.1.2 attempted to read the modified `BotTable` through DI, but the live log showed that this did not expose the dependency's lists to PMC Life. Version 0.1.3 instead reads the exact `nameData/usec_new.json`, `nameData/bear_new.json`, optional `userDefinedNames.json`, and `config.json` files that BotCallsigns itself uses, then merges those names into SPT 5.0's `PmcConfig.PmcNames` pools. It respects `IncludeDefaultNames` and `EnableUserDefinedNames`.
- SPT 5.0's default `botRolesThatMustHaveUniqueName` includes `pmcusec` and `pmcbear`. `BotNameService` prevents duplicate names within a raid, but `LocationLifecycleService` clears that cache before a new raid; a callsign can therefore recur across raids.
- `PopulationService.SeedFromNamePools()` now creates a persistent career for every unique faction + callsign in `PmcConfig.PmcNames` before installing the generation hook. The roster is saved at startup. First spawn captures appearance and is saved immediately; later spawns restore appearance and update progress.
- `PmcCareer.HasSpawned` distinguishes roster entries that have never appeared in a raid.
- Project version bumped to `0.1.2`; GitHub Actions run #40 passed, including Release build and ZIP packaging. Artifact `PMC-Life-0.1.2` is available until 2026-12-31: [run #40](https://github.com/zverug32-ux/sptushonka-pmclife/actions/runs/51629855863).
- `docs/SPT_5_COMPATIBILITY.md`, `docs/IDENTITY_MODEL.md`, and `docs/BUILD_AND_INSTALL.md` document verified APIs, dependency integration, prototype limitations, and installation.

**Not yet verified:** the DLL has not been installed or tested in an actual SPT 5.0.0 game/server. The current identity key intentionally treats a reused faction + callsign across separate raids as the same PMC. Same-raid duplicate names caused by another mod bypassing SPT's unique-name cache remain ambiguous. Persistent AIDs/profile-view mapping and raid outcome telemetry are not implemented.

**Immediate next action:** verify the 0.1.3 CI build, install BotCallsigns SPT-5.0 plus PMC Life 0.1.3, and confirm logs show both faction imports with a pool count above the old SPT-only baseline. Then implement stable encounter/account aliases and raid outcome telemetry.

## 10. Instructions for a future assistant

When continuing this project:

1. Read this file, `docs/PBT_SOURCE_AUDIT.md`, `docs/SPT_5_COMPATIBILITY.md`, `docs/IDENTITY_MODEL.md`, and `docs/BUILD_AND_INSTALL.md` first.
2. Inspect the current GitHub branch and latest commits; do not assume the documented state is still current.
3. Continue in `zverug32-ux/sptushonka-pmclife`; never use the Radar repository for PMC Life.
4. Use the original PBT repository as a reference only and verify licensing before copying code.
5. Keep confirmed facts, proposals and unresolved questions clearly separated.
6. Update this file after important architectural decisions, completed milestones, API discoveries or blockers.
