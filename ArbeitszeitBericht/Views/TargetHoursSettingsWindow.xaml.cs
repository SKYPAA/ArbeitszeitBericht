using System.Windows;
using ArbeitszeitBericht.Models;

namespace ArbeitszeitBericht.Views
{
    public partial class TargetHoursSettingsWindow : Window
    {
        public TargetHoursConfig Config => EmbeddedTargetHoursView.Config;

        public TargetHoursSettingsWindow(string directoryPath)
        {
            InitializeComponent();
            EmbeddedTargetHoursView.InitializeData(directoryPath);
            EmbeddedTargetHoursView.TargetHoursSaved += (s, e) =>
            {
                DialogResult = true;
            };
        }
    }
}
