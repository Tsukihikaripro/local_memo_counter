# MemoCounter (Windows 11 Local Counter & Sticky Notepad)

**MemoCounter** is a Windows 11 desktop application built with **.NET 8 and WPF** that combines multi-purpose counters, step-by-step increment/decrement audit memos, rich per-counter scratchpad notepads, detachable always-on-top desktop sticky note widgets, scheduled auto-resets, reminders, and global hotkeys—all backed by a strictly portable, folder-contained local SQLite database.

---

## Strict Local-Folder Storage Guarantee

> **Important Architectural Rule:**
> MemoCounter is 100% self-contained within its project/application folder (`c:\Users\Brick\Documents\local_counter`).
> - **No files are ever written to external user-profile app-data directories, system temporary folders, or the Windows Registry.**
> - All runtime SQLite databases (`memocounter.db`), configuration files (`settings.json`), automatic backups, and exports default strictly to `./data` inside the local application/project directory.
> - All automated unit test artifacts and temporary test databases run exclusively inside `./test_artifacts` within the workspace and clean up after execution.

---

## Core Features

### 1. Multi-Counter Dashboard & Instant Step Memos
- **Flexible Counting:** Increment (`+`), decrement (`-`), apply custom delta steps (`+5`, `-10`, etc.), or manually set values.
- **Step-Level Memos (`CountLogEntry`):** Attach a context note to any increment or decrement (e.g., `"+1 — Answered support ticket #402"`, `"-2 — Cancelled duplicate orders"`).
- **Configurable Step-Memo Workflow (`StepMemoBehavior`):**
  - `InstantWithInlineMemo`: Immediately applies the count change and reveals a non-intrusive inline `StepMemoQuickBar` to type or edit the reason for the last step.
  - `PromptBeforeIncrement`: Prompts for a step memo before applying the change.
  - `NoStepMemoByDefault`: Silent one-click counting with on-demand memo editing in the history timeline.
- **One-Click Undo (`UndoLastStepAsync`):** Reverts the latest step log entry and restores the counter's previous value.
- **Goals & Limits (`TargetBehavior`):**
  - `GoalCelebrate`: Tracks progress percentage toward a target goal and triggers a celebration state when reached.
  - `LimitWarning`: Warns when a counter reaches or exceeds a defined threshold limit.

### 2. Per-Counter Notepad & Step History Timeline
- **Dedicated Scratchpad (`NotepadContent`):** Every counter includes a persistent multi-line Markdown/text notepad with quick-insert helpers (`+ Timestamp` and `+ Checklist Item`).
- **Complete Audit Log:** Every manual change, step memo, manual reset, and scheduled auto-reset is recorded in SQLite with full timestamp, delta, previous/new value, and period labels.
- **Instant Search & Filtering:** Search across counter titles, category tags (`CategoryTag`), and full notepad contents (`NotepadContent`), or filter by navigation category (`All`, `Pinned`, `Urgent`, `Archived`) and color theme.

### 3. Floating Desktop Sticky Note Windows (`StickyNoteWindow`)
- **Detachable Mini-Widgets:** Pop any counter out of the main dashboard into an independent floating Windows 11 sticky note window.
- **Always-on-Top & Opacity Control:** Pin sticky notes above other desktop applications (`IsAlwaysOnTop`) and adjust window opacity in settings.
- **7 Color Themes (`StickerColorTheme`):** `Yellow`, `Mint`, `Sky`, `Lavender`, `Coral`, `Charcoal`, and `SystemMica` with dark/light-aware palettes.
- **Collapsible Drawer:** Keep the sticky note compact with just `- / Value / +` controls, or expand the bottom drawer to switch between the live **Counter Notepad** and **Recent Step Memos**.
- **Bounds Persistence:** Remembers open state, screen coordinates (`StickyWindowX`, `StickyWindowY`), and dimensions (`StickyWindowWidth`, `StickyWindowHeight`) across sessions.

### 4. Reminders & Scheduled Auto-Reset Engine (`ReminderAndResetEngine`)
- **Scheduled Auto-Resets (`ResetPeriod`):**
  - Configure counters to automatically reset `Daily`, `Weekly` (ISO week boundaries), or `Monthly`.
  - When a period rolls over, `EvaluateTickAsync` resets `CurrentValue` back to `InitialValue` and writes a `ScheduledAutoReset` log entry preserving the prior period's final count and human-readable `PeriodLabel` (e.g., `"2026-11-10"`, `"2026-W45"`, `"2026-10"`).
- **Due Reminders & Interactive Windows Notifications (`ReminderMode`):**
  - Supports `VisualBadgeOnly`, `WindowsToast`, or `Both`, with optional `RecurringReminderInterval`.
  - Activates an urgent visual badge (`IsUrgentBadgeActive`) when due, supports snoozing (`SnoozeReminderAsync`) and dismissing (`DismissReminderAsync`), and provides interactive Windows 11 toast notifications with inline step-memo input and `+1 Count` / `Snooze 15m` actions.

