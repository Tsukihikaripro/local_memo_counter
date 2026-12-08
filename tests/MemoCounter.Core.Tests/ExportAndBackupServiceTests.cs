using MemoCounter.Core.Data;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;
using Xunit;

namespace MemoCounter.Core.Tests;

public sealed class ExportAndBackupServiceTests : IDisposable
{
    private readonly string _artifactsDir;
    private readonly string _dbPath;
    private readonly MemoCounterDb _db;
    private readonly CounterService _counterService;
    private readonly ExportAndBackupService _exportService;

    public ExportAndBackupServiceTests()
    {
        _artifactsDir = Path.Combine(".", "test_artifacts", $"export_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_artifactsDir);
        _dbPath = Path.Combine(_artifactsDir, "test_export.db");
        _db = new MemoCounterDb(_dbPath);
        _counterService = new CounterService(_db);
        _exportService = new ExportAndBackupService(_db);
    }

    [Fact]
    public async Task ExportToJsonCsvMarkdownAndBackup_WritesAccurateLocalFiles()
    {
        await _db.InitializeAsync();

        var counter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Support Tickets",
            CategoryTag = "Work",
            CurrentValue = 0,
            DefaultStep = 1,
            NotepadContent = "Prioritize P0 customer tickets",
            ColorTheme = StickerColorTheme.Lavender,
            TargetValue = 10,
            TargetBehavior = TargetBehavior.GoalCelebrate
        });

