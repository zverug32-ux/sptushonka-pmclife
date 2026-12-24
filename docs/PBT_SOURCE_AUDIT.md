# PBT source audit

Audit date: 2026-12-24  
Reference: [harmonyzt/Harmony_Profiles](https://github.com/harmonyzt/Harmony_Profiles), branch `main`.

## Scope and confidence

This is a first-pass structural audit based on the repository tree and selected source files fetched from GitHub. It is not a full line-by-line code review and does not establish runtime compatibility with SPT 5.0.0.

## Repository shape

- 104 tracked files in the inspected tree.
- `src/PBT.Server`: server-side SPT mod, target framework `net10.0`.
- `src/PBT.Client`: BepInEx client plugin, target framework `netstandard2.1`.
- Server includes `Apbs`, `Models`, `Patches`, `Store`, `Util`, `Web`, `wwwroot`.
- Client includes `Cheaters` and `UI`.

## Verified metadata and dependencies

From `Directory.Build.props`, `PBT.Server.csproj`, `PBT.Client.csproj`, and `ModMetadata.cs`:

- PBT version: `2.0.1`.
- Server target: `net10.0`.
- Client target: `netstandard2.1`.
- Declared SPT range: `~4.1.6`.
- Declared mod dependency: `com.acidphantasm.progressivebotsystem >=2.5.0 <3.0.0`.
- Server uses SPT server assemblies and Harmony.
- Client uses BepInEx, Harmony, SPT common, EFT/Unity assemblies and BigBrain-related references.

## Main server lifecycle

The inspected `PopulationStore.OnLoadAsync` performs, in broad order:

1. Creates the mod data directory and acquires an exclusive population lock.
2. Loads `population.json` and config; validates stored population.
3. Indexes career files and reserves account IDs to avoid collisions with real player accounts.
4. Loads personalities and simulation features; initializes identities and names.
5. Loads encounters, restores equipment and validates templates.
6. Repairs/updates career state, simulates elapsed time, develops careers, applies prestige and updates quests.
7. Initializes the simulated world.
8. Installs Harmony patches and the APBS bridge; attempts social integration.
9. Saves state and starts periodic checkpoints.

On initialization failure, PBT disables itself, unpatches integrations and logs that native behaviour is retained.

## Subsystem map

| Subsystem | Main source files | What the source indicates |
|---|---|---|
| Population lifecycle | `Store/PopulationStore.cs`, `Models/Population.cs` | Persistent careers, account allocation, startup, encounters, generation selection |
| Persistence | `Store/CareerFiles.cs`, `Util/AtomicFile.cs` | Versioned population/career assets, atomic writes, checkpoints |
| Identity | `Store/AccountIdentity.cs`, `Store/Nicknames.cs`, `Store/NotableNames.cs` | Stable identity and naming |
| Simulation | `Store/Simulation.cs`, `Store/Rhythm.cs`, `Store/World.cs`, `Store/Squads.cs` | Offline/online progression, schedules, world activity, group raids |
| Progression | `Store/Progression.cs`, `Store/Development.cs`, `Store/Prestige.cs` | XP, level, skills, stash/hideout development, prestige |
| Raid observations | `Store/RaidObservations.cs`, `Models/RaidObservation.cs`, `Stories.cs` | Client/server raid reports, outcomes, deaths and post-raid events |
| Social | `Store/Social.cs`, `Store/FriendGifts.cs`, `Store/Favorites.cs`, `Store/Squads.cs` | Friend requests, friendships, gifts, favourites and squads |
| Profile and quests | `Store/PlayerProfiles.cs`, `Store/Quests.cs`, `Store/Showcase.cs` | Career profile view, quest state, showcases |
| Bot generation | `Patches/ServerPatches.cs`, `Apbs/ApbsIntegration.cs`, `Apbs/ApbsGenerationContext.cs` | Hooks into bot generation and bridges APBS-specific generation behaviour |
| Client telemetry | `PBT.Client/Plugin.cs`, `PBT.Client/RaidActivity.cs` | Client hooks and raid activity upload |
| Client UI | `PBT.Client/UI/*` | Hideout/profile/map/matching UI helpers |
| Server web surface | `PbtRouter.cs`, `Web/*`, `wwwroot/*` | Custom endpoints and web assets |

## Important model observations

- `Population.SchemaVersion` is 12 in the inspected source.
- Population tracks careers, friendships, raid observations, pending stories, applied story outcomes and other session-level state.
- A `Career` includes stable identity, side/archetype, activity and raid totals, XP, prestige, life state, wealth, hideout progress, quests and achievements.
- Heavy career assets (equipment, showcase items, stash) are split into per-career files and loaded through a bounded cache.
- `RaidObservation` records account/runtime profile identity, raid ID, active seconds, death/finish flags, kill counts, player kill/death indicators, extract proximity and loot value.

## Integration risks

1. **SPT API:** PBT targets SPT 4.1.6. Verify all DI annotations, router contracts, service types, Harmony targets and method signatures against actual SPT 5.0.0 assemblies.
2. **APBS:** PBT explicitly declares APBS and uses reflection/Harmony integration with APBS 2.x. This must be isolated behind an adapter or replaced; do not make it an implicit PMC Life requirement.
3. **Client plugin:** Do not carry the client project forward automatically. First determine which required events cannot be captured server-side.
4. **Persistence:** Design explicit schema migrations, backups, recovery, idempotent event handling and interrupted-write tests.
5. **Licensing:** PBT metadata says MIT, but the inspected root tree did not show a root `LICENSE` file. Verify the actual licence and attribution obligations before copying or adapting code.

## Recommended porting order

1. Inspect SPT 5.0.0 server APIs and actual installed assemblies.
2. Confirm licensing and dependency boundaries.
3. Implement a minimal server-only persistent career model and safe storage.
4. Integrate with the verified SPT 5.0.0 bot-generation path.
5. Prove stable PMC identity across multiple raids.
6. Add authoritative raid outcome capture.
7. Add simulation/progression.
8. Evaluate social systems, squads, stories, quests and optional UI.

## Not yet verified

- Full behaviour and correctness of every PBT subsystem.
- Whether PBT builds cleanly in its own declared environment.
- Whether any PBT component is compatible with SPT 5.0.0.
- The exact SPT 5.0.0 API changes or required Harmony patch replacements.
- Whether PBT source can legally be copied into PMC Life.
