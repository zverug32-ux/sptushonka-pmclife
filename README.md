# PMC Life

A standalone **SPT 5.0.0 server mod** for a persistent, simulated PMC population.

PMC Life is independent from SPTushonka Radar. The Radar is a separate project and must not become a dependency of PMC Life.

## Current implementation

- .NET 10 server project with SPT 5.0.0 NuGet dependencies.
- SPT mod metadata and DI startup.
- Versioned population JSON model.
- Atomic population-file writes and an exclusive data-directory lock.
- Observational Harmony hook on the verified SPT 5.0 PMC generation method. It currently logs the first three generated PMCs; it does not yet change bot identity, equipment or raid behaviour.
- GitHub Actions build workflow.

**Build/runtime status:** the project has not yet been compiled or tested in an SPT 5.0 installation. The local assistant environment does not have the .NET SDK; the GitHub Actions workflow is the next compile check.

## Reference implementation

The initial reference for research is [Harmony_Profiles (PBT)](https://github.com/harmonyzt/Harmony_Profiles). It remains a read-only reference. We are selectively auditing it; no PBT source files have been copied into this repository.

## Project notes

- [Project context and hand-off instructions](PROJECT_CONTEXT.md)
- [PBT source audit](docs/PBT_SOURCE_AUDIT.md)
- [SPT 5.0 compatibility audit](docs/SPT_5_COMPATIBILITY.md)

## Boundaries

- Target SPT 5.0.0.
- Do not mix this project with SPTushonka Radar.
- Gravity and SAIN remain external mods; do not fork or modify them.
- Do not copy PBT code until its source licence is verified.
- Never claim compatibility until CI builds the project and it is tested against an actual SPT 5.0 runtime.
