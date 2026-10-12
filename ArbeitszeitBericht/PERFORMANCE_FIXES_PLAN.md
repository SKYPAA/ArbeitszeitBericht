# Performance Fixes Plan

Result of a code audit of the whole app (data layer, main shell/dashboard, glass rendering,
secondary views/editor) on 2026-10-07. Every item below was checked in the code; timings are
estimates unless a measurement is given. Work through the steps in order, mark them done here and
keep `AGENTS.md` ("Performance rules") in sync.

**How to measure:** run a Debug build with `AZB_DB=<synthetic database>` (never the real data) and
sample `Process.TotalProcessorTime` over 30 s after a 15 s warm-up while nobody touches the app.
Run the old and the new build alternately and copy each build to its own folder (a different exe
path also gives it its own `user.config`, so the real settings stay untouched).

## Step 1 - quick wins (done in 1.9.3.0)

| Fix | Where | Result |
|---|---|---|
| Spinners rotate only while visible (`SpinnerCanvasStyle`) instead of a Forever animation started on `Loaded` (both started at launch, inside Collapsed overlays) | `App.xaml`, `MainWindow.xaml`, `ProjectManagementView.xaml` | idle CPU 3.7-11 % of a core -> 0-0.9 % |
| `TextEditorControl.Detach()` on close (static event + timers kept every closed tab alive and working) | `TextEditorControl.xaml.cs`, `MainWindow.CloseTab`, `TextEditorWindow` | closed tabs are released |
| Schema v5: indexes `IX_TimeEntries_EntryDate_StartTime`, `IX_TimeEntries_ProjectId` | `DatabaseService.MigrateV4ToV5` | month query 0.35 -> 0.07 ms, day query 0.33 -> 0.04 ms on ~7,600 rows; grows with history |
| No shadow effect on the whole dashboard pages host; Listen columns carry their own | `App.xaml` `DashboardPagesTabControlStyle`, `OverviewsControl.xaml` | Listen looks the same (max 7/255 channel difference); Visuell card shadows are no longer doubled |
| `Settings.Save()` in `TriggerAutoRefresh` only when the path changed | `MainWindow.xaml.cs` | no disk write per timeframe click |
| Startup loads the dashboard once (`_suppressAutoRefresh` during the preset selection in `Init`) | `MainWindow.xaml.cs` | was two parallel loads |

## Step 2 - UI-thread database work and caching

- **Caches in `DatabaseService`:** `GetTargetHoursConfig` (read by nearly every operation, never cached;
  return a clone, `TargetHoursView` mutates it), the project name list (`GetUniqueProjects`, full
  `DISTINCT` scan, 2x per editor open, after each save, once per open tab on a rename), month heatmap
  data per (path, year-month). Invalidate all through one data-version counter that every write
  method (`SaveEntriesForDate`, `SaveAbsenceRange`, `DeleteAbsenceRange`, project add/update/merge/
  delete, `SaveTargetHoursConfig`, `RestoreBackup`) increments.
- **Init race:** `InitializeDatabase` checks and marks "initialized" in two separate lock blocks
  (around lines 263 and 346), so at startup the UI thread and the background refresh can run the
  migrations and the daily backup at the same time. Hold one per-path lock (or a `Lazy<Task>`) across
  the whole init; start it on a background thread from `App.OnStartup`. Prefer
  `SqliteConnection.BackupDatabase()` over `File.Copy` for the daily backup (consistent copy of an open
  database).
- **Editor open** (`TextEditorControl` constructor + `LoadDate`): `LoadAvailableProjects`,
  `UpdatePreview` and `LoadActivityData` each run twice; `LoadMonthData`/`DayDurations` and the
  `DatePicker*` handlers are dead (no DatePicker in `TextEditorControl.xaml`) but query the whole month
  on every open and save - delete them. Make `LoadDate` async (`Task.Run` + latest-request-wins).
- **Abwesenheiten:** every switch runs `InitializeData` (2x `LoadMonthDayDetails`, 2x
  `GetTargetHoursConfig`, up to 4 calendar rebuilds); reload only when a stale flag is set (pattern of
  `_projectsCacheStale`), drop the duplicate `LoadMonthData()` and the explicit `BuildCalendarGrid()`
  after it.
- **Create the secondary views lazily** (`MainWindow.xaml` builds Absence, Projects, TargetHours and
  Settings at startup and their constructors query the database); build today's editor tab after the
  first frame.
- Optional: `PRAGMA journal_mode=WAL` + `synchronous=NORMAL` - only for a database on a local fixed
  drive (WAL does not work on network shares).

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
