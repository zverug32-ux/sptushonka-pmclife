# PMC Life

A standalone **SPT 5.0.0 server mod** for a persistent, simulated PMC population.

PMC Life is independent from SPTushonka Radar. The Radar is a separate project and must not become a dependency of PMC Life.

## Implemented systems

- **BotCallsigns integration:** reads the dependency's USEC/BEAR JSON sources, respects its default/user-name settings, and merges names into SPT 5.0's PMC-specific pools.
- **Persistent career identity:** every callsign has a stable internal career ID, EFT-facing profile ID and stable account ID.
- **Encounter aliases:** every generated spawn receives a separate random AID alias, persisted to its own file before the alias is published to SPT.
- **Appearance persistence:** first spawn captures head/body/feet/hands/voice; later spawns reapply the stored appearance.
- **Native profile integration:** Harmony hooks extend SPT's profile search and profile view with persistent PMC careers.
- **Local dashboard:** bundled read-only web UI for searching the population and inspecting careers, squads, relationships, milestones and raid history.
- **In-game PMC Network:** a native Unity Canvas/uGUI intelligence interface opened with Pause, with Overview, Squads, World Activity, Operatives and a Personal Nemesis section hidden until the player has an in-raid contact or direct combat with the rival. Contact is registered within 22m in any direction, or within 60m inside the player's forward view cone; kills also count. Merely sharing a raid does not reveal the rival. The Operatives registry supports search and pagination. Each operative dossier exposes separate Relationships, Traits & Skills, and Raid History views, including stable personality traits, five observed skill tracks, career milestones, and the latest five observed raid records. Squad and World Activity directories support search, filters and pagination. Returning PMC can receive a stable profile GroupId derived from their persistent squad when SPT leaves it unset; native group IDs, TeamId, side and gear are preserved. A client-side SPT 5.0 patch uses persistent profile GroupIds to reunite members of the same squad into one native BotsGroup across separate waves in the same zone, with the original wave-key fallback when no persistent ID is available. Escape closes the interface unless a search field is focused.
- **Career model:** observed stats, simulated stats, archetype, deterministic personality traits, generated biography, career XP, level progression, five skill tracks, milestones and the latest 100 observed raid-history entries. Career XP is explicitly separate from native EFT XP.
- **Off-screen world simulation:** deterministic daily activity for previously spawned PMCs and their persistent squads. Simulated counters remain separate from observed in-game counters.
- **Personal Nemesis:** each SPT profile can acquire one persistent rival from the PMC population after level 10. Spawn checks scale with player level and heat; the rival retains its career, is permanently retired on death, and can later be replaced. The feature changes PMC identity selection only and does not modify SAIN.
- **Squads and network ranking:** persistent same-faction groups of up to four members, with every spawned PMC assigned to one uniquely named squad, observed and simulated operations, combat/survival records, reputation, cohesion, popularity and a composite leaderboard. Offline operation outcomes now respond to the squad leader's teamwork/discipline and the mix of Assault, Support, Scout and Veteran roles; this affects world simulation only, not SAIN or in-raid combat AI.
- **Relationships:** idempotent combat/co-raid event processing updates persistent rivalry and affinity.
- **Raid telemetry:** the optional SPT 5.0 IL2CPP/BepInXDX client observer reports cumulative bot activity to the session-bound `/pmclife/activity` endpoint. The client targets .NET 10 and is built separately from the server package. The server validates session, encounter AID and runtime profile ID, durably checkpoints encounter telemetry, records kill relationships and applies batched idempotent outcomes. A despawn alone no longer counts as a final raid result.
- **Persistence:** schema v7, v1-v6 backup migrations, atomic population snapshots, an exclusive data-directory lock, and per-encounter files with 30-day retention.
- **Automated tests:** 49 domain tests cover identity, world simulation, raid outcomes, progression, relationships, Nemesis reveal and replacement behaviour, and squad grouping rules; CI runs them before packaging.

## Current status and limitations

This is a **CI-tested prototype, not yet verified in a live raid**. Squad rankings and Nemesis status are exposed in the local dashboard as a development surface; the in-game PMC Network interface is available from the client plugin with Pause.

The persistent career key is faction + source callsign. SPT's unique-name cache prevents simultaneous duplicates for configured PMC roles within a raid; the cache resets between raids. A reused faction + callsign across raids intentionally resolves to the same career. If another mod bypasses SPT's cache and creates same-faction duplicate names in one raid, they remain ambiguous.

The native profile view is currently a basic profile: identity, appearance, latest encounter equipment and counters are provided, but EFT hideout, native skills, quests and achievements are not yet implemented. Squad membership is stored as world data; it does not yet force SPT to spawn squad members together. The client observer is session-bound but not cryptographically signed; it is intended for local single-player SPT. Exact SPT XP and loot value are not yet reported, and survival is credited only when a successful exit status is exposed by the client profile.

## Required dependency

Install [BotCallsigns, SPT-5.0 branch](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0) before PMC Life. The server metadata enforces GUID `com.harmonyzt.botcallsigns`, version range `>=3.0.0 <4.0.0`.

BotCallsigns edits `BotTable.Types["usec"]` and `BotTable.Types["bear"]`, while SPT 5.0's PMC nickname generator reads `PmcConfig.PmcNames`. PMC Life reads the same faction-specific JSON sources and bridges them into the actual PMC pools.

## Reference implementation

The initial reference for research is [Harmony_Profiles (PBT)](https://github.com/harmonyzt/Harmony_Profiles). It remains a read-only architectural/API reference. No PBT source files have been copied into this repository; verify its licence before any future code reuse.

## Project notes

- [Project context and hand-off instructions](PROJECT_CONTEXT.md)
- [Implemented systems and architecture](docs/IMPLEMENTED_SYSTEMS.md)
- [PBT source audit](docs/PBT_SOURCE_AUDIT.md)
- [SPT 5.0 compatibility audit](docs/SPT_5_COMPATIBILITY.md)
- [Identity and encounter model](docs/IDENTITY_MODEL.md)
- [Build and install instructions](docs/BUILD_AND_INSTALL.md)
- [Raid activity telemetry protocol](docs/TELEMETRY_PROTOCOL.md)
- [Optional client observer build instructions](src/PMC.Life.Client/README.md)
- [Local dashboard guide](docs/DASHBOARD.md)
- [Automated tests](docs/TESTING.md)

## Boundaries

- Target SPT 5.0.0.
- Do not mix this project with SPTushonka Radar.
- Gravity and SAIN remain external mods. Do not fork or modify them.
- Do not copy PBT code until its source licence is verified.
- Never claim in-game compatibility until tested against an actual SPT 5.0 runtime.
