namespace MemoCounter.Core.Models;

public enum StickerColorTheme
{
    Yellow = 0,
    Mint = 1,
    Sky = 2,
    Lavender = 3,
    Coral = 4,
    Charcoal = 5,
    SystemMica = 6
}

public enum ResetPeriod
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public enum TargetBehavior
{
    None = 0,
    GoalCelebrate = 1,
    LimitWarning = 2
}

public enum ReminderMode
{
    None = 0,
    VisualBadgeOnly = 1,
    WindowsToast = 2,
    Both = 3
}

public class CounterItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "New Counter";
    public int CurrentValue { get; set; } = 0;
    public int DefaultStep { get; set; } = 1;
    public int InitialValue { get; set; } = 0;
    public string NotepadContent { get; set; } = string.Empty;
    public string CategoryTag { get; set; } = string.Empty;
    public StickerColorTheme ColorTheme { get; set; } = StickerColorTheme.Yellow;
    public bool IsPinnedToDashboard { get; set; }
    public bool IsStickyWindowOpen { get; set; }
    public bool IsAlwaysOnTop { get; set; } = true;
    public double? StickyWindowX { get; set; }
    public double? StickyWindowY { get; set; }
    public double StickyWindowWidth { get; set; } = 280;
    public double StickyWindowHeight { get; set; } = 320;
    public bool IsArchived { get; set; }
    public int? TargetValue { get; set; }
    public TargetBehavior TargetBehavior { get; set; } = TargetBehavior.None;
    public ReminderMode ReminderMode { get; set; } = ReminderMode.None;
    public DateTimeOffset? NextReminderAt { get; set; }
    public TimeSpan? RecurringReminderInterval { get; set; }
    public bool IsUrgentBadgeActive { get; set; }
    public ResetPeriod AutoResetPeriod { get; set; } = ResetPeriod.None;
    public DateTimeOffset? LastResetAt { get; set; }
    public string? QuickIncrementHotkey { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
