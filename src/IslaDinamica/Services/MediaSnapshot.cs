namespace IslaDinamica.Services;

public sealed record MediaSnapshot(
    bool HasSession,
    string Title,
    string Artist,
    bool IsPlaying,
    bool CanPlayPause,
    bool CanSkipNext,
    bool CanSkipPrevious,
    byte[]? ArtworkBytes)
{
    public static MediaSnapshot Empty { get; } = new(
        HasSession: false,
        Title: string.Empty,
        Artist: string.Empty,
        IsPlaying: false,
        CanPlayPause: false,
        CanSkipNext: false,
        CanSkipPrevious: false,
        ArtworkBytes: null);
}
