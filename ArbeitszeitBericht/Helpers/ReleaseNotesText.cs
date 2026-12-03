using System.IO;
using System.Text;

namespace ArbeitszeitBericht.Helpers
{
    public enum ReleaseNoteBlockKind
    {
        /// <summary><c>#</c> / <c>##</c> / <c>###</c> line.</summary>
        Heading,
        /// <summary><c>-</c> or <c>*</c> list item (<see cref="ReleaseNoteBlock.Level"/> 0 = top level, 1 = nested).</summary>
        Bullet,
        Paragraph
    }

    /// <summary>A piece of text inside a block: plain, <c>**bold**</c> or <c>`code`</c>.</summary>
    public sealed record ReleaseNoteRun(string Text, bool Bold = false, bool Code = false);

    /// <param name="Level">Heading: 1 = <c>#</c>, 2 = <c>##</c>, 3 = <c>###</c> and deeper. Bullet: 0 = top level, 1 = nested.</param>
    public sealed record ReleaseNoteBlock(ReleaseNoteBlockKind Kind, int Level, IReadOnlyList<ReleaseNoteRun> Runs);

    /// <summary>
    /// Turns the markdown of a release's notes (<c>release-notes/vX.Y.Z.W.md</c>, or the body GitHub returns) into
    /// blocks the settings can draw with plain WPF text. Only the small subset the notes use is understood: headings,
    /// bullets (one nesting level), paragraphs, <c>**bold**</c>, <c>`code`</c>; a link <c>[text](url)</c> shows its text,
    /// an HTML comment is dropped, anything else is shown as typed. Pure: no WPF, no file access (except
    /// <see cref="ReadEmbedded"/>).
    /// </summary>
    public static class ReleaseNotesText
    {
        /// <summary>The name of the embedded resource (the csproj embeds <c>release-notes/v{Version}.md</c> under it when the file exists).</summary>
        public const string EmbeddedResourceName = "ReleaseNotes.md";

        public static IReadOnlyList<ReleaseNoteBlock> Parse(string? markdown)
        {
            var blocks = new List<ReleaseNoteBlock>();
            if (string.IsNullOrWhiteSpace(markdown)) return blocks;

            string text = StripComments(markdown.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('﻿'));
            var paragraph = new List<string>();

            void FlushParagraph()
            {
                if (paragraph.Count == 0) return;
                blocks.Add(new ReleaseNoteBlock(ReleaseNoteBlockKind.Paragraph, 0, ParseInline(string.Join(" ", paragraph))));
                paragraph.Clear();
            }

            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.TrimEnd();
                string trimmed = line.TrimStart();

                if (trimmed.Length == 0)
                {
                    FlushParagraph();
                    continue;
                }

                // A horizontal rule separates nothing here.
                if (trimmed.Length >= 3 && trimmed.All(c => c == '-' || c == '*' || c == '_') && trimmed.Distinct().Count() == 1)
                {
                    FlushParagraph();
                    continue;
                }

                if (trimmed.StartsWith('#'))
                {
                    int hashes = trimmed.TakeWhile(c => c == '#').Count();
                    if (hashes < trimmed.Length && trimmed[hashes] == ' ')
                    {
                        FlushParagraph();
                        string title = trimmed[hashes..].Trim().TrimEnd('#').Trim();
                        blocks.Add(new ReleaseNoteBlock(ReleaseNoteBlockKind.Heading, Math.Min(hashes, 3), ParseInline(title)));
                        continue;
                    }
                }

                if ((trimmed.StartsWith("- ") || trimmed.StartsWith("* ")) && trimmed.Length > 2)
                {
                    FlushParagraph();
                    int indent = line.Length - trimmed.Length;
                    blocks.Add(new ReleaseNoteBlock(ReleaseNoteBlockKind.Bullet, indent >= 2 ? 1 : 0, ParseInline(trimmed[2..].Trim())));
                    continue;
                }

                // A line that continues the previous bullet (indented, no marker) belongs to it.
                if (paragraph.Count == 0 && blocks.Count > 0 && blocks[^1].Kind == ReleaseNoteBlockKind.Bullet && line.Length > trimmed.Length)
                {
                    var last = blocks[^1];
                    blocks[^1] = last with { Runs = [.. last.Runs, new ReleaseNoteRun(" "), .. ParseInline(trimmed)] };
                    continue;
                }

                paragraph.Add(trimmed);
            }

            FlushParagraph();
            return blocks;
        }

        private static string StripComments(string text)
        {
            while (true)
            {
                int start = text.IndexOf("<!--", StringComparison.Ordinal);
                if (start < 0) return text;
                int end = text.IndexOf("-->", start + 4, StringComparison.Ordinal);
                text = end < 0 ? text[..start] : text.Remove(start, end + 3 - start);
            }
        }

        /// <summary>Splits a line into plain / bold / code runs; markers that never close are shown as typed.</summary>
        public static IReadOnlyList<ReleaseNoteRun> ParseInline(string text)
        {
            var runs = new List<ReleaseNoteRun>();
            var plain = new StringBuilder();

            void FlushPlain()
            {
                if (plain.Length == 0) return;
                runs.Add(new ReleaseNoteRun(plain.ToString()));
                plain.Clear();
            }

            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '`')
                {
                    int end = text.IndexOf('`', i + 1);
                    if (end > i + 1)
                    {
                        FlushPlain();
                        runs.Add(new ReleaseNoteRun(text[(i + 1)..end], Code: true));
                        i = end + 1;
                        continue;
                    }
                }
                else if (text[i] == '*' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    int end = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                    if (end > i + 2)
                    {
                        FlushPlain();
                        // The text of a bold span may hold a code span ("**`x`**") - kept simple: bold text as typed, minus backticks.
                        runs.Add(new ReleaseNoteRun(text[(i + 2)..end].Replace("`", string.Empty), Bold: true));
                        i = end + 2;
                        continue;
                    }
                }
                else if (text[i] == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    if (close > i + 1 && close + 1 < text.Length && text[close + 1] == '(')
                    {
                        int urlEnd = text.IndexOf(')', close + 2);
                        if (urlEnd > close + 2)
                        {
                            plain.Append(text[(i + 1)..close]);
                            i = urlEnd + 1;
                            continue;
                        }
                    }
                }

                plain.Append(text[i]);
                i++;
            }

            FlushPlain();
            return runs;
        }

        /// <summary>The notes of the running version, embedded at build time; null when there is no <c>release-notes/v{Version}.md</c>.</summary>
        public static string? ReadEmbedded()
        {
            try
            {
                using var stream = typeof(ReleaseNotesText).Assembly.GetManifestResourceStream(EmbeddedResourceName);
                if (stream == null) return null;
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string text = reader.ReadToEnd();
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "Release Notes der laufenden Version konnten nicht gelesen werden");
                return null;
            }
        }
    }
}
