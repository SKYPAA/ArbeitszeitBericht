using System.Windows.Media;

namespace ArbeitszeitBericht.Helpers
{
    /// <summary>
    /// Every icon of the app, by meaning. One entry per thing: the same action or object looks the
    /// same in every view. Draw an icon with <c>&lt;views:Icon Kind="Edit"/&gt;</c> (it scales to
    /// whatever size or font size it sits in and takes the surrounding text color) or, from code, put
    /// <see cref="Icons.Get"/> into a <c>Path.Data</c>. Add a new meaning here, never a copy of an
    /// existing one under another name or as an emoji / Unicode glyph in a string.
    /// </summary>
    public enum IconKind
    {
        /// <summary>Close, dismiss, clear a field or a tab</summary>
        Close,
        Minimize,
        Maximize,
        /// <summary>Add, insert, new</summary>
        Add,
        /// <summary>Edit (pen)</summary>
        Edit,
        /// <summary>Delete, remove (trash)</summary>
        Delete,
        /// <summary>Done, success, selected</summary>
        Check,
        Search,
        Refresh,
        Undo,
        Redo,
        Copy,
        /// <summary>Open in the browser</summary>
        Globe,
        /// <summary>Open somewhere else (editor, window)</summary>
        OpenExternal,
        /// <summary>Placeholder while a window edge is dragged</summary>
        Resize,
        Grip,
        ChevronLeft,
        ChevronRight,
        Play,
        /// <summary>Change the project</summary>
        SwitchProject,
        /// <summary>Pause / Pausen (cup)</summary>
        Break,
        /// <summary>Feierabend (end of the working day)</summary>
        Finish,
        /// <summary>Public holiday (Feiertag)</summary>
        Flag,
        /// <summary>Information</summary>
        Info,
        /// <summary>Warning (triangle)</summary>
        Warning,
        /// <summary>Error</summary>
        Error,
        /// <summary>Question, help</summary>
        Help,
        Dashboard,
        Calendar,
        Projects,
        Clock,
        Settings,
        Database,
        Backup,
        Restore,
        Optimize,
        HeatMap,
        /// <summary>No entries</summary>
        EmptyDay,
        Overtime,
        /// <summary>Arbeitsrahmen</summary>
        WorkWindow,
        /// <summary>Soft transition (heatmap)</summary>
        Smooth,
        /// <summary>Hard threshold step (heatmap)</summary>
        Step,
        AbsenceVacation,
        AbsenceSchool,
        AbsenceSick,
        AbsenceTimeOff,
        AbsenceHoliday,
        AbsenceOther,
        ThemeSystem,
        ThemeLight,
        ThemeDark,
        ThemeNord,
        ThemeMidnight,
        ThemeEmerald,
        ThemeSunset,
        ThemeCrimson,
        ThemeAmethyst,
        /// <summary>The "Windows 98" theme: a classic window with a thick title bar.</summary>
        ThemeWin98,
    }

