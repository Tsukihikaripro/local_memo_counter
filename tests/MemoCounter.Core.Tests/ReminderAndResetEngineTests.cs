using MemoCounter.Core.Data;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;
using Xunit;

namespace MemoCounter.Core.Tests;

public sealed class ReminderAndResetEngineTests : IDisposable
{
    private readonly string _artifactsDir;
    private readonly string _dbPath;
    private readonly MemoCounterDb _db;
    private readonly CounterService _counterService;
    private readonly ReminderAndResetEngine _engine;

    public ReminderAndResetEngineTests()
    {
        _artifactsDir = Path.Combine(".", "test_artifacts", $"reminder_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_artifactsDir);
        _dbPath = Path.Combine(_artifactsDir, "test_reminders.db");
        _db = new MemoCounterDb(_dbPath);
        _counterService = new CounterService(_db);
        _engine = new ReminderAndResetEngine(_counterService);
    }

    [Fact]
    public async Task EvaluateTickAsync_DailyWeeklyAndMonthlyRollovers_ResetsToInitialValueAndLogsPeriodLabel()
    {
        await _db.InitializeAsync();

        var previousDay = new DateTimeOffset(2026, 11, 10, 14, 0, 0, TimeSpan.Zero);
        var previousWeek = new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero);
        var previousMonth = new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 11, 11, 9, 30, 0, TimeSpan.Zero);

