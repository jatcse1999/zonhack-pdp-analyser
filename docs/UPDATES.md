# Startup updates

Version 4.5.0 checks the configured GitHub repository when the app starts.

If a newer signed release is available, a notification appears on the sign-in screen and on the dashboard. Starting in the tray can also show a Windows notification. Choose **Update & restart** to download, verify, back up the workspace and restart into the new version.

No update message is shown when the installed version is current. If the connection is unavailable, the app retries after a delay. You can also use **Account > App updates**.

Finish or pause the current operation before updating. The updater keeps an EXE backup and the existing local project data.

Users of 4.4.1 need to install 4.5.0 once, either through **Account > App updates** or the release download. Automatic startup checking begins with 4.5.0.

The updater requires a publisher-signed `update.json` and matching `ZonHack-PDP.exe` release asset. The download is verified before the current app is replaced.

