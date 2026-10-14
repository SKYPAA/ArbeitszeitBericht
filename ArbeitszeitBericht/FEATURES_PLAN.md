# Features & Quality-of-Life Plan

Agreed with the user on 2026-10-14 after a code review of ideas. Work through the steps **in order**.
Each step is one commit. Mark a step done in the overview table when it lands, and keep `AGENTS.md`
in sync (its own rule). Every file/method named below was checked in the code at version 1.9.3.5;
line numbers are approximate.

## Ground rules (read before step 1)

- **Read `AGENTS.md` first.** It has the glass/layout/performance rules that new UI must follow.
  The most relevant ones here: theme tokens only, no hard-coded colors; cards use `CardBorderStyle`;
  no `Effect` on large containers; never start a `Forever` animation on `Loaded`; every new
  `DatabaseService` write method must call `InvalidateReadCache(directoryPath)` after its commit;
  queries filter on the bare `EntryDate` column so the index is used.
- **Do not launch the app** (no `dotnet run`, no UI automation, no screenshot runs). The user works
  on this machine and does not want windows popping up. Build with
  `dotnet build ArbeitszeitBericht\ArbeitszeitBericht.csproj -c Release`: Release avoids the `bin\Debug`
  folder, which is often locked by the user's running Debug build. From step 3 on, run
  `dotnet test ArbeitszeitBericht.Tests -c Release`. At the end of each step, list for the user what
  to check visually.
- **Version:** follow the versioning policy in `AGENTS.md` (one bump per commit, lower segments reset
  to 0), with one rule from the user for this series: the feature batch is **one Minor release**.
  Step 4 (the first feature) bumps Minor to 1.10.0.0; every later feature step (5-12) bumps only the
  third segment (1.10.1.0 ... 1.10.8.0), not Minor again. Steps 1-3 use Patch/Build as the table
  shows. The overview table lists the version per step, assuming one commit per step in this order;
  if steps are combined into one commit, use one bump and shift the later numbers. With step 4 also
  set `AssemblyVersion` to `1.10.0.0` (it stays there for steps 5-12). The new settings folder that
  follows is handled by the existing `Settings.Default.Upgrade()` migration in `App.OnStartup`.
- **Git:** HEAD is detached at the tip of local `master` (cec450e). Before the first commit, ask
  the user which branch to commit on. One commit per step: code + version bump + `AGENTS.md` + this
  file.
- **Settings:** new user preferences go into `Properties/Settings.settings` **and**
  `Properties/Settings.Designer.cs`. Keep both in sync by hand; the designer generator only runs in
  Visual Studio. Configuration that belongs to the data (target hours, holidays, vacation) goes into
  the database's `AppSettings` table through `TargetHoursConfig`, like the existing target hours.
- **UI language is German.** Use the wording given in quotes below unless it clearly does not fit.
- **Out of scope (the user declined these):** export, notifications/reminders of any kind, day
  templates or "Vortag kopieren", project colors and budgets, online/secondary backups.
  **Undecided, do not build:** tray quick-logging, notes per entry.

## Overview

Starting version: 1.9.3.5.

| # | Step | Bump | Version | Status |
|---|---|---|---|---|
| 1 | Fix: unsaved editor tabs are lost when the app closes | Patch (bug fix) | 1.9.4.0 | done |
| 2 | Cleanup: remove `ExportSeparator`, stale `AGENTS.md` entries | Build (refactoring/text) | 1.9.4.1 | done |
| 3 | Test project + characterization tests | Build (tooling, app unchanged) | 1.9.4.2 | done |
| 4 | Public holidays (opt-in, all German states + Austria) | Minor (first feature of the batch) | 1.10.0.0 | done |
| 5 | Vacation balance ("Urlaubskonto") | third segment | 1.10.1.0 | done |
| 6 | "Jetzt" button with selectable rounding | third segment | 1.10.2.0 | done |
| 7 | Suggestions from activity data | third segment | 1.10.3.0 | done |
| 8 | Keyboard shortcuts | third segment | 1.10.4.0 | done |
| 9 | Undo / redo | third segment | 1.10.5.0 | done |
| 10 | Archive projects | third segment | 1.10.6.0 | done |
| 11 | Launch at Windows startup (opt-in) | third segment | 1.10.7.0 | done |
| 12 | Overtime trend chart (experimental) | third segment | 1.10.8.0 | done |

Why this order: the data-loss fix comes first. The test project comes before the holidays because
step 4 restructures `CalculatePeriodSummary`, and the tests from step 3 must first pin down today's
numbers. Step 6 adds the rounding helper that step 7 reuses. Step 8 needs Ctrl+J from step 6, and
step 9 makes the rows added in steps 6/7 undoable. Step 12 is last because it is experimental and
builds on the per-day balance from step 4.

