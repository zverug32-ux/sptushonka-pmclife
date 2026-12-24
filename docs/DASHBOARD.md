# PMC Life local dashboard

PMC Life includes a read-only population dashboard in the server mod's `wwwroot` folder.

## Open it

1. Start SPT with PMC Life installed.
2. Find the startup log line where SPT maps PMC Life's `wwwroot` folder to a static URL.
3. Open that mapped `index.html` in a browser on the same server origin. The exact static path is determined by SPT's mod loader; do not guess it.
4. Keep the SPT server running. The dashboard reads data from authenticated server endpoints.

## Features

- Population totals, spawned careers, squads, relationships and encounter counts.
- Search and pagination across the PMC roster.
- Career details: faction, archetype, biography, observed statistics and skill progress.
- Milestones, persistent squad information and the actual member roster observed in SPT bot groups, plus relationship summaries.
- Recent observed raid history.

The dashboard is read-only. It does not rename, retire, edit or delete careers.

## API

- `POST /pmclife/dashboard`: overview and paginated career search.
- `POST /pmclife/career`: one career's details.

Both endpoints use SPT's authenticated request/session pipeline. The dashboard is local to the SPT server and does not load external scripts or services.
