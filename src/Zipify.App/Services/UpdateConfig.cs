using System;

namespace Zipify.App.Services;

/// <summary>
/// Auto-update channel settings — the one place that says WHERE Zipify looks for new versions.
/// "Sending an update" means publishing a new release to this location (see
/// installer/publish-update.ps1); installed copies poll it on launch.
/// </summary>
public static class UpdateConfig
{
    /// <summary>
    /// The update feed. Either a GitHub repository ("https://github.com/OWNER/REPO") for
    /// production, or a plain folder path / http(s) URL to a Velopack release feed (handy for
    /// local or staging testing). CHANGE this to your repository before the first release.
    /// </summary>
    public const string DefaultUpdateUrl = "https://github.com/ImplsvTalks/Zipify";

    /// <summary>
    /// The effective feed. The <c>ZIPIFY_UPDATE_URL</c> environment variable overrides the
    /// baked-in default when set — handy for pointing a build at a local or staging feed
    /// without recompiling.
    /// </summary>
    public static string UpdateUrl =>
        Environment.GetEnvironmentVariable("ZIPIFY_UPDATE_URL") is { Length: > 0 } ov ? ov : DefaultUpdateUrl;

    /// <summary>Whether to offer GitHub pre-releases (tagged as pre-release) as updates.</summary>
    public const bool AllowPrerelease = false;

    /// <summary>True once <see cref="UpdateUrl"/> points at a real location.</summary>
    public static bool IsConfigured => !UpdateUrl.Contains("REPLACE_OWNER", StringComparison.Ordinal);

    /// <summary>True if the feed is a GitHub repository (vs. a plain folder/URL feed).</summary>
    public static bool IsGitHub => UpdateUrl.Contains("github.com", StringComparison.OrdinalIgnoreCase);
}
