namespace IslaDinamica.Services;

public sealed record IslandNotification(
    string AppId,
    string AppName,
    string Title,
    string Body,
    DateTimeOffset CreatedAt,
    uint NativeId);
