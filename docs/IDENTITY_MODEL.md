# PMC Life identity prototype

Status: first implementation in progress; compile and runtime verification pending.

## How identity is currently resolved

The server postfix observes SPT 5.0's `BotGenerator.PrepareAndGenerateBot` after native generation.

For eligible PMC bots (not player scavs):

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

The current key is **faction + source nickname**. If SPT generates two distinct PMCs with the same faction and nickname, they will currently resolve to one career. This needs an encounter-aware reservation/matching strategy before release. It also needs in-game testing to confirm how consistently SPT reuses its source names across raids.

Do not describe this prototype as a fully persistent PMC system yet. It currently preserves a career shell and appearance for repeated matching keys.
