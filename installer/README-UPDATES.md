# Zipify auto-updates (Velopack + GitHub Releases)

Zipify updates itself silently. Each installed copy checks the GitHub repo on launch,
downloads a small delta in the background, and applies it the next time the user closes
the app — no clicks, no admin prompt (Velopack installs per-user under `%LocalAppData%\Zipify`).

## One-time setup (go live)

1. **Create a GitHub repo** to host releases, e.g. `https://github.com/<you>/Zipify`.
   It only needs to exist — the code doesn't have to live there (releases are what matter).
   Public = anyone can download; private = the token is needed to update (fine for internal apps).

2. **Point the app at that repo.** In
   [`src/Zipify.App/Services/UpdateConfig.cs`](../src/Zipify.App/Services/UpdateConfig.cs),
   set `DefaultUpdateUrl` to your repo URL (replacing `REPLACE_OWNER/REPLACE_REPO`).

3. **Create a GitHub Personal Access Token** with the `repo` scope
   (GitHub → Settings → Developer settings → Tokens). Keep it secret.

## Sending an update (every release)

```powershell
$env:GITHUB_TOKEN = "ghp_your_token"          # never commit this
# First release ever:
powershell -File installer\publish-update.ps1 -Version 1.0.0 -RepoUrl https://github.com/<you>/Zipify -First
# Every release after that — just bump the version:
powershell -File installer\publish-update.ps1 -Version 1.0.1 -RepoUrl https://github.com/<you>/Zipify
```

That publishes, packs (full + delta + `Setup.exe`), and publishes a GitHub Release.
Installed copies pick it up automatically.

- **First-time users** install from the release's **`Zipify-win-Setup.exe`** (on the GitHub
  release page). From then on they never download a full installer again — only deltas.
- Bump `-Version` every time (the pipeline bakes it into the binary and the Velopack package).

## Testing updates locally (no GitHub)

The app honors a `ZIPIFY_UPDATE_URL` environment variable that overrides the baked-in repo —
point it at a local folder feed to rehearse an update end to end:

```powershell
# pack v1.0.0 and v1.0.1 into a local feed with:  vpk pack ... -o C:\feed
$env:ZIPIFY_UPDATE_URL = "C:\feed"
# launch the installed app; it will find and stage the newer version.
```

## Note on the two installers

- **`Zipify-win-Setup.exe`** (Velopack) is now the primary installer — it's the one that
  self-updates. Distribute this.
- The branded **Inno Setup** installer (`Zipify.iss` → `ZipifySetup-1.0.0.exe`) still works but
  installs to Program Files and does **not** auto-update. Keep it only if you need a classic
  machine-wide MSI-style install; otherwise prefer the Velopack one.
