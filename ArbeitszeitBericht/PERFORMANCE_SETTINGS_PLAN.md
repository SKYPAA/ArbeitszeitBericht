# Implementation Plan: Performance Settings

## Goal

Add a "Performance" section to the Settings tab that lets a user on a weaker device turn off
expensive visual effects app-wide, at runtime, without a restart. This is a plan for the next
agent to execute — it is deliberately specific about file paths, existing patterns to reuse,
and the exact mechanism, based on a read of the current codebase (as of commit `b791f89`,
branch `wpf-rework`).

## Background: what "expensive" actually means here

This session already did real performance work on the day-editor timeline (commits `44546b1`
through `b791f89`) and profiled it. The finding that should steer this whole feature: a VS
Performance Profiler trace of a live window drag-resize showed ~98% Kernel time with the hot
path running through WPF's own layout pump (`PresentationFramework`/`WndProc`), not in any
single expensive control. In other words, on this app the cost of a visual effect is not "one
shadow is slow" — it's "N rows × M effects/animations, each re-evaluated on every layout pass,
and a resize fires many layout passes per second." That means a performance mode is valuable
in proportion to how many per-row/per-item elements it touches, not just whether an effect
looks fancy. Keep that lens when deciding what's in-scope beyond the user's explicit list.

## What to expose as toggles

Design these as independent boolean settings (a user might want shadows off but keep
animations, or vice versa), grouped under one "Performance" card in Settings. Each maps to a
concrete, already-identified place in the codebase:

1. **Shadows** (`EnablePerformanceMode` baseline ask from the user). Two shared resource keys
   drive nearly everything: `InputShadowEffect` and `GroupBoxShadowEffect`, each defined once
   per theme file (`Themes/*.xaml` — 8 files, one definition each, not centralized) and
   referenced ~8 and ~6 times respectively across `App.xaml` and `Views/*.xaml` via
   `Effect="{DynamicResource InputShadowEffect}"` / `GroupBoxShadowEffect`. There's also a
   `WarningShadowEffect` (1 reference) and the day-editor timeline's per-row node shadow,
   which is NOT a shared resource — it's an inline `DropShadowEffect` defined directly inside
   `Views/TextEditorControl.xaml`'s `Ellipse.Style` (with 3 `DataTrigger` variants for
   pause/Feierabend/project colors — see the "Circular Timeline Node" section, roughly lines
   320-365). A performance-mode toggle for shadows needs to null out all of these, including
   the timeline node's inline ones (see Mechanism section below for how to do this without
   editing every file).

