using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IslaDinamica.Native;
using IslaDinamica.Services;
using IslaDinamica.Settings;

namespace IslaDinamica.Overlay;

public partial class IslandWindow : Window
{
    private const double WindowWidth = 440;
    private const double WindowHeight = 180;
    private const double PillTopMargin = 10;
    private static readonly TimeSpan NotificationFlashDuration = TimeSpan.FromSeconds(4);
    private static readonly Brush StatsNormalBrush = CreateFrozenBrush("#CCFFFFFF");
    private static readonly Brush StatsElevatedBrush = CreateFrozenBrush("#FFFFB020");
    private static readonly Brush StatsCriticalBrush = CreateFrozenBrush("#FFFF3B30");
    private static readonly Brush BorderElevatedBrush = CreateFrozenBrush("#FFFFB020");
    private static readonly Brush BorderCriticalBrush = CreateFrozenBrush("#FFFF3B30");

    private readonly MediaSessionService _media;
    private readonly NotificationListenerService _notifications;
    private readonly NotificationPreferencesStore _notificationPrefs;
    private readonly WeatherService _weather;
    private readonly GitHubUpdateService _updates;
    private readonly SystemStatsService _systemStats;
    private readonly TrayIconService _tray;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _hoverTimer;
    private readonly DispatcherTimer _flashTimer;
    private readonly Storyboard _expandStoryboard;
    private readonly Storyboard _collapseStoryboard;

    private bool _isExpanded;
    private bool _isPinned;
    private bool _isHovering;
    private bool _flashActive;
    private bool _stylesApplied;
    private HwndSource? _hwndSource;
    private MediaSnapshot _snapshot = MediaSnapshot.Empty;
    private WeatherSnapshot _weatherSnapshot = WeatherSnapshot.Empty;
    private SystemStatsSnapshot _systemStatsSnapshot = SystemStatsSnapshot.Empty;
    private IslandNotification? _flashNotification;
    private UpdateInfo? _pendingUpdate;
    private NotificationSettingsWindow? _settingsWindow;

    public IslandWindow(
        MediaSessionService media,
        NotificationListenerService notifications,
        NotificationPreferencesStore notificationPrefs,
        WeatherService weather,
        GitHubUpdateService updates,
        SystemStatsService systemStats,
        TrayIconService tray)
    {
        InitializeComponent();

        _media = media;
        _notifications = notifications;
        _notificationPrefs = notificationPrefs;
        _weather = weather;
        _updates = updates;
        _systemStats = systemStats;
        _tray = tray;
        _media.Changed += OnMediaChanged;
        _notifications.Received += OnNotificationReceived;
        _weather.Changed += OnWeatherChanged;
        _updates.UpdateAvailable += OnUpdateAvailable;
        _systemStats.Changed += OnSystemStatsChanged;
        _tray.SettingsRequested += (_, _) => OpenNotificationSettings();
        _tray.CheckUpdatesRequested += (_, _) => CheckForUpdates();
        _tray.OpenUpdateRequested += (_, _) => OpenUpdateDownload();
        _tray.UninstallRequested += (_, _) => RequestUninstall();
        _tray.ExitRequested += (_, _) => System.Windows.Application.Current.Shutdown();

        _expandStoryboard = (Storyboard)FindResource("ExpandStoryboard");
        _collapseStoryboard = (Storyboard)FindResource("CollapseStoryboard");
        _expandStoryboard.Completed += (_, _) =>
        {
            ExpandedContent.IsHitTestVisible = true;
            CollapsedContent.IsHitTestVisible = false;
        };
        _collapseStoryboard.Completed += (_, _) =>
        {
            ExpandedContent.IsHitTestVisible = false;
            CollapsedContent.IsHitTestVisible = true;
        };

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += (_, _) => RefreshCollapsedLabel();

        _hoverTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(32)
        };
        _hoverTimer.Tick += (_, _) => UpdateHoverState();

        _flashTimer = new DispatcherTimer
        {
            Interval = NotificationFlashDuration
        };
        _flashTimer.Tick += OnFlashTimerTick;

