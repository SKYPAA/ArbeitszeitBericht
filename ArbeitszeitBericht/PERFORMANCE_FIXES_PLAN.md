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
  (step 4 calendar rework). (The heatmap-settings handler was fixed in step 3.)

## Step 3 - work that runs too often (done in 1.9.3.2)

- **`App.ApplyTheme` runs only when needed.** It rebuilds every merged dictionary (5 resource
  re-evaluations of every window, XAML re-parsed, DWM attributes re-sent). The
  `UserPreferenceChanged` handler used to call it on every Windows preference event in System theme
  mode (wallpaper, unlock, locale, RDP...); it now re-applies only when the Windows dark mode (System
  theme), the glass state or the Windows animation switch really changed. The Schatten / Animationen /
  Glas-Effekte sliders and the timeline-gradient checkbox no longer rebuild the theme at all - no
  dictionary depends on them; the glass/motion flags come from the new `App.UpdatePerformanceFlags()`
  (also used by `ApplyTheme`, same values). The slider handlers skip the setter when the rounded level
  did not change (the 0.5 tick snapping fired twice per level: two saves + two
  `PerformanceSettingsChanged` rounds).
- **Hidden dashboard is not reloaded.** Saves in the editor, Abwesenheiten, Projekte and Soll-Zeiten
  only set `_dashboardStale` while the dashboard is not visible; `SelectDashboardView` reloads it. The
  heatmap-config handler reloads nothing (the dashboard does not use heatmap colors; the Absence view
  re-initializes on every switch, the DatePicker calendars re-color when opened).
- **Superseded refreshes stop:** the refresh's `CancellationToken` reaches the row loops of
  `CalculatePeriodSummary`/`ReadFilesInRange`; a newer refresh cancels the older one mid-read.
  Checked headlessly (a cancelled token throws `OperationCanceledException`; the full 4-year summary
  of the synthetic database takes ~60 ms).
- **Window move is not a resize any more:** the resize suspend (timeline + Visuell page hidden, live
  blur off) starts at the first `WM_SIZING` of a size loop and ends at `WM_EXITSIZEMOVE`, so a plain
  title-bar drag no longer tears down and rebuilds them.
- **Log sink** appends with `Dispatcher.BeginInvoke` (Background priority) instead of `Invoke`, so a
  background thread that logs never waits for the UI thread.
- **Not done, on purpose:** single-container dictionary swap / caching parsed dictionaries in
  `ApplyTheme` (it now runs only on real theme/material/layout changes, and `GlassStyles.xaml`/layout
  dictionaries may resolve StaticResources at load time against the dictionaries already merged, so
  changing the load order is risky without a visual check); a ~100 ms debounce of refreshes (adds
  latency to every click; cancellation already stops superseded reads); starting the preset fetch
  before the 220 ms pill slide ends (deliberate design: the rebind would stutter the slide; gain only
  ~10-30 ms for a month); a log ring buffer while the panel is hidden (building a paragraph is cheap,
  the blocking `Invoke` was the real cost).

**Needs a visual check by the user (not launched):** theme still follows Windows light/dark in
System mode; the three performance sliders still switch shadows / press squish / droplet pills /
live blur live; dragging a window edge still hides the timeline and Visuell page during the drag,
moving the window by its title bar no longer does; after a save in the editor, returning to the
dashboard shows the new numbers.

## Step 4 - editor, calendar, chart (done in 1.9.3.3, partly)

- **Editor rows:** the `CollectionChanged -> Items.Refresh()` (re-created every visible row on each
  add/insert/delete, and N+1 times per opened day) is gone. Each row's track segment now binds to its
  own `Project` and to `TimeEntryItem.PreviousEntry`/`NextEntry` (+ their `Project`), re-linked by
  `UpdateNeighborLinks()`; `TimelineSegmentConverter` no longer copies the list and searches the row's
  index per segment. Side effect: a segment now also repaints when a row's project is edited (it used
  to stay stale until the next add/delete). Checked headlessly: all segment halves identical to the
  old algorithm.
- **Editor save:** `CommitAllPendingEdits` commits only the focused field (time box: commit + the same
  normalization/rounding as its LostFocus; project ComboBox: the typed text) instead of scrolling every
  row into view with a forced layout per row. **Fixes the Ctrl+S bug** (a time typed and saved with
  Ctrl+S was saved as the old value).
- **Calendar** (`CustomMonthCalendar`): the 42 cells are built only when the month, the data or the
  KW setting changes; a selection change (click, each cell entered while drag-selecting, right-click,
  `SetRange`) only updates border, background, fill opacity and bold day number of the existing cells.
  A month change builds once instead of twice (the old month's data first); the redundant
  `BuildCalendarGrid()` calls after `AbsenceView.LoadMonthData()` are removed. `CaptureMouse` on the
  clicked cell was dropped (it was lost immediately by the old rebuild anyway; kept, it would block
  drag-selecting).
- **Daily chart** (`AnalyticsControl`): `RenderData` only stores the data while the control is not
  visible (Listen page or another view selected) and draws when it is shown - before, it built the
  whole chart at a 500 px fallback width and again on show. Brushes created per render are frozen.
- **Heatmap colors:** `HeatMapColorStop.Color` caches the parsed hex, `EvaluateColor` sorts only when the
  stops are out of order, `DayColorConverter.GetBrushForHours` returns frozen brushes. Checked
  headlessly: identical colors to the old code for all presets, 0-14 h in 0.01 steps.
- **Not done, deliberately (need a visual check / design decision first):**
  - Rewriting the daily chart as one `OnRender` element / one geometry per color with `MouseMove`
    hit-testing (2-3k elements for "Alle"): a full visual rewrite of the chart, tooltips and glass
    styling - only worth it if "Alle" over several years feels slow.
  - Keeping both dashboard pages alive (Listen <-> Visuell currently rebuilds the page): interacts
    with the tab-switch spinner, `OverlayBars` on `DashboardContentHost` and the overlay layout that
    were built recently - change it together with a visual check.
  - One shared ContextMenu for the calendar cells (builds are rare now).
  - The `Items.Refresh()` in `TextEditorControl.ApplyPerformanceSettings` (only on a settings change).

**Needs a visual check by the user (not launched):** editor - add/insert/delete rows (line colors
between the nodes, focus after insert), change a row's project to/from "Pause" (segment colors
follow), Ctrl+S while typing a time like "830"; Abwesenheiten - click, Shift+click, drag-select,
right-click inside and outside a selection, month arrows, presets, save/remove an absence; dashboard -
switch Listen -> Visuell after changing the timeframe while Listen was shown (chart must show the
new period).

