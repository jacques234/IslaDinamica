using System.Globalization;

namespace IslaDinamica.Services;

public sealed record SystemStatsSnapshot(
    double CpuPercent,
    ulong RamUsedBytes,
    ulong RamTotalBytes,
    double DiskUsedPercent,
    string DiskRoot,
    bool IsAvailable)
{
    public static SystemStatsSnapshot Empty { get; } = new(0, 0, 0, 0, string.Empty, false);

    public SystemLoadLevel CpuLevel => SystemStatsThresholds.FromPercent(CpuPercent);

    public SystemLoadLevel RamLevel
    {
        get
        {
            if (RamTotalBytes == 0)
            {
                return SystemLoadLevel.Normal;
            }

            return SystemStatsThresholds.FromPercent(RamUsedBytes * 100.0 / RamTotalBytes);
        }
    }

    public SystemLoadLevel DiskLevel => SystemStatsThresholds.FromPercent(DiskUsedPercent);

    public SystemLoadLevel OverallLevel =>
        SystemStatsThresholds.Worst(CpuLevel, RamLevel, DiskLevel);

    public double RamUsedPercent =>
        RamTotalBytes == 0 ? 0 : RamUsedBytes * 100.0 / RamTotalBytes;

    public string CpuText =>
        IsAvailable
            ? $"CPU {CpuPercent.ToString("0", CultureInfo.InvariantCulture)}%"
            : "CPU —";

    public string RamText
    {
        get
        {
            if (!IsAvailable || RamTotalBytes == 0)
            {
                return "RAM —";
            }

            return $"RAM {FormatGib(RamUsedBytes)}/{FormatGib(RamTotalBytes)} GB";
        }
    }

    public string DiskText
    {
        get
        {
            if (!IsAvailable || string.IsNullOrWhiteSpace(DiskRoot))
            {
                return "Disco —";
            }

            var root = DiskRoot.TrimEnd('\\', '/');
            return $"Disco {root} {DiskUsedPercent.ToString("0", CultureInfo.InvariantCulture)}%";
        }
    }

    private static string FormatGib(ulong bytes)
    {
        var gib = bytes / (1024d * 1024d * 1024d);
        return gib < 10
            ? gib.ToString("0.0", CultureInfo.InvariantCulture)
            : gib.ToString("0", CultureInfo.InvariantCulture);
    }
}