2. **Timeline gradient segments**. The track-line `MultiBinding`/`TimelineSegmentConverter`
   (`Converters/TimelineSegmentConverter.cs`) rebuilds a `LinearGradientBrush` per row per
   layout pass, and its `MultiBinding` includes a binding to the *entire* `ItemsControl.Items`
   collection (so it's on the more expensive end of per-row bindings). A performance mode
   could swap these two `Border.Background` bindings (in `Views/TextEditorControl.xaml`,
   "Track Segment - TOP half" / "BOTTOM half") for a flat `SolidColorBrush` bound to
   `BorderColor` — this exact swap was already prototyped as a temporary test in this session
   (then reverted) and is known to compile cleanly. It removes the gradient-per-project visual
   but is meaningfully cheaper.

3. **UI animations**. `Storyboard`/`DoubleAnimation`/`ThicknessAnimation` usage exists in
   `App.xaml` (calendar view-transition storyboards), `Views/MainWindow.xaml` (sidebar
   collapse/expand width animations, tab-switch sliding indicator), `Views/CustomTitleBar.xaml`
   (a `RepeatBehavior="Forever"` pulsing storyboard — worth flagging specially, since a
   *forever-repeating* animation costs CPU continuously, not just during a state change, which
   makes it a good performance-mode target even though it's not per-row), and
   `Views/AnalyticsControl.xaml` (legend hover scale animation) and
   `Views/ProjectManagementView.xaml`. A pragmatic first pass: gate the CustomTitleBar's
   forever-repeating pulse (continuous cost, easy win) and the sidebar/tab slide animations
   (triggered often, on every nav interaction) behind the setting; the calendar and analytics
   hover animations are lower priority (infrequent, short `Duration="0"` in some cases) but
   can be included if time allows — don't feel obligated to convert every single
   `Storyboard` in one pass.

4. **BitmapCache / RenderingBias** — these are already performance-positive (added this
   session) and should stay on regardless of the setting; they're not something to toggle off.

5. **Ideas beyond the user's explicit list, worth considering**:
   - **Duration badge / warning badge borders**: both already have `CacheMode="BitmapCache"`
     from prior work, so their marginal cost with the shadow *off* is small — but disabling
     their `Effect` is still a one-line win once shadows are gated generically (see Mechanism).
   - **Window transparency / rounded corners**: `Views/MainWindow.xaml` uses
     `AllowsTransparency="True"` with `WindowStyle="None"` and a `WM_GETMINMAXINFO`/corner-
     radius Win32 hook (`UpdateWindowCornerRadius`, `App.xaml.cs`/`MainWindow.xaml.cs`).
     `AllowsTransparency` is known to force software (non-hardware-accelerated) rendering for
     the whole window in WPF, which is a much bigger lever than any single shadow — but
     turning it off would mean an actual native window chrome swap, a substantially bigger and
     riskier change than a resource toggle. Recommend calling this out to the user as a
     possible *future* option rather than implementing it now, to avoid scope creep that risks
     the whole feature.
   - **Timeline virtualization mode**: already implemented (`VirtualizingPanel.
     VirtualizationMode="Recycling"`, `Views/TextEditorControl.xaml`). Nothing to add here,
     but worth confirming it stays on regardless of the performance setting (it's a pure
     win with no visual tradeoff, unlike the others).
   - **Toast notification animations**: `Views/ToastNotificationControl.xaml` was touched in
     prior work (`RenderingBias` swap) and may have its own enter/exit animation — worth a
     quick check; toasts fire often enough during normal use (save confirmations etc.) that
     their animation cost is a reasonable inclusion if one exists.

Do not silently expand scope beyond a reasonable reading of "extra effects that can be turned
off for weaker devices" — stick to visual/animation cost, not functional behavior (e.g. don't
touch virtualization, don't touch DB/IO behavior).

## Mechanism: how to make shadows/effects actually toggle live, without editing 8 theme files

This is the key design decision and the reason to read `App.xaml.cs`'s `ApplyTheme()` method
first (`App.xaml.cs`, ~line 96-152) before writing any XAML. Theme switching in this app works
by clearing and re-adding one `ResourceDictionary` into `Application.Current.Resources.
MergedDictionaries` — `DynamicResource` lookups re-resolve live against whatever's currently
merged in, app-wide, no restart needed. This is exactly the mechanism to reuse for performance
mode, rather than inventing a second one:

1. Create a new resource dictionary, e.g. `Themes/PerformanceOverrides.xaml`, containing
   *redefinitions* of `InputShadowEffect`, `GroupBoxShadowEffect`, and `WarningShadowEffect` as
   either `{x:Null}` or extremely cheap stand-ins (prefer `{x:Null}`/omitting the effect
   entirely — a zero-blur `DropShadowEffect` is not equivalent to no effect at all and may
   still cost more than no `Effect` object). Since shadows are their own independent setting
   (`EnableShadows`), this dictionary is ALL of and ONLY the shadow keys — do not fold the
   `PerformanceAnimationDuration` resource (step 5 below) into the same file if that makes it
   harder to merge/unmerge them independently; either split into two small dictionaries
   (`Themes/PerformanceOverrides.Shadows.xaml`, `Themes/PerformanceOverrides.Animations.xaml`)
   or keep one file but merge/unmerge individual resources rather than the whole dictionary —
   whichever is simpler given how `ApplyTheme()` ends up structured, as long as toggling
   shadows off does NOT also affect animation duration and vice versa.
2. In `App.xaml.cs`, after the existing `app.Resources.MergedDictionaries.Add(dict)` call in
   `ApplyTheme()`, conditionally add each override dictionary/resource independently based on
   its OWN setting (`EnableShadows` for the shadow overrides, `EnableUiAnimations` for the
   animation-duration override — see step 5), so they compose with whichever theme is active
   and with each other. Because `MergedDictionaries` resolves later entries first, an entry
   added after the theme dictionary correctly overrides that theme's resource without needing
   to touch any of the 8 `Themes/*.xaml` files individually.
3. Add methods mirroring `SetThemeMode` for each independent setting — `SetShadowsEnabled(bool)`,
   `SetTimelineGradientEnabled(bool)`, `SetUiAnimationsEnabled(bool)` — each persisting its own
   setting (see Settings persistence below) and re-merging resources immediately, same
   "no restart" behavior the theme picker already provides, which the user should get for free
   here without asking for it, since it's the existing UX bar in this app.
4. For things that are NOT a shared theme resource — the timeline node's inline
   per-`DataTrigger` shadow, and the track-segment gradient `MultiBinding` — a
   `ResourceDictionary` override can't reach them, since they're not looked up via
   `DynamicResource` at all (the node's shadow is a literal `<DropShadowEffect>` inline in a
   `Setter.Value`, and the gradient is a `MultiBinding`, not a resource). These two are gated
   by two SEPARATE settings (`EnableShadows` for the node, `EnableTimelineGradient` for the
   segments), so give `TextEditorControl` two independent `DependencyProperty`s —
   `ShowNodeShadow` (read from `App.ShadowsEnabled`) and `ShowTimelineGradient` (read from
   `App.TimelineGradientEnabled`) — set from its constructor/`Loaded`. Add a `DataTrigger` on
   the node's `Ellipse.Style` reacting to `ShowNodeShadow` (alongside the existing
   pause/Feierabend/project triggers): `<DataTrigger Binding="{Binding ShowNodeShadow,
   RelativeSource={RelativeSource AncestorType=UserControl}}" Value="False"><Setter
   Property="Effect" Value="{x:Null}"/></DataTrigger>`, and a separate `DataTrigger` on the
   track-segment `Border`s reacting to `ShowTimelineGradient` that swaps `Border.Background`
   to a flat `SolidColorBrush` when `False` (this is exactly the swap already prototyped and
   reverted this session — see git history around commit `44546b1`'s predecessor test, or the
   reflog, for a working example of the flat-brush XAML shape). Keeping these as two separate
   properties (not one shared flag) is what makes "shadows off, gradient on" and "gradient
   off, shadows on" both work correctly, per the independent-settings decision above.
5. Re-check the animation Storyboards individually — all gated by `EnableUiAnimations`
   specifically (independent of the shadow/gradient settings). For XAML-declared
   `EventTrigger`/`BeginStoryboard` pairs, the practical fix is to expose the relevant
   `Duration` as a `{DynamicResource}` (e.g. `PerformanceAnimationDuration`, normally
   something like `0:0:0.2` and swapped to `0:0:0` by the same override-dictionary mechanism
   from step 1-2 when `EnableUiAnimations` is off, since `Duration` values CAN be looked up
   via `DynamicResource` inside a `Storyboard`). This reuses the same mechanism as the shadow
   toggle rather than adding a third pattern, so prefer it over hand-rolling per-storyboard C#
   checks wherever the storyboard's `Duration` is already a static XAML value that can become
   a resource reference instead. For `CustomTitleBar`'s forever-repeating pulse specifically,
   the cleanest fix is to just not start it at all when the setting is off — check
   `App.UiAnimationsEnabled` at the point that pulse is triggered (likely a `Loaded`/
   state-change handler in `Views/CustomTitleBar.xaml.cs`) and skip `BeginStoryboard`/set the
   opacity/scale to its resting value directly instead.

This mechanism means most of the shadow/effect work is one new XAML file plus a few lines in
`App.xaml.cs`, not 8 file edits — consistent with how theming already works in this codebase,
which keeps risk low and reuses a pattern already proven correct.

## Settings persistence

**Decided: independent settings, not one master toggle.** Each effect category below gets its
own boolean, so the user can (for example) keep shadows but turn off animations, or vice
versa. Follow the existing pattern exactly — see `Properties/Settings.settings` (adds a
`<Setting>` entry, which regenerates `Properties/Settings.Designer.cs` via the VS
designer/msbuild target) and `App.xaml.cs`'s `ThemeMode` handling (load-on-startup +
`SetThemeMode`-style setter that persists then re-applies). Concretely:

