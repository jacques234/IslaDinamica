using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class NotificationPreferencesStoreTests
{
    [Fact]
    public void IsEnabled_defaults_to_true_for_unknown_app()
    {
        var path = NewTempPath();
        var store = new NotificationPreferencesStore(path);

        Assert.True(store.IsEnabled("Unknown.App"));
    }

    [Fact]
    public void RememberApp_then_disable_persists_across_reload()
    {
        var path = NewTempPath();
        var store = new NotificationPreferencesStore(path);

        store.RememberApp("App.One", "One");
        Assert.True(store.IsEnabled("App.One"));

        store.SetEnabled("App.One", "One", enabled: false);
        Assert.False(store.IsEnabled("App.One"));

        var reloaded = new NotificationPreferencesStore(path);
        Assert.False(reloaded.IsEnabled("App.One"));
        Assert.Contains(reloaded.List(), p => p.AppId == "App.One" && p.AppName == "One" && !p.Enabled);
    }

    [Fact]
    public void SetEnabled_creates_entry_when_missing()
    {
        var path = NewTempPath();
        var store = new NotificationPreferencesStore(path);

        store.SetEnabled("App.Two", "Two", enabled: false);

        Assert.False(store.IsEnabled("App.Two"));
        Assert.Single(store.List());
    }

    private static string NewTempPath()
    {
        return Path.Combine(Path.GetTempPath(), "IslaDinamicaTests", Guid.NewGuid().ToString("N"), "prefs.json");
    }
}
