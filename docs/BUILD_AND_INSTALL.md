# Build and install PMC Life

## CI build

GitHub Actions workflow: [Build PMC Life](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml).

The workflow:
1. Restores the .NET 10 project against the stable SPTushonka 5.0.0 NuGet packages.
2. Builds `PMC.Life.Server.dll` in Release configuration.
3. Packages the DLL and dependency/install instructions into a ZIP artifact.

## Download the latest package

Open the [Actions workflow runs](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml), select a successful run, and download the `PMC-Life-0.1.3` artifact.

Artifacts are temporary CI outputs and expire after 7 days. They are not GitHub Releases. Version 0.1.3 passed CI in [run #40](https://github.com/zverug32-ux/sptushonka-pmclife/actions/runs/51629855863).

## Required dependency and installation

1. Install [BotCallsigns 3.x for SPT 5.0](https://github.com/harmonyzt/BotCallsigns/tree/SPT-5.0). It is a required dependency.
2. Back up the SPT installation and profile data.
3. Extract the `PMC Life` folder into `SPT_Runtime/user/mods/`.
4. Start the SPT 5.0.0 server.
5. Check the server log for the BotCallsigns name import messages and `[PMC Life]` initialization.
6. Enter a raid and inspect the server log for the first generated PMC observations.

PMC Life requires BotCallsigns GUID `com.harmonyzt.botcallsigns` version `>=3.0.0 <4.0.0`. It imports the dependency's lists into SPT's PMC pools, then seeds one persistent career for every unique faction + callsign.

## Prototype warning

A successful CI build proves compilation against the SPT 5.0.0 package set; it does not prove runtime compatibility in every SPT installation.

SPT's unique-name cache prevents same-name PMC spawns within a raid for its configured PMC roles. The cache is reset for a new raid; PMC Life deliberately maps a reused faction + callsign to the same career. Same-raid duplicate names caused by another mod bypassing SPT's cache remain ambiguous. Back up data before testing and do not treat this build as a production release.
