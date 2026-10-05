# Liquid Glass – Implementation Plan

Branch: `Liquid-Glass-Try` · Base version: `1.8.1.2` · Target version: `1.9.0.0`

## Decisions (agreed 2026-10-02)

| Topic | Decision |
|---|---|
| Backdrop | **Real desktop show-through** using the Windows 11 DWM system backdrop (Acrylic, optionally Mica). No app-drawn ambient background. |
| Themes | **Separate material toggle** `Solid` / `Liquid Glass`, combinable with all 9 themes. |
| Layout | **Floating islands** (sidebar, view headers, footer bars, log panel as rounded panels with gaps). Available in **both** materials as its own toggle. |
| Fidelity | Full liquid effects, **gated by a new "Glas-Effekte" performance slider** (Aus / Reduziert / Voll). |
| Versioning | One bump to `1.9.0.0` for the whole branch; no further bumps per phase. |

---

## 1. Core idea and consequences

Windows 11 can render a blurred, tinted copy of what's behind a window (desktop + other windows) directly in the compositor (DWM). We ask DWM for that backdrop and make the WPF content above it partly transparent. The glass panels inside the app are then translucent tints over the real, blurred desktop.

### 1.1 Required window change (affects both materials)

The DWM backdrop **does not work with `AllowsTransparency="True"`** (WPF then creates a layered window, which DWM backdrops ignore). `AllowsTransparency` cannot be switched at runtime after the window is created, so **`MainWindow` and the dialog windows move to `AllowsTransparency="False"` in both materials**. In Solid mode the backdrop is simply switched off and the background is opaque.

Consequences, mostly good:

| Today | After |
|---|---|
| Hand-drawn rounded corners (`CornerRadius` on `RootBorder`, title bar, sidebar, log panel) | **Native Windows 11 rounded corners** via `DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND` |
| `IsChromeFlattened` DP, `WM_WINDOWPOSCHANGED`/`WM_DPICHANGED` hook, `IsWindowSnappedToEdge()`, all flatten `DataTrigger`s (18 occurrences in `MainWindow.xaml(.cs)`, `CustomTitleBar.xaml`) | **Removed.** Windows itself squares the corners when maximized or snapped. |
| No native window shadow/border | Native DWM shadow and 1 px border, native snap animations |
| Layered window: WPF copies every frame back to the CPU | Normal hardware-composited window: **faster rendering**, which pays for the glass effects |
| `WM_GETMINMAXINFO` work-area + min-track-size fix | **Kept for now**, re-verified in the spike (§3). If the new window style makes it unnecessary, it is removed; if kept, both halves stay (AGENTS.md rule). |

Small visual change in Solid mode: native corners are Windows' 8 px radius instead of today's 12 px.

### 1.2 What is and isn't possible inside the app

- **Cards and islands over the desktop:** a translucent tint over the DWM backdrop. DWM already blurs it, so these panels need no WPF blur at all and are almost free.
- **Floating headers/footers over scrolling app content:** the DWM backdrop is behind the whole window, not behind the content. Blurring *app content* under a floating header still needs WPF (`VisualBrush` + `BlurEffect`, §6).
- **Refraction/lensing shader:** WPF shaders can only distort pixels that WPF renders. **The desktop backdrop itself cannot be refracted**, since DWM composites it after WPF. The shader therefore applies where glass sits over app content: floating headers/footers over scrolling content, the sliding selection pills over their labels, and slider thumbs. Edge highlights over the desktop are done with gradient strokes instead, which look nearly identical.
- **Popups** (context menus, combo dropdowns, tooltips, calendar popups) are separate `Popup` windows with `AllowsTransparency`, so they get no DWM backdrop. They use a strong, nearly opaque glass tint.

### 1.3 Windows behavior to be aware of

- **Inactive window:** Windows may replace the Acrylic backdrop with a flat fallback color when the window loses focus (same as File Explorer/Settings). This is OS behavior. The spike (§3) checks the exact behavior per backdrop type.
- **Battery saver and "Transparenzeffekte" off** (Settings → Personalization → Colors): Windows disables the backdrop. The app then automatically uses opaque tints so it never looks broken.
- **Windows 10** (no `DWMWA_SYSTEMBACKDROP_TYPE`, needs Windows 11 22H2+): Liquid Glass falls back to Solid colors; corners are square.

---

## 2. Architecture overview

```
App.ApplyTheme()
 ├─ Themes/<Theme>.xaml                   unchanged base colors
 ├─ Themes/Glass/GlassStyles.xaml         always (GlassPanel template, shared glass styles)
 ├─ Themes/Layout/<Classic|Floating>.xaml layout geometry (radii, gaps, insets)
 └─ GlassResourceBuilder.Build()          glass tokens: translucent in Glass, solid in Solid

WindowBackdropService.Apply(window, material, theme)
 ├─ DWMWA_SYSTEMBACKDROP_TYPE   (38) = Acrylic (TransientWindow) | Mica (MainWindow) | None
 ├─ DWMWA_USE_IMMERSIVE_DARK_MODE (20) = App.IsDarkMode (dark/light backdrop tint)
 ├─ DWMWA_WINDOW_CORNER_PREFERENCE (33) = Round
 ├─ DwmExtendFrameIntoClientArea(-1)  (WindowChrome GlassFrameThickness="-1")
 └─ HwndSource.CompositionTarget.BackgroundColor = Transparent (Glass) | opaque (Solid)

MainWindow
 └─ Grid (Background = Transparent in Glass / WindowBackgroundBrush in Solid)
     ├─ BackdropHost   all view content (live-blur source for floating overlays)
     └─ ChromeLayer    title bar, sidebar island, toast
```

### New / changed files

| File | Purpose |
|---|---|
| `Services/WindowBackdropService.cs` | DWM P/Invokes, applies material per window, reacts to theme/material/transparency changes, OS capability detection |
| `App.xaml.cs` | `AppMaterialMode` and `AppLayoutMode` enums, `SetMaterialMode()`, `SetLayoutMode()`, `SetBackdropKind()`, `SetGlassLevel()`, merge logic in `ApplyTheme()` |
| `Properties/Settings.settings` | `MaterialMode` (`"Solid"`), `LayoutMode` (`"Classic"`), `BackdropKind` (`"Acrylic"`), `GlassLevel` (`2`), `GlassTintOpacity` (`0.55`) |
| `Helpers/GlassResourceBuilder.cs` | Derives all glass tokens from the active theme's base colors, so every theme (incl. future ones) works automatically |
| `Themes/Glass/GlassStyles.xaml` | `GlassPanel` template + glass-aware shared styles |
| `Themes/Layout/Classic.xaml`, `Floating.xaml` | Geometry resources (§5) |
| `Views/Controls/GlassPanel.cs` | Glass surface primitive (§6) |
| `Effects/LiquidGlass.fx` / `.ps` / `LiquidGlassEffect.cs` | Refraction + specular shader (§8) |
| `tools/CompileShaders.ps1` | Compiles `.fx` → `.ps` via the system's `d3dcompiler_47.dll` (no `fxc.exe` installed) |
| `Helpers/PerformanceStages.cs` / `PerformanceState.cs` | `Glass` stage list + derived bools |
| `Views/SettingsView.xaml(.cs)` | Material, layout, backdrop and intensity settings; "Glas-Effekte" slider |
| `MainWindow.xaml(.cs)`, `CustomTitleBar.xaml`, dialogs, all views, `App.xaml` | Migration (§4–§10) |
| `AGENTS.md` | Replace the custom-chrome / `IsChromeFlattened` documentation with the new backdrop/material/layout docs |

