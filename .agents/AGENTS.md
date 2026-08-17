# ArbeitszeitBericht - Project Overview & Agent Guidelines

## 🤖 IMPORTANT: AGENT INSTRUCTIONS
**EVERY AGENT MUST READ AND FOLLOW THIS RULE:**
You must keep this `AGENTS.md` file up to date! Whenever you add a new major feature, modify the architecture, or change how the application works, update this file to reflect the new state of the project. This ensures future agents have an accurate understanding of the system.

## 🔢 Versioning Policy
**EVERY AGENT MUST EVALUATE AND UPDATE THE VERSION after making changes.**

The application uses **4-part versioning**: `Major.Minor.Patch.Build` (e.g. `1.0.0.0`).

The version is defined in **one place**: `ArbeitszeitBericht/ArbeitszeitBericht.csproj` — update all three properties together:
```xml
<Version>X.Y.Z.W</Version>
<AssemblyVersion>X.Y.Z.W</AssemblyVersion>
<FileVersion>X.Y.Z.W</FileVersion>
```
The Settings UI (`SettingsView`) reads the version dynamically from the assembly at runtime — no hardcoded version strings elsewhere.

### Which part to bump

| Segment | When to bump | Examples |
|---------|-------------|----------|
| **Major** (`X.0.0.0`) | Breaking changes, complete rewrites, major architecture overhauls, target framework upgrades (e.g. .NET 8 → .NET 10) | Rewriting the data layer from files to SQLite; changing from multi-window to single-window tabbed UI; upgrading .NET major version |
| **Minor** (`1.X.0.0`) | New features, new views, new functional capabilities that don't break existing behavior | Adding a new sidebar tab (e.g. Absence Booking view); adding a new theme; adding visual analytics charts; adding a new settings section |
| **Patch** (`1.0.X.0`) | Bug fixes, small behavioral corrections, performance improvements, dependency security updates | Fixing a crash when opening an empty database; correcting overtime calculation rounding; updating a NuGet package for a security fix; fixing a layout glitch |
| **Build** (`1.0.0.X`) | Cosmetic-only changes, text/label corrections, tooltip wording, comment updates, code refactoring with no user-visible change | Fixing a typo in a German label; renaming internal variables; adjusting padding/margins; reordering code for readability |

### Rules
1. **Always bump exactly one segment** — the highest applicable one. When you bump a segment, reset all lower segments to `0`. Example: `1.2.3.4` → new feature → `1.3.0.0`.
2. **Multiple changes in one session**: evaluate the highest-impact change and bump that segment once.
3. **When in doubt**, prefer bumping the higher segment. It's better to over-communicate change than to under-communicate it.
4. **Commit the version bump** together with the code changes it describes — never in a separate commit.

## 🎯 Project Purpose
"ArbeitszeitBericht" (Working Time Report) is a C# WPF MVVM desktop application designed for quick logging and evaluation of working hours. It stores working times in a local SQLite database, allowing it to provide fast overviews, statistics, and detailed breakdowns per project and per day.

## 🚀 Feature Range
The application currently supports the following features:

### 1. SQLite Database Storage
- **Database:** Stores all time entries in an `Arbeitszeiten.db` SQLite database file.
- **Legacy Support:** The application can automatically migrate legacy `yyyyMMdd_AZ.txt` files into the database.
- **Projects & TFS ID:** Projects in the database are stored in a separate table and can optionally have an associated TFS workitem ID (`TfsId`), which is displayed in project overviews as clickable hyperlink links opening `https://support.ngroup.info/Root/Teams/_workitems?id=<workitemID>`. Right-clicking on any TFS ID opens a context menu allowing the user to quickly copy the TFS ID to the clipboard (`📋 TFS ID kopieren`) or open it in the browser (`🌐 Im Browser öffnen`).
- **Special Keywords:** 
  - `"Pause"`: Denotes a break. Time spent in a break is NOT added to the total work time (including calendar day totals and heatmaps in `LoadMonthDayDetails`).
  - `"Feierabend"`: Denotes the end of the working day.

