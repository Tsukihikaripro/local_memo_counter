using MemoCounter.Core.Data;
using MemoCounter.Core.Models;

namespace MemoCounter.Core.Services;

public class CounterService
{
    private readonly MemoCounterDb _db;

    public CounterService(MemoCounterDb db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<CounterItem> CreateCounterAsync(CounterItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (item.Id == Guid.Empty)
        {
            item.Id = Guid.NewGuid();
        }

        var now = DateTimeOffset.UtcNow;
        if (item.CreatedAt == default)
        {
            item.CreatedAt = now;
        }
        item.UpdatedAt = now;
        item.LastResetAt ??= now;

        await _db.UpsertCounterAsync(item).ConfigureAwait(false);
        return item;
    }

    public async Task<IReadOnlyList<CounterItem>> GetCountersAsync(
        string? searchQuery = null,
        string? categoryFilter = null,
        StickerColorTheme? colorFilter = null,
        bool includeArchived = false)
    {
        var counters = await _db.GetCountersAsync(includeArchived).ConfigureAwait(false);
        IEnumerable<CounterItem> filtered = counters;

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var query = searchQuery.Trim();
            filtered = filtered.Where(c =>
                c.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.CategoryTag.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                c.NotepadContent.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(categoryFilter))
        {
            var cat = categoryFilter.Trim();
            filtered = filtered.Where(c =>
                string.Equals(c.CategoryTag, cat, StringComparison.OrdinalIgnoreCase));
        }

        if (colorFilter.HasValue)
        {
            filtered = filtered.Where(c => c.ColorTheme == colorFilter.Value);
        }

        return filtered.ToList();
    }

    public Task<CounterItem?> GetCounterAsync(Guid counterId)
    {
        return _db.GetCounterByIdAsync(counterId);
    }

    public async Task<CounterItem> UpdateCounterAsync(CounterItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.UpsertCounterAsync(item).ConfigureAwait(false);
        return item;
    }

    public Task DeleteCounterAsync(Guid counterId)
    {
        return _db.DeleteCounterAsync(counterId);
    }

    public async Task<StepResult> ApplyStepAsync(Guid counterId, int delta, string? stepMemo = null)
    {
        var change = await _db.ChangeCounterAsync(counterId, counter =>
        {
            var previousValue = counter.CurrentValue;
            var newValue = previousValue + delta;
            var now = DateTimeOffset.UtcNow;
            counter.CurrentValue = newValue;
            counter.UpdatedAt = now;
            return (counter, new CountLogEntry
            {
                Id = Guid.NewGuid(),
                CounterId = counter.Id,
                Delta = delta,
                PreviousValue = previousValue,
                NewValue = newValue,
                ChangeType = delta >= 0 ? LogChangeType.Increment : LogChangeType.Decrement,
                StepMemo = stepMemo?.Trim() ?? string.Empty,
                Timestamp = now
            });
        }).ConfigureAwait(false);

        return BuildStepResult(change.Counter, change.LogEntry, change.LogEntry.PreviousValue, change.LogEntry.NewValue);
    }

    public async Task<StepResult> ResetCounterAsync(
        Guid counterId,
        string? reasonMemo = null,
        bool isScheduledAutoReset = false,
        string? periodLabel = null)
    {
        var change = await _db.ChangeCounterAsync(counterId, counter =>
        {
            var previousValue = counter.CurrentValue;
            var newValue = counter.InitialValue;
            var now = DateTimeOffset.UtcNow;
            counter.CurrentValue = newValue;
            counter.LastResetAt = now;
            counter.UpdatedAt = now;
            var defaultMemo = isScheduledAutoReset
                ? $"Scheduled auto-reset ({periodLabel ?? counter.AutoResetPeriod.ToString()}). Previous final count: {previousValue}"
                : $"Reset to {newValue} (was {previousValue})";
            return (counter, new CountLogEntry
            {
                Id = Guid.NewGuid(),
                CounterId = counter.Id,
                Delta = newValue - previousValue,
                PreviousValue = previousValue,
                NewValue = newValue,
                ChangeType = isScheduledAutoReset ? LogChangeType.ScheduledAutoReset : LogChangeType.ManualReset,
                StepMemo = !string.IsNullOrWhiteSpace(reasonMemo) ? reasonMemo.Trim() : defaultMemo,
                PeriodLabel = periodLabel,
                Timestamp = now
            });
        }).ConfigureAwait(false);

        return BuildStepResult(change.Counter, change.LogEntry, change.LogEntry.PreviousValue, change.LogEntry.NewValue);
    }

    public Task UpdateLatestStepMemoAsync(Guid logEntryId, string memo)
    {
        return _db.UpdateLogEntryMemoAsync(logEntryId, memo?.Trim() ?? string.Empty);
    }

    public Task UpdateReminderStateAsync(CounterItem counter, DateTimeOffset updatedAt)
    {
        ArgumentNullException.ThrowIfNull(counter);
        counter.UpdatedAt = updatedAt;
        return _db.UpdateReminderStateAsync(counter.Id, counter.ReminderMode, counter.IsUrgentBadgeActive, counter.NextReminderAt, updatedAt);
    }

    public async Task<CounterItem?> UndoLastStepAsync(Guid counterId)
    {
        return await _db.UndoLatestChangeAsync(counterId, DateTimeOffset.UtcNow).ConfigureAwait(false);
    }

    public async Task<CounterItem?> UpdateNotepadAsync(Guid counterId, string markdownText)
    {
        var counter = await _db.GetCounterByIdAsync(counterId).ConfigureAwait(false);
        if (counter is null)
        {
            return null;
        }

        counter.NotepadContent = markdownText ?? string.Empty;
        counter.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.UpsertCounterAsync(counter).ConfigureAwait(false);
        return counter;
    }

    public Task<IReadOnlyList<CountLogEntry>> GetHistoryAsync(Guid counterId, int limit = 200)
    {
        return _db.GetLogsForCounterAsync(counterId, limit);
    }

    private static StepResult BuildStepResult(CounterItem counter, CountLogEntry logEntry, int previousValue, int newValue)
    {
        bool goalJustReached = false;
        bool limitExceeded = false;

        if (counter.TargetValue.HasValue)
        {
            var target = counter.TargetValue.Value;
            if (counter.TargetBehavior == TargetBehavior.GoalCelebrate)
            {
                goalJustReached = previousValue < target && newValue >= target;
            }
            else if (counter.TargetBehavior == TargetBehavior.LimitWarning)
            {
                limitExceeded = newValue >= target;
            }
        }

        return new StepResult
        {
            Counter = counter,
            LogEntry = logEntry,
            GoalJustReached = goalJustReached,
            LimitExceeded = limitExceeded
        };
    }
}
