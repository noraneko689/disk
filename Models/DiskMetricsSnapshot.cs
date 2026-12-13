namespace DiskProfiler.Models;

public sealed record DiskMetricsSnapshot(
    DateTimeOffset Timestamp, string DiskName,
    double ReadBytesPerSec, double WriteBytesPerSec,
    double ReadsPerSec, double WritesPerSec, double QueueLength,
    double ReadLatencyMs, double WriteLatencyMs,
    int? ProcessId, double ProcessReadBytesPerSec, double ProcessWriteBytesPerSec,
    double ProcessReadOpsPerSec, double ProcessWriteOpsPerSec);
