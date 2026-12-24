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

1. **SPT version mismatch:** PBT explicitly targets SPT 4.1.6. Its SPT interfaces, DI registrations, router APIs, controller methods, and Harmony patch signatures must be checked against SPT 5.0.0.
2. **APBS coupling:** PBT declares APBS as a mod dependency and contains reflection/Harmony adapters for APBS 2.x. This is a major integration boundary to isolate or replace; do not carry it over blindly.
3. **Client/server split:** PBT has both a server-side SPT mod and a BepInEx client plugin. Decide which PMC Life features genuinely need client-side telemetry before retaining this split.
4. **Persistence safety:** PBT stores population, career assets, and encounter state in versioned files. PMC Life needs explicit schema migrations, backup/restore behaviour, and safe handling of interrupted writes before persistent data is released.
5. **License:** confirm the source repository's actual licence before copying code.

## 6. Proposed PMC Life architecture

This is the initial design direction and remains subject to the SPT 5.0.0 API audit.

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

**Current status:** repository initialized with project documentation only. No PMC Life source code has been added and no SPT 5.0.0 build has been verified.

**Immediate next action:** finish the PBT source-flow audit, then inspect the actual SPT 5.0.0 API/assemblies and write a file-by-file compatibility plan before implementing M1.

## 10. Instructions for a future assistant

When continuing this project:

1. Read this file and `docs/PBT_SOURCE_AUDIT.md` first.
2. Inspect the current GitHub branch and latest commits; do not assume the documented state is still current.
3. Continue in `zverug32-ux/sptushonka-pmclife`; never use the Radar repository for PMC Life.
4. Use the original PBT repository as a reference only and verify licensing before copying code.
5. Keep confirmed facts, proposals and unresolved questions clearly separated.
6. Update this file after important architectural decisions, completed milestones, API discoveries or blockers.
