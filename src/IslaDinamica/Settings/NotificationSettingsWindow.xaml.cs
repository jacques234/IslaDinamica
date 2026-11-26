using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using IslaDinamica.Services;
using Windows.UI.Notifications.Management;

namespace IslaDinamica.Settings;

public partial class NotificationSettingsWindow : Window
{
    private readonly NotificationListenerService _notifications;
    private readonly NotificationPreferencesStore _store;
    private readonly ObservableCollection<AppPreferenceItem> _items = [];

    public NotificationSettingsWindow(
        NotificationListenerService notifications,
        NotificationPreferencesStore store)
    {
        InitializeComponent();
        _notifications = notifications;
        _store = store;
        AppsList.ItemsSource = _items;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RefreshAccessStatus();
        ReloadApps();
    }

    private async void OnRequestAccessClick(object sender, RoutedEventArgs e)
    {
        var status = _notifications.GetAccessStatus();
        if (status == UserNotificationListenerAccessStatus.Denied)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "ms-settings:privacy-notifications",
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore if Settings cannot be opened.
            }

            RefreshAccessStatus();
            return;
        }

        await _notifications.RequestAccessAsync();
        RefreshAccessStatus();
    }

    private void OnAppToggle(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: AppPreferenceItem item })
        {
            return;
        }

        _store.SetEnabled(item.AppId, item.AppName, item.Enabled);
    }

    private void RefreshAccessStatus()
    {
        var status = _notifications.GetAccessStatus();
        AccessStatusText.Text = status switch
        {
            UserNotificationListenerAccessStatus.Allowed => "Permiso: concedido. La isla puede leer toasts de Windows.",
            UserNotificationListenerAccessStatus.Denied => "Permiso: denegado. Abrí Configuración de Windows para habilitarlo.",
            _ => "Permiso: sin definir. Tocá «Pedir permiso» para continuar."
        };

        RequestAccessButton.Content = status == UserNotificationListenerAccessStatus.Denied
            ? "Abrir Configuración"
            : "Pedir permiso";
    }

    private void ReloadApps()
    {
        _items.Clear();
        foreach (var pref in _store.List())
        {
            _items.Add(new AppPreferenceItem(pref.AppId, pref.AppName, pref.Enabled));
        }
    }

    private sealed class AppPreferenceItem : INotifyPropertyChanged
    {
        private bool _enabled;

        public AppPreferenceItem(string appId, string appName, bool enabled)
        {
            AppId = appId;
            AppName = appName;
            _enabled = enabled;
        }

        public string AppId { get; }
        public string AppName { get; }

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled == value)
                {
                    return;
                }

                _enabled = value;
                OnPropertyChanged();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
