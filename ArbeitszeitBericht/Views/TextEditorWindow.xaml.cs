using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ArbeitszeitBericht.ViewModels;
using Serilog;

namespace ArbeitszeitBericht.Views
{
    public partial class TextEditorWindow : Window
    {
        private readonly TextEditorViewModel _viewModel;
        private DispatcherTimer _previewTimer;

        public TextEditorWindow(string? filePath = null)
        {
            InitializeComponent();
            
            _viewModel = new TextEditorViewModel(filePath);
            
            _previewTimer = new DispatcherTimer();
            _previewTimer.Interval = TimeSpan.FromMilliseconds(500);
            _previewTimer.Tick += PreviewTimer_Tick;

            if (_viewModel.FileExists())
            {
                TextBoxEditor.Text = string.Join(Environment.NewLine, _viewModel.ReadAllLinesFromFile());
                Title = $"Bearbeiten - {_viewModel.GetFileName()}";
            }
            else
            {
                Title = "Neu";
            }

            // Command binding for save
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, MenuItemSave_Click));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Save, Key.S, ModifierKeys.Control));
            
            UpdatePreview();
        }

        private void MenuItemSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_viewModel.filePath))
            {
                var saveFileDialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Textdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                    DefaultExt = "txt"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    _viewModel.filePath = saveFileDialog.FileName;
                    Title = $"Bearbeiten - {Path.GetFileName(_viewModel.filePath)}";
                }
                else
                {
                    return;
                }
            }

            var lines = TextBoxEditor.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            if (_viewModel.WriteToFile(lines))
            {
                MessageBox.Show("Datei erfolgreich gespeichert.", "Erfolg", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("Fehler beim Speichern der Datei.", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MenuItemExit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void MenuItemOverviews_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (OverviewsCtrl != null && ColumnSplitter != null)
            {
                bool isChecked = MenuItemOverviews.IsChecked;
                OverviewsCtrl.Visibility = isChecked ? Visibility.Visible : Visibility.Collapsed;
                ColumnSplitter.Width = isChecked ? new GridLength(5) : new GridLength(0);
                
                // Adjust columns
                if (isChecked)
                {
                    var grid = (Grid)OverviewsCtrl.Parent;
                    grid.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
                }
                else
                {
                    var grid = (Grid)OverviewsCtrl.Parent;
                    grid.ColumnDefinitions[2].Width = new GridLength(0);
                }
            }
        }

        private void TextBoxEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        private void PreviewTimer_Tick(object sender, EventArgs e)
        {
            _previewTimer.Stop();
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            var lines = TextBoxEditor.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            
            try 
            {
                TextEditorViewModel.CreatePreviewForLines(OverviewsCtrl, lines, _viewModel.filePath);
            }
            catch (Exception ex)
            {
                Log.Warning($"Vorschau konnte nicht erstellt werden: {ex.Message}");
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _previewTimer.Stop();
        }
    }
}