    public static class Icons
    {
        // Material Design Icons outlines on a 24 x 24 grid (Apache 2.0); the few drawn by hand use the same grid.
        private static readonly Dictionary<IconKind, string> Paths = new()
        {
            [IconKind.Close] = "M19,6.41L17.59,5L12,10.59L6.41,5L5,6.41L10.59,12L5,17.59L6.41,19L12,13.41L17.59,19L19,17.59L13.41,12L19,6.41Z",
            [IconKind.Minimize] = "M19,13H5V11H19V13Z",
            [IconKind.Maximize] = "M4,4H20V20H4V4M6,6V18H18V6H6Z",
            [IconKind.Add] = "M19,13H13V19H11V13H5V11H11V5H13V11H19V13Z",
            [IconKind.Edit] = "M20.71,7.04C21.1,6.65 21.1,6 20.71,5.63L18.37,3.29C18,2.9 17.35,2.9 16.96,3.29L15.12,5.12L18.88,8.88M3,17.25V21H6.75L17.81,9.93L14.07,6.19L3,17.25Z",
            [IconKind.Delete] = "M19,4H15.5L14.5,3H9.5L8.5,4H5V6H19M6,19A2,2 0 0,0 8,21H16A2,2 0 0,0 18,19V7H6V19Z",
            [IconKind.Check] = "M21,7L9,19L3.5,13.5L4.91,12.09L9,16.17L19.59,5.59L21,7Z",
            [IconKind.Search] = "M9.5,3A6.5,6.5 0 0,1 16,9.5C16,11.11 15.41,12.59 14.44,13.73L14.71,14H15.5L20.5,19L19,20.5L14,15.5V14.71L13.73,14.44C12.59,15.41 11.11,16 9.5,16A6.5,6.5 0 0,1 3,9.5A6.5,6.5 0 0,1 9.5,3M9.5,5C7,5 5,7 5,9.5C5,12 7,14 9.5,14C12,14 14,12 14,9.5C14,7 12,5 9.5,5Z",
            [IconKind.Refresh] = "M17.65,6.35C16.2,4.9 14.21,4 12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20C15.73,20 18.84,17.45 19.73,14H17.65C16.83,16.33 14.61,18 12,18A6,6 0 0,1 6,12A6,6 0 0,1 12,6C13.66,6 15.14,6.69 16.22,7.78L13,11H20V4L17.65,6.35Z",
            [IconKind.Undo] = "M12.5,8C9.85,8 7.45,9 5.6,10.6L2,7V16H11L7.38,12.38C8.77,11.22 10.54,10.5 12.5,10.5C16.04,10.5 19.05,12.81 20.1,16L22.47,15.22C21.08,11.03 17.15,8 12.5,8Z",
            [IconKind.Redo] = "M18.4,10.6C16.55,9 14.15,8 11.5,8C6.85,8 2.92,11.03 1.54,15.22L3.9,16C4.95,12.81 7.95,10.5 11.5,10.5C13.45,10.5 15.23,11.22 16.62,12.38L13,16H22V7L18.4,10.6Z",
            [IconKind.Copy] = "M19,21H8V7H19M19,5H8A2,2 0 0,0 6,7V21A2,2 0 0,0 8,23H19A2,2 0 0,0 21,21V7A2,2 0 0,0 19,5M16,1H4A2,2 0 0,0 2,3V17H4V3H16V1Z",
            [IconKind.Globe] = "M16.36,14C16.44,13.34 16.5,12.68 16.5,12C16.5,11.32 16.44,10.66 16.36,10H19.74C19.9,10.64 20,11.31 20,12C20,12.69 19.9,13.36 19.74,14M14.59,19.56C15.19,18.45 15.65,17.25 15.97,16H18.92C17.96,17.65 16.43,18.93 14.59,19.56M14.34,14H9.66C9.56,13.34 9.5,12.68 9.5,12C9.5,11.32 9.56,10.65 9.66,10H14.34C14.43,10.65 14.5,11.32 14.5,12C14.5,12.68 14.43,13.34 14.34,14M12,19.96C11.17,18.76 10.5,17.43 10.09,16H13.91C13.5,17.43 12.83,18.76 12,19.96M8,8H5.08C6.03,6.34 7.57,5.06 9.4,4.44C8.8,5.55 8.35,6.75 8,8M5.08,16H8C8.35,17.25 8.8,18.45 9.4,19.56C7.57,18.93 6.03,17.65 5.08,16M4.26,14C4.1,13.36 4,12.69 4,12C4,11.31 4.1,10.64 4.26,10H7.64C7.56,10.66 7.5,11.32 7.5,12C7.5,12.68 7.56,13.34 7.64,14M12,4.03C12.83,5.23 13.5,6.57 13.91,8H10.09C10.5,6.57 11.17,5.23 12,4.03M18.92,8H15.97C15.65,6.75 15.19,5.55 14.59,4.44C16.43,5.07 17.96,6.34 18.92,8M12,2C6.47,2 2,6.5 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2Z",
            [IconKind.OpenExternal] = "M14,3V5H17.59L7.76,14.83L9.17,16.24L19,6.41V10H21V3M19,19H5V5H12V3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V12H19V19Z",
            [IconKind.Resize] = "M22,3H14V5H18.59L13.76,9.83L15.17,11.24L20,6.41V11H22V3M11.24,15.17L9.83,13.76L5,18.59V14H3V22H11V20H6.41L11.24,15.17Z",
            [IconKind.Grip] = "M8,3H11V6H8V3M13,3H16V6H13V3M8,10.5H11V13.5H8V10.5M13,10.5H16V13.5H13V10.5M8,18H11V21H8V18M13,18H16V21H13V18Z",
            [IconKind.ChevronLeft] = "M15.41,16.58L10.83,12L15.41,7.41L14,6L8,12L14,18L15.41,16.58Z",
            [IconKind.ChevronRight] = "M8.59,16.58L13.17,12L8.59,7.41L10,6L16,12L10,18L8.59,16.58Z",
            [IconKind.Play] = "M8,5.14V19.14L19,12.14L8,5.14Z",
            [IconKind.SwitchProject] = "M21,9L17,5V8H10V10H17V13M7,11L3,15L7,18V16H14V14H7V11Z",
            [IconKind.Break] = "M2,21H20V19H2M20,8H18V5H20M20,3H4V13A4,4 0 0,0 8,17H14A4,4 0 0,0 18,13V10H20A2,2 0 0,0 22,8V5C22,3.89 21.1,3 20,3M16,13A2,2 0 0,1 14,15H8A2,2 0 0,1 6,13V5H16Z",
            [IconKind.Finish] = "M10,20V14H14V20H19V12H22L12,3L2,12H5V20H10Z",
            [IconKind.Flag] = "M14.4,6L14,4H5V21H7V14H12.6L13,16H20V6H14.4Z",
            [IconKind.Info] = "M11,9H13V7H11M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,17H13V11H11V17Z",
            [IconKind.Warning] = "M12,2L1,21H23M12,6L19.53,19H4.47M11,10V14H13V10M11,16V18H13V16",
            [IconKind.Error] = "M12,2C6.47,2 2,6.47 2,12C2,17.53 6.47,22 12,22C17.53,22 22,17.53 22,12C22,6.47 17.53,2 12,2M13,17H11V15H13V17M13,13H11V7H13V13Z",
            [IconKind.Help] = "M11,18H13V16H11V18M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,6A4,4 0 0,0 8,10H10A2,2 0 0,1 12,8A2,2 0 0,1 14,10C14,12 11,11.75 11,15H13C13,12.75 16,12.5 16,10A4,4 0 0,0 12,6Z",
            [IconKind.Dashboard] = "M19,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3M9,17H7V10H9V17M13,17H11V7H13V17M17,17H15V12H17V17Z",
            [IconKind.Calendar] = "M19,4H18V2H16V4H8V2H6V4H5C3.89,4 3,4.9 3,6V20A2,2 0 0,0 5,22H19A2,2 0 0,0 21,20V6A2,2 0 0,0 19,4M19,20H5V10H19V20M19,8H5V6H19V8Z",
            [IconKind.Projects] = "M19,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3M19,19H5V7H19V19M17,10H7V12H17V10M14,14H7V16H14V14Z",
            [IconKind.Clock] = "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4M12.5,7V12.25L17,14.92L16.25,16.15L11,13V7H12.5Z",
            [IconKind.Settings] = "M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37C21.73,9.22 21.78,8.95 21.66,8.73L19.66,5.27C19.54,5.05 19.27,4.96 19.05,5.05L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42C14.46,2.18 14.25,2 14,2H10C9.75,2 9.54,2.18 9.5,2.42L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05C4.73,4.96 4.46,5.05 4.34,5.27L2.34,8.73C2.21,8.95 2.27,9.22 2.46,9.37L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.46,14.63C2.27,14.78 2.21,15.05 2.34,15.27L4.34,18.73C4.46,18.95 4.73,19.03 4.95,18.95L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58C9.54,21.82 9.75,22 10,22H14C14.25,22 14.46,21.82 14.5,21.58L14.87,18.93C15.5,18.68 16.04,18.34 16.56,17.94L19.05,18.95C19.27,19.03 19.54,18.95 19.66,18.73L21.66,15.27C21.78,15.05 21.73,14.78 21.54,14.63L19.43,12.97Z",
            [IconKind.Database] = "M12,3C7.58,3 4,4.79 4,7V17C4,19.21 7.58,21 12,21C16.42,21 20,19.21 20,17V7C20,4.79 16.42,3 12,3M18,9C17.08,9.75 14.73,10.3 12,10.3C9.27,10.3 6.92,9.75 6,9V7.53C7.23,8.4 9.47,9 12,9C14.53,9 16.77,8.4 18,7.53V9M18,13C17.08,13.75 14.73,14.3 12,14.3C9.27,14.3 6.92,13.75 6,13V11.53C7.23,12.4 9.47,13 12,13C14.53,13 16.77,12.4 18,11.53V13M18,17C17.08,17.75 14.73,18.3 12,18.3C9.27,18.3 6.92,17.75 6,17V15.53C7.23,16.4 9.47,17 12,17C14.53,17 16.77,16.4 18,15.53V17Z",
            [IconKind.Backup] = "M14,2H6A2,2 0 0,0 4,4V20A2,2 0 0,0 6,22H18A2,2 0 0,0 20,20V8L14,2M12,19L8,15H11V10H13V15H16L12,19M13,9V3.5L18.5,9H13Z",
            [IconKind.Restore] = "M12,3A9,9 0 0,0 3,12H0L4,16L8,12H5A7,7 0 0,1 12,5A7,7 0 0,1 19,12A7,7 0 0,1 12,19C10.5,19 9.09,18.5 7.94,17.7L6.5,19.14C8.04,20.3 9.94,21 12,21A9,9 0 0,0 21,12A9,9 0 0,0 12,3M14,12A2,2 0 0,0 12,10A2,2 0 0,0 10,12A2,2 0 0,0 12,14A2,2 0 0,0 14,12Z",
            [IconKind.Optimize] = "M19.36,2.72L20.78,4.14L15.06,9.85C16.13,11.39 16.28,13.24 15.38,14.44L9.06,8.12C10.26,7.22 12.11,7.37 13.65,8.44L19.36,2.72M5.93,17.57C3.92,15.56 2.69,13.16 2.35,10.92L7.23,8.83L14.67,16.27L12.58,21.15C10.34,20.81 7.94,19.58 5.93,17.57Z",
            [IconKind.HeatMap] = "M19,3H5C3.89,3 3,3.89 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3M19,19H5V5H19V19M17,17H7V15H17V17M17,13H7V11H17V13M17,9H7V7H17V9Z",
            [IconKind.EmptyDay] = "M19,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.89 20.1,3 19,3M19,19H5V8H19V19M12,10A2.5,2.5 0 0,1 14.5,12.5A2.5,2.5 0 0,1 12,15A2.5,2.5 0 0,1 9.5,12.5A2.5,2.5 0 0,1 12,10Z",
            [IconKind.Overtime] = "M11.5,2H19L15,11H20L10,22V13H5L11.5,2Z",
            [IconKind.WorkWindow] = "M12,2A7,7 0 0,0 5,9C5,11.38 6.19,13.47 8,14.74V17A1,1 0 0,0 9,18H15A1,1 0 0,0 16,17V14.74C17.81,13.47 19,11.38 19,9A7,7 0 0,0 12,2M9,21V20H15V21A1,1 0 0,1 14,22H10A1,1 0 0,1 9,21M12,4A5,5 0 0,1 17,9C17,11.05 15.76,12.8 14,13.58V16H10V13.58C8.24,12.8 7,11.05 7,9A5,5 0 0,1 12,4Z",
            [IconKind.Smooth] = "M3,18C9,18 9,6 15,6H21V9H15C11,9 12,21 3,21V18Z",
            [IconKind.Step] = "M3,21V15H8V10H13V5H21V8H16V13H11V18H6V21H3Z",
            [IconKind.AbsenceVacation] = "M21,16V14L13,9V3.5A1.5,1.5 0 0,0 11.5,2A1.5,1.5 0 0,0 10,3.5V9L2,14V16L10,13.5V19L8,20.5V22L11.5,21L15,22V20.5L13,19V13.5L21,16Z",
            [IconKind.AbsenceSchool] = "M12,3L1,9L12,15L21,10.09V17H23V9M5,13.18V17.18L12,21L19,17.18V13.18L12,17L5,13.18Z",
            [IconKind.AbsenceSick] = "M19,3H5C3.89,3 3,3.9 3,5V19A2,2 0 0,0 5,21H19A2,2 0 0,0 21,19V5C21,3.9 20.1,3 19,3M18,14H14V18H10V14H6V10H10V6H14V10H18V14Z",
            [IconKind.AbsenceTimeOff] = "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4M12.5,7V12.25L17,14.92L16.25,16.15L11,13V7H12.5Z",
            [IconKind.AbsenceHoliday] = "M14.4,6L14,4H5V21H7V14H12.6L13,16H20V6H14.4Z",
            [IconKind.AbsenceOther] = "M16,12A2,2 0 0,1 18,10A2,2 0 0,1 20,12A2,2 0 0,1 18,14A2,2 0 0,1 16,12M10,12A2,2 0 0,1 12,10A2,2 0 0,1 14,12A2,2 0 0,1 12,14A2,2 0 0,1 10,12M4,12A2,2 0 0,1 6,10A2,2 0 0,1 8,12A2,2 0 0,1 6,14A2,2 0 0,1 4,12Z",
            [IconKind.ThemeSystem] = "M4,6H20V16H4M20,18A2,2 0 0,0 22,16V6C22,4.89 21.1,4 20,4H4C2.89,4 2,4.89 2,6V16A2,2 0 0,0 4,18H0V20H24V18H20Z",
            [IconKind.ThemeLight] = "M12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9M12,2L14.39,5.42C13.65,5.15 12.84,5 12,5C11.16,5 10.35,5.15 9.61,5.42L12,2M3.34,7L7.5,6.65C6.9,7.4 6.45,8.27 6.18,9.23L3.34,7M20.66,7L17.82,9.23C17.55,8.27 17.1,7.4 16.5,6.65L20.66,7M12,22L9.61,18.58C10.35,18.85 11.16,19 12,19C12.84,19 13.65,18.85 14.39,18.58L12,22M3.34,17L6.18,14.77C6.45,15.73 6.9,16.6 7.5,17.35L3.34,17M20.66,17L16.5,17.35C17.1,16.6 17.55,15.73 17.82,14.77L20.66,17Z",
            [IconKind.ThemeDark] = "M12.3,2A10,10 0 0,0 2,12.3A10,10 0 0,0 12,22A10,10 0 0,0 22,12C22,11.2 21.9,10.4 21.7,9.7C20.7,11.7 18.7,13 16.4,13A6.4,6.4 0 0,1 10,6.6C10,4.3 11.3,2.3 13.3,1.3C12.9,1.1 12.6,1 12.3,2Z",
            [IconKind.ThemeNord] = "M20.79,13.95L18.46,14.57L16.5,13.44V10.56L18.46,9.43L20.79,10.05L21.31,8.12L19.54,7.65L20,5.88L18.07,5.36L17.45,7.69L15.5,8.82L13,7.38V5.12L14.71,3.41L13.29,2L12,3.29L10.71,2L9.29,3.41L11,5.12V7.38L8.5,8.82L6.55,7.69L5.93,5.36L4,5.88L4.47,7.65L2.7,8.12L3.22,10.05L5.55,9.43L7.5,10.56V13.44L5.55,14.57L3.22,13.95L2.7,15.88L4.47,16.35L4,18.12L5.93,18.64L6.55,16.31L8.5,15.18L11,16.62V18.88L9.29,20.59L10.71,22L12,20.71L13.29,22L14.71,20.59L13,18.88V16.62L15.5,15.18L17.45,16.31L18.07,18.64L20,18.12L19.54,16.35L21.31,15.88L20.79,13.95M9.5,10.56L12,9.11L14.5,10.56V13.44L12,14.89L9.5,13.44V10.56Z",
            [IconKind.ThemeMidnight] = "M12,2L14.5,8.5L21,9.5L16.5,14L18,20.5L12,17L6,20.5L7.5,14L3,9.5L9.5,8.5L12,2Z",
            [IconKind.ThemeEmerald] = "M17,8C8,10 5,16 5,16C5,16 7,20 12,20C17,20 19,16 19,16C19,16 18,12 17,8Z",
            [IconKind.ThemeSunset] = "M12,4A6,6 0 0,1 18,10C18,12.5 16.5,14.6 14.5,15.5H9.5C7.5,14.6 6,12.5 6,10A6,6 0 0,1 12,4M3,19H21V21H3V19Z",
            [IconKind.ThemeCrimson] = "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,18A6,6 0 0,1 6,12C6,8.69 8.69,6 12,6A6,6 0 0,1 18,12A6,6 0 0,1 12,18Z",
            [IconKind.ThemeAmethyst] = "M12,2L14.39,8.26L21,9.7L16,14.14L17.47,20.66L12,17.25L6.53,20.66L8,14.14L3,9.7L9.61,8.26L12,2Z",
            [IconKind.ThemeWin98] = "M2,3H22V21H2V3Z M4,9V19H20V9H4Z M15,4.5V7.5H16.5V4.5H15Z M17.5,4.5V7.5H19V4.5H17.5Z M6,11V13H13V11H6Z M6,15V17H11V15H6Z",
        };

        private static readonly Dictionary<IconKind, Geometry> Cache = new();

        /// <summary>The frozen geometry of an icon (shared; never modify it).</summary>
        public static Geometry Get(IconKind kind)
        {
            lock (Cache)
            {
                if (!Cache.TryGetValue(kind, out var geometry))
                {
                    geometry = Geometry.Parse(Paths[kind]);
                    geometry.Freeze();
                    Cache[kind] = geometry;
                }
                return geometry;
            }
        }

        public static IEnumerable<IconKind> All => Paths.Keys;
    }
}
