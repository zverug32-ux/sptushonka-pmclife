# PMC Life identity prototype

Status: persistent callsign roster implemented; version 0.1.2 Release build and ZIP packaging passed in GitHub Actions run #40. Version 0.1.3 fixes BotCallsigns import using the dependency's actual JSON files; CI and in-game verification pending.

## Name source and dependency

PMC Life requires [BotCallsigns 3.x for SPT 5.0](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0), identified by mod GUID `com.harmonyzt.botcallsigns` and version range `>=3.0.0 <4.0.0`.

BotCallsigns' SPT 5.0 branch loads `nameData/usec_new.json` and `nameData/bear_new.json`, plus optional `nameData/userDefinedNames.json` according to `config.json`. SPT 5.0's PMC nickname generator reads a separate source: `PmcConfig.PmcNames`. PMC Life reads those same source files and merges the resulting faction-specific lists into the actual USEC/BEAR PMC name pools. When `IncludeDefaultNames` is enabled, the existing SPT PMC names are retained; when disabled, the imported BotCallsigns and enabled user-defined names replace them.

Load order:
- BotCallsigns name loader: `PostLoad + 1`.
- PMC Life name bridge: `PostLoad + 50`.
- PMC Life population startup: `PostLoad + 100`.

The bridge trims and deduplicates names case-insensitively. If a source file is missing or empty, it retains SPT's original pool and logs a warning. It locates the dependency folder relative to PMC Life's own mod folder.

## Persistent roster seeding

At startup, after loading population data and rebuilding its index, `PopulationService.SeedFromNamePools()` walks the configured `PmcConfig.PmcNames` lists:

1. Normalize the faction to `Usec` or `Bear`.
2. Deduplicate callsigns within that faction.
3. For each callsign without an existing career, create a persistent `PmcCareer` and add it to `SourceIndex` under `side:nickname`.
4. Save the expanded roster before installing the bot-generation hook.

This creates a persistent roster entry for every configured PMC callsign, not only characters that have already spawned. A name from the pool therefore has a career ready before its first encounter.

## Generation and identity resolution

The server postfix observes SPT 5.0's `BotGenerator.PrepareAndGenerateBot` after native generation.

For each eligible PMC:
1. Read the generated faction and source nickname.
2. Resolve `side:nickname` in the persistent source index.
3. Update last-seen time, level and experience.
4. On first spawn, capture head/body/feet/hands/voice appearance IDs and save the record immediately.
5. On later spawns, reapply the stored appearance and keep the highest observed level/experience.
6. If a third-party mod introduces a new callsign after startup, create a career lazily and index it.

SPT 5.0's default `botRolesThatMustHaveUniqueName` includes `pmcusec` and `pmcbear`. Its `BotNameService` cache prevents duplicate names within a raid, and SPT clears that cache before generating bots for a new raid. PMC Life intentionally treats the same faction + callsign appearing in later raids as the same persistent character.

## Persistence

Population state is stored in `Data/population.json`. Saves use a serialized snapshot, a temporary file followed by replacement, and an exclusive lock file to prevent two server processes from writing the same data directory.

## Current limitations

- Faction + callsign is the identity key. If another mod bypasses SPT's unique-name cache and generates two bots with the same faction and callsign in the same raid, they cannot yet be distinguished.
- PMC Life does not currently assign persistent `Aid` values or maintain encounter-specific account aliases.
- No profile-view endpoint or raid outcome, kill, death or survival events are implemented yet.
- Runtime behaviour has not yet been verified in an actual SPT 5.0.0 installation.

Do not describe this prototype as a complete persistent PMC simulation yet.
