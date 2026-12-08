using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;

namespace MemoCounter.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ExportAndBackupService _exportService;
    private readonly AppSettings _settings;
    private readonly string _settingsFilePath;
    private readonly string _databaseFilePath;

    public SettingsViewModel(
        AppSettings settings,
        ExportAndBackupService exportService,
        string settingsFilePath,
        string databaseFilePath)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));
        _settingsFilePath = settingsFilePath;
        _databaseFilePath = databaseFilePath;

        if (string.Equals(_settings.AppTheme, "System", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(_settings.AppTheme))
        {
            _settings.AppTheme = "Follow System";
        }

        SaveSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);
        ExportJsonCommand = new AsyncRelayCommand(ExportJsonAsync);
        ExportCsvCommand = new AsyncRelayCommand(ExportCsvAsync);
        ExportMarkdownCommand = new AsyncRelayCommand(ExportMarkdownAsync);
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync);
    }

    public AppSettings Settings => _settings;

    public IReadOnlyList<AppLaunchMode> AvailableLaunchModes { get; } =
        Enum.GetValues<AppLaunchMode>();

    public IReadOnlyList<StepMemoBehavior> AvailableStepMemoBehaviors { get; } =
        Enum.GetValues<StepMemoBehavior>();

    public IReadOnlyList<string> AvailableAppThemes { get; } =
        new[] { "Follow System", "Light", "Dark" };

    public AppLaunchMode LaunchMode
    {
        get => _settings.LaunchMode;
        set
        {
            if (_settings.LaunchMode != value)
            {
                _settings.LaunchMode = value;
                OnPropertyChanged();
            }
        }
    }

    public bool EnableSystemTrayIcon
    {
        get => _settings.EnableSystemTrayIcon;
        set
        {
            if (_settings.EnableSystemTrayIcon != value)
            {
                _settings.EnableSystemTrayIcon = value;
                OnPropertyChanged();
            }
        }
    }

    public bool CloseDashboardToTray
    {
        get => _settings.CloseDashboardToTray;
        set
        {
            if (_settings.CloseDashboardToTray != value)
            {
                _settings.CloseDashboardToTray = value;
                OnPropertyChanged();
            }
        }
    }

    public bool EnableGlobalHotkeys
    {
        get => _settings.EnableGlobalHotkeys;
        set
        {
            if (_settings.EnableGlobalHotkeys != value)
            {
                _settings.EnableGlobalHotkeys = value;
                OnPropertyChanged();
            }
        }
    }

    public StepMemoBehavior StepMemoBehavior
    {
        get => _settings.StepMemoBehavior;
        set
        {
            if (_settings.StepMemoBehavior != value)
            {
                _settings.StepMemoBehavior = value;
                OnPropertyChanged();
            }
        }
    }

    public string DataDirectoryPath
    {
        get => _settings.DataDirectoryPath;
        set
        {
            if (_settings.DataDirectoryPath != value && !string.IsNullOrWhiteSpace(value))
            {
                _settings.DataDirectoryPath = value;
                OnPropertyChanged();
            }
        }
    }

    public string AppTheme
    {
        get => _settings.AppTheme;
        set
        {
            if (_settings.AppTheme != value && !string.IsNullOrWhiteSpace(value))
            {
                _settings.AppTheme = value;
                OnPropertyChanged();
            }
        }
    }

    public double StickyNoteOpacity
    {
        get => _settings.StickyNoteOpacity;
        set
        {
            var clamped = Math.Clamp(value, 0.4, 1.0);
            if (Math.Abs(_settings.StickyNoteOpacity - clamped) > 0.001)
            {
                _settings.StickyNoteOpacity = clamped;
                OnPropertyChanged();
            }
        }
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public IAsyncRelayCommand SaveSettingsCommand { get; }
    public IAsyncRelayCommand ExportJsonCommand { get; }
    public IAsyncRelayCommand ExportCsvCommand { get; }
    public IAsyncRelayCommand ExportMarkdownCommand { get; }
    public IAsyncRelayCommand CreateBackupCommand { get; }

    public async Task SaveSettingsAsync()
    {
        await _exportService.SaveSettingsAsync(_settings, _settingsFilePath);
        StatusMessage = App.T("Settings saved to {0}", _settingsFilePath);
        WeakReferenceMessenger.Default.Send(new AppSettingsChangedMessage(_settings));
    }

    public async Task ExportJsonAsync()
    {
        var exportDir = Path.Combine(ResolveDataFolder(), "exports");
        Directory.CreateDirectory(exportDir);
        var filePath = Path.Combine(exportDir, $"memocounter-export-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");
        await _exportService.ExportToJsonAsync(filePath);
        StatusMessage = App.T("Exported JSON to {0}", filePath);
    }

    public async Task ExportCsvAsync()
    {
        var exportDir = Path.Combine(ResolveDataFolder(), "exports");
        Directory.CreateDirectory(exportDir);
        var filePath = Path.Combine(exportDir, $"memocounter-logs-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.csv");
        await _exportService.ExportToCsvAsync(filePath);
        StatusMessage = App.T("Exported CSV to {0}", filePath);
    }

    public async Task ExportMarkdownAsync()
    {
        var exportDir = Path.Combine(ResolveDataFolder(), "exports", $"markdown-{DateTimeOffset.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(exportDir);
        await _exportService.ExportToMarkdownFolderAsync(exportDir);
        StatusMessage = App.T("Exported Markdown to {0}", exportDir);
    }

    public async Task CreateBackupAsync()
    {
        var backupDir = Path.Combine(ResolveDataFolder(), "backups");
        Directory.CreateDirectory(backupDir);
        var backupPath = await _exportService.BackupDatabaseAsync(_databaseFilePath, backupDir);
        StatusMessage = App.T("Database backup created at {0}", backupPath);
    }

    private string ResolveDataFolder()
    {
        if (Path.IsPathRooted(_settings.DataDirectoryPath))
        {
            return _settings.DataDirectoryPath;
        }

        if (!string.IsNullOrWhiteSpace(_databaseFilePath))
        {
            var dbDir = Path.GetDirectoryName(Path.GetFullPath(_databaseFilePath));
            if (!string.IsNullOrEmpty(dbDir))
            {
                return dbDir;
            }
        }

        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, _settings.DataDirectoryPath));
    }
}
