using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class NotificationToastMapperTests
{
    [Fact]
    public void TryCreate_maps_title_and_body()
    {
        var mapped = NotificationToastMapper.TryCreate(
            "App.X",
            "X",
            ["Hola", "mundo", "extra"],
            DateTimeOffset.UnixEpoch,
            7);

        Assert.NotNull(mapped);
        Assert.Equal("Hola", mapped!.Title);
        Assert.Equal("mundo extra", mapped.Body);
        Assert.Equal(7u, mapped.NativeId);
    }

    [Fact]
    public void ShouldEmit_false_when_app_disabled()
    {
        var path = Path.Combine(Path.GetTempPath(), "IslaDinamicaTests", Guid.NewGuid().ToString("N"), "prefs.json");
        var store = new NotificationPreferencesStore(path);
        var notification = NotificationToastMapper.TryCreate(
            "App.Y",
            "Y",
            ["Titulo"],
            DateTimeOffset.UtcNow,
            1)!;

        store.SetEnabled("App.Y", "Y", enabled: false);

        Assert.False(NotificationToastMapper.ShouldEmit(notification, store));
    }

    [Fact]
    public void ShouldEmit_true_and_remembers_new_app()
    {
        var path = Path.Combine(Path.GetTempPath(), "IslaDinamicaTests", Guid.NewGuid().ToString("N"), "prefs.json");
        var store = new NotificationPreferencesStore(path);
        var notification = NotificationToastMapper.TryCreate(
            "App.Z",
            "Zed",
            ["Ping"],
            DateTimeOffset.UtcNow,
            2)!;

        Assert.True(NotificationToastMapper.ShouldEmit(notification, store));
        Assert.Contains(store.List(), p => p.AppId == "App.Z" && p.Enabled);
    }
}
