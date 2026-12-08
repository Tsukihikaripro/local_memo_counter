# MemoCounter Development Review — Follow-up Report

## Status

- Follow-up review date: 2026-11-13
- Scope: current `src/`, its callers, tests, build paths, README, and the previous remediation report
- Expected load: one local Windows user, one GUI process, and long-lived counter histories
- Canonical application: .NET 8 WPF in `src/MemoCounter.App`
- Packaged tests: 14 passed, 0 failed
- Bundled artifacts: newer than the reviewed source; the prior bundled build reported success
- Standard `dotnet build` / `dotnet test`: not run because this machine has no .NET SDK
- Verdict: most original findings are fixed, but findings 1–5 below remain release blockers

## Remaining findings

### Must fix

#### 1. Stale metadata and notepad saves can erase a committed count

Affected code:

- `src/MemoCounter.Core/Services/CounterService.cs:74-79,163-175`
- `src/MemoCounter.Core/Data/MemoCounterDb.cs:150-233`
- `src/MemoCounter.App/ViewModels/CounterCardViewModel.cs:58-347,580-595`

What this is:

Step and reset operations are transactional, but ordinary metadata and notepad saves still write the complete counter row.

Problem:

Load a counter at 10, commit an increment to 11, then save an older in-memory copy after changing its title or notepad. The full-row upsert writes 10 back while the audit log still ends at 11. Property setters also start fire-and-forget saves, and several commands immediately perform a second save.

Smallest fix:

- Use targeted `UPDATE` statements for existing counters.
- A notepad save should update only `NotepadContent` and `UpdatedAt`.
- A metadata save must not write `CurrentValue`, `LastResetAt`, or reminder state from a stale object.
- Make each UI action own one awaited save; remove persistence from property setters.

Acceptance checks:

- Load a stale object, commit an increment, save its title, and verify the value remains 11 and the final log also says 11.
- Color, pin, archive, and always-on-top actions perform one database write.
- A failed metadata save is observed instead of becoming an unhandled background task.

If skipped:

The count and audit history can still diverge despite the new step transaction.

#### 2. Valid tray and dashboard settings can strand the running application

Affected code:

- `src/MemoCounter.App/MemoCounterDesktopApp.cs:765-789,925-932`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:1627-1634`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:2666-2722`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:2989-3012,3085-3089`

What this is:

The application can run with no visible dashboard, sticky, or tray icon.

Problem:

- `EnableSystemTrayIcon=false` with `CloseDashboardToTray=true` hides the dashboard with no tray icon to reopen it.
- `SystemTrayMinimized` plus a disabled tray starts invisibly.
- Enabling the tray after startup does nothing if `_notifyIcon` was never created.
- With close-to-tray disabled, closing the dashboard while a sticky remains leaves `_mainWindow` pointing to a closed WPF window that cannot be shown again.
- A second launch exits at the mutex, so it does not recover the hidden application.

Smallest fix:

- Hide the dashboard only when a usable tray icon exists.
- Create or dispose the tray icon when its setting changes.
- Fall back to showing the dashboard when tray-minimized mode has no tray.
- Either exit when the dashboard closes with close-to-tray disabled, or clear `_mainWindow` and create a new window when reopened.

Acceptance checks:

- Every valid settings combination leaves one way to reopen or exit the app.
- Enabling the tray at runtime creates the icon immediately.
- Closing and reopening the dashboard works while a sticky remains open.

If skipped:

Users can be forced to terminate MemoCounter in Task Manager.

#### 3. Normal application exit clears sticky restore state and races shutdown

Affected code:

- `src/MemoCounter.App/MemoCounterDesktopApp.cs:641-654,673-678`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:3015-3021`

What this is:

The sticky `Closed` handler always records `IsStickyWindowOpen=false` and saves asynchronously.

Problem:

Exit from the tray with open stickies. `CloseAllStickyNotes` marks every sticky closed, then `Shutdown()` runs without waiting for the bounds and metadata writes. Open stickies therefore do not restore next launch, and the final bounds save may be interrupted.

Smallest fix:

- During application exit, preserve `IsStickyWindowOpen=true` for windows that were open.
- Save bounds through an awaited `CloseAllStickyNotesAsync` before shutdown.
- Persist `false` only when the user closes an individual sticky.