---

## Step 1 - Unsaved editor changes are lost when the app closes

**Problem:** closing one editor tab asks to save (`MainWindow.CloseTab` -> `TextEditorControl.PromptToSaveIfDirty`),
and so does the standalone `TextEditorWindow`. Closing the main window does not: `MainWindow.Window_Closing`
(`MainWindow.xaml.cs` ~2351) only unsubscribes the toast handler, so unsaved edits are silently dropped.

**Do:**
- Add `bool ConfirmCloseEditorTabs()` to `MainWindow`. For each tab in `EditorTabs` whose `Control.IsDirty`
  is set: call `SelectTab(tab)` (so the user sees which day it is), then `tab.Control.PromptToSaveIfDirty()`.
  Return false on the first false. `PromptToSaveIfDirty` returns false for "Abbrechen" and for a failed
  save, and true for "Ja" (saved) or "Nein".
- In `Window_Closing`: `if (!ConfirmCloseEditorTabs()) { e.Cancel = true; return; }`. Only after that
  run the existing unsubscribe/log, and call `Detach()` on every editor control.
- **Logoff/shutdown:** WPF does not raise `Window.Closing` when the Windows session ends; it raises
  `Application.SessionEnding`. In `App.xaml.cs`, handle it: if the main window has a dirty editor tab,
  set `e.Cancel = true` and `Dispatcher.BeginInvoke` this sequence: activate the window, run
  `ConfirmCloseEditorTabs()`, and `Shutdown()` if it returns true. While the prompt is open, Windows
  shows the app as blocking shutdown. That is expected, and the user can still force it.

**Visual check for the user:** edit a day without saving and close the app -> a prompt appears;
"Abbrechen" keeps the window open; "Ja" saves and closes.

**AGENTS.md:** in "Tabbed Lifecycle & Dirty Check", note that closing the app (and Windows logoff
via `SessionEnding`) prompts for every dirty tab.

---

## Step 2 - Cleanup

- Remove the unused setting `ExportSeparator` from `Properties/Settings.settings` (~line 47) and
  `Properties/Settings.Designer.cs` (~line 196). Nothing else references it. Old values in users'
  `user.config` files are ignored harmlessly.
- `AGENTS.md`: remove the relic hotkeys (they existed in earlier versions and are gone): "and keyboard
  shortcuts (`Ctrl+N`, `Ctrl+O`, `Ctrl+M`)" in Architecture > `MainWindow`, and "or `Ctrl+M`" in
  feature section 8. Also remove the Architecture bullets for `ProjectDetailWindow` and
  `ProjectManagementWindow`; those windows no longer exist (see "Legacy Removal" in section 4).

---

## Step 3 - Test project

**Create** `ArbeitszeitBericht.Tests/ArbeitszeitBericht.Tests.csproj` next to the app project and add
it to `ArbeitszeitBericht.sln` (`dotnet sln add`).
- xUnit (current stable) + `Microsoft.NET.Test.Sdk` + the xUnit VS runner.
- `TargetFramework` `net10.0-windows` and `<UseWPF>true</UseWPF>` (the app assembly references WPF),
  plus a `ProjectReference` to `..\ArbeitszeitBericht\ArbeitszeitBericht.csproj`.
- Tests must never open a window and never call `Properties.Settings.Default.Save()`.

**Database fixture** (`TestDatabase : IDisposable`): a fresh temp folder per test with its own
database file. Find out how the app creates a new, empty database (`DatabaseService.DatabaseExists`
requires the file to exist before `InitializeDatabase` does anything) and do the same. `DatabaseService`
keeps static per-file state (init set, read cache), so: use a unique path per test; in `Dispose` call
`DatabaseService.ResetDatabaseInitialization(path)` and `SqliteConnection.ClearAllPools()` before
deleting the folder. The daily auto-backup may create a `Backups` folder; it is deleted with the folder.
`ReadFilesInRange` reads `Settings.Default.EnableBreakWarnings`; the test host gets the default value,
which is fine.

