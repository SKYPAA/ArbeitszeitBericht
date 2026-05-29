using System.Collections.Generic;
using System.Windows.Controls;
using ArbeitszeitBericht.Models;
using System.Collections.ObjectModel;

namespace ArbeitszeitBericht.Views
{
    public partial class OverviewsControl : UserControl
    {
        public ObservableCollection<SummaryObject> DailySummaries { get; } = new ObservableCollection<SummaryObject>();
        public ObservableCollection<SummaryObject> ProjectSummaries { get; } = new ObservableCollection<SummaryObject>();

        public string DirectoryPath { get; set; } = string.Empty;

        public OverviewsControl()
        {
            InitializeComponent();
            DataGridDaily.ItemsSource = DailySummaries;
            DataGridProject.ItemsSource = ProjectSummaries;
        }

        public void BindDailySummaries(IEnumerable<SummaryObject> dailySummaries)
        {
            DailySummaries.Clear();
            foreach (var summary in dailySummaries)
            {
                DailySummaries.Add(summary);
            }
        }

        public void BindProjectSummaries(IEnumerable<SummaryObject> projectSummaries)
        {
            ProjectSummaries.Clear();
            foreach (var summary in projectSummaries)
            {
                ProjectSummaries.Add(summary);
            }
        }

        public void ClearDataGrids()
        {
            DailySummaries.Clear();
            ProjectSummaries.Clear();
        }
    }
}
