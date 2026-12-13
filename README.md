# DiskProfiler — Windows / .NET 8

Учебный компонент мониторинга диска и файловой системы для кейса 6.2.

## Метрики

**Физические диски (WMI `Win32_PerfFormattedData_PerfDisk_PhysicalDisk`):**
- `DiskReadBytesPersec`, `DiskWriteBytesPersec` — скорость чтения/записи, байт/с;
- `DiskReadsPersec`, `DiskWritesPersec` — операции чтения/записи в секунду;
- IOPS — сумма Reads/sec и Writes/sec;
- `CurrentDiskQueueLength` — текущая длина очереди;
- `AvgDisksecPerRead`, `AvgDisksecPerWrite` — средняя задержка, переведённая в мс.

**Процесс (опционально `--pid`):** счётчики `GetProcessIoCounters`: байты и операции чтения/записи за секунду.

Важно: процессные I/O-счётчики не равны числу физических операций диска — чтение может обслуживаться файловым кэшем Windows. Системные дисковые метрики относятся ко всему физическому диску, включая активность других программ. `_Total` исключён, чтобы не дублировать данные отдельных дисков.

## Требования и сборка

- Windows 10/11, .NET 8 SDK, WMI.
- При первой сборке нужен доступ к NuGet для `System.Management`.

```powershell
dotnet restore
dotnet build -c Debug
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false
dotnet publish -c Release -r win-x86 --self-contained false
```

## Запуск

```powershell
# Список дисков
dotnet run -- --list-disks

# Мониторинг до Ctrl+C
dotnet run -- --interval 1 --output results\disk.csv

# Мониторинг 30 секунд
dotnet run -- --interval 1 --duration 30 --output results\disk.csv

# Системные метрики + счётчики процесса
dotnet run -- --pid 1234 --interval 1 --duration 60 --output results\disk.csv
```

PID можно найти в Диспетчере задач → Подробности → PID. Интервал допустим от 0.2 до 60 секунд; для лабораторного эксперимента рекомендуется 1 секунда.

## Архитектура

- `Models/DiskMetricsSnapshot.cs` — модель одного измерения.
- `Collectors/WindowsDiskMetricsCollector.cs` — системные метрики WMI.
- `Collectors/ProcessIoCollector.cs` — процессные счётчики Win32 API.
- `Services/DiskMonitoringService.cs` — периодический сбор, без визуализации.
- `Services/CsvMetricsWriter.cs` — отдельная запись CSV.
- `Program.cs` — консольный запуск и отображение.

## План тестирования

1. Снять фоновые значения на простое в течение 30 секунд.
2. Создать тестовый файл 512 МБ или 1 ГБ и прочитать его.
3. Записать новый тестовый файл такого же размера.
4. Повторить с несколькими размерами файла.
5. Провести не менее трёх повторов каждого сценария и сравнить медианные значения.
6. Сопоставить Read/Write Bytes/sec, IOPS, QueueLength и latency.

Не используйте важные личные файлы в нагрузочных тестах. Учитывайте файловый кэш Windows, свободное место и тип накопителя.

## Ограничения

- Задержка усреднённая, не индивидуальная для каждой операции.
- Длина очереди — моментное значение.
- WMI formatted counters обновляются с собственной частотой; опрос чаще 1 секунды не гарантирует повышения точности.
- Системные метрики не позволяют приписать всю активность одному процессу.
- Процессные I/O-счётчики включают учёт ОС, но не выделяют отдельно сетевой I/O или операции по конкретному файлу.
- Отдельного аналога Linux I/O Wait этим компонентом не измеряется; вместо него фиксируются дисковые задержки и очередь.