**Characterization tests** (pin down today's behavior before step 4 changes it):
- `CalculatePeriodSummary` on a fixture with normal work days, `Pause`, `Feierabend`, an `Urlaub`
  range booked through `SaveAbsenceRange` (creates the 0-duration cap row), `Freizeitausgleich`, and
  a manually booked `Feiertag`. Assert `RawTargetDuration`, `TotalActualDuration`, `TotalAbsenceDuration`,
  `TotalTargetDuration`, `OvertimeDelta`, `TotalOvertimeBalance` (with `InitialOvertimeHours` set),
  `WorkedDays`, `TotalBreaks`.
- `SaveEntriesForDate` -> `GetEntriesForDate` round trip.
- `SaveAbsenceRange` / `DeleteAbsenceRange` (weekend skipping, target hours vs custom hours, 0 h days skipped).
- `TimeHelper.ChangePeriod` for every preset, including "Tag" skipping 0 h days.
- `TimeEntryItem.TryParseTime` (the formats the editor accepts) and `ArbZgHelper.CheckRules`
  thresholds.
- Migrations: a fresh database ends at `PRAGMA user_version = 5` with both v5 indexes.

**AGENTS.md:** in "Tech Stack", document the test project and the `dotnet test ... -c Release`
command, and change the "small console project" advice to "add tests to `ArbeitszeitBericht.Tests`".

---

## Step 4 - Public holidays (opt-in)

**Design:**
- **Holidays are computed, never written to the database.** A holiday is a date whose target is 0 h
  (like a weekend) and which has a name. Turning the option off restores the old numbers at once.
- **Off by default.** The configuration belongs to the data (target hours do too), so it lives in
  `AppSettings` through `TargetHoursConfig` and is edited in the **Soll-Zeiten** view.

**Model** (`Models/TargetHoursConfig.cs`):
- New properties: `HolidayRegion` (string, `""` = off) and `HolidayAssumptionBavaria` (bool,
  default true). Stored as `AppSettings` keys `Holiday_Region` and `Holiday_BY_Assumption`.
  `ReadTargetHoursConfig` only handles values that parse as a double (`double.TryParse` gate), and
  `SaveTargetHoursConfig` writes a `Dictionary<string, double>`: extend both for string/bool values.
- New `double GetTargetHoursForDate(DateTime date)`: 0 on a holiday, otherwise
  `GetTargetHoursForDay(date.DayOfWeek)`. New `string? GetHolidayName(DateTime date)`.
  Keep `GetTargetHoursForDay` for UI that shows weekday targets.

**Calculator:** `Helpers/HolidayCalculator.cs`, pure and static:
`IReadOnlyDictionary<DateTime, string> GetHolidays(string region, int year, bool bavariaAssumption)`,
cached per (region, year, flag). Easter by the anonymous Gregorian algorithm (Meeus/Jones/Butcher).
Region codes are ISO 3166-2 (`DE-BW` ... `DE-TH`, `AT`); the UI shows German names. Verify the
rules against the current state laws before relying on them. This is the state as of 2026:

| Holiday | Date | Regions |
|---|---|---|
| Neujahr | 1.1. | DE all, AT |
| Heilige Drei Könige | 6.1. | BW, BY, ST, AT |
| Internationaler Frauentag | 8.3. | BE (from 2019), MV (from 2023) |
| Karfreitag | Easter -2 | DE all (not AT: abolished there in 2019) |
| Ostersonntag | Easter | BB, HE, AT (a Sunday: only matters with Sunday target hours) |
| Ostermontag | Easter +1 | DE all, AT |
| Tag der Arbeit / Staatsfeiertag | 1.5. | DE all, AT |
| Christi Himmelfahrt | Easter +39 | DE all, AT |
| Pfingstsonntag | Easter +49 | BB, HE, AT (Sunday) |
| Pfingstmontag | Easter +50 | DE all, AT |
| Fronleichnam | Easter +60 | BW, BY, HE, NW, RP, SL, AT |
| Mariä Himmelfahrt | 15.8. | SL, AT; BY only with `HolidayAssumptionBavaria` |
| Weltkindertag | 20.9. | TH (from 2019) |
| Tag der Deutschen Einheit | 3.10. | DE all |
| Nationalfeiertag | 26.10. | AT |
| Reformationstag | 31.10. | BB, MV, SN, ST, TH; HB, HH, NI, SH from 2018; all of DE in 2017 only |
| Allerheiligen | 1.11. | BW, BY, NW, RP, SL, AT |
| Buß- und Bettag | Wednesday before 23.11. | SN |
| Mariä Empfängnis | 8.12. | AT |
| 1. Weihnachtstag / Christtag | 25.12. | DE all, AT |
| 2. Weihnachtstag / Stefanitag | 26.12. | DE all, AT |
| Tag der Befreiung (one-off) | 8.5.2020, 8.5.2025 | BE |

Deliberately excluded: Augsburger Friedensfest (8.8., city of Augsburg only), Fronleichnam in
individual communes of SN/TH, the Austrian Landespatron days (not statutory days off), and 24.12./31.12.
(not statutory).

**Use the date-based target everywhere.** Replace every `GetTargetHoursForDay(dt.DayOfWeek)` with
`GetTargetHoursForDate(dt)`: `TimeHelper.ChangePeriod` (~22; the "Tag" stepper then skips holidays),
`DatabaseService` ~877 (`CalculatePeriodSummary`), ~1466 (`ReadMonthDayDetails`), ~2007
(`SaveAbsenceRange`), `AbsenceView` ~407 (preview), `AnalyticsControl` ~290/336/585 (holidays drop out
of the daily chart like weekends do).

**Overtime rule:** on a holiday, the target is 0 and **absence credit for that day is ignored**.
Otherwise a manually booked "Feiertag" (8 h credit) on a computed holiday would turn into +8 h. Work on
a holiday counts fully as overtime. Today `CalculatePeriodSummary` takes the absence credit from the
per-project totals, which have no dates. Restructure it: compute a per-day record, e.g.
`DayBalance(Date, Work, AbsenceCredit, Target)`, in the per-day loop of `ReadFilesInRange`, which
already separates absence from work per day. Expose it (e.g. `PeriodSummary.DayBalances`) and sum
it in `CalculatePeriodSummary`. Keep the existing rule that target hours count only for days that
have entries. **With holidays off, the step-3 characterization tests must pass unchanged.** Step 12
reuses `DayBalances`.

**Absence booking:** with holidays on, `SaveAbsenceRange` and the `AbsenceView` preview always skip
computed holidays, in both the target-hours and the custom-hours mode. Preview row status:
"Feiertag: {Name} (übersprungen)". `DeleteAbsenceRange` stays unchanged, so the user can still remove
an old manual "Feiertag" booking.

**Display:**
- `CustomMonthCalendar`: show the holiday name on the cell (small label or tooltip; non-working-day
  look). **Do not create `DayDetails` for days without entries**: `LoadMonthDurations` feeds the
  DatePicker heatmaps, which would then color those days as 0 h. Pass the names separately, e.g. a
  `HolidayNames` dictionary set together with `DayDurations` in `AbsenceView.LoadMonthData`, so the
  cells are still built only once (performance rule 14).
- Editor: a small "Feiertag: {Name}" chip next to the date when the day is a holiday.
- Dashboard, "Tag" preset on a holiday without entries: `BannerNoEntries` reads "Feiertag – {Name}".

**UI (Soll-Zeiten view):** a new card "Gesetzliche Feiertage":
- CheckBox "Feiertage automatisch berücksichtigen" (off).
- ComboBox for the region, enabled only while the box is checked: the 16 German states
  alphabetically, then "Österreich".
- Shown for Bayern only: CheckBox "Mariä Himmelfahrt (Gemeinde mit überwiegend katholischer
  Bevölkerung)", checked by default.
