# PMC Life Client observer

This optional BepInEx client plugin reports cumulative PMC encounter activity to the PMC Life SPT server mod.

## Build locally

The client plugin must compile against the assemblies from your own SPT 5.0 installation. From the repository root, run PowerShell:

```powershell
dotnet build src/PMC.Life.Client/PMC.Life.Client.csproj -c Release /p:GameRoot="C:\path\to\SPT"
```

The `GameRoot` directory must contain `BepInEx` and `EscapeFromTarkov_Data`.

## Install

Copy `src/PMC.Life.Client/bin/Release/netstandard2.1/PMC.Life.Client.dll` into:

```text
BepInEx/plugins/PMC.Life.Client/PMC.Life.Client.dll
```

The server mod exposes `/pmclife/activity`. Reports are cumulative, session-bound, and validated against the server-issued encounter AID and runtime profile ID.

The client observer currently reports spawns, active time, bot deaths, PMC/scav kills, kill links and successful exit status when the client profile exposes it. It does not yet report reliable loot value or exact SPT XP. A bot that ends without a confirmed extraction is recorded as Missing, not Survived.

This client project is optional and is not built by GitHub Actions because the CI runner does not have the user's local SPT game assemblies. It must be compiled against the user's SPT 5.0 installation before installation.
