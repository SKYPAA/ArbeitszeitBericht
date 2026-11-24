# Frutiger Aero theme ("Frutiger Aero") - plan and acceptance criteria

Goal: a theme that makes the whole application look like a program of the Windows Vista / Windows 7 era in the
"Frutiger Aero" style: a bright sky-and-water canvas with soft light ribbons and bubbles, glossy "gel" surfaces
whose top half carries a white highlight, a real Aero glass window frame and title bar, the silver Aero push
buttons that glow light blue on hover, the light-blue Windows 7 selection boxes, glossy orbs for radio buttons
and message box icons, rounded corners and soft shadows, all in Segoe UI with ClearType.

It is built like the Windows 98 theme (see WIN98_THEME_PLAN.md): a colour dictionary with the standard keys, a
style dictionary merged last that redefines the App.xaml control styles and the GlassResourceBuilder tokens under
the same keys, and a small runtime helper for what resources cannot do (the window frame).

## Design rules

- **Same geometry as App.xaml.** Every Aero template keeps the padding, size and margin of the App.xaml template
  it replaces (only the look changes). The views were laid out for those sizes, and the theme is not checked
  visually by agents (AGENTS.md: no visual checks by agents), so a changed size is a layout risk nobody sees.
  Exceptions are listed in the status table.
- **Readable first.** Text sits on white or pale surfaces; every text/background pair the theme defines reaches
  WCAG 4.5:1 (checked by a test, not by eye). The bright, saturated colours are used for surfaces without text,
  for gloss, for icons and for white text on deep enough fills.
- **No idle cost.** No `Forever` animation, no per-frame callback; the decorative canvas is drawn once per size and
  bitmap-cached; shadows keep the existing `ShowShadows` triggers.
- **Other themes unchanged.** New tokens get exactly their old value in every other theme.

## Acceptance criteria

1. **Selectable like any theme.** Einstellungen > Darstellung > Farbschema has a "Frutiger Aero" entry with its own
   icon (outline + Win98 pixel bitmap); the choice is saved (`ThemeMode = FrutigerAero`) and restored on start;
   `AZB_THEME=FrutigerAero` works in Debug builds.
2. **Palette.** Text deep ink-navy, accent sky/aqua blue, success grass green, warm sun orange/yellow; cards and
   fields white; the window canvas a pale sky. Text contrast >= 4.5:1 for: primary text on window, card, field
   and popup; secondary text on card and window; accent text on card; white text on the selected-pill gel.
3. **Canvas.** The main window's content area shows a sky gradient (light blue at the top, pale aqua, a hint of
   fresh green at the bottom) with soft white light ribbons ("aurora swoosh") and translucent bubbles; dialogs get
   the plain sky gradient. Drawn once per size, cached, no animation.
4. **Aero glass frame and title bar.** Custom-chromed windows get the thick Aero frame (glass on all four sides,
   none when maximized) and a glass title bar with the Vista light streak and a white glow behind the dark title
   text. When Windows can deliver it (Windows 11 backdrop support, "Transparenzeffekte" on, no High Contrast, no
   Remote Desktop) the frame and title bar are real glass (DWM Acrylic shows the desktop blurred through a blue
   tint); otherwise they are painted opaque glass. The edge tracker gets no frame.
5. **Caption buttons.** Windows 7 style: minimise/maximise as joined translucent glass buttons hanging from the top
   edge, close as the wider red glossy button; light glow on hover, darker on press; the pin toggle in the same
   style (blue gel while pinned).
6. **Controls.**
   - Push buttons: the Aero silver gradient (light top half, darker bottom half, grey border); hover = the light
     blue Aero glow with a blue border; pressed = deeper blue. Primary (Speichern/OK) = a glossy aqua-blue gel
     button with white text and a highlight on the top half.
   - Text boxes, combo boxes, date pickers: white fields with the Aero field border (darker top edge), blue border
     on hover/focus and a soft blue focus glow (follows "Schatten").
   - Combo box drop-downs, context menus, tooltips: white-to-pale gradient popups with a steel-blue border,
     rounded corners and a soft shadow; the highlighted item is the Windows 7 selection box (light blue gradient,
     rounded, blue border).
   - Check boxes: glossy white boxes with a deep blue tick; radio buttons: glossy rings with an aqua orb.
   - Scroll bars: Aero style: a pale track, a glossy silver-blue thumb with grip lines that turns blue on hover.
   - Sliders: a recessed glass groove, the filled part a glossy blue gel, an orb thumb.
   - Progress bar: the glossy green Windows 7 progress bar.
   - Tabs (TabControl, dashboard strip, segmented presets): a recessed glass track; the selected item is a glossy
     blue gel pill with white text; hover = the Windows 7 hover box.
   - Data grids: white list with a glossy header row (white to pale blue, separators), rows with the Windows 7
     hover/selection boxes.
   - Group boxes and cards: white glass panes with a light rim and a soft shadow; headings in Aero blue.
