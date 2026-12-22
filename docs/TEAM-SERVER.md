ZonHack Team Server

The server provides shared Admin/User login. It does not sync project files.
Use the app's Google Drive sync for projects and history.

On an always-on host with .NET 8
  TeamServer.exe init
  TeamServer.exe

The init command securely prompts for the first admin username and password.
There is no default password and no public signup endpoint.
Data defaults to LocalAppData/ZonHack Team Server/people.db.
To use another persistent folder, set ZH_AUTH_HOME before both commands.
Keep that folder private to the service account. Back it up while the service
is stopped. The database contains salted password verifiers and session hashes.
An existing administrator can create and manage users through the Windows app.

The listener is http://127.0.0.1:47831. Keep it on loopback.
Put an HTTPS reverse proxy on the same host and forward /v1/accounts to it.
Use a valid certificate for a domain you control. Expose the HTTPS proxy only.
Configure the proxy's request limit to 8 KB and keep authentication headers
out of proxy logs. Run the server under an account allowed to write its data.
Schedule the process to start after reboot using your hosting service manager.
No server has been installed or exposed on this PC by creating this package.

On each client, choose Use team server on first setup and enter the HTTPS origin,
for example https://accounts.example.com. On the host itself you can use
http://127.0.0.1:47831. Alternatively place the origin in team-server.txt next
to the EXE before first launch. Once configured the client uses its saved
account-mode.txt in LocalAppData/ZonHack PDP Analyser 4.

To move an existing local installation to the team server, close the client,
sign out first, and set that account-mode.txt to the HTTPS origin. Local
people.db can stay as a backup. All clients must be configured to the same
server to share logins. Ordinary users should not receive service-account
keys with permission to modify administration data outside the app.
The account server never receives Google keys or ClickUp tokens.

Admin can create users, reset passwords, change roles, enable and disable.
User may run and read existing projects, customize ClickUp messages, export reports and update the app. Project deletion is reserved for Admin.
Account access is checked on each API request and before subsequent ASINs.
Remembered sessions remain valid across server restarts, expire after 30 days
of inactivity, and are revoked by password reset, disable or sign out.

Local HTTP transport checks can be run using TeamServer.exe --diagnose.
This binds an ephemeral loopback port and uses temporary fake accounts.
For public hosting, verify TLS, proxy forwarding and login from another PC.

For the optional private Google Sheets account directory, see ADMIN-DATABASE.md. Server setup is deferred until a host and separate Google credentials are configured.