- A read-only list of the selected region's holidays for the current year, so the user can verify them.
- Saved with the view's existing save bar through `SaveTargetHoursConfig`, which already invalidates
  the read cache, so cached months pick up the change.

**Tests:**
- Easter: 2008-03-23, 2019-04-21, 2024-03-31, 2025-04-20, 2026-04-05, 2027-03-28, 2038-04-25.
- Buß- und Bettag: 2024-11-20, 2025-11-19, 2026-11-18.
- Every region's 2026 list.
- Validity years: Frauentag BE 2018 no / 2019 yes, MV 2022 no / 2023 yes; Reformationstag NI 2017
  (one-off) and 2018+; Weltkindertag TH 2018 no / 2019 yes; Tag der Befreiung BE only in 2020/2025.
- Austria, including no Karfreitag.
- `CalculatePeriodSummary`: work on a holiday counts fully as overtime; a manual Feiertag on a
  holiday gives delta 0; holidays off gives the step-3 results.
- `SaveAbsenceRange` skips holidays; `ChangePeriod` "Tag" skips holidays.

**AGENTS.md:** a new feature section, plus a note in "Target Hours & Overtime Tracking".

---

## Step 5 - Vacation balance ("Urlaubskonto")

**Configuration** in `TargetHoursConfig` (`AppSettings`), edited in the **Soll-Zeiten** view as a new
card "Urlaubsanspruch":

| Property | Key | Meaning |
|---|---|---|
| `VacationDaysPerYear` | `Vacation_DaysPerYear` | default entitlement; 0 = not set up |
| `VacationDaysByYear` (`Dictionary<int,double>`) | `Vacation_Year_<yyyy>` | entitlement for a single year that differs (part-time, partial year) |
| `VacationStartYear` | `Vacation_StartYear` | first tracked year |
| `VacationCarryOverDays` | `Vacation_CarryOverDays` | remaining leave brought into the start year |

**Pitfall:** `TargetHoursConfig.Clone()` is `MemberwiseClone`, so a dictionary would be shared with
`DatabaseService`'s cached instance. Deep-copy it in `Clone()`.

**Counting:**
- A day's vacation share = "Urlaub" hours that day / `GetTargetHoursForDate(date)`. The project
  name matches case-insensitively, as in `IsAbsenceProject`.
