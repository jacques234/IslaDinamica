namespace IslaDinamica.Services;

public sealed record AppPreference(string AppId, string AppName, bool Enabled);

public sealed class NotificationPreferences
{
    public Dictionary<string, AppPreferenceEntry> Apps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class AppPreferenceEntry
{
    public string AppName { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}