        Width = WindowWidth;
        Height = WindowHeight;
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        _hwndSource = HwndSource.FromHwnd(helper.Handle);
        _hwndSource?.AddHook(WndProc);
        ApplyOverlayStyles(helper.Handle);
        PositionOnActiveMonitor();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _clockTimer.Start();
        _hoverTimer.Start();
        RefreshCollapsedLabel();
        await _media.StartAsync();
        ApplySnapshot(_media.Current);
        await _notifications.StartAsync();
        await _weather.StartAsync();
        ApplyWeather(_weather.Current);
        await _updates.StartAsync();
        RefreshUpdateMenu();
        _systemStats.Start();
        ApplySystemStats(_systemStats.Current);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _clockTimer.Stop();
        _hoverTimer.Stop();
        _flashTimer.Stop();
        _media.Changed -= OnMediaChanged;
        _notifications.Received -= OnNotificationReceived;
        _weather.Changed -= OnWeatherChanged;
        _updates.UpdateAvailable -= OnUpdateAvailable;
        _systemStats.Changed -= OnSystemStatsChanged;
        _hwndSource?.RemoveHook(WndProc);
        _media.Dispose();
        _notifications.Dispose();
        _weather.Dispose();
        _updates.Dispose();
        _systemStats.Dispose();
        _settingsWindow?.Close();
    }

    private void OnSystemStatsChanged(object? sender, SystemStatsSnapshot snapshot)
    {
        ApplySystemStats(snapshot);
    }

    private void ApplySystemStats(SystemStatsSnapshot snapshot)
    {
        _systemStatsSnapshot = snapshot;
        CpuStatsLabel.Text = snapshot.CpuText;
        RamStatsLabel.Text = snapshot.RamText;
        DiskStatsLabel.Text = snapshot.DiskText;
        CpuStatsLabel.Foreground = BrushForLevel(snapshot.CpuLevel);
        RamStatsLabel.Foreground = BrushForLevel(snapshot.RamLevel);
        DiskStatsLabel.Foreground = BrushForLevel(snapshot.DiskLevel);
        ApplyLoadBorder(snapshot.OverallLevel);
    }

    private void ApplyLoadBorder(SystemLoadLevel level)
    {
        switch (level)
        {
            case SystemLoadLevel.Critical:
                Pill.BorderBrush = BorderCriticalBrush;
                Pill.BorderThickness = new Thickness(1.5);
                break;
            case SystemLoadLevel.Elevated:
                Pill.BorderBrush = BorderElevatedBrush;
                Pill.BorderThickness = new Thickness(1.5);
                break;
            default:
                Pill.BorderBrush = Brushes.Transparent;
                Pill.BorderThickness = new Thickness(0);
                break;
        }
    }

    private static Brush BrushForLevel(SystemLoadLevel level) =>
        level switch
        {
            SystemLoadLevel.Critical => StatsCriticalBrush,
            SystemLoadLevel.Elevated => StatsElevatedBrush,
            _ => StatsNormalBrush
        };

    private static Brush CreateFrozenBrush(string hex)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private void OnUpdateAvailable(object? sender, UpdateInfo update)
    {
        _pendingUpdate = update;
        RefreshUpdateMenu();
        BeginNotificationFlash(new IslandNotification(
            AppId: "IslaDinamica.Update",
            AppName: "Isla Dinámica",
            Title: "Actualización disponible",
            Body: $"{update.CurrentVersion} → {update.LatestVersion}",
            CreatedAt: DateTimeOffset.Now,
            NativeId: 0,
            ArtworkBytes: null));
    }

    private void OnCheckUpdates(object sender, RoutedEventArgs e) => CheckForUpdates();

    private void OnOpenUpdate(object sender, RoutedEventArgs e) => OpenUpdateDownload();

    public async void CheckForUpdates()
    {
        var result = await _updates.CheckAsync(announceIfUpToDate: true);
        if (!result.IsAvailable)
        {
            _pendingUpdate = null;
            RefreshUpdateMenu();
            BeginNotificationFlash(new IslandNotification(
                AppId: "IslaDinamica.Update",
                AppName: "Isla Dinámica",
                Title: "Estás al día",
                Body: $"Versión {_updates.CurrentVersion}",
                CreatedAt: DateTimeOffset.Now,
                NativeId: 0,
                ArtworkBytes: null));
        }
        // If available, UpdateAvailable event already flashes the island.
    }

    public void OpenUpdateDownload()
    {
        var url = _pendingUpdate?.InstallerUrl ?? _pendingUpdate?.ReleaseUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore browser launch failures.
        }
    }

    public void OpenNotificationSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new NotificationSettingsWindow(_notifications, _notificationPrefs)
        {
            Owner = this
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    public void RequestUninstall()
    {
        if (!UninstallLauncher.TryLaunch())
        {
            BeginNotificationFlash(new IslandNotification(
                AppId: "IslaDinamica.Uninstall",
                AppName: "Isla Dinámica",
                Title: "Desinstalador no encontrado",
                Body: "Usá Configuración → Aplicaciones",
                CreatedAt: DateTimeOffset.Now,
                NativeId: 0,
                ArtworkBytes: null));
            return;
        }

        System.Windows.Application.Current.Shutdown();
    }

    private void RefreshUpdateMenu()
    {
        var available = _pendingUpdate?.IsAvailable == true
            || _updates.LastResult.IsAvailable;
        if (available && _pendingUpdate is null)
        {
            _pendingUpdate = _updates.LastResult;
        }

        var canOpen = available
            && (!string.IsNullOrWhiteSpace(_pendingUpdate?.InstallerUrl)
                || !string.IsNullOrWhiteSpace(_pendingUpdate?.ReleaseUrl));
        OpenUpdateMenuItem.IsEnabled = canOpen;
        OpenUpdateMenuItem.Header = canOpen
            ? $"Abrir descarga ({_pendingUpdate!.LatestVersion})"
            : "Abrir descarga de actualización";
        _tray.SetUpdateAvailable(canOpen, _pendingUpdate?.LatestVersion);
    }

    private void OnMediaChanged(object? sender, MediaSnapshot snapshot)
    {
        ApplySnapshot(snapshot);
    }

    private void OnWeatherChanged(object? sender, WeatherSnapshot snapshot)
    {
        ApplyWeather(snapshot);
    }

    private void OnNotificationReceived(object? sender, IslandNotification notification)
    {
        BeginNotificationFlash(notification);
    }

    private void ApplyWeather(WeatherSnapshot snapshot)
    {
        _weatherSnapshot = snapshot;
        if (_flashActive)
        {
            return;
        }

        RefreshCollapsedLabel();
        if (!_snapshot.HasSession)
        {
            RefreshIdlePresentation();
        }
    }

    private void BeginNotificationFlash(IslandNotification notification)
    {
        _flashNotification = notification;
        _flashActive = true;

        AppNameLabel.Text = notification.AppName;
        AppNameLabel.Visibility = Visibility.Visible;
        TitleLabel.Text = string.IsNullOrWhiteSpace(notification.Title) ? notification.AppName : notification.Title;
        ArtistLabel.Text = notification.Body;
        MediaControls.Visibility = Visibility.Collapsed;
        SetArtwork(notification.ArtworkBytes);
        CollapsedLabel.Text = TitleLabel.Text;

        Expand();
        _flashTimer.Stop();
        _flashTimer.Start();
    }

    private void OnFlashTimerTick(object? sender, EventArgs e)
    {
        _flashTimer.Stop();
        EndNotificationFlash();
    }

    private void EndNotificationFlash()
    {
        if (!_flashActive)
        {
            return;
        }

        _flashActive = false;
        _flashNotification = null;
        AppNameLabel.Visibility = Visibility.Collapsed;
        MediaControls.Visibility = Visibility.Visible;
        ApplySnapshot(_snapshot);

        if (!_isPinned && !_isHovering)
        {
            Collapse();
        }
    }

    private void ApplySnapshot(MediaSnapshot snapshot)
    {
        _snapshot = snapshot;

        if (_flashActive)
        {
            return;
        }

        if (snapshot.HasSession)
        {
            RefreshCollapsedLabel();
            AppNameLabel.Visibility = Visibility.Collapsed;
            MediaControls.Visibility = Visibility.Visible;
            TitleLabel.Text = string.IsNullOrWhiteSpace(snapshot.Title) ? "Reproduciendo" : snapshot.Title;
            ArtistLabel.Text = string.IsNullOrWhiteSpace(snapshot.Artist) ? " " : snapshot.Artist;
            PlayPauseButton.Content = snapshot.IsPlaying ? "⏸" : "▶";
            PreviousButton.IsEnabled = snapshot.CanSkipPrevious;
            PlayPauseButton.IsEnabled = snapshot.CanPlayPause;
            NextButton.IsEnabled = snapshot.CanSkipNext;
            SetArtwork(snapshot.ArtworkBytes);
            return;
        }

        RefreshIdlePresentation();
    }

    private void RefreshIdlePresentation()
    {
        RefreshCollapsedLabel();
        AppNameLabel.Visibility = Visibility.Collapsed;
        MediaControls.Visibility = Visibility.Collapsed;
        PreviousButton.IsEnabled = false;
        PlayPauseButton.IsEnabled = false;
        NextButton.IsEnabled = false;
        SetArtwork(null);

        if (_weatherSnapshot.HasData)
        {
            TitleLabel.Text = $"{_weatherSnapshot.TemperatureC:0}° {_weatherSnapshot.Condition}";
            ArtistLabel.Text = string.IsNullOrWhiteSpace(_weatherSnapshot.PlaceName)
                ? DateTime.Now.ToString("HH:mm")
                : $"{_weatherSnapshot.PlaceName} · {DateTime.Now:HH:mm}";
            return;
        }

        TitleLabel.Text = DateTime.Now.ToString("HH:mm");
        ArtistLabel.Text = DateTime.Now.ToString("dddd d MMMM");
    }

    private void SetArtwork(byte[]? bytes)
    {
        var image = ToImageSource(bytes);
        if (image is null)
        {
            CollapsedIcon.Source = null;
            ExpandedIcon.Source = null;
            CollapsedIconHost.Visibility = Visibility.Collapsed;
            ExpandedIconHost.Visibility = Visibility.Collapsed;
            return;
        }

        CollapsedIcon.Source = image;
        ExpandedIcon.Source = image;
        CollapsedIconHost.Visibility = Visibility.Visible;
        ExpandedIconHost.Visibility = Visibility.Visible;
    }

    private static ImageSource? ToImageSource(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            using var stream = new MemoryStream(bytes);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private void RefreshCollapsedLabel()
    {
        if (_flashActive && _flashNotification is not null)
        {
            CollapsedLabel.Text = string.IsNullOrWhiteSpace(_flashNotification.Title)
                ? _flashNotification.AppName
                : _flashNotification.Title;
            return;
        }

        // Collapsed pill always prefers weather so it stays visible while media plays.
        if (_weatherSnapshot.HasData)
        {
            CollapsedLabel.Text = _weatherSnapshot.CollapsedText;
            return;
        }

        if (_snapshot.HasSession && !string.IsNullOrWhiteSpace(_snapshot.Title))
        {
            CollapsedLabel.Text = _snapshot.Title;
            return;
        }

        CollapsedLabel.Text = DateTime.Now.ToString("HH:mm");
    }

    private void OnPillMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        SetHovering(true);
    }

    private void OnPillMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        SetHovering(false);
    }

    private void OnPillMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindAncestor<Button>(source) is not null)
        {
            return;
        }

        _isPinned = !_isPinned;
        if (_isPinned)
        {
            Expand();
        }
        else if (!_isHovering)
        {
            Collapse();
        }
    }

    private void OnOpenNotificationSettings(object sender, RoutedEventArgs e) =>
        OpenNotificationSettings();

    private void UpdateHoverState()
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        var screenPoint = new System.Windows.Point(cursor.X, cursor.Y);
        System.Windows.Point local;
        try
        {
            local = PointFromScreen(screenPoint);
        }
        catch
        {
            return;
        }

        var pillLeft = (WindowWidth - Pill.ActualWidth) / 2;
        var pillTop = PillTopMargin;
        var hovering = local.X >= pillLeft
            && local.X <= pillLeft + Pill.ActualWidth
            && local.Y >= pillTop
            && local.Y <= pillTop + Pill.ActualHeight;

        SetHovering(hovering);
    }

    private void SetHovering(bool hovering)
    {
        if (_isHovering == hovering)
        {
            return;
        }

        _isHovering = hovering;
        if (hovering)
        {
            Expand();
        }
        else if (!_isPinned && !_flashActive)
        {
            Collapse();
        }
        else if (!_isPinned && _flashActive && !_flashTimer.IsEnabled)
        {
            // Flash finished while hovering; collapse when the pointer leaves.
            EndNotificationFlash();
        }
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private async void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        await _media.TogglePlayPauseAsync();
    }

    private async void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        await _media.SkipPreviousAsync();
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        await _media.SkipNextAsync();
    }

    private void Expand()
    {
        if (_isExpanded)
        {
            return;
        }

        _isExpanded = true;
        _collapseStoryboard.Stop(this);
        _expandStoryboard.Begin(this, true);
    }

    private void Collapse()
    {
        if (!_isExpanded)
        {
            return;
        }

        _isExpanded = false;
        _expandStoryboard.Stop(this);
        _collapseStoryboard.Begin(this, true);
    }

    private void ApplyOverlayStyles(IntPtr hwnd)
    {
        if (_stylesApplied || hwnd == IntPtr.Zero)
        {
            return;
        }

        var exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlExStyle);
        exStyle |= NativeMethods.WsExToolWindow | NativeMethods.WsExNoActivate | NativeMethods.WsExTopMost;
        _ = NativeMethods.SetWindowLong(hwnd, NativeMethods.GwlExStyle, exStyle);
        _ = NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HwndTopMost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpShowWindow);
        _stylesApplied = true;
    }

    private void PositionOnActiveMonitor()
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            Left = (SystemParameters.WorkArea.Width - WindowWidth) / 2;
            Top = SystemParameters.WorkArea.Top;
            return;
        }

        var monitor = NativeMethods.MonitorFromPoint(cursor, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfoEx
        {
            Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfoEx>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            Left = (SystemParameters.WorkArea.Width - WindowWidth) / 2;
            Top = SystemParameters.WorkArea.Top;
            return;
        }

        var source = PresentationSource.FromVisual(this);
        var transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
        var workLeft = transform.Transform(new System.Windows.Point(info.Work.Left, info.Work.Top));
        var workRight = transform.Transform(new System.Windows.Point(info.Work.Right, info.Work.Bottom));
        var dipWidth = workRight.X - workLeft.X;

        Left = workLeft.X + ((dipWidth - WindowWidth) / 2);
        Top = workLeft.Y;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg is NativeMethods.WmDisplayChange or NativeMethods.WmDpiChanged)
        {
            PositionOnActiveMonitor();
            return IntPtr.Zero;
        }

        if (msg != NativeMethods.WmNcHitTest)
        {
            return IntPtr.Zero;
        }

        var screenX = (short)(lParam.ToInt64() & 0xFFFF);
        var screenY = (short)((lParam.ToInt64() >> 16) & 0xFFFF);
        var point = PointFromScreen(new System.Windows.Point(screenX, screenY));

        var pillLeft = (WindowWidth - Pill.Width) / 2;
        var pillTop = PillTopMargin;
        var pillRight = pillLeft + Pill.Width;
        var pillBottom = pillTop + Pill.Height;

        if (point.X >= pillLeft && point.X <= pillRight && point.Y >= pillTop && point.Y <= pillBottom)
        {
            return IntPtr.Zero;
        }

        handled = true;
        return new IntPtr(NativeMethods.HtTransparent);
    }
}
