# PMC Life

A standalone **SPT 5.0.0 server mod** for a persistent, simulated PMC population.

PMC Life is independent from SPTushonka Radar. The Radar is a separate project and must not become a dependency of PMC Life.

## Current implementation

- .NET 10 server project using the stable SPTushonka 5.0.0 NuGet packages.
- Required SPT mod dependency: [BotCallsigns 3.x for SPT 5.0](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0), enforced by PMC Life mod metadata.
- Compatibility bridge reads BotCallsigns' faction-specific JSON files and imports USEC/BEAR lists into SPT 5.0's actual PMC name pools, including optional user-defined names and the dependency's default-name setting.
- Startup seeds one persistent career for every unique faction + callsign in the configured PMC pools.
- A generated PMC is resolved to the pre-existing career by faction + source nickname; first observed appearance, level and experience are retained.
- Versioned population JSON with atomic replacement and an exclusive data-directory lock.
- Verified Harmony postfix on SPT 5.0's `BotGenerator.PrepareAndGenerateBot`.
- New roster entries are saved at startup; first-spawn appearance is saved immediately; later changes are checkpointed every 30 seconds and on shutdown.
- GitHub Actions build and ZIP packaging run on every push.

**Important:** this is a compiling prototype, not yet an in-game-verified release. The name roster is the identity backbone: the same faction + callsign across raids deliberately resolves to the same career. SPT's unique-name cache prevents simultaneous duplicates for configured PMC roles within a raid, but it is cleared before a new raid. If another mod bypasses that cache and creates two same-faction bots with the same callsign in one raid, they remain ambiguous. Persistent AIDs, profile views and raid outcome telemetry are not implemented yet.

## Required dependency

Install [BotCallsigns, SPT-5.0 branch](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0) before PMC Life. The server metadata enforces this dependency.

The bridge is necessary because BotCallsigns edits `BotTable.Types["usec"]` and `BotTable.Types["bear"]`, while SPT 5.0's PMC nickname generator reads `PmcConfig.PmcNames`. PMC Life reads the same faction-specific JSON files BotCallsigns loads, then merges those names into the actual PMC pools after the dependency loads.

## Reference implementation

The initial reference for research is [Harmony_Profiles (PBT)](https://github.com/harmonyzt/Harmony_Profiles). It remains a read-only reference. We are selectively auditing it; no PBT source files have been copied into this repository.

## Project notes

- [Project context and hand-off instructions](PROJECT_CONTEXT.md)
- [PBT source audit](docs/PBT_SOURCE_AUDIT.md)
- [SPT 5.0 compatibility audit](docs/SPT_5_COMPATIBILITY.md)
- [Current identity prototype and limitations](docs/IDENTITY_MODEL.md)
- [Build and install instructions](docs/BUILD_AND_INSTALL.md)

## Boundaries

- Target SPT 5.0.0.
- Do not mix this project with SPTushonka Radar.
- Gravity and SAIN remain external mods; do not fork or modify them.
- Do not copy PBT code until its source licence is verified.
- Never claim compatibility until tested against an actual SPT 5.0 runtime.