1. Add these `<Setting Name="..." Type="System.Boolean" Scope="User">` entries to
   `Properties/Settings.settings`, default `True` for all (effects on by default, matching
   current behavior for existing users on upgrade):
   - `EnableShadows` — gates `InputShadowEffect`/`GroupBoxShadowEffect`/`WarningShadowEffect`
     plus the timeline node's inline shadow (item 1 in "What to expose as toggles").
   - `EnableTimelineGradient` — gates the track-segment `MultiBinding`/`TimelineSegmentConverter`
     gradient, falling back to a flat `SolidColorBrush` when off (item 2).
   - `EnableUiAnimations` — gates the Storyboards: `CustomTitleBar`'s forever-repeating pulse,
     the sidebar/tab slide animations, and (if included) the calendar/analytics ones (item 3).
   Each is independent, so all three code paths (Mechanism section) must check their OWN
   setting, not a shared flag — don't collapse these into a single `App.ReducedEffects` bool.
2. In `App.xaml.cs`, load all three settings alongside `ThemeMode` in `OnStartup` (same block,
   right after `savedTheme` is read) and apply them via `ApplyTheme()`/
   `ApplyEffectiveResources()` before the window is shown, exactly like theme mode already
   does.
3. Expose three independent static getters (e.g. `App.ShadowsEnabled`, `App.
   TimelineGradientEnabled`, `App.UiAnimationsEnabled`) so any view (like `TextEditorControl`
   or `CustomTitleBar`) can read the current value it cares about without a service lookup —
   matches how `App.IsDarkMode` / `App.CurrentThemeMode` are already exposed as static
   properties. Each setter (`SetShadowsEnabled`, `SetTimelineGradientEnabled`,
   `SetUiAnimationsEnabled`) persists its own setting and re-applies only what it controls —
   there's no need to re-run all three when only one changed, though calling the shared
   `ApplyTheme()`/resource re-merge is harmless and simplest if that's how the override
   dictionary ends up structured.

