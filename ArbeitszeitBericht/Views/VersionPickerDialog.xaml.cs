using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// Lists the releases that can be installed instead of the running version - newer and older ones - and lets the
    /// user pick one (Einstellungen > Info &amp; Diagnose > the arrow next to "Nach Updates suchen"). The release notes of the
    /// selected version are shown below the list, so the user sees what they get before installing. Only picks - the
    /// install flow is the caller's.
    /// </summary>
    public partial class VersionPickerDialog : Window
    {
        private const string RestartNote =
            "Die App wird beendet und mit der gewählten Version neu gestartet; ungespeicherte Einträge im Editor werden vorher abgefragt.";

        private const string OlderNote =
            " Deine Datenbank bleibt unverändert, eine ältere Version kennt neuere Funktionen darin aber eventuell nicht. Lege bei Bedarf vorher unter Einstellungen > Daten & Verknüpfungen eine Sicherung an.";

        private readonly List<(RadioButton Radio, UpdateInfo Release)> _options = new();
        private readonly Version _current;
        private readonly bool _installBlocked;

        public UpdateInfo? Selected { get; private set; }

        /// <param name="installBlockedReason">
        /// Why this copy of the app cannot install another version (null/empty = it can). The dialog then shows the
        /// reason as a permanent notice at the top, the list and the notes stay usable, "Installieren" is disabled.
        /// </param>
        public VersionPickerDialog(IReadOnlyList<UpdateInfo> releases, Version current, string? installBlockedReason = null)
        {
            InitializeComponent();
            _current = UpdateService.Normalize(current);
            _installBlocked = !string.IsNullOrEmpty(installBlockedReason);
            if (_installBlocked)
            {
                TextBlocked.Text = "Die Installation einer anderen Version ist hier nicht möglich: " + installBlockedReason
                    + " Die Liste und die Versionshinweise kannst du trotzdem ansehen.";
                BorderBlocked.Visibility = Visibility.Visible;
            }
            TextIntro.Text = $"Installiert ist v{_current}. Wähle die Version, die installiert werden soll:";

            foreach (var release in releases)
            {
                string direction = UpdateService.IsNewer(release.Version, _current) ? "neuer" : "älter";
                string detail = direction + (release.PublishedAt is { } date
                    ? "  ·  " + date.ToLocalTime().ToString("dd.MM.yyyy")
                    : string.Empty);

                // Two lines per version: the version, below it the direction and the date (secondary color, follows the theme).
                var secondary = new TextBlock { Text = detail, FontSize = 11 };
                secondary.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                var content = new StackPanel();
                content.Children.Add(new TextBlock { Text = release.DisplayVersion });
                content.Children.Add(secondary);

                var radio = new RadioButton
                {
                    Content = content,
                    GroupName = "Versions",
                    Margin = new Thickness(0, 0, 0, 8),
                    FontSize = 13
                };
                radio.Checked += (_, _) => ShowSelection(release);
                PanelVersions.Children.Add(radio);
                _options.Add((radio, release));
            }

            if (_options.Count > 0)
            {
                _options[0].Radio.IsChecked = true;
            }
            ButtonInstall.IsEnabled = _options.Count > 0 && !_installBlocked;
        }

        /// <summary>The notes of the selected release and the note that fits it (going back warns about the database).</summary>
        private void ShowSelection(UpdateInfo release)
        {
            bool older = !UpdateService.IsNewer(release.Version, _current);

            TextNotesTitle.Text = $"Versionshinweise zu {release.DisplayVersion}";
            bool any = NotesBody.SetNotes(release.Notes);
            NotesBody.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            TextNoNotes.Visibility = any ? Visibility.Collapsed : Visibility.Visible;

            TextNote.Text = older ? RestartNote + OlderNote : RestartNote;
        }

        /// <summary>Shows the dialog; returns the chosen release or null when cancelled.</summary>
        public static UpdateInfo? Pick(Window? owner, IReadOnlyList<UpdateInfo> releases, Version current, string? installBlockedReason = null)
        {
            var dialog = new VersionPickerDialog(releases, current, installBlockedReason);
            if (owner != null && owner.IsVisible)
            {
                dialog.Owner = owner;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            dialog.ShowDialog();
            return dialog.Selected;
        }

        private void ButtonInstall_Click(object sender, RoutedEventArgs e)
        {
            if (_installBlocked) return;
            Selected = _options.FirstOrDefault(o => o.Radio.IsChecked == true).Release;
            DialogResult = Selected != null;
        }
    }
}
