using ArbeitszeitBericht.Helpers;
using ArbeitszeitBericht.Models;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

public class EditorUndoStackTests
{
    private static IReadOnlyList<(string Time, string Project)> S(params (string, string)[] rows) => rows;

    private static readonly IReadOnlyList<(string, string)> A = S(("08:00", "A"));
    private static readonly IReadOnlyList<(string, string)> B = S(("08:00", "A"), ("12:00", "B"));
    private static readonly IReadOnlyList<(string, string)> C = S(("08:00", "A"), ("12:00", "B"), ("17:00", "Feierabend"));

    [Fact]
    public void Empty_HasNothingToUndoOrRedo()
    {
        var stack = new EditorUndoStack();

        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
        Assert.Null(stack.Undo(A));
        Assert.Null(stack.Redo(A));
        Assert.False(stack.CanRedo);   // a failed undo leaves no redo step behind
    }

    [Fact]
    public void UndoAndRedo_WalkThroughTheStates()
    {
        // A -> B -> C: each commit point pushes the state before the change
        var stack = new EditorUndoStack();
        stack.Commit(A);
        stack.Commit(B);

        Assert.Equal(B, stack.Undo(C));
        Assert.Equal(A, stack.Undo(B));
        Assert.Null(stack.Undo(A));
        Assert.Equal(2, stack.RedoCount);

        Assert.Equal(B, stack.Redo(A));
        Assert.Equal(C, stack.Redo(B));
        Assert.Null(stack.Redo(C));
        Assert.Equal(2, stack.UndoCount);
    }

    [Fact]
    public void ANewCommitPoint_ClearsRedo()
    {
        var stack = new EditorUndoStack();
        stack.Commit(A);
        stack.Undo(B);
        Assert.True(stack.CanRedo);

        stack.Commit(A);

        Assert.False(stack.CanRedo);
        Assert.Equal(1, stack.UndoCount);
    }

    [Fact]
    public void History_IsCappedAt100_AndTheOldestStepsGo()
    {
        var stack = new EditorUndoStack();
        for (int i = 0; i < 150; i++)
        {
            stack.Commit(S((i.ToString(), "P")));
        }

        Assert.Equal(100, stack.UndoCount);

        // The newest step is state 149, the oldest kept is state 50
        var current = S(("now", "P"));
        IReadOnlyList<(string Time, string Project)>? last = null;
        int steps = 0;
        while (stack.Undo(current) is { } restored)
        {
            last = restored;
            current = restored;
            steps++;
        }
        Assert.Equal(100, steps);
        Assert.Equal("50", last![0].Time);
    }

    [Fact]
    public void Clear_EmptiesBothSides()
    {
        var stack = new EditorUndoStack();
        stack.Commit(A);
        stack.Undo(B);

        stack.Clear();

        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);
    }

    [Fact]
    public void AreEqual_ComparesRowsInOrder()
    {
        Assert.True(EditorUndoStack.AreEqual(A, S(("08:00", "A"))));
        Assert.True(EditorUndoStack.AreEqual(S(), S()));
        Assert.True(EditorUndoStack.AreEqual(null, null));
        Assert.False(EditorUndoStack.AreEqual(A, B));
        Assert.False(EditorUndoStack.AreEqual(A, S(("08:00", "a"))));            // case matters
        Assert.False(EditorUndoStack.AreEqual(A, S(("08:01", "A"))));
        Assert.False(EditorUndoStack.AreEqual(B, S(("12:00", "B"), ("08:00", "A"))));
        Assert.False(EditorUndoStack.AreEqual(A, null));
    }
}

public class SnapshotRestoreTests
{
    private static readonly DateTime Mon = new(2026, 3, 2);
    private static readonly DateTime Tue = new(2026, 3, 3);
    private static readonly DateTime Wed = new(2026, 3, 4);
    private static readonly DateTime Thu = new(2026, 3, 5);
    private static readonly DateTime Fri = new(2026, 3, 6);

    /// <summary>Everything the app reads for a period, as one comparable text.</summary>
    private static string Describe(TestDatabase db, DateTime from, DateTime to)
    {
        var (daily, projects, stats) = DatabaseService.ReadFilesInRange(db.DbPath, from, to);
        return string.Join("\n", new[]
        {
            string.Join(";", daily.Select(d => $"{d.FilePath}={d.Duration}/{d.PrimaryProject}")),
            string.Join(";", projects.Select(p => $"{p.Name}={p.Duration}")),
            string.Join(";", stats.Select(s => $"{s.StartTime}-{s.EndTime}/{s.BreakDuration}")),
            string.Join(";", db.RawRows()),
        });
    }