## Settings UI

Add a new section to `Views/SettingsView.xaml`, following its existing card-based layout
(`Style="{StaticResource CardBorderShadowStyle}"` sections, per-section headers with an icon
+ title/subtitle `StackPanel`, matching what's already used for the theme picker section and
the "Keine Arbeitszeiten..." empty-state pattern used elsewhere in this app). Show THREE
separate toggles in this section (one per independent setting), each with its own short label
and, ideally, a one-line description of what it affects — resist the urge to collapse them
back into one checkbox for visual tidiness, since independent control was the explicit design
decision here. Use a `ToggleButton`/`CheckBox` styled consistently with other boolean settings
already in this view (check how `IsLogVisible`, `AutoBackup`, `EnableBreakWarnings`,
`ShowCalendarWeeks` etc. are currently exposed as UI controls in `SettingsView.xaml` and copy
that control style exactly, rather than introducing a new toggle visual language). Wire each
toggle's `Checked`/`Unchecked` (or equivalent) in `Views/SettingsView.xaml.cs` to its own
`App.SetShadowsEnabled(...)` / `App.SetTimelineGradientEnabled(...)` /
`App.SetUiAnimationsEnabled(...)` call, mirroring how the theme picker's selection handler
calls `App.SetThemeMode(...)` (check `Views/SettingsView.xaml.cs` for that exact call site and
copy its shape).

