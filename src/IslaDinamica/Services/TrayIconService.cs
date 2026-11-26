using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace IslaDinamica.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _openUpdateItem;
    private bool _disposed;

    public TrayIconService()
    {
        _openUpdateItem = new ToolStripMenuItem("Abrir descarga de actualización")
        {
            Enabled = false
        };
        _openUpdateItem.Click += (_, _) => OpenUpdateRequested?.Invoke(this, EventArgs.Empty);

        var menu = new ContextMenuStrip();
        menu.Items.Add(CreateItem("Ajustes de notificaciones…", () => SettingsRequested?.Invoke(this, EventArgs.Empty)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(CreateItem("Buscar actualizaciones", () => CheckUpdatesRequested?.Invoke(this, EventArgs.Empty)));
        menu.Items.Add(_openUpdateItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(CreateItem("Desinstalar…", () => UninstallRequested?.Invoke(this, EventArgs.Empty)));
        menu.Items.Add(CreateItem("Salir", () => ExitRequested?.Invoke(this, EventArgs.Empty)));

        _notifyIcon = new NotifyIcon
        {
            Text = "Isla Dinámica",
            Icon = LoadIcon(),
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? SettingsRequested;
    public event EventHandler? CheckUpdatesRequested;
    public event EventHandler? OpenUpdateRequested;
    public event EventHandler? UninstallRequested;
    public event EventHandler? ExitRequested;

    public void SetUpdateAvailable(bool available, string? latestVersion)
    {
        _openUpdateItem.Enabled = available;
        _openUpdateItem.Text = available && !string.IsNullOrWhiteSpace(latestVersion)
            ? $"Abrir descarga ({latestVersion})"
            : "Abrir descarga de actualización";
    }

    public void ShowBalloon(string title, string text)
    {
        try
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = text;
            _notifyIcon.ShowBalloonTip(4000);
        }
        catch
        {
            // Ignore balloon failures on locked desktops.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private static ToolStripMenuItem CreateItem(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) =>
        {
            if (Application.Current?.Dispatcher is { } dispatcher)
            {
                dispatcher.BeginInvoke(action);
            }
            else
            {
                action();
            }
        };
        return item;
    }

    private static Icon LoadIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(path))
        {
            return new Icon(path);
        }

        return SystemIcons.Application;
    }
}