Acceptance check:

Open two stickies, exit normally, restart, and verify that both restore with their last bounds. Closing one sticky manually must keep only that sticky closed.

If skipped:

Sticky restoration and final window positions remain unreliable.

#### 4. Prompt-before-step can edit the previous log instead of applying the requested step

Affected code:

- `src/MemoCounter.App/ViewModels/CounterCardViewModel.cs:520-565`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:1098-1123,1196-1215`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:2065-2124,2234-2243`

What this is:

Prompt mode blocks an empty-memo increment but does not remember which delta was requested.

Problem:

Click `+` with an empty memo, enter a memo, and press Enter. Enter calls `CommitInlineStepMemoAsync`, which edits the previous log; it does not perform the blocked increment. A successful inline step also leaves its memo in `PendingStepMemo`, so a later step can reuse it accidentally.

Smallest fix:

- Store the pending delta when prompt mode blocks a step.
- Let Enter apply that pending delta with the entered memo.
- Keep “edit latest log” as a separate action/state.
- Clear the next-step memo after a successful step.

Acceptance checks:

- Prompt mode applies exactly one requested increment after memo entry.
- The memo attaches to the new log, not the previous log.
- A later step starts with an empty memo.

If skipped:

Requested increments silently disappear and audit notes can attach to the wrong step.

#### 5. The editable data directory violates the strict local-storage guarantee

Affected code:

- `src/MemoCounter.App/MemoCounterDesktopApp.cs:2670,2717,2839-2843,2892-2905`
- `src/MemoCounter.App/ViewModels/SettingsViewModel.cs:116-126,210-227`
- `src/MemoCounter.Core/Models/AppSettings.cs:24`

What this is:

The UI allows a custom data directory, but only exports and backups use it. The database remains fixed under the application folder and startup forces the setting back to `./data`.

Problem:

Entering an absolute path writes exports and backups outside the folder during that session, contradicting the README guarantee. Restart silently discards the setting.

Smallest fix:

Delete the editable setting and always derive exports and backups from the actual database directory.

Acceptance check:

The settings page displays the real read-only data location, and database, settings, exports, and backups all remain beneath it.

If skipped:

The UI misstates where user data is stored and can write private exports outside the promised folder.

### Should fix

#### 6. Exports are complete but not a consistent snapshot during activity

Affected code:

- `src/MemoCounter.Core/Services/ExportAndBackupService.cs:58-178`

Problem:

JSON and CSV read counters and logs on separate connections. Markdown reads counters first and each history later. A hotkey increment between reads can export counter value 10 with a final log ending at 11.

Smallest fix:

Add one database read-snapshot method that returns counters and logs from the same SQLite read transaction, then reuse it for all formats.

Acceptance check:

Commit a step from a second connection between the two export reads and verify that the exported counter and final log always agree.

If skipped:

Exports made while the application is active can be internally inconsistent.

#### 7. Invalid reminder input partially changes the in-memory counter

Affected code:

- `src/MemoCounter.App/MemoCounterDesktopApp.cs:2444-2493`

Problem:

The save handler changes title, tag, step, target, hotkey, themes, and reminder fields before all reminder input is validated. If reminder parsing fails, the handler returns after leaving those in-memory changes behind; a later save can persist them despite the failed validation.

Smallest fix:

Parse and validate reminder values into local variables first. Mutate the counter only after every field is valid.

Acceptance check:

Enter an invalid reminder alongside changed metadata, click Save, then trigger another save. None of the rejected changes should persist.

If skipped:

An error dialog can still be followed by unexpected settings changes.

#### 8. Two backups in the same second overwrite one recovery point

Affected code:

- `src/MemoCounter.Core/Services/ExportAndBackupService.cs:181-204`

Problem:

The filename contains seconds only. Two calls within one second use the same path, so the second backup replaces the first.

Smallest fix:

Add milliseconds or a short GUID suffix to the filename.

Acceptance check:

Create two backups immediately and verify two distinct, readable files.

If skipped:

Rapid backup actions produce fewer recovery points than the UI reports.

#### 9. The bundled build is machine-specific and differs from the SDK build

Affected code:

- `.build_env/compile_core_and_tests.ps1:2,29-30,172-188`
- `.build_env/shims/Microsoft.Data.Sqlite.cs`
- `.build_env/shims/CommunityToolkit.Mvvm.cs`
- `.build_env/shims/XunitAndTestRunner.cs`