Suggested copy (German, matching the rest of the app's language):
- Section title: "Leistung" (or "Performance", check which term the rest of Settings already
  favors — scan `SettingsView.xaml` for precedent before picking one).
- Toggle 1 — `EnableShadows`: label "Schatteneffekte", subtitle e.g. "Schatten an Buttons,
  Eingabefeldern und dem Zeitstrahl-Knoten."
- Toggle 2 — `EnableTimelineGradient`: label "Farbverlauf im Zeitstrahl", subtitle e.g.
  "Weicher Farbübergang der Zeitstrahl-Linie zwischen Einträgen."
- Toggle 3 — `EnableUiAnimations`: label "Animationen", subtitle e.g. "Übergänge und
  Bewegungseffekte, z. B. beim Wechseln von Tabs oder Ein-/Ausklappen der Seitenleiste."
Adjust wording once the final toggle set/wording is reviewed with the user, but keep the
three-toggle structure.

## Suggested implementation order for the next agent

Toggle granularity is decided (independent settings — see above); no need to check with the
user on that point before starting.

1. Add the three settings (`EnableShadows`, `EnableTimelineGradient`, `EnableUiAnimations`) to
   `Properties/Settings.settings` + confirm `Settings.Designer.cs` regenerates (or hand-edit it
   consistently with the existing generated pattern if the build step that regenerates it
   isn't available in this environment).
2. Create the shadow-override resource(s) (e.g. `Themes/PerformanceOverrides.xaml`) gated by
   `EnableShadows` only.
3. Extend `App.xaml.cs`: load all three settings on startup, add
   `SetShadowsEnabled`/`SetTimelineGradientEnabled`/`SetUiAnimationsEnabled`, and merge each
   override independently inside `ApplyTheme()` based on its own setting.
4. Add the `ShowNodeShadow` (gated by `EnableShadows`) and `ShowTimelineGradient` (gated by
   `EnableTimelineGradient`) `DependencyProperty`s + `DataTrigger`s to
   `Views/TextEditorControl.xaml` — these are independent of each other, both independent of
   the resource-dictionary shadow override in step 2/3.
5. Handle `CustomTitleBar`'s forever-repeating pulse and the sidebar/tab slide animations,
   gated by `EnableUiAnimations` only, using the `DynamicResource`-duration approach from the
   Mechanism section where the storyboard's `Duration` is static XAML, or a code-behind skip
   where it's triggered from C#.
6. Build the three-toggle Settings UI section in `Views/SettingsView.xaml` + wire each one up
   independently in `Views/SettingsView.xaml.cs`.
7. Manually verify, testing each toggle INDEPENDENTLY (not just all-on/all-off): shadows off
   + gradient on, gradient off + shadows on, animations off + both others on, etc. — the
   whole point of this design is that these combinations work correctly, so test the
   combinations, not just the two extremes. Also confirm: toggling back on restores each
   effect live (no restart), each setting survives an app restart (persisted correctly), and
   none of the three fights with theme switching (turn one off, switch themes, confirm it's
   still off in the new theme — this is the main risk of the MergedDictionaries-ordering
   approach, since re-running `ApplyTheme()` must re-add each active override AFTER the theme
   dictionary every time, not just on first load).

## Key risk to flag explicitly to the user before merging

Given this session's track record on this exact area (three earlier "fixes" that didn't
address the real bottleneck, found only via profiling), the next agent should say plainly,
after implementing, that the FPS/smoothness benefit of each toggle was reasoned from the
architecture (per-row/continuous-cost elements) but not re-profiled — and offer to profile the
before/after with the Visual Studio Performance Profiler the same way this session did,
rather than asserting it's fixed on inspection alone.
