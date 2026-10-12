using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace ArbeitszeitBericht.Views
{
    public partial class TextEditorWindow : Window
    {
        public TextEditorControl Editor => EditorControl;

        public TextEditorWindow(string directoryPath = "", DateTime? date = null)
        {
            InitializeComponent();

            if (string.IsNullOrEmpty(directoryPath))
            {
                directoryPath = Properties.Settings.Default.FolderPath;
            }

            EditorControl.LoadDate(directoryPath, date ?? DateTime.Today);
            EditorControl.DateChanged += EditorControl_DateChanged;

            CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, (s, e) => EditorControl.SaveCurrentFile()));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Save, Key.S, ModifierKeys.Control));

            UpdateTitle();
        }

        private void EditorControl_DateChanged(object? sender, DateTime newDate)
        {
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            Title = $"Bearbeiten - {EditorControl.CurrentDate:dd.MM.yyyy}";
        }

        public void LoadDate(string directoryPath, DateTime date)
        {
            EditorControl.LoadDate(directoryPath, date);
            UpdateTitle();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (!EditorControl.PromptToSaveIfDirty())
            {
                e.Cancel = true;
                return;
            }
            EditorControl.Detach();
        }
    }
}