### 2. Integrated Visual Editor with Live Preview
- A built-in visual editor (`TextEditorWindow`) for creating and editing time entries.
- **Visual Timeline:** Users manage time entries using inputs (e.g., text boxes for time, combo boxes for projects), and can insert new entries at any position or delete existing entries.
- Features a real-time live preview on the right side of the editor to show the parsed work times and totals before saving to the database.

### 3. Dashboard and Overviews
- **Instant Live Auto-Update:** Timeframe adjustments, database changes, and period steppers trigger instant automatic calculation and reloading without requiring a manual submit button.
- **Overhauled Header Toolbar & Timeframe Workflow:** Modernized top header workflow in `MainWindow` focusing strictly on timeframe navigation. Features segmented preset buttons (`[ Tag ] [ Woche ] [ Monat ] [ Jahr ] [ Alle ]`, defaulting to **Tag**), a centered period title display with fixed width (`Width="100"`, `TextAlignment="Center"`) displaying stacked two-line dates in "Alle"/custom mode, ensuring stepper arrow buttons (`‹` / `›`) remain at a constant, fixed distance without shifting, a quick **"Heute"** shortcut button, and fine-tuning date pickers (`Von` / `Bis`). In **Day mode** (`Tag`), pressing the stepper arrow buttons (`‹` / `›`) automatically skips non-working days (days with 0h Sollzeit, such as weekends), jumping directly to the previous/next working day.
- **Database Selection & Empty State Overlays:** Primary database selection is located in the **Einstellungen** tab (`SettingsView`). When no database is selected, `BannerNoDatabase` guides the user to Settings. When a selected timeframe contains zero time entries, `BannerNoEntries` covers the lower main view with a friendly empty-state card ("Keine Arbeitszeiten im ausgewählten Zeitraum") and a **"➕ Tag im Editor öffnen"** button, suppressing modal message popups completely.
- **Dynamic Table Layout:** In the "Listen" view, `Tageszusammenfassung` automatically collapses when summarizing a single day, letting `Projektzusammenfassung` occupy the full width.
- **Stat Cards & In-Place Edit Mode:** Visual summary cards showing total working times for the selected period (`Gesamt`, `Durchschnitt`, `Überstunden`, `Pausen`, `Arbeitsrahmen`). Users can toggle card visibility directly in the main view using the **"⚙ Karten anpassen"** Edit Mode button, featuring interactive card selection with checkmark badges directly on the cards and automatic preference persistence.

### 4. Detailed Drill-downs
- Users can double-click on a specific day or project in the overview to open a detailed mini-overview (`ProjectDetailWindow`). 

### 5. Project Management Dialog
- A dedicated management window (`ProjectManagementWindow`) allowing users to view all projects in the selected folder, edit their TFS IDs, delete projects, and merge duplicate projects (with automatic time-entry re-assignment).

