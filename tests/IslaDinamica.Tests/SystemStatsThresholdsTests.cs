using IslaDinamica.Services;

namespace IslaDinamica.Tests;

public class SystemStatsThresholdsTests
{
    [Theory]
    [InlineData(0, SystemLoadLevel.Normal)]
    [InlineData(69.9, SystemLoadLevel.Normal)]
    [InlineData(70, SystemLoadLevel.Elevated)]
    [InlineData(89.9, SystemLoadLevel.Elevated)]
    [InlineData(90, SystemLoadLevel.Critical)]
    [InlineData(100, SystemLoadLevel.Critical)]
    public void FromPercent_maps_thresholds(double percent, SystemLoadLevel expected)
    {
        Assert.Equal(expected, SystemStatsThresholds.FromPercent(percent));
    }

    [Fact]
    public void Worst_returns_highest_level()
    {
        Assert.Equal(
            SystemLoadLevel.Critical,
            SystemStatsThresholds.Worst(
                SystemLoadLevel.Normal,
                SystemLoadLevel.Critical,
                SystemLoadLevel.Elevated));
    }

    [Fact]
    public void Snapshot_formats_and_levels()
    {
        var snapshot = new SystemStatsSnapshot(
            CpuPercent: 92,
            RamUsedBytes: 8UL * 1024 * 1024 * 1024,
            RamTotalBytes: 16UL * 1024 * 1024 * 1024,
            DiskUsedPercent: 71,
            DiskRoot: @"C:\",
            IsAvailable: true);

        Assert.Equal(SystemLoadLevel.Critical, snapshot.CpuLevel);
        Assert.Equal(SystemLoadLevel.Normal, snapshot.RamLevel);
        Assert.Equal(SystemLoadLevel.Elevated, snapshot.DiskLevel);
        Assert.Equal(SystemLoadLevel.Critical, snapshot.OverallLevel);
        Assert.Equal("CPU 92%", snapshot.CpuText);
        Assert.Equal("RAM 8.0/16 GB", snapshot.RamText);
        Assert.Equal("Disco C: 71%", snapshot.DiskText);
    }
}