**Pitfall:** `ApplyTheme()` calls `MergedDictionaries.Clear()` before adding the theme. Every permanently needed dictionary (`GlassStyles.xaml`, layout geometry) must be re-added there after the clear. Merge order: theme → GlassStyles → layout → builder output (later entries win).

---

## 3. Phase 1 spike: window backdrop proof of concept (do first, highest risk)

Before restyling anything, prove that WPF + DWM backdrop works cleanly on this machine (Windows 11 build 26300, dark mode, transparency effects on):

1. `MainWindow`: `AllowsTransparency="False"`, `Background="Transparent"`, `WindowChrome GlassFrameThickness="-1" CaptionHeight="32" UseAeroCaptionButtons="False"`. Try `WindowStyle="None"` first; if Windows doesn't round the corners or draw the shadow, switch to `WindowStyle="SingleBorderWindow"` (WindowChrome still hides the native title bar).
2. `WindowBackdropService.Apply()` in `SourceInitialized`.
3. Check:
   - [ ] Desktop/other windows blurred behind the window (Acrylic), wallpaper-only tint (Mica)
   - [ ] Behavior when the window is inactive (does Acrylic fall back to a flat color?)
   - [ ] Resize: black or white flashes at the newly exposed edges? (Known WPF issue; mitigations: `WM_ERASEBKGND` handling, matching `CompositionTarget.BackgroundColor`.)
   - [ ] Maximize: content not overflowing past screen edges / under the taskbar; decide whether the `WM_GETMINMAXINFO` hook stays
   - [ ] Min size still enforced; Snap Layouts flyout appears on hovering the maximize button (requires `WM_NCHITTEST` returning `HTMAXBUTTON` for our custom button; nice to have)
   - [ ] Native corners square when maximized/snapped
   - [ ] Text rendering on transparent areas (WPF uses grayscale instead of ClearType antialiasing on non-opaque backgrounds; check readability)
   - [ ] Runtime switching Solid ↔ Glass ↔ Mica without recreating the window

### Spike results (2026-10-02, Windows 11 build 26300, dark mode, transparency effects on)

| Check | Result |
|---|---|
| Acrylic blurs desktop + windows behind | **Pass.** Wallpaper and VS Code content show through blurred. |
| Mica | **Pass** (switchable live). Much subtler than Acrylic with the current high-alpha tints. |
| Inactive window | Acrylic falls back to a flat grey fill (OS behavior, as predicted). Looks acceptable; revisit tint in Phase 2. |
| Resize flashes | **No black/white flash.** Only a short grey strip at the newly exposed edge before WPF repaints. Solid mode uses an opaque `CompositionTarget.BackgroundColor`. |
| Maximize | **Pass.** Fills exactly the work area (1920x1152 on a 1920x1200 monitor), native square corners, no overflow. `WM_GETMINMAXINFO` hook **kept** (still needed with `WindowStyle="None"`). |
| Min size | **Pass.** 600x550 enforced. |
| Native corners/shadow | **Pass** on `MainWindow` and dialogs (checked `PerformanceInfoDialog`). |
| Text on translucent surfaces | Readable (grayscale antialiasing); no issue seen. |
| Runtime switching Solid <-> Glass <-> Mica | **Pass**, no window recreation, driven through the real Settings UI. |
| Snap Layouts flyout on the maximize button | Not implemented (needs `WM_NCHITTEST` -> `HTMAXBUTTON`). Not a regression: it was not available before either. Nice-to-have for a later phase. |
| Settings migration with the 1.9.0.0 `AssemblyVersion` | **Pass.** Database path and theme carried over via `Upgrade()`. |

**Decision: continue with Acrylic as the default.**

**Phase 1 status: done** (backdrop service, `AllowsTransparency` removed from all 7 top-level windows, corner/flatten system removed, popup token, Material + Backdrop settings, version `1.9.0.0`). Not yet done from the Phase 1 list: nothing outstanding.

**Exit criterion:** clean result on all points. If resize flashes or inactive fallback are unacceptable, decide together whether to continue, use Mica only, or fall back to in-app glass. The rest of the plan does not depend on which backdrop type wins.

---

## 4. Material system & tokens

### 4.1 Strategy

1. **Broad override:** in Glass mode the builder redefines existing keys as translucent brushes. The 54 `ControlBackgroundBrush` and 39 `WindowBackgroundBrush` usages turn glassy immediately:
   - `WindowBackgroundBrush` → `Transparent`-ish base tint (the desktop shows through between islands)
   - `ControlBackgroundBrush` → island/card tint at `GlassTintOpacity`
   - `BorderBrush` → hairline white/black at 10–18 % alpha
   - hover, menu, input and group-box brushes accordingly
