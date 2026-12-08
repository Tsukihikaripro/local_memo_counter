namespace MemoCounter.Core.Models;

public enum AppLanguage
{
    English = 0,
    SimplifiedChinese = 1,
    Japanese = 2,
    FollowSystem = 3
}

public enum AppLaunchMode
{
    DashboardAndStickies = 0,
    StickiesOnly = 1,
    SystemTrayMinimized = 2
}

public enum StepMemoBehavior
{
    InstantWithInlineMemo = 0,
    PromptBeforeIncrement = 1,
    NoStepMemoByDefault = 2
}

public class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.FollowSystem;
    public AppLaunchMode LaunchMode { get; set; } = AppLaunchMode.DashboardAndStickies;
    public bool EnableSystemTrayIcon { get; set; } = true;
    public bool CloseDashboardToTray { get; set; } = true;
    public bool EnableGlobalHotkeys { get; set; } = true;
    public StepMemoBehavior StepMemoBehavior { get; set; } = StepMemoBehavior.InstantWithInlineMemo;
    public string DataDirectoryPath { get; set; } = "./data";
    public string AppTheme { get; set; } = "Follow System";
    public double StickyNoteOpacity { get; set; } = 0.96;
}
