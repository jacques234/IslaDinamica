namespace IslaDinamica.Services;

public sealed record IslandNotification(
    string AppId,
    string AppName,
    string Title,
    string Body,
    DateTimeOffset CreatedAt,
    uint NativeId,
    byte[]? ArtworkBytes)
{
    public IslandNotification(
        string AppId,
        string AppName,
        string Title,
        string Body,
        DateTimeOffset CreatedAt,
        uint NativeId)
        : this(AppId, AppName, Title, Body, CreatedAt, NativeId, null)
    {
    }
}
