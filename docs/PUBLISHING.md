# Publishing an update

Build a new version from the original publisher Windows profile, which holds the existing non-exportable signing key.

```powershell
dotnet publish Source/App/PDP.csproj -c Release -r win-x64 --self-contained false -p:Version=4.4.1 -p:UpdateRepository=jatcse1999/zonhack-pdp-analyser -o build/app
dotnet publish Source/ReleaseSigner/Publisher.csproj -c Release -o build/signer
```

Copy the public verification key from `Publisher/publisher.txt` to `build/signer/publisher.txt`, then sign the EXE.

```powershell
Copy-Item Publisher/publisher.txt build/signer/publisher.txt
.\build\signer\Publisher.exe sign .\build\app\ZonHack-PDP.exe .\build\release
```

Create a GitHub release with a matching tag such as `v4.4.1`. Attach `ZonHack-PDP.exe` and `update.json` from the signed release folder.

The app verifies both the declared version and file hash using its embedded public key. Renaming files, editing the manifest, or signing with a different key will prevent that update from installing.

Keep the original Windows profile and CNG key `ZonHack.PDP.ReleaseSigning.v1` available for future releases. The private key is not included in Git, the app or release downloads. A replacement key requires a trusted migration release from the original publisher.

Builds from another Windows profile use the same public verification key. Only the original signing profile can prepare updates that existing clients accept. Do not publish an unsigned build as an app update.

Use a new version for every published update. Review source and output before publishing. Keep Google keys, ClickUp tokens, local databases, browser profiles and user session files out of releases.

GitHub's [release documentation](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases) describes tags and downloadable assets.

