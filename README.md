# MemoCounter

[English](#english) | [简体中文](#zh-cn) | [日本語](#ja)

## English

*Windows 11 Local Counter & Sticky Notepad*

**MemoCounter** is a Windows 11 desktop application built with **.NET 8 and WPF** that combines multi-purpose counters, step-by-step increment/decrement audit memos, rich per-counter scratchpad notepads, detachable always-on-top desktop sticky note widgets, scheduled auto-resets, reminders, and global hotkeys—all backed by a strictly portable, folder-contained local SQLite database.

---

### Strict Local-Folder Storage Guarantee

> **Important Architectural Rule:**
> MemoCounter is 100% self-contained within its project/application folder (`c:\Users\Brick\Documents\local_counter`).
> - **No files are ever written to external user-profile app-data directories, system temporary folders, or the Windows Registry.**
> - All runtime SQLite databases (`memocounter.db`), configuration files (`settings.json`), automatic backups, and exports default strictly to `./data` inside the local application/project directory.
> - All automated unit test artifacts and temporary test databases run exclusively inside `./test_artifacts` within the workspace and clean up after execution.

---

### Core Features

#### 1. Multi-Counter Dashboard & Instant Step Memos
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

#### 2. Per-Counter Notepad & Step History Timeline
- **Dedicated Scratchpad (`NotepadContent`):** Every counter includes a persistent multi-line Markdown/text notepad with quick-insert helpers (`+ Timestamp` and `+ Checklist Item`).
- **Complete Audit Log:** Every manual change, step memo, manual reset, and scheduled auto-reset is recorded in SQLite with full timestamp, delta, previous/new value, and period labels.
- **Instant Search & Filtering:** Search across counter titles, category tags (`CategoryTag`), and full notepad contents (`NotepadContent`), or filter by navigation category (`All`, `Pinned`, `Urgent`, `Archived`) and color theme.

#### 3. Floating Desktop Sticky Note Windows (`StickyNoteWindow`)
- **Detachable Mini-Widgets:** Pop any counter out of the main dashboard into an independent floating Windows 11 sticky note window.
- **Always-on-Top & Opacity Control:** Pin sticky notes above other desktop applications (`IsAlwaysOnTop`) and adjust window opacity in settings.
- **7 Color Themes (`StickerColorTheme`):** `Yellow`, `Mint`, `Sky`, `Lavender`, `Coral`, `Charcoal`, and `SystemMica` with dark/light-aware palettes.
- **Collapsible Drawer:** Keep the sticky note compact with just `- / Value / +` controls, or expand the bottom drawer to switch between the live **Counter Notepad** and **Recent Step Memos**.
- **Bounds Persistence:** Remembers open state, screen coordinates (`StickyWindowX`, `StickyWindowY`), and dimensions (`StickyWindowWidth`, `StickyWindowHeight`) across sessions.

#### 4. Reminders & Scheduled Auto-Reset Engine (`ReminderAndResetEngine`)
- **Scheduled Auto-Resets (`ResetPeriod`):**
  - Configure counters to automatically reset `Daily`, `Weekly` (ISO week boundaries), or `Monthly`.
  - When a period rolls over, `EvaluateTickAsync` resets `CurrentValue` back to `InitialValue` and writes a `ScheduledAutoReset` log entry preserving the prior period's final count and human-readable `PeriodLabel` (e.g., `"2026-11-10"`, `"2026-W45"`, `"2026-10"`).
- **Due Reminders & Interactive Windows Notifications (`ReminderMode`):**
  - Supports `VisualBadgeOnly`, `WindowsToast`, or `Both`, with optional `RecurringReminderInterval`.
  - Activates an urgent visual badge (`IsUrgentBadgeActive`) when due, supports snoozing (`SnoozeReminderAsync`) and dismissing (`DismissReminderAsync`), and provides interactive Windows 11 toast notifications with inline step-memo input and `+1 Count` / `Snooze 15m` actions.

#### 5. System Tray, Launch Modes & Global Hotkeys
- **Interface Language:** In **Settings & Export → Language**, the default **Follow System** uses the Windows display language and falls back to English for unsupported languages. You can also choose **English**, **简体中文** (Simplified Chinese), or **日本語** (Japanese). Save settings, then exit and reopen MemoCounter to apply the change.
- **Launch Modes (`AppLaunchMode`):** Start with `DashboardAndStickies`, `StickiesOnly` (desktop widgets without main window), or `SystemTrayMinimized`.
- **Global Hotkeys (`TrayAndHotkeyService`):** Register system-wide keyboard shortcuts (`QuickIncrementHotkey` via Win32 `RegisterHotKey`) to increment counters from any active application.

#### 6. Local Export & Backup (`ExportAndBackupService`)
- **Full Data Portability:** Export all counters, notepad contents, and step-memo histories to:
  - **JSON** (`.json` structured snapshot)
  - **CSV** (`.csv` tabular log export)
  - **Markdown Folder** (one `.md` file per counter containing metadata, Notepad text, and a Markdown table of step logs)
- **Database Snapshots:** One-click SQLite database backup directly inside `./data/backups`.

---

### Project Architecture & Layout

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

### Quick Start (Ready-to-Run Windows 11 Desktop App)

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

### Building and Running from Source

#### Prerequisites
- **Windows 11** (version 22H2 / build 22621 or later recommended)
- **.NET 8.0 SDK** (`net8.0` and `net8.0-windows10.0.22621.0`)

#### Build Core Library & Run Unit Tests
All core business logic, SQLite persistence, auto-reset period calculations, reminder triggers, and export services are decoupled in `MemoCounter.Core` (`net8.0`) and can be built and tested via standard .NET CLI commands from the repository root:

```powershell
# Restore packages
dotnet restore MemoCounter.sln

# Build the Core library and xUnit test suite
dotnet build tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release

# Execute all unit tests (creates and cleans ./test_artifacts inside the workspace)
dotnet test tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release --logger "console;verbosity=normal"
```

#### Build & Launch the WPF Desktop App
```powershell
# Build the unpackaged Windows desktop application
dotnet build src/MemoCounter.App/MemoCounter.App.csproj -c Release

# Run the application
dotnet run --project src/MemoCounter.App/MemoCounter.App.csproj -c Release
```

---

<a name="zh-cn"></a>

## 简体中文

*Windows 11 本地计数器与桌面便笺*

**MemoCounter** 是一款基于 **.NET 8 和 WPF** 构建的 Windows 11 桌面应用。它集成了多用途计数器、逐次增减的操作备注、每个计数器专用的记事本、可独立显示并置顶的桌面便笺，以及定时自动重置、提醒和全局快捷键。应用使用保存在自身文件夹内的本地 SQLite 数据库，便于随文件夹一起迁移。

---

### 本地文件夹存储保证

> **重要架构约定**
> MemoCounter 所有数据都保存在项目或应用文件夹（`c:\Users\Brick\Documents\local_counter`）内。
> - 不会向用户配置文件中的 AppData 目录、系统临时目录或 Windows 注册表写入数据。
> - 运行时 SQLite 数据库（`memocounter.db`）、配置文件（`settings.json`）、自动备份和导出文件默认均保存在项目或应用目录下的 `./data` 中。
> - 自动化单元测试生成的文件和临时测试数据库都保存在工作区的 `./test_artifacts` 内，并在测试结束后清理。

---

### 核心功能

#### 1. 多计数器面板与即时操作备注
- **灵活计数**：可以加一（`+`）、减一（`-`）、按自定义幅度调整（如 `+5`、`-10`），也可以手动设置数值。
- **逐次操作备注（`CountLogEntry`）**：为任意增减操作添加说明，例如“`+1`，已回复第 402 号客服工单”或“`-2`，已取消重复订单”。
- **可配置的备注流程（`StepMemoBehavior`）**：
  - `InstantWithInlineMemo`：立即更新计数，并在当前界面显示一个不打断操作的快捷输入栏 `StepMemoQuickBar`，用于填写或编辑上次变动的原因。
  - `PromptBeforeIncrement`：在应用计数变动前提示填写备注。
  - `NoStepMemoByDefault`：单击即可计数，无需填写备注。如有需要，可以在历史时间线中编辑备注。
- **一键撤销（`UndoLastStepAsync`）**：撤销最近一次变动记录，并将计数器恢复到变动前的数值。
- **目标和上限（`TargetBehavior`）**：
  - `GoalCelebrate`：按百分比显示目标完成进度，达成目标时显示庆祝状态。
  - `LimitWarning`：计数达到或超过设定的上限时发出警告。

#### 2. 独立记事本与操作历史时间线
- **专用记事本（`NotepadContent`）**：每个计数器都带有一个可持久保存的多行记事本，支持 Markdown 和纯文本，并可快速插入时间戳（`+ Timestamp`）和清单项（`+ Checklist Item`）。
- **完整的操作日志**：每次手动变更、操作备注、手动重置和定时自动重置都会记录到 SQLite，记录包括完整时间戳、变动量、变更前后的数值和周期标签。
- **即时搜索和筛选**：可搜索计数器标题、分类标签（`CategoryTag`）和记事本全文（`NotepadContent`），也可按导航类别（全部、已置顶、紧急、已归档）或颜色主题筛选。

#### 3. 浮动桌面便笺窗口（`StickyNoteWindow`）
- **可独立显示的小组件**：可将任意计数器从主面板弹出，作为独立的 Windows 11 浮动便笺窗口。
- **窗口置顶与不透明度调节**：可将便笺置于其他桌面应用之上（`IsAlwaysOnTop`），并在设置中调节窗口的不透明度。
- **七种颜色主题（`StickerColorTheme`）**：`Yellow`（黄色）、`Mint`（薄荷绿）、`Sky`（天蓝色）、`Lavender`（薰衣草紫）、`Coral`（珊瑚色）、`Charcoal`（炭灰色）和 `SystemMica`（系统云母效果）。配色会适应浅色或深色模式。
- **可折叠的底部面板**：折叠时仅显示减号、当前数值和加号。展开后可在实时更新的**计数器记事本**和**最近的操作备注**之间切换。
- **记住窗口位置和大小**：在多次使用之间保留窗口的打开状态、屏幕坐标（`StickyWindowX`、`StickyWindowY`）和尺寸（`StickyWindowWidth`、`StickyWindowHeight`）。

#### 4. 提醒与定时自动重置引擎（`ReminderAndResetEngine`）
- **定时自动重置（`ResetPeriod`）**：
  - 可设置计数器按日（`Daily`）、按周（`Weekly`，按 ISO 周的起止时间）或按月（`Monthly`）自动重置。
  - 进入新周期时，`EvaluateTickAsync` 将 `CurrentValue` 恢复为 `InitialValue`，并写入一条 `ScheduledAutoReset` 日志，保存上一周期的最终计数和易读的周期标签 `PeriodLabel`（如 `"2026-11-10"`、`"2026-W45"`、`"2026-10"`）。
- **到期提醒与 Windows 交互式通知（`ReminderMode`）**：
  - 支持仅显示标记（`VisualBadgeOnly`）、仅发送 Windows 通知（`WindowsToast`）或同时使用两种方式（`Both`），也可以设置重复提醒间隔（`RecurringReminderInterval`）。
  - 提醒到期时会显示紧急标记（`IsUrgentBadgeActive`）。可延后（`SnoozeReminderAsync`）或关闭提醒（`DismissReminderAsync`）。还可以在 Windows 11 弹出通知中直接输入操作备注、将计数加一（`+1 Count`）或延后 15 分钟（`Snooze 15m`）。

#### 5. 系统托盘、启动模式与全局快捷键
- **界面语言**：在**设置与导出 → 语言**中，默认的**跟随系统**选项会使用 Windows 显示语言。如果该语言不受支持，应用会使用英语。也可以手动选择 **English**、**简体中文**或 **日本語**。保存设置后，退出并重新打开 MemoCounter 即可应用更改。
- **启动模式（`AppLaunchMode`）**：可同时打开主面板和便笺（`DashboardAndStickies`）、仅显示桌面便笺（`StickiesOnly`），或在启动时最小化到系统托盘（`SystemTrayMinimized`）。
- **全局快捷键（`TrayAndHotkeyService`）**：通过 Win32 `RegisterHotKey` 注册全局快捷键（`QuickIncrementHotkey`），即使正在使用其他应用，也能增加计数。

#### 6. 本地导出与备份（`ExportAndBackupService`）
- **完整数据导出**：可将所有计数器、记事本内容和操作备注历史导出为以下格式。
  - **JSON**：结构化数据快照（`.json`）
  - **CSV**：表格形式的日志（`.csv`）
  - **Markdown 文件夹**：每个计数器对应一个 `.md` 文件，包含元数据、记事本文本和操作日志的 Markdown 表格
- **数据库快照**：可一键将 SQLite 数据库备份到 `./data/backups`。

---

### 项目架构与目录结构

```text
local_counter/
├── MemoCounter.sln                              # Visual Studio 解决方案（.NET 8）
├── README.md                                    # 英文项目文档
├── data/                                        # 运行时 SQLite 数据库、settings.json、备份与导出文件
├── src/
│   ├── MemoCounter.Core/                        # 基于 .NET 8 的领域模型、SQLite 数据层和服务层
│   │   ├── MemoCounter.Core.csproj
│   │   ├── Models/
│   │   │   ├── CounterItem.cs                   # 计数器实体及枚举（StickerColorTheme、ResetPeriod 等）
│   │   │   ├── CountLogEntry.cs                 # 审计日志条目、LogChangeType 和 StepResult
│   │   │   └── AppSettings.cs                   # 可随应用迁移的设置模型，默认存储在 ./data
│   │   ├── Data/
│   │   │   └── MemoCounterDb.cs                 # Microsoft.Data.Sqlite 数据访问层（WAL 模式）
│   │   └── Services/
│   │       ├── CounterService.cs                # 增删改查、ApplyStepAsync、撤销、搜索、记事本和重置
│   │       ├── ReminderAndResetEngine.cs        # 判断是否跨越自动重置周期边界，以及提醒是否到期
│   │       └── ExportAndBackupService.cs        # 保存 JSON 设置、导出 JSON/CSV/Markdown 和备份数据库
│   │
│   └── MemoCounter.App/                         # WPF 桌面应用
│       ├── MemoCounter.App.csproj
│       ├── app.manifest
│       ├── MemoCounterDesktopApp.cs             # WPF 窗口、生命周期、托盘、快捷键和 15 秒定时器
│       ├── ViewModels/
│       │   ├── Messages.cs                      # 使用 WeakReferenceMessenger 在窗口之间同步消息
│       │   ├── CounterCardViewModel.cs          # 单个计数器的状态、备注命令和进度计算
│       │   ├── MainViewModel.cs                 # 主面板的筛选、搜索和集合管理
│       │   ├── StickyNoteViewModel.cs           # 浮动便笺状态及可折叠面板的选项卡
│       │   └── SettingsViewModel.cs             # AppSettings 绑定、导出和备份命令
│
└── tests/
    └── MemoCounter.Core.Tests/                  # xUnit 自动化测试套件（.NET 8）
        ├── MemoCounter.Core.Tests.csproj
        ├── CounterServiceTests.cs               # 增删改查、操作备注、行内编辑、撤销、目标和搜索测试
        ├── ReminderAndResetEngineTests.cs       # 日、周、月周期切换以及提醒、延后和关闭测试
        └── ExportAndBackupServiceTests.cs       # JSON/CSV/Markdown 导出、数据库备份和本地 AppSettings 测试
```

---

### 快速开始（可直接运行的 Windows 11 桌面应用）

MemoCounter 已预编译，可在 Windows 11 上直接运行。它使用已安装的 `.NET 8.0.26` Windows 桌面运行时和 Windows 11 自带的 `winsqlite3.dll`，无需另外安装 SDK 或 Visual Studio。

- **双击启动**：
  - `MemoCounter.exe`，也可以双击项目根目录下的 `Run-MemoCounter.cmd` 或 `app\MemoCounter.exe`。
- **运行自动化单元测试（`MemoCounter.Core.Tests`）**：
  ```powershell
  .\MemoCounter.exe --test
  # 或
  .\Run-Tests.cmd
  ```
- **在无界面模式下运行冒烟测试**（初始化 `./data/memocounter.db`、`./data/settings.json`、导出文件和备份）：
  ```powershell
  .\MemoCounter.exe --smoke-test
  ```

---

### 从源代码构建和运行

#### 环境要求
- **Windows 11**（建议使用 22H2 / 内部版本 22621 或更高版本）
- **.NET 8.0 SDK**（`net8.0` 和 `net8.0-windows10.0.22621.0`）

#### 构建核心库并运行单元测试

核心业务逻辑、SQLite 持久化、自动重置周期计算、提醒触发和导出服务都封装在独立的 `MemoCounter.Core`（`net8.0`）项目中。可以在仓库根目录使用标准 .NET CLI 命令进行构建和测试。

```powershell
# 还原依赖包
dotnet restore MemoCounter.sln

# 构建核心库和 xUnit 测试套件
dotnet build tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release

# 运行所有单元测试（在工作区内创建并清理 ./test_artifacts）
dotnet test tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release --logger "console;verbosity=normal"
```

#### 构建并启动 WPF 桌面应用

```powershell
# 构建不带安装包的 Windows 桌面应用
dotnet build src/MemoCounter.App/MemoCounter.App.csproj -c Release

# 运行应用
dotnet run --project src/MemoCounter.App/MemoCounter.App.csproj -c Release
```

---

<a name="ja"></a>

## 日本語

*Windows 11 向けローカルカウンター＆付箋メモ帳*

**MemoCounter** は、**.NET 8 と WPF** で作られた Windows 11 向けデスクトップアプリです。用途別に複数のカウンターを管理し、値を増減するたびにメモを残せます。カウンターごとのメモ帳、デスクトップに切り離して最前面に表示できる付箋、定期自動リセット、リマインダー、グローバルホットキーも備えています。データはアプリのフォルダー内にあるローカルの SQLite データベースに保存され、フォルダーごと持ち運べます。

---

### 保存先はローカルフォルダー内に限定

> **設計上の重要なルール**
> MemoCounter はプロジェクトまたはアプリのフォルダー（`c:\Users\Brick\Documents\local_counter`）内で完結します。
> - **ユーザープロファイルのアプリデータフォルダー、システムの一時フォルダー、Windows レジストリには書き込みません。**
> - 実行時に使用する SQLite データベース（`memocounter.db`）、設定ファイル（`settings.json`）、自動バックアップ、エクスポートの既定の保存先は、いずれもアプリまたはプロジェクト内の `./data` です。
> - 自動ユニットテストで生成するファイルと一時データベースは、ワークスペース内の `./test_artifacts` にのみ作成され、テスト終了後に削除されます。

---

### 主な機能

#### 1. 複数カウンターのダッシュボードと操作メモ

- **柔軟なカウント操作**：値を増やす（`+`）、減らす（`-`）、任意の増減幅（`+5`、`-10` など）を適用する、値を直接指定する、といった操作ができます。
- **変更ごとのメモ（`CountLogEntry`）**：増減操作に理由や背景を記録できます。例：`"+1 — サポートチケット #402 に対応"`、`"-2 — 重複した注文をキャンセル"`。
- **操作メモの入力方法（`StepMemoBehavior`）**：
  - `InstantWithInlineMemo`：変更をすぐに適用し、その場で `StepMemoQuickBar` に直前の変更理由を入力・編集できます。
  - `PromptBeforeIncrement`：変更を適用する前に操作メモの入力を求めます。
  - `NoStepMemoByDefault`：入力を求めずワンクリックでカウントします。必要なときに履歴からメモを編集できます。
- **ワンクリックで元に戻す（`UndoLastStepAsync`）**：最後の変更を取り消し、カウンターを直前の値に戻します。
- **目標値と上限値（`TargetBehavior`）**：
  - `GoalCelebrate`：目標に対する進捗率を表示し、到達すると達成を祝う演出が表示されます。
  - `LimitWarning`：設定した上限値に達するか、それを超えたときに警告します。

#### 2. カウンターごとのメモ帳と操作履歴

- **専用メモ帳（`NotepadContent`）**：各カウンターに、内容が保存される複数行の Markdown／プレーンテキスト用メモ帳があります。タイムスタンプやチェックリスト項目もすぐに挿入できます（`+ Timestamp`、`+ Checklist Item`）。
- **詳細な操作履歴**：手動での値の変更、操作メモ、手動リセット、定期自動リセットを SQLite に記録します。各記録には日時、増減量、変更前後の値、期間ラベルが含まれます。
- **検索と絞り込み**：カウンター名、カテゴリタグ（`CategoryTag`）、メモ帳の全文（`NotepadContent`）を検索できます。ナビゲーションのカテゴリ（`All`、`Pinned`、`Urgent`、`Archived`）やカラーテーマでも絞り込めます。

#### 3. デスクトップに浮かぶ付箋ウィンドウ（`StickyNoteWindow`）

- **切り離せるミニウィジェット**：任意のカウンターをダッシュボードから切り離し、Windows 11 デスクトップ上の独立した付箋ウィンドウにできます。
- **最前面表示と不透明度の調整**：付箋を他のアプリの最前面に固定でき（`IsAlwaysOnTop`）、設定でウィンドウの不透明度を調整できます。
- **7 種類のカラーテーマ（`StickerColorTheme`）**：`Yellow`、`Mint`、`Sky`、`Lavender`、`Coral`、`Charcoal`、`SystemMica`。ライトモードとダークモードに合わせた配色を使用します。
- **折りたたみ式の下部パネル**：コンパクト表示では `- / Value / +` の操作欄だけを表示します。下部パネルを開くと、リアルタイムで更新される**カウンターのメモ帳**と**最近の操作メモ**を切り替えられます。
- **ウィンドウ状態の保存**：付箋が開いていたかどうか、画面上の位置（`StickyWindowX`、`StickyWindowY`）、サイズ（`StickyWindowWidth`、`StickyWindowHeight`）を次回起動時にも引き継ぎます。

#### 4. リマインダーと定期自動リセット（`ReminderAndResetEngine`）

- **定期自動リセット（`ResetPeriod`）**：
  - カウンターごとに毎日（`Daily`）、毎週（`Weekly`、ISO 週の区切りに準拠）、毎月（`Monthly`）のいずれかで自動リセットを設定できます。
  - 期間が切り替わると、`EvaluateTickAsync` が `CurrentValue` を `InitialValue` に戻します。このとき、前の期間の最終値と読みやすい期間ラベル `PeriodLabel`（例：`"2026-11-10"`、`"2026-W45"`、`"2026-10"`）を `ScheduledAutoReset` の履歴に記録します。
- **指定時刻のリマインダーと操作可能な Windows 通知（`ReminderMode`）**：
  - バッジのみ（`VisualBadgeOnly`）、Windows のトースト通知（`WindowsToast`）、または両方（`Both`）を選べます。繰り返し間隔（`RecurringReminderInterval`）も任意で設定できます。
  - 指定時刻になると緊急バッジ（`IsUrgentBadgeActive`）が点灯します。スヌーズ（`SnoozeReminderAsync`）と通知の解除（`DismissReminderAsync`）に対応しています。Windows 11 のトースト通知から直接操作メモを入力したり、`+1 Count` でカウントを 1 増やしたり、`Snooze 15m` で 15 分間スヌーズしたりできます。

#### 5. システムトレイ、起動モード、グローバルホットキー

- **表示言語**：**設定とエクスポート → 言語**の既定値は**システムに従う**です。Windows の表示言語に合わせ、未対応の言語の場合は英語を表示します。**English**、**简体中文**（中国語簡体字）、**日本語**から手動で選ぶこともできます。変更を反映するには、設定を保存して MemoCounter を終了し、起動し直してください。
- **起動モード（`AppLaunchMode`）**：ダッシュボードと付箋を表示（`DashboardAndStickies`）、付箋だけを表示（`StickiesOnly`）、システムトレイに最小化（`SystemTrayMinimized`）のいずれかで起動できます。
- **グローバルホットキー（`TrayAndHotkeyService`）**：Win32 の `RegisterHotKey` を使ってシステム全体で有効なショートカット（`QuickIncrementHotkey`）を登録し、他のアプリの使用中でもカウンターを増やせます。

#### 6. ローカルへのエクスポートとバックアップ（`ExportAndBackupService`）

- **データのエクスポート**：すべてのカウンター、メモ帳の内容、操作メモの履歴を次の形式で書き出せます。
  - **JSON**（構造化されたスナップショットを `.json` に保存）
  - **CSV**（操作履歴を表形式の `.csv` に保存）
  - **Markdown フォルダー**（カウンターごとに 1 つの `.md` ファイルを作成し、メタデータ、メモ帳の本文、操作履歴の Markdown テーブルを格納）
- **データベースのスナップショット**：ワンクリックで SQLite データベースを `./data/backups` にバックアップできます。

---

### プロジェクトの構成

```text
local_counter/
├── MemoCounter.sln                              # Visual Studio ソリューション（.NET 8）
├── README.md                                    # プロジェクトのドキュメント（英語）
├── data/                                        # 実行時の SQLite DB、settings.json、バックアップ、エクスポート
├── src/
│   ├── MemoCounter.Core/                        # .NET 8 のドメイン、SQLite データアクセス、サービス層
│   │   ├── MemoCounter.Core.csproj
│   │   ├── Models/
│   │   │   ├── CounterItem.cs                   # カウンターのエンティティと列挙型（StickerColorTheme、ResetPeriod など）
│   │   │   ├── CountLogEntry.cs                 # 操作履歴の項目、LogChangeType、StepResult
│   │   │   └── AppSettings.cs                   # ./data を既定の保存先とするポータブルな設定モデル
│   │   ├── Data/
│   │   │   └── MemoCounterDb.cs                 # Microsoft.Data.Sqlite リポジトリ（WAL モード）
│   │   └── Services/
│   │       ├── CounterService.cs                # CRUD、ApplyStepAsync、取り消し、検索、メモ帳、リセット
│   │       ├── ReminderAndResetEngine.cs        # 自動リセットの期間切り替えとリマインダーの判定
│   │       └── ExportAndBackupService.cs        # 設定の JSON 保存、JSON／CSV／Markdown エクスポート、DB バックアップ
│   │
│   └── MemoCounter.App/                         # WPF デスクトップアプリ
│       ├── MemoCounter.App.csproj
│       ├── app.manifest
│       ├── MemoCounterDesktopApp.cs              # WPF ウィンドウ、ライフサイクル、トレイ、ホットキー、15 秒タイマー
│       ├── ViewModels/
│       │   ├── Messages.cs                      # WeakReferenceMessenger を使ったウィンドウ間の同期メッセージ
│       │   ├── CounterCardViewModel.cs          # カウンターの状態、操作メモのコマンド、進捗計算
│       │   ├── MainViewModel.cs                 # ダッシュボードの絞り込み、検索、コレクション管理
│       │   ├── StickyNoteViewModel.cs           # 付箋の状態と折りたたみ式パネルのタブ
│       │   └── SettingsViewModel.cs             # AppSettings のバインド、エクスポートとバックアップのコマンド
│
└── tests/
    └── MemoCounter.Core.Tests/                  # xUnit 自動テストスイート（.NET 8）
        ├── MemoCounter.Core.Tests.csproj
        ├── CounterServiceTests.cs               # CRUD、操作メモ、インライン編集、取り消し、目標値・上限値、検索のテスト
        ├── ReminderAndResetEngineTests.cs       # 日・週・月の切り替え、リマインダー、スヌーズ、通知解除のテスト
        └── ExportAndBackupServiceTests.cs       # JSON／CSV／Markdown エクスポート、DB バックアップ、ローカル AppSettings のテスト
```

---

### クイックスタート（Windows 11 向けのビルド済みアプリ）

MemoCounter はビルド済みで、Windows 11 ですぐに起動できます。インストール済みの Windows デスクトップランタイム（`.NET 8.0.26`）と、Windows 11 標準の `winsqlite3.dll` を使用します。SDK や Visual Studio のインストールは不要です。

- **ダブルクリックで起動**：
  - `MemoCounter.exe`（プロジェクトルートの `Run-MemoCounter.cmd` または `app\MemoCounter.exe` でも起動できます）
- **自動ユニットテスト（`MemoCounter.Core.Tests`）を実行**：
  ```powershell
  .\MemoCounter.exe --test
  # または
  .\Run-Tests.cmd
  ```
- **画面を開かずにスモークテストを実行**（`./data/memocounter.db`、`./data/settings.json`、エクスポート、バックアップを初期化）：
  ```powershell
  .\MemoCounter.exe --smoke-test
  ```

---

### ソースコードからビルドして実行

#### 前提条件

- **Windows 11**（バージョン 22H2／ビルド 22621 以降を推奨）
- **.NET 8.0 SDK**（ターゲットは `net8.0` と `net8.0-windows10.0.22621.0`）

#### コアライブラリのビルドとユニットテストの実行

主要なビジネスロジック、SQLite への保存、自動リセットの期間計算、リマインダーの判定、エクスポート処理は `MemoCounter.Core`（`net8.0`）に分離されています。リポジトリのルートから標準の .NET CLI コマンドでビルドとテストを実行できます。

```powershell
# パッケージを復元
dotnet restore MemoCounter.sln

# コアライブラリと xUnit テストスイートをビルド
dotnet build tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release

# 全ユニットテストを実行（ワークスペース内に ./test_artifacts を作成し、終了後に削除）
dotnet test tests/MemoCounter.Core.Tests/MemoCounter.Core.Tests.csproj -c Release --logger "console;verbosity=normal"
```

#### WPF デスクトップアプリのビルドと起動

```powershell
# パッケージ化されていない Windows デスクトップアプリをビルド
dotnet build src/MemoCounter.App/MemoCounter.App.csproj -c Release

# アプリを起動
dotnet run --project src/MemoCounter.App/MemoCounter.App.csproj -c Release
```
