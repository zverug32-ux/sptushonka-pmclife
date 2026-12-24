# Build and install PMC Life

## CI build

GitHub Actions workflow: [Build PMC Life](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml).

The workflow:
1. Restores the .NET 10 project against the stable SPTushonka 5.0.0 NuGet packages.
2. Builds `PMC.Life.Server.dll` in Release configuration.
3. Packages the DLL and a short installation note into a ZIP artifact.

## Download the latest package

Open the [Actions workflow runs](https://github.com/zverug32-ux/sptushonka-pmclife/actions/workflows/build.yml), select a successful run, and download the `PMC-Life-0.1.0` artifact.

Artifacts are temporary CI outputs and expire after 7 days. They are not GitHub Releases.

## Installation

1. Back up the SPT installation and profile data.
2. Extract the `PMC Life` folder into `SPT_Runtime/user/mods/`.
3. Start the SPT 5.0.0 server.
4. Check the server log for `[PMC Life] Initialized`.
5. Enter a raid and inspect the server log for the first generated PMC observations.

## Prototype warning

The current package is a server-side prototype. A successful CI build proves compilation against the SPT 5.0.0 package set; it does not prove runtime compatibility in every SPT installation.

The current identity key is faction + source nickname. Duplicate same-faction names can currently resolve to one career. Back up data before testing and do not treat this build as a production release.