- Days with target 0 (weekends, holidays from step 4) do not count.
- Clamp the share to 1 and round it to the nearest 0.5 (half days).
- Query: the sum of `DurationTicks` per `EntryDate` for "Urlaub", from 1 Jan of the start year to
  31 Dec of the requested year, filtered on bare `EntryDate`.

**Balance per year Y:**
- `Entitlement(Y)` = the year's override, otherwise the default.
- `CarryOver(StartYear)` = the configured value; `CarryOver(Y)` = `Remaining(Y-1)`.
- `Taken` = days up to and including today; `Planned` = days after today.
- `Remaining = Entitlement + CarryOver - Taken - Planned`. It may go negative (show it in the error color).
- Expiry of carried-over days (e.g. 31 March) is not modeled.

API: `DatabaseService.GetVacationBalance(directoryPath, year, today)` returns a `VacationBalance`
record. Keep the arithmetic in a pure helper so it can be tested without a database.

**UI:**
- Soll-Zeiten card: "Urlaubstage pro Jahr", "Erfasst ab Jahr", "Resturlaub zu Beginn", and a small
  list "Abweichender Anspruch" (year + days, add/remove). Saved through the existing save bar.
- `AbsenceView`, right summary panel: a card "Urlaubskonto {Jahr}" for the year of the calendar's
  displayed month, showing Anspruch, Übertrag, Genommen, Geplant and Verbleibend. If vacation is
  not set up, show a short hint pointing to Soll-Zeiten.
- When "Urlaub" and a range are selected, add a preview line: "Diese Buchung: X Tage -> danach
  verbleibend Y". Days in the range already booked as Urlaub are not counted twice; use the same
  holiday-aware rules.
- Refresh in `InitializeData` and after every save/delete (the `LoadMonthData` path).

**Tests:** half days; weekends and holidays excluded; a carry-over chain across 3 years; overrides;
taken vs. planned split by `today`; `Clone()` deep copy.

**AGENTS.md:** feature section 8 (absences) and section 7 (target hours).

---

## Step 6 - "Jetzt" button with selectable rounding

**Settings** (`user.config`):
- `NowRoundingMode` (string: `None` / `Nearest` / `Down` / `Up`, default `Nearest`)
- `NowRoundingMinutes` (int, default 5)

UI in Einstellungen > "Regeln & Schwellenwerte", next to the existing editor rounding ComboBox
(`SettingsView.xaml` ~623), labeled "Rundung für „Jetzt“":
- [Nicht runden | Kaufmännisch (nächstgelegen) | Immer abrunden | Immer aufrunden]
- [auf 5 | 10 | 15 | 30 Minuten], disabled for "Nicht runden"

**Helper** `Helpers/TimeRounding.cs`: `enum RoundingMode { None, Nearest, Down, Up }` and
`TimeSpan Round(TimeSpan time, int stepMinutes, RoundingMode mode)`. Drop the seconds first. **Never
wrap past midnight**: cap the result at 23:59. The existing `TextEditorControl.RoundTimeSpan` uses
`% 24`, so 23:58 rounded to 5 min becomes 00:00; switch it to the helper (`Nearest`, `TimeRoundingMinutes`),
which fixes that too.

**Editor** (`TextEditorControl`):
- A "Jetzt" button next to "+ Eintrag hinzufügen" (`TextEditorControl.xaml` ~284), same style,
  tooltip "Aktuelle Uhrzeit eintragen (Strg+J)". Add a `KeyBinding` for Ctrl+J like the Ctrl+S one
  (~line 114).
- Visible only when `CurrentDate == DateTime.Today`. Re-evaluate on `LoadDate`, when the control
  becomes visible, and on click, because an editor can stay open past midnight.
- Behavior: `t = Round(DateTime.Now.TimeOfDay, step, mode)`.
  - If the last row has no time, fill it.
  - Else if `t` is later than the last row's time, append a row (time `t`, project
    `GetDefaultProjectForNewRow(lastRow)`) and focus its project box (`FocusRowProject`).
  - Else (e.g. rounding down right after an entry), add nothing: focus the last row's project box
    and show the status "Letzter Eintrag ist bereits {time}".
- **Pitfall:** `TimeTextBox_LostFocus` and `CommitAllPendingEdits` round with `TimeRoundingMinutes`
  even when nothing was typed. A "Jetzt" value of 08:07 (rounding "Nicht runden", editor rounding
  5 min) would become 08:05 just by tabbing through it. Normalize and round only when the text changed
  since the box got focus (remember it on `GotKeyboardFocus`).

**Tests:** `TimeRounding`: every mode, every step, exact boundaries, seconds, 23:58 with Up and Nearest.

**AGENTS.md:** section 2 (editor) and the settings list in section 6.

---

## Step 7 - Suggestions from activity data

The activity timeline (`KeystrokeActivityService`, opt-in `EnableActivityTimeline`) already records
keystroke counts per minute. Use them to suggest the start of the day and a forgotten "Feierabend".