2. **New explicit tokens**, defined in **both** materials (Solid maps them to today's solid brushes):

| Key | Glass | Solid |
|---|---|---|
| `GlassSurfaceBrush` | standard island/card tint | `ControlBackgroundBrush` |
| `GlassSurfaceStrongBrush` | near-opaque tint for overlays covering content (banners, loading overlay, popups) | `ControlBackgroundBrush` |
| `GlassSurfaceSubtleBrush` | light tint for cards nested inside islands | `WindowBackgroundBrush` |
| `GlassRimBrush` | specular gradient stroke (bright top-left, faint bottom-right) | `BorderBrush` |
| `GlassSheenBrush` | top inner highlight gradient | `Transparent` |
| `GlassAccentSurfaceBrush` | primary-tinted glass (primary buttons, active pills) | `PrimaryBrush` |
| `IslandShadowEffect` | soft floating shadow | `GroupBoxShadowEffect` |
| `HeatMapSurfaceOpacity` | ~0.65 for calendar heatmap cells | `1.0` |

3. **Must not become see-through:** `BannerNoDatabase`, `BannerNoEntries`, `OverviewLoadingOverlay`, the project loading overlay, editor autocomplete popups, DataGrid rows. These move to `GlassSurfaceStrongBrush`.
4. **Nesting:** translucent cards inside translucent islands add up their tints. Nested surfaces use `GlassSurfaceSubtleBrush`, and the view pass (§10) checks every nesting.

### 4.2 `GlassResourceBuilder`

- Reads `WindowBackgroundColor`, `ControlBackgroundColor`, `PrimaryColor`, `BorderColor`, `TextColor`, `App.IsDarkMode` from the merged theme.
- The DWM backdrop is gray (light or dark) by itself. The theme character comes from the tint layered on top: Nord gets its slate blue, Amethyst its purple, and so on. `DWMWA_USE_IMMERSIVE_DARK_MODE` follows `App.IsDarkMode`, so dark themes sit on a dark backdrop.
- **Midnight (OLED):** very dark, high-alpha tint with a stronger rim, so the black character is kept.
- **"Glasintensität"** slider (`GlassTintOpacity`, 30–90 %) recomputes the brushes live.
- **Contrast guard:** text sits over an unknown desktop (a bright white window could be behind a dark theme). The minimum tint alpha behind text is clamped (≈0.55 dark / 0.60 light) so text stays readable even over worst-case content. The intensity slider cannot go below that for text-bearing surfaces; only the gaps between islands can be fully clear.
- All brushes frozen.

---

## 5. Layout: Classic and Floating (both materials)

Setting **Layout** `[ Klassisch ] [ Schwebend ]` (`LayoutMode`), independent of the material, in Einstellungen > Erscheinungsbild > "Material & Layout". Default Classic. *Decision (Phase 3): no automatic coupling* - switching to Liquid Glass does not preselect Floating; the two choices stay fully independent and predictable.

Floating works in Solid too at no extra cost: the layout is driven by resources, not by the material, so Solid + Floating = opaque islands with shadows on an opaque canvas.

**Status: implemented in Phase 3 (see the Phase 3 results in section 12).**

### 5.1 Geometry resources (as built)

`Themes/Layout/Classic.xaml` reproduces the original layout exactly (verified pixel-identical); `Floating.xaml` defines the islands. Both have the **same key set**; `GlassResourceBuilder` adds the brushes/effect that depend on theme colors and material.

| Key | Classic | Floating |
|---|---|---|
| `ShellSidebarMargin` / `ShellContentMargin` | `0` / `0` | `15,2,0,15` / `0,2,0,0` |
| `SidebarContentMargin` | `4` | `6` |
| `SidebarExpandedWidth` / `SidebarCollapsedWidth` | `190` / `42` | `190` / `48` |
| `IslandCornerRadius` / `IslandTopCornerRadius` | `0` / `0` | `16` / `16,16,0,0` |
| `StatusBarCornerRadius` (28 px editor bar) | `0` | `14` (capsule) |
| `PanelCornerRadius` (banners) / `CardCornerRadius` / `ToastCornerRadius` | `12` / `8` / `10` | `18` / `14` / `22` |
| `Sidebar/HeaderBar/FooterBar/LogBorderThickness` | one hairline edge each | `1` (rim) |
| `HeaderBarMargin` / `FooterBarMargin` / `LogMargin` | `0` | `15,0,15,10` / `15,10,15,15` / `15,10,15,15` |
| `TitleBarBorderThickness` / `TitleBarBackgroundOpacity` | `0,0,0,1` / `1` | `0` / `0` (transparent title bar) |
| `StatCardAccentMargin` / `StatCardAccentCornerRadius` | `0` / `4,0,0,4` | `8,10,0,10` / `2` (inset pill) |
| `SettingsViewMargin` / `SearchViewContentMargin` / `EditorContentMargin` | `20` / `20,15,20,15` / `0,5` | `15` / `15` / `15,5` |
| builder: `IslandBorderBrush` | hairline | specular rim |
| builder: `LogBackgroundBrush` / `SplitterBackgroundBrush` | window color / hairline | surface / transparent |
| builder: `IslandShadowEffect` | `null` | soft drop shadow (material-aware) |

Everything uses one **15 px rhythm** in Floating: window edge, sidebar island, header/footer capsules and the views' own 15 px content margin all share the same edges. Since the corners are native now (section 1.1), no island touches the window edge with a hand-drawn radius.

### 5.2 Shell structure (as built, differs from the first sketch)

The first sketch split `MainWindow` into a `BackdropHost` and a `ChromeLayer` so that live blur could use sibling elements. That split is **not needed for Phase 3** and was not done; it moves to Phase 4 together with the live blur it exists for. Phase 3 keeps the existing structure and drives it through the geometry resources: `SidebarBorder` (style `SidebarIslandStyle`, with `ClipToBounds` moved to its inner Grid because a clip on the element carrying the drop shadow would cut the shadow off), the content panel's `ShellContentMargin`, the log panel (`LogIslandStyle`), and `CustomTitleBar` (background layer with `TitleBarBackgroundOpacity`).

### 5.3 Content scrolling underneath - moved to Phase 4

Header and footer bars (dashboard toolbar, `ViewHeaderBar`, `ViewFooterBar`/`SaveActionBar`) are inset, rounded capsules **in their own row**, they do not overlay scrolling content. Overlaying only pays off once the glass can blur what it covers (live blur, Phase 4): without blur, un-blurred content showing through a translucent bar looks worse than a clean row. Phase 4 therefore also converts these bars to overlays (content gets top/bottom padding = bar height, the bar blurs the content beneath it), plus the sticky glass header for the Settings tab pills. The sidebar's responsive collapse (< 850 px) keeps its logic; `NavSlidingIndicator` positions are relative to its own container and needed no change.

---

## 6. `GlassPanel` – the surface primitive

`Views/Controls/GlassPanel.cs` (`ContentControl`, template in `GlassStyles.xaml`).

| DP | Default | Purpose |
|---|---|---|
| `CornerRadius` | `{DynamicResource IslandCornerRadius}` | |
| `Tint` | `{DynamicResource GlassSurfaceBrush}` | |
| `Elevation` | `Raised` | `Flat/Raised/Floating`: picks shadow + rim intensity |
| `LiveBackdropSource` | `null` | sibling element to blur beneath (only for floating overlays over app content) |
| `BlurRadius` | `20` | live blur only |
| `RefractionStrength`, `BezelWidth` | `0.6`, `14` | shader (§8) |
| `IsInteractive` | `false` | hover sheen + press squish |

**Layers (bottom → top):**

1. *(only if `LiveBackdropSource` is set and GlassLevel ≥ Reduziert)* `Rectangle` filled with a `VisualBrush` of the source, `Viewbox` = this panel's bounds in source coordinates, `BlurEffect` on it. Wrapped in a `Grid` carrying `LiquidGlassEffect` at Voll (two effects can't share one element). Clipped to the corner radius with the existing `RoundedClipConverter` (Borders don't clip children).
2. Tint `Border`
3. Sheen `Border` (top ~45 %)
4. Rim `Border` (`GlassRimBrush`, 1 px)
5. `ContentPresenter`

Without a live source (most panels), it's just layers 2–5 over the DWM backdrop, which costs almost nothing.

**Position tracking (live panels only):** one static tracker subscribes to `LayoutUpdated`, computes `TransformToVisual(source).TransformBounds(...)` per registered panel, and sets `Viewbox` only when the rect changed. Unregisters on `Unloaded` (weak references, so closed editor tabs don't leak).

**Shadow:** outer wrapper, gated by `PerformanceState.ShowShadows`. Over the transparent desktop, a drop shadow behind a translucent panel would show through as a dark smudge. In Glass mode the islands therefore use a rim stroke plus a thin outer shadow ring only (shadow clipped to outside the shape via an `OpacityMask`/geometry), not a full drop shadow.

---

## 7. Dialog windows

`CustomMessageBox`, `DateSelectionWindow`, `PerformanceInfoDialog`, `TargetHoursSettingsWindow`, `AbsenceBookingWindow`, `TextEditorWindow`:

- Same window change as `MainWindow` (`AllowsTransparency="False"`, WindowChrome, native corners).
- `WindowBackdropService.Apply(dialog)` gives each dialog its own Acrylic backdrop. It blurs whatever is behind it, usually the main window, which gives the "glass sheet over the app" look for free.
- Their manual `CornerRadius="12"` outer borders and per-window corner styling are removed.

---

## 8. Liquid shader (`LiquidGlassEffect`)

Applied **only at GlassLevel Voll**, and only where glass sits over WPF content (§1.2): floating header/footer over scrolling content, toast, the selected **liquid-lens pills** (navigation, segmented presets, settings tabs, absence palette), slider thumbs while dragging.

**Shader (`Effects/LiquidGlass.fx`, ps_3_0):** constants `Size`, `CornerRadius`, `BezelWidth`, `RefractionStrength`, `ChromaticAberration`, `SpecularIntensity`, `LightAngle`.

1. Signed distance to the rounded-rect edge, computed analytically, plus its gradient (the edge normal).
2. Inside the bezel, displace the sample position along the normal with a lens profile. The center stays undistorted while the rim magnifies and bends. This is the signature "edge lensing".
3. Optional chromatic fringe: sample R/G/B with slightly different displacement.
4. Specular term from normal · light direction, added on the rim.

**Build:** `tools/CompileShaders.ps1` P/Invokes `D3DCompileFromFile` from `C:\Windows\System32\d3dcompiler_47.dll` (target `ps_3_0`). The compiled `.ps` is committed as `<Resource>`, so normal builds don't depend on the script. An optional MSBuild target recompiles only if `.fx` is newer.

**Fallback:** ps_3_0 needs GPU rendering (no software fallback, e.g. over Remote Desktop). Check `RenderCapability.IsPixelShaderVersionSupported(3,0)` and the render tier at startup and on `RenderCapability.TierChanged`. If unsupported, cap at Reduziert with a hint in Settings.

---

## 9. Performance: "Glas-Effekte" slider

New list `PerformanceStages.Glass`; the existing infrastructure builds the slider, tick labels and "?" help cards from it. **Status: implemented in phase 4.** Stages as built:

| Value | Label | Effects |
|---|---|---|
| 0 | Aus | DWM backdrop + tints, rim and sheen. Nearly free (the OS does the blur). Header/footer bars stay docked in their own rows. |
| 1 | Voll | + live blur of app content: overlay header/footer bars (Floating layout, views with a page scroller) and the toast backdrop. Pauses while the window frame is dragged. |
| (planned) 2 | (new top stage) | + refraction/specular shader, chromatic fringe, liquid-lens pills and slider thumbs (phase 6). Add it as one more entry to the list; the stored default (2) is clamped to the current maximum. |

- `App.SetGlassLevel()` follows the exact pattern of `SetShadowLevel()` (persist, apply live, fire `PerformanceSettingsChanged`).
- `PerformanceState` carries `UseGlassLive` / `UseOverlayBars` / `IsResizing`; `App.ApplyTheme` derives the first two (so material, layout, level and Windows' transparency setting all feed in).
- The slider is disabled (greyed, with a hint) while the material is Solid.
- Morphing animations of the pills will additionally respect the existing `AnimationLevel` (phase 5).

---
## 10. Control and view restyle

### 10.1 Shared styles (`App.xaml`, ~1850 lines)

Every existing performance `DataTrigger` is kept. Animations use the existing `AnimationLevel` gating pattern (no `DynamicResource` `Duration` inside storyboards; that throws `XamlParseException`).

| Style | Treatment |
|---|---|
| `Button`, `SecondaryButtonStyle` | Clear glass capsule; hover sheen; pressed squish (`ScaleTransform` 0.96, `BackEase` release) |
| `PrimaryButton` | Accent glass capsule, white text, colored glow (Full shadows only, as today) |
| Icon / caption buttons | Circular glass on hover; close keeps red hover |
| `TextBox`, `ComboBox`, `DatePicker` | Recessed glass field, radius `ControlCornerRadius`, focus = primary rim + soft glow |
| `ContextMenu`, `MenuItem`, `ComboBoxItem`, `ToolTip`, calendar popups | `GlassSurfaceStrongBrush`, radius 12, inset capsule highlights |
| Segmented controls, `TabControl`/`TabItem`, all sliding indicators (`NavSlidingIndicator`, `SlidingIndicator`, `HoursSlidingIndicator`, period preset pill, settings tab pill) | Glass capsule track; selected pill = liquid lens (Voll) that stretches like a droplet while gliding (ScaleX 1 → 1.18 → 1, ScaleY 1 → 0.92 → 1) |
| `ModernHorizontalSliderStyle`, `TargetHoursView` equalizer | Thin glass track, tinted fill; thumb grows to 1.3× and becomes a lens while dragging |
| `ScrollBar` | Thin capsule thumb, invisible track, 0.35 → 1 opacity on hover |
| `CheckBox`, `RadioButton` | Glass box/circle; checked = accent glass |
| `DataGrid` + header/row/cell | Rows on a glass card, hairline separators, rounded accent-tint selection, sticky glass header |
| `CardBorderStyle`, `CardBorderShadowStyle`, `GroupBox` | Glass tokens / `GlassPanel`, `CardCornerRadius` |
| `Calendar`, `CustomMonthCalendar` | Heatmap at `HeatMapSurfaceOpacity`; today/selection = glass ring; range = accent-glass band |
| `Window` | `FontFamily="Segoe UI Variable Text, Segoe UI"`, the closest Windows counterpart to Apple's SF Pro |

### 10.2 Views

| View | Notes |
|---|---|
| `MainWindow` | Layer split, remove corner system, banners/overlay on strong glass, log island |
| `CustomTitleBar` | Transparent in Glass, remove corner styles and the flatten trigger |
| `StatCard` | Glass card, soft accent glow behind the icon |
| `OverviewsControl` | DataGrid glass cards, selection summary bars as capsules |
| `AnalyticsControl` | Bars with gradient + top highlight; `PopupBarHover` on strong glass |
| `AbsenceView`, `CustomMonthCalendar` | Lens pills, glass calendar, preview table, both responsive layouts |
| `ProjectManagementView`, `ProjectSearchView` | List + edit islands, spinner overlay on strong glass |
| `TargetHoursView` | Glass equalizer columns, lens thumbs |
| `TextEditorControl` | Timeline nodes as glass dots, preview card, floating `SaveActionBar`, autocomplete popups |
| `SettingsView` | Sticky tab header, new settings (§11), heatmap editor popups |
| `ToastNotificationControl` | Glass capsule ("Dynamic Island" style) |
| Converters | Audit the ~34 code-created brushes; route theme-dependent ones (e.g. `DayColorConverter`, `NavItemHoverBackgroundConverter`) through resources; leave intentionally fixed colors |

---

## 11. Settings UI

**Erscheinungsbild** tab, below the theme selector:
- **Material:** `[ Solid ] [ Liquid Glass ]`
- **Layout:** `[ Klassisch ] [ Schwebend ]`
- **Glas-Hintergrund** (Glass only): `Acrylic – Desktop und Fenster dahinter` / `Mica – nur Hintergrundbild, ruhiger`
- **Glasintensität** slider (Glass only)
- Status hint when Windows has transparency effects off or battery saver is on ("Windows hat Transparenzeffekte deaktiviert").

**Leistung** tab: third slider "Glas-Effekte" (auto-generated).

**Automatic rules:** Windows transparency effects off (`EnableTransparency = 0`, watched via `UserPreferenceChanged`) → opaque tints. `SystemParameters.HighContrast` → behave as Solid while active, without overwriting the saved preference. Windows 10 → Liquid Glass option disabled with a hint.

---

## 12. Phases

Each phase builds, runs and is committed separately. Solid + Classic must look like today after every phase (except the native corner change from Phase 1).

| # | Phase | Deliverable | Est. |
|---|---|---|---|
| 1 | **Backdrop spike + window migration** | §3 checklist passes; `WindowBackdropService`; `MainWindow` and dialogs on `AllowsTransparency="False"` with native corners; corner/flatten system removed; Material toggle with basic translucent overrides | M |
| 2 | **Tokens + GlassPanel** | `GlassResourceBuilder`, tokens, intensity slider, contrast guard, `GlassPanel` (static), applied to sidebar, cards, StatCards, banners, toast | M |
| 3 | **Floating layout** (done) | Layout toggle, geometry dictionaries, shared header/footer styles, islands (sidebar, bars, log), transparent title bar, both materials | L |
| 4 | **Live blur + Glas-Effekte slider** (done) | `PerformanceStages.Glass`, live `VisualBrush` blur, position tracker, resize pause; **plus** the `BackdropHost`/`ChromeLayer` split and converting the header/footer bars to overlays that blur the content beneath them (moved here from Phase 3, see 5.3) | M |
| 5 | **Control restyle** (done) | §10.1 incl. morphing pills and press squish | L |
| 6 | **Liquid shader** (done) | `.fx`, compile script, `LiquidGlassEffect`, capability fallback, lens pills/thumbs | M |
| 7 | **View pass + hardening** (done, lean) | §10.2, converter audit, accessibility rules, DPI/multi-monitor, RDP, perf measurement, AGENTS.md rewrite of the chrome section, version `1.9.0.0` verified | L |
| 8 | **Chart bars** (done) | Visual analytics bars (stacked project bar, legend mini bars) as glass: edge light, rim, tinted body, capsule shape, glow, lens at the top stage; the daily chart became a line | S |

### Phase 2 results (2026-10-02)

**Done:** full token set (`GlassSurface/Strong/Subtle`, `GlassRim`, `GlassSheen`, `GlassAccentSurface`, `PopupBackground`), `Resolve()` + computed contrast guard, `GlassTintOpacity` setting and slider, `GlassPanel` (+ `Themes/Glass/GlassStyles.xaml`), applied to the sidebar, dashboard header, stat cards, `CardBorderStyle` / `ViewFooterBar`, the two dashboard banners (`GlassPanel`), both loading overlays and the toast (strong tier), and all popups (`PopupBackgroundBrush`). Verified visually in Glass (Dark, Light) and Solid across Hauptübersicht, empty-day banner, Abwesenheiten, Projekte, Soll-Zeiten, Einstellungen (incl. slider at 35 % / 55 % / 90 %) and the day editor.

**Measured backdrop (basis of the guard):** dark mode, pure white window behind -> Acrylic grey 146, black behind -> grey 53. Light mode, pure black behind -> grey 134, white behind -> grey 210.

**Contrast floors per theme** (lowest tint opacity with 4.5:1 primary text in the worst case; the slider can never go below it): Light 10 %, Dark 31 %, Midnight 21 %, Emerald 31 %, Sunset 31 %, Crimson 29 %, Amethyst 29 %, Nord 49 %. At the 55 % default, worst-case secondary text is 2.8:1 (Light) to 6.6:1 (Amethyst), 3.2:1 for Dark/Emerald/Sunset.

**Decisions made along the way:**
- The strong tier is ~97 % opaque, not 92 %: at 92 % the content under a banner still ghosted through as muddy text.
- Light themes get +12 % opacity at the same slider position (`LightThemeBoost`); without it light glass over a dark desktop looked dingy grey.
- **Follow-up fix to the opacity slider:** it inherited `ModernHorizontalSliderStyle` (snaps to ticks every 0.5), so dragging stuck at 31 % / 81 %; and it had dead zones (below a theme's contrast minimum, and above 83 % in light themes) plus a thumb/label mismatch from the boost. Now continuous (`IsSnapToTickEnabled="False"`), and the slider shows the effective opacity with the theme minimum as its left end. Verified mechanically (a plain WPF `Slider` fed synthetic `DragDelta` events: snap on = stuck at 0.31/0.81, snap off = proportional movement) and with one real mouse drag on the fixed build (63 % at mid-track).
- `GlassPanel` is used where a panel is a standalone surface (banners). Cards that are `Border`s with triggers or code-behind references (stat cards, sidebar, toast) use the tokens directly instead; they become `GlassPanel` islands in Phase 3.
- Deliberately deferred to later phases: `DataGridColumnHeader` is still an opaque white strip in Light glass (Phase 5, DataGrid restyle), tabs/other control templates (Phase 5), the view header bars of Abwesenheiten/Projekte/Soll-Zeiten/Editor (Phase 3, they become floating).

**Not verified:** toast notification in glass (no safe way to trigger one without writing to the database) - it uses `GlassSurfaceStrongBrush`, same as the banners.

### Phase 3 results (2026-10-02)

**Done:** `LayoutMode` setting + `AppLayoutMode` + `App.SetLayoutMode` (live), `Themes/Layout/Classic.xaml` and `Floating.xaml` (same key set, section 5.1), per-layout builder tokens (`IslandBorderBrush`, `LogBackgroundBrush`, `SplitterBackgroundBrush`, `IslandShadowEffect`), new shared styles `ViewHeaderBar` / `SidebarIslandStyle` / `LogIslandStyle`, updated `ViewFooterBar` and `CardBorderStyle`, `SaveActionBar` (layout-aware, new `IsEmbedded` mode, removed the unused `CornerRadius` property), `CustomTitleBar` (background layer with `TitleBarBackgroundOpacity`), `StatCard`, toast and banner radii, per-view content margins, sidebar widths as layout resources, Settings selector, debug overrides `AZB_LAYOUT` / `AZB_LOG`.

**Verification (all on this machine):**
- **Classic is unchanged:** a baseline build of the previous commit, run from the same output path (hash-verified, so it saw the same user settings), compared pixel-by-pixel against the new build in Solid + Classic: dashboard, Abwesenheiten, Projekte, Soll-Zeiten, Einstellungen and the day editor, Dark and Light = identical (outer 1 px window edge excluded, it blends with whatever is behind the window). A "canary" view (Settings > Erscheinungsbild, which really changed) differed as expected, so the comparison does detect changes. This check also caught a real regression on the way: the title bar was 1 px shorter once its hairline stopped being a layout-relevant border (fixed with a padding from the same resource).
- **Floating** looked at in Solid and Glass, Dark / Light / Nord, on all five views, the editor (status bar capsule), with the log panel visible, the toast, a dialog, narrow window (collapsed sidebar, stacked Absence layout), and maximized.
- **Live switching** Classic <-> Floating through the real Settings UI works both ways; the collapsed sidebar width updates with it.
- **Title bar drag area** unchanged: `WM_NCHITTEST` returns `HTCAPTION` over the (now transparent) title area and client over the caption buttons, in both layouts.

**Found and fixed along the way:** in the collapsed Floating sidebar the editor tab's close "x" was clipped (rim + larger margin shrink the inner width) -> collapsed width is now a layout resource (42 / 48). The stat-card accent bar would poke out of the rounded card corners at radius 14 -> inset pill in Floating. Settings / project search / editor content margins were 5-20 px off the 15 px rhythm -> three per-view layout keys.

**Deliberate deviations from the first plan:** no automatic "Floating preselected for Glass" (independent choices); no `BackdropHost`/`ChromeLayer` split yet and no overlaying bars (both move to Phase 4 where live blur makes them worthwhile, see 5.2/5.3); `ControlCornerRadius` is not a layout key (control radii belong to the control restyle, Phase 5); `ContentIslandCornerRadius` was dropped (the content area is the canvas, not an island - wrapping it would nest glass in glass).

**Not verified:** the project search view (`ProjectSearchView`) in Floating - it only needed the same two edits as the other views (header style, content margin) but could not be opened without UI input that the test setup cannot synthesize; the dialogs other than `PerformanceInfoDialog`.
### Phase 4 results (2026-10-02)

**Done:** `PerformanceStages.Glass` + "Glas-Effekte" slider (Leistung tab, with help dialog), `GlassLevel` setting, `PerformanceState.UseGlassLive` / `UseOverlayBars` / `IsResizing`, `Views/LiveBlurLayer` (VisualBrush mirror + BlurEffect, gated, tracks its position), `Helpers/OverlayBars` (docked rows <-> overlay, live), used by Abwesenheiten and Soll-Zeiten (header + footer bars, `SaveActionBar` hosts its own layer), live-blurred toast (translucent card over an opaque base while live blur is on), resize pause, debug override `AZB_GLASSLEVEL`.

**Decisions / deviations:**
- **Two stages, not three.** The slider is Aus / Voll. "Reduziert" (planned: snapshot blur) no longer exists as a separate idea since the DWM pivot, and the shader stage does not exist yet; rather than show a stage that does nothing, the list has the two real ones. The refraction shader becomes the third stage in phase 6 (add one entry to the list). Setting default is 2 and clamped to the current maximum, so users who never touched it get the top stage automatically when it is added.
- **Only views that have a page scroller get overlay bars:** Abwesenheiten (both modes, see the Phase 7 follow-up), Soll-Zeiten and Einstellungen (since Phase 7). The dashboard, Projekte (DataGrid scrolls internally) and the editor (own scroll machinery) are left docked. The engine is ready for them; each needs its own look at how its content scrolls.
- The planned `BackdropHost` / `ChromeLayer` split was **not needed**: live blur only requires that the source is not an ancestor of the layer, which sibling placement already guarantees.

**Findings that shaped the implementation (each cost a dead end first):**
1. `ScrollViewer.Padding` is a margin around the *viewport* in the default template, so padding the scroller by the bar height just shrank the visible area and content never scrolled under the bars. The inset goes on the content element's Margin instead.
2. A blurred copy drawn on top of the still-sharp original only smears over it (small text stayed legible through the footer). The sharp content has to be hidden under the bar: a rounded hole in an `OpacityMask`.
3. That mask cannot sit on the source: a `VisualBrush` mirror honors the source visual's own OpacityMask/Clip/Opacity (verified in isolation), so the blurred copy would get the same hole. It sits on a wrapper Border around the ScrollViewer.
4. `Clip` on the element that carries the `BlurEffect` would be applied before the effect and fade the blur at the edges, so the layer is a two-level structure (clipping wrapper, effect-carrying surface drawing `BlurRadius` beyond the bar).
5. The toast moves over the whole shell, so a hole mask is impractical there; it gets an opaque base under the blurred copy instead.

**Verification:** Abwesenheiten scrolled under header and footer shows blurred day cells in the header and a dim blur in the footer, and header/footer pixels change 54 % / 66 % with scrolling while the sidebar control region changes 0 % (and noise floor 0 %); with the slider on "Aus" the bars dock again (scroll viewer below the header, 0 % change). Switching the slider, the layout and the material at runtime all work. Soll-Zeiten checked the same way. Toast checked over colorful content with live blur on and off, and in Solid. **Classic and Floating in Solid are pixel-identical to the previous build** for all main views and the editor, Dark and Light (24 comparisons with the baseline harness, outer 1 px excluded), so the structural changes (wrapper borders, host grids, `SaveActionBar` root) changed nothing visible.

**Not verified / known limits:** the live blur's GPU cost and the resize pause were not measured (no reliable way to measure render-thread time here; the blurred area is limited to the bars and the toast, and the slider turns it off). The overlay was not checked on a second monitor or at other DPI scales (phase 7). During a window drag the bars show an empty glass capsule (blur paused) rather than blurred content.
### Phase 5 results (2026-10-05)

**Done:** the shared control styles in `App.xaml` and the local button/pill templates in the views now get their shape and look from tokens (rules in `AGENTS.md`, "Glass controls"). Covered: `Button` / `PrimaryButton` (filled accent capsule in Glass, the outlined look stays in Solid) / `SecondaryButtonStyle` / `IconButtonStyle`, `TextBox` (recessed field, accent glow on focus), `ComboBox` + toggle + items + drop-down (rounded, inset item capsules, glow while open), `DatePicker`, `TabControl` / `TabItem`, `SegmentedRadioButtonStyle`, `CheckBox` / `RadioButton` (checked = accent glass), `ContextMenu` / `MenuItem` / sub-menus, `ToolTip`, DataGrid (container follows `CardCornerRadius`, header is a faint shade instead of a second full tint, which had stacked to an opaque white strip in Light glass), scroll bar rails (invisible in Glass), slider thumb (grows to 125 % while held), `GroupBox`, the calendar day cells, the sidebar nav items, toolbar buttons, preset track and all four selection pills (nav, presets, Absence palette, Settings tabs), the Absence category tiles, the Settings tab strip, the editor's own combo box and duration badge, `Window` font (Segoe UI Variable Text in Glass). New helpers: `Helpers/SoftCorners` (capsule/soft corners), `Helpers/GlassPress` (press squish, held-thumb grow), `Helpers/IndicatorMotion` (droplet pill motion). New state flags: `PerformanceState.UseGlassControls` / `UseGlassPress` / `UseLiquidMotion`.

**Decisions / deviations:**
- **The control look follows the Material, not the Layout.** Solid keeps today's radii and brushes in both layouts; only the island/card geometry (`CardCornerRadius`: DataGrid container, GroupBox) follows the layout, so Solid + Floating differs from the previous build only at the four corners of the DataGrids.
- **Capsules need code.** A `Border` does not clamp its `CornerRadius` (measured: 22 on a 30 px high border already overlaps, 999 draws a blob), so `SoftCorners.GlassMax` computes `min(bound, min(w, h) / 2)`. The bound is a token that is 0 in Solid, which switches the behavior off and leaves the literal radius in place. Tall icon tiles (Absence palette) and the wrapping Settings tab strip get finite bounds instead of capsules.
- **Press feedback is code, not a Storyboard.** First version: a `ScaleTransform` named "squish" in each button template with storyboards in the triggers. The pixel comparison against the previous build showed that this moves the text of Secondary buttons by a sub-pixel in Solid (an identity render transform changes text placement), and so does an extra `Grid` level between the `Border` and the `ContentPresenter`. Fix: the original template structure is back (gloss moved into the `ButtonFaceBrush` token) and `GlassPress` creates the transform only while Liquid Glass + animations are on.
- **Droplet motion:** no scale transform, the leading and trailing edge of the pill simply use different progress curves (sampled key frames on the same four animated properties), so it stretches along its direction of travel (about 17 % of the distance at the peak) and is squashed 8 % across it. Only at the top animation stage; below it, and in Solid, the pill glides exactly as before. All four pill sites go through `IndicatorMotion.Slide`.
- **Not done, deliberately:** lens thumbs (Phase 6, needs the shader), glass slider track, rounded DataGrid row selection (cells are full-bleed), the inner cells of the `DatePicker` calendar popup, `HeatMapSurfaceOpacity`. The `ControlCornerRadius` layout key stays dropped (see Phase 3); the radius tokens above replace it.

**Verification:**
- **Solid is unchanged:** the baseline harness (previous commit built in a side worktree, run from the same output path with the same synthetic database, 4 configs x 6 views) shows **Classic: 12 of 12 pixel-identical** (Dark and Light; dashboard, Abwesenheiten, Projekte, Soll-Zeiten, Einstellungen, editor). **Floating:** editor, Soll-Zeiten and Einstellungen identical; dashboard, Projekte and Abwesenheiten differ only in clusters at the four corners of the DataGrids (radius 8 -> 14, intended; clustered per 20 px cell to check).
- **Glass** looked at in Dark and Light (Floating) on all five views and the editor: capsule buttons and pills, recessed fields, accent save button, tile palette, wrapping tab strip, calendar cells, drop-down (accent glow, inset capsule items), date picker popup, tooltips.
- **Interaction, with real mouse input:** hover rim, pressed state (the button is visibly smaller while held), focus glow of a field and of an open combo box, slider thumb growing while held, droplet stretch of the nav pill in a 16-frame burst after a click.
- **Live switching:** Glass -> Solid -> Glass through the real Settings combo box restores every radius (`SoftCorners` puts the literal values back).
- Debug and Release builds: 0 errors; the 4 Release warnings are older than this phase.

**Test setup change:** a Visual Studio instance (or the user's own copy) may run from `bin\Debug`, which locks its exe and shares `obj\`. Test builds therefore go to a scratch output folder with a synthetic database (`AZB_DB`, new debug override) and the helper scripts only ever address the PID of the instance they launched; no real data is opened.

**Not verified / known limits:** of the themes only Dark, Light, Nord, Midnight and Amethyst were looked at in Glass after the restyle (dashboard and Abwesenheiten; Emerald, Sunset and Crimson were not, they use the same token path); the press squish scales a `BitmapCache`d bitmap, so text is briefly soft while a Primary/Secondary button is held; no check at other DPI scales or on a second monitor (Phase 7).

### Phase 6 results (2026-10-05)

**Done:** `Effects/LiquidGlass.fx` (ps_3_0 lens: signed distance to the rounded rectangle, edge normal from its gradient, the content sampled from further in inside a bezel so the rim magnifies and bends while the centre stays untouched, a slight per-channel displacement, a specular rim light), `tools/CompileShaders.ps1` (P/Invokes `D3DCompile` from the `d3dcompiler_47.dll` that ships with Windows, no SDK; the compiled `LiquidGlass.ps` is committed and built in as a `Resource`), `Effects/LiquidGlassEffect` (WPF `ShaderEffect`, `IsSupported`), the third "Glas-Effekte" stage (Aus / Reduziert / Voll, `PerformanceStages.GlassLensStage = 2`), `PerformanceState.UseLiquidLens` (Glass AND stage Voll AND `LiquidGlassEffect.IsSupported`, derived in `App.ApplyTheme`), a `Lens` gate on `Views/LiveBlurLayer`, and the lens in the sliding pills (nav, presets, Absence palette, Settings tabs) and in the Settings nav button's selection border. Settings shows a hint where the shader cannot run.

**How the lens gets something to refract:** a ShaderEffect only sees the element it sits on, and a pill is empty. So the pill carries a `LiveBlurLayer` in its Lens gate (a `VisualBrush` mirror of the sibling that holds the labels, tracked every frame while the pill moves) and `LensPillStyle` lifts the pill above the labels while the lens is on; the lens then bends the label that lies beneath it. Below the top stage the pill stays behind the labels exactly as in Phase 5.

**Decisions / findings:**
- The effect strength is proportional to the patch (`bezel <= 30 %`, `refraction <= 13 %` of the short side): the strength that suits a 34 px nav pill smeared the letters of the 26 px preset pill (coloured streaks, a bent descender). Chromatic fringe default 0.06.
- WPF renders `RenderTargetBitmap` in software, which silently skips ps_3_0 effects, so the shader cannot be checked off-screen; it was verified in the real window (a CPU port of the shader on a mock pill was used to choose the starting strength while the screen was locked).
- Not lensed: the overlay header/footer bars, the toast and the slider thumb (nothing sharp lies under them that would refract usefully; the bars and toast keep the live blur from Phase 4).

**Verification:** nav pill, preset pill, Settings tab pill and the Settings nav button looked at in Glass Dark/Floating (lit rim, refracted icon at the rounded end); a 16-frame burst while the nav pill travels (droplet stretch plus refracted labels, settles correctly); stage Reduziert shows the flat Phase 5 pill; Solid Classic dashboard, Abwesenheiten and Einstellungen pixel-identical to the Phase 5 build. Debug build 0 errors.

**Found in review right after (all fixed):** the lens layer used a capsule radius while the Abwesenheiten tiles have 14, so lens and pill did not match - the layer now binds to its pill's own `CornerRadius`. Controls that had been missed because they use their own templates or token-less brushes: the editor's duration badge and the + / x buttons, the dashboard toolbar buttons (period arrows, Heute, database chip, refresh; new `ToolbarFaceBrush`, Solid = window color), and the calendar popup of the DatePickers (circular day cells, round glass navigation buttons via `CalendarNavFaceBrush` / `GlassRimThickness`, rim, rounder and roomier container via `CalendarPadding`). Solid re-compared (dashboard, Abwesenheiten, editor): unchanged.

**Not verified:** the unsupported-GPU path (no way to force software rendering here; `IsSupported` is the guard), other themes with the lens, other DPI scales.

### Phase 7 results (2026-10-05)

**Scope, deliberately lean:** the full pixel-comparison harness was dropped for this phase (it only pays off when shared templates change, and it cost most of the time); what remained was hardening plus a look at the screens not yet seen.

**Done:**
- **Remote Desktop:** live blur and the lens are off in a remote session (`SystemParameters.IsRemoteSession`: WPF renders in software there; the ps_3_0 shader does not run, blur is slow). `LiquidGlassEffect.IsSupported` includes it, so Settings shows the hint.
- **Windows animation effects off** (`SystemParameters.ClientAreaAnimation`): press squish and droplet motion stay off; the `UserPreferenceChanged` handler re-applies when the Windows switch flips. High Contrast and "Transparenzeffekte" off already rendered Solid (Phase 1).
- **Idle cost:** a lens layer used to hold a permanent `CompositionTarget.Rendering` subscription (60 UI-thread wake-ups per second at idle). It now follows its pill per frame only while `IndicatorMotion.SlideStarted` reports a slide, then unhooks. Verified with a frame capture of a slide (labels refracted inside the pill throughout, droplet stretch intact, settles on the target). The idle CPU measurement could not resolve the difference: 2-8 % of one core with large run-to-run noise in every configuration including Solid, GPU about 0 %.
- **Converter audit:** `NavItemHoverBackgroundConverter` and `DayColorConverter` resolve theme resources by key at evaluation time and use keys Glass redefines (or opaque heat-map colors); nothing to change. The 34 code-created brushes are therefore fine.
- **Views looked at in Glass:** dashboard "Visuell" (project distribution), plus everything from Phases 3-6. `AGENTS.md`: stale future-tense statements removed, hardening rules added; version `1.9.0.0` and the settings migration confirmed (the 1.9.0.0 `user.config` carries the upgraded user settings).

**Follow-up - content scrolls under the top section everywhere (user request):**
- **Absence wide mode:** the summary panel keeps its own scroller; while the overlay is on its viewport is stretched under the header and footer (negative margin = the inset `OverlayBars` puts on the layout grid) and its content is pushed back by the same amount, so at the top nothing moves and while scrolling it slides under the bars; the calendar stays put. `OverlayBars` got an `IsActive` flag and an `InsetsChanged` routed event for this - hooking the layout grid's `SizeChanged` instead did not work, because toggling the overlay moves the content without resizing it (found by comparing scroller bounds after a live toggle).
- **Settings, all six tabs:** rebuilt like `AbsenceView`: one `ViewHeaderBar` (title + tab pills) over ONE `ScrollViewer` around the whole `TabControl` (content margin = the TabControl's `Padding`, a tab switch scrolls to the top). **Visible change in Klassisch/Solid:** the Settings header is now a docked bar like on every other view instead of a card inside a 20 px margin, and the scroll bar sits at the view's edge.

**Not verified (no way to do it on this machine, or too disruptive to the user's session):** other DPI scales and a second monitor with a different DPI (the code uses device-independent units throughout and `TransformToVisual`, but it was never run at 150/200 %); a real Remote Desktop session; `ProjectSearchView` in Floating; the dialogs other than `PerformanceInfoDialog` (they use the shared styles); the other themes in the newest controls; a long-running check for memory growth after many editor tabs.

### Phase 8 results (2026-10-05)

**Scope:** the bar charts of the dashboard's "Visuell" tab (`Views/AnalyticsControl`): the stacked project bar, the legend mini bars and the daily-hours columns.

**Done:**
- **Look (second attempt):** the first version (gloss gradient over the top half, dark body, caustic along the far edge, hard rim) looked like Windows 7 Aero, not like Apple's glass. Now: every bar keeps its own color but is a clear tinted tube - full color at both edges, more translucent in the middle (`BarBodyMask*Brush`, an opacity mask on the colored body), light only along the two long edges (`BarGloss*Brush`, no gradient across the body), a thin specular rim brightest at the top-left and bottom-right (`BarRimBrush`; in light themes a faint dark outline between the lit corners so the edge stays crisp), a lit hairline between stacked segments (`BarSeparatorBrush`), capsule ends (`SoftCorners.GlassMax`) and a soft colored glow beneath (`BarGlowOpacity` / `BarGlowEffect`: a blurred copy of the bar a few px lower, outside the lens-effected element). Solid maps every token to "nothing drawn".
- **Code-built bars:** `Helpers/GlassBars.Create(fill, width, height, solidRadius, vertical, lens)` builds glow + colored body + glass layer (a sibling over the body) and binds everything as resource references, so a live material switch re-skins bars that are already drawn (checked: Solid -> Glass -> Solid, the round trip is pixel-identical).
- **Stacked bar:** the container is a capsule; `SoftCorners.ClipChild` (new, follows `GlassMax`) clips its square segments to the rounded outline - Solid sets no clip, so its square-ended segments stay exactly as before. One gloss layer spans all segments, so it reads as one glass tube.
- **Lens:** at "Voll" the stacked bar and the daily columns refract their rim (`LensEffect`, Phase 6/7); the 10 px mini bars do not (too small to show it).
- **Debug override `AZB_PRESET`** (Tag/Woche/Monat/Jahr/Alle bis heute... = the saved preset names) starts the dashboard in a multi-day period, because the preset buttons cannot be clicked through UI Automation without activating the window.

**Verification:** Glass Dark at "Reduziert" and "Voll", Glass Light and Nord, a dense year range (4 px columns), grow-in animation frames with the lens on; **Solid vs. the previous commit pixel-compared: the bars are identical** (Klassisch/Dark, Schwebend/Dark, Klassisch/Nord; the only differences left are text rows that another session's `Foreground` fix changed); Solid -> Glass -> Solid live round trip identical in the chart area.

**Follow-ups (user feedback):** the grow-in animations of the mini bars and the daily columns were removed for performance (the hover zoom of the legend rows stays). The glowing glass columns of the daily chart were unreadable with many days, so that chart is now a plain line (points joined day to day, colored markers while the days are wide enough, hover tooltip per day column); `Helpers/GlassBars` was removed with it, the glass bar tokens now serve the stacked bar and the mini bars only.

**Not done / known:** the small legend color swatches stay flat rounded squares; hover and the hover popup were not looked at in Glass (they are unchanged code). **Found on the way, not fixed (existing bug, also on master):** on the Visuell tab project names, durations and headings are white on white in the Light themes, because the selected tab pill's white `Foreground` is inherited by the tab's page (spawned as a separate task).

### Verification checklist (each phase, `dotnet build` / `dotnet run` on this machine)

- [ ] 9 themes × {Solid, Liquid Glass} × {Klassisch, Schwebend} × Glas-Effekte {Aus, Reduziert, Voll}
- [ ] Glass over different desktops: bright white window behind, dark wallpaper, busy photo; text stays readable
- [ ] Window inactive / battery saver / transparency effects off: no broken or unreadable look
- [ ] Maximize, Aero Snap halves, Win11 Snap Layouts: corners, no overflow, min size enforced
- [ ] Sidebar collapse < 850 px, AbsenceView < 800 px, TargetHours < 850 px
- [ ] Resize/move smooth at Voll
- [ ] Remote Desktop: Voll capped, no blank panels
- [ ] High Contrast on: Solid look
- [ ] DPI 100/150/200 %, moving between monitors with different DPI
- [ ] No memory growth after opening/closing 30 editor tabs

---

## 13. Versioning & documentation

- `1.8.1.2` → **`1.9.0.0`** (`Version`, `FileVersion`, `AssemblyVersion` = `1.9.0.0`) in the first commit; no further bumps on this branch. The Minor change moves the settings folder, so verify the existing `Settings.Default.Upgrade()` migration keeps user settings.
- `AGENTS.md`: replace the custom-chrome section (manual corners, `IsChromeFlattened`, "every edge-touching Border needs the flatten trigger") with the new model: DWM backdrop, native corners, material/layout toggles, token table, `GlassPanel` usage, the no-ancestor rule for live blur, shader build script.

## 14. Risks

| Risk | Mitigation |
|---|---|
| WPF + DWM backdrop quirks (resize flashes, inactive fallback, maximize overflow) | Phase 1 spike with explicit exit criterion before any restyling |
| Unknown content behind the window hurts readability | Contrast guard with minimum tint alpha behind text; strong tint for overlays and popups |
| Removing the corner system touches recently fixed maximize/snap code | Re-verify all previously fixed cases (overflow, min size, snap) in the spike; keep `WM_GETMINMAXINFO` unless proven unnecessary |
| Live blur cost during scrolling | Only on a few overlay elements; pause during resize; off at Glas-Effekte Aus |
| ps_3_0 unavailable (RDP/VM) | Capability detection, automatic cap |
| Large `App.xaml` restyle breaks existing performance triggers | One style at a time, keep every `DataTrigger`, compare against Solid + Klassisch after each change |
