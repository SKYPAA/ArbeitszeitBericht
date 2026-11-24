# Windows 98 theme ("Windows 98") - plan and acceptance criteria

Goal: a theme that makes the whole application look like a Windows 98 program: grey 3D "chiseled"
surfaces, square corners, no shadows/glass, navy selection, the navy-gradient title bar, classic
scroll bars, sunken white fields and bitmap-style (unsmoothed) MS Sans Serif text.

## Acceptance criteria

1. **Selectable like any theme.** Einstellungen > Darstellung > Farbschema has a "Windows 98" entry; the
   choice is saved (`ThemeMode = Win98`) and restored on start. `AZB_THEME=Win98` works in Debug builds.
2. **Palette.** Window and panels are 3D face grey `#C0C0C0`, text black, input fields and lists white,
   selection/accent navy `#000080` with white text, disabled text `#808080`, tooltips `#FFFFE1`.
3. **Font.** Every window renders in "Microsoft Sans Serif" (the TrueType MS Sans Serif) with aliased,
   pixel-snapped text (no ClearType/grayscale smoothing), including popups (menus, tooltips, drop-downs).
4. **No modern chrome.** No rounded corners anywhere (borders, pills, cards, rectangles), no drop shadows,
   no glass/backdrop, no window corner rounding by DWM. Glass material and the Schwebend layout are
   ignored while Win98 is active (the saved choices stay untouched, like Glass with transparency off).
5. **Bevels.** Buttons are raised two-level bevels (white/light-grey top-left, black/dark-grey bottom-right)
   that turn sunken when pressed; the default/primary button has the extra black outline. Text boxes,
   combo boxes, date pickers, lists and data grids are sunken white wells. Cards, stat cards, header and
   footer bars and group boxes are raised or etched panels.
6. **Window frame and title bar.** Custom-chromed windows get the thick raised Win98 frame and a navy
   gradient (`#000080` -> `#1084D0`) title bar with white bold title and small grey bevelled caption
   buttons (minimise, maximise, close; close separated by a gap). Dialogs too.
7. **Controls.** Check boxes (white sunken 13 px box, black tick), radio buttons (sunken circle, black dot),
   classic scroll bars (16 px, dithered track, raised thumb and arrow buttons), combo box with raised arrow
   button, classic tabs (raised tab headers, selected one joined to the page), track bar slider (groove +
   raised thumb), segmented progress bar, menus/context menus (grey, raised frame, navy highlight),
   data grid headers as raised buttons and navy row selection.
8. **App-specific surfaces.** Sidebar navigation and the sliding selection pills show the selection the
   Win98 way (navy/sunken, no rounded pill); stat cards, toasts, banners, message boxes follow the same
   rules. Nothing stays unreadable (contrast >= 4.5:1 for normal text).
9. **Other themes are unchanged.** Light/Dark/... and Glass render exactly as before (all Win98 pieces are
   either Win98-only resources or tokens whose non-Win98 value equals the old literal).
10. **Live switch.** Switching to/from Win98 in the settings applies colors, implicit control styles,
    corners, shadows, fonts and frames at once; named styles that views resolved at load time follow after a
    restart, which a toast says.
11. **Quality gates.** Release build has no new warnings, all tests pass, the XAML smoke tests load the
    views with the Win98 resources, version bumped (Minor: new feature), AGENTS.md updated.

## Plan

1. `AppThemeMode.Win98`, `Themes/Win98.xaml` (colors: the standard theme keys), Settings combo entry.
2. `Themes/Win98/Win98Styles.xaml`: Win98 control styles under the SAME keys as `App.xaml` (implicit styles
   and the named ones: `PrimaryButton`, `SecondaryButtonStyle`, `IconButtonStyle`, caption button styles,
   `ViewHeaderBar`, `CardBorderStyle`, ...) plus overrides of the GlassResourceBuilder tokens.
   `App.ApplyTheme` puts it LAST in the merged dictionaries of a separate root dictionary (merged: the
   App.xaml dictionary, theme, glass styles, layout, builder output, Win98) so it wins every lookup, and
   swaps `Application.Resources` back to the plain App.xaml dictionary when another theme is chosen.
3. `Views/RetroBevel` (Decorator): draws the classic bevels (Raised, Sunken, Pressed, Field, Etched, Thin
   raised/sunken, Window) in device pixels.
4. `Helpers/RetroChrome`: while Win98 is active, a class handler on `Loaded` squares every `Border`'s
   corners and every `Rectangle`, removes drop shadows; windows get the aliased MS Sans Serif text and the
   Win98 frame. Original values are kept in an attached property and restored on leaving Win98.