7. **App surfaces.** Sidebar, view header/footer bars and the log panel are glass panes (the header/footer bars
   with the two-tone "command bar" gradient); the sliding selection pills use the gel / the Windows 7 selection
   look; stat cards, banners, toasts and message boxes follow the same rules; message box icons are glossy orbs
   (red error, amber warning, blue info/question). Chart bars are glossy gel bars (white highlight on the top
   half, a light rim, a soft glow). The project palette is a vivid Frutiger palette. Icons: see criterion 12. Both layouts (Klassisch / Schwebend) work.
8. **Other themes are unchanged.** Light/Dark/OLED/Win98 and Liquid Glass render exactly as before: every Aero
   piece is either an Aero-only resource / element (Collapsed elsewhere) or a token whose non-Aero value equals the
   old literal (`ShellBackgroundBrush` = `WindowBackgroundBrush`, `TitleBarTextEffect` = none, ...).
9. **Material/glass settings.** While Frutiger Aero is active the saved material (Solid/Liquid Glass) is ignored
   (the theme brings its own glass); the saved choice is kept and Settings > Material & Layout says so. The layout
   and the Schatten/Animationen levels are honoured.
10. **Live switch.** Switching to/from Frutiger Aero (also directly from/to Windows 98) applies colours, implicit
    control styles, the canvas, frame, title bar and glass backdrop at once; named styles that views resolved at
    load time follow after a restart, which the app offers (as for Windows 98).
11. **Quality gates.** Release build without new warnings; all tests pass; new tests: colour dictionary has the
    same keys as Light, Aero styles win while active and leave cleanly (also Win98 <-> Aero), views load and lay
    out with the theme, the contrast pairs of criterion 2, the icon renders in Aero, the palette. Version bumped
    (Minor: new feature), AGENTS.md updated.

## Plan

1. `AppThemeMode.FrutigerAero`, `App.IsAeroTheme`, `Themes/FrutigerAero.xaml` (the standard colour keys), the
   Settings picker entry + `IconKind.ThemeAero` (outline + pixel bitmap), the Settings material note.
2. `App.ApplyTheme`: Aero gets the same separate root dictionary as Win98 with
   `Themes/FrutigerAero/AeroStyles.xaml` merged last; `IsGlassActive` is false in Aero; `IsAeroGlassFrame` says
   whether the DWM glass frame is available; the restart offer covers both style themes.
3. `Themes/FrutigerAero/AeroStyles.xaml`: Aero control templates under the App.xaml keys (implicit and named),
   token overrides (surfaces, rims, pills, fields, popups, chart bar gloss, SystemColors), `AeroVisibility`.
4. Window glass: `WindowBackdropService` requests Acrylic for Aero windows when `IsAeroGlassFrame`; the window
   roots paint `ShellBackgroundBrush` (Transparent in Aero) and an Aero-only `Views/AeroBackdrop` paints the content
   area; `CustomTitleBar` gets an Aero glass layer and `TitleBarTextEffect`; `Helpers/AeroChrome` draws the
   frame (per size, glass or opaque) and restores it when the theme is left.
5. Code paths that pick colours themselves: `ProjectColors` (Aero palette), `CustomMessageBox` (glossy orb icons),
   `Views/Icon` (gel rendering), toast.
6. Tests, build, AGENTS.md, version 1.15.0.0, the status table below.

## Status (1.15.0.0)

Implemented as planned. How each criterion was checked (no visual check by agents, see AGENTS.md):

