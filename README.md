# PMC Life

A standalone SPT 5.0.0 mod project focused on a persistent, simulated PMC population.

PMC Life is independent from SPTushonka Radar. The Radar is a separate project and must not become a dependency of PMC Life.

## Project status

**Phase:** source audit and SPT 5.0.0 compatibility planning.  
**Implementation:** not started. No PBT source files have been copied into this repository yet.

## Reference implementation

The initial reference for research is [Harmony_Profiles (PBT)](https://github.com/harmonyzt/Harmony_Profiles). We are auditing it to identify reusable systems and the work required to port them. The original repository must remain untouched.

See:
- [Project context](PROJECT_CONTEXT.md)
- [PBT source audit](docs/PBT_SOURCE_AUDIT.md)

## Guiding boundaries

- Target SPT 5.0.0; do not assume PBT's SPT 4.1.6 APIs are compatible.
- Keep PMC Life independent from SPTushonka Radar.
- Treat Gravity and SAIN as external mods: do not fork, rewrite, or modify them as part of PMC Life.
- Preserve player and PMC data safely; migrations and backups are required before changing persistence formats.
- Verify source licensing and all dependency/API requirements before copying or adapting code.
