using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MemoCounter.Core.Data;
using MemoCounter.Core.Models;

namespace MemoCounter.Core.Services;

public class ExportAndBackupService
{
    private readonly MemoCounterDb _db;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public ExportAndBackupService(MemoCounterDb db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task SaveSettingsAsync(AppSettings settings, string filePath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(filePath))
        {
            filePath = Path.Combine(".", "data", "settings.json");
        }

        EnsureParentDirectory(filePath);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8).ConfigureAwait(false);
    }

    public async Task<AppSettings> LoadSettingsAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new AppSettings();
        }

        try
        {
            var json = await File.ReadAllTextAsync(filePath, Encoding.UTF8).ConfigureAwait(false);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return settings ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public async Task<string> ExportToJsonAsync(string outputFilePath)
    {
        EnsureParentDirectory(outputFilePath);

        var counters = await _db.GetCountersAsync(includeArchived: true).ConfigureAwait(false);
        var logs = await _db.GetAllLogsAsync().ConfigureAwait(false);

        var payload = new
        {
            ExportedAt = DateTimeOffset.UtcNow,
            Counters = counters,
            CountLogs = logs
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        await File.WriteAllTextAsync(outputFilePath, json, Encoding.UTF8).ConfigureAwait(false);
        return outputFilePath;
    }

    public async Task<string> ExportToCsvAsync(string outputFilePath)
    {
        EnsureParentDirectory(outputFilePath);

        var counters = await _db.GetCountersAsync(includeArchived: true).ConfigureAwait(false);
        var counterMap = counters.ToDictionary(c => c.Id, c => c);
        var logs = await _db.GetAllLogsAsync().ConfigureAwait(false);

        var sb = new StringBuilder();
        sb.AppendLine("LogId,CounterId,CounterTitle,CategoryTag,Delta,PreviousValue,NewValue,ChangeType,StepMemo,PeriodLabel,Timestamp");

        foreach (var log in logs)
        {
            counterMap.TryGetValue(log.CounterId, out var counter);
            sb.Append(EscapeCsv(log.Id.ToString())).Append(',')
              .Append(EscapeCsv(log.CounterId.ToString())).Append(',')
              .Append(EscapeCsv(counter?.Title ?? string.Empty)).Append(',')
              .Append(EscapeCsv(counter?.CategoryTag ?? string.Empty)).Append(',')
              .Append(log.Delta.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(log.PreviousValue.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(log.NewValue.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(EscapeCsv(log.ChangeType.ToString())).Append(',')
              .Append(EscapeCsv(log.StepMemo)).Append(',')
              .Append(EscapeCsv(log.PeriodLabel ?? string.Empty)).Append(',')
              .Append(EscapeCsv(log.Timestamp.ToString("O", CultureInfo.InvariantCulture)))
              .AppendLine();
        }

        var countersWithLogs = logs.Select(log => log.CounterId).ToHashSet();
        foreach (var counter in counters.Where(counter => !countersWithLogs.Contains(counter.Id)))
        {
            sb.Append(EscapeCsv(string.Empty)).Append(',')
              .Append(EscapeCsv(counter.Id.ToString())).Append(',')
              .Append(EscapeCsv(counter.Title)).Append(',')
              .Append(EscapeCsv(counter.CategoryTag)).Append(',')
              .Append("0,")
              .Append(counter.InitialValue.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(counter.CurrentValue.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append("Snapshot,")
              .Append(EscapeCsv(counter.NotepadContent)).Append(',')
              .Append(',')
              .Append(EscapeCsv(counter.UpdatedAt.ToString("O", CultureInfo.InvariantCulture)))
              .AppendLine();
        }

        await File.WriteAllTextAsync(outputFilePath, sb.ToString(), Encoding.UTF8).ConfigureAwait(false);
        return outputFilePath;
    }

    public async Task<IReadOnlyList<string>> ExportToMarkdownFolderAsync(string outputFolderPath)
    {
        if (!Directory.Exists(outputFolderPath))
        {
            Directory.CreateDirectory(outputFolderPath);
        }

        var counters = await _db.GetCountersAsync(includeArchived: true).ConfigureAwait(false);
        var createdFiles = new List<string>();

        foreach (var counter in counters)
        {
            var logs = await _db.GetLogsForCounterAsync(counter.Id, limit: int.MaxValue).ConfigureAwait(false);
            var safeTitle = SanitizeFileName(counter.Title);
            var fileName = $"{safeTitle}_{counter.Id.ToString("N")[..8]}.md";
            var filePath = Path.Combine(outputFolderPath, fileName);

            var sb = new StringBuilder();
            sb.AppendLine($"# {counter.Title}");
            sb.AppendLine();
            sb.AppendLine($"- **Current Value**: {counter.CurrentValue}");
            sb.AppendLine($"- **Default Step**: {counter.DefaultStep}");
            sb.AppendLine($"- **Category**: {(string.IsNullOrWhiteSpace(counter.CategoryTag) ? "None" : counter.CategoryTag)}");
            sb.AppendLine($"- **Color Theme**: {counter.ColorTheme}");
            if (counter.TargetValue.HasValue)
            {
                sb.AppendLine($"- **Target**: {counter.TargetValue.Value} ({counter.TargetBehavior})");
            }
            sb.AppendLine($"- **Auto-Reset**: {counter.AutoResetPeriod}");
            sb.AppendLine($"- **Updated At**: {counter.UpdatedAt:yyyy-MM-dd HH:mm:ss zzz}");
            sb.AppendLine();
            sb.AppendLine("## Counter Notepad");
            sb.AppendLine();
            sb.AppendLine(string.IsNullOrWhiteSpace(counter.NotepadContent) ? "_No notepad content._" : counter.NotepadContent);
            sb.AppendLine();
            sb.AppendLine("## Step History");
            sb.AppendLine();
            sb.AppendLine("| Timestamp | Change | Previous | New | Type | Period | Step Memo |");
            sb.AppendLine("| :--- | :---: | :---: | :---: | :--- | :--- | :--- |");

            foreach (var log in logs)
            {
                var deltaText = log.Delta >= 0 ? $"+{log.Delta}" : log.Delta.ToString(CultureInfo.InvariantCulture);
                var memoText = (log.StepMemo ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
                var periodText = (log.PeriodLabel ?? "-").Replace("|", "\\|");
                sb.AppendLine($"| {log.Timestamp:yyyy-MM-dd HH:mm:ss} | {deltaText} | {log.PreviousValue} | {log.NewValue} | {log.ChangeType} | {periodText} | {memoText} |");
            }

            await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8).ConfigureAwait(false);
            createdFiles.Add(filePath);
        }

        return createdFiles;
    }

    public async Task<string> BackupDatabaseAsync(string sourceDbPath, string destinationFolder)
    {
        var effectiveSource = string.IsNullOrWhiteSpace(sourceDbPath) ? _db.DatabaseFilePath : sourceDbPath;
        if (!Directory.Exists(destinationFolder))
        {
            Directory.CreateDirectory(destinationFolder);
        }

        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var backupFileName = $"memocounter_backup_{timestamp}.db";
        var destinationFilePath = Path.Combine(destinationFolder, backupFileName);

        if (!File.Exists(effectiveSource))
        {
            var sourceDb = new MemoCounterDb(effectiveSource);
            await sourceDb.InitializeAsync().ConfigureAwait(false);
        }

        var database = string.Equals(Path.GetFullPath(effectiveSource), Path.GetFullPath(_db.DatabaseFilePath), StringComparison.OrdinalIgnoreCase)
            ? _db
            : new MemoCounterDb(effectiveSource);
        await database.BackupToAsync(destinationFilePath).ConfigureAwait(false);

        return destinationFilePath;
    }

    private static void EnsureParentDirectory(string filePath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static string SanitizeFileName(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return "counter";
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(title.Length);
        foreach (var ch in title)
        {
            sb.Append(invalidChars.Contains(ch) || char.IsWhiteSpace(ch) ? '_' : ch);
        }

        var cleaned = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(cleaned) ? "counter" : cleaned;
    }
}
