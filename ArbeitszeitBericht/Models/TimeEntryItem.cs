using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ArbeitszeitBericht.Models
{
    public class TimeEntryItem : INotifyPropertyChanged
    {
        private string _time = string.Empty;
        private string _project = string.Empty;
        private string _durationText = string.Empty;
        private string _validationError = string.Empty;
        private bool _isValid = true;
        private bool _isDurationWarning = false;
        private bool _isDeletedProject = false;
        private double _activityFraction = 0.0;
        private long _activityKeyCount = 0;
        private double _activityRatePerMinute = 0.0;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Time
        {
            get => this._time;
            set
            {
                if (this._time != value)
                {
                    this._time = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.FormattedTime));
                }
            }
        }

        public string Project
        {
            get => this._project;
            set
            {
                if (this._project != value)
                {
                    this._project = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.IsPause));
                    this.OnPropertyChanged(nameof(this.IsFeierabend));
                    this.OnPropertyChanged(nameof(this.IsNormalProject));
                    this.OnPropertyChanged(nameof(this.WarningBadgeTooltip));
                }
            }
        }

        public string DurationText
        {
            get => this._durationText;
            set
            {
                if (this._durationText != value)
                {
                    this._durationText = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.ShowDuration));
                    this.OnPropertyChanged(nameof(this.IsCopyableDuration));
                }
            }
        }

        public string ValidationError
        {
            get => this._validationError;
            set
            {
                if (this._validationError != value)
                {
                    this._validationError = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.HasError));
                    this.OnPropertyChanged(nameof(this.HasWarningBadge));
                    this.OnPropertyChanged(nameof(this.WarningBadgeTooltip));
                }
            }
        }

        public bool IsValid
        {
            get => this._isValid;
            set
            {
                if (this._isValid != value)
                {
                    this._isValid = value;
                    this.OnPropertyChanged();
                }
            }
        }

        public bool IsDurationWarning
        {
            get => this._isDurationWarning;
            set
            {
                if (this._isDurationWarning != value)
                {
                    this._isDurationWarning = value;
                    this.OnPropertyChanged();
                }
            }
        }

        // Set when this row's Project no longer exists in Project Management (the project
        // was deleted there). Kept separate from ValidationError/IsValid on purpose: those
        // two are reset on every keystroke by TextEditorControl.UpdateDurationsAndValidation
        // and drive whether a row's duration is computed, whereas this is a standing notice
        // that should survive edits to other rows and never block duration calculation.
        public bool IsDeletedProject
        {
            get => this._isDeletedProject;
            set
            {
                if (this._isDeletedProject != value)
                {
                    this._isDeletedProject = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.HasWarningBadge));
                    this.OnPropertyChanged(nameof(this.WarningBadgeTooltip));
                }
            }
        }

        public bool HasError => !string.IsNullOrEmpty(this.ValidationError);

        // Drives the existing per-row "!" warning badge: shown for a time-validation error
        // (as before) or now also when this row's project has been deleted.
        public bool HasWarningBadge => this.HasError || this.IsDeletedProject;

        public string WarningBadgeTooltip => this.HasError
            ? this.ValidationError
            : (this.IsDeletedProject ? $"Das Projekt '{this.Project}' wurde gelöscht." : string.Empty);

        // Optional "Aktivitäts-Zeitleiste" (see KeystrokeActivityService, TextEditorControl):
        // this row's keystrokes-per-minute rate for its interval, normalized 0..1 against the
        // busiest interval in the currently loaded day (0 = no data or the lowest activity
        // that day, 1 = the day's most active interval). Computed and assigned by
        // TextEditorControl.LoadActivityData - never persisted itself, only the raw per-minute
        // counts behind it are (DatabaseService.KeystrokeActivity). Left at 0 for rows with no
        // parseable time. The trailing "Aktiv"/"Ende" row (no following entry) still gets a
        // rate: LoadActivityData uses "now" as its open interval end when viewing today, or a
        // fixed 15-minute window for any other day.
        public double ActivityFraction
        {
            get => this._activityFraction;
            set
            {
                value = Math.Clamp(value, 0.0, 1.0);
                if (this._activityFraction != value)
                {
                    this._activityFraction = value;
                    this.OnPropertyChanged();
                    this.OnPropertyChanged(nameof(this.HasActivityData));
                }
            }
        }

        public bool HasActivityData => this._activityFraction > 0.0;

        // Raw numbers behind ActivityFraction, kept only so the hover popup (see
        // TextEditorControl.ActivityBar_MouseEnter) can show real, human-meaningful figures
        // ("42 Tastenanschläge, 2.1/Min") instead of just the normalized 0..1 bar height. Same
        // lifecycle as ActivityFraction: set alongside it in LoadActivityData/ClearActivityData,
        // never persisted themselves.
        public long ActivityKeyCount
        {
            get => this._activityKeyCount;
            set
            {
                if (this._activityKeyCount != value)
                {
                    this._activityKeyCount = value;
                    this.OnPropertyChanged();
                }
            }
        }

        public double ActivityRatePerMinute
        {
            get => this._activityRatePerMinute;
            set
            {
                if (this._activityRatePerMinute != value)
                {
                    this._activityRatePerMinute = value;
                    this.OnPropertyChanged();
                }
            }
        }

        // The neighboring rows in the editor timeline, set by TextEditorControl whenever rows are
        // added, inserted or removed. Each row's track segment is colored from its own and its
        // neighbor's kind (TimelineSegmentConverter binds to these), instead of searching the whole
        // list for its own index per row and re-creating every row on each structural change.
        private TimeEntryItem? _previousEntry;
        private TimeEntryItem? _nextEntry;

        public TimeEntryItem? PreviousEntry
        {
            get => this._previousEntry;
            set
            {
                if (!ReferenceEquals(this._previousEntry, value))
                {
                    this._previousEntry = value;
                    this.OnPropertyChanged();
                }
            }
        }

        public TimeEntryItem? NextEntry
        {
            get => this._nextEntry;
            set
            {
                if (!ReferenceEquals(this._nextEntry, value))
                {
                    this._nextEntry = value;
                    this.OnPropertyChanged();
                }
            }
        }

        public bool IsPause => this.Project.Equals("Pause", StringComparison.OrdinalIgnoreCase);
        public bool IsFeierabend => this.Project.Equals("Feierabend", StringComparison.OrdinalIgnoreCase);
        public bool IsNormalProject => !this.IsPause && !this.IsFeierabend && !string.IsNullOrWhiteSpace(this.Project);
        public bool ShowDuration => !string.IsNullOrEmpty(this.DurationText) && this.DurationText != "Ende";

        // True only for an actual "HH:mm" (optionally "-HH:mm") duration, i.e. not for the
        // empty badge, "Aktiv", "Ende" or "Error". Drives the duration badge's click-to-copy
        // affordance (hover highlight + hand cursor) in TextEditorControl - the badge should
        // only look clickable when there is a real duration to copy.
        public bool IsCopyableDuration
        {
            get
            {
                string text = this.DurationText;
                if (string.IsNullOrEmpty(text)) return false;

                string digits = text.StartsWith('-') ? text[1..] : text;
                return digits.Length == 5
                    && digits[2] == ':'
                    && char.IsDigit(digits[0]) && char.IsDigit(digits[1])
                    && char.IsDigit(digits[3]) && char.IsDigit(digits[4]);
            }
        }

        public string FormattedTime
        {
            get
            {
                if (TryParseTime(this.Time, out var parsed))
                {
                    return parsed.ToString(@"hh\:mm");
                }
                return this.Time;
            }
        }

        public static bool TryParseTime(string input, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            // Remove colon or space formatting
            string clean = input.Replace(":", "").Replace(" ", "").Trim();

            // Simple hour input: H or HH (e.g., "8" -> 08:00, "17" -> 17:00)
            if (clean.Length == 1 || clean.Length == 2)
            {
                if (int.TryParse(clean, out int hour) && hour >= 0 && hour < 24)
                {
                    result = TimeSpan.FromHours(hour);
                    return true;
                }
                return false;
            }

            // HMM or HHMM inputs (e.g., "830" -> 08:30, "1345" -> 13:45)
            if (clean.Length == 3 || clean.Length == 4)
            {
                string hrStr = clean.Length == 3 ? clean[..1] : clean[..2];
                string minStr = clean.Length == 3 ? clean[1..] : clean[2..];

                if (int.TryParse(hrStr, out int hour) && hour >= 0 && hour < 24 &&
                    int.TryParse(minStr, out int min) && min >= 0 && min < 60)
                {
                    result = new TimeSpan(hour, min, 0);
                    return true;
                }
                return false;
            }

            // Try direct parses
            if (TimeSpan.TryParseExact(input, @"hh\:mm", null, out result))
            {
                return true;
            }
            if (TimeSpan.TryParseExact(clean, "hhmm", null, out result))
            {
                return true;
            }

            return false;
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
