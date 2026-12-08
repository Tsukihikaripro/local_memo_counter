using MemoCounter.Core.Data;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;
using Xunit;

namespace MemoCounter.Core.Tests;

public sealed class CounterServiceTests : IDisposable
{
    private readonly string _artifactsDir;
    private readonly string _dbPath;
    private readonly MemoCounterDb _db;
    private readonly CounterService _service;

    public CounterServiceTests()
    {
        _artifactsDir = Path.Combine(".", "test_artifacts", $"counter_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_artifactsDir);
        _dbPath = Path.Combine(_artifactsDir, "test_memocounter.db");
        _db = new MemoCounterDb(_dbPath);
        _service = new CounterService(_db);
    }

    [Fact]
    public async Task CreateCounter_WithNotepadTagsColorAndTargets_PersistsAllProperties()
    {
        await _db.InitializeAsync();

        var item = new CounterItem
        {
            Title = "Daily Water Intake",
            CurrentValue = 1,
            InitialValue = 0,
            DefaultStep = 1,
            NotepadContent = "# Hydration Notes\n- Drink 250ml per glass",
            CategoryTag = "Health",
            ColorTheme = StickerColorTheme.Mint,
            IsPinnedToDashboard = true,
            TargetValue = 8,
            TargetBehavior = TargetBehavior.GoalCelebrate
        };

        var created = await _service.CreateCounterAsync(item);
        var loaded = await _service.GetCounterAsync(created.Id);

        Assert.NotNull(loaded);
        Assert.Equal("Daily Water Intake", loaded!.Title);
        Assert.Equal(1, loaded.CurrentValue);
        Assert.Equal("# Hydration Notes\n- Drink 250ml per glass", loaded.NotepadContent);
        Assert.Equal("Health", loaded.CategoryTag);
        Assert.Equal(StickerColorTheme.Mint, loaded.ColorTheme);
        Assert.True(loaded.IsPinnedToDashboard);
        Assert.Equal(8, loaded.TargetValue);
        Assert.Equal(TargetBehavior.GoalCelebrate, loaded.TargetBehavior);
    }

    [Fact]
    public async Task ApplyStepAsync_IncrementAndDecrementWithStepMemos_UpdatesValueAndLogsHistory()
    {
        await _db.InitializeAsync();

        var counter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Bug Fixes",
            CurrentValue = 0,
            DefaultStep = 1
        });

        var step1 = await _service.ApplyStepAsync(counter.Id, 3, "Resolved login timeout issue");
        Assert.Equal(3, step1.Counter.CurrentValue);
        Assert.Equal(3, step1.LogEntry.Delta);
        Assert.Equal(0, step1.LogEntry.PreviousValue);
        Assert.Equal(3, step1.LogEntry.NewValue);
        Assert.Equal(LogChangeType.Increment, step1.LogEntry.ChangeType);
        Assert.Equal("Resolved login timeout issue", step1.LogEntry.StepMemo);

        var step2 = await _service.ApplyStepAsync(counter.Id, -1, "Reverted duplicate ticket count");
        Assert.Equal(2, step2.Counter.CurrentValue);
        Assert.Equal(-1, step2.LogEntry.Delta);
        Assert.Equal(3, step2.LogEntry.PreviousValue);
        Assert.Equal(2, step2.LogEntry.NewValue);
        Assert.Equal(LogChangeType.Decrement, step2.LogEntry.ChangeType);
        Assert.Equal("Reverted duplicate ticket count", step2.LogEntry.StepMemo);

