using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IWebClassroom.Server.Services;

public sealed class ServerMetricsService(AgentRegistry agents, LessonRegistry lessons)
{
    private readonly object _sync = new();
    private DateTimeOffset _lastSampleAt = DateTimeOffset.UtcNow;
    private TimeSpan _lastProcessCpu = Process.GetCurrentProcess().TotalProcessorTime;
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;

    public ServerMetricsSnapshot Snapshot()
    {
        lock (_sync)
        {
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            var now = DateTimeOffset.UtcNow;
            var elapsed = Math.Max(0.001, (now - _lastSampleAt).TotalSeconds);
            var processCpu = Math.Clamp(
                (process.TotalProcessorTime - _lastProcessCpu).TotalSeconds /
                elapsed / Math.Max(1, Environment.ProcessorCount) * 100d,
                0d,
                100d);
            _lastProcessCpu = process.TotalProcessorTime;
            _lastSampleAt = now;

            var systemCpu = ReadSystemCpu();
            var (totalMemory, availableMemory) = ReadMemory();
            var usedMemory = totalMemory > availableMemory ? totalMemory - availableMemory : 0;
            var agentSnapshot = agents.List();
            return new ServerMetricsSnapshot(
                Math.Round(systemCpu, 1),
                Math.Round(processCpu, 1),
                usedMemory,
                totalMemory,
                totalMemory == 0 ? 0 : Math.Round(usedMemory * 100d / totalMemory, 1),
                process.WorkingSet64,
                process.PrivateMemorySize64,
                GC.GetTotalMemory(false),
                process.Threads.Count,
                Math.Max(0, (long)(now - new DateTimeOffset(process.StartTime.ToUniversalTime())).TotalSeconds),
                Environment.ProcessorCount,
                agentSnapshot.Count(agent => agent.IsOnline),
                agentSnapshot.Count,
                lessons.List().Count);
        }
    }

    private double ReadSystemCpu()
    {
        if (!OperatingSystem.IsWindows() || !GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return 0;
        }

        var idleValue = ToUInt64(idle);
        var kernelValue = ToUInt64(kernel);
        var userValue = ToUInt64(user);
        var idleDelta = idleValue - _lastIdle;
        var totalDelta = (kernelValue - _lastKernel) + (userValue - _lastUser);
        _lastIdle = idleValue;
        _lastKernel = kernelValue;
        _lastUser = userValue;
        return totalDelta == 0 ? 0 : Math.Clamp((totalDelta - idleDelta) * 100d / totalDelta, 0d, 100d);
    }

    private static (ulong Total, ulong Available) ReadMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return OperatingSystem.IsWindows() && GlobalMemoryStatusEx(ref status)
            ? (status.TotalPhysical, status.AvailablePhysical)
            : ((ulong)GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, 0);
    }

    private static ulong ToUInt64(FileTime value) => ((ulong)value.High << 32) | value.Low;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}

public sealed record ServerMetricsSnapshot(
    double CpuPercent,
    double ProcessCpuPercent,
    ulong MemoryUsedBytes,
    ulong MemoryTotalBytes,
    double MemoryPercent,
    long ProcessWorkingSetBytes,
    long ProcessPrivateBytes,
    long ManagedMemoryBytes,
    int ProcessThreads,
    long UptimeSeconds,
    int LogicalProcessors,
    int OnlineAgents,
    int TotalAgents,
    int ActiveLessons);
