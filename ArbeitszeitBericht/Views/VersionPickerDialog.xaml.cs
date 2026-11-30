using System.Windows;
using System.Windows.Controls;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// Lists older releases (with an installable zip) and lets the user pick one to go back to
    /// (Einstellungen > Info &amp; Diagnose > the arrow next to "Nach Updates suchen"). Only picks - the install flow is the
    /// caller's.
    /// </summary>
    public partial class VersionPickerDialog : Window
    {
        private readonly List<(RadioButton Radio, UpdateInfo Release)> _options = new();

        public UpdateInfo? Selected { get; private set; }

        public VersionPickerDialog(IReadOnlyList<UpdateInfo> releases, Version current)
        {
            InitializeComponent();
            TextIntro.Text = $"Installiert ist {"v" + current}. Wähle die Version, auf die zurückgegangen werden soll:";

            foreach (var release in releases)
            {
                string text = release.DisplayVersion + (release.PublishedAt is { } date
                    ? "   ·   veröffentlicht am " + date.ToLocalTime().ToString("dd.MM.yyyy")
                    : string.Empty);
                var radio = new RadioButton
                {
                    Content = text,
                    GroupName = "Versions",
                    Margin = new Thickness(0, 0, 0, 6),
                    FontSize = 13,
                    IsChecked = _options.Count == 0
                };
                PanelVersions.Children.Add(radio);
                _options.Add((radio, release));
            }
        }

        /// <summary>Shows the dialog; returns the chosen release or null when cancelled.</summary>
        public static UpdateInfo? Pick(Window? owner, IReadOnlyList<UpdateInfo> releases, Version current)
        {
            var dialog = new VersionPickerDialog(releases, current);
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
            Selected = _options.FirstOrDefault(o => o.Radio.IsChecked == true).Release;
            DialogResult = Selected != null;
        }
    }
}
