using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace IslaDinamica.Services;

public sealed class GitHubUpdateService : IDisposable
{
    private static readonly HttpClient Http = CreateClient();

    private readonly Dispatcher _dispatcher;
    private readonly UpdateFeedOptions _options;
    private readonly DispatcherTimer _timer;
    private bool _started;
    private bool _disposed;

    public GitHubUpdateService(Dispatcher dispatcher, UpdateFeedOptions options)
    {
        _dispatcher = dispatcher;
        _options = options;
        LastResult = UpdateInfo.None(CurrentVersion);
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromHours(6)
        };
        _timer.Tick += async (_, _) => await CheckAsync(announceIfUpToDate: false).ConfigureAwait(true);
    }

    public event EventHandler<UpdateInfo>? UpdateAvailable;

    public string CurrentVersion { get; } = ReadCurrentVersion();

    public UpdateInfo LastResult { get; private set; }

    public async Task StartAsync()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;
        LastResult = UpdateInfo.None(CurrentVersion);

        // Delay a bit so startup UI settles.
        await Task.Delay(2500).ConfigureAwait(true);
        await CheckAsync(announceIfUpToDate: false).ConfigureAwait(true);
        _timer.Start();
    }

    public async Task<UpdateInfo> CheckAsync(bool announceIfUpToDate)
    {
        if (_disposed)
        {
            return LastResult;
        }

        if (string.Equals(_options.GitHubOwner, "TU_USUARIO", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(_options.GitHubOwner)
            || string.IsNullOrWhiteSpace(_options.GitHubRepo))
        {
            LastResult = UpdateInfo.None(CurrentVersion);
            return LastResult;
        }

        try
        {
            var url = $"https://api.github.com/repos/{_options.GitHubOwner}/{_options.GitHubRepo}/releases/latest";
            using var response = await Http.GetAsync(url).ConfigureAwait(true);
            if (!response.IsSuccessStatusCode)
            {
                LastResult = UpdateInfo.None(CurrentVersion);
                return LastResult;
            }

            var release = await response.Content.ReadFromJsonAsync<GitHubRelease>().ConfigureAwait(true);
            if (release is null || string.IsNullOrWhiteSpace(release.TagName))
            {
                LastResult = UpdateInfo.None(CurrentVersion);
                return LastResult;
            }

            var latest = NormalizeVersion(release.TagName);
            var current = NormalizeVersion(CurrentVersion);
            var isNewer = latest > current;
            var installer = release.Assets?
                .FirstOrDefault(static a =>
                    a.Name is not null
                    && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && a.Name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                ?.BrowserDownloadUrl;

            LastResult = new UpdateInfo(
                IsAvailable: isNewer,
                CurrentVersion: current.ToString(),
                LatestVersion: latest.ToString(),
                ReleaseUrl: release.HtmlUrl ?? string.Empty,
                InstallerUrl: installer,
                ReleaseName: release.Name ?? release.TagName);

            if (isNewer)
            {
                UpdateAvailable?.Invoke(this, LastResult);
            }

            return LastResult;
        }
        catch
        {
            LastResult = UpdateInfo.None(CurrentVersion);
            return LastResult;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("IslaDinamica", ReadCurrentVersion()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private static string ReadCurrentVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
    }

    private static Version NormalizeVersion(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        // Keep only major.minor.patch when possible.
        var parts = trimmed.Split('-', '+')[0];
        return Version.TryParse(parts, out var version)
            ? version
            : new Version(0, 0, 0);
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }
    }
}