### 5. System Tray, Launch Modes & Global Hotkeys
- **Interface Language:** In **Settings & Export → Language**, the default **Follow System** uses the Windows display language and falls back to English for unsupported languages. You can also choose **English**, **简体中文** (Simplified Chinese), or **日本語** (Japanese). Save settings, then exit and reopen MemoCounter to apply the change.
- **Launch Modes (`AppLaunchMode`):** Start with `DashboardAndStickies`, `StickiesOnly` (desktop widgets without main window), or `SystemTrayMinimized`.
- **Global Hotkeys (`TrayAndHotkeyService`):** Register system-wide keyboard shortcuts (`QuickIncrementHotkey` via Win32 `RegisterHotKey`) to increment counters from any active application.

### 6. Local Export & Backup (`ExportAndBackupService`)
- **Full Data Portability:** Export all counters, notepad contents, and step-memo histories to:
  - **JSON** (`.json` structured snapshot)
  - **CSV** (`.csv` tabular log export)
  - **Markdown Folder** (one `.md` file per counter containing metadata, Notepad text, and a Markdown table of step logs)
- **Database Snapshots:** One-click SQLite database backup directly inside `./data/backups`.

---

## Project Architecture & Layout

```text
local_counter/
├── MemoCounter.sln                              # Visual Studio Solution (.NET 8)
├── README.md                                    # Project documentation
├── data/                                        # Runtime local SQLite DB, settings.json, backups & exports
├── src/
│   ├── MemoCounter.Core/                        # Pure .NET 8 Domain, SQLite Data & Service Layer
│   │   ├── MemoCounter.Core.csproj
│   │   ├── Models/
│   │   │   ├── CounterItem.cs                   # Counter entity & enums (StickerColorTheme, ResetPeriod, etc.)
│   │   │   ├── CountLogEntry.cs                 # Audit log entry, LogChangeType & StepResult
│   │   │   └── AppSettings.cs                   # Portable settings model defaulting to ./data
│   │   ├── Data/
│   │   │   └── MemoCounterDb.cs                 # Microsoft.Data.Sqlite repository (WAL mode)
│   │   └── Services/
│   │       ├── CounterService.cs                # CRUD, ApplyStepAsync, Undo, Search, Notepad & Reset logic
│   │       ├── ReminderAndResetEngine.cs        # Periodic auto-reset boundary & reminder evaluation engine
│   │       └── ExportAndBackupService.cs        # Settings JSON persistence, JSON/CSV/Markdown exports & DB backup
│   │
│   └── MemoCounter.App/                         # WPF desktop application
│       ├── MemoCounter.App.csproj
│       ├── app.manifest
│       ├── MemoCounterDesktopApp.cs              # WPF windows, lifecycle, tray/hotkeys & 15s timer
│       ├── ViewModels/
│       │   ├── Messages.cs                      # WeakReferenceMessenger cross-window sync messages
│       │   ├── CounterCardViewModel.cs          # Per-counter state, step-memo commands & progress calc
│       │   ├── MainViewModel.cs                 # Dashboard filtering, search & collection management
│       │   ├── StickyNoteViewModel.cs           # Floating sticker state & collapsible drawer tabs
│       │   └── SettingsViewModel.cs             # AppSettings binding, export & backup commands
│
└── tests/
    └── MemoCounter.Core.Tests/                  # xUnit Automated Test Suite (.NET 8)
        ├── MemoCounter.Core.Tests.csproj
        ├── CounterServiceTests.cs               # CRUD, step memos, inline edits, undo, targets & search tests
        ├── ReminderAndResetEngineTests.cs       # Daily/Weekly/Monthly rollovers, reminders, snooze & dismiss
        └── ExportAndBackupServiceTests.cs       # JSON/CSV/Markdown exports, DB backup & local AppSettings tests
```

---

## Quick Start (Ready-to-Run Windows 11 Desktop App)

MemoCounter comes pre-compiled and ready to launch immediately out-of-the-box on Windows 11 (using the installed `.NET 8.0.26` Windows Desktop Runtime and Windows 11 native `winsqlite3.dll` with zero external SDK or Visual Studio installation required):

- **Double-click to launch:**
  - `MemoCounter.exe` (or `Run-MemoCounter.cmd` in the project root, or `app\MemoCounter.exe`)
- **Run automated unit tests (`MemoCounter.Core.Tests`):**
  ```powershell
  .\MemoCounter.exe --test
  # or
  .\Run-Tests.cmd
  ```
- **Run headless smoke verification (initializes `./data/memocounter.db`, `./data/settings.json`, exports & backups):**
  ```powershell
  .\MemoCounter.exe --smoke-test
  ```

---

## Building and Running from Source

### Prerequisites
- **Windows 11** (version 22H2 / build 22621 or later recommended)
- **.NET 8.0 SDK** (`net8.0` and `net8.0-windows10.0.22621.0`)

### Build Core Library & Run Unit Tests
All core business logic, SQLite persistence, auto-reset period calculations, reminder triggers, and export services are decoupled in `MemoCounter.Core` (`net8.0`) and can be built and tested via standard .NET CLI commands from the repository root:

```powershell
# Restore packages
dotnet restore MemoCounter.sln

# Build the Core library and xUnit test suite
dotnet build tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release

# Execute all unit tests (creates and cleans ./test_artifacts inside the workspace)
dotnet test tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release --logger "console;verbosity=normal"
```

### Build & Launch the WPF Desktop App
```powershell
# Build the unpackaged Windows desktop application
dotnet build src/MemoCounter.App/MemoCounter.App.csproj -c Release

# Run the application
dotnet run --project src/MemoCounter.App/MemoCounter.App.csproj -c Release
```
