using System.IO;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;
using Microsoft.Data.Sqlite;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// A fresh, empty database in its own temp folder. The app never creates a database file itself
/// (the user picks an existing one; <see cref="DatabaseService.DatabaseExists"/> requires the
/// file), so the fixture creates an empty file and lets InitializeDatabase build the schema.
/// DatabaseService keeps static per-file state (init set, read cache): every test gets a unique
/// path and Dispose resets that state before the folder is deleted. The daily auto-backup may
/// create a "Backups" folder next to the file; it goes away with the folder.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public string Folder { get; }

    /// <summary>The database file. Like <c>Settings.FolderPath</c> in the app, this is a file path.</summary>
    public string DbPath { get; }

    public TestDatabase(bool initialize = true)
    {
        Folder = Path.Combine(Path.GetTempPath(), "ArbeitszeitBerichtTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        DbPath = Path.Combine(Folder, "Arbeitszeiten.db");
        File.Create(DbPath).Dispose();

        if (initialize)
        {
            DatabaseService.InitializeDatabase(DbPath);
        }
    }

    /// <summary>Saves one day through the editor's save path: rows are (time, project), the last row is the cap.</summary>
    public void SaveDay(DateTime date, params (string Time, string Project)[] rows)
    {
        var entries = rows.Select(r => new TimeEntryItem { Time = r.Time, Project = r.Project }).ToList();
        DatabaseService.SaveEntriesForDate(DbPath, date, entries);
    }

    public void SetTargetHours(TargetHoursConfig config) => DatabaseService.SaveTargetHoursConfig(DbPath, config);

    /// <summary>Runs a scalar query against the file (for assertions on the schema).</summary>
    public object? Scalar(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        DatabaseService.ResetDatabaseInitialization(DbPath);
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp folder is harmless; never fail a test run over it.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
