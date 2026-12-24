# PMC Life identity prototype

Status: first implementation in progress; compile and runtime verification pending.

## Name generation and dependency

PMC Life requires [BotCallsigns 3.x for SPT 5.0](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0), identified by mod GUID `com.harmonyzt.botcallsigns` and version range `>=3.0.0 <4.0.0`.

BotCallsigns' SPT 5.0 branch edits `BotTable.Types["usec"]` and `BotTable.Types["bear"]`. SPT 5.0's PMC nickname generator reads a separate source: `PmcConfig.PmcNames`. Therefore PMC Life includes a compatibility bridge that copies the post-BotCallsigns lists into the actual USEC/BEAR PMC name pools.

Load order is explicit:
- BotCallsigns name loader: `PostLoad + 1`.
- PMC Life name bridge: `PostLoad + 50`.
- PMC Life population startup: `PostLoad + 100`.

The bridge deduplicates names case-insensitively and retains SPT's original lists if the dependency does not provide a usable list. The dependency itself is mandatory in mod metadata, so SPT should refuse to load PMC Life if BotCallsigns is missing or outside the declared version range.

SPT 5.0's `BotNameService` also has a unique-name cache for the PMC roles configured in `botRolesThatMustHaveUniqueName`. The expanded pool and SPT's uniqueness handling reduce collisions, but names are not guaranteed permanent identifiers.

## Current identity resolution

The server postfix observes SPT 5.0's `BotGenerator.PrepareAndGenerateBot` after native generation.

For eligible PMC bots:
1. Read the generated faction (`Usec` or `Bear`) and source nickname.
2. Build a normalized source key: `side:nickname`.
3. If the key exists in the persistent `SourceIndex`, load the associated career.
4. Update its last-seen timestamp and retain the highest observed level/experience.
5. Reapply the career's stored head, body, feet, hands and voice customization IDs.
6. If the key is new, create a career record and store the generated appearance.

Population state is stored in `Data/population.json`. Saves use a serialized snapshot, a temporary file followed by replacement, and an exclusive lock file to prevent two server processes from writing the same data directory.

## Deliberate boundaries

- Native SPT generation remains responsible for bot templates, equipment and runtime profile IDs.
- PMC Life does not currently alter `BotBase.Aid`.
- No profile-view endpoint or stable account-ID aliasing is implemented yet.
- No raid outcome, kill, death or survival events are recorded yet.
- No APBS, Gravity, SAIN, Radar or client-plugin dependency is introduced.

## Known prototype limitation

The current key is **faction + source nickname**. BotCallsigns plus SPT's unique-name cache reduce the likelihood of same-faction duplicates, but they do not prove that the same name always represents the same PMC across separate raids or that collisions can never occur. A robust encounter-aware matching strategy is still required before release.

Do not describe this prototype as a fully persistent PMC system yet. It currently preserves a career shell and appearance for repeated matching keys.
