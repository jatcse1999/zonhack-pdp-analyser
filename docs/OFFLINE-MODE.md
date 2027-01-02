# Offline run protection

Version 4.13.0 keeps product analysis off while the connectivity check reports
no internet. Project rows and the footer show OFFLINE / Runs off. Run, Run all,
Resume, Retry CHECK, Send report, Amazon setup and Sync now controls are disabled
when the app knows it is offline. Project editing and saved local reports remain
available. Save project is available; Save and run is disabled while offline.

The engine checks connectivity at each scheduler tick, before opening Amazon and
before every ASIN, rather than every five ASINs. If connectivity is lost, it holds
the unfinished run and remaining queued markets. Completed observations are saved
locally. A failed page during an outage is not appended as a new CHECK result.
CAPTCHA with working connectivity still records CHECK and continues normally.
An already in-progress browser/network operation may finish or time out before
the engine detects the outage; it does not launch the next ASIN after a failed
connectivity check.

The saved schedule is retained. Offline scheduled starts are held as missed
runs. When the app detects internet again, it requests the configured ClickUp
approval. It does not silently resume interrupted or missed scans. The configured
task/token and an authorized RUN reply are needed for ClickUp approval; without
those settings, the run remains held with a setup message. Resume processes only
the remaining ASINs, preserving saved results and marketplace batch grouping.

Previously completed reports that are pending delivery retry when internet
returns. They do not require another product scan. All-market completion summaries
still wait for every market in their batch to finish or be skipped. A successful
combined summary is not automatically sent again on later polling.

While idle, the running app/tray checks approximately every 15 seconds. Network
checks require the expected 204 response from Google's generate_204 endpoint or
an exact Microsoft Connect Test response from the Windows connectivity endpoint.
A generic HTTP 200 or redirect is insufficient. If both probe services are blocked
by the network/proxy, the app treats that connection as offline.
Microsoft documents the connectivity endpoint here:
https://learn.microsoft.com/en-us/windows-server/networking/ncsi/ncsi-frequently-asked-questions

Validation uses fake network/cloud responses and an isolated local workspace.
The full diagnostic suite verifies no reads/delivery/approval calls while offline,
three-market approvals after reconnect, one combined completion summary, probe
failure handling, offline UI controls, stopping after the first ASIN, saved
checkpoints and resuming the remaining ASINs without duplicates. No real user
Wi-Fi settings, Google Sheet rows or ClickUp notifications are changed in tests.
