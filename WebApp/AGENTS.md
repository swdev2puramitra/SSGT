# WebApp project guidance

- This project is the active website migration. Make application changes in `WebApp`; do not implement new behavior in the legacy WinForms projects.
- For any new WebApp page that needs a data grid, load the shared `Views/Shared/_TabulatorScripts.cshtml` assets and initialize the grid with `window.TabulatorHelper.createTabulator(...)` from `wwwroot/js/tabulator-init.js`.
- Keep page-specific columns, filtering, formatting, and row actions in the page's own JavaScript. The shared helper owns common Tabulator initialization and styling defaults.
- Prefer Tabulator over hand-built HTML tables or direct `new Tabulator(...)` initialization for new grid pages. Existing pages can be migrated when they are being changed as part of a user request.
