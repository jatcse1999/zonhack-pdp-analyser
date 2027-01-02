# ZonHack PDP Analyser

A Windows desktop app for project-based Amazon product-page checks, Google Sheets reports, Google Drive project sync and ClickUp notifications.

## Download

Download `ZonHack-PDP.exe` from [the latest release](https://github.com/jatcse1999/zonhack-pdp-analyser/releases/latest). Keep that filename in a writable installation folder.

Windows x64, .NET Desktop Runtime 8 and Microsoft Edge WebView2 Runtime are required. The EXE uses the installed .NET runtime.

## Features

- Separate projects with ASIN and optional SKU import, marketplaces and selected report columns
- All 23 Amazon marketplaces, supplied postcode defaults, separate ASIN/SKU lists and one combined ClickUp summary
- Multiple scheduled runs per day and manual runs
- Offline run protection, per-ASIN internet checks and approval-based recovery
- Local SQLite storage and Google Sheets project sync
- Saved reports and history
- ClickUp task comments and direct messages
- Custom completion and missed-run messages with a preview and data placeholders
- Missed-run approvals through RUN, SKIP and DELAY replies
- Admin and User accounts, optional shared team account server and remembered sign-in
- Project deletion that syncs across PCs while keeping saved CSV files
- Automatic update checks on startup with a one-click install notification
- Optional private Google Sheets account database through the team server

## Start

1. Exit any older ZonHack version from the system tray.
2. Run `ZonHack-PDP.exe` and create your own first administrator account.
3. Add a project and its ASINs.
4. Configure Google and ClickUp connections for that project.
5. Choose **Run now**, or turn on the project's schedule and save it.

Existing installations use the same local workspace. To move Windows startup to this EXE, save **Drive & PC** settings from the new installation.

To select multiple markets, open **Edit project > Marketplaces** and set each
market's postal code. Switch the selector above the ASIN box to enter each market's own list. See [the multi-market guide](docs/MULTI-MARKET.md) and [marketplace defaults](docs/ALL-MARKETPLACES.md).

## Custom ClickUp messages

Choose a project and select **Messages**. Both Admin and User can save a custom run report and a separate missed-run approval message.

Use placeholders such as `{project}`, `{checked}`, `{total_asins}`, `{winning}`, `{check_count}` and `{sheet_url}`. The preview uses sample data. Required approval commands are included automatically.

## Delete a project

An Admin can select a project and choose **Delete**. The app asks for confirmation, disables its schedules and cancels pending work. Saved CSV files remain.

Use version 4.4 or later on every synced PC. Deletions are retained as records in the sync file to prevent an older project copy from returning. Existing external report sheets and ClickUp tasks stay in place.

## Updates

The app checks for updates on startup. When a newer version is available, choose **Update & restart** on the notification. Manual checking remains available in **Account > App updates**. Finish or pause active work before installing. See [startup update behavior](docs/UPDATES.md).

The app checks a publisher signature and the downloaded EXE hash. The release signing key stays with the publisher's Windows account and is not stored in this repository. This update signature is separate from Windows Authenticode signing.

## Build

Install .NET SDK 8 and run from PowerShell.

```powershell
dotnet publish Source/App/PDP.csproj -c Release -r win-x64 --self-contained false -p:UpdateRepository=jatcse1999/zonhack-pdp-analyser -o build/app
```

The source also includes an optional team account server and a release signing utility. See [the publisher guide](docs/PUBLISHING.md) and [team server guide](docs/TEAM-SERVER.md).

## Data and accounts

Provide your own Google service-account credentials and ClickUp token through the app. This repository contains source and public documentation.

Local accounts control app permissions within a Windows profile. Local account data remains accessible to that Windows profile. For shared logins across PCs, deploy the optional team server behind HTTPS and configure each client to use it. The team server handles authentication and can use a dedicated private Google Sheet as its user directory. See [admin database setup](docs/ADMIN-DATABASE.md). The integration is optional and needs a separately configured server. Google Drive project sync remains a separate connection.

## Validation

The local diagnostic suite covers scheduling, missed-run authorization, offline recovery, project deletion across sample PCs, message formatting, permissions and signed updates. ClickUp and Google writes in the diagnostics use mock responses.

Run diagnostics from an extracted build folder.

```powershell
.\build\app\ZonHack-PDP.exe --diagnose
```

No live Google credentials or ClickUp token are needed for the isolated diagnostic suite.

Third-party notices are included with the release and in the repository.

See [ASIN and SKU input](docs/SKU.md) for Excel paste, CSV import and report options.

See [default report format and regular Sheet delivery](docs/DEFAULT-REPORT.md).
