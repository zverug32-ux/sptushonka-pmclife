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

## In-game PMC Network 0.3.8

Press the **Pause** key to toggle the native Unity Canvas/uGUI PMC Network interface. It includes:
- **Overview:** persistent population metrics, squad ranking, latest world activity and recently observed operatives.
- **Squads:** selectable ranking rows and a persistent squad dossier with leader, roster, cohesion, reputation, observed operations and simulated operations.
- **World Activity:** newest-first event timeline showing simulated squad operations, observed raid outcomes and Nemesis contacts. Source labels keep virtual and in-game records separate.
- **Operatives:** searchable and paginated career registry (nickname, source name, career ID, faction, archetype, biography and squad name), plus dossiers with three dedicated views: Relationships (affinity, rivalry and observed/simulated shared operations), Traits & Skills (stable personality traits, five observed skill tracks and milestones), and Raid History (recent observed maps, outcomes, kills, career XP, duration, loot and raid notes).
- **Squads:** searchable ranking across up to 1,000 groups, filtered by squad name, faction, member nickname or role, with seven results per page and a selected-group dossier.
- **World Activity:** searchable timeline with ALL / OBSERVED / SIMULATED source filters and seven events per page.
- **Nemesis:** the section stays hidden until proximity contact or direct combat with the current rival. Contact is recorded within 22m in any direction, or within 60m inside the player's forward view cone; kills also count. Merely sharing a raid does not reveal the identity.

The client refreshes automatically while open and also has a manual Refresh action. Press Escape to close the interface unless a search field is focused. First contact means the client observer confirmed proximity or direct combat with the Nemesis; it does not claim a line-of-sight visual confirmation.

- **Persistent native squad grouping:** the client now keys PMC BotsGroups by the server-assigned profile GroupId, so members of one persistent squad can rejoin the same native group across separate spawn waves in the same zone. If a PMC has no persistent GroupId, the previous ShallBeGroup wave-key fallback is retained. Role and zone are part of the key to prevent cross-faction or cross-zone group merging. This does not yet force SPT to select a squad's members for a wave; spawn composition remains controlled by SPT.