    [Fact]
    public void WorkDay_RemovedAndRestored()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Pause"), ("12:30", "ProjB"), ("17:00", "Feierabend"));
        string before = Describe(db, Mon, Fri);
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Mon);

        DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Mon, skipWeekends: true);
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, Mon));

        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(before, Describe(db, Mon, Fri));
        Assert.Equal(4, DatabaseService.GetEntriesForDate(db.DbPath, Mon).Count);
    }

    [Fact]
    public void BookedAbsenceDay_WithItsCapRow_RemovedAndRestored()
    {
        using var db = new TestDatabase();
        DatabaseService.SaveAbsenceRange(db.DbPath, Wed, Wed, "Urlaub", true, true, 0);
        string before = Describe(db, Mon, Fri);
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Wed, Wed);
        Assert.Equal(2, snapshot[0].Rows.Count);   // the entry and its zero-length cap

        DatabaseService.DeleteAbsenceRange(db.DbPath, Wed, Wed, true);
        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(before, Describe(db, Mon, Fri));
        Assert.Equal(1L, db.Scalar("SELECT COUNT(*) FROM TimeEntries WHERE DurationTicks = 0 AND StartTime = EndTime"));
    }

    [Fact]
    public void MixedDay_OverwrittenByABooking_Restored()
    {
        using var db = new TestDatabase();
        db.SaveDay(Thu, ("08:00", "Urlaub"), ("12:00", "ProjA"), ("16:00", "Feierabend"));   // half a day off, half work
        string before = Describe(db, Mon, Fri);
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Thu, Thu);

        DatabaseService.SaveAbsenceRange(db.DbPath, Thu, Thu, "Krankheit", true, true, 0);
        Assert.NotEqual(before, Describe(db, Mon, Fri));

        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(before, Describe(db, Mon, Fri));
    }

    [Fact]
    public void Booking_OverExistingAndEmptyDays_Restored_EmptyDaysStayEmpty()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("16:00", "Feierabend"));
        db.SaveDay(Wed, ("09:00", "ProjB"), ("12:00", "Feierabend"));
        string before = Describe(db, Mon, Fri);
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Fri);

        int booked = DatabaseService.SaveAbsenceRange(db.DbPath, Mon, Fri, "Urlaub", true, true, 0);
        Assert.Equal(5, booked);

        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(before, Describe(db, Mon, Fri));
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, Tue));
        Assert.Empty(DatabaseService.GetEntriesForDate(db.DbPath, Fri));
    }

    [Fact]
    public void Snapshot_ContainsEveryDateOfTheRange_EmptyOnesWithoutRows()
    {
        using var db = new TestDatabase();
        db.SaveDay(Tue, ("08:00", "ProjA"), ("09:00", "Feierabend"));

        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Wed);

        Assert.Equal(new[] { Mon, Tue, Wed }, snapshot.Select(d => d.Date));
        Assert.Empty(snapshot[0].Rows);
        Assert.Equal(2, snapshot[1].Rows.Count);
        Assert.Empty(snapshot[2].Rows);
        Assert.Empty(DatabaseService.SnapshotDays(db.DbPath, Wed, Mon));
    }

    [Fact]
    public void Restore_KeepsTheRowsExactly_SecondsAndOrderIncluded()
    {
        using var db = new TestDatabase();
        // A legacy-looking day: seconds in the times and an extra zero-length row.
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        db.Execute("UPDATE TimeEntries SET StartTime = '08:00:30', EndTime = '12:00:15', DurationTicks = 143850000000 WHERE DurationTicks > 0");
        db.Execute("INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId) SELECT '2026-03-02', '12:00:15', '12:00:15', 0, Id FROM Projects WHERE Name = 'ProjA'");
        var rowsBefore = db.RawRows();
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Mon);

        DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Mon, true);
        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(rowsBefore, db.RawRows());
    }

    [Fact]
    public void Restore_RecreatesAProjectThatWasDeletedMeanwhile()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Mon);

        DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Mon, true);
        var project = DatabaseService.GetAllProjects(db.DbPath).First(p => p.Name == "ProjA");
        DatabaseService.DeleteProject(db.DbPath, project.Id);

        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(new[] { ("08:00", "ProjA"), ("12:00", "Feierabend") },
                     DatabaseService.GetEntriesForDate(db.DbPath, Mon).Select(e => (e.Time, e.Project)));
    }

    [Fact]
    public void Restore_DropsTheReadCaches()
    {
        using var db = new TestDatabase();
        db.SaveDay(Mon, ("08:00", "ProjA"), ("12:00", "Feierabend"));
        var snapshot = DatabaseService.SnapshotDays(db.DbPath, Mon, Mon);
        DatabaseService.DeleteAbsenceRange(db.DbPath, Mon, Mon, true);
        Assert.False(DatabaseService.LoadMonthDayDetails(db.DbPath, Mon).ContainsKey(Mon));   // cached

        DatabaseService.RestoreDays(db.DbPath, snapshot);

        Assert.Equal(TimeSpan.FromHours(4), DatabaseService.LoadMonthDayDetails(db.DbPath, Mon)[Mon].Duration);
    }
}

public class ToastActionTests
{
    [Fact]
    public void ShowWithAction_PassesTheActionAndTheText()
    {
        ToastRequest? received = null;
        void Handler(ToastRequest request) => received = request;
        int ran = 0;

        ToastService.OnShowToast += Handler;
        try
        {
            ToastService.ShowWithAction("2 Tage entfernt", ToastType.Success, "Rückgängig", () => ran++);
        }
        finally
        {
            ToastService.OnShowToast -= Handler;
        }

        Assert.NotNull(received);
        Assert.Equal("2 Tage entfernt", received!.Message);
        Assert.Equal("Rückgängig", received.ActionText);
        Assert.Equal(ToastType.Success, received.Type);
        Assert.Equal(ToastService.ActionDurationMs, received.DurationMs);
        Assert.True(ToastService.ActionDurationMs >= 8000);

        received.Action!.Invoke();
        Assert.Equal(1, ran);
    }

    [Fact]
    public void ThePlainShortcuts_CarryNoAction()
    {
        var received = new List<ToastRequest>();
        void Handler(ToastRequest request) => received.Add(request);

        ToastService.OnShowToast += Handler;
        try
        {
            ToastService.Success("a");
            ToastService.Info("b");
            ToastService.Warning("c");
            ToastService.Error("d", 5000);
            ToastService.Show("   ");   // blank messages are not shown
        }
        finally
        {
            ToastService.OnShowToast -= Handler;
        }

        Assert.Equal(new[] { ToastType.Success, ToastType.Info, ToastType.Warning, ToastType.Error }, received.Select(r => r.Type));
        Assert.All(received, r => Assert.Null(r.Action));
        Assert.Equal(5000, received[3].DurationMs);
        Assert.Equal(2800, received[0].DurationMs);
    }
}
