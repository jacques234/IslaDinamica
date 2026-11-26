namespace IslaDinamica.Services;

public sealed record UpdateInfo(
    bool IsAvailable,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseUrl,
    string? InstallerUrl,
    string ReleaseName)
{
    public static UpdateInfo None(string currentVersion) => new(
        IsAvailable: false,
        CurrentVersion: currentVersion,
        LatestVersion: currentVersion,
        ReleaseUrl: string.Empty,
        InstallerUrl: null,
        ReleaseName: string.Empty);
}
