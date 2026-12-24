# PMC Life automated tests

The test project is `tests/PMC.Life.Tests` and targets .NET 10. Run locally with:

```powershell
dotnet test tests/PMC.Life.Tests/PMC.Life.Tests.csproj --configuration Release
```

The GitHub Actions build runs the tests after compiling the server project and before creating the installable ZIP.

## Current coverage

1. Faction and nickname keys are case-insensitive.
2. Unicode-equivalent nicknames normalize to the same source key.
3. World simulation is deterministic for the same population and date range.
4. A PMC is not simulated before its first observed spawn.
5. Synthetic world-simulation counters do not modify observed raid statistics.
6. Retired and never-spawned careers are skipped.
7. Offline simulation catch-up is capped at 30 days.
8. A PMC despawn does not finalize a raid outcome.
9. Confirmed death takes precedence over extraction/raid-end flags.
10. Confirmed extraction is recorded as survival.
11. Unknown outcomes become Missing only on the final raid snapshot.
12. Career XP rewards are deterministic and reflect observed activity.
13. Explicit XP reports take precedence over derived career XP.
14. Nemesis cannot spawn before player level 10.
15. Nemesis spawn chance increases with level and heat and is capped at 15%.
16. Player heat increases with level and remains bounded.
17. Squad ranking combines observed and simulated operations, kills and outcomes.
18. Squad popularity increases with accumulated activity.
19. Extreme career XP rewards are capped.
20. A newly assigned Nemesis remains hidden until an in-raid contact is recorded.
21. A first contact reveals the current rival.
22. A replacement remains hidden even when a previous rival has already been encountered.
23. Legacy schema-v7 state still reveals a current rival whose encounter timestamp predates the new reveal flag.

These are domain tests. They do not replace runtime validation against an actual SPT 5.0.0 server or an in-game raid.

24. A simulated squad operation is written to persistent world activity history.
25. World-event IDs are idempotent and history retains only the newest 500 records.
26. Simulated co-raids increase affinity and simulated shared-raid counts without inflating observed counts.
27. Observed co-raids and combat keep directional relationship state and source-separated counters.
30. Persistent squad profile GroupIds are deterministic, 24-character MongoIds for the same session and squad.
31. Different persistent squads receive different deterministic profile GroupIds.
32. Nemesis reveal gate remains closed for same-raid presence without proximity or combat.
33. Nemesis reveal gate opens on proximity contact.
34. Nemesis reveal gate opens when the player kills the rival.
35. Nemesis reveal gate opens when the rival kills the player.
36. Relationship status classifies affinity/rivalry into known, ally, conflict, rival and hostile states.
37. Repeated co-raids and combat move relationship status across the expected thresholds.
38. Assigning a replacement Nemesis resets the current rival's first-contact timestamp without erasing the cumulative encounter history.
39. An unseen Nemesis death retires the rival without revealing its identity; unseen survival or missing outcomes do not.
40. An unseen rival's nickname and history stay hidden from the Nemesis archive even when a previous rival has already unlocked the tab.
41. Persistent squad members share a native-group key across different SPT wave pointers.
42. Different persistent squad IDs do not merge inside the same wave.
43. Missing persistent IDs fall back to the original ShallBeGroup wave key.
44. An all-zero GroupId is treated as absent.
45. Persistent native groups are scoped by PMC role and BotZone.
46. Support/Scout/Veteran roles improve simulated squad survival modifiers.
47. Assault/Veteran roles improve simulated squad combat modifiers.
48. Leader teamwork and discipline improve squad operation readiness.
49. Missing trait data uses neutral tactics modifiers.
