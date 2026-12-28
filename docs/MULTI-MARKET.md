# Separate marketplace lists and combined reporting

Version 4.12.0 supports all 23 catalogued Amazon stores in one project, with separate ASIN/SKU
lists and one combined ClickUp completion summary for each project start.

1. Open Edit project and click Marketplaces.
2. Select the markets, check their postal codes and choose Apply markets.
3. Use the marketplace selector above the ASIN text box to select the marketplace.
4. Paste or import that market's ASIN/SKU pairs, then switch to the next market.
5. Save project or Save and run. Use ASIN [Tab] SKU or a CSV with ASIN/SKU headers.

Each selected market has its own list. The same ASIN can have a different SKU
in each market. Switching the selector keeps unsaved drafts in the dialog.
Save project commits them together. A newly added market starts with an empty
list. Existing projects keep their previous lists; an older shared list is
initially available in each previously selected marketplace so it is preserved.

The schedule, report columns and connections apply to the whole project.
A manual or scheduled start queues one snapshot per selected marketplace and
runs them sequentially. For example, US 100, CA 30 and UK 20 means 150 checks.
History and Run queue identify the marketplace. Queued snapshots keep the ASINs,
SKUs, market and postal code from when the run was created.

## Reports and notifications

All markets use the project's configured Google spreadsheet. The original
market keeps its existing Latest, History and Run history tabs. Other markets
use tabs with a market suffix, such as PDP analyser - Latest - CA. All collected
results and independent change baselines remain separated by market.
Each market also saves its own local CSV.

Google Sheets update as market runs complete. The app waits until all market
runs belonging to the same start are Done or Skipped before sending one combined
ClickUp summary. It contains aggregate counts, a section for each marketplace
and links to those markets' report tabs. ASIN/SKU details stay out of the default
ClickUp message. Existing custom templates remain supported.

A missed or paused market holds the combined completion summary until that
market is completed or explicitly skipped. Missed-run approvals still identify
separate marketplace tickets. A Sheet failure in one market is noted in the
combined summary and retried independently. A later Sheet-only retry does not
repeat a successful ClickUp summary. A failed ClickUp delivery retries the batch.

History > Send report resends the completed batch's combined report. Pending
successful channels are retained. Run again and Retry CHECK repeat only the
selected market and preserve that saved run's SKU mapping.

Runs queued by versions before 4.11.0 retain their original snapshots and delivery
behavior. New project starts use combined reporting. Update every PC sharing
the project to 4.12.0 before editing its market-specific product lists.

## Validation

The isolated diagnostic suite checks different ASIN/SKU lists, different SKUs for
the same ASIN, list switching, save/sync round trips, market snapshots, independent
Sheet prices and history tabs, one combined summary after all markets finish,
combined notification retry, partial Sheet failure and independent Sheet retry.
No live notifications or dummy rows in a user's Google Sheet are used for tests.

See [all marketplaces and default postcodes](ALL-MARKETPLACES.md).
