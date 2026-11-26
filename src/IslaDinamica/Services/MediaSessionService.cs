using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Threading;
using Windows.ApplicationModel;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace IslaDinamica.Services;

public sealed class MediaSessionService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private bool _disposed;

    public MediaSessionService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public event EventHandler<MediaSnapshot>? Changed;

    public MediaSnapshot Current { get; private set; } = MediaSnapshot.Empty;

    public async Task StartAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.CurrentSessionChanged += OnCurrentSessionChanged;
        AttachSession(_manager.GetCurrentSession());
        await PublishAsync();
    }

    public async Task TogglePlayPauseAsync()
    {
        if (_session is null)
        {
            return;
        }

        var playback = _session.GetPlaybackInfo();
        if (playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            await _session.TryPauseAsync();
        }
        else
        {
            await _session.TryPlayAsync();
        }
    }

    public async Task SkipNextAsync()
    {
        if (_session is null)
        {
            return;
        }

        await _session.TrySkipNextAsync();
    }

    public async Task SkipPreviousAsync()
    {
        if (_session is null)
        {
            return;
        }

        await _session.TrySkipPreviousAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DetachSession();

        if (_manager is not null)
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
            _manager = null;
        }
    }

    private void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender,
        CurrentSessionChangedEventArgs args)
    {
        _ = _dispatcher.InvokeAsync(async () =>
        {
            AttachSession(sender.GetCurrentSession());
            await PublishAsync();
        });
    }

    private void AttachSession(GlobalSystemMediaTransportControlsSession? session)
    {
        DetachSession();
        _session = session;

        if (_session is null)
        {
            return;
        }

        _session.MediaPropertiesChanged += OnSessionChanged;
        _session.PlaybackInfoChanged += OnSessionChanged;
    }

    private void DetachSession()
    {
        if (_session is null)
        {
            return;
        }

        _session.MediaPropertiesChanged -= OnSessionChanged;
        _session.PlaybackInfoChanged -= OnSessionChanged;
        _session = null;
    }

    private void OnSessionChanged(
        GlobalSystemMediaTransportControlsSession sender,
        object args)
    {
        _ = _dispatcher.InvokeAsync(PublishAsync);
    }

    private async Task PublishAsync()
    {
        Current = await CaptureAsync();
        Changed?.Invoke(this, Current);
    }

    private async Task<MediaSnapshot> CaptureAsync()
    {
        if (_session is null)
        {
            return MediaSnapshot.Empty;
        }

        try
        {
            var properties = await _session.TryGetMediaPropertiesAsync();
            var playback = _session.GetPlaybackInfo();
            var controls = playback.Controls;
            var artwork = await LoadArtworkAsync(_session, properties);

            return new MediaSnapshot(
                HasSession: true,
                Title: properties?.Title?.Trim() ?? string.Empty,
                Artist: properties?.Artist?.Trim() ?? string.Empty,
                IsPlaying: playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                CanPlayPause: controls.IsPlayEnabled || controls.IsPauseEnabled,
                CanSkipNext: controls.IsNextEnabled,
                CanSkipPrevious: controls.IsPreviousEnabled,
                ArtworkBytes: artwork);
        }
        catch
        {
            return MediaSnapshot.Empty;
        }
    }

    private static async Task<byte[]?> LoadArtworkAsync(
        GlobalSystemMediaTransportControlsSession session,
        GlobalSystemMediaTransportControlsSessionMediaProperties? properties)
    {
        try
        {
            if (properties?.Thumbnail is not null)
            {
                var bytes = await ReadRefStreamAsync(properties.Thumbnail).ConfigureAwait(false);
                if (bytes is { Length: > 0 })
                {
                    return bytes;
                }
            }
        }
        catch
        {
            // Fall through to app logo.
        }

        try
        {
            var aumid = session.SourceAppUserModelId;
            if (string.IsNullOrWhiteSpace(aumid))
            {
                return null;
            }

            AppInfo? appInfo = null;
            try
            {
                appInfo = AppInfo.GetFromAppUserModelId(aumid);
            }
            catch
            {
                // Shell fallback still works with AUMID alone.
            }

            return await AppIconLoader.LoadAsync(aumid, appInfo).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadRefStreamAsync(IRandomAccessStreamReference reference)
    {
        using var stream = await reference.OpenReadAsync();
        if (stream.Size == 0 || stream.Size > 2_000_000)
        {
            return null;
        }

        var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync((uint)stream.Size);
        var buffer = new byte[stream.Size];
        reader.ReadBytes(buffer);
        reader.Dispose();
        return buffer;
    }
}
