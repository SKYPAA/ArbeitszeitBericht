using System.IO;
using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;
using Xunit;

namespace ArbeitszeitBericht.Tests;

/// <summary>The release notes shown in the settings: the markdown subset parser and the release body read by the update check.</summary>
public class ReleaseNotesTests
{
    private static string Plain(ReleaseNoteBlock block) => string.Concat(block.Runs.Select(r => r.Text));

    [Fact]
    public void Parse_EmptyOrBlankGivesNoBlocks()
    {
        Assert.Empty(ReleaseNotesText.Parse(null));
        Assert.Empty(ReleaseNotesText.Parse(""));
        Assert.Empty(ReleaseNotesText.Parse("  \r\n \n"));
    }

    [Fact]
    public void Parse_HeadingsBulletsAndParagraphs()
    {
        var blocks = ReleaseNotesText.Parse("""
            # Titel

            ## Neu: Datenprüfung

            Eine Ansicht, die Auffälligkeiten
            auflistet.

            - **Zeitraum:** Woche / Monat
            - Regel-Filter
              - Unterpunkt
            * Stern-Punkt
            ### Klein
            """);

        Assert.Collection(blocks,
            b => { Assert.Equal(ReleaseNoteBlockKind.Heading, b.Kind); Assert.Equal(1, b.Level); Assert.Equal("Titel", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Heading, b.Kind); Assert.Equal(2, b.Level); Assert.Equal("Neu: Datenprüfung", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Paragraph, b.Kind); Assert.Equal("Eine Ansicht, die Auffälligkeiten auflistet.", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Bullet, b.Kind); Assert.Equal(0, b.Level); Assert.Equal("Zeitraum: Woche / Monat", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Bullet, b.Kind); Assert.Equal(0, b.Level); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Bullet, b.Kind); Assert.Equal(1, b.Level); Assert.Equal("Unterpunkt", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Bullet, b.Kind); Assert.Equal(0, b.Level); Assert.Equal("Stern-Punkt", Plain(b)); },
            b => { Assert.Equal(ReleaseNoteBlockKind.Heading, b.Kind); Assert.Equal(3, b.Level); });
    }

    [Fact]
    public void Parse_AWrappedBulletLineStaysInItsBullet()
    {
        var blocks = ReleaseNotesText.Parse("- Ein langer Punkt\n  der weitergeht\n- Zweiter");

        Assert.Equal(2, blocks.Count);
        Assert.Equal("Ein langer Punkt der weitergeht", Plain(blocks[0]));
    }

    [Fact]
    public void Parse_HandlesWindowsLineEndingsAndABom()
    {
        var blocks = ReleaseNotesText.Parse("﻿## Titel\r\n\r\n- Punkt\r\n");

        Assert.Equal(2, blocks.Count);
        Assert.Equal(ReleaseNoteBlockKind.Heading, blocks[0].Kind);
        Assert.Equal("Titel", Plain(blocks[0]));
    }

    [Fact]
    public void ParseInline_BoldCodeAndLinks()
    {
        var runs = ReleaseNotesText.ParseInline("Das ist **wichtig**, `Strg+5` und [die Seite](https://example.com/x) hier");

        Assert.Equal("Das ist wichtig, Strg+5 und die Seite hier", string.Concat(runs.Select(r => r.Text)));
        Assert.Contains(runs, r => r.Bold && r.Text == "wichtig");
        Assert.Contains(runs, r => r.Code && r.Text == "Strg+5");
        Assert.DoesNotContain(runs, r => r.Text.Contains("https"));
    }

    [Fact]
    public void ParseInline_MarkersThatNeverCloseAreShownAsTyped()
    {
        Assert.Equal("a **b und `c", string.Concat(ReleaseNotesText.ParseInline("a **b und `c").Select(r => r.Text)));
        Assert.Equal("[kein Link]", string.Concat(ReleaseNotesText.ParseInline("[kein Link]").Select(r => r.Text)));
    }

    [Fact]
    public void Parse_DropsHtmlCommentsAndHorizontalRules()
    {
        var blocks = ReleaseNotesText.Parse("<!-- intern -->\nText\n\n---\n\n<!--\nmehrzeilig\n-->\nEnde");

        Assert.Equal(2, blocks.Count);
        Assert.Equal("Text", Plain(blocks[0]));
        Assert.Equal("Ende", Plain(blocks[1]));
    }

    [Fact]
    public void Parse_TheShippedNotesFileIsUnderstood()
    {
        // The notes of the last release: real content must give headings and bullets, not one big paragraph.
        string root = FindRepositoryRoot();
        string file = Path.Combine(root, "release-notes", "v1.20.2.0.md");

        var blocks = ReleaseNotesText.Parse(File.ReadAllText(file));

        Assert.Contains(blocks, b => b.Kind == ReleaseNoteBlockKind.Heading);
        Assert.True(blocks.Count(b => b.Kind == ReleaseNoteBlockKind.Bullet) >= 5);
    }

    [Fact]
    public void ReadEmbedded_IsNullOrNonBlank()
    {
        // Embedded only when release-notes/v{Version}.md exists for the built version.
        string? text = ReleaseNotesText.ReadEmbedded();

        Assert.True(text == null || !string.IsNullOrWhiteSpace(text));
    }

    [Fact]
    public void ParseRelease_ReadsTheBodyAsNotes()
    {
        const string json = "{\"tag_name\":\"v1.21.0.0\",\"body\":\"## Neu\\n\\n- Punkt\",\"assets\":[]}";

        var info = UpdateService.ParseRelease(json)!;

        Assert.Equal("## Neu\n\n- Punkt", info.Notes);
    }

    [Fact]
    public void ParseRelease_ABlankOrMissingBodyIsNoNotes()
    {
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"v1.21.0.0\",\"body\":\"  \",\"assets\":[]}")!.Notes);
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"v1.21.0.0\",\"body\":null,\"assets\":[]}")!.Notes);
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"v1.21.0.0\",\"assets\":[]}")!.Notes);
    }

    [Fact]
    public void ParseRelease_ALongBodyIsCut()
    {
        string json = "{\"tag_name\":\"v1.21.0.0\",\"body\":\"" + new string('x', UpdateService.MaxNotesLength + 500) + "\",\"assets\":[]}";

        Assert.Equal(UpdateService.MaxNotesLength, UpdateService.ParseRelease(json)!.Notes!.Length);
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "release-notes"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("release-notes folder not found above " + AppContext.BaseDirectory);
    }
}
