# Build and install PMC Life

## CI build

GitHub Actions workflow: [Build PMC Life](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml).

The workflow:
1. Restores the .NET 10 server project against SPTushonka 5.0.0 packages.
2. Builds `PMC.Life.Server.dll` in Release configuration.
3. Restores and builds the optional SPT 5.0 IL2CPP client against the SP-Tushonka NuGet feed.
4. Runs the 49 domain tests.
5. Publishes separate installable server and client ZIP artifacts.

## Download the latest package

The server package `PMC-Life-0.13.7` and client package `PMC-Life-Client-0.3.8` are published as separate artifacts by the latest successful [GitHub Actions run](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml). Artifacts expire after 7 days.

Artifacts are temporary CI outputs and expire after 7 days. They are CI packages, not GitHub Releases.

## Required dependency and installation

1. Install [BotCallsigns 3.x for SPT 5.0](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0). It is required.
2. Back up the SPT installation and PMC Life's `Data` folder.
3. Extract the `PMC Life` folder into `SPT_Runtime/user/mods/`.
4. Extract `PMC-Life-Client-0.3.8.zip` into the SPT 5.0 game root so `BepInEx/plugins/PMC.Life.Client/PMC.Life.Client.dll` is installed.
5. Start the SPT 5.0.0 server.
6. Check the server log for BotCallsigns imports, the PMC Life initialization line, the number of loaded encounters and squad count.
7. Confirm that the server reports native PMC profile search/view integration installed and the client observer loads.

## Data upgrade

Version 0.13.6 uses population schema v7. Existing schema v1-v6 data is migrated automatically. Before writing the new schema, PMC Life preserves a backup named `population.json.schema-vN.bak` matching the schema version being upgraded.

Do not delete the `Data` folder when upgrading. Per-spawn encounter aliases are stored under `Data/encounters/`.

## What is and is not verified

A successful CI build proves compilation against the SPT 5.0.0 package set, not in-game correctness.

The current prototype includes stable career/profile identities, per-spawn encounter AIDs, saved encounter equipment snapshots, native profile search/view, deterministic off-screen simulation, squad metadata, relationship processing, career skills/milestones/history and a session-bound raid activity endpoint. CI runs 49 domain tests before packaging. The optional client observer submits session-bound cumulative reports; reports are validated against the server-issued encounter AID and runtime profile ID, but are not cryptographically signed. Persistent hideout data and direct persistent-career selection for each group spawn are not implemented; the client groups profiles by persistent GroupId across spawn waves (or falls back to the SPT wave key); the behaviour remains unverified in a live raid and does not yet control SPT's profile selection. Squad rankings and Nemesis status currently appear in the local dashboard; the client includes the native PMC Network interface toggled with Pause, including Operative Relationships, Traits & Skills, and Raid History dossier views. The optional IL2CPP client observer is in `src/PMC.Life.Client`; CI builds it against the SPT 5.0 package feed and publishes a separate client ZIP. You can also build and install it locally using [the client instructions](../src/PMC.Life.Client/README.md) and `scripts/build-client.ps1`. The server ZIP includes the local dashboard's `wwwroot` assets. Live raid verification remains a separate milestone.
