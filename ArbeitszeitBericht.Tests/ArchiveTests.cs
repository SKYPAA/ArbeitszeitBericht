using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class ArchiveMigrationTests
{
    // The schema as it was at v5: v4 tables plus the two v5 indexes, no Projects.IsArchived.
    private const string V5Schema = @"
        CREATE TABLE Projects (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE, TfsId INTEGER);
        CREATE TABLE TimeEntries (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, EntryDate TEXT NOT NULL, StartTime TEXT NOT NULL,
            EndTime TEXT NOT NULL, DurationTicks INTEGER NOT NULL, ProjectId INTEGER NOT NULL REFERENCES Projects(Id));
        CREATE TABLE AppSettings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL);
        CREATE TABLE KeystrokeActivity (EntryDate TEXT NOT NULL, MinuteOfDay INTEGER NOT NULL, KeyCount INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (EntryDate, MinuteOfDay));
        CREATE INDEX IX_TimeEntries_EntryDate_StartTime ON TimeEntries(EntryDate, StartTime);
        CREATE INDEX IX_TimeEntries_ProjectId ON TimeEntries(ProjectId);
        INSERT INTO Projects (Name) VALUES ('ProjA');
        INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId) VALUES ('2026-03-02', '08:00:00', '12:00:00', 144000000000, 1);
        INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId) VALUES ('2026-03-02', '12:00:00', '12:00:00', 0, 1);
        PRAGMA user_version = 5;";

    private static bool HasColumn(TestDatabase db, string table, string column) =>
        db.Query($"PRAGMA table_info({table})").Any(row => row.Split('|')[1] == column);

    [Fact]
    public void FreshDatabase_ReachesV6_WithTheColumn()
    {
        using var db = new TestDatabase();

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
        Assert.True(HasColumn(db, "Projects", "IsArchived"));
    }

    [Fact]
    public void V5Database_IsMigratedToV6_AndKeepsItsData()
    {
        using var db = new TestDatabase(initialize: false);
        db.Execute(V5Schema);
        Assert.False(HasColumn(db, "Projects", "IsArchived"));

        DatabaseService.InitializeDatabase(db.DbPath);

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
        Assert.True(HasColumn(db, "Projects", "IsArchived"));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'IX_TimeEntries_ProjectId'"));

        var project = Assert.Single(DatabaseService.GetAllProjects(db.DbPath), p => p.Name == "ProjA");
        Assert.False(project.IsArchived);
        Assert.Equal(2, project.UsageCount);   // the entry and its zero-length cap
        Assert.Equal(new[] { ("08:00", "ProjA"), ("12:00", "ProjA") },
                     DatabaseService.GetEntriesForDate(db.DbPath, new DateTime(2026, 3, 2)).Select(e => (e.Time, e.Project)));
    }

    [Fact]
    public void V5Database_WithTheColumnAlreadyThere_IsStillMigrated()
    {
        // An earlier run added the column but did not get to bump the version.
        using var db = new TestDatabase(initialize: false);
        db.Execute(V5Schema);
        db.Execute("ALTER TABLE Projects ADD COLUMN IsArchived INTEGER NOT NULL DEFAULT 0");

        DatabaseService.InitializeDatabase(db.DbPath);

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void InitializingTwice_DoesNotFail()
    {
        using var db = new TestDatabase();

        DatabaseService.ResetDatabaseInitialization(db.DbPath);
        DatabaseService.InitializeDatabase(db.DbPath);

        Assert.Equal(6L, db.Scalar("PRAGMA user_version"));
    }
}

public class ArchiveProjectTests
{
    private static readonly DateTime Day = new(2026, 3, 2);

