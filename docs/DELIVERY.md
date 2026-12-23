# Report delivery

Done means the ASIN scan completed. Read the Details column in History for
separate Google Sheets and ClickUp delivery information.

Sheets can show Not configured, Pending, Saved or Not pending.
ClickUp can show Off, Pending, Sent or Not pending.
Not pending on an older run does not prove a receipt from the external service.
Confirmed Saved and Sent states are recorded from version 4.8 onward.

A Google error is stored with the run and does not block ClickUp delivery.
A ClickUp error does not block Sheet delivery. Successful channels are retained
when a pending channel retries, avoiding an automatic resend to that channel.

## Send saved results

1. Select the project and open Connections.
2. Set the report Sheet and local Google service-account key.
3. Turn Completion reports ON and configure ClickUp if notifications are wanted.
4. Save settings, then Save project.
5. Select the Done run in History and choose Send report.

Send report uses the current project destinations with the saved scan results.
It does not scan ASINs again or change the original scan-options snapshot.
A pending channel is retried. If the run has no pending delivery, an explicit
Send report starts a fresh delivery to the enabled channels.
Re-sending a previously delivered report can create another ClickUp comment.

This PC must be the project's primary owner, with reviewed trusted connections.
Other PCs need their own local credentials. Imported project data does not
include the original PC's Google JSON key or ClickUp token.

## Find the report in Google Sheets

The destination is the per-project Report spreadsheet under Connections.
The generated report tabs are PDP analyser - Latest and PDP analyser - History.
Run history adds ZonHack - Run history when enabled.

Google needs Editor access for the service account shown in Connections.
ClickUp token access and the selected Workspace/Member IDs must match.
Use Test connections to check read access. It does not create report rows or
send a ClickUp notification.

View results includes the saved delivery error when a channel remains pending.
Editing a destination alone does not retroactively send an old local-only run.
Use Send report after saving the project to deliver those results.
