# Google Sheets admin database

This integration is ready for server setup. It is not enabled automatically on desktop installations.

The desktop app sends login and account requests to the team account server. The server reads users from a dedicated private Google Sheet. Google credentials remain on the server.

GitHub hosts the application source and signed update files. Store authentication records in the private account database.

## Prepare the server

1. Create a new private spreadsheet specifically for ZonHack accounts.
2. Create a service account used only by the login server. Share only this admin spreadsheet with that account as Editor.
3. Store its JSON key on the server with access restricted to the service account running the process.
4. Configure the server process environment and run initialization locally.

```powershell
$env:ZH_AUTH_SHEET='your-spreadsheet-id'
$env:GOOGLE_APPLICATION_CREDENTIALS='C:\Private\zonhack-login-service-account.json'
$env:ZH_AUTH_HOME='C:\Private\ZonHackAuth'
.\TeamServer.exe init
.\TeamServer.exe
```

Initialization adds the **ZonHack Users** tab, table headers and a version marker. It prompts for your first admin password. No default account is installed.

Use a different service account from the Google account used by desktop projects. Do not distribute the login server key with the desktop EXE, project sync files or GitHub releases.

For a hosted service, save these variables in the host's service configuration. The PowerShell example affects the current terminal session.

## Workbook layout

| Column | Purpose |
| --- | --- |
| Username | Unique login name |
| Role | Admin or User |
| Status | Active or Disabled |
| Salt | Random password salt |
| Verifier | PBKDF2 password verifier |

Password columns are hidden for readability. File permissions control access. The workbook does not contain plaintext passwords.

Manage accounts through **Account > Users**. Avoid manually editing or deleting the hidden values or the version marker. The account service checks the directory before login and authenticated operations. If the Google database is unavailable, shared login operations fail and wait for access to return.

The server keeps a local SQLite mirror and hashed session tokens. The Google Sheet is the source of user records. Changes to roles, status and password verifiers invalidate existing sessions as needed. Named-range guards reject concurrent server writes based on an outdated directory version.

## Connect clients

Expose the team server through HTTPS using the existing [team server guide](TEAM-SERVER.md). During first setup, select **Use team server** and enter that HTTPS origin.

For an existing local installation, sign out and close the app, then set `account-mode.txt` in the app's LocalAppData folder to the HTTPS server origin. The next sign-in uses the shared directory.

Until the server is configured, the desktop app continues using its local accounts.

## Verification

`TeamServer.exe --diagnose` uses temporary sample accounts and mock Google responses. It checks account creation, reading users from a new server, password reset, revocation, permissions and failure when Google is unavailable.

A real private spreadsheet and HTTPS host still need to be configured and tested during deployment.

Google documents [spreadsheet access scopes](https://developers.google.com/workspace/sheets/api/scopes). Keep this workbook separate from project reports and sync data.