### 6. Modern UI / UX & Dedicated Settings Tab (`SettingsView`)
- Built with WPF, leveraging custom controls like `CustomTitleBar` and `FlexWrapPanel` for a responsive, modern aesthetic.
- **Dynamic Theming System & Expanded Settings View:** Supports 9 theme modes configured via a dropdown selector in the **Einstellungen** tab (`SettingsView`) in the left sidebar: **System** (follows active Windows OS theme automatically), **Light**, **Dark**, **Nord** (Arctic Slate), **Midnight** (OLED Pure Pitch-Black `#000000` with high-contrast borders and glowing silver accents), **Emerald** (Forest Teal), **Sunset** (Terracotta Warm), **Crimson** (Ruby Red), and **Amethyst** (Synthwave Purple). Listens to Windows theme changes in real-time when in System mode. All color resources, hover states, status badges, and styling tokens are defined in dedicated XAML dictionaries (`Themes/Light.xaml`, `Themes/Dark.xaml`, `Themes/Nord.xaml`, `Themes/Midnight.xaml`, `Themes/Emerald.xaml`, `Themes/Sunset.xaml`, `Themes/Crimson.xaml`, `Themes/Amethyst.xaml`) as dynamic resources.
- **Expanded Application Preferences (`SettingsView`):**
  - **Datensicherung & Backups:** Automatic timestamped `.db.bak` backups created in a `Backups` subfolder before database changes/on startup, with a manual **"💾 Backup jetzt erstellen"** button.
  - **Arbeitszeit- & Pausen-Regeln (ArbZG §4 & §3):** Configurable statutory warning indicators (`ArbZgHelper`):
    - **Editor (`TextEditorControl`):** Real-time warning banner and status cues when daily work duration exceeds 6h without 30m breaks, 9h without 45m breaks, or 10h total maximum daily work time.
    - **Tageszusammenfassung (`OverviewsControl`):** Interactive themed `⚠️ ArbZG` status badge with detailed hover tooltips (highlighting missing break minutes or overtime violations) for non-conforming days.
    - **Instant Sync:** Toggling in settings immediately updates all open views and dashboard overviews.
  - **TFS / Issue-Tracker URL Integration:** Customizable workitem base URL pattern (`https://.../_workitems?id={id}`) with a reset button.
  - **UI & Behavior Options:** Startup view selector (*Hauptübersicht* vs. *Heutigen Tag im Editor öffnen*), live preview calculation delay (`PreviewDelay`: 1 ms to 2000 ms), and ISO 8601 Kalenderwochen (KW) display column in month calendars (`ShowCalendarWeeks`).
- **Themed Components:** Hardcoded colors are avoided in both XAML and C# code. Comprehensive implicit WPF control styles are defined in `App.xaml` using `{DynamicResource ...}` tokens:
  - Window title bar buttons and calendar day hovers use dynamic theme keys.
  - Custom statuses (Warning/Error/Success badges) use opacity-blended brush tokens from the active theme.
  - DataGrid controls feature a modern rounded outer container (`CornerRadius="8"`), sleek themed border outline (`BorderBrush`), clip-to-bounds child content, custom column header templates with sorting arrow glyphs, generous cell padding (`10,7`), vertical text centering, and themed hover/selection states across Light and Dark themes.
  - Popups, context menus (`ContextMenu`), tooltips (`ToolTip`), combo box items (`ComboBoxItem`), custom scrollbars (`ScrollBar` featuring a sleek 6px rounded background rail rendered in repeat buttons that stops at thumb edges without bleeding through semi-transparent thumbs), check boxes (`CheckBox`), and radio buttons (`RadioButton`) are implicitly styled for full dark-mode and light-mode compatibility with rounded corners (`CornerRadius="5"`), dynamic theme border tokens, hand cursor, and custom vector checkmarks/bullets.
  - `Calendar`, `CalendarItem`, `CalendarButton`, and navigation buttons (`CalendarNavButtonStyle`) are fully styled for popups (`DatePicker`, `DateSelectionWindow`) with `CalendarStyle` template bindings, transparent arrow button backgrounds, and `VisualStateManager` `ViewStates` for smooth switching between Month, Year, and Decade views. `CalendarDayButton` handles `IsEnabled="False"` explicitly to ensure weekday header letters ("Mo", "Di", etc.) render at 100% full opacity with bright themed text.
  - The calendar heat map stops (`HeatMapLowColor`, etc.) are defined in theme dictionaries (vibrant colorful stops `#EF4444`, `#F59E0B`, `#10B981`, `#3B82F6` in Light Mode; desaturated rich jewel tones `#991B1B`, `#92400E`, `#065F46`, `#1E40AF` in Dark Mode) and dynamically interpolated in code behind via `DayColorConverter`: solid red for <= 5h, linear gradient from red to yellow for 5h to <8h, a break at 8h jumping to green, and linear gradient from green to blue for 8h to 10h+. Inactive days suppress heatmap backgrounds for clean month focus.

