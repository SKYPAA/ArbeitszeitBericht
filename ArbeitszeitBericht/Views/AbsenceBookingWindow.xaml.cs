using System;
using System.Windows;

namespace ArbeitszeitBericht.Views
{
    public partial class AbsenceBookingWindow : Window
    {
        public bool HasChanges => EmbeddedAbsenceView.HasChanges;

        public AbsenceBookingWindow(string directoryPath, DateTime? initialDate = null)
        {
            InitializeComponent();
            EmbeddedAbsenceView.InitializeData(directoryPath, initialDate);
        }
    }
}
