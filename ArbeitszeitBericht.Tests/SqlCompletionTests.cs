using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class SqlCompletionTests
{
    private static readonly SqlSchema Schema = new(new Dictionary<string, IReadOnlyList<string>>
    {
        ["Projects"] = new[] { "Id", "Name", "TfsId", "IsArchived" },
        ["TimeEntries"] = new[] { "Id", "EntryDate", "StartTime", "ProjectId" },
        ["Time Off"] = new[] { "Id", "Reason" }
    });

    // The caret is marked with '|' in the text.
    private static SqlCompletionResult? At(string textWithCaret, bool force = false)
    {
        int caret = textWithCaret.IndexOf('|');
        string text = textWithCaret.Remove(caret, 1);
        return SqlCompletion.Get(text, caret, Schema, force);
    }

    private static List<string> Names(SqlCompletionResult? result) =>
        result == null ? new List<string>() : result.Matching.Select(s => s.Text).ToList();

    [Fact]
    public void AfterFrom_SuggestsOnlyTables()
    {
        var result = At("SELECT * FROM Ti|");

        Assert.Equal(new[] { "TimeEntries", "Time Off" }, Names(result));
        Assert.All(result!.Matching, s => Assert.Equal(SqlSuggestionKind.Table, s.Kind));
    }

    [Fact]
    public void AfterJoin_And_Update_And_InsertInto_SuggestTables()
    {
        Assert.Contains("Projects", Names(At("SELECT * FROM TimeEntries JOIN Pr|")));
        Assert.Contains("Projects", Names(At("UPDATE Pr|")));
        Assert.Contains("Projects", Names(At("INSERT INTO Pr|")));
    }

    [Fact]
    public void DotAfterTable_SuggestsItsColumns_WithoutPrefix()
    {
        var result = At("SELECT Projects.| FROM Projects");

        Assert.Equal(new[] { "Id", "Name", "TfsId", "IsArchived" }, Names(result));
        Assert.All(result!.Matching, s => Assert.Equal(SqlSuggestionKind.Column, s.Kind));
    }

    [Fact]
    public void DotAfterAlias_ResolvesTheAliasedTable_EvenWhenTheFromComesLater()
    {
        Assert.Equal(new[] { "EntryDate" }, Names(At("SELECT e.En| FROM TimeEntries e")));
        Assert.Equal(new[] { "EntryDate" }, Names(At("SELECT e.En| FROM TimeEntries AS e JOIN Projects p ON p.Id = e.ProjectId")));
        Assert.Equal(new[] { "Name" }, Names(At("SELECT * FROM TimeEntries e JOIN Projects p ON p.Id = e.ProjectId WHERE p.Na|")));
    }

    [Fact]
    public void ConsecutiveJoins_AreAllRecognized()
    {
        // JOIN a JOIN b: the second table must not be swallowed as the first one's alias.
        var result = At("SELECT Re| FROM Projects JOIN \"Time Off\" JOIN TimeEntries");

        // Columns come before keywords like REGEXP / RENAME.
        Assert.Equal("Reason", Names(result)[0]);
    }

    [Fact]
    public void SelectList_SuggestsColumnsOfTheStatementsTables_FirstThenKeywords()
    {
        var result = At("SELECT St| FROM TimeEntries");

        Assert.Equal("StartTime", Names(result)[0]);
    }

    [Fact]
    public void SelectListBeforeAnyFrom_SuggestsColumnsOfAllTables()
    {
        Assert.Contains("Name", Names(At("SELECT Na|")));
        Assert.Contains("Reason", Names(At("SELECT Re|")));
    }

    [Fact]
    public void ColumnsOfOtherStatements_AreNotSuggested()
    {
        var result = At("SELECT * FROM Projects; SELECT En| FROM Projects");

        Assert.DoesNotContain("EntryDate", Names(result));
    }

    [Fact]
    public void Keywords_AndFunctions_AreSuggested()
    {
        var keywords = At("SELECT * FROM Projects WH|");
        Assert.Equal(new[] { "WHEN", "WHERE" }, Names(keywords));

        var functions = At("SELECT COU|");
        var count = functions!.Matching.Single(s => s.Text == "COUNT");
        Assert.Equal(SqlSuggestionKind.Function, count.Kind);
    }

    [Fact]
    public void AutoTrigger_NeedsTwoLetters_ButStrgSpaceDoesNot()
    {
        Assert.Null(At("S|"));
        Assert.NotNull(At("S|", force: true));
        Assert.NotNull(At("SELECT * FROM |", force: true));
    }

    [Fact]
    public void AlreadyCompleteWord_StaysQuiet_WhenTypedAutomatically()
    {
        Assert.Null(At("SELECT * FROM Projects|"));
        Assert.NotNull(At("SELECT * FROM Projects|", force: true));
    }

    [Fact]
    public void InsideStringOrComment_OrAfterANumber_NothingIsSuggested()
    {
        Assert.Null(At("SELECT * FROM Projects WHERE Name = 'Pro|'"));
        Assert.Null(At("SELECT * FROM Projects -- Pro|"));
        Assert.Null(At("SELECT /* Pro| */ 1"));
        Assert.Null(At("SELECT 12ab|"));
        Assert.Null(At("SELECT * FROM Projects WHERE Name = 'Pro|"));
    }

    [Fact]
    public void ClosedString_EndsTheQuietZone()
    {
        Assert.NotNull(At("SELECT 'a' FROM Pr|"));
    }

    [Fact]
    public void StartOffset_IsWhereTheTypedWordBegins()
    {
        var result = At("SELECT * FROM Pr|");

        Assert.Equal("SELECT * FROM ".Length, result!.StartOffset);
        Assert.Equal("Pr", result.Prefix);
    }

    [Fact]
    public void NamesWithSpaces_AreQuotedOnInsert()
    {
        // "Time O" is not a word the user can type: only the part after the space is the prefix (one letter: quiet).
        Assert.Null(At("SELECT * FROM Time O|"));

        var all = At("SELECT * FROM T|", force: true)!.Matching.ToList();
        Assert.Equal("\"Time Off\"", all.Single(s => s.Text == "Time Off").InsertText);
        Assert.Equal("TimeEntries", all.Single(s => s.Text == "TimeEntries").InsertText);
    }

    [Fact]
    public void ColumnNamedLikeAKeyword_IsQuotedOnInsert()
    {
        Assert.Equal("\"Order\"", new SqlSuggestion("Order", SqlSuggestionKind.Column).InsertText);
        Assert.Equal("Name", new SqlSuggestion("Name", SqlSuggestionKind.Column).InsertText);
    }

    [Fact]
    public void EmptySchema_StillSuggestsKeywords()
    {
        var result = SqlCompletion.Get("SEL", 3, SqlSchema.Empty, force: false);

        Assert.Equal(new[] { "SELECT" }, result!.Matching.Select(s => s.Text));
    }

    [Fact]
    public void LoadSchema_ReadsTablesAndColumns_WithoutInternalTables()
    {
        using var db = new TestDatabase();

        var schema = SqlConsoleService.LoadSchema(db.DbPath);

        Assert.Contains("Projects", schema.Tables.Keys);
        Assert.Contains("Name", schema.ColumnsOf("projects")!); // case-insensitive
        Assert.Contains("EntryDate", schema.ColumnsOf("TimeEntries")!);
        Assert.DoesNotContain(schema.Tables.Keys, k => k.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void LoadSchema_OfAMissingDatabase_IsEmpty()
    {
        Assert.Empty(SqlConsoleService.LoadSchema(@"C:\does\not\exist.db").Tables);
    }
}