### 7. Target Hours & Overtime Tracking (Soll/Ist & Absences)
- **Interactive Equalizer Target Hours View (`TargetHoursView`):** Reworked 7-column horizontal equalizer view where each day of the week (Mon-Sun) is represented by a vertical column containing a manual text input box at the top and a vertical slider bar below (range 0 to 10 hours) with two-way real-time synchronization. Features custom open-hand (`grab.cur`) and closed-hand (`grabbing.cur`) cursors when hovering over and dragging the slider bars. Automatically switches between long day names (*Montag*, etc.) and short names (*Mo*, etc.) when the view width shrinks (< 850px).
- **Absence Recognition & Overtime Rules:** Standard absence keywords (`"urlaub"`, `"krankheit"`, `"feiertag"`, `"berufsschule"`, `"sonstiges"`) credit target hours so planned time off is neutral (`0h` overtime delta), reducing the net required target working time (`TotalTargetDuration = RawTarget - AbsenceCredit`). Overtime reduction absences (`"freizeitausgleich"`, `"zeitausgleich"`) preserve target hours without absence credit, deducting the day's target hours (`-8h`) from the overtime balance.
- **Overtime Balance (Saldo):** Dynamic overtime delta calculation for any selected period (`(Ist + Abwesenheit) - Soll`), including initial overtime balance carryover (`InitialOvertimeHours`).

### 8. Multi-Day Absence & Range Booking Tool
- **Dedicated Range Selector (`AbsenceBookingWindow` & `AbsenceView`):** A visual view/dialog (accessible via the `Abwesenheiten` sidebar tab or `Ctrl+M`) to quickly book or remove vacation, school, sickness, time-off in lieu, custom, or removal (`Entfernen`) options across multiple days.
- **Interactive Preset & Custom Options:** Features quick date range presets ("Diese Woche", "Nächste Woche", "Nächste 2 Wochen", "Diesen Monat"), weekend skipping toggle, category action palette powered by animated sliding pill indicator (`SlidingIndicator`), target hours selection powered by a sleek left-side vertical 18px CheckBox-width pill track with a circular dot indicator (`HoursSlidingIndicator` maintaining a uniform 3px margin on top, bottom, left, and right while gliding to point to the active option), and choice between target hours per weekday vs fixed daily hours.
- **Live Breakdown Preview & Responsive Scrolling:** Interactive real-time preview table showing calculated work days, weekend skips, total credited hours, and day-by-day status with a legend featuring a dynamic linear gradient (Red -> Yellow -> Green -> Blue) for "Arbeit" to represent the full heatmap spectrum. In horizontal wide mode (>= 800px), the calendar sits fixed on the left while the right summary panel scrolls independently; in vertical narrow mode (< 800px), it dynamically switches to a unified single-column vertical page scroll with `PreviewMouseWheel` event forwarding on bottom containers to prevent mouse wheel deadzones.

### 9. Visual Analytics
- **Project Distribution Diagram:** Visual stacked bar chart and legend displaying percentage share and hours spent per project with vibrant, theme-harmonized color palettes. Absence projects (*Urlaub*, *Krankheit*, *Berufsschule*, *Feiertag*, *Freizeitausgleich*, etc.) are filtered out from project distribution visual analytics so only actual work projects are charted.
- **Daily Hours vs. Target Histogram:** Interactive timeline histogram (`AnalyticsControl`) displaying daily logged work hours alongside target hour benchmark lines. Color-codes bars by work (`PrimaryBrush`) and specific absence types (*Urlaub*, *Berufsschule*, *Krankheit*, *Freizeitausgleich*, *Feiertag*) with a dynamic legend that filters to only display categories present in the viewed period. Filtered to only plot days where target hours > 0.

