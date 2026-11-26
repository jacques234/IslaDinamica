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
        var window = new IslandWindow(_media);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _media?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
