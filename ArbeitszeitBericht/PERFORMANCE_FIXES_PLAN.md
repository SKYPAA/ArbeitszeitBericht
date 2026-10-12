# Performance Fixes Plan

Result of a code audit of the whole app (data layer, main shell/dashboard, glass rendering,
secondary views/editor) on 2026-10-07. Every item below was checked in the code; timings are
estimates unless a measurement is given. Work through the steps in order, mark them done here and
keep `AGENTS.md` ("Performance rules") in sync.

**How to check:** do NOT launch the app for checks (the user does not want windows popping up
while they work). Build into a scratch output folder (`dotnet build -o <scratch>`; `bin\Debug` is
often locked because the user has the app open) and test services headlessly with a small console
project that references the built `ArbeitszeitBericht.dll` and calls `DatabaseService` against a copy
of a synthetic database. Anything that needs a visual check: tell the user what to look at. (The
step 1 idle-CPU numbers below were measured once by launching Debug builds with `AZB_DB` and sampling
`Process.TotalProcessorTime` over 30 s; do not repeat that without asking.)

## Step 1 - quick wins (done in 1.9.3.0)

| Fix | Where | Result |
|---|---|---|
| Spinners rotate only while visible (`SpinnerCanvasStyle`) instead of a Forever animation started on `Loaded` (both started at launch, inside Collapsed overlays) | `App.xaml`, `MainWindow.xaml`, `ProjectManagementView.xaml` | idle CPU 3.7-11 % of a core -> 0-0.9 % |
| `TextEditorControl.Detach()` on close (static event + timers kept every closed tab alive and working) | `TextEditorControl.xaml.cs`, `MainWindow.CloseTab`, `TextEditorWindow` | closed tabs are released |
| Schema v5: indexes `IX_TimeEntries_EntryDate_StartTime`, `IX_TimeEntries_ProjectId` | `DatabaseService.MigrateV4ToV5` | month query 0.35 -> 0.07 ms, day query 0.33 -> 0.04 ms on ~7,600 rows; grows with history |
| No shadow effect on the whole dashboard pages host; Listen columns carry their own | `App.xaml` `DashboardPagesTabControlStyle`, `OverviewsControl.xaml` | Listen looks the same (max 7/255 channel difference); Visuell card shadows are no longer doubled |
| `Settings.Save()` in `TriggerAutoRefresh` only when the path changed | `MainWindow.xaml.cs` | no disk write per timeframe click |
| Startup loads the dashboard once (`_suppressAutoRefresh` during the preset selection in `Init`) | `MainWindow.xaml.cs` | was two parallel loads |

## Step 2 - UI-thread database work and caching (done in 1.9.3.1)

- **Read cache in `DatabaseService`** for `GetTargetHoursConfig`, `GetUniqueProjects` and
  `LoadMonthDayDetails`/`LoadMonthDurations` (per database file; months keyed by the first of the
  month). Callers always get copies (`TargetHoursConfig.Clone()`, new list/dictionary). A cache is
  dropped by `InvalidateReadCache` (called by every write method and by
  `ResetDatabaseInitialization`) and also whenever the file's last-write time or size changed, so
  writes from outside the class/process are seen. A value loaded on another thread is stored only if
  no write happened meanwhile (stamp + generation). Checked headlessly: a cached month read takes
  ~0.2 ms; saves, absence ranges, target hours and an external write are all visible immediately.
  **Rule for new code: every new write method must call `InvalidateReadCache(directoryPath)` after
  its commit.**
- **Init race fixed:** `InitializeDatabase` holds one lock (`_initLock`) for its whole run (double
  checked), so migrations and the daily backup never run twice in parallel. `App.OnStartup` starts
  the first init on a background thread, so the backup/migrations overlap with building the main
  window instead of running on the UI thread.
- **Editor open:** one load instead of 2-3 (`LoadAvailableProjects`, `UpdatePreview`,
  `LoadActivityData`); the dead `LoadMonthData`/`DayDurations`/DatePicker handlers (a month query on
  every open and save, bound to nothing) are deleted; a performance-setting change reloads the
  activity data only when the activity feature itself was switched.
- **Abwesenheiten:** `InitializeData` no longer loads the month and the preview twice (the
  `DisplayDate` setter and `SetRange` already raise the events that do it). Switching to the view
  still resets it to today (unchanged behavior), now mostly from the cache.
- **Startup:** the XAML constructors of `AbsenceView`, `TargetHoursView` and `ProjectManagementView`
  do no database work any more (every host calls `InitializeData` before showing them;
  `ProjectManagementView` only remembers the path and loads on first show).
