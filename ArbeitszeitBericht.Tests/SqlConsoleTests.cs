using System.IO;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class SqlConsoleTests
{
    [Fact]
    public void Select_ReturnsColumnsAndRows()
    {
        using var db = new TestDatabase();
        db.SaveDay(new DateTime(2026, 3, 2), ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var result = SqlConsoleService.Execute(db.DbPath, "SELECT Name FROM Projects WHERE Name = 'ProjA'", allowWrite: false);

        Assert.Null(result.Error);
        Assert.Equal(new[] { "Name" }, result.Columns);
        Assert.Single(result.Rows);
        Assert.Equal("ProjA", result.Rows[0][0]);
    }

    [Fact]
    public void TablesPreset_ListsOnlyUserTables()
    {
        using var db = new TestDatabase();

        var result = SqlConsoleService.Execute(db.DbPath, SqlConsoleService.TablesQuery, allowWrite: false);

        Assert.Null(result.Error);
        var names = result.Rows.Select(r => r[0]).ToList();
        Assert.Contains("Projects", names);
        Assert.Contains("TimeEntries", names);
        Assert.DoesNotContain(names, n => n!.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n!.StartsWith("IX_", StringComparison.Ordinal));
    }

    [Fact]
    public void Null_And_Blob_AreFormatted()
    {
        using var db = new TestDatabase();

        var result = SqlConsoleService.Execute(db.DbPath, "SELECT NULL AS n, x'0102' AS b, 1.5 AS d, 7 AS i", allowWrite: false);

        Assert.Null(result.Error);
        Assert.Null(result.Rows[0][0]);
        Assert.Equal("BLOB (2 Bytes)", result.Rows[0][1]);
        Assert.Equal("1.5", result.Rows[0][2]);
        Assert.Equal("7", result.Rows[0][3]);
    }

    [Fact]
    public void ReadOnlyMode_RefusesWrites_AndLeavesTheDataAlone()
    {
        using var db = new TestDatabase();
        db.SaveDay(new DateTime(2026, 3, 2), ("08:00", "ProjA"), ("12:00", "Feierabend"));

        var result = SqlConsoleService.Execute(db.DbPath, "DELETE FROM TimeEntries", allowWrite: false);

        Assert.NotNull(result.Error);
        Assert.NotEqual(0L, db.Scalar("SELECT COUNT(*) FROM TimeEntries"));
    }

    [Fact]
    public void WriteMode_ChangesTheData_AndReportsAffectedRows()
    {
        using var db = new TestDatabase();
        db.SaveDay(new DateTime(2026, 3, 2), ("08:00", "ProjA"), ("12:00", "Feierabend"));
        long before = (long)db.Scalar("SELECT COUNT(*) FROM TimeEntries")!;

        var result = SqlConsoleService.Execute(db.DbPath, "DELETE FROM TimeEntries", allowWrite: true);

        Assert.Null(result.Error);
        Assert.False(result.HasResultSet);
        Assert.Equal((int)before, result.RecordsAffected);
        Assert.Equal(0L, db.Scalar("SELECT COUNT(*) FROM TimeEntries"));
    }

    [Fact]
    public void SyntaxError_IsReturnedAsError_NotThrown()
    {
        using var db = new TestDatabase();

        var result = SqlConsoleService.Execute(db.DbPath, "SELEKT 1", allowWrite: false);

        Assert.NotNull(result.Error);
        Assert.False(result.HasResultSet);
    }

    [Fact]
    public void MultipleStatements_ShowTheLastResultSet()
    {
        using var db = new TestDatabase();

        var result = SqlConsoleService.Execute(db.DbPath, "SELECT 1 AS a; SELECT 2 AS b;", allowWrite: false);

        Assert.Null(result.Error);
        Assert.Equal(new[] { "b" }, result.Columns);
        Assert.Equal("2", result.Rows[0][0]);
        Assert.Equal(2, result.StatementCount);
    }

    [Fact]
    public void BigResult_IsCutAtTheLimit()
    {
        using var db = new TestDatabase();

        var result = SqlConsoleService.Execute(db.DbPath,
            $"WITH RECURSIVE c(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM c WHERE n < {SqlConsoleService.MaxRows + 10}) SELECT n FROM c",
            allowWrite: false);

        Assert.Null(result.Error);
        Assert.Equal(SqlConsoleService.MaxRows, result.Rows.Count);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void EmptyInput_AndMissingDatabase_GiveAnError()
    {
        using var db = new TestDatabase();

        Assert.NotNull(SqlConsoleService.Execute(db.DbPath, "   ", allowWrite: false).Error);
        Assert.NotNull(SqlConsoleService.Execute(Path.Combine(db.Folder, "nope.db"), "SELECT 1", allowWrite: false).Error);
    }
}
