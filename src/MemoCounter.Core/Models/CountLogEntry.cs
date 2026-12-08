namespace MemoCounter.Core.Models;

public enum LogChangeType
{
    Increment = 0,
    Decrement = 1,
    ManualSet = 2,
    ManualReset = 3,
    ScheduledAutoReset = 4
}

public class CountLogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CounterId { get; set; }
    public int Delta { get; set; }
    public int PreviousValue { get; set; }
    public int NewValue { get; set; }
    public LogChangeType ChangeType { get; set; } = LogChangeType.Increment;
    public string StepMemo { get; set; } = string.Empty;
    public string? PeriodLabel { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public class StepResult
{
    public CounterItem Counter { get; set; } = null!;
    public CountLogEntry LogEntry { get; set; } = null!;
    public bool GoalJustReached { get; set; }
    public bool LimitExceeded { get; set; }
}
