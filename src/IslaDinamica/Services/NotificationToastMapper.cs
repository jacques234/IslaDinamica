namespace IslaDinamica.Services;

public static class NotificationToastMapper
{
    public static IslandNotification? TryCreate(
        string appId,
        string appName,
        IReadOnlyList<string> textLines,
        DateTimeOffset createdAt,
        uint nativeId,
        byte[]? artworkBytes = null)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return null;
        }

        var title = textLines.Count > 0 ? textLines[0].Trim() : string.Empty;
        var body = textLines.Count > 1
            ? string.Join(" ", textLines.Skip(1).Select(static line => line.Trim()).Where(static line => line.Length > 0))
            : string.Empty;

        if (title.Length == 0 && body.Length == 0)
        {
            title = string.IsNullOrWhiteSpace(appName) ? "Notificación" : appName;
        }

        return new IslandNotification(
            AppId: appId.Trim(),
            AppName: string.IsNullOrWhiteSpace(appName) ? appId.Trim() : appName.Trim(),
            Title: title,
            Body: body,
            CreatedAt: createdAt,
            NativeId: nativeId,
            ArtworkBytes: artworkBytes);
    }

    public static bool ShouldEmit(IslandNotification notification, NotificationPreferencesStore store)
    {
        store.RememberApp(notification.AppId, notification.AppName);
        return store.IsEnabled(notification.AppId);
    }
}
