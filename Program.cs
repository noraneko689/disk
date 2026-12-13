using DiskProfiler.Collectors;
using DiskProfiler.Models;
using DiskProfiler.Services;

namespace DiskProfiler;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("Эта версия предназначена для Windows.");
            return 2;
        }

        CommandLineOptions options;
        try { options = CommandLineOptions.Parse(args); }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); CommandLineOptions.PrintHelp(); return 2; }

        if (options.ShowHelp) { CommandLineOptions.PrintHelp(); return 0; }

        var collector = new WindowsDiskMetricsCollector();
        if (options.ListDisks)
        {
            try { foreach (var disk in collector.GetAvailableDisks()) Console.WriteLine(disk); return 0; }
            catch (Exception ex) { Console.Error.WriteLine($"Ошибка WMI: {ex.Message}"); return 1; }
        }

        if (options.ProcessId is int pid && !ProcessIoCollector.ProcessExists(pid))
        {
            Console.Error.WriteLine($"Процесс с PID {pid} не найден или недоступен.");
            return 1;
        }

        using var csv = new CsvMetricsWriter(options.OutputPath);
        using var processCollector = options.ProcessId is int processId ? new ProcessIoCollector(processId) : null;
        using var cts = new CancellationTokenSource();
        if (options.Duration is TimeSpan duration) cts.CancelAfter(duration);

        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cts.Cancel(); };
        Console.CancelKeyPress += handler;

        Console.WriteLine("DiskProfiler — мониторинг диска и файловой системы");
        Console.WriteLine($"Интервал: {options.Interval.TotalSeconds:0.##} с; PID: {options.ProcessId?.ToString() ?? "не задан"}");
        Console.WriteLine($"CSV: {Path.GetFullPath(options.OutputPath)}");
        Console.WriteLine("Остановка: Ctrl+C.\n");

        try
        {
            var service = new DiskMonitoringService(collector);
            await foreach (DiskMetricsSnapshot s in service.CollectAsync(options.Interval, processCollector, cts.Token))
            {
                csv.Write(s);
                Console.WriteLine($"[{s.Timestamp:HH:mm:ss}] {s.DiskName,-12} " +
                    $"Read {s.ReadBytesPerSec / 1048576d,7:F2} MB/s | Write {s.WriteBytesPerSec / 1048576d,7:F2} MB/s | " +
                    $"IOPS {s.ReadsPerSec + s.WritesPerSec,7:F1} | Queue {s.QueueLength,6:F2} | " +
                    $"Latency R/W {s.ReadLatencyMs,6:F2}/{s.WriteLatencyMs,6:F2} ms" +
                    (s.ProcessId is null ? "" : $" | PID {s.ProcessId}: R/W {s.ProcessReadBytesPerSec / 1048576d:F2}/{s.ProcessWriteBytesPerSec / 1048576d:F2} MB/s"));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Console.Error.WriteLine($"Ошибка мониторинга: {ex.Message}"); return 1; }
        finally { Console.CancelKeyPress -= handler; }

        Console.WriteLine($"\nГотово. Результаты: {Path.GetFullPath(options.OutputPath)}");
        return 0;
    }
}

internal sealed record CommandLineOptions(TimeSpan Interval, TimeSpan? Duration, int? ProcessId, string OutputPath, bool ListDisks, bool ShowHelp)
{
    public static CommandLineOptions Parse(string[] args)
    {
        double interval = 1, duration = 0;
        int? pid = null; string output = "disk-metrics.csv";
        bool list = false, help = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Не указано значение для {args[i]}");
            switch (args[i].ToLowerInvariant())
            {
                case "--interval": interval = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--duration": duration = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--pid": pid = int.Parse(Next()); break;
                case "--output": output = Next(); break;
                case "--list-disks": list = true; break;
                case "--help": case "-h": help = true; break;
                default: throw new ArgumentException($"Неизвестный параметр: {args[i]}");
            }
        }
        if (interval < .2 || interval > 60) throw new ArgumentOutOfRangeException(nameof(interval), "Интервал: от 0.2 до 60 секунд.");
        if (duration < 0) throw new ArgumentOutOfRangeException(nameof(duration), "Длительность не может быть отрицательной.");
        if (pid is <= 0) throw new ArgumentOutOfRangeException(nameof(pid), "PID должен быть положительным.");
        return new(TimeSpan.FromSeconds(interval), duration == 0 ? null : TimeSpan.FromSeconds(duration), pid, output, list, help);
    }

    public static void PrintHelp() => Console.WriteLine(
        "Параметры:\n" +
        "  --interval <сек>   Интервал 0.2–60 секунд (по умолчанию 1)\n" +
        "  --duration <сек>   Длительность; без параметра до Ctrl+C\n" +
        "  --pid <PID>        Дополнительно собирать I/O-счётчики процесса\n" +
        "  --output <путь>    CSV-файл (по умолчанию disk-metrics.csv)\n" +
        "  --list-disks       Список физических дисков\n" +
        "  --help             Справка\n\n" +
        "Пример: DiskProfiler.exe --pid 1234 --interval 1 --duration 30 --output result.csv");
}
