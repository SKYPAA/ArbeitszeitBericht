using ArbeitszeitBericht.Helpers;

namespace ArbeitszeitBericht.Tests;

public class SqlSyntaxTests
{
    private static List<(string Text, SqlTokenKind Kind)> Lex(string sql) =>
        SqlSyntax.Tokenize(sql).Select(t => (sql.Substring(t.Start, t.Length), t.Kind)).ToList();

    [Fact]
    public void Select_ColorsKeywordsFunctionsNumbersAndStrings()
    {
        var tokens = Lex("select count(*), 'a''b', 42 from T where x >= 1.5");

        Assert.Contains(("select", SqlTokenKind.Keyword), tokens);
        Assert.Contains(("count", SqlTokenKind.Function), tokens);
        Assert.Contains(("'a''b'", SqlTokenKind.String), tokens);
        Assert.Contains(("42", SqlTokenKind.Number), tokens);
        Assert.Contains(("from", SqlTokenKind.Keyword), tokens);
        Assert.Contains(("where", SqlTokenKind.Keyword), tokens);
        Assert.Contains(("1.5", SqlTokenKind.Number), tokens);
        // Plain identifiers are not colored.
        Assert.DoesNotContain(tokens, t => t.Text == "T" || t.Text == "x");
    }

    [Fact]
    public void Comments_LineAndBlock_AreOneTokenEach()
    {
        var tokens = Lex("SELECT 1 -- note\r\n/* multi\r\nline */ SELECT 2");

        Assert.Contains(("-- note", SqlTokenKind.Comment), tokens);
        Assert.Contains(("/* multi\r\nline */", SqlTokenKind.Comment), tokens);
    }

    [Fact]
    public void KeywordInsideStringOrComment_IsNotAKeyword()
    {
        var tokens = Lex("SELECT 'from where' -- select");

        Assert.Equal(3, tokens.Count);
        Assert.Equal(SqlTokenKind.String, tokens[1].Kind);
        Assert.Equal(SqlTokenKind.Comment, tokens[2].Kind);
    }

    [Fact]
    public void UnterminatedString_And_Comment_RunToTheEnd()
    {
        var str = SqlSyntax.Tokenize("SELECT 'abc");
        Assert.Equal(SqlTokenKind.String, str[^1].Kind);
        Assert.Equal("SELECT 'abc".Length, str[^1].End);

        var comment = SqlSyntax.Tokenize("SELECT /* abc");
        Assert.Equal(SqlTokenKind.Comment, comment[^1].Kind);
        Assert.Equal("SELECT /* abc".Length, comment[^1].End);
    }

    [Fact]
    public void QuotedIdentifiers_Types_Parameters_AndReplaceFunction()
    {
        var tokens = Lex("CREATE TABLE \"a b\" ([c d] INTEGER, e TEXT); SELECT replace(x, :p, @q), IN (1)");

        Assert.Contains(("\"a b\"", SqlTokenKind.QuotedIdentifier), tokens);
        Assert.Contains(("[c d]", SqlTokenKind.QuotedIdentifier), tokens);
        Assert.Contains(("INTEGER", SqlTokenKind.Type), tokens);
        Assert.Contains(("replace", SqlTokenKind.Function), tokens);
        Assert.Contains((":p", SqlTokenKind.Parameter), tokens);
        Assert.Contains(("@q", SqlTokenKind.Parameter), tokens);
        Assert.Contains(("IN", SqlTokenKind.Keyword), tokens);
    }

    [Fact]
    public void TokensAreOrdered_AndNeverOverlap()
    {
        var tokens = SqlSyntax.Tokenize("SELECT a, 'x' /* c */ FROM t WHERE y = 0x1F -- end");
        for (int i = 1; i < tokens.Count; i++)
        {
            Assert.True(tokens[i].Start >= tokens[i - 1].End);
        }
    }

    [Fact]
    public void EmptyText_GivesNoTokens() => Assert.Empty(SqlSyntax.Tokenize(""));
}
