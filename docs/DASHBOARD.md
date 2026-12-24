# PMC Life local dashboard

PMC Life includes a read-only population dashboard in the server mod's `wwwroot` folder.

## Open it

1. Start SPT with PMC Life installed.
2. Find the startup log line where SPT maps PMC Life's `wwwroot` folder to a static URL.
3. Open that mapped `index.html` in a browser on the same server origin. The exact static path is determined by SPT's mod loader; do not guess it.
4. Keep the SPT server running. The dashboard reads data from authenticated server endpoints.

## Features

- Population totals, spawned careers, squads, relationships and encounter counts.
- Squad leaderboard with separate observed/simulated operations and kills, ranking score and popularity.
- Player-specific Nemesis status, heat, encounter record and rival history.
- Search and pagination across the PMC roster.
- Career details: faction, archetype, biography, observed statistics and skill progress.
- Milestones, persistent squad information and the actual member roster observed in SPT bot groups, plus relationship summaries.
- Recent observed raid history.

The dashboard is read-only. It does not rename, retire, edit or delete careers.

## API

The dashboard uses GET requests deliberately. SPT 5's HTTP listener shuffles every POST/PUT request body before the router sees it; a normal browser `fetch()` body is not in that format. Setting `requestcompressed: 0` does not disable that shuffle.

- `GET /pmclife/dashboard/{offset}/{limit}/{queryBase64Url}`: overview, search and pagination. The query segment is UTF-8 encoded as unpadded Base64URL; use an empty final segment for an empty search.
- `GET /pmclife/career/{careerId}`: one career's details.
- `GET /pmclife/squads`: ranked persistent squads.
- `GET /pmclife/nemesis`: Nemesis status for the current SPT profile/session.

The browser sends `responsecompressed: 0` so SPT returns ordinary JSON rather than its compressed/shuffled game-client response frame. Both endpoints still pass through SPT's normal local HTTP router/session pipeline. The dashboard does not load external scripts or services.
