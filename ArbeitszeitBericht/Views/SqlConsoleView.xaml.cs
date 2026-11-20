using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace ArbeitszeitBericht.Views
{
    // Developer SQL tab: a raw SQL editor (line numbers, syntax coloring) over the database's answer as a
    // grid, split by a draggable splitter. Hosted in the SQL tab group of the sidebar
    // (MainWindow.OpenNewSqlTab), only reachable with "Entwickleroptionen" on. F5 / Strg+Enter run the text
    // (or the selection). The file is opened read-only unless the user ticks "Schreibzugriff erlauben".
    public partial class SqlConsoleView : UserControl
    {
        private readonly Func<string> _getDatabasePath;
        private int _runCounter;
        private bool _running;
        private SqlSchema _schema = SqlSchema.Empty;
        private CompletionWindow? _completion;

        // Raised after a run in write mode, so the host can refresh what is shown from the database.
        public event EventHandler? DatabaseModified;

        public SqlConsoleView(Func<string> getDatabasePath)
        {
            InitializeComponent();
            _getDatabasePath = getDatabasePath;

            Editor.TextArea.TextView.LineTransformers.Add(new SqlColorizer(Editor));
            Editor.Options.EnableHyperlinks = false;
            Editor.Options.EnableEmailHyperlinks = false;
            Editor.Options.HighlightCurrentLine = true;
            Editor.Options.ConvertTabsToSpaces = true;
            Editor.Options.IndentationSize = 2;
            Editor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(Color.FromArgb(0x14, 0x80, 0x80, 0x80));
            Editor.TextArea.TextView.CurrentLineBorder = new Pen(Brushes.Transparent, 0);

            Editor.Text = SampleTables;
            Editor.Select(0, 0);
            UpdateSubtitle();
            Editor.TextArea.TextEntering += TextArea_TextEntering;
            Editor.TextArea.TextEntered += TextArea_TextEntered;
            Loaded += (s, e) =>
            {
                Editor.Focus();
                _ = RefreshSchemaAsync();
            };
        }

        // ── Autocomplete ─────────────────────────────────────────────────────────────────────
        // Tables and columns come from the database (read when the tab opens and again after a write run);
        // what is suggested where is the pure Helpers/SqlCompletion. The list opens by itself after two typed
        // letters or a ".", and with Strg+Leertaste; Tab / Enter accept, Esc closes. Typing any character that
        // is not part of a word closes it without inserting (a space after "from t" must never turn "t" into a table).

        private async Task RefreshSchemaAsync()
        {
            string path = _getDatabasePath();
            _schema = await Task.Run(() => SqlConsoleService.LoadSchema(path));
        }

        private void TextArea_TextEntering(object sender, TextCompositionEventArgs e)
        {
            if (_completion != null && e.Text.Length > 0 && !(char.IsLetterOrDigit(e.Text[0]) || e.Text[0] == '_'))
            {
                CloseCompletion();
            }
        }

        private void TextArea_TextEntered(object sender, TextCompositionEventArgs e)
        {
            if (_completion != null || e.Text.Length != 1) return;
            char c = e.Text[0];
            if (char.IsLetter(c) || c == '_' || c == '.')
            {
                ShowCompletion(force: false);
            }
        }

        private void CloseCompletion()
        {
            var window = _completion;
            _completion = null;
            window?.Close();
        }

        private void ShowCompletion(bool force)
        {
            if (_completion != null) return;

            var result = SqlCompletion.Get(Editor.Text, Editor.CaretOffset, _schema, force);
            if (result == null) return;

            var window = new CompletionWindow(Editor.TextArea)
            {
                CloseAutomatically = true,
                CloseWhenCaretAtBeginning = false,
                MinWidth = 240,
                MaxHeight = 260
            };
            window.StartOffset = result.StartOffset;
            window.Background = TryFindResource("PopupBackgroundBrush") as Brush ?? window.Background;
            window.Foreground = TryFindResource("TextBrush") as Brush ?? window.Foreground;
            window.BorderBrush = TryFindResource("BorderBrush") as Brush ?? window.BorderBrush;
            window.BorderThickness = new Thickness(1);

            var list = window.CompletionList;
            list.IsFiltering = true;
            foreach (var suggestion in result.Suggestions)
            {
                list.CompletionData.Add(new SqlCompletionItem(suggestion));
            }
            list.SelectItem(result.Prefix);

            window.Closed += (s, e) =>
            {
                if (ReferenceEquals(_completion, window)) _completion = null;
            };
            _completion = window;
            window.Show();
        }

        private sealed class SqlCompletionItem : ICompletionData
        {
            private readonly SqlSuggestion _suggestion;

            public SqlCompletionItem(SqlSuggestion suggestion)
            {
                _suggestion = suggestion;
                var text = new TextBlock();
                text.Inlines.Add(new Run(suggestion.Text));
                if (suggestion.Detail != null)
                {
                    text.Inlines.Add(new Run("   " + suggestion.Detail) { FontSize = 11, Foreground = Brushes.Gray });
                }
                Content = text;
            }

            public ImageSource Image => null!;
            public string Text => _suggestion.Text;
            public object Content { get; }
            public object Description => _suggestion.Detail ?? _suggestion.Text;
            public double Priority => 0;

            public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
            {
                textArea.Document.Replace(completionSegment, _suggestion.InsertText);
            }
        }

        private const string SampleTables = SqlConsoleService.TablesQuery;

        private void UpdateSubtitle()
        {
            TextSubtitle.Text = CheckBoxAllowWrite.IsChecked == true
                ? "Schreibzugriff AKTIV – Änderungen werden sofort in die Datenbank geschrieben. F5 führt aus."
                : "Schreibgeschützt – nur Abfragen (SELECT, PRAGMA). F5 führt aus.";
        }

        private void Root_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool f5 = e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None;
            bool ctrlEnter = e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control;
            if (f5 || ctrlEnter)
            {
                e.Handled = true;
                CloseCompletion();
                _ = RunAsync();
            }
            else if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control && Editor.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                ShowCompletion(force: true);
            }
        }

        private void ButtonRun_Click(object sender, RoutedEventArgs e) => _ = RunAsync();

        private void ButtonSample_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string kind }) return;
            Editor.Text = kind switch
            {
                "entries" => "SELECT e.Id, e.EntryDate, e.StartTime, e.EndTime, p.Name AS Project\r\nFROM TimeEntries e JOIN Projects p ON p.Id = e.ProjectId\r\nORDER BY e.EntryDate DESC, e.StartTime DESC\r\nLIMIT 200;",
                "projects" => "SELECT * FROM Projects ORDER BY Name;",
                _ => SampleTables
            };
            Editor.Select(0, 0);
            Editor.Focus();
        }

        private void CheckBoxAllowWrite_Click(object sender, RoutedEventArgs e)
        {
            if (CheckBoxAllowWrite.IsChecked == true)
            {
                var answer = CustomMessageBox.Show(Window.GetWindow(this),
                    "Mit Schreibzugriff kann jede Anweisung (UPDATE, DELETE, DROP ...) die Datenbank dauerhaft verändern – ohne Rückgängig.\r\n\r\nSchreibzugriff wirklich aktivieren?",
                    "SQL-Abfrage", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes)
                {
                    CheckBoxAllowWrite.IsChecked = false;
                }
            }
            UpdateSubtitle();
        }

        private async Task RunAsync()
        {
            if (_running) return;

            // A selection runs on its own, otherwise the whole text.
            string sql = Editor.SelectionLength > 0 ? Editor.SelectedText : Editor.Text;
            string path = _getDatabasePath();
            bool allowWrite = CheckBoxAllowWrite.IsChecked == true;
            int run = ++_runCounter;

            _running = true;
            ButtonRun.IsEnabled = false;
            SetStatus("Läuft ...", isError: false);

            SqlQueryResult result;
            try
            {
                result = await Task.Run(() => SqlConsoleService.Execute(path, sql, allowWrite));
            }
            finally
            {
                _running = false;
                ButtonRun.IsEnabled = true;
            }

            if (run != _runCounter) return;
            ShowResult(result, allowWrite);
        }

        private void ShowResult(SqlQueryResult result, bool wasWriteMode)
        {
            TextHint.Visibility = Visibility.Collapsed;

            if (result.Error != null)
            {
                DataGridResult.Visibility = Visibility.Collapsed;
                TextError.Text = result.Error;
                TextError.Visibility = Visibility.Visible;
                SetStatus("Fehler", isError: true);
                return;
            }

            TextError.Visibility = Visibility.Collapsed;

            if (result.HasResultSet)
            {
                BuildGrid(result);
                DataGridResult.Visibility = Visibility.Visible;
            }
            else
            {
                DataGridResult.Columns.Clear();
                DataGridResult.ItemsSource = null;
                DataGridResult.Visibility = Visibility.Collapsed;
            }

            string ms = result.Elapsed.TotalMilliseconds.ToString("0", CultureInfo.CurrentCulture);
            string text;
            if (result.HasResultSet)
            {
                text = $"{result.Rows.Count} Zeile(n)" + (result.Truncated ? $" (auf {SqlConsoleService.MaxRows} begrenzt)" : "") + $" · {ms} ms";
            }
            else
            {
                text = wasWriteMode
                    ? $"Erfolgreich · {result.RecordsAffected} Zeile(n) betroffen · {ms} ms"
                    : $"Erfolgreich, kein Ergebnis · {ms} ms";
                TextHint.Text = text;
                TextHint.Visibility = Visibility.Visible;
            }
            if (result.StatementCount > 1) text += $" · {result.StatementCount} Anweisungen (angezeigt: letztes Ergebnis)";
            SetStatus(text, isError: false);

            if (wasWriteMode)
            {
                _ = RefreshSchemaAsync(); // a CREATE / DROP / ALTER changes what can be suggested
                DatabaseModified?.Invoke(this, EventArgs.Empty);
            }
        }

        private void BuildGrid(SqlQueryResult result)
        {
            DataGridResult.ItemsSource = null;
            DataGridResult.Columns.Clear();
            for (int i = 0; i < result.Columns.Count; i++)
            {
                // "[i]" indexes the row array, so column names with dots/brackets/spaces ("COUNT(*)") never break the binding.
                DataGridResult.Columns.Add(new DataGridTextColumn
                {
                    Header = result.Columns[i].Replace("_", "__"),
                    Binding = new Binding($"[{i}]") { Mode = BindingMode.OneWay, TargetNullValue = "NULL" },
                    CanUserSort = false
                });
            }
            DataGridResult.ItemsSource = (IReadOnlyList<string?[]>)result.Rows;
        }

        private void SetStatus(string text, bool isError)
        {
            TextStatus.Text = text;
            TextStatus.SetResourceReference(TextBlock.ForegroundProperty, isError ? "ErrorBrush" : "SecondaryTextBrush");
        }

        /// <summary>
        /// Colors the SQL text. The tokens of the whole text are computed once per change (SQL typed here is
        /// short), so block comments and strings spanning lines are right. The palette follows the theme: it is
        /// chosen from the editor's text color (light text = dark theme) every time the editor is redrawn.
        /// </summary>
        private sealed class SqlColorizer : DocumentColorizingTransformer
        {
            private static readonly Dictionary<SqlTokenKind, Color> Dark = new()
            {
                [SqlTokenKind.Keyword] = Color.FromRgb(0x56, 0x9C, 0xD6),
                [SqlTokenKind.Type] = Color.FromRgb(0x4E, 0xC9, 0xB0),
                [SqlTokenKind.Function] = Color.FromRgb(0xDC, 0xDC, 0xAA),
                [SqlTokenKind.String] = Color.FromRgb(0xCE, 0x91, 0x78),
                [SqlTokenKind.QuotedIdentifier] = Color.FromRgb(0x9C, 0xDC, 0xFE),
                [SqlTokenKind.Number] = Color.FromRgb(0xB5, 0xCE, 0xA8),
                [SqlTokenKind.Comment] = Color.FromRgb(0x6A, 0x99, 0x55),
                [SqlTokenKind.Parameter] = Color.FromRgb(0xC5, 0x86, 0xC0)
            };

            private static readonly Dictionary<SqlTokenKind, Color> Light = new()
            {
                [SqlTokenKind.Keyword] = Color.FromRgb(0x00, 0x00, 0xFF),
                [SqlTokenKind.Type] = Color.FromRgb(0x26, 0x7F, 0x99),
                [SqlTokenKind.Function] = Color.FromRgb(0x79, 0x5E, 0x26),
                [SqlTokenKind.String] = Color.FromRgb(0xA3, 0x15, 0x15),
                [SqlTokenKind.QuotedIdentifier] = Color.FromRgb(0x00, 0x10, 0x80),
                [SqlTokenKind.Number] = Color.FromRgb(0x09, 0x86, 0x58),
                [SqlTokenKind.Comment] = Color.FromRgb(0x00, 0x80, 0x00),
                [SqlTokenKind.Parameter] = Color.FromRgb(0xAF, 0x00, 0xDB)
            };

            private static readonly Dictionary<SqlTokenKind, Brush> DarkBrushes = Freeze(Dark);
            private static readonly Dictionary<SqlTokenKind, Brush> LightBrushes = Freeze(Light);

            private readonly ICSharpCode.AvalonEdit.TextEditor _editor;
            private IReadOnlyList<SqlToken>? _tokens;
            private Dictionary<SqlTokenKind, Brush> _palette = DarkBrushes;

            public SqlColorizer(ICSharpCode.AvalonEdit.TextEditor editor)
            {
                _editor = editor;
                _editor.Document.Changed += (s, e) => _tokens = null;

                // A theme switch changes the editor's Foreground: pick the other palette and redraw.
                DependencyPropertyDescriptor.FromProperty(Control.ForegroundProperty, typeof(ICSharpCode.AvalonEdit.TextEditor))
                    .AddValueChanged(_editor, (s, e) => _editor.TextArea.TextView.Redraw());
            }

            private static Dictionary<SqlTokenKind, Brush> Freeze(Dictionary<SqlTokenKind, Color> colors)
            {
                var result = new Dictionary<SqlTokenKind, Brush>();
                foreach (var pair in colors)
                {
                    var brush = new SolidColorBrush(pair.Value);
                    brush.Freeze();
                    result[pair.Key] = brush;
                }
                return result;
            }

            protected override void ColorizeLine(DocumentLine line)
            {
                var tokens = _tokens ??= SqlSyntax.Tokenize(CurrentContext.Document.Text);
                _palette = IsLightText(_editor.Foreground) ? DarkBrushes : LightBrushes;

                int lineStart = line.Offset;
                int lineEnd = line.EndOffset;

                // Tokens are ordered by position: skip to the first one that reaches this line.
                int index = FirstTokenEndingAfter(tokens, lineStart);
                for (; index < tokens.Count && tokens[index].Start < lineEnd; index++)
                {
                    var token = tokens[index];
                    int start = Math.Max(token.Start, lineStart);
                    int end = Math.Min(token.End, lineEnd);
                    if (end <= start) continue;

                    Brush brush = _palette[token.Kind];
                    ChangeLinePart(start, end, element => element.TextRunProperties.SetForegroundBrush(brush));
                }
            }

            private static int FirstTokenEndingAfter(IReadOnlyList<SqlToken> tokens, int offset)
            {
                int low = 0, high = tokens.Count;
                while (low < high)
                {
                    int mid = (low + high) / 2;
                    if (tokens[mid].End <= offset) low = mid + 1;
                    else high = mid;
                }
                return low;
            }

            // Light text color = dark theme.
            private static bool IsLightText(Brush? brush)
            {
                if (brush is not SolidColorBrush solid) return true;
                var c = solid.Color;
                return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 140;
            }
        }
    }
}
