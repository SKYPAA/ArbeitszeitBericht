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
