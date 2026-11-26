using System.IO;
using System.Text.Json;

namespace IslaDinamica.Services;

public sealed class NotificationPreferencesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _filePath;
    private readonly object _gate = new();
    private NotificationPreferences _prefs = new();

    public NotificationPreferencesStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslaDinamica",
            "notification-preferences.json");
        Load();
    }

    public bool IsEnabled(string appId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        lock (_gate)
        {
            return !_prefs.Apps.TryGetValue(appId, out var entry) || entry.Enabled;
        }
    }

    public void RememberApp(string appId, string appName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        lock (_gate)
        {
            if (_prefs.Apps.TryGetValue(appId, out var existing))
            {
                if (!string.IsNullOrWhiteSpace(appName) && existing.AppName != appName)
                {
                    existing.AppName = appName;
                    Save_NoLock();
                }

                return;
            }

            _prefs.Apps[appId] = new AppPreferenceEntry
            {
                AppName = string.IsNullOrWhiteSpace(appName) ? appId : appName,
                Enabled = true
            };
            Save_NoLock();
        }
    }

    public void SetEnabled(string appId, string appName, bool enabled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        lock (_gate)
        {
            if (!_prefs.Apps.TryGetValue(appId, out var entry))
            {
                entry = new AppPreferenceEntry
                {
                    AppName = string.IsNullOrWhiteSpace(appName) ? appId : appName,
                    Enabled = enabled
                };
                _prefs.Apps[appId] = entry;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(appName))
                {
                    entry.AppName = appName;
                }

                entry.Enabled = enabled;
            }

            Save_NoLock();
        }
    }

    public IReadOnlyList<AppPreference> List()
    {
        lock (_gate)
        {
            return _prefs.Apps
                .OrderBy(static pair => pair.Value.AppName, StringComparer.CurrentCultureIgnoreCase)
                .Select(pair => new AppPreference(pair.Key, pair.Value.AppName, pair.Value.Enabled))
                .ToList();
        }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            var json = File.ReadAllText(_filePath);
            var loaded = JsonSerializer.Deserialize<NotificationPreferences>(json, JsonOptions);
            if (loaded is not null)
            {
                _prefs = loaded;
            }
        }
        catch
        {
            _prefs = new NotificationPreferences();
        }
    }

    private void Save_NoLock()
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(_prefs, JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
