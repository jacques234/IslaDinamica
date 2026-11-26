using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace IslaDinamica.Services;

public sealed class SystemStatsService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private bool _started;
    private bool _disposed;
    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private bool _hasPreviousCpuSample;

    public SystemStatsService(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _timer.Tick += (_, _) => Sample();
    }

    public event EventHandler<SystemStatsSnapshot>? Changed;

    public SystemStatsSnapshot Current { get; private set; } = SystemStatsSnapshot.Empty;

    public void Start()
    {
        if (_started || _disposed)
        {
            return;
        }

        _started = true;
        Sample();
        _timer.Start();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
    }

    private void Sample()
    {
        try
        {
            var cpu = SampleCpuPercent();
            var (ramUsed, ramTotal) = SampleRam();
            var (diskUsedPercent, diskRoot) = SampleSystemDisk();

            Publish(new SystemStatsSnapshot(
                CpuPercent: cpu,
                RamUsedBytes: ramUsed,
                RamTotalBytes: ramTotal,
                DiskUsedPercent: diskUsedPercent,
                DiskRoot: diskRoot,
                IsAvailable: true));
        }
        catch
        {
            Publish(SystemStatsSnapshot.Empty);
        }
    }

    private double SampleCpuPercent()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return Current.CpuPercent;
        }

        var idle = ToUInt64(idleTime);
        var kernel = ToUInt64(kernelTime);
        var user = ToUInt64(userTime);

        if (!_hasPreviousCpuSample)
        {
            _previousIdle = idle;
            _previousKernel = kernel;
            _previousUser = user;
            _hasPreviousCpuSample = true;
            return 0;
        }

        var idleDelta = idle - _previousIdle;
        var kernelDelta = kernel - _previousKernel;
        var userDelta = user - _previousUser;
        var totalDelta = kernelDelta + userDelta;

        _previousIdle = idle;
        _previousKernel = kernel;
        _previousUser = user;

        if (totalDelta == 0)
        {
            return Current.CpuPercent;
        }

        // Kernel time includes idle time on Windows.
        var busy = totalDelta - idleDelta;
        var percent = busy * 100.0 / totalDelta;
        return Math.Clamp(percent, 0, 100);
    }

    private static (ulong Used, ulong Total) SampleRam()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0)
        {
            return (0, 0);
        }

        var used = status.TotalPhys - status.AvailPhys;
        return (used, status.TotalPhys);
    }

    private static (double UsedPercent, string Root) SampleSystemDisk()
    {
        var root = Path.GetPathRoot(Environment.SystemDirectory);
        if (string.IsNullOrWhiteSpace(root))
        {
            return (0, string.Empty);
        }

        var drive = new DriveInfo(root);
        if (!drive.IsReady || drive.TotalSize <= 0)
        {
            return (0, root);
        }

        var used = drive.TotalSize - drive.AvailableFreeSpace;
        var percent = used * 100.0 / drive.TotalSize;
        return (Math.Clamp(percent, 0, 100), root);
    }

    private void Publish(SystemStatsSnapshot snapshot)
    {
        void Apply()
        {
            Current = snapshot;
            Changed?.Invoke(this, snapshot);
        }

        if (_dispatcher.CheckAccess())
        {
            Apply();
        }
        else
        {
            _dispatcher.Invoke(Apply);
        }
    }

    private static ulong ToUInt64(FileTime time) =>
        ((ulong)time.HighDateTime << 32) | time.LowDateTime;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FileTime idleTime,
        out FileTime kernelTime,
        out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
