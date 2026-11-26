using System.Threading;
using System.Windows;
using IslaDinamica.Overlay;
using IslaDinamica.Services;

namespace IslaDinamica;

public partial class App : Application
{
    private const string MutexName = "Local\\IslaDinamica.SingleInstance";

    private Mutex? _mutex;
    private MediaSessionService? _media;
    private NotificationPreferencesStore? _notificationPrefs;
    private NotificationListenerService? _notifications;
    private WeatherService? _weather;
    private GitHubUpdateService? _updates;
    private SystemStatsService? _systemStats;
    private TrayIconService? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);

        _media = new MediaSessionService(Dispatcher);
        _notificationPrefs = new NotificationPreferencesStore();
        _notifications = new NotificationListenerService(Dispatcher, _notificationPrefs);
        _weather = new WeatherService(Dispatcher);
        _updates = new GitHubUpdateService(Dispatcher, UpdateFeedOptions.Load());
        _systemStats = new SystemStatsService(Dispatcher);
        _tray = new TrayIconService();

        var window = new IslandWindow(
            _media,
            _notifications,
            _notificationPrefs,
            _weather,
            _updates,
            _systemStats,
            _tray);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _systemStats?.Dispose();
        _updates?.Dispose();
        _weather?.Dispose();
        _notifications?.Dispose();
        _media?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
