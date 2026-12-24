# Implemented systems — PMC Life 0.8.0

## Runtime flow

```text
SPT startup
  ├─ BotCallsigns loads its name pools
  └─ PMC Life PostLoad + 100
       ├─ acquire Data/population.lock
       ├─ migrate Data/population.json to schema v6 (backup first)
       ├─ load Data/encounters/*.json
       ├─ reserve player/career/encounter AIDs
       ├─ repair stable career identity records
       ├─ seed missing careers from USEC/BEAR PMC name pools
       ├─ repair squad references
       ├─ advance deterministic off-screen simulation
       ├─ install bot generation postfix
       └─ install native profile search/view hooks

PMC generation
  ├─ resolve career by faction + source callsign
  ├─ capture or restore appearance
  ├─ allocate encounter AID
  ├─ persist encounter file
  └─ assign encounter AID to BotBase.Aid

Native profile search/view
  ├─ stable career AccountId → persistent career profile
  └─ encounter AID → session-scoped encounter profile
```

## Identity layers

| Layer | Lifetime | Purpose |
|---|---|---|
| CareerId | Permanent | Internal PMC career key |
| ProfileId | Permanent | EFT-facing MongoId for profile search/view |
| Career AccountId | Permanent | Stable AID returned in profile search |
| Encounter AID | One generated spawn, retained 30 days | Runtime profile alias assigned to BotBase.Aid |
| RuntimeProfileId | One generated spawn | Validates that an event/report refers to the same generated bot |
| SessionId | Player session | Restricts encounter alias profile access |

The source identity key remains normalized faction + callsign. This is reliable only while SPT's within-raid unique-name handling prevents same-faction duplicates.

## Data storage

- `Data/population.json`: careers, source index, event ledger, relationships, squads and simulation clock.
- `Data/population.json.schema-v1.bak` / `.schema-v2.bak`: pre-migration backups for schema v1/v2/v3/v4/v5.
- `Data/population.lock`: exclusive writer lock.
- `Data/encounters/{AID}.json`: one record per generated spawn, including equipment/customization snapshots, pruned after 30 days.

Population writes use serialized snapshots and atomic replacement. Encounter writes are per-file and durable before publishing the AID to SPT. Startup reconciliation repairs a career if the process stops after writing an encounter but before the population snapshot.

## Domain systems

### Career
Observed progression and statistics are separate from synthetic simulation counters. Archetype, biography and personality traits are generated deterministically and do not reroll on server restart. Career progression also stores skill progress, one-time milestones and the latest 100 observed raid-history entries.

### World simulation
The daily simulator processes only PMCs that have spawned at least once, and never simulates days before a PMC's first observed spawn. It uses deterministic per-career/per-day rolls, has a bounded 30-day catch-up window, and records synthetic raids/survival/deaths/kills/XP separately.

### Squads
Spawned PMCs have a stable chance to join a same-faction squad. Squads have up to four members, leader/role assignments, cohesion and persistent identity. This currently does not affect SPT's actual group-spawn decisions.

### Relationships
Relationships use a canonical sorted career pair. Co-raid events increase affinity; combat events increase rivalry and directional kill counts. The event ledger uses event IDs as idempotency keys.

### Raid outcomes
`RaidOutcomeService` validates event, raid, session, encounter AID and runtime profile identity; it applies one outcome per encounter and updates observed career counters. It is not connected to a trusted telemetry source yet.

### Native profile integration
Profile search returns persistent career AccountIds. Profile view accepts either a stable career AccountId or a session-scoped encounter AID. It includes the latest saved generated equipment snapshot; hideout, skills, quests and achievements remain future work.

## Automated domain tests\n\nThe CI workflow runs seven tests before packaging: case-insensitive identity keys, Unicode normalization, deterministic simulation, first-spawn gating, separation of synthetic and observed stats, retired/unspawned filtering, and the 30-day catch-up cap.\n\n## Optional client observer\n\nThe client source is in `src/PMC.Life.Client`. It targets netstandard2.1 and references the local SPT 5.0 BepInEx/game assemblies. Use `scripts/build-client.ps1` to build and install it locally. GitHub Actions cannot compile this project without a local SPT installation, so only the server assembly and domain tests are CI-verified.\n\n## Optional client observer

The client source is in `src/PMC.Life.Client`. It targets netstandard2.1 and references the local SPT 5.0 BepInEx/game assemblies. Use `scripts/build-client.ps1` to build and install it locally. GitHub Actions cannot compile this project without a local SPT installation, so only the server assembly and domain tests are CI-verified.

## Deliberate non-goals for this version

- No dependency on SPTushonka Radar.
- No modification/fork of Gravity or SAIN.
- No hard APBS dependency.
- No PBT code copied into this repository.
- No claim of live raid correctness until tested in the actual SPT 5.0.0 runtime.
