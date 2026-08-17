using System;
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

        public bool HasError => !string.IsNullOrEmpty(this.ValidationError);
        public bool IsPause => this.Project.Equals("Pause", StringComparison.OrdinalIgnoreCase);
        public bool IsFeierabend => this.Project.Equals("Feierabend", StringComparison.OrdinalIgnoreCase);
        public bool IsNormalProject => !this.IsPause && !this.IsFeierabend && !string.IsNullOrWhiteSpace(this.Project);
        public bool ShowDuration => !string.IsNullOrEmpty(this.DurationText) && this.DurationText != "Ende";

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
