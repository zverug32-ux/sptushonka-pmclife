# PMC Life

A standalone **SPT 5.0.0 server mod** for a persistent, simulated PMC population.

PMC Life is independent from SPTushonka Radar. The Radar is a separate project and must not become a dependency of PMC Life.

## Current implementation

- .NET 10 server project using the stable SPTushonka 5.0.0 NuGet packages.
- SPT mod metadata and DI startup.
- Versioned population JSON with atomic replacement and an exclusive data-directory lock.
- Verified Harmony postfix on SPT 5.0's `BotGenerator.PrepareAndGenerateBot`.
- First career prototype: matches PMC by faction + source nickname, preserves appearance IDs (head/body/feet/hands/voice), and retains the highest observed level/experience.
- New careers are saved immediately; in-memory changes are checkpointed every 30 seconds and on shutdown.
- GitHub Actions build passes.

**Important:** this is a compiling prototype, not yet an in-game-verified release. The current matching key can conflate two different PMCs if they share the same faction and nickname. PMC Life does not yet assign persistent AIDs, expose profile views, or record raid outcomes.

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
