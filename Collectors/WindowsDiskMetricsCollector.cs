using System.Globalization;
using System.Management;

namespace DiskProfiler.Collectors;

public sealed class WindowsDiskMetricsCollector
{
    private const string WmiClass = "Win32_PerfFormattedData_PerfDisk_PhysicalDisk";

    public IReadOnlyList<string> GetAvailableDisks()
    {
        EnsureWindows();
        using var searcher = new ManagementObjectSearcher($"SELECT Name FROM {WmiClass}");
        using var results = searcher.Get();
        return results.Cast<ManagementObject>()
            .Select(x => Convert.ToString(x["Name"], CultureInfo.InvariantCulture) ?? "")
            .Where(x => x.Length > 0).OrderBy(x => x == "_Total" ? 0 : 1).ToArray();
    }

    public IReadOnlyList<DiskSample> ReadAll()
    {
        EnsureWindows();
        using var searcher = new ManagementObjectSearcher(
            $"SELECT Name, DiskReadBytesPersec, DiskWriteBytesPersec, DiskReadsPersec, DiskWritesPersec, " +
            $"CurrentDiskQueueLength, AvgDisksecPerRead, AvgDisksecPerWrite FROM {WmiClass}");
        using var results = searcher.Get();
        var samples = new List<DiskSample>();
        foreach (ManagementObject item in results)
        {
            using (item)
            {
                samples.Add(new DiskSample(
                    Convert.ToString(item["Name"], CultureInfo.InvariantCulture) ?? "Unknown",
                    N(item["DiskReadBytesPersec"]), N(item["DiskWriteBytesPersec"]),
                    N(item["DiskReadsPersec"]), N(item["DiskWritesPersec"]),
                    N(item["CurrentDiskQueueLength"]),
                    N(item["AvgDisksecPerRead"]) * 1000d,
                    N(item["AvgDisksecPerWrite"]) * 1000d));
            }
        }
        return samples;
    }

    private static double N(object? value)
    {
        try { return value is null ? 0 : Convert.ToDouble(value, CultureInfo.InvariantCulture); }
        catch { return 0; }
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Поддерживается только Windows.");
    }
}

public sealed record DiskSample(string DiskName, double ReadBytesPerSec, double WriteBytesPerSec,
    double ReadsPerSec, double WritesPerSec, double QueueLength, double ReadLatencyMs, double WriteLatencyMs);