- **Setting** `EnableActivitySuggestions` (bool, default true): a sub-option under
  `CheckBoxEnableActivityTimeline` (`SettingsView.xaml` ~871), enabled only while the timeline is on.
  Suggestions appear only while `App.ActivityTimelineEnabled` and this setting are both on.
- **Pure helper** `Helpers/ActivitySuggestions.cs`: `TimeSpan? FindFirstActivity(IReadOnlyDictionary<int,long> minuteCounts)`
  and `FindLastActivity(...)`. Ignore stray keystrokes:
  - start = the first minute m with a count > 0 for which minutes m..m+9 hold >= 30 keys;
  - end = the last minute m with a count > 0 for which minutes m-9..m hold >= 30 keys.
  - Keep the constants in one place.
- **Start suggestion:** the date is today or earlier, no row has a time, and a first activity
  exists. Hint: "Erste Aktivität um 07:42 – als Arbeitsbeginn eintragen?" with [Übernehmen] [✕].
  "Übernehmen" adds a row with the time rounded by the step-6 settings and the project
  `GetDefaultProjectForNewRow(null)`, then focuses the project box.
- **End suggestion:** the date is before today, there is at least one row, there is no
  "Feierabend" row, and the last activity (rounded) is later than the last row's time. Hint:
  "Letzte Aktivität um 17:13 – als Feierabend eintragen?". "Übernehmen" appends a "Feierabend" row.
- Neither suggestion saves; both mark the editor dirty (undoable once step 9 lands).
- **UI:** an inline hint bar inside the editor above the timeline (theme tokens, e.g.
  `GlassSurfaceSubtleBrush` + rim). "✕" hides it for that date for the rest of the session.
  **Not a toast and not a Windows notification:** the user explicitly does not want notifications.
- **Data:** `LoadActivityData` already reads `GetKeystrokeMinuteCounts`; keep the counts on the
  control instead of reading them twice. Re-evaluate after `LoadDate`, after `LoadActivityData`
  (including its refresh timer for today) and after `TimelineItems` changes.

**Tests:** the helper with synthetic minute maps: stray keys at 03:00 are ignored, start and end
are detected, an empty map gives no result.

**AGENTS.md:** section 2 (editor).

---

## Step 8 - Keyboard shortcuts

