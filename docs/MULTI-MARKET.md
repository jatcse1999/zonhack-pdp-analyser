# Multiple marketplaces in one project

Version 4.10.0 supports US, Canada and UK together in a single project.

1. Open a project and choose Edit.
2. Click the Marketplaces button, select the markets and review each postal code.
3. Choose Apply markets, then Save project or Save and run.

The project uses one ASIN/SKU list, column selection, connection configuration
and schedule for all selected markets. An ASIN that is unavailable in a selected
market is still checked there and gets the status returned for that market.

Run now and each scheduled start create one run per selected market. Runs execute
sequentially in the app. For example, 100 ASINs with US, CA and UK selected create
three runs and 300 product checks. History and Run queue show the marketplace
beside the project name. The next scheduled time applies to all selected markets.

## Reports and notifications

All markets use the project's configured report spreadsheet. The project's
original market retains the existing Latest, History and Run history tabs.
Additional markets get separate tabs with a market suffix, for example
`PDP analyser - Latest - CA`, `PDP analyser - History - CA` and
`ZonHack - Run history - CA`. The first observation in a new market establishes
its own baseline. Prices and changes from different markets are never compared
against one another. Existing report rows are not moved or deleted.

Each market run automatically saves a separate local CSV and delivers its report
according to the project's connection settings. ClickUp's default completion
message stays summary-only, identifies its Amazon marketplace and links to that
market's Latest tab. Selecting three markets produces three short summaries.

Missed runs have separate approval tickets identifying their marketplace. A RUN,
SKIP or DELAY reply affects that ticket. Run again and Retry CHECK on a saved run
repeat only the selected run's market. Queued runs keep their original market,
postal code and ASIN list if project settings are changed later.

Update every PC that shares the project to 4.10.0 before editing multi-market
projects. Older clients do not understand the additional marketplace settings.

## Validation

The diagnostic suite uses an isolated local workspace and fake API endpoints.
It checks all three market snapshots, host and postal routing, scheduled missed
starts, independent change baselines, project save/sync round trips, separate
Sheet tabs with different prices for the same ASIN, per-market history, automatic
summary delivery, resending a selected market and separate local CSVs. It does
not send live notifications or create dummy rows in a user's Google Sheet.
