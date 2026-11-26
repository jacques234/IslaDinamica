using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using IslaDinamica.Native;
using IslaDinamica.Services;

namespace IslaDinamica.Overlay;

public partial class IslandWindow : Window
{
    private const double CollapsedWidth = 128;
    private const double CollapsedHeight = 36;
    private const double ExpandedWidth = 380;
    private const double ExpandedHeight = 88;
    private const double WindowWidth = 440;
    private const double WindowHeight = 140;
    private const double PillTopMargin = 10;

    private readonly MediaSessionService _media;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _hoverTimer;
    private readonly Storyboard _expandStoryboard;
    private readonly Storyboard _collapseStoryboard;

    private bool _isExpanded;
    private bool _isPinned;
    private bool _isHovering;
    private bool _stylesApplied;
    private HwndSource? _hwndSource;
    private MediaSnapshot _snapshot = MediaSnapshot.Empty;

    public IslandWindow(MediaSessionService media)
    {
        InitializeComponent();

        _media = media;
        _media.Changed += OnMediaChanged;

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

        // WS_EX_NOACTIVATE overlays often miss WPF MouseEnter; poll the cursor instead.
        _hoverTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(32)
        };
        _hoverTimer.Tick += (_, _) => UpdateHoverState();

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
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _clockTimer.Stop();
        _hoverTimer.Stop();
        _media.Changed -= OnMediaChanged;
        _hwndSource?.RemoveHook(WndProc);
        _media.Dispose();
    }

    private void OnMediaChanged(object? sender, MediaSnapshot snapshot)
    {
        ApplySnapshot(snapshot);
    }

    private void ApplySnapshot(MediaSnapshot snapshot)
    {
        _snapshot = snapshot;
        RefreshCollapsedLabel();

        if (snapshot.HasSession)
        {
            TitleLabel.Text = string.IsNullOrWhiteSpace(snapshot.Title) ? "Reproduciendo" : snapshot.Title;
            ArtistLabel.Text = string.IsNullOrWhiteSpace(snapshot.Artist) ? " " : snapshot.Artist;
            PlayPauseButton.Content = snapshot.IsPlaying ? "⏸" : "▶";
        }
        else
        {
            TitleLabel.Text = DateTime.Now.ToString("HH:mm");
            ArtistLabel.Text = DateTime.Now.ToString("dddd d MMMM");
            PlayPauseButton.Content = "▶";
        }

        PreviousButton.IsEnabled = snapshot.CanSkipPrevious;
        PlayPauseButton.IsEnabled = snapshot.CanPlayPause;
        NextButton.IsEnabled = snapshot.CanSkipNext;
    }

    private void RefreshCollapsedLabel()
    {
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
        else if (!_isPinned)
        {
            Collapse();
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

        var workWidth = info.Work.Right - info.Work.Left;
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
            // Let WPF hit-test the pill so MouseEnter/Leave and controls keep working.
            return IntPtr.Zero;
        }

        handled = true;
        return new IntPtr(NativeMethods.HtTransparent);
    }
}