    private static long IdOf(TestDatabase db, string name) =>
        DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == name).Id;

    [Fact]
    public void ArchivedProject_IsMissingFromTheAutocomplete_ButStillListedAndSummed()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "ProjB"), ("16:00", "Feierabend"));
        Assert.Contains("ProjA", DatabaseService.GetUniqueProjects(db.DbPath));   // also fills the read cache

        Assert.True(DatabaseService.SetProjectArchived(db.DbPath, IdOf(db, "ProjA"), true));

        var autocomplete = DatabaseService.GetUniqueProjects(db.DbPath);
        Assert.DoesNotContain("ProjA", autocomplete);
        Assert.Contains("ProjB", autocomplete);

        // Everything else still sees it: the project list, the day's rows and the period summary
        var archived = DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "ProjA");
        Assert.True(archived.IsArchived);
        Assert.Equal(new[] { "ProjA", "ProjB", "Feierabend" },
                     DatabaseService.GetEntriesForDate(db.DbPath, Day).Select(e => e.Project));
        var summary = DatabaseService.CalculatePeriodSummary(db.DbPath, Day, Day);
        Assert.Equal(TimeSpan.FromHours(4), summary.ProjectSummaries.Single(p => p.Name == "ProjA").Duration);
        Assert.Equal(TimeSpan.FromHours(8), summary.TotalActualDuration);
        Assert.Single(DatabaseService.GetProjectDays(db.DbPath, "ProjA"));
    }

    [Fact]
    public void Restoring_BringsTheProjectBackIntoTheAutocomplete()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        long id = IdOf(db, "ProjA");
        DatabaseService.SetProjectArchived(db.DbPath, id, true);
        Assert.DoesNotContain("ProjA", DatabaseService.GetUniqueProjects(db.DbPath));

        Assert.True(DatabaseService.SetProjectArchived(db.DbPath, id, false));

        Assert.Contains("ProjA", DatabaseService.GetUniqueProjects(db.DbPath));
        Assert.False(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "ProjA").IsArchived);
    }

    [Fact]
    public void RowsThatUseAnArchivedProject_SaveToTheSameProject_WhichStaysArchived()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        long id = IdOf(db, "ProjA");
        DatabaseService.SetProjectArchived(db.DbPath, id, true);

        // Typing the archived name (or saving a day that already has it) still works
        db.SaveDay(Day.AddDays(1), ("09:00", "ProjA"), ("11:00", "Feierabend"));

        var projects = DatabaseService.GetAllProjects(db.DbPath).Where(p => p.Name == "ProjA").ToList();
        var single = Assert.Single(projects);
        Assert.Equal(id, single.Id);
        Assert.True(single.IsArchived);
        Assert.Equal(2, DatabaseService.GetProjectDays(db.DbPath, "ProjA").Count);
    }

    [Theory]
    [InlineData("Pause")]
    [InlineData("Feierabend")]
    [InlineData("Urlaub")]
    [InlineData("Krankheit")]
    [InlineData("Berufsschule")]
    [InlineData("Freizeitausgleich")]
    [InlineData("Feiertag")]
    [InlineData("Gelöscht")]
    public void ProjectsThatMustStayAvailable_CannotBeArchived(string name)
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", name), ("12:00", "Feierabend"));

        Assert.False(DatabaseService.CanArchiveProject(name));
        Assert.False(DatabaseService.SetProjectArchived(db.DbPath, IdOf(db, name), true));
        Assert.False(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == name).IsArchived);
        Assert.False(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == name).CanBeArchived);
    }

    [Theory]
    [InlineData("ProjA", true)]
    [InlineData("  ProjA ", true)]
    [InlineData("Allgemein", true)]
    [InlineData("", false)]
    [InlineData("  urlaub ", false)]
    [InlineData("PAUSE", false)]
    public void CanArchiveProject(string name, bool expected) =>
        Assert.Equal(expected, DatabaseService.CanArchiveProject(name));

    [Fact]
    public void UnknownProject_IsNotArchived()
    {
        using var db = new TestDatabase();

        Assert.False(DatabaseService.SetProjectArchived(db.DbPath, 12345, true));
    }

    [Fact]
    public void Merge_KeepsTheFlagOfTheTarget()
    {
        using var db = new TestDatabase();
        db.SaveDay(Day, ("08:00", "Source"), ("10:00", "Target"), ("12:00", "Feierabend"));

        // archived source -> active target: the target stays active
        DatabaseService.SetProjectArchived(db.DbPath, IdOf(db, "Source"), true);
        DatabaseService.MergeProjects(db.DbPath, IdOf(db, "Source"), IdOf(db, "Target"), null);
        Assert.False(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "Target").IsArchived);
        Assert.Contains("Target", DatabaseService.GetUniqueProjects(db.DbPath));

        // active source -> archived target: the target stays archived
        db.SaveDay(Day.AddDays(1), ("08:00", "Other"), ("10:00", "Feierabend"));
        DatabaseService.SetProjectArchived(db.DbPath, IdOf(db, "Target"), true);
        DatabaseService.MergeProjects(db.DbPath, IdOf(db, "Other"), IdOf(db, "Target"), null);
        Assert.True(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "Target").IsArchived);
    }

    [Fact]
    public void ANewProject_IsNotArchived()
    {
        using var db = new TestDatabase();

        DatabaseService.AddProject(db.DbPath, "Brand new", null);

        Assert.False(DatabaseService.GetAllProjects(db.DbPath).Single(p => p.Name == "Brand new").IsArchived);
    }
}