| Keys | Action | Implementation |
|---|---|---|
| Strg+1 … Strg+5 | Hauptübersicht, Abwesenheiten, Projekte, Soll-Zeiten, Einstellungen | the `NavButton*_Click` code path, so the nav history and sliding indicator stay correct |
| Strg+T | open today in the editor | `OpenOrSelectEditorTab(DateTime.Today)` |
| Strg+O | open the "+ Tag öffnen…" date picker | `DatePickerAddDay.IsDropDownOpen = true` |
| Strg+W | close the active editor or project-search tab | `CloseTab` / `CloseProjectSearchTab` (save prompt included) |
| Strg+Tab / Strg+Umschalt+Tab | next/previous sidebar entry, in the order shown | |
| Alt+← / Alt+→ | history back/forward (same as the mouse side buttons) | `NavigateHistoryBack` / `NavigateHistoryForward` |
| Strg+Bild↑ / Strg+Bild↓ | dashboard: previous/next period (= ‹ ›); editor: open the previous/next working day | `ButtonPreviousPeriod_Click`/`Next`; editor: `TimeHelper.ChangePeriod` "Tag" + `OpenOrSelectEditorTab` (opens/selects that day's tab, the same as every other "open day" action) |
| F5 | reload the dashboard | `ButtonRefresh_Click` path |
| Strg+S | save (exists) | |
| Strg+J | "Jetzt" (step 6) | |

- One `MainWindow_PreviewKeyDown` handler. With Alt held, WPF reports `Key.System`, so use
  `e.Key == Key.System ? e.SystemKey : e.Key`.
- Ctrl+Tab must be handled in the Preview event: the `TabControl`s in Settings and the dashboard
  handle Ctrl+Tab in their own `KeyDown`.
- Set `e.Handled = true` only for keys actually used.
- Add the shortcut to the tooltips of the matching buttons ("(Strg+T)" etc.).
- Add a card "Tastenkürzel" in Einstellungen > "Info & System" listing all shortcuts, including the
  editor ones (and Strg+Z/Y once step 9 lands).

**AGENTS.md:** document the shortcuts under Architecture > `MainWindow`.

---

## Step 9 - Undo / redo

### a) Editor (Strg+Z, Strg+Y / Strg+Umschalt+Z)

- **Pure class** `Helpers/EditorUndoStack` (testable): snapshots are
  `IReadOnlyList<(string Time, string Project)>`, capped at 100. `Undo`/`Redo` return a snapshot.
  A new commit point clears redo.
- **Commit points, not keystrokes:** the project box updates on every keystroke
  (`UpdateSourceTrigger=PropertyChanged`), so do not snapshot per change. Keep `_lastCommittedState`.
  At each commit point (a field loses focus after its normalization, insert/delete/add row, "Jetzt",
  a suggestion applied), compare the current state with it. If they differ, push `_lastCommittedState`
  and set it to the current state.
- **Ctrl+Z:** call `CommitAllPendingEdits()` plus a commit point first (so Ctrl+Z while typing
  reverts that field), then restore the popped snapshot.
- **Keys:** handle them in the editor's `PreviewKeyDown`. A `KeyBinding` would never fire, because
  `TextBox` has its own class-level Undo binding for Ctrl+Z.
- **Restore in place:** set `Time`/`Project` on the existing items and insert/remove only at the end.
  **No `Items.Refresh()`** (performance rule 13). Suppress the `PropertyChanged` reactions while
  restoring, as `_isLoading` does. Then run `UpdateDurationsAndValidation`, `UpdatePreview` and the
  activity fractions.
- **Dirty state:** keep `_savedState`, set in `LoadDate` and after a successful save. After undo/redo,
  `SetDirtyState(current != _savedState)`, so undoing back to the saved state is clean again.
  `LoadDate` clears both stacks.
- Optional small ↶ ↷ icon buttons in the editor's action bar, disabled when a stack is empty, with
  tooltips "Rückgängig (Strg+Z)" / "Wiederholen (Strg+Y)".

### b) "Rückgängig" on the toast after destructive calendar actions

- **Toast:** extend `ToastService` with an optional action (`actionText`, `Action`). The event
  signature changes (`Action<string, ToastType, int>`), so pass a small request record through
  `MainWindow.ToastService_OnShowToast` to `ToastNotificationControl`. Add a button to the card.
  The card's click-to-dismiss must not swallow the button click. Toasts with an action stay ~8 s.
  The action is dropped when the toast closes or is replaced.
- **Snapshot/restore in `DatabaseService`:**
  - `SnapshotDays(directoryPath, from, to)` returns the `GetEntriesForDate` rows for each date in
    the range.
  - `RestoreDays(directoryPath, snapshot)` runs in one transaction: for every date in the snapshot,
    rewrite its entries (as `SaveEntriesForDate` does), or delete the day's entries if the snapshot
    for that date is empty. Then `InvalidateReadCache`.
- **Use it in `AbsenceView`** for:
  1. the context-menu "Abwesenheit entfernen" (`CustomCalendar_DayRemoveAbsenceRequested`). It
     currently deletes **all** entries of the day/selection, work included, with no confirmation, so
     undo matters most here;
  2. "Entfernen" mode in `ButtonSave_Click`;
  3. a booking that overwrote existing days.
- After undo: `LoadMonthData`, `UpdatePreview`, raise `AbsenceSaved` (the dashboard reloads).
- **Open editor tabs:** reload any open, non-dirty editor tab for an affected date. The same gap
  exists today for normal absence bookings (`AbsenceCtrl_AbsenceSaved` only refreshes the dashboard),
  so fix both with one helper in `MainWindow`.
- **Out of scope for undo:** project delete/merge/rename (they already confirm; delete reassigns
  entries to "Gelöscht", which cannot be reversed per day), target hours, settings.

**Tests:** `EditorUndoStack` (cap, redo cleared by a new commit point). `SnapshotDays` -> `DeleteAbsenceRange`
-> `RestoreDays` round trip gives identical `ReadFilesInRange` results for a work day, a booked absence
day (with its cap row) and a mixed day; the same for a booking over existing days.

**AGENTS.md:** section 2 (editor), section 8 (absences), section 11 (toasts).

---

## Step 10 - Archive projects

- **Schema v6:** `MigrateV5ToV6` runs `ALTER TABLE Projects ADD COLUMN IsArchived INTEGER NOT NULL DEFAULT 0;
  PRAGMA user_version = 6;` in a transaction, wired in `InitializeDatabase` after v4 -> v5. A fresh
  database is created as v4 and falls through. Guard with `PRAGMA table_info(Projects)`, like the
  existing self-heal for tables that are missing despite the version (~line 738).
- `ProjectInfo.IsArchived`; `GetAllProjects` selects it. New `SetProjectArchived(directoryPath, projectId, bool)`,
  which calls `InvalidateReadCache`.
- **Effect:** archived projects are hidden only from the editor's autocomplete. `ReadUniqueProjects`
  (its only caller is `GetUniqueProjects` -> `TextEditorControl.LoadAvailableProjects`) adds
  `AND p.IsArchived = 0`. Everything else stays the same:
  - the dashboard, Listen, Visuell and project search still show archived projects;
  - editor rows that already use one display normally (the ComboBox binds `Text`, so a name missing
    from the list still shows);
  - typing an archived name still works (it saves to the same project, which stays archived).
- **`ProjectManagementView`:**
  - an "Archivieren"/"Wiederherstellen" button for the selected project;
  - a toggle "Archivierte anzeigen" (default off = archived projects hidden; when shown, dimmed with
    an "Archiviert" badge);
  - toast "Projekt '{Name}' archiviert" / "wiederhergestellt";
  - refresh its in-memory project cache through the existing changed/stale path.
- Not archivable: "Pause", "Feierabend", absence names (`IsAbsenceProject`), "Gelöscht". A merge
  keeps the target's flag.

**Tests:** v5 -> v6 migration on a v5 database; a fresh database reaches v6; an archived project is
missing from `GetUniqueProjects` but present in `GetAllProjects` and in period reads.

**AGENTS.md:** the schema chain in Architecture (v6), section 4 (projects).

---

## Step 11 - Launch at Windows startup (opt-in, default off)

- **`Services/StartupRegistrationService.cs`:** the per-user Run key
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value name `ArbeitszeitBericht`, data
  `"<Environment.ProcessPath>"` (quoted).
  - `IsEnabled()`: the Run value exists **and** it is not disabled in
    `HKCU\...\Explorer\StartupApproved\Run` (the same value name; first byte 0x02/0x06 = enabled,
    0x03 = disabled through Task Manager; treat any odd first byte as disabled).
  - `SetEnabled(true)`: write the Run value and delete the app's StartupApproved value if present,
    so an earlier Task-Manager "disable" does not keep it off silently.
  - `SetEnabled(false)`: delete both values.
- **The registry is the source of truth** (no `user.config` setting), so the checkbox reflects
  changes made in Task Manager or Windows Settings > Apps > Autostart. Default off = nothing registered.
- On app start (in the background, non-blocking): if the Run value exists but points to a different
  path, update it (the user moved the app). Never create it there.
- **UI:** Einstellungen > "Allgemein & Integration", near "Startansicht" (`ComboBoxStartupView`,
  `SettingsView.xaml` ~687): CheckBox "Beim Windows-Start automatisch starten", re-read on every visit.
- **Testing:** make the key paths injectable and test against
  `HKCU\Software\ArbeitszeitBericht.Tests\...` (create, assert, delete). **Never toggle the real
  Run key while developing or testing:** that changes the user's machine.

**AGENTS.md:** section 6 (settings), Allgemein & Integration.

---

## Step 12 - Overtime trend chart (experimental)

The user wants to try it and decide afterwards. Keep it **removable**: nothing else may depend on it,
and there is no setting.

- **New `Views/OvertimeTrendChart.xaml(.cs)`**, hosted as a third card ("Überstunden-Verlauf") in
  `AnalyticsControl.xaml` after the daily chart, with the same card style.
- **Data** (computed in the dashboard background read `MainWindow.ReadDataFromDateRangeAsync`,
  cancellable):
  - the period's `DayBalances` (from step 4);
  - the balance at the start of the period = `InitialOvertimeHours` + `OvertimeDelta` of
    [earliest entry date (`GetEarliestEntryDate`), from - 1];
  - hand both to `AnalyticsControl.RenderData`, which already stores data while the page is hidden
    (performance rule 15).
- **Plot:**
  - One value per calendar day from `from` to min(`to`, today). Days without entries keep the
    previous value.
  - A dashed zero line and an accent-colored line. Area above zero tinted with the success color,
    below zero with the error color, at low opacity (theme tokens).
  - A value label at the last point, and a hover tooltip per day column using the daily chart's
    mechanism: "{Datum}: Saldo +12:30 (Tag +0:45)".
  - Only for periods of 2 days or more.
  - Draw it as a few frozen `Path` geometries, not one element per day. No `Effect` on the container,
    no `Forever` animation, and honor `BeginResizeSuspend`/`EndResizeSuspend` like the daily chart.
- **Semantics:** the line is the real account balance (initial value + every delta up to that day).
  The existing "Überstunden" stat card shows `InitialOvertimeHours` + the delta of the **selected
  period only** (`CalculatePeriodSummary.TotalOvertimeBalance`), so the card and the last point match
  only for "Alle bis heute". Do not change the card; tell the user about the difference.

**Tests:** for a fixture period, the sum of the `DayBalances` deltas equals `CalculatePeriodSummary.OvertimeDelta`;
the balance-at-start computation.

**Visual check for the user:** the Visuell tab for Woche / Monat / Jahr in Solid and Glass, light and
dark theme. The user then decides whether to keep it or remove it.

**AGENTS.md:** section 9 (visual analytics), marked experimental.