        var history = await _service.GetHistoryAsync(counter.Id);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public async Task UpdateLatestStepMemoAsync_UpdatesLogEntryMemoInline()
    {
        await _db.InitializeAsync();

        var counter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Pomodoro Sessions",
            CurrentValue = 0
        });

        var stepResult = await _service.ApplyStepAsync(counter.Id, 1, string.Empty);
        await _service.UpdateLatestStepMemoAsync(stepResult.LogEntry.Id, "Completed API design review");

        var history = await _service.GetHistoryAsync(counter.Id);
        Assert.Single(history);
        Assert.Equal("Completed API design review", history[0].StepMemo);
    }

    [Fact]
    public async Task UndoLastStepAsync_RestoresPreviousValueAndRemovesLatestLog()
    {
        await _db.InitializeAsync();

        var counter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Inventory Boxes",
            CurrentValue = 10
        });

        await _service.ApplyStepAsync(counter.Id, 5, "Added morning shipment");
        await _service.ApplyStepAsync(counter.Id, -2, "Damaged boxes removed");

        var undoneCounter = await _service.UndoLastStepAsync(counter.Id);
        Assert.NotNull(undoneCounter);
        Assert.Equal(15, undoneCounter!.CurrentValue);

        var history = await _service.GetHistoryAsync(counter.Id);
        Assert.Single(history);
        Assert.Equal("Added morning shipment", history[0].StepMemo);
    }

    [Fact]
    public async Task ApplyStepAsync_DetectsGoalCelebrateAndLimitWarningInStepResult()
    {
        await _db.InitializeAsync();

        var goalCounter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Read Chapters",
            CurrentValue = 4,
            TargetValue = 5,
            TargetBehavior = TargetBehavior.GoalCelebrate
        });

        var goalStep = await _service.ApplyStepAsync(goalCounter.Id, 1, "Finished Chapter 5");
        Assert.True(goalStep.GoalJustReached);
        Assert.False(goalStep.LimitExceeded);

        var limitCounter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Daily Espresso Cups",
            CurrentValue = 2,
            TargetValue = 3,
            TargetBehavior = TargetBehavior.LimitWarning
        });

        var limitStep = await _service.ApplyStepAsync(limitCounter.Id, 2, "Double shot afternoon");
        Assert.False(limitStep.GoalJustReached);
        Assert.True(limitStep.LimitExceeded);

        var exactLimitCounter = await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Exact limit",
            CurrentValue = 2,
            TargetValue = 3,
            TargetBehavior = TargetBehavior.LimitWarning
        });
        var exactLimitStep = await _service.ApplyStepAsync(exactLimitCounter.Id, 1);
        Assert.True(exactLimitStep.LimitExceeded);
    }

    [Fact]
    public async Task ApplyStepAsync_ConcurrentSteps_DoNotLoseCountsOrLogs()
    {
        await _db.InitializeAsync();
        var counter = await _service.CreateCounterAsync(new CounterItem { Title = "Concurrent", CurrentValue = 10 });

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _service.ApplyStepAsync(counter.Id, 1)));

        var updated = await _service.GetCounterAsync(counter.Id);
        var history = await _service.GetHistoryAsync(counter.Id);
        Assert.NotNull(updated);
        Assert.Equal(20, updated!.CurrentValue);
        Assert.Equal(10, history.Count);
    }

    [Fact]
    public async Task ChangeCounterAsync_FailedLogInsert_RollsBackCounterUpdate()
    {
        await _db.InitializeAsync();
        var counter = await _service.CreateCounterAsync(new CounterItem { Title = "Rollback", CurrentValue = 5 });
        var failed = false;

        try
        {
            await _db.ChangeCounterAsync(counter.Id, current =>
            {
                current.CurrentValue = 99;
                return (current, new CountLogEntry
                {
                    Id = Guid.NewGuid(),
                    CounterId = Guid.NewGuid(),
                    PreviousValue = 5,
                    NewValue = 99,
                    Delta = 94,
                    ChangeType = LogChangeType.Increment,
                    Timestamp = DateTimeOffset.UtcNow
                });
            });
        }
        catch (InvalidOperationException)
        {
            failed = true;
        }

        var loaded = await _service.GetCounterAsync(counter.Id);
        var history = await _service.GetHistoryAsync(counter.Id);
        Assert.True(failed);
        Assert.NotNull(loaded);
        Assert.Equal(5, loaded!.CurrentValue);
        Assert.Equal(0, history.Count);
    }

    [Fact]
    public async Task GetCountersAsync_SearchesByTitleTagAndNotepadContent()
    {
        await _db.InitializeAsync();

        await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Sprint PR Reviews",
            CategoryTag = "Engineering",
            NotepadContent = "Check unit tests and architecture rules",
            ColorTheme = StickerColorTheme.Sky
        });

        await _service.CreateCounterAsync(new CounterItem
        {
            Title = "Gym Sets",
            CategoryTag = "Fitness",
            NotepadContent = "Bench press and barbell squats",
            ColorTheme = StickerColorTheme.Coral
        });

        var byTitle = await _service.GetCountersAsync(searchQuery: "Sprint");
        Assert.Single(byTitle);
        Assert.Equal("Sprint PR Reviews", byTitle[0].Title);

        var byTag = await _service.GetCountersAsync(searchQuery: "Fitness");
        Assert.Single(byTag);
        Assert.Equal("Gym Sets", byTag[0].Title);

        var byNotepad = await _service.GetCountersAsync(searchQuery: "barbell");
        Assert.Single(byNotepad);
        Assert.Equal("Gym Sets", byNotepad[0].Title);

        var byColor = await _service.GetCountersAsync(colorFilter: StickerColorTheme.Sky);
        Assert.Single(byColor);
        Assert.Equal("Sprint PR Reviews", byColor[0].Title);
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