- **Not done, on purpose:** async `LoadDate` (after the above it is one indexed day query plus a
  cached project list - not worth the complexity); building today's editor tab after the first frame
  (would make the sidebar entry pop in; unmeasured benefit); WAL (does not work on network shares and
  the cache's file-stamp check relies on the rollback journal); `SqliteConnection.BackupDatabase()`
  for the daily backup (correctness, not speed - consider separately).
- **Still open from the audit:** the calendar is still rebuilt up to 3x on a switch to Abwesenheiten
  (step 4 calendar rework); the heatmap-settings handler still re-initializes the hidden Absence view
  (step 3, dashboard/visibility dirty flags).

## Step 3 - work that runs too often

- **`App.ApplyTheme`** (`App.xaml.cs`): Clear + 4 Adds of merged dictionaries = 5 resource
  re-evaluations of every window, re-parses all theme XAML, re-sends DWM attributes. Called on every
  `SystemEvents.UserPreferenceChanged` in System theme mode (wallpaper, unlock, locale, RDP...) and on
  every snapped step of the Schatten/Animationen/Glas-Effekte sliders (plus a `Settings.Save()` each).
  Filter `UserPreferenceChanged` by category and by "did dark/glass/OS-animations actually change";
  split an `UpdatePerformanceFlags()` out for the sliders (they only change `PerformanceState`); apply
  the sliders on `Thumb.DragCompleted`; build the dictionaries into one container and swap it in with
  one assignment; cache the parsed dictionaries.
- **Hidden-dashboard reloads:** every editor/absence/project/target-hours save reloads the dashboard
  and rebuilds the chart while another view is shown; a heatmap color change reloads the dashboard and
  the Absence view (neither needs data). Use a `_dashboardDirty` flag, refresh in
  `SelectDashboardView`; a heatmap change only repaints.
- **Superseded refreshes keep running** (the token only stops tasks that have not started): pass the
  token into `CalculatePeriodSummary`/`ReadFilesInRange`, debounce ~100 ms. The preset click waits for
  the 220 ms slide before it starts the fetch - start the fetch immediately.
- **Window move = resize:** `WM_ENTERSIZEMOVE` also arrives for a title-bar move; start the resize
  suspend on the first `WM_SIZING` instead.
- **Log sink:** `ControlSink` uses `Dispatcher.Invoke` (background threads wait for the UI thread) and
  builds paragraphs while the log panel is hidden: `BeginInvoke`, ring buffer while hidden.

## Step 4 - editor, calendar, chart

- **Editor:** `TimelineItems.CollectionChanged -> Items.Refresh()` recreates every visible row on each
  add/remove; `TimelineSegmentConverter` does `ToList()+IndexOf` per segment. Store
  `PrevKind`/`NextKind` on `TimeEntryItem` (computed in `UpdateDurationsAndValidation`), bind to that,
  drop the refresh. `CommitAllPendingEdits` scrolls through every row with `UpdateLayout()` per row -
  commit only the focused element's binding.
- **Bug found on the way:** Ctrl+S while typing a time saves the old value (the time TextBox uses
  `UpdateSourceTrigger=LostFocus`, Ctrl+S keeps the focus). Fixed by the "commit the focused binding"
  change above.
- **Calendar** (`CustomMonthCalendar`): all 42 cells (each with its own ContextMenu) are rebuilt on
  every change, including every cell entered while drag-selecting, plus a DB query per cell
  (`AbsenceView.UpdatePreview` -> `GetTargetHoursConfig`). Build the cells once and update properties;
  one shared ContextMenu; preview on MouseUp.
- **Daily chart** (`AnalyticsControl`): ~3 elements per day (2-3k for "Alle"), rebuilt on every width
  change and rendered even while Visuell is not shown. One `OnRender` element (or one geometry per
  color), hit-testing in `MouseMove`, render only when visible and when the width really changed.
- **Listen <-> Visuell** tears down and rebuilds the page each time (`ContentSource="SelectedContent"`):
  keep both pages alive and toggle Visibility.
- **Heatmap colors:** `HeatMapConfig.EvaluateColor` sorts the stops per call, `HeatMapColorStop.Color`
  re-parses the hex per access, `DayColorConverter` returns new unfrozen brushes: cache + freeze.

## Step 5 - glass GPU passes (Glass + Schwebend + Glas-Effekte >= Reduziert)

- Scrolling stacks several full-area passes per frame: the `OverlayBars` OpacityMask (add
  `RenderOptions.SetCachingHint(mask, CachingHint.Cache)` before `Freeze()`), each bar blur (radius 24
  plus 24 px bleed - try 12-16), the bars' island shadows, card shadows without `BitmapCache`.
- `LiveBlurLayer.ComputeWanted` ignores `IsVisible`: ~12 layers in collapsed views keep a global
  `LayoutUpdated` hook. Include `IsVisible`, refresh on `IsVisibleChanged`.
- Island shadows (sidebar, log) re-run on every hover/slide/log line: separate cached shadow plate.
- Toast tracks every frame while visible (only needed while it slides); legend hover scale inside a
  `BitmapCache` card re-rasterizes the whole card with all glow blurs per frame.

## Smaller items

- Keyboard hook (`KeystrokeActivityService`) is installed on the UI thread: any UI stall delays every
  keystroke system-wide and Windows silently removes the hook after `LowLevelHooksTimeout`. Own thread
  with its own message loop; flush off the UI thread.
- `ReadFilesInRange`: `FirstOrDefault` per row (use a Dictionary), culture-sensitive
  `TimeSpan.Parse` (use `ParseExact` invariant), `IsAbsenceProject` allocates per call.
- Settings view recomputes static system info (file versions, registry) and rebuilds all heatmap cards
  on every visit.
- `NavSlidingIndicator.BorderBrush = FindResource(...)` (`MainWindow.xaml.cs`) replaces the
  DynamicResource, so after a theme change the pill keeps the old color until the next navigation.
