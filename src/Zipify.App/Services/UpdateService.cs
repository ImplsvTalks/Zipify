using System;
using System.Threading.Tasks;
using Velopack;
using Velopack.Sources;

namespace Zipify.App.Services;

/// <summary>
/// Silent background auto-update via Velopack, backed by GitHub Releases. On launch it checks
/// for a newer release, downloads it (delta when possible), and stages it to apply the next
/// time the user closes Zipify — so updates never interrupt a session. No clicks, no UAC
/// prompt (Velopack installs per-user).
/// </summary>
public sealed class UpdateService
{
    /// <summary>
    /// Checks for and stages an update. Safe to fire-and-forget: any failure (offline, no
    /// release yet, not an installed build) is swallowed so it can never disrupt the app.
    /// <paramref name="report"/> is called with short human-readable status messages.
    /// </summary>
    public async Task CheckAndStageAsync(Action<string> report)
    {
        if (!UpdateConfig.IsConfigured)
            return; // repo URL not set yet — nothing to check against.

        UpdateManager mgr;
        try
        {
            mgr = UpdateConfig.IsGitHub
                ? new UpdateManager(new GithubSource(UpdateConfig.UpdateUrl, accessToken: null, UpdateConfig.AllowPrerelease))
                : new UpdateManager(UpdateConfig.UpdateUrl); // local folder or http(s) feed
        }
        catch
        {
            return;
        }

        // Only a Velopack-installed copy can self-update. Dev/F5 runs and any other installer
        // (e.g. the legacy Inno build) simply no-op here.
        if (!mgr.IsInstalled)
            return;

        try
        {
            var info = await mgr.CheckForUpdatesAsync().ConfigureAwait(false);
            if (info is null)
                return; // already on the latest version.

            var version = info.TargetFullRelease.Version;
            report($"Downloading update {version}…");
            await mgr.DownloadUpdatesAsync(info).ConfigureAwait(false);

            // Stage it: Velopack applies it silently when this process exits (no restart now).
            mgr.WaitExitThenApplyUpdates(info, silent: true, restart: false);
            report($"Update {version} ready — it installs automatically when you close Zipify.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[update] check failed: {ex.Message}");
        }
    }
}
