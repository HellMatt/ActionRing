#nullable enable
using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace ActionRing.Services;

public sealed class UpdateCheckResult
{
    public bool IsUpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "0.0.0";
    public string LatestVersion { get; init; } = "0.0.0";
    public string ReleaseUrl { get; init; } = "";
    public string? AssetDownloadUrl { get; init; }
    public string? ReleaseNotes { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class UpdateService
{
    private const string RepoOwner = "HellMatt";
    private const string RepoName = "ActionRing";
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ActionRing-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetCurrentVersionString()
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        if (ver == null) return "1.0.0";
        return $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        string currentStr = GetCurrentVersionString();

        try
        {
            string url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var response = await Http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    CurrentVersion = currentStr,
                    LatestVersion = currentStr,
                    ErrorMessage = $"Impossible de contacter GitHub (HTTP {(int)response.StatusCode})."
                };
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tag = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "") : "";
            string cleanLatest = tag.TrimStart('v', 'V').Trim();
            string htmlUrl = root.TryGetProperty("html_url", out var urlEl) ? (urlEl.GetString() ?? "") : "";
            string body = root.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "") : "";

            string? assetUrl = null;
            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsEl.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var nameEl) ? (nameEl.GetString() ?? "") : "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        assetUrl = asset.TryGetProperty("browser_download_url", out var dlEl) ? dlEl.GetString() : null;
                        break;
                    }
                }
            }

            bool isNewer = TryCompareVersions(cleanLatest, currentStr) > 0;

            return new UpdateCheckResult
            {
                IsUpdateAvailable = isNewer,
                CurrentVersion = currentStr,
                LatestVersion = string.IsNullOrWhiteSpace(cleanLatest) ? currentStr : cleanLatest,
                ReleaseUrl = htmlUrl,
                AssetDownloadUrl = assetUrl,
                ReleaseNotes = body
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                CurrentVersion = currentStr,
                LatestVersion = currentStr,
                ErrorMessage = ex.Message
            };
        }
    }

    public static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static int TryCompareVersions(string a, string b)
    {
        if (Version.TryParse(NormalizeVersion(a), out var va) &&
            Version.TryParse(NormalizeVersion(b), out var vb))
        {
            return va.CompareTo(vb);
        }
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeVersion(string v)
    {
        var parts = v.Split('.', StringSplitOptions.RemoveEmptyEntries).Take(3).ToList();
        while (parts.Count < 3) parts.Add("0");
        return string.Join('.', parts);
    }
}