### 10. Outlook-Style Navigation & Single-Window Tabbed Workspace
- **Left Navigation Bar (Sidebar):** An Outlook-style navigation panel on the left of `MainWindow` providing quick access to primary system views, with active view selection highlighting for system view buttons (*Hauptübersicht*, *Abwesenheiten*, *Projekte*, *Soll-Zeiten*, and *Einstellungen* anchored at the bottom) as well as open editor tabs:
  - **Hauptübersicht:** Dashboard with stat cards, timeframe filters, overviews list, visual analytics, and log panel.
  - **Abwesenheiten:** Dedicated integrated absence & calendar view.
  - **Projekte:** Dedicated integrated project management view.
  - **Soll-Zeiten:** Dedicated integrated target hours & overtime configuration view.
  - **Einstellungen:** Dedicated settings view anchored at the bottom of the left sidebar for theme switching and application options.
- **Responsive Collapsing:** Automatically shrinks the sidebar to compact mode when the window width is narrow (< 850px). In collapsed mode, section titles are hidden and open editor tabs display stacked day/month numbers (e.g. `07` over `08` for August 7th).
- **Dynamic Editor Tabs & Sidebar Day Picker:** Opening daily time entry editors (via double-clicking day rows, clicking calendar days, or the "+ Tag öffnen..." DatePicker button located right under the last open editor tab in the sidebar) creates dynamic tabs under a small separator in the left sidebar. Clicking the "+ Tag öffnen..." button opens a popout heatmap DatePicker styled identically to system DatePickers. Today's editor tab (`DateTime.Today`) is automatically pre-populated in the sidebar upon application launch while keeping **Hauptübersicht** as the active startup view.
- **Tabbed Lifecycle & Dirty Check:** Users can switch seamlessly between open editor tabs or system views without opening separate windows. Closing an editor tab (`×`) performs unsaved change prompts before removal. (Note: The legacy top menu bar has been completely removed in favor of the integrated sidebar tabs, settings cards, and in-place controls).

## 🏗️ Architecture
- **Framework:** .NET C# WPF (Windows Presentation Foundation)
- **Pattern:** MVVM (Model-View-ViewModel)
- **Key Components:**
  - `DatabaseService`: Handles SQLite connections, schema migrations (v0 -> v1 -> v2 -> v3), target hours configuration, period aggregations (`CalculatePeriodSummary`), and multi-day absence booking transactions (`SaveAbsenceRange`).
  - `MainWindow`: The main single-window shell with the Outlook-style left sidebar, system view switching (Hauptübersicht & Abwesenheiten), dynamic editor tab collection management, and keyboard shortcuts (`Ctrl+N`, `Ctrl+O`, `Ctrl+M`).
  - `TextEditorControl`: `UserControl` hosting the visual timeline editor, autocomplete project selector, and live preview for daily time entries.
  - `TextEditorWindow`: Fallback standalone window hosting `TextEditorControl`.
  - `AbsenceView`: `UserControl` hosting the full absence booking experience, interactive calendar, primary vertical scrollbar, and responsive layout transformation (switching to vertical stacked mode < 800px).
  - `AbsenceBookingWindow`: Fallback standalone modal dialog hosting `AbsenceView`.
  - `CustomMonthCalendar`: Fully responsive custom WPF month calendar control stretching 100% width and height, with day badges for absences (Urlaub, Berufsschule, etc.), work heatmaps, and mouse range selection.
  - `AnalyticsControl`: Custom WPF control for rendering visual charts (project distribution and daily hours histogram vs target line).
  - `TargetHoursSettingsWindow`: Dialog for editing target working hours per day of week and initial overtime carryover.
  - `ProjectDetailWindow`: The pop-up window for deep-dives into specific days or projects.
  - `ProjectManagementWindow`: The pop-up dialog to view, edit, add, delete, and merge projects.
  - `OverviewsControl` & `StatCard`: UI components for displaying statistics.
  - **Shared DatePicker Heatmap Styling**: All DatePickers in the application utilize the shared `CustomDatePickerStyle` style resource defined in `App.xaml`. Database loading and parsing are handled via `DatabaseService.LoadMonthDurations` to prevent duplicate code in code-behind files.

