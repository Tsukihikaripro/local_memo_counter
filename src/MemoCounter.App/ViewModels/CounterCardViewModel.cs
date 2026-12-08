using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;

namespace MemoCounter.App.ViewModels;

public partial class CounterCardViewModel : ObservableObject
{
    private readonly CounterService _counterService;
    private readonly ReminderAndResetEngine? _reminderEngine;
    private CounterItem _item;

    public CounterCardViewModel(
        CounterItem item,
        CounterService counterService,
        ReminderAndResetEngine? reminderEngine = null,
        IEnumerable<CountLogEntry>? initialLogs = null)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _counterService = counterService ?? throw new ArgumentNullException(nameof(counterService));
        _reminderEngine = reminderEngine;

        RecentLogs = new ObservableCollection<CountLogEntry>(initialLogs ?? Enumerable.Empty<CountLogEntry>());
        LatestLogEntryId = RecentLogs.FirstOrDefault()?.Id;

        IncrementCommand = new AsyncRelayCommand(IncrementAsync);
        DecrementCommand = new AsyncRelayCommand(DecrementAsync);
        ApplyCustomDeltaCommand = new AsyncRelayCommand<object?>(ExecuteApplyCustomDeltaAsync);
        CommitInlineStepMemoCommand = new AsyncRelayCommand(CommitInlineStepMemoAsync);
        DismissInlineMemoCommand = new RelayCommand(() => IsInlineMemoVisible = false);
        UndoLastStepCommand = new AsyncRelayCommand(UndoLastStepAsync);
        SaveNotepadCommand = new AsyncRelayCommand(SaveNotepadAsync);
        SaveMetadataCommand = new AsyncRelayCommand(SaveMetadataAsync);
        AppendTimestampToNotepadCommand = new AsyncRelayCommand(AppendTimestampToNotepadAsync);
        AppendChecklistItemToNotepadCommand = new AsyncRelayCommand(AppendChecklistItemToNotepadAsync);
        OpenStickyNoteCommand = new RelayCommand(OpenStickyNote);
        ToggleAlwaysOnTopCommand = new AsyncRelayCommand(ToggleAlwaysOnTopAsync);
        TogglePinCommand = new AsyncRelayCommand(TogglePinAsync);
        ToggleArchiveCommand = new AsyncRelayCommand(ToggleArchiveAsync);
        ResetCounterCommand = new AsyncRelayCommand(ResetCounterAsync);
        DismissReminderCommand = new AsyncRelayCommand(DismissReminderAsync);
        SnoozeReminderCommand = new AsyncRelayCommand(SnoozeReminderAsync);
        CycleColorThemeCommand = new AsyncRelayCommand(CycleColorThemeAsync);
        DeleteCardCommand = new AsyncRelayCommand(DeleteCardAsync);
    }

    public CounterItem Item => _item;

    public ObservableCollection<CountLogEntry> RecentLogs { get; }

    public IEnumerable<CountLogEntry> LastTwoLogs => RecentLogs.Take(2);

    public Guid Id => _item.Id;

    public string Title
    {
        get => _item.Title;
        set
        {
            if (_item.Title != value)
            {
                _item.Title = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public int CurrentValue
    {
        get => _item.CurrentValue;
        set
        {
            if (_item.CurrentValue != value)
            {
                _item.CurrentValue = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressPercentage));
                OnPropertyChanged(nameof(TargetSummaryText));
            }
        }
    }

    public int DefaultStep
    {
        get => _item.DefaultStep;
        set
        {
            var normalized = value == 0 ? 1 : value;
            if (_item.DefaultStep != normalized)
            {
                _item.DefaultStep = normalized;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public int InitialValue
    {
        get => _item.InitialValue;
        set
        {
            if (_item.InitialValue != value)
            {
                _item.InitialValue = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public string NotepadContent
    {
        get => _item.NotepadContent;
        set
        {
            if (_item.NotepadContent != value)
            {
                _item.NotepadContent = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(NotepadPreview));
            }
        }
    }

    public string NotepadPreview
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_item.NotepadContent))
            {
                return App.T("No notes yet...");
            }

            var firstLine = _item.NotepadContent
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? string.Empty;

            return firstLine.Length > 80 ? firstLine[..80] + "..." : firstLine;
        }
    }

    public string CategoryTag
    {
        get => _item.CategoryTag;
        set
        {
            if (_item.CategoryTag != value)
            {
                _item.CategoryTag = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasCategoryTag));
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool HasCategoryTag => !string.IsNullOrWhiteSpace(_item.CategoryTag);

    public StickerColorTheme ColorTheme
    {
        get => _item.ColorTheme;
        set
        {
            if (_item.ColorTheme != value)
            {
                _item.ColorTheme = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ColorBrushHex));
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool IsPinnedToDashboard
    {
        get => _item.IsPinnedToDashboard;
        set
        {
            if (_item.IsPinnedToDashboard != value)
            {
                _item.IsPinnedToDashboard = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool IsStickyWindowOpen
    {
        get => _item.IsStickyWindowOpen;
        set
        {
            if (_item.IsStickyWindowOpen != value)
            {
                _item.IsStickyWindowOpen = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsAlwaysOnTop
    {
        get => _item.IsAlwaysOnTop;
        set
        {
            if (_item.IsAlwaysOnTop != value)
            {
                _item.IsAlwaysOnTop = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool IsArchived
    {
        get => _item.IsArchived;
        set
        {
            if (_item.IsArchived != value)
            {
                _item.IsArchived = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public int? TargetValue
    {
        get => _item.TargetValue;
        set
        {
            if (_item.TargetValue != value)
            {
                _item.TargetValue = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasTarget));
                OnPropertyChanged(nameof(ProgressPercentage));
                OnPropertyChanged(nameof(TargetSummaryText));
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool HasTarget => _item.TargetValue.HasValue && _item.TargetValue.Value > 0;

    public TargetBehavior TargetBehavior
    {
        get => _item.TargetBehavior;
        set
        {
            if (_item.TargetBehavior != value)
            {
                _item.TargetBehavior = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public ReminderMode ReminderMode
    {
        get => _item.ReminderMode;
        set
        {
            if (_item.ReminderMode != value)
            {
                _item.ReminderMode = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public DateTimeOffset? NextReminderAt
    {
        get => _item.NextReminderAt;
        set
        {
            if (_item.NextReminderAt != value)
            {
                _item.NextReminderAt = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public TimeSpan? RecurringReminderInterval
    {
        get => _item.RecurringReminderInterval;
        set
        {
            if (_item.RecurringReminderInterval != value)
            {
                _item.RecurringReminderInterval = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public bool IsUrgentBadgeActive
    {
        get => _item.IsUrgentBadgeActive;
        set
        {
            if (_item.IsUrgentBadgeActive != value)
            {
                _item.IsUrgentBadgeActive = value;
                OnPropertyChanged();
            }
        }
    }

    public ResetPeriod AutoResetPeriod
    {
        get => _item.AutoResetPeriod;
        set
        {
            if (_item.AutoResetPeriod != value)
            {
                _item.AutoResetPeriod = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public DateTimeOffset? LastResetAt => _item.LastResetAt;

    public string? QuickIncrementHotkey
    {
        get => _item.QuickIncrementHotkey;
        set
        {
            if (_item.QuickIncrementHotkey != value)
            {
                _item.QuickIncrementHotkey = value;
                OnPropertyChanged();
                _ = SaveMetadataAsync();
            }
        }
    }

    public DateTimeOffset CreatedAt => _item.CreatedAt;

    public DateTimeOffset UpdatedAt => _item.UpdatedAt;

    private int _customDeltaInput = 1;
    public int CustomDeltaInput
    {
        get => _customDeltaInput;
        set => SetProperty(ref _customDeltaInput, value == 0 ? 1 : value);
    }

    private string _pendingStepMemo = string.Empty;
    public string PendingStepMemo
    {
        get => _pendingStepMemo;
        set => SetProperty(ref _pendingStepMemo, value);
    }

    private Guid? _latestLogEntryId;
    public Guid? LatestLogEntryId
    {
        get => _latestLogEntryId;
        set => SetProperty(ref _latestLogEntryId, value);
    }

    private bool _isInlineMemoVisible;
    public bool IsInlineMemoVisible
    {
        get => _isInlineMemoVisible;
        set => SetProperty(ref _isInlineMemoVisible, value);
    }

    private bool _goalJustReached;
    public bool GoalJustReached
    {
        get => _goalJustReached;
        set => SetProperty(ref _goalJustReached, value);
    }

    private bool _limitExceeded;
    public bool LimitExceeded
    {
        get => _limitExceeded;
        set => SetProperty(ref _limitExceeded, value);
    }

    public double ProgressPercentage
    {
        get
        {
            if (!_item.TargetValue.HasValue || _item.TargetValue.Value <= 0)
            {
                return 0.0;
            }

            var ratio = (double)_item.CurrentValue / _item.TargetValue.Value * 100.0;
            return Math.Clamp(ratio, 0.0, 100.0);
        }
    }

    public string TargetSummaryText
    {
        get
        {
            if (!_item.TargetValue.HasValue || _item.TargetValue.Value <= 0)
            {
                return App.T("Goal: None");
            }

            return App.T("Goal: {0} / {1} ({2:0}%)", _item.CurrentValue, _item.TargetValue.Value, ProgressPercentage);
        }
    }

    public string LatestLogSummaryText
    {
        get
        {
            var latest = RecentLogs.FirstOrDefault();
            if (latest == null)
            {
                return App.T("Updated {0:HH:mm}", _item.UpdatedAt.ToLocalTime());
            }
            var sign = latest.Delta >= 0 ? $"+{latest.Delta}" : latest.Delta.ToString();
            var memo = string.IsNullOrWhiteSpace(latest.StepMemo) ? "" : $" — {latest.StepMemo}";
            return $"{sign} ({latest.Timestamp.ToLocalTime():HH:mm}){memo}";
        }
    }

    public string ColorBrushHex => GetHexForColorTheme(_item.ColorTheme);

    public IAsyncRelayCommand IncrementCommand { get; }
    public IAsyncRelayCommand DecrementCommand { get; }
    public IAsyncRelayCommand<object?> ApplyCustomDeltaCommand { get; }
    public IAsyncRelayCommand CommitInlineStepMemoCommand { get; }
    public IRelayCommand DismissInlineMemoCommand { get; }
    public IAsyncRelayCommand UndoLastStepCommand { get; }
    public IAsyncRelayCommand SaveNotepadCommand { get; }
    public IAsyncRelayCommand SaveMetadataCommand { get; }
    public IAsyncRelayCommand AppendTimestampToNotepadCommand { get; }
    public IAsyncRelayCommand AppendChecklistItemToNotepadCommand { get; }
    public IRelayCommand OpenStickyNoteCommand { get; }
    public IAsyncRelayCommand ToggleAlwaysOnTopCommand { get; }
    public IAsyncRelayCommand TogglePinCommand { get; }
    public IAsyncRelayCommand ToggleArchiveCommand { get; }
    public IAsyncRelayCommand ResetCounterCommand { get; }
    public IAsyncRelayCommand DismissReminderCommand { get; }
    public IAsyncRelayCommand SnoozeReminderCommand { get; }
    public IAsyncRelayCommand CycleColorThemeCommand { get; }
    public IAsyncRelayCommand DeleteCardCommand { get; }

    public async Task CycleColorThemeAsync()
    {
        var values = Enum.GetValues<StickerColorTheme>();
        int next = ((int)_item.ColorTheme + 1) % values.Length;
        ColorTheme = values[next];
        await SaveMetadataAsync();
    }

    public async Task DeleteCardAsync()
    {
        if (App.CurrentApp?.MainViewModel != null)
        {
            await App.CurrentApp.MainViewModel.DeleteCounterAsync(this);
        }
        else
        {
            await _counterService.DeleteCounterAsync(_item.Id);
            WeakReferenceMessenger.Default.Send(new CounterDeletedMessage(_item.Id));
        }
    }

    public async Task IncrementAsync()
    {
        var step = Math.Abs(_item.DefaultStep == 0 ? 1 : _item.DefaultStep);
        await ApplyDeltaInternalAsync(step, string.IsNullOrWhiteSpace(PendingStepMemo) ? null : PendingStepMemo);
    }

    public async Task DecrementAsync()
    {
        var step = -Math.Abs(_item.DefaultStep == 0 ? 1 : _item.DefaultStep);
        await ApplyDeltaInternalAsync(step, string.IsNullOrWhiteSpace(PendingStepMemo) ? null : PendingStepMemo);
    }

    private async Task ExecuteApplyCustomDeltaAsync(object? parameter)
    {
        int delta = CustomDeltaInput;
        if (parameter is int intVal && intVal != 0)
        {
            delta = intVal;
        }
        else if (parameter is string strVal && int.TryParse(strVal, out var parsed) && parsed != 0)
        {
            delta = parsed;
        }

        await ApplyDeltaInternalAsync(delta, string.IsNullOrWhiteSpace(PendingStepMemo) ? null : PendingStepMemo);
    }

    public async Task ApplyCustomDeltaAsync(int delta, string? stepMemo = null)
    {
        if (delta == 0)
        {
            return;
        }

        await ApplyDeltaInternalAsync(delta, stepMemo);
    }

    private async Task ApplyDeltaInternalAsync(int delta, string? memo)
    {
        var behavior = App.CurrentApp?.Settings?.StepMemoBehavior ?? StepMemoBehavior.InstantWithInlineMemo;
        if (behavior == StepMemoBehavior.PromptBeforeIncrement && string.IsNullOrWhiteSpace(memo))
        {
            IsInlineMemoVisible = true;
            return;
        }
        if (behavior == StepMemoBehavior.NoStepMemoByDefault)
        {
            memo = null;
            PendingStepMemo = string.Empty;
        }

        var result = await _counterService.ApplyStepAsync(_item.Id, delta, memo);
        SyncFromModel(result.Counter);
        GoalJustReached = result.GoalJustReached;
        LimitExceeded = result.LimitExceeded;

        RecentLogs.Insert(0, result.LogEntry);
        OnPropertyChanged(nameof(LastTwoLogs));
        OnPropertyChanged(nameof(LatestLogSummaryText));
        LatestLogEntryId = result.LogEntry.Id;

        PendingStepMemo = result.LogEntry.StepMemo;
        IsInlineMemoVisible = behavior != StepMemoBehavior.NoStepMemoByDefault;

        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item, result));
    }

    public async Task CommitInlineStepMemoAsync()
    {
        if (LatestLogEntryId.HasValue)
        {
            await _counterService.UpdateLatestStepMemoAsync(LatestLogEntryId.Value, PendingStepMemo ?? string.Empty);
            var existingLog = RecentLogs.FirstOrDefault(l => l.Id == LatestLogEntryId.Value);
            if (existingLog != null)
            {
                existingLog.StepMemo = PendingStepMemo ?? string.Empty;
            }
            await RefreshLogsAsync();
        }

        IsInlineMemoVisible = false;
        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
    }

    public async Task UndoLastStepAsync()
    {
        var restored = await _counterService.UndoLastStepAsync(_item.Id);
        if (restored != null)
        {
            SyncFromModel(restored);
            await RefreshLogsAsync();
            IsInlineMemoVisible = false;
            PendingStepMemo = string.Empty;
            WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
        }
    }

    public async Task SaveNotepadAsync()
    {
        await _counterService.UpdateNotepadAsync(_item.Id, _item.NotepadContent);
        _item.UpdatedAt = DateTimeOffset.UtcNow;
        OnPropertyChanged(nameof(NotepadPreview));
        OnPropertyChanged(nameof(UpdatedAt));
        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
    }

    public async Task SaveMetadataAsync()
    {
        _item.UpdatedAt = DateTimeOffset.UtcNow;
        await _counterService.UpdateCounterAsync(_item);
        OnPropertyChanged(nameof(UpdatedAt));
        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
    }

    public async Task AppendTimestampToNotepadAsync()
    {
        var stamp = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm}] ";
        NotepadContent = string.IsNullOrEmpty(NotepadContent)
            ? stamp
            : $"{NotepadContent.TrimEnd()}\n{stamp}";
        await SaveNotepadAsync();
    }

    public async Task AppendChecklistItemToNotepadAsync()
    {
        const string itemPrefix = "- [ ] ";
        NotepadContent = string.IsNullOrEmpty(NotepadContent)
            ? itemPrefix
            : $"{NotepadContent.TrimEnd()}\n{itemPrefix}";
        await SaveNotepadAsync();
    }

    private void OpenStickyNote()
    {
        IsStickyWindowOpen = true;
        WeakReferenceMessenger.Default.Send(new OpenStickyNoteMessage(this));
    }

    public async Task ToggleAlwaysOnTopAsync()
    {
        IsAlwaysOnTop = !IsAlwaysOnTop;
        await SaveMetadataAsync();
    }

    public async Task TogglePinAsync()
    {
        IsPinnedToDashboard = !IsPinnedToDashboard;
        await SaveMetadataAsync();
    }

    public async Task ToggleArchiveAsync()
    {
        IsArchived = !IsArchived;
        await SaveMetadataAsync();
    }

    public async Task ResetCounterAsync()
    {
        var memo = string.IsNullOrWhiteSpace(PendingStepMemo) ? "Manual reset" : PendingStepMemo;
        var result = await _counterService.ResetCounterAsync(_item.Id, memo, isScheduledAutoReset: false);
        SyncFromModel(result.Counter);
        RecentLogs.Insert(0, result.LogEntry);
        OnPropertyChanged(nameof(LastTwoLogs));
        OnPropertyChanged(nameof(LatestLogSummaryText));
        LatestLogEntryId = result.LogEntry.Id;
        WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item, result));
    }

    public async Task DismissReminderAsync()
    {
        if (_reminderEngine != null)
        {
            await _reminderEngine.DismissReminderAsync(_item.Id);
            var refreshed = await _counterService.GetCounterAsync(_item.Id);
            if (refreshed != null)
            {
                SyncFromModel(refreshed);
                WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
            }
        }
        else
        {
            IsUrgentBadgeActive = false;
            await SaveMetadataAsync();
        }
    }

    public async Task SnoozeReminderAsync()
    {
        if (_reminderEngine != null)
        {
            await _reminderEngine.SnoozeReminderAsync(_item.Id, TimeSpan.FromMinutes(15));
            var refreshed = await _counterService.GetCounterAsync(_item.Id);
            if (refreshed != null)
            {
                SyncFromModel(refreshed);
                WeakReferenceMessenger.Default.Send(new CounterUpdatedMessage(_item));
            }
        }
    }

    public async Task RefreshLogsAsync()
    {
        var logs = await _counterService.GetHistoryAsync(_item.Id, 200);
        RecentLogs.Clear();
        foreach (var entry in logs)
        {
            RecentLogs.Add(entry);
        }
        LatestLogEntryId = RecentLogs.FirstOrDefault()?.Id;
        OnPropertyChanged(nameof(LastTwoLogs));
        OnPropertyChanged(nameof(LatestLogSummaryText));
    }

    public void SyncFromModel(CounterItem updated)
    {
        if (updated == null || updated.Id != _item.Id)
        {
            return;
        }

        _item = updated;
        OnPropertyChanged(nameof(Item));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CurrentValue));
        OnPropertyChanged(nameof(DefaultStep));
        OnPropertyChanged(nameof(InitialValue));
        OnPropertyChanged(nameof(NotepadContent));
        OnPropertyChanged(nameof(NotepadPreview));
        OnPropertyChanged(nameof(CategoryTag));
        OnPropertyChanged(nameof(HasCategoryTag));
        OnPropertyChanged(nameof(ColorTheme));
        OnPropertyChanged(nameof(ColorBrushHex));
        OnPropertyChanged(nameof(IsPinnedToDashboard));
        OnPropertyChanged(nameof(IsStickyWindowOpen));
        OnPropertyChanged(nameof(IsAlwaysOnTop));
        OnPropertyChanged(nameof(IsArchived));
        OnPropertyChanged(nameof(TargetValue));
        OnPropertyChanged(nameof(HasTarget));
        OnPropertyChanged(nameof(TargetBehavior));
        OnPropertyChanged(nameof(ProgressPercentage));
        OnPropertyChanged(nameof(TargetSummaryText));
        OnPropertyChanged(nameof(ReminderMode));
        OnPropertyChanged(nameof(NextReminderAt));
        OnPropertyChanged(nameof(RecurringReminderInterval));
        OnPropertyChanged(nameof(IsUrgentBadgeActive));
        OnPropertyChanged(nameof(AutoResetPeriod));
        OnPropertyChanged(nameof(LastResetAt));
        OnPropertyChanged(nameof(QuickIncrementHotkey));
        OnPropertyChanged(nameof(UpdatedAt));
        OnPropertyChanged(nameof(LatestLogSummaryText));
    }

    public static string GetHexForColorTheme(StickerColorTheme theme) => theme switch
    {
        StickerColorTheme.Yellow => "#FFF4B8",
        StickerColorTheme.Mint => "#C9F5D9",
        StickerColorTheme.Sky => "#C8EBFF",
        StickerColorTheme.Lavender => "#E3D4FF",
        StickerColorTheme.Coral => "#FFD4CC",
        StickerColorTheme.Charcoal => "#2D3139",
        StickerColorTheme.SystemMica => "#F3F4F6",
        _ => "#FFF4B8"
    };
}