Problem:

The script hard-codes this machine's project path and .NET 8.0.26 runtime folders. The SDK projects use NuGet packages, while the bundled path compiles local replacement assemblies with the same names.

Smallest fix:

Derive the root from `$PSScriptRoot` and discover the installed runtime. Treat SDK/package parity as unverified until `dotnet build` and real `dotnet test` pass, or delete the custom build after SDK publishing is available.

If skipped:

Moving the folder or changing the installed runtime can break the build, and passing bundled tests does not prove the standard package path behaves identically.

#### 10. README claims and dead view-model surface do not match the WPF application

Affected code:

- `README.md:10,20,23,32,40,47-49,108,129`
- `src/MemoCounter.App/ViewModels/CounterCardViewModel.cs:31-38,54,357-360,440-451,495-518,597-613,736-746`
- `src/MemoCounter.App/ViewModels/StickyNoteViewModel.cs:18-42,64-66`
- `src/MemoCounter.App/MemoCounterDesktopApp.cs:30-396,791-803`

Problem:

The README still advertises manual set, custom delta controls, timestamp/checklist buttons, a collapsible sticky drawer, and interactive Windows toast actions that the WPF UI does not expose. Runtime icon generation also rewrites committed assets on every startup, carrying several hundred lines of custom encoder code.

Smallest fix:

- Delete unsupported feature claims and their zero-caller commands unless the features are still required.
- Rename `WindowsToast` to match the tray balloon behavior, or implement the documented actions.
- Load the committed icon and delete runtime icon generation.
- Replace the absolute path, exact runtime patch, and stale target framework text with portable wording.

If skipped:

Developers maintain unreachable code and users receive inaccurate feature and setup documentation.

Lean estimate:

More than 430 lines are removable from runtime icon generation and confirmed zero-caller view-model surface.

## Confirmed resolved

- Step and reset changes plus their logs use `BEGIN IMMEDIATE`; undo and delete are atomic.
- The SQLite backup API is used and the backup test opens the result and verifies data.
- SQLite reader errors throw instead of looking like normal end-of-data.
- WPF is the single application source compiled by both project paths; unused WinUI files and packages are gone.
- Scheduled UI evaluation resumes on the WPF dispatcher path and logs unexpected failures.
- Calendar reset comparisons use the evaluation offset, with a Tokyo-midnight regression test.
- Loaded settings are broadcast before tray and hotkey initialization.
- Single-instance mutexes prevent duplicate scheduled engines.
- Shared delete confirmation covers dashboard, detail, and sticky deletion.
- Reminder date and recurrence fields exist and validate their format.
- Blank, archived, and deleted counter hotkeys are unregistered.
- CSV includes counters without logs.
- Markdown exports more than 1,000 rows.
- Limit warnings fire at equality.
- `CounterService.SetValueAsync` and the duplicate `MemoCounter.bat` launcher were removed.
- `.gitignore` contains rules for runtime data, build output, test artifacts, and stale temporary files.

## Repository cleanup still pending

- Preserve authoritative `data/`.
- Remove the stale duplicate `app/data/` only after confirming it is not the sole copy of any user data.
- Remove stale `.build_env/temp/*.old` binaries or clean them during the build.
- No Git repository exists, so ignore behavior and tracked-file state cannot be verified.

## Verification

On 2026-11-12, `Run-Tests.cmd` passed all 14 current packaged tests:

- transaction rollback after a failed log insert
- concurrent increments
- SQLite backup restore
- mixed changed/unchanged CSV export
- 1,001-row Markdown export
- exact limit equality
- Tokyo reset boundaries

The packaged assemblies are newer than their corresponding source files. The bundled compiler was not rerun during this review because it overwrites executables and stops running processes.

## Not checked

- Standard SDK compilation and real xUnit execution because no .NET SDK is installed.
- Manual GUI interaction for tray/window recovery, prompt mode, sticky restoration, hotkeys, reminder entry, and second-instance launch.
- SDK/NuGet behavior parity with the bundled replacement assemblies.
- Deliberate disk-full, corrupt-database, and forced undo-update failure injection.
- Git history and tracked-file status because `.git` is absent.

