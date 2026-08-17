using System.Windows;

namespace ArbeitszeitBericht.Views
{
    public partial class ProjectManagementWindow : Window
    {
        public bool HasChanges => EmbeddedProjectsView.HasChanges;

        public ProjectManagementWindow(string folderPath)
        {
            InitializeComponent();
            EmbeddedProjectsView.InitializeData(folderPath);
        }
    }
}