## Step 5 - glass GPU passes (done in 1.9.3.4, the parts without a visual change)

- **Blur layers in hidden views are off:** `LiveBlurLayer` now also requires its host (visual
  parent) to be visible and follows the host's `IsVisibleChanged`. All views stay loaded and are only
  Collapsed, so before this the layers of every hidden view (~12 in Glass + Schwebend + Voll) kept
  mirroring their source and ran a `TransformToVisual` after every layout pass anywhere in the window.
  A layer also reacts only to the `PerformanceState` flags it reads and keeps its effect object while
  it stays on (it used to create a new BlurEffect/lens effect - a new render surface - on every flag
  change, including unrelated ones like the shadow flags).
- **Overlay mask cached:** the `OverlayBars` mask (`DrawingBrush` over the whole view, applied on
  every scroll frame) has `RenderOptions.CachingHint = Cache`; a new mask is built on every size change,
  so the cache always matches.
- **Ungated shadows:** the two slider-thumb shadows (shared `ModernHorizontalSliderThumbStyle` and the
  seven Soll-Zeiten equalizer thumbs) ignored the Schatten setting; they now have the `ShowShadows`
  trigger (checked headlessly: on by default, off at "Aus", back on).
- `RoundedClipConverter` (clip of every DataGrid) returns a frozen geometry.
- **Not done - each changes the look and needs a visual check / decision:**
  - Bar blur radius 24 (+24 px bleed per side) -> 12-16: less GPU work per scroll frame, visibly less
    frosted.
  - `BitmapCache` on static chrome over scrolling content (bars, dashboard slab, StatCards,
    `CardBorderShadowStyle`): scroll frames would only re-composite them. In Solid with shadows off
    their text would lose ClearType (cached text is grayscale), so it needs a look in every
    material/shadow combination.
  - Island shadows (sidebar, log) as a separate cached "shadow plate" instead of an Effect on the island
    (the shadow is re-run on every hover / pill slide / log line).
  - Toast: per-frame tracking only while it slides (now while it is shown, ~3 s).
  - Legend hover scale inside the `BitmapCache` analytics card (re-rasterizes the card with all glow
    blurs per hover frame): no hover zoom in Glass, or move the row out of the cached card.

**Needs a visual check by the user (not launched):** Glass + Schwebend + Glas-Effekte Reduziert/Voll -
switch between Abwesenheiten, Soll-Zeiten, Einstellungen and the dashboard (Visuell) and scroll each:
the frosted bars must show the blurred content right away on every switch (no frame without blur), the
edges of the bar holes must look as before; the toast must still be frosted; the lens pills must
still bend the labels when sliding. Schatten = Aus: the slider thumbs have no shadow.

## Smaller items (done in 1.9.3.5)

- **Keyboard hook off the UI thread:** `KeystrokeActivityService` installs `WH_KEYBOARD_LL` on its own
  background thread with its own message loop (Windows delivers the callback on the installing
  thread, so on the UI thread every UI stall delayed every keystroke system-wide and a long one made
  Windows silently remove the hook). The 20 s flush runs on a thread-pool timer and writes outside the
  counter lock (it used to hold the lock - and thereby the hook - during the database write); the
  start-up prune runs in the background. Checked headlessly: hook on its own thread, counts flushed to
  the database, the thread ends at once when switched off.
- **Period read:** project summaries are found by a dictionary instead of a linear search per entry,
  `IsAbsenceProject` remembers its answer per project name. 4-year read of the synthetic database:
  34 -> 27 ms (totals checked against a direct SQL sum).
- **Settings view:** the heatmap editor is rebuilt on a revisit only if the stops or the theme
  dictionaries changed; the system info (file version, build date, runtime, OS) is computed once.
- **Bug fixed:** the sidebar's sliding pill kept its old border color after a theme change
  (`FindResource` replaced the XAML's DynamicResource); it now keeps a resource reference.
- Left as is: culture-sensitive `TimeSpan.Parse` in the period read (switching to `ParseExact` would
  reject legacy rows without seconds; the gain is small).

**Needs a visual check by the user (not launched):** Aktivitäts-Zeitleiste on - typing still counts
(bars in today's editor grow within a minute), switching the feature off and on, closing the app
while it is on; Settings - heatmap editor after a theme change shows the new theme's look, editing a
stop still updates the cards; the sidebar pill border after a theme change.