        await _counterService.ApplyStepAsync(counter.Id, 2, "Resolved billing inquiries");
        await _counterService.ApplyStepAsync(counter.Id, 1, "Fixed webhook retry");
        var unchangedCounter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Unchanged Counter",
            CurrentValue = 7
        });

        // 1. Export JSON
        var jsonPath = Path.Combine(_artifactsDir, "exports", "counters_export.json");
        var exportedJsonPath = await _exportService.ExportToJsonAsync(jsonPath);
        Assert.True(File.Exists(exportedJsonPath));
        var jsonContent = await File.ReadAllTextAsync(exportedJsonPath);
        Assert.Contains("Support Tickets", jsonContent);
        Assert.Contains("Prioritize P0 customer tickets", jsonContent);
        Assert.Contains("Resolved billing inquiries", jsonContent);
        Assert.Contains("Fixed webhook retry", jsonContent);

        // 2. Export CSV
        var csvPath = Path.Combine(_artifactsDir, "exports", "counters_export.csv");
        var exportedCsvPath = await _exportService.ExportToCsvAsync(csvPath);
        Assert.True(File.Exists(exportedCsvPath));
        var csvContent = await File.ReadAllTextAsync(exportedCsvPath);
        Assert.Contains("LogId,CounterId,CounterTitle,CategoryTag,Delta,PreviousValue,NewValue,ChangeType,StepMemo,PeriodLabel,Timestamp", csvContent);
        Assert.Contains("Support Tickets", csvContent);
        Assert.Contains("Resolved billing inquiries", csvContent);
        Assert.Contains("Fixed webhook retry", csvContent);
        Assert.Contains("Unchanged Counter", csvContent);

        // 3. Export Markdown Folder
        var mdFolder = Path.Combine(_artifactsDir, "exports", "markdown");
        var mdFiles = await _exportService.ExportToMarkdownFolderAsync(mdFolder);
        Assert.Equal(2, mdFiles.Count);
        Assert.True(mdFiles.All(File.Exists));
        var mdContent = string.Join("\n", await Task.WhenAll(mdFiles.Select(path => File.ReadAllTextAsync(path))));
        Assert.Contains("# Support Tickets", mdContent);
        Assert.Contains("## Counter Notepad", mdContent);
        Assert.Contains("Prioritize P0 customer tickets", mdContent);
        Assert.Contains("## Step History", mdContent);
        Assert.Contains("Resolved billing inquiries", mdContent);

        // 4. Backup Database
        var backupDir = Path.Combine(_artifactsDir, "backups");
        var backupFilePath = await _exportService.BackupDatabaseAsync(_dbPath, backupDir);
        Assert.True(File.Exists(backupFilePath));
        var backupDb = new MemoCounterDb(backupFilePath);
        var backedUpCounter = await backupDb.GetCounterByIdAsync(counter.Id);
        var backedUpLogs = await backupDb.GetLogsForCounterAsync(counter.Id);
        Assert.NotNull(backedUpCounter);
        Assert.Equal(3, backedUpCounter!.CurrentValue);
        Assert.Equal(2, backedUpLogs.Count);
    }

    [Fact]
    public async Task ExportToMarkdownFolderAsync_ExportsMoreThanOneThousandLogs()
    {
        await _db.InitializeAsync();
        var counter = await _counterService.CreateCounterAsync(new CounterItem { Title = "Long history" });
        for (int i = 0; i < 1001; i++)
        {
            await _counterService.ApplyStepAsync(counter.Id, 1, $"entry-{i}");
        }

        var files = await _exportService.ExportToMarkdownFolderAsync(Path.Combine(_artifactsDir, "long-markdown"));
        var content = await File.ReadAllTextAsync(files[0]);
        Assert.Contains("entry-0", content);
        Assert.Contains("entry-1000", content);
    }

    [Fact]
    public async Task SaveAndLoadSettingsAsync_PersistsJsonAndKeepsDefaultDataDirectoryLocal()
    {
        var defaultSettings = new AppSettings();
        Assert.Equal(AppLanguage.FollowSystem, defaultSettings.Language);
        Assert.Equal("./data", defaultSettings.DataDirectoryPath);
        Assert.False(Path.IsPathRooted(defaultSettings.DataDirectoryPath));

        var settingsFile = Path.Combine(_artifactsDir, "settings.json");
        var customSettings = new AppSettings
        {
            Language = AppLanguage.Japanese,
            LaunchMode = AppLaunchMode.StickiesOnly,
            EnableSystemTrayIcon = true,
            CloseDashboardToTray = false,
            EnableGlobalHotkeys = true,
            StepMemoBehavior = StepMemoBehavior.PromptBeforeIncrement,
            DataDirectoryPath = "./data",
            AppTheme = "Dark",
            StickyNoteOpacity = 0.90
        };

        await _exportService.SaveSettingsAsync(customSettings, settingsFile);
        Assert.True(File.Exists(settingsFile));

        var loadedSettings = await _exportService.LoadSettingsAsync(settingsFile);
        Assert.Equal(AppLanguage.Japanese, loadedSettings.Language);
        Assert.Equal(AppLaunchMode.StickiesOnly, loadedSettings.LaunchMode);
        Assert.False(loadedSettings.CloseDashboardToTray);
        Assert.Equal(StepMemoBehavior.PromptBeforeIncrement, loadedSettings.StepMemoBehavior);
        Assert.Equal("./data", loadedSettings.DataDirectoryPath);
        Assert.Equal("Dark", loadedSettings.AppTheme);
        Assert.Equal(0.90, loadedSettings.StickyNoteOpacity, precision: 2);

        customSettings.Language = AppLanguage.SimplifiedChinese;
        await _exportService.SaveSettingsAsync(customSettings, settingsFile);
        Assert.Equal(AppLanguage.SimplifiedChinese, (await _exportService.LoadSettingsAsync(settingsFile)).Language);

        await File.WriteAllTextAsync(settingsFile, "{\"appTheme\":\"Dark\"}");
        var oldSettings = await _exportService.LoadSettingsAsync(settingsFile);
        Assert.Equal(AppLanguage.FollowSystem, oldSettings.Language);
        Assert.Equal("Dark", oldSettings.AppTheme);

        await _exportService.SaveSettingsAsync(oldSettings, settingsFile);
        Assert.Equal(AppLanguage.FollowSystem, (await _exportService.LoadSettingsAsync(settingsFile)).Language);
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_artifactsDir))
            {
                Directory.Delete(_artifactsDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup locks during disposal
        }
    }
}
