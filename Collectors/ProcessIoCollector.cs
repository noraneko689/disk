using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DiskProfiler.Collectors;

/// <summary>
/// Процессные накопительные I/O-счётчики Windows. Они не равны физическим операциям диска:
/// часть чтения может обслуживаться файловым кэшем ОС.
/// </summary>
public sealed class ProcessIoCollector : IDisposable
{
    private const uint QueryLimitedInformation = 0x1000;
    private readonly int _pid;
    private readonly IntPtr _handle;
    private IoCounters _previous;
    private DateTime _previousAt;
    private bool _initialized;

    public ProcessIoCollector(int pid)
    {
        _pid = pid;
        _handle = OpenProcess(QueryLimitedInformation, false, pid);
        if (_handle == IntPtr.Zero)
            throw new InvalidOperationException($"Не удалось открыть PID {pid}. Проверьте права доступа.");
    }

    public static bool ProcessExists(int pid)
    {
        try { using var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch { return false; }
    }

    public ProcessIoSample Read()
    {
        if (!GetProcessIoCounters(_handle, out var current))
            throw new InvalidOperationException($"Не удалось прочитать I/O-счётчики PID {_pid}. Процесс мог завершиться.");

        DateTime now = DateTime.UtcNow;
        if (!_initialized)
        {
            _previous = current; _previousAt = now; _initialized = true;
            return new(_pid, 0, 0, 0, 0);
        }

        double sec = Math.Max((now - _previousAt).TotalSeconds, .001);
        var sample = new ProcessIoSample(_pid,
            Delta(current.ReadTransferCount, _previous.ReadTransferCount) / sec,
            Delta(current.WriteTransferCount, _previous.WriteTransferCount) / sec,
            Delta(current.ReadOperationCount, _previous.ReadOperationCount) / sec,
            Delta(current.WriteOperationCount, _previous.WriteOperationCount) / sec);
        _previous = current; _previousAt = now;
        return sample;
    }

    private static double Delta(ulong now, ulong before) => now >= before ? now - before : 0;
    public void Dispose() { if (_handle != IntPtr.Zero) CloseHandle(_handle); }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
        public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}

public sealed record ProcessIoSample(int ProcessId, double ReadBytesPerSec, double WriteBytesPerSec,
    double ReadOpsPerSec, double WriteOpsPerSec);
