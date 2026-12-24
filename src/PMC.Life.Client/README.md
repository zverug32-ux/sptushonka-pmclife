# PMC Life Client observer

This is the optional SPT 5.0 IL2CPP/BepInXDX client plugin. It reports cumulative PMC encounter activity to the PMC Life SPT server mod.

## Build and install (PowerShell)

Requirements:
- SPT 5.0.0 / BepInXDX installation.
- .NET 10 SDK.
- Internet access for the SP-Tushonka NuGet feed.

From the repository root:

\`\`\`powershell
$env:SPT_GAME_ROOT = "C:\path\to\SPT_Runtime"
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
.\scripts\build-client.ps1
\`\`\`

The root \`nuget.config\` restores the SPT 5.0 packages and the script copies the resulting DLL and PDB into:

\`\`\`text
BepInEx/plugins/PMC.Life.Client/PMC.Life.Client.dll
\`\`\`

The client project targets \`net10.0\` and uses the SPT 5.0 packages:
- \`BepInEx.Unity.IL2CPP\`
- \`EscapeFromTushonka.GameLibs\`
- \`SPTushonka.Modules\`

It uses SPT's \`ModulePatch\` API and \`SPTushonka.Common.Http.RequestHandler\`. Do not replace these with the old Mono/BepInEx 5 APIs.

The server mod exposes \`/pmclife/activity\`. Reports are cumulative, session-bound, and validated against the server-issued encounter AID and runtime profile ID.

The client observer currently reports PMC spawns, active time, bot deaths, PMC/scav kills, kill links and successful exit status when the client profile exposes it. It does not yet report reliable loot value or exact native SPT XP. PMC Life derives internal career XP from observed time, kills and outcomes. A bot unregister/despawn alone is not finalized; only a confirmed death, confirmed successful exit, or the final raid snapshot closes its outcome. An unknown outcome at raid end is recorded as Missing, not Survived.

A successful build verifies compilation against the SPT 5.0 package set, not in-game correctness. Test in a backed-up SPT installation and inspect \`BepInEx/LogOutput.log\` after launching.

## In-game PMC Network

Press the **Pause** key to toggle the read-only PMC Network interface. It displays persistent population metrics, squad ranking, operative dossiers and (after first contact) the player's Nemesis dossier. Use the Refresh button to fetch updated server data; the overlay also refreshes automatically while open.

## PMC Network 0.2.0

The Pause key opens the native Unity Canvas/uGUI interface. The old IMGUI debug window is not used. Views include Overview, Squads, Operatives and (after first contact) Nemesis. Squad rows open a detailed roster and performance dossier. Recent operative cards open career dossiers. The Nemesis navigation item is absent until the server records the current rival's encounter AID in accepted raid telemetry.
