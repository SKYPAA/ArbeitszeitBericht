using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Views
{
    /// <summary>
    /// Draws the notes of a release (markdown, see <see cref="ReleaseNotesText"/>): headings, bullets, paragraphs with
    /// bold and code spans, as plain TextBlocks. Every brush is a theme token (<c>SetResourceReference</c>), so a theme
    /// switch follows. Not a scroller: the host page scrolls.
    /// </summary>
    public sealed class ReleaseNotesPanel : StackPanel
    {
        private static readonly FontFamily CodeFont = new("Consolas");

        /// <summary>Replaces the content; null/empty clears it. Returns whether anything is shown.</summary>
        public bool SetNotes(string? markdown)
        {
            Children.Clear();

            var blocks = ReleaseNotesText.Parse(markdown);
            foreach (var block in blocks)
            {
                Children.Add(Build(block, first: Children.Count == 0));
            }
            return Children.Count > 0;
        }

        private static UIElement Build(ReleaseNoteBlock block, bool first)
        {
            switch (block.Kind)
            {
                case ReleaseNoteBlockKind.Heading:
                {
                    var heading = Text(block.Runs, wrap: true);
                    heading.FontWeight = FontWeights.Bold;
                    heading.FontSize = block.Level switch { 1 => 16, 2 => 14, _ => 13 };
                    heading.Margin = new Thickness(0, first ? 0 : 14, 0, 4);
                    return heading;
                }

                case ReleaseNoteBlockKind.Bullet:
                {
                    var grid = new Grid { Margin = new Thickness(block.Level * 18, 2, 0, 2) };
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var dot = new Ellipse
                    {
                        Width = 5,
                        Height = 5,
                        Margin = new Thickness(2, 7, 0, 0),
                        VerticalAlignment = VerticalAlignment.Top,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        SnapsToDevicePixels = true
                    };
                    dot.SetResourceReference(Shape.FillProperty, "SecondaryTextBrush");
                    grid.Children.Add(dot);

                    var text = Text(block.Runs, wrap: true);
                    Grid.SetColumn(text, 1);
                    grid.Children.Add(text);
                    return grid;
                }

                default:
                {
                    var text = Text(block.Runs, wrap: true);
                    text.Margin = new Thickness(0, first ? 0 : 4, 0, 4);
                    return text;
                }
            }
        }

        private static TextBlock Text(IReadOnlyList<ReleaseNoteRun> runs, bool wrap)
        {
            var text = new TextBlock
            {
                FontSize = 12,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            foreach (var part in runs)
            {
                var run = new Run(part.Text);
                if (part.Bold) run.FontWeight = FontWeights.SemiBold;
                if (part.Code) run.FontFamily = CodeFont;
                text.Inlines.Add(run);
            }
            return text;
        }
    }
}
