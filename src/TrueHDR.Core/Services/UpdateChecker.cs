using System.Net.Http.Headers;
using System.Text.Json;

namespace TrueHDR.Core.Services;

public enum UpdateStatus
{
    UpToDate,
    NewerThanPublished,
    UpdateAvailable,
    NotPublished,
    Error,
}

public sealed record UpdateCheckResult(
    UpdateStatus Status,
    string CurrentVersion,
    string? LatestVersion,
    string? ReleaseUrl,
    string? ReleaseNotes,
    string? ErrorMessage = null);

/// <summary>
/// Checks for the latest TrueHDR Photo Converter release via static GitHub Pages JSON
/// (when published) with automatic fallback to the GitHub Releases API.
/// </summary>
public static class UpdateChecker
{
    public const string AppVersion = "5.0.0";
    public const string GitHubRepoUrl = "https://github.com/AdamBudac/TrueHDR-Photo-Converter";
    public const string StaticVersionJsonUrl = "https://adambudac.github.io/TrueHDR-Photo-Converter/version.json";
    public const string GitHubReleasesApiUrl = "https://api.github.com/repos/AdamBudac/TrueHDR-Photo-Converter/releases/latest";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("TrueHDRPhotoConverter", AppVersion));
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return c;
    }

    public static async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        // 1. Try dedicated static GitHub Pages JSON first (if deployed)
        try
        {
            using var resp = await Http.GetAsync(StaticVersionJsonUrl, ct);
            if (resp.IsSuccessStatusCode)
            {
                string json = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                string? ver = root.TryGetProperty("version", out var vp) ? vp.GetString() : null;
                string? url = root.TryGetProperty("url", out var up) ? up.GetString() : GitHubRepoUrl + "/releases";
                string? notes = root.TryGetProperty("notes", out var np) ? np.GetString() : null;
                if (!string.IsNullOrWhiteSpace(ver))
                    return Compare(ver, url, notes);
            }
        }
        catch
        {
            // Fall through to GitHub Releases API
        }

        // 2. Fallback to GitHub Releases API
        try
        {
            using var resp = await Http.GetAsync(GitHubReleasesApiUrl, ct);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult(
                    UpdateStatus.NotPublished,
                    AppVersion,
                    LatestVersion: null,
                    ReleaseUrl: GitHubRepoUrl + "/releases",
                    ReleaseNotes: null);
            }

            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            string? tag = root.TryGetProperty("tag_name", out var tp) ? tp.GetString() : null;
            string? htmlUrl = root.TryGetProperty("html_url", out var hp) ? hp.GetString() : GitHubRepoUrl + "/releases";
            string? body = root.TryGetProperty("body", out var bp) ? bp.GetString() : null;

            if (string.IsNullOrWhiteSpace(tag))
            {
                return new UpdateCheckResult(UpdateStatus.NotPublished, AppVersion, null, GitHubRepoUrl + "/releases", null);
            }

            return Compare(tag, htmlUrl, body);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                UpdateStatus.Error,
                AppVersion,
                LatestVersion: null,
                ReleaseUrl: GitHubRepoUrl + "/releases",
                ReleaseNotes: null,
                ErrorMessage: ex.Message);
        }
    }

    public static Version? ParseVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string clean = raw.Trim().TrimStart('v', 'V');
        int dash = clean.IndexOf('-');
        if (dash > 0) clean = clean[..dash];
        return Version.TryParse(clean, out var v) ? v : null;
    }

    private static UpdateCheckResult Compare(string latestRaw, string? url, string? notes)
    {
        string cleanLatest = latestRaw.Trim().TrimStart('v', 'V');
        var cur = ParseVersion(AppVersion);
        var lat = ParseVersion(cleanLatest);

        UpdateStatus status = UpdateStatus.UpToDate;
        if (cur is not null && lat is not null)
        {
            if (lat > cur) status = UpdateStatus.UpdateAvailable;
            else if (cur > lat) status = UpdateStatus.NewerThanPublished;
        }

        return new UpdateCheckResult(
            Status: status,
            CurrentVersion: AppVersion,
            LatestVersion: cleanLatest,
            ReleaseUrl: string.IsNullOrWhiteSpace(url) ? GitHubRepoUrl + "/releases" : url,
            ReleaseNotes: notes);
    }
}
