# PMC Life dashboard

The server mod bundles a local, read-only population dashboard in `wwwroot`.

SPT maps a mod's `wwwroot` folder to a generated static path. Check the SPT startup log for the exact mapping line, then open the mapped `index.html` in a browser using the same SPT server origin. The dashboard calls the authenticated `/pmclife/dashboard` and `/pmclife/career` endpoints.

The dashboard can search and page through careers, view observed statistics, biography, personality traits, skill progress, milestones, squad membership, relationships and recent raid history. It does not mutate career data.
