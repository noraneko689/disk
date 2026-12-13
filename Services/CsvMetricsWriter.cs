using System.Globalization;
using System.Text;
using DiskProfiler.Models;

namespace DiskProfiler.Services;

public sealed class CsvMetricsWriter : IDisposable
{
    private readonly StreamWriter _writer;
    public CsvMetricsWriter(string path)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        _writer = new StreamWriter(full, false, new UTF8Encoding(true));
        _writer.WriteLine("Timestamp,DiskName,ReadBytesPerSec,WriteBytesPerSec,ReadsPerSec,WritesPerSec,IOPS,QueueLength,ReadLatencyMs,WriteLatencyMs,ProcessId,ProcessReadBytesPerSec,ProcessWriteBytesPerSec,ProcessReadOpsPerSec,ProcessWriteOpsPerSec");
        _writer.Flush();
    }

    public void Write(DiskMetricsSnapshot s)
    {
        string[] v = [
            s.Timestamp.ToString("O", CultureInfo.InvariantCulture),
            $"\"{s.DiskName.Replace("\"", "\"\"")}\"",
            F(s.ReadBytesPerSec), F(s.WriteBytesPerSec), F(s.ReadsPerSec), F(s.WritesPerSec),
            F(s.ReadsPerSec + s.WritesPerSec), F(s.QueueLength), F(s.ReadLatencyMs), F(s.WriteLatencyMs),
            s.ProcessId?.ToString(CultureInfo.InvariantCulture) ?? "",
            F(s.ProcessReadBytesPerSec), F(s.ProcessWriteBytesPerSec),
            F(s.ProcessReadOpsPerSec), F(s.ProcessWriteOpsPerSec)
        ];
        _writer.WriteLine(string.Join(",", v)); _writer.Flush();
    }
    private static string F(double x) => x.ToString("F4", CultureInfo.InvariantCulture);
    public void Dispose() => _writer.Dispose();
}
