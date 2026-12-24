# SPT 5.0 compatibility audit

Audit date: 2026-12-24.

## Authoritative references inspected

- Official C# server source: [SP-Tushonka/server-csharp](https://github.com/SP-Tushonka/server-csharp), branch `5.0x-dev`.
- Inspected source tree commit: `744a972ef48cdf9358a1ec87fee3b448f348e8f9`.
- Official SPT 5.0 modding guide: https://wiki.sp-tushonka.com/en/modding/SPT_50_Modding
- Official server-mod porting guide: https://wiki.sp-tushonka.com/en/modding/SPT_50_Modding/Porting_Server_Mods_41_to_50
- Official NuGet package guide: https://wiki.sp-tushonka.com/en/modding/NuGet_Packages

The official 5.0 C# server source confirms .NET 10 and the current SPTushonka package family. The SPT source's own `Build.props` currently targets `net10.0`. The current stable NuGet packages `SPTushonka.Common`, `SPTushonka.DI`, `SPTushonka.Server.Core`, and `SPTushonka.Reflection` are published as version `5.0.0`.

## Confirmed PBT hooks still present in SPT 5.0

The following signatures were checked against the actual SPT 5.0 server source, not inferred from old PBT code.

| PBT integration point | SPT 5.0 source signature | Result |
|---|---|---|
| Bot generation | `BotGenerator.PrepareAndGenerateBot(MongoId, BotGenerationDetails) : BotBase` | Present; PBT's main generation postfix can be ported with a verified target |
| Profile search | `ProfileController.SearchProfiles(SearchProfilesRequestData, MongoId) : List<SearchFriendResponse>` | Present |
| Profile view | `ProfileController.GetOtherProfile(MongoId, GetOtherProfileRequest) : GetOtherProfileResponse` | Present |
| Achievement statistics | `AchievementController.GetAchievementStatics(MongoId) : CompletedAchievementsResponse` | Present |

This is a good starting point: the central PBT server hooks were not all removed in SPT 5.0. They still need a compile/runtime test against the exact SPT package build before being considered production-ready.

## Confirmed porting changes that affect PBT

| Area | SPT 4.1 -> 5.0 change | PBT impact / action |
|---|---|---|
| Target and packages | Keep `net10.0`; use SPTushonka 5.0 packages | Replace old direct DLL references with pinned NuGet package references |
| Metadata | SPT version range must be `~5.0.0` | Update PBT metadata |
| PMC role keys | `usec` and `bear` bot type keys are replaced by `pmcusec` and `pmcbear`; use `Roles.PmcUsec` / `Roles.PmcBear` | PBT looks up `bots.Types[side.ToLowerInvariant()]` in `PopulationStore.cs` and `CareerGear.cs`; this must be changed to an explicit side-to-role mapping |
| Quest model | `QuestName` and `KeyQuest` properties removed | PBT `Store/Quests.cs` reads `quest.QuestName`; this is a confirmed compile break and needs localization-based fallback |
| Nullability | 237 properties no longer nullable, including properties in item, slot, trader, hideout production, location and spawnpoint models | Review old `.Value`, `.HasValue`, `??` and `GetValueOrDefault()` uses against the new property declarations |
| Item names | 550 `ItemTpl` names changed; IDs generally remain stable | Search PBT for old generated constants before porting item-specific logic |
| Item categories | 777 items have a new parent category | Replace direct parent equality checks with `ItemHelper.IsOfBaseclass` where category inheritance matters |
| Quest availability helpers | Several methods moved from `QuestHelper` to `QuestAvailabilityHelper` / `QuestMessageHelper` | Update any affected references if retained |
| Chat handler | `IChatMessageHandler.Process` now returns `ValueTask` | Any implementation must use the new async-compatible signature |
| Client runtime | Client moved from Mono/BepInEx 5 to IL2CPP/BepInXDX on .NET 10 | Do not port PBT's old client plugin as-is; first decide whether client telemetry is necessary |

## PBT server hook check

PBT's `Patches/ServerPatches.cs` resolves four methods by reflection. All four were found in SPT 5.0 source with the same method names, parameters and return types. This does **not** prove that every field used by the postfixes is unchanged, but it confirms the entry points remain available.

## Architectural decision for PMC Life

**Start server-only.** The first vertical slice should be:

1. Load a versioned population store.
2. Observe the SPT 5.0 PMC bot-generation method.
3. Create or select a persistent career for an eligible generated PMC.
4. Assign a stable identity while keeping each raid's runtime bot profile/inventory IDs valid.
5. Persist encounter-to-career mapping and prove the same career can recur across raids.

Do not port APBS integration as a hard dependency. PBT's metadata declares APBS 2.x and its source contains APBS-specific reflection/Harmony adapters. Keep any future gear integration behind an optional adapter.

Do not port the PBT client plugin until a server-only test demonstrates which raid facts cannot be collected authoritatively on the server.

## Build baseline

The first PMC Life server project uses:

- Target framework: `net10.0`
- `SPTushonka.Common 5.0.0`
- `SPTushonka.DI 5.0.0`
- `SPTushonka.Server.Core 5.0.0`
- `SPTushonka.Reflection 5.0.0` (for Harmony patching)

No SPT game DLLs or client interop assemblies are committed to this repository.