| # | Criterion | Check |
|---|-----------|-------|
| 1 | Selectable, saved, `AZB_THEME=FrutigerAero` | Picker entry "Frutiger Aero" with `IconKind.ThemeAero` (outline + pixel bitmap, covered by `IconCatalogTests` / `RetroIconTests`); `AppThemeMode.FrutigerAero` goes through the existing save/restore and Debug override. |
| 2 | Palette, contrast | `Themes/FrutigerAero.xaml`; `FrutigerAeroThemeTests.AeroColours_AreReadable` (all pairs >= 4.5:1; it caught the hover gel at 4.49 and accent text on the selection box at 4.0, both fixed). |
| 3 | Canvas | `Views/AeroBackdrop` (drawn once per size, `BitmapCache`); drawn into an in-memory drawing by `IconsAndBackdrop_DrawInTheAeroTheme`. |
| 4 | Glass frame and title bar | `App.IsAeroGlassFrame`, `WindowBackdropService` (Acrylic), `ShellBackgroundBrush` + `AeroBackdrop` in every window, `CustomTitleBar` glass layer + `TitleBarTextEffect`, `Helpers/AeroChrome` frame. Token test: `AeroTitleBarBrush` is the glass or the solid variant. Not looked at in a live window. |
| 5 | Caption buttons | `CaptionButtonStyle`/`Min`/`Max`/`Close`/`PinButtonStyle` in `AeroStyles.xaml`, same 28 px height budget as App.xaml. |
| 6 | Controls | `AeroStyles.xaml`; every template keeps the App.xaml geometry (exceptions below); views load and lay out with it (`ViewsLoadAndLayOutWithTheAeroTheme`, also constructs `MainWindow`). |
| 7 | App surfaces | Tokens (`GlassSurface*`, `NavIndicator*`, `SelectedPill*`, `SidebarSurfaceBrush`, `Bar*`/`BarTubeRadius`), `ProjectColors.AeroPaletteHex` (`ProjectColors_UseTheAeroPaletteOnlyInAero`), `Icon.RenderAero`. Both layouts: layout keys untouched. |
| 8 | Other themes unchanged | `NewTokens_KeepTheirOldValueInOtherThemes` (Light, Dark, Win98); the whole existing suite still passes. |
| 9 | Material ignored, layout/shadows honoured | `AeroStyles_WinOverAppXaml_IgnoreMaterial_HonourLayoutAndShadows`; Settings note bound to `AeroVisibility`. |
| 10 | Live switch, also Win98 <-> Aero | `SwitchingBetweenStyleThemes_SwapsDictionariesAndChromeCleanly`; `SetThemeMode` offers the restart whenever the style dictionary changes. |
| 11 | Quality gates | Release build without new warnings, all tests pass, version 1.15.0.0, AGENTS.md. |

Deliberate geometry exceptions: scroll bars are 12 px wide (App.xaml 8) so the glossy thumb with grip lines reads; caption buttons
are 20 px high plus an 8 px bottom margin (App.xaml 24 + 2 + 2), 27 px (close 46 px) wide; tab items always have a 1 px border
(Solid themes: `SelectedPillRimThickness` = 0), so they are 2 px larger; the glass window frame takes 6 DIP on each side of a
restored window; popups (combo drop-down, calendar, tooltip, menus) carry a 6-8 px margin for their shadow, so near the right or
bottom screen edge WPF places them that much further in.

Independent review (before release) found and fixed:
- Save buttons of views still holding the App.xaml `PrimaryButton` were white on white after a live switch: the `PrimaryButton*`
  tokens are no longer overridden.
- Hover/pressed of the implicit button and toggle button replaced a local `Background` (colour swatches, heatmap mode buttons):
  the states now set the control's own properties, like App.xaml.
- After leaving Aero without a restart, stale named Aero styles showed light surfaces under the new theme's text: every Aero
  brush/effect is now a DynamicResource, so a stale control falls back to transparent.
- Focus glow on borderless text boxes (editor project field) lit up the glyphs: no glow when `BorderThickness` is 0; read-only
  boxes keep their own background.
- Title glow and caption glyph outlines now follow "Schatten".
- The glass state is cached per `ApplyTheme` (`App.AeroGlassFrameInEffect`) and read from there by the frame, title bar and DWM
  backdrop; a Remote Desktop connect re-applies the theme (`SessionSwitch`).
- The error orb used a filled glyph: a white cross now.
- Accent colours were below 4.5:1 on the top of the sky canvas: sky lightened, success/warning darkened, every sky stop pinned by
  the contrast test.
- Icons on tab pages that were not shown during a theme switch kept their old drawing: an icon redraws on `Loaded` when it was
  drawn for another icon set (also fixes the same gap for Windows 98).

