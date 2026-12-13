using DiskProfiler.Collectors;
using DiskProfiler.Models;

namespace DiskProfiler.Services;

public sealed class DiskMonitoringService(WindowsDiskMetricsCollector collector)
{
    public async IAsyncEnumerable<DiskMetricsSnapshot> CollectAsync(
        TimeSpan interval, ProcessIoCollector? processCollector,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token)
    {
        if (interval < TimeSpan.FromMilliseconds(200))
            throw new ArgumentOutOfRangeException(nameof(interval), "Минимальный интервал — 200 мс.");

        while (!token.IsCancellationRequested)
        {
            var process = processCollector?.Read();
            var disks = collector.ReadAll();
            var timestamp = DateTimeOffset.Now;

            foreach (var disk in disks.Where(d => d.DiskName != "_Total"))
            {
                yield return new DiskMetricsSnapshot(timestamp, disk.DiskName,
                    disk.ReadBytesPerSec, disk.WriteBytesPerSec, disk.ReadsPerSec, disk.WritesPerSec,
                    disk.QueueLength, disk.ReadLatencyMs, disk.WriteLatencyMs,
                    process?.ProcessId, process?.ReadBytesPerSec ?? 0, process?.WriteBytesPerSec ?? 0,
                    process?.ReadOpsPerSec ?? 0, process?.WriteOpsPerSec ?? 0);
            }
            await Task.Delay(interval, token);
        }
    }
}
