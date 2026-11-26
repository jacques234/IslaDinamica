using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace IslaDinamica.Services;

public sealed class NotificationListenerService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly NotificationPreferencesStore _store;
    private readonly HashSet<uint> _seenIds = [];
    private readonly DispatcherTimer _pollTimer;

    private UserNotificationListener? _listener;
    private bool _usingEvents;
    private bool _started;
    private bool _disposed;

    public NotificationListenerService(Dispatcher dispatcher, NotificationPreferencesStore store)
    {
        _dispatcher = dispatcher;
        _store = store;
        _pollTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _pollTimer.Tick += OnPollTick;
    }

    public event EventHandler<IslandNotification>? Received;

    public UserNotificationListenerAccessStatus AccessStatus { get; private set; }
        = UserNotificationListenerAccessStatus.Unspecified;

    public async Task StartAsync()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;

        try
        {
            _listener = UserNotificationListener.Current;
            AccessStatus = await _listener.RequestAccessAsync();
            if (AccessStatus != UserNotificationListenerAccessStatus.Allowed)
            {
                return;
            }

            await SeedSeenIdsAsync().ConfigureAwait(true);

            if (TrySubscribeToChanges())
            {
                _usingEvents = true;
                return;
            }

            _pollTimer.Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NotificationListenerService.StartAsync failed: {ex.Message}");
            AccessStatus = UserNotificationListenerAccessStatus.Denied;
        }
    }

    public async Task<UserNotificationListenerAccessStatus> RequestAccessAsync()
    {
        _listener ??= UserNotificationListener.Current;
        AccessStatus = await _listener.RequestAccessAsync();
        if (AccessStatus == UserNotificationListenerAccessStatus.Allowed && _started && !_usingEvents && !_pollTimer.IsEnabled)
        {
            await SeedSeenIdsAsync().ConfigureAwait(true);
            if (!TrySubscribeToChanges())
            {
                _pollTimer.Start();
            }
        }

        return AccessStatus;
    }

    public UserNotificationListenerAccessStatus GetAccessStatus()
    {
        try
        {
            _listener ??= UserNotificationListener.Current;
            AccessStatus = _listener.GetAccessStatus();
        }
        catch
        {
            // Keep last known status.
        }

        return AccessStatus;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pollTimer.Stop();
        _pollTimer.Tick -= OnPollTick;

        if (_listener is not null && _usingEvents)
        {
            try
            {
                _listener.NotificationChanged -= OnNotificationChanged;
            }
            catch
            {
                // Ignore unsubscribe failures on unpackaged hosts.
            }
        }

        _listener = null;
    }

    private async void OnPollTick(object? sender, EventArgs e)
    {
        await PollAsync().ConfigureAwait(true);
    }

    private bool TrySubscribeToChanges()
    {
        if (_listener is null)
        {
            return false;
        }

        try
        {
            _listener.NotificationChanged += OnNotificationChanged;
            return true;
        }
        catch (COMException ex)
        {
            Debug.WriteLine($"NotificationChanged unavailable, polling instead: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NotificationChanged unavailable, polling instead: {ex.Message}");
            return false;
        }
    }

    private void OnNotificationChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
    {
        _ = _dispatcher.InvokeAsync(async () =>
        {
            if (args.ChangeKind == UserNotificationChangedKind.Added)
            {
                await EmitFromIdAsync(args.UserNotificationId).ConfigureAwait(true);
            }
            else if (args.ChangeKind == UserNotificationChangedKind.Removed)
            {
                _seenIds.Remove(args.UserNotificationId);
            }
        });
    }

    private async Task SeedSeenIdsAsync()
    {
        if (_listener is null)
        {
            return;
        }

        try
        {
            var existing = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            foreach (var item in existing)
            {
                _seenIds.Add(item.Id);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SeedSeenIdsAsync failed: {ex.Message}");
        }
    }

    private async Task PollAsync()
    {
        if (_listener is null || AccessStatus != UserNotificationListenerAccessStatus.Allowed)
        {
            return;
        }

        try
        {
            var current = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            var currentIds = new HashSet<uint>();
            foreach (var item in current.OrderBy(static n => n.CreationTime))
            {
                currentIds.Add(item.Id);
                if (_seenIds.Add(item.Id))
                {
                    await EmitIfAllowedAsync(item).ConfigureAwait(true);
                }
            }

            _seenIds.RemoveWhere(id => !currentIds.Contains(id));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"PollAsync failed: {ex.Message}");
        }
    }

    private async Task EmitFromIdAsync(uint id)
    {
        if (_listener is null || !_seenIds.Add(id))
        {
            return;
        }

        try
        {
            var all = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
            var match = all.FirstOrDefault(n => n.Id == id);
            if (match is not null)
            {
                await EmitIfAllowedAsync(match).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"EmitFromIdAsync failed: {ex.Message}");
        }
    }

    private async Task EmitIfAllowedAsync(UserNotification notification)
    {
        var mapped = await MapAsync(notification).ConfigureAwait(true);
        if (mapped is null)
        {
            return;
        }

        if (!NotificationToastMapper.ShouldEmit(mapped, _store))
        {
            return;
        }

        Received?.Invoke(this, mapped);
    }

    private static async Task<IslandNotification?> MapAsync(UserNotification notification)
    {
        try
        {
            var appInfo = notification.AppInfo;
            var appId = appInfo?.AppUserModelId ?? string.Empty;
            var appName = appInfo?.DisplayInfo?.DisplayName ?? appId;
            var texts = new List<string>();

            var binding = notification.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
            if (binding is not null)
            {
                foreach (var element in binding.GetTextElements())
                {
                    if (!string.IsNullOrWhiteSpace(element.Text))
                    {
                        texts.Add(element.Text);
                    }
                }
            }

            var artwork = await AppIconLoader.LoadAsync(appId, appInfo).ConfigureAwait(false);

            return NotificationToastMapper.TryCreate(
                appId,
                appName,
                texts,
                notification.CreationTime,
                notification.Id,
                artwork);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Map failed: {ex.Message}");
            return null;
        }
    }
}
