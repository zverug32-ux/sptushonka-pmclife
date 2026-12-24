# PMC Life Client observer

This optional BepInEx client plugin reports cumulative PMC encounter activity to the PMC Life SPT server mod.

## Build and install (PowerShell)

From the repository root:

```powershell
$env:SPT_GAME_ROOT = "C:\path\to\SPT_Runtime"
.\scripts\build-client.ps1
```

The script compiles against your local SPT 5.0 assemblies and copies the resulting DLL into:

```text
BepInEx/plugins/PMC.Life.Client/PMC.Life.Client.dll
```

The server mod exposes `/pmclife/activity`. Reports are cumulative, session-bound, and validated against the server-issued encounter AID and runtime profile ID.

The client observer currently reports PMC spawns, active time, bot deaths, PMC/scav kills, kill links and successful exit status when the client profile exposes it. It does not yet report reliable loot value or exact native SPT XP. PMC Life derives internal career XP from observed time, kills and outcomes. A bot unregister/despawn alone is not finalized; only a confirmed death, confirmed successful exit, or the final raid snapshot closes its outcome. An unknown outcome at raid end is recorded as Missing, not Survived.

This client project is optional and is not built by GitHub Actions because the CI runner does not have the user's local SPT game assemblies. It must be compiled against the user's SPT 5.0 installation before installation.