Known limits / not verified:
- Nothing was looked at on screen: colours, gloss, the canvas and the real glass frame are checked by tests and review only. The user's
  own `ThemeScreenshotTests` run (`AZB_THEME_SHOTS_THEME=FrutigerAero`) and a look at a live window are the next step.
- `RenderTargetBitmap` screenshots cannot show the DWM glass (frame/title bar appear in the opaque `CompositionTarget` colour there).
- Named styles resolved by views at load time switch only after a restart (offered, as for Windows 98).
- No hover fades (Windows 7 faded its hover glow in): every state change is instant, like the rest of the app.

## Own icon set (1.16.1.0)

12. **Icons.** The theme has its own icon set, `Helpers/AeroIcons`: one full-colour Windows Vista / 7 style
    illustration per `IconKind` on the 24 x 24 grid (glossy orbs for Add/Check/Play/Info/Help/Error, the yellow
    warning triangle, white paper, silver metal, a yellow folder, a blue globe, a red-roofed house for Feierabend,
    a coffee cup for Pause, ...), built from layers (path + paint + outline) and cached as frozen `Drawing`s.
    Three styles (`AeroIcons.StyleOf`): **Glyph** (Close, Minimize, Maximize, Resize, Grip, chevrons, Smooth,
    Step - window/control chrome stays the monochrome gel of `Icon.RenderAero` in the text colour), **Tinted** (the
    six absence categories: the modern outline as a gel in the caller's `Fill`, so the category colour coding
    survives) and **Illustrated** (everything else: own colours, `Fill` ignored, as in Vista). A disabled icon
    (`IsEnabled` false) is drawn grey and half transparent. The message box and the toast drop their tinted badge
    in Aero and show the status icon itself (36 / 22 px). Tests: `AeroIconTests` (every kind covered, inside the
    grid, no duplicates except the documented aliases, tint/disabled behaviour). To look at the set:
    `AZB_AERO_ICON_SHEET=<file>.png dotnet test ArbeitszeitBericht.Tests -c Release --filter AeroIconTests`
    (renders without opening a window). **A new `IconKind` needs an Aero entry too** (or an entry in the glyph list).

## Caption buttons (1.16.1.1)

Reworked to match Windows 7 exactly: minimise, maximise and close form one group hanging from the top edge (no top edge, 26 / 27 / 47 x 20 DIP, neighbours overlap by 1 px so every separator is 1 px, rounded only at the two outer bottom corners, a white inner rim). Glass min/max with a light upper half and the frame showing through the lower half; hover = bright blue lower half with a glow rising from the bottom edge; close = red gel with an orange glow (brighter on hover). The glyphs are the Windows 7 ones - white with a 1 px dark outline on whole pixels, restore glyph while maximized - drawn by the template from `AeroChrome.Glyph`; the modern Icon content of the buttons is not shown in Aero. A dialog without minimise/maximise gets a close button rounded at both corners. Pin stays a separate glass button of the same make.

1.16.1.2: the glass frame has no top side any more (the title bar is the top frame in Windows 7), so the caption group hangs straight from the window's top edge instead of below a 6 DIP band.

## Windows 7 app look (1.16.2.0)

Modelled on real Windows 7 windows (Windows-Fotoanzeige, WordPad), on request:

- **Content:** the sky canvas with ribbons and bubbles is gone; `Views/AeroBackdrop` paints the plain light window face (`CanvasStops` #F4F7FB -> #E9EFF7; `WindowBackgroundColor` #EEF3F9). The `Decorated` variant for dialogs was removed (every window uses the same face).
- **Etched client edge:** frame glass -> 1 px white line (drawn by the frame along its inner edge, and by the title bar's bottom line) -> 1 px dark grey-blue line (`AeroBackdrop.ClientEdgeColor`) -> content. Maximized: only the top edge.
- **Frame:** 8 DIP on the sides and the bottom (no top side), drawn per window size: the glass gradient over the whole height (light blue at the top, matching the title bar, deeper blue at the bottom), three broad diagonal streaks, a light line one pixel inside the outer edge; the outer edge itself is the DWM border, coloured dark (#2E3F55). Translucent over Acrylic when Windows allows it, painted otherwise (unchanged rule).
- **Layout:** always Klassisch while the theme is active (`App.EffectiveLayoutMode`), like Windows 98 - Windows 7 apps had no floating panes; the saved layout is kept. Command bars, status bars and the sidebar keep their earlier Aero look.