5. Window corners: `WindowBackdropService` asks DWM for square corners and no DWM border in Win98.
6. Title bar: a Win98-only gradient layer + white title through `Retro*` tokens (Collapsed / unchanged in
   every other theme).
7. Sliding pills / nav: new tokens with the old values outside Win98.
8. Check every view with the headless screenshot test (`ThemeScreenshotTests`, `AZB_THEME_SHOTS`) and fix
   what still looks modern.
9. Tests (theme dictionaries load, Win98 keys exist and win, smoke tests in Win98), version, AGENTS.md.

## Status (1.13.0.0)

Implemented as planned. How each criterion was checked:

| # | Criterion | Check |
|---|-----------|-------|
| 1 | Selectable, saved, `AZB_THEME=Win98` | Theme picker entry "Windows 98 (Retro)"; `AppThemeMode.Win98` goes through the existing save/restore and Debug override. |
| 2 | Palette | `Themes/Win98.xaml`; `Win98ThemeTests` (same key set as Light, face colour). |
| 3 | Font | `RetroChrome` sets aliased "Microsoft Sans Serif" on every window; popups (menus, tooltips, drop-downs, calendar) set it in their styles. Screenshots. |
| 4 | No modern chrome | `RetroChrome` squares corners / drops shadows; Glass, Schwebend and shadows forced off (`Win98ThemeTests`); DWM square corners. Screenshots of every view. |
| 5 | Bevels | `RetroBevel` templates; exact marker edges on cards, stat cards, pill tracks, fields. Screenshots. |
| 6 | Frame + title bar | `RetroChrome.UpdateFrame`, `CustomTitleBar` gradient layer, Win98 caption buttons. Screenshots (main window, message box). |
| 7 | Controls | Gallery screenshot (buttons, field, combo + open drop-down, check/radio, track bar, progress bar, date picker, group box, tabs, list view, scroll bar, calendar, context menu). |
| 8 | App surfaces | Sidebar/Settings/preset/palette pills (dithered "pressed" look), stat cards, toast (tooltip-yellow note), message box icons, Office 97 chart palette, equalizer track bars, editor rows. |
| 9 | Other themes unchanged | Light rendered before and after and compared pixel by pixel: identical except where data now loads in the harness and one deliberate fix (the "Soll-Arbeitszeiten pro Wochentag" heading was white, i.e. invisible, in light themes; now `TextBrush`). |
| 10 | Live switch | Root dictionary swap + `RetroChrome.SetActive` walk/restore; toast asks for a restart for the named styles. `LeavingWin98_RestoresTheAppXamlDictionary`. |
| 11 | Quality gates | Release build without new warnings, tests green (except `LiveTrackerTests.FormatDuration(-75)`, which already failed on master: the 1.12.1.1 commit switched to a plain minus without updating the test), version 1.13.0.0, AGENTS.md. |

Known limits / not verified:
- Screenshots come from `RenderTargetBitmap` (software rendering) of DWM-cloaked windows on this machine's DPI. The live window (DWM square corners, frame while resizing/snapping, real popups) was not looked at.
- Named styles resolved by views at load time switch only after a restart (toast says so).
- Windows 98 had no hover feedback; the app keeps a faint hover face (`ControlHoverColor` `#D4D0C8`) where templates use it.
- A few view-specific accents stay as they are, in Win98 colours: the timeline dots of the editor, the absence "Soll-Stunden / Feste Stunden" dot track, the VGA heat map.

## Refinement 1.16.1.3 (compared with a real Windows 98 screenshot)

- Title bar is the exact 18 px caption: gradient flush to the frame (it used to be inset by 2 px inside a 26 px bar),
  16 x 14 caption buttons with a 2 px inset, 8 pt bold title (11 px), 16 px icon unsmoothed and 2 px from the frame.
- **Inactive windows** get the grey caption (#808080 -> #C0C0C0 gradient, #C0C0C0 text) - visible in the screenshot on the
  window behind. Exception to the 4.5:1 contrast rule on purpose: this is how an inactive Windows 98 caption looks.
- The maximize button shows the "restore" glyph while the window is maximized.
- Pressed scroll bar arrows, drop-down buttons and list headers use the flat one-line #808080 edge (`BevelKind.Flat`)
  instead of the thin sunken edge.
- `RetroChrome` sizes `WindowChrome.CaptionHeight` to frame + title bar so the content below the bar is not a drag area.
- Not done (needs a view change or a look at the running app): toolbar grippers, status bar panels as separate sunken
  fields, the dotted focus rectangle on selected list rows, 8 pt body text everywhere (views set their own font sizes).