        var dailyCounter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Daily Standup Notes",
            CurrentValue = 7,
            InitialValue = 0,
            AutoResetPeriod = ResetPeriod.Daily,
            LastResetAt = previousDay
        });

        var weeklyCounter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Weekly Workouts",
            CurrentValue = 4,
            InitialValue = 1,
            AutoResetPeriod = ResetPeriod.Weekly,
            LastResetAt = previousWeek
        });

        var monthlyCounter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Monthly Books",
            CurrentValue = 3,
            InitialValue = 0,
            AutoResetPeriod = ResetPeriod.Monthly,
            LastResetAt = previousMonth
        });

        var autoResetResults = new List<StepResult>();
        _engine.AutoResetCompleted += (_, result) => autoResetResults.Add(result);

        var affected = await _engine.EvaluateTickAsync(now);

        Assert.Equal(3, autoResetResults.Count);
        Assert.Contains(affected, c => c.Id == dailyCounter.Id);
        Assert.Contains(affected, c => c.Id == weeklyCounter.Id);
        Assert.Contains(affected, c => c.Id == monthlyCounter.Id);

        var updatedDaily = await _counterService.GetCounterAsync(dailyCounter.Id);
        Assert.NotNull(updatedDaily);
        Assert.Equal(0, updatedDaily!.CurrentValue);
        var dailyLogs = await _counterService.GetHistoryAsync(dailyCounter.Id);
        Assert.Single(dailyLogs);
        Assert.Equal(LogChangeType.ScheduledAutoReset, dailyLogs[0].ChangeType);
        Assert.Equal(7, dailyLogs[0].PreviousValue);
        Assert.Equal(0, dailyLogs[0].NewValue);
        Assert.Equal("2026-11-10", dailyLogs[0].PeriodLabel);

        var updatedWeekly = await _counterService.GetCounterAsync(weeklyCounter.Id);
        Assert.NotNull(updatedWeekly);
        Assert.Equal(1, updatedWeekly!.CurrentValue);
        var weeklyLogs = await _counterService.GetHistoryAsync(weeklyCounter.Id);
        Assert.Single(weeklyLogs);
        Assert.Equal(LogChangeType.ScheduledAutoReset, weeklyLogs[0].ChangeType);
        Assert.Equal(4, weeklyLogs[0].PreviousValue);
        Assert.Equal(1, weeklyLogs[0].NewValue);
        Assert.Equal("2026-W45", weeklyLogs[0].PeriodLabel);

        var updatedMonthly = await _counterService.GetCounterAsync(monthlyCounter.Id);
        Assert.NotNull(updatedMonthly);
        Assert.Equal(0, updatedMonthly!.CurrentValue);
        var monthlyLogs = await _counterService.GetHistoryAsync(monthlyCounter.Id);
        Assert.Single(monthlyLogs);
        Assert.Equal(LogChangeType.ScheduledAutoReset, monthlyLogs[0].ChangeType);
        Assert.Equal(3, monthlyLogs[0].PreviousValue);
        Assert.Equal(0, monthlyLogs[0].NewValue);
        Assert.Equal("2026-10", monthlyLogs[0].PeriodLabel);
    }

    [Fact]
    public async Task EvaluateTickAsync_DueReminder_ActivatesUrgentBadgeAdvancesRecurringSnoozesAndDismisses()
    {
        await _db.InitializeAsync();

        var dueTime = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
        var tickNow = new DateTimeOffset(2026, 11, 11, 10, 5, 0, TimeSpan.Zero);

        var counter = await _counterService.CreateCounterAsync(new CounterItem
        {
            Title = "Stretch Break",
            CurrentValue = 2,
            ReminderMode = ReminderMode.Both,
            NextReminderAt = dueTime,
            RecurringReminderInterval = TimeSpan.FromHours(1),
            IsUrgentBadgeActive = false
        });

        CounterItem? triggeredCounter = null;
        _engine.ReminderTriggered += (_, item) => triggeredCounter = item;

        var triggeredList = await _engine.EvaluateTickAsync(tickNow);

        Assert.NotNull(triggeredCounter);
        Assert.Equal(counter.Id, triggeredCounter!.Id);
        Assert.Contains(triggeredList, c => c.Id == counter.Id);

        var afterTick = await _counterService.GetCounterAsync(counter.Id);
        Assert.NotNull(afterTick);
        Assert.True(afterTick!.IsUrgentBadgeActive);
        Assert.NotNull(afterTick.NextReminderAt);
        Assert.True(afterTick.NextReminderAt > tickNow);

        // Snooze reminder for 15 minutes from tickNow
        await _engine.SnoozeReminderAsync(counter.Id, TimeSpan.FromMinutes(15), tickNow);
        var afterSnooze = await _counterService.GetCounterAsync(counter.Id);
        Assert.NotNull(afterSnooze);
        Assert.False(afterSnooze!.IsUrgentBadgeActive);
        Assert.Equal(tickNow.AddMinutes(15), afterSnooze.NextReminderAt);

        // Trigger again after snooze expires, then dismiss
        var postSnoozeNow = tickNow.AddMinutes(16);
        await _engine.EvaluateTickAsync(postSnoozeNow);
        var reTriggered = await _counterService.GetCounterAsync(counter.Id);
        Assert.True(reTriggered!.IsUrgentBadgeActive);

        await _engine.DismissReminderAsync(counter.Id);
        var afterDismiss = await _counterService.GetCounterAsync(counter.Id);
        Assert.NotNull(afterDismiss);
        Assert.False(afterDismiss!.IsUrgentBadgeActive);
    }

    [Fact]
    public void IsResetDue_UsesTheEvaluationOffsetForCalendarBoundaries()
    {
        var tokyoOffset = TimeSpan.FromHours(9);
        var counter = new CounterItem
        {
            AutoResetPeriod = ResetPeriod.Daily,
            LastResetAt = new DateTimeOffset(2026, 11, 11, 14, 59, 0, TimeSpan.Zero)
        };

        Assert.False(ReminderAndResetEngine.IsResetDue(
            counter,
            new DateTimeOffset(2026, 11, 11, 23, 59, 30, tokyoOffset)));
        Assert.True(ReminderAndResetEngine.IsResetDue(
            counter,
            new DateTimeOffset(2026, 11, 12, 0, 0, 0, tokyoOffset)));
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
