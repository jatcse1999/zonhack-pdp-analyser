# Automatic delivery defaults

From 4.9.0, new projects start with Completion reports ON, Run history ON, and
Only changes or CHECK results OFF. Configure the Sheet, local Google key and
ClickUp task/token once. After saving the project, completed runs update the
Sheet and send the ClickUp report automatically. Unchanged runs also notify.

The first launch after upgrading an older workspace applies these defaults to
existing active projects. It creates a local workspace backup and a project
version first. Previously completed runs are not queued again.
A later explicit opt-out is preserved when the app restarts.

No Sheet URL, Google key, ClickUp token or recipient is invented or distributed
with the app. Missing or invalid connections leave the channel pending with an
error. The two delivery channels retry independently.
Use the same current app version on synced PCs.

## Test a ClickUp notification

Open Project settings > Connections, enter the token and task or DM recipients,
then click Send test message. It sends a clearly labelled TEST MESSAGE.
It does not scan ASINs or create Google Sheet report rows.
If necessary, the app detects the workspace before sending.
You can test ClickUp even when the Sheet connection is incomplete.

Save settings and then Save project to keep any connection changes.
Completion report settings and the explicit test action are independent.
Test connections remains a read-access check and sends no notification.

## Older saved results

Send report in History remains available for older local-only results or an
explicit resend. You do not need it after every new run.

The diagnostic suite verifies the test action with mock endpoints. It also
runs two sample ASIN jobs and verifies automatic Sheet and ClickUp delivery
without using Send report, including a second run with no data changes.

## Compact ClickUp reports (4.9.1)

Default notifications contain the project, summary counts, report link and only
the ASIN/SKU entries with actual field changes. Unchanged runs say No changes
detected. All collected ASIN rows still go to Google Sheets and local reports.
Custom message templates remain editable and are preserved.

## Grouped report layout (4.9.2)

Default ClickUp reports have a project heading, a separate run summary and a
numbered block for each changed ASIN/SKU. Each changed field is a bullet with
its previous and current values. Multiple changes to one ASIN stay together.
The full Google Sheet link appears at the bottom. No table or horizontal
scrolling is needed. All collected rows still save to Sheets and local reports.
Custom templates remain unchanged; disable Use custom message to use the default.
