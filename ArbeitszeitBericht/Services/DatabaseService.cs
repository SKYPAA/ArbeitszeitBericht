namespace ArbeitszeitBericht.Services
{
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Linq;
  using Microsoft.Data.Sqlite;
  using Helpers;
  using Models;
  using Serilog;

  public class DatabaseService
  {
    private const int CurrentSchemaVersion = 6;
    private static readonly List<string> excludedProjects = ["Pause", "Feierabend"];
    private static readonly HashSet<string> _initializedDatabases = new(StringComparer.OrdinalIgnoreCase);
    // Held for the whole of InitializeDatabase, so two threads (at startup: the background
    // dashboard load and the UI thread) never run the migrations or the daily backup at once.
    private static readonly object _initLock = new();

    public static void ResetDatabaseInitialization(string? path = null)
    {
      lock (_initializedDatabases)
      {
        if (string.IsNullOrEmpty(path))
        {
          _initializedDatabases.Clear();
        }
        else
        {
          string dbPath = GetDatabasePath(path);
          _initializedDatabases.Remove(dbPath);
        }
      }
      InvalidateReadCache(path);
    }

    // -------------------------------------------------------------------------
    // Read cache
    // -------------------------------------------------------------------------
    // The UI repeats a few reads constantly: the target hours (nearly every operation), the
    // project name list (every editor tab) and the month heatmap (every calendar and DatePicker
    // month). They are cached per database file. Every write in this class calls
    // InvalidateReadCache; in addition a cache is dropped whenever the file's last-write time or
    // size changed, so writes from outside (another app instance, FileService) are seen too.
    // (That check relies on the default rollback journal: in WAL mode commits only touch the
    // -wal file, so it would have to watch that file as well.) Callers always get copies.

    private sealed class ReadCache
    {
      public (long Ticks, long Length) Stamp;
      public long Generation;
      public TargetHoursConfig? TargetHours;
      public List<string>? UniqueProjects;
      public readonly Dictionary<DateTime, Dictionary<DateTime, DayDetails>> Months = new();
      public OvertimeHistory? Overtime;
    }

    // Every day with entries (ascending) and the running sum of their overtime deltas, so the
    // balance before any date is a binary search instead of a read of the whole history.
    // PrefixTicks[i] = sum of the deltas of Dates[0 .. i-1] (length Dates.Length + 1).
    private sealed class OvertimeHistory
    {
      public required DateTime[] Dates;
      public required long[] PrefixTicks;
    }

    private static readonly Dictionary<string, ReadCache> _readCaches = new(StringComparer.OrdinalIgnoreCase);

    private static (long Ticks, long Length) GetFileStamp(string dbPath)
    {
      var info = new FileInfo(dbPath);
      return info.Exists ? (info.LastWriteTimeUtc.Ticks, info.Length) : (0, 0);
    }

    /// <summary>Drops the cached reads of one database (or of all, when no path is given).</summary>
    public static void InvalidateReadCache(string? directoryPath = null)
    {
      lock (_readCaches)
      {
        if (string.IsNullOrEmpty(directoryPath))
        {
          foreach (var cache in _readCaches.Values) ClearReadCache(cache, default);
        }
        else if (_readCaches.TryGetValue(GetDatabasePath(directoryPath), out var cache))
        {
          ClearReadCache(cache, default);
        }
      }
    }

    // Call under lock (_readCaches).
    private static void ClearReadCache(ReadCache cache, (long, long) stamp)
    {
      cache.Stamp = stamp;
      cache.Generation++;
      cache.TargetHours = null;
      cache.UniqueProjects = null;
      cache.Months.Clear();
      cache.Overtime = null;
    }

    /// <summary>
    /// Returns the cached value or loads it. The file stamp is taken before loading and the
    /// result is only stored if no write happened meanwhile (same stamp and generation), so a
    /// slow read on a background thread can never put stale data into the cache.
    /// </summary>
    private static T GetOrLoadCached<T>(string directoryPath, Func<ReadCache, T?> get, Action<ReadCache, T> set, Func<T> load) where T : class
    {
      string dbPath = GetDatabasePath(directoryPath);
      var stamp = GetFileStamp(dbPath);
      long generation;
      lock (_readCaches)
      {
        if (!_readCaches.TryGetValue(dbPath, out var cache))
        {
          _readCaches[dbPath] = cache = new ReadCache { Stamp = stamp };
        }
        else if (cache.Stamp != stamp)
        {
          ClearReadCache(cache, stamp);
        }

        var hit = get(cache);
        if (hit != null) return hit;
        generation = cache.Generation;
      }

      T value = load();

      lock (_readCaches)
      {
        if (_readCaches.TryGetValue(dbPath, out var cache) && cache.Generation == generation && cache.Stamp == stamp)
        {
          set(cache, value);
        }
      }
      return value;
    }

    public static string GetDatabasePath(string path)
    {
      if (string.IsNullOrWhiteSpace(path)) return string.Empty;
      if (File.Exists(path)) return path;
      if (Directory.Exists(path)) return Path.Combine(path, "Arbeitszeiten.db");
      if (path.EndsWith(".db", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".sqlite", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".sqlite3", StringComparison.OrdinalIgnoreCase)) return path;
      return Path.Combine(path, "Arbeitszeiten.db");
    }

    public static bool DatabaseExists(string directoryPath)
    {
      return File.Exists(GetDatabasePath(directoryPath));
    }

    public static DateTime? GetEarliestEntryDate(string directoryPath)
    {
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return null;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = "SELECT MIN(EntryDate) FROM TimeEntries";
      var result = command.ExecuteScalar();

      if (result != null && result != DBNull.Value)
      {
        string str = result.ToString()!;
        if (DateTime.TryParseExact(str, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime dt))
        {
          return dt.Date;
        }
      }
      return null;
    }

    // -------------------------------------------------------------------------
    // Schema initialisation & migration
    // -------------------------------------------------------------------------

    public static string? CreateBackup(string directoryPath)
    {
      try
      {
        string dbPath = GetDatabasePath(directoryPath);
        if (!File.Exists(dbPath)) return null;

        string backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? directoryPath, "Backups");
        if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);

        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backupPath = Path.Combine(backupDir, $"Arbeitszeiten_{timestamp}.db.bak");

        File.Copy(dbPath, backupPath, overwrite: true);
        Log.Information("Datensicherung erfolgreich erstellt: {BackupPath}", backupPath);

        int retentionDays = Properties.Settings.Default.BackupRetentionDays;
        if (retentionDays > 0)
        {
          CleanOldBackups(directoryPath, retentionDays);
        }

        return backupPath;
      }
      catch (Exception ex)
      {
        Log.Error(ex, "Fehler beim Erstellen der Datensicherung");
        return null;
      }
    }

    public static int CleanOldBackups(string directoryPath, int retentionDays)
    {
      if (retentionDays <= 0) return 0;
      try
      {
        string dbPath = GetDatabasePath(directoryPath);
        string backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? directoryPath, "Backups");
        if (!Directory.Exists(backupDir)) return 0;

        DateTime cutoff = DateTime.Now.AddDays(-retentionDays);
        var files = new DirectoryInfo(backupDir).GetFiles("*.db.bak");
        int deleted = 0;
        foreach (var file in files)
        {
          DateTime fileDate = file.LastWriteTime;
          // Attempt to extract timestamp from filename pattern: Arbeitszeiten_yyyyMMdd_HHmmss.db.bak or Arbeitszeiten_yyyyMMdd.db.bak
          string name = Path.GetFileNameWithoutExtension(file.Name); // e.g. Arbeitszeiten_20240101_120000.db
          if (name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
          {
            name = Path.GetFileNameWithoutExtension(name); // e.g. Arbeitszeiten_20240101_120000
          }

          if (name.StartsWith("Arbeitszeiten_", StringComparison.OrdinalIgnoreCase))
          {
            string datePart = name.Substring("Arbeitszeiten_".Length);
            if (datePart.Length >= 8 && DateTime.TryParseExact(datePart.Substring(0, 8), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsedDate))
            {
              fileDate = parsedDate;
            }
          }

          if (fileDate < cutoff)
          {
            try
            {
              file.Delete();
              deleted++;
              Log.Information("Altes Backup gelöscht: {FileName} (Datum: {Date:dd.MM.yyyy}, älter als {Days} Tage)", file.Name, fileDate, retentionDays);
            }
            catch (Exception delEx)
            {
              Log.Warning(delEx, "Konnte altes Backup {FileName} nicht löschen", file.Name);
            }
          }
        }
        if (deleted > 0)
        {
          Log.Information("Backup-Bereinigung abgeschlossen: {Count} alte Backups entfernt (Aufbewahrungsfrist: {Days} Tage).", deleted, retentionDays);
        }
        else
        {
          Log.Debug("Backup-Bereinigung geprüft: Keine Backups älter als {Days} Tage gefunden.", retentionDays);
        }
        return deleted;
      }
      catch (Exception ex)
      {
        Log.Error(ex, "Fehler beim Bereinigen alter Backups");
        return 0;
      }
    }

    public static (bool Success, string Message) RestoreBackup(string directoryPath, string backupFilePath)
    {
      try
      {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
          return (false, "Die ausgewählte Backup-Datei existiert nicht.");
        }

        string dbPath = GetDatabasePath(directoryPath);

        // 1. Create safety backup of current database state if it exists
        if (File.Exists(dbPath))
        {
          string backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? directoryPath, "Backups");
          if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
          string preRestorePath = Path.Combine(backupDir, $"Arbeitszeiten_PreRestore_{DateTime.Now:yyyyMMdd_HHmmss}.db.bak");
          File.Copy(dbPath, preRestorePath, overwrite: true);
          Log.Information("Sicherheitsbackup vor Wiederherstellung erstellt: {PreRestorePath}", preRestorePath);
        }

        // 2. Clear SQLite connection pools to release file lock
        SqliteConnection.ClearAllPools();

        // 3. Copy backup file over active database
        File.Copy(backupFilePath, dbPath, overwrite: true);

        // 4. Initialize database & verify schema
        ResetDatabaseInitialization(directoryPath);
        InitializeDatabase(directoryPath);

        Log.Information("Backup erfolgreich wiederhergestellt: {BackupPath} -> {DbPath}", backupFilePath, dbPath);
        return (true, "Das Backup wurde erfolgreich wiederhergestellt.");
      }
      catch (Exception ex)
      {
        Log.Error(ex, "Fehler beim Wiederherstellen des Backups");
        return (false, $"Fehler bei der Wiederherstellung: {ex.Message}");
      }
    }

    public static (bool Success, long BytesSaved, string Message) OptimizeDatabase(string directoryPath)
    {
      try
      {
        string dbPath = GetDatabasePath(directoryPath);
        if (!File.Exists(dbPath)) return (false, 0, "Datenbankdatei nicht gefunden.");

        long sizeBefore = new FileInfo(dbPath).Length;
        using (var connection = new SqliteConnection($"Data Source={dbPath}"))
        {
          connection.Open();
          using var cmd = connection.CreateCommand();
          cmd.CommandText = "VACUUM;";
          cmd.ExecuteNonQuery();
        }
        long sizeAfter = new FileInfo(dbPath).Length;
        long saved = Math.Max(0, sizeBefore - sizeAfter);
        Log.Information("Datenbank VACUUM erfolgreich durchgeführt. Vorher: {SizeBefore} Bytes, Nachher: {SizeAfter} Bytes, Ersparnis: {SavedBytes} Bytes", sizeBefore, sizeAfter, saved);

        string message;
        if (saved > 0)
        {
          double percent = sizeBefore > 0 ? (saved * 100.0 / sizeBefore) : 0.0;
          message = $"Datenbank erfolgreich optimiert!\n\n" +
                    $"• Vorher: {FormatBytes(sizeBefore)}\n" +
                    $"• Nachher: {FormatBytes(sizeAfter)}\n" +
                    $"• Freigegeben: {FormatBytes(saved)} ({percent:F1} % gespart)";
        }
        else
        {
          message = $"Datenbank erfolgreich überprüft!\n\n" +
                    $"• Aktuelle Größe: {FormatBytes(sizeAfter)}\n" +
                    $"• Die Datenbank ist bereits optimal komprimiert. Keine ungenutzten Speicherseiten vorhanden.";
        }

        return (true, saved, message);
      }
      catch (Exception ex)
      {
        Log.Error(ex, "Fehler beim Optimieren der Datenbank (VACUUM)");
        return (false, 0, $"Fehler bei der Optimierung: {ex.Message}");
      }
    }

    public static string FormatBytes(long bytes)
    {
      if (bytes < 1024) return $"{bytes} B";
      if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
      if (bytes < 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):F2} MB";
      return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }

    public static void InitializeDatabase(string directoryPath)
    {
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return;

      string dbPath = GetDatabasePath(directoryPath);
      lock (_initializedDatabases)
      {
        if (_initializedDatabases.Contains(dbPath))
        {
          return;
        }
      }

      lock (_initLock)
      {
        // Another thread may have finished the init while this one waited for the lock.
        lock (_initializedDatabases)
        {
          if (_initializedDatabases.Contains(dbPath))
          {
            return;
          }
        }

        InitializeDatabaseCore(directoryPath, dbPath);

        lock (_initializedDatabases)
        {
          _initializedDatabases.Add(dbPath);
        }
      }
    }

    private static void InitializeDatabaseCore(string directoryPath, string dbPath)
    {
      int retentionDays = Properties.Settings.Default.BackupRetentionDays;

      if (Properties.Settings.Default.AutoBackup)
      {
        try
        {
          string backupDir = Path.Combine(Path.GetDirectoryName(dbPath) ?? directoryPath, "Backups");
          string todayPrefix = $"Arbeitszeiten_{DateTime.Now:yyyyMMdd}";
          bool todayBackupExists = Directory.Exists(backupDir) && Directory.GetFiles(backupDir, $"{todayPrefix}*.db.bak").Length > 0;

          if (!todayBackupExists)
          {
            Log.Information("Erstelle automatisches Tages-Backup für '{DbPath}'...", dbPath);
            CreateBackup(directoryPath);
          }
          else if (retentionDays > 0)
          {
            // Prune backups even if today's backup was already created earlier
            CleanOldBackups(directoryPath, retentionDays);
          }
        }
        catch (Exception ex)
        {
          Log.Warning(ex, "Automatisches Backup konnte nicht geprüft/erstellt werden");
        }
      }
      else if (retentionDays > 0)
      {
        CleanOldBackups(directoryPath, retentionDays);
      }

      using var connection = new SqliteConnection($"Data Source={dbPath}");
      connection.Open();

      int version = GetSchemaVersion(connection);

      if (version == 0)
      {
        bool hasTimeEntries = TableExists(connection, "TimeEntries");

        if (!hasTimeEntries)
        {
          // Fresh database – create v4 schema directly
          CreateV4Schema(connection);
          version = 4;
        }
        else
        {
          // Existing v0 database – migrate to v1
          MigrateV0ToV1(connection);
          version = 1;
        }
      }

      if (version == 1)
      {
        MigrateV1ToV2(connection);
        version = 2;
      }

      if (version == 2)
      {
        MigrateV2ToV3(connection);
        version = 3;
      }

      if (version == 3)
      {
        MigrateV3ToV4(connection);
        version = 4;
      }

      // A fresh database (CreateV4Schema above) falls through here too and gets its indexes.
      if (version == 4)
      {
        MigrateV4ToV5(connection);
        version = 5;
      }

      if (version == 5)
      {
        MigrateV5ToV6(connection);
        version = 6;
      }

      Log.Information("Datenbank initialisiert (Schema v{V}): {P}", CurrentSchemaVersion, GetDatabasePath(directoryPath));
      ConvertOldProjectsToTfsIds(directoryPath);
    }

    private static int GetSchemaVersion(SqliteConnection connection)
    {
      var cmd = connection.CreateCommand();
      cmd.CommandText = "PRAGMA user_version";
      return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static bool TableExists(SqliteConnection connection, string tableName)
    {
      var cmd = connection.CreateCommand();
      cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@name";
      cmd.Parameters.AddWithValue("@name", tableName);
      return Convert.ToInt64(cmd.ExecuteScalar()!) > 0;
    }

    private static void CreateV2Schema(SqliteConnection connection)
    {
      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;
      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Projects (
            Id    INTEGER PRIMARY KEY AUTOINCREMENT,
            Name  TEXT    NOT NULL UNIQUE,
            TfsId INTEGER
        );
        CREATE TABLE IF NOT EXISTS TimeEntries (
            Id            INTEGER PRIMARY KEY AUTOINCREMENT,
            EntryDate     TEXT    NOT NULL,
            StartTime     TEXT    NOT NULL,
            EndTime       TEXT    NOT NULL,
            DurationTicks INTEGER NOT NULL,
            ProjectId     INTEGER NOT NULL REFERENCES Projects(Id)
        );
        PRAGMA user_version = 2;";
      cmd.ExecuteNonQuery();
      tx.Commit();
    }

    /// <summary>
    /// Migrates a v0 database (ProjectName TEXT on TimeEntries) to v1
    /// (Projects table + ProjectId FK). Runs inside a single transaction.
    /// </summary>
    private static void MigrateV0ToV1(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v0 -> v1 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      // 1. Create Projects table
      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Projects (
            Id   INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT    NOT NULL UNIQUE
        )";
      cmd.ExecuteNonQuery();

      // 2. Populate Projects from every distinct project name that exists
      cmd.CommandText = @"
        INSERT OR IGNORE INTO Projects (Name)
        SELECT DISTINCT ProjectName FROM TimeEntries
        WHERE ProjectName IS NOT NULL AND ProjectName != ''";
      cmd.ExecuteNonQuery();

      // 3. Add nullable ProjectId column so we can populate it
      cmd.CommandText = "ALTER TABLE TimeEntries ADD COLUMN ProjectId INTEGER REFERENCES Projects(Id)";
      cmd.ExecuteNonQuery();

      // 4. Fill ProjectId via correlated sub-select
      cmd.CommandText = @"
        UPDATE TimeEntries
        SET ProjectId = (
            SELECT Id FROM Projects WHERE Projects.Name = TimeEntries.ProjectName
        )";
      cmd.ExecuteNonQuery();

      // 5. Recreate TimeEntries without the old ProjectName column
      cmd.CommandText = @"
        CREATE TABLE TimeEntries_New (
            Id            INTEGER PRIMARY KEY AUTOINCREMENT,
            EntryDate     TEXT    NOT NULL,
            StartTime     TEXT    NOT NULL,
            EndTime       TEXT    NOT NULL,
            DurationTicks INTEGER NOT NULL,
            ProjectId     INTEGER NOT NULL REFERENCES Projects(Id)
        );
        INSERT INTO TimeEntries_New (Id, EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
            SELECT Id, EntryDate, StartTime, EndTime, DurationTicks, ProjectId FROM TimeEntries;
        DROP TABLE TimeEntries;
        ALTER TABLE TimeEntries_New RENAME TO TimeEntries;
        PRAGMA user_version = 1;";
      cmd.ExecuteNonQuery();

      tx.Commit();
      Log.Information("Datenbank-Migration v0 -> v1 abgeschlossen.");
    }

    private static void MigrateV1ToV2(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v1 -> v2 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      cmd.CommandText = "ALTER TABLE Projects ADD COLUMN TfsId INTEGER";
      cmd.ExecuteNonQuery();

      cmd.CommandText = "PRAGMA user_version = 2;";
      cmd.ExecuteNonQuery();

      tx.Commit();
      Log.Information("Datenbank-Migration v1 -> v2 abgeschlossen.");
    }

    private static void CreateV3Schema(SqliteConnection connection)
    {
      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;
      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Projects (
            Id    INTEGER PRIMARY KEY AUTOINCREMENT,
            Name  TEXT    NOT NULL UNIQUE,
            TfsId INTEGER
        );
        CREATE TABLE IF NOT EXISTS TimeEntries (
            Id            INTEGER PRIMARY KEY AUTOINCREMENT,
            EntryDate     TEXT    NOT NULL,
            StartTime     TEXT    NOT NULL,
            EndTime       TEXT    NOT NULL,
            DurationTicks INTEGER NOT NULL,
            ProjectId     INTEGER NOT NULL REFERENCES Projects(Id)
        );
        CREATE TABLE IF NOT EXISTS AppSettings (
            Key   TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );
        PRAGMA user_version = 3;";
      cmd.ExecuteNonQuery();
      tx.Commit();
    }

    private static void MigrateV2ToV3(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v2 -> v3 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS AppSettings (
            Key   TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );
        PRAGMA user_version = 3;";
      cmd.ExecuteNonQuery();

      tx.Commit();
      Log.Information("Datenbank-Migration v2 -> v3 abgeschlossen.");
    }

    private static void CreateV4Schema(SqliteConnection connection)
    {
      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;
      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Projects (
            Id    INTEGER PRIMARY KEY AUTOINCREMENT,
            Name  TEXT    NOT NULL UNIQUE,
            TfsId INTEGER
        );
        CREATE TABLE IF NOT EXISTS TimeEntries (
            Id            INTEGER PRIMARY KEY AUTOINCREMENT,
            EntryDate     TEXT    NOT NULL,
            StartTime     TEXT    NOT NULL,
            EndTime       TEXT    NOT NULL,
            DurationTicks INTEGER NOT NULL,
            ProjectId     INTEGER NOT NULL REFERENCES Projects(Id)
        );
        CREATE TABLE IF NOT EXISTS AppSettings (
            Key   TEXT PRIMARY KEY,
            Value TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS KeystrokeActivity (
            EntryDate   TEXT    NOT NULL,
            MinuteOfDay INTEGER NOT NULL,
            KeyCount    INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (EntryDate, MinuteOfDay)
        );
        PRAGMA user_version = 4;";
      cmd.ExecuteNonQuery();
      tx.Commit();
    }

    /// <summary>
    /// Adds the KeystrokeActivity table backing the optional "Aktivitäts-Zeitleiste"
    /// (see KeystrokeActivityService / TextEditorControl). Only ever stores a per-minute
    /// keystroke COUNT - never which keys were pressed or any resulting text - so this table
    /// carries no more privacy weight than the existing DurationTicks numbers next to it.
    /// </summary>
    private static void MigrateV3ToV4(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v3 -> v4 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS KeystrokeActivity (
            EntryDate   TEXT    NOT NULL,
            MinuteOfDay INTEGER NOT NULL,
            KeyCount    INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (EntryDate, MinuteOfDay)
        );
        PRAGMA user_version = 4;";
      cmd.ExecuteNonQuery();

      tx.Commit();
      Log.Information("Datenbank-Migration v3 -> v4 abgeschlossen.");
    }

    /// <summary>
    /// Adds the indexes TimeEntries never had. Without them every date-filtered read
    /// (ReadFilesInRange, LoadMonthDayDetails, GetEntriesForDate, GetEarliestEntryDate), every
    /// DELETE by date (SaveEntriesForDate, and once per day in SaveAbsenceRange /
    /// DeleteAbsenceRange) and every project join was a full table scan plus a temporary sort.
    /// (EntryDate, StartTime) also serves the "ORDER BY EntryDate, StartTime" of the range and
    /// day queries. Indexes are invisible to queries, so an older app version can still open a
    /// v5 file (it simply skips the unknown version).
    /// </summary>
    private static void MigrateV4ToV5(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v4 -> v5 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      cmd.CommandText = @"
        CREATE INDEX IF NOT EXISTS IX_TimeEntries_EntryDate_StartTime ON TimeEntries(EntryDate, StartTime);
        CREATE INDEX IF NOT EXISTS IX_TimeEntries_ProjectId ON TimeEntries(ProjectId);
        PRAGMA user_version = 5;";
      cmd.ExecuteNonQuery();

      tx.Commit();

      // Gives the query planner statistics for the new indexes (cheap; limited by analysis_limit).
      var optimize = connection.CreateCommand();
      optimize.CommandText = "PRAGMA analysis_limit = 400; PRAGMA optimize;";
      optimize.ExecuteNonQuery();

      Log.Information("Datenbank-Migration v4 -> v5 abgeschlossen.");
    }

    /// <summary>
    /// Adds Projects.IsArchived (0/1, default 0): archived projects are hidden from the editor's project
    /// autocomplete, nothing else. Guarded with PRAGMA table_info, like the self-heal of the
    /// KeystrokeActivity table, so a run after an interrupted migration does not fail on "duplicate column".
    /// A fresh database (created as v4) falls through v4 -> v5 -> v6.
    /// </summary>
    private static void MigrateV5ToV6(SqliteConnection connection)
    {
      Log.Information("Starte Datenbank-Migration von Schema v5 -> v6 ...");

      using var tx = connection.BeginTransaction();
      var cmd = connection.CreateCommand();
      cmd.Transaction = tx;

      if (!ColumnExists(connection, tx, "Projects", "IsArchived"))
      {
        cmd.CommandText = "ALTER TABLE Projects ADD COLUMN IsArchived INTEGER NOT NULL DEFAULT 0";
        cmd.ExecuteNonQuery();
      }

      cmd.CommandText = "PRAGMA user_version = 6;";
      cmd.ExecuteNonQuery();

      tx.Commit();
      Log.Information("Datenbank-Migration v5 -> v6 abgeschlossen.");
    }

    private static bool ColumnExists(SqliteConnection connection, SqliteTransaction? transaction, string table, string column)
    {
      var cmd = connection.CreateCommand();
      cmd.Transaction = transaction;
      cmd.CommandText = $"PRAGMA table_info({table})";
      using var reader = cmd.ExecuteReader();
      while (reader.Read())
      {
        if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
      }
      return false;
    }

    /// <summary>
    /// Creates the KeystrokeActivity table if it's missing, independent of the schema-version
    /// cascade in InitializeDatabase. Belt-and-braces: a database can end up with
    /// PRAGMA user_version already at 4 (or higher) while this table was never actually
    /// created - e.g. an interrupted migration on an earlier app run - in which case the
    /// version-based "if (version == 3) MigrateV3ToV4(...)" check in InitializeDatabase will
    /// never run again for that file. Every KeystrokeActivity read/write calls this first so
    /// the feature self-heals instead of failing forever with "no such table".
    /// </summary>
    private static void EnsureKeystrokeActivityTable(SqliteConnection connection)
    {
      var cmd = connection.CreateCommand();
      cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS KeystrokeActivity (
            EntryDate   TEXT    NOT NULL,
            MinuteOfDay INTEGER NOT NULL,
            KeyCount    INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (EntryDate, MinuteOfDay)
        );";
      cmd.ExecuteNonQuery();
    }

    public static TargetHoursConfig GetTargetHoursConfig(string directoryPath)
    {
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return new TargetHoursConfig();

      InitializeDatabase(directoryPath);
      return GetOrLoadCached(directoryPath, c => c.TargetHours, (c, v) => c.TargetHours = v,
                             () => ReadTargetHoursConfig(directoryPath)).Clone();
    }

    private static TargetHoursConfig ReadTargetHoursConfig(string directoryPath)
    {
      var config = new TargetHoursConfig();
      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var cmd = connection.CreateCommand();
      cmd.CommandText = "SELECT Key, Value FROM AppSettings";
      using var reader = cmd.ExecuteReader();
      while (reader.Read())
      {
        string key = reader.GetString(0);
        string val = reader.GetString(1);

        // The holiday settings are text/flags; everything else in AppSettings is a number.
        if (key == "Holiday_Region")
        {
          config.HolidayRegion = HolidayCalculator.NormalizeRegion(val);
          continue;
        }
        if (key == "Holiday_BY_Assumption")
        {
          config.HolidayAssumptionBavaria = val.Trim() is "1" or "true" or "True";
          continue;
        }

        if (double.TryParse(val, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double parsedVal))
        {
          switch (key)
          {
            case "Target_Mon": config.Monday = parsedVal; break;
            case "Target_Tue": config.Tuesday = parsedVal; break;
            case "Target_Wed": config.Wednesday = parsedVal; break;
            case "Target_Thu": config.Thursday = parsedVal; break;
            case "Target_Fri": config.Friday = parsedVal; break;
            case "Target_Sat": config.Saturday = parsedVal; break;
            case "Target_Sun": config.Sunday = parsedVal; break;
            case "InitialOvertimeHours": config.InitialOvertimeHours = parsedVal; break;
            case "Vacation_DaysPerYear": config.VacationDaysPerYear = parsedVal; break;
            case "Vacation_StartYear": config.VacationStartYear = (int)parsedVal; break;
            case "Vacation_CarryOverDays": config.VacationCarryOverDays = parsedVal; break;
            default:
              // Vacation_Year_<yyyy>: the entitlement of a single year that differs from the default.
              if (key.StartsWith("Vacation_Year_", StringComparison.Ordinal)
                  && int.TryParse(key.AsSpan("Vacation_Year_".Length), out int overrideYear))
              {
                config.VacationDaysByYear[overrideYear] = parsedVal;
              }
              break;
          }
        }
      }
      return config;
    }

    public static void SaveTargetHoursConfig(string directoryPath, TargetHoursConfig config)
    {
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      using var tx = connection.BeginTransaction();
      string Number(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
      var settings = new Dictionary<string, string>
      {
        ["Target_Mon"] = Number(config.Monday),
        ["Target_Tue"] = Number(config.Tuesday),
        ["Target_Wed"] = Number(config.Wednesday),
        ["Target_Thu"] = Number(config.Thursday),
        ["Target_Fri"] = Number(config.Friday),
        ["Target_Sat"] = Number(config.Saturday),
        ["Target_Sun"] = Number(config.Sunday),
        ["InitialOvertimeHours"] = Number(config.InitialOvertimeHours),
        ["Holiday_Region"] = HolidayCalculator.NormalizeRegion(config.HolidayRegion),
        ["Holiday_BY_Assumption"] = config.HolidayAssumptionBavaria ? "1" : "0",
        ["Vacation_DaysPerYear"] = Number(config.VacationDaysPerYear),
        ["Vacation_StartYear"] = config.VacationStartYear.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["Vacation_CarryOverDays"] = Number(config.VacationCarryOverDays)
      };
      foreach (var (year, days) in config.VacationDaysByYear)
      {
        settings[$"Vacation_Year_{year}"] = Number(days);
      }

      // The per-year overrides are a set: rows of years that were removed in the UI must go.
      using (var clearCmd = connection.CreateCommand())
      {
        clearCmd.Transaction = tx;
        clearCmd.CommandText = "DELETE FROM AppSettings WHERE substr(Key, 1, 14) = 'Vacation_Year_'";
        clearCmd.ExecuteNonQuery();
      }

      foreach (var kvp in settings)
      {
        var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO AppSettings (Key, Value) VALUES (@key, @val) ON CONFLICT(Key) DO UPDATE SET Value = @val";
        cmd.Parameters.AddWithValue("@key", kvp.Key);
        cmd.Parameters.AddWithValue("@val", kvp.Value);
        cmd.ExecuteNonQuery();
      }
      tx.Commit();
      InvalidateReadCache(directoryPath);
    }

    // -------------------------------------------------------------------------
    // Vacation account ("Urlaubskonto")
    // -------------------------------------------------------------------------

    /// <summary>
    /// The total duration booked as "Urlaub" (case-insensitive) per date between two dates
    /// (inclusive). Filters on the bare EntryDate column so the date index is used.
    /// </summary>
    public static Dictionary<DateTime, TimeSpan> GetVacationDurations(string directoryPath, DateTime from, DateTime to)
    {
      var result = new Dictionary<DateTime, TimeSpan>();
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return result;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.EntryDate, SUM(te.DurationTicks)
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  te.EntryDate >= @from AND te.EntryDate <= @to
               AND te.DurationTicks > 0 AND LOWER(TRIM(p.Name)) = 'urlaub'
        GROUP BY te.EntryDate";
      command.Parameters.AddWithValue("@from", from.ToString("yyyy-MM-dd"));
      command.Parameters.AddWithValue("@to", to.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        if (DateTime.TryParseExact(reader.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime date))
        {
          result[date.Date] = TimeSpan.FromTicks(reader.GetInt64(1));
        }
      }
      return result;
    }

    /// <summary>The vacation account of one year (see <see cref="VacationCalculator"/>); today splits taken from planned.</summary>
    public static VacationBalance GetVacationBalance(string directoryPath, int year, DateTime today)
    {
      var config = GetTargetHoursConfig(directoryPath);
      return GetVacationBalance(directoryPath, config, year, today);
    }

    /// <summary>Same, for a config the caller already holds (the target hours decide what a day is worth).</summary>
    public static VacationBalance GetVacationBalance(string directoryPath, TargetHoursConfig config, int year, DateTime today)
    {
      int startYear = config.VacationStartYear > 0 ? config.VacationStartYear : year;
      var vacation = config.VacationConfigured && year >= startYear
        ? GetVacationDurations(directoryPath, new DateTime(startYear, 1, 1), new DateTime(year, 12, 31))
        : new Dictionary<DateTime, TimeSpan>();
      return VacationCalculator.Calculate(config, vacation, year, today);
    }

    // Called per time entry by the period read (thousands of times for a long period), so the
    // answer is remembered per project name instead of trimming and lower-casing every time.
    // Bounded: names typed in the editor also pass through here.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _isAbsenceByName = new(StringComparer.Ordinal);

    public static bool IsAbsenceProject(string projectName)
    {
      if (string.IsNullOrWhiteSpace(projectName)) return false;
      if (_isAbsenceByName.TryGetValue(projectName, out bool known)) return known;

      string lower = projectName.Trim().ToLowerInvariant();
      bool isAbsence = lower is "urlaub" or "krankheit" or "krank" or "feiertag" or "freizeitausgleich" or "zeitausgleich" or "berufsschule" or "schule";
      if (_isAbsenceByName.Count > 2000) _isAbsenceByName.Clear();
      _isAbsenceByName[projectName] = isAbsence;
      return isAbsence;
    }

    public static bool IsOvertimeReductionAbsence(string projectName)
    {
      if (string.IsNullOrWhiteSpace(projectName)) return false;
      string lower = projectName.Trim().ToLowerInvariant();
      return lower is "freizeitausgleich" or "zeitausgleich";
    }

    // cancellationToken: checked per row while reading, so a dashboard refresh that has been
    // superseded by a newer one stops early (OperationCanceledException) instead of finishing.
    public static PeriodSummary CalculatePeriodSummary(string directoryPath, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
      var summary = new PeriodSummary();
      var targetConfig = GetTargetHoursConfig(directoryPath);

      var read = ReadRange(directoryPath, fromDate, toDate, string.Empty, targetConfig, cancellationToken);
      var dailySummaries = read.DailySummaries;
      var dayStats = read.DayStats;
      summary.DailySummaries = dailySummaries;
      summary.ProjectSummaries = read.ProjectSummaries;
      summary.DayStats = dayStats;
      summary.DayBalances = read.DayBalances;

      // The totals are the sums of the per-day records. Only days that have entries count towards
      // the target (a day without entries - a weekend, vacation not booked yet - neither adds target
      // nor counts as worked); on a public holiday the target is 0 and the absence credit is ignored.
      TimeSpan targetTotal = TimeSpan.Zero;
      TimeSpan actualWork = TimeSpan.Zero;
      TimeSpan absenceWork = TimeSpan.Zero;
      foreach (var day in read.DayBalances)
      {
        targetTotal += day.Target;
        actualWork += day.Work;
        absenceWork += day.AbsenceCredit;
      }

      summary.RawTargetDuration = targetTotal;
      summary.TotalActualDuration = actualWork;
      summary.TotalAbsenceDuration = absenceWork;
      summary.TotalTargetDuration = targetTotal > absenceWork ? targetTotal - absenceWork : TimeSpan.Zero;
      summary.WorkedDays = dailySummaries.Count;

      if (summary.WorkedDays > 0)
      {
        summary.AverageWorkdayDuration = new TimeSpan((actualWork + absenceWork).Ticks / summary.WorkedDays);
      }

      TimeSpan totalBreaks = dayStats.Aggregate(TimeSpan.Zero, (sum, stat) => sum + stat.BreakDuration);
      summary.TotalBreaks = totalBreaks;
      if (summary.WorkedDays > 0)
      {
        summary.AverageBreaks = new TimeSpan(totalBreaks.Ticks / summary.WorkedDays);
      }

      summary.OvertimeDelta = (actualWork + absenceWork) - targetTotal;
      summary.TotalOvertimeBalance = TimeSpan.FromHours(targetConfig.InitialOvertimeHours) + summary.OvertimeDelta;

      return summary;
    }

    /// <summary>
    /// The overtime account before <paramref name="date"/>: the configured initial balance plus the overtime
    /// delta of every day from the earliest entry up to the day before. This is the real running balance;
    /// <see cref="PeriodSummary.TotalOvertimeBalance"/> (the dashboard's "Überstunden" card) is the initial
    /// balance plus the delta of the selected period only, so the two agree only when the period starts at the
    /// first entry.
    /// </summary>
    public static TimeSpan GetOvertimeBalanceBefore(string directoryPath, DateTime date, CancellationToken cancellationToken = default)
    {
      var config = GetTargetHoursConfig(directoryPath);
      TimeSpan balance = TimeSpan.FromHours(config.InitialOvertimeHours);
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return balance;

      // The day deltas of the whole history are read once and cached with the other reads (dropped by
      // every write and when the file changes), so stepping through periods does not re-read years of
      // entries on every refresh. The target hours used for the deltas are read INSIDE the load, after
      // GetOrLoadCached took its generation: a write in between can then never store deltas computed
      // with an outdated configuration.
      var history = GetOrLoadCached(directoryPath, c => c.Overtime, (c, v) => c.Overtime = v,
          () => LoadOvertimeHistory(directoryPath, GetTargetHoursConfig(directoryPath), cancellationToken));

      // Number of days strictly before `date` (first index whose date is >= date).
      int lo = 0, hi = history.Dates.Length;
      DateTime day = date.Date;
      while (lo < hi)
      {
        int mid = (lo + hi) >>> 1;
        if (history.Dates[mid] < day) lo = mid + 1; else hi = mid;
      }
      return balance + TimeSpan.FromTicks(history.PrefixTicks[lo]);
    }

    private static OvertimeHistory LoadOvertimeHistory(string directoryPath, TargetHoursConfig config, CancellationToken cancellationToken)
    {
      var read = ReadRange(directoryPath, new DateTime(1, 1, 1), new DateTime(9999, 12, 31), string.Empty, config, cancellationToken);
      var balances = read.DayBalances;   // one per day with entries, ascending (ReadRange orders by date)
      var dates = new DateTime[balances.Count];
      var prefix = new long[balances.Count + 1];
      for (int i = 0; i < balances.Count; i++)
      {
        dates[i] = balances[i].Date.Date;
        prefix[i + 1] = prefix[i] + balances[i].Delta.Ticks;
      }
      return new OvertimeHistory { Dates = dates, PrefixTicks = prefix };
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    public static void ParseProjectNameAndTfsId(string rawInput, out string cleanedName, out int? tfsId)
    {
      tfsId = null;
      cleanedName = rawInput?.Trim() ?? string.Empty;

      if (string.IsNullOrEmpty(cleanedName)) return;

      var match = System.Text.RegularExpressions.Regex.Match(
          cleanedName,
          @"^(?:TFS#?|#)?(\d{4,8})\b(?:\s*[-:_/]\s*|\s*)(.*)$",
          System.Text.RegularExpressions.RegexOptions.IgnoreCase);

      if (match.Success)
      {
        if (int.TryParse(match.Groups[1].Value, out int id))
        {
          tfsId = id;
          string rest = match.Groups[2].Value.TrimStart(' ', '-', ':', '_', '/').Trim();
          cleanedName = !string.IsNullOrEmpty(rest) ? rest : cleanedName;
        }
      }
    }

    public static int? GetProjectTfsId(string directoryPath, string projectName)
    {
      if (string.IsNullOrEmpty(projectName)) return null;

      ParseProjectNameAndTfsId(projectName, out string cleanedName, out int? extractedTfsId);

      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return extractedTfsId;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = "SELECT TfsId FROM Projects WHERE Name = @name OR Name = @rawName";
      command.Parameters.AddWithValue("@name", cleanedName);
      command.Parameters.AddWithValue("@rawName", projectName);

      var result = command.ExecuteScalar();
      if (result != null && result != DBNull.Value)
      {
        return Convert.ToInt32(result);
      }
      return extractedTfsId;
    }

    public static void UpdateProjectTfsId(string directoryPath, string projectName, int? tfsId)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = "UPDATE Projects SET TfsId = @tfsId WHERE Name = @name";
      command.Parameters.AddWithValue("@name", projectName);
      if (tfsId.HasValue)
        command.Parameters.AddWithValue("@tfsId", tfsId.Value);
      else
        command.Parameters.AddWithValue("@tfsId", DBNull.Value);

      command.ExecuteNonQuery();
      InvalidateReadCache(directoryPath);
    }

    public static void ConvertOldProjectsToTfsIds(string directoryPath)
    {
      if (!DatabaseExists(directoryPath)) return;

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      using var transaction = connection.BeginTransaction();
      try
      {
        var selectCmd = connection.CreateCommand();
        selectCmd.Transaction = transaction;
        selectCmd.CommandText = "SELECT Id, Name, TfsId FROM Projects";

        var projects = new List<(long id, string name, int? currentTfsId)>();
        using (var reader = selectCmd.ExecuteReader())
        {
          while (reader.Read())
          {
            long id = reader.GetInt64(0);
            string name = reader.GetString(1);
            int? tfsId = reader.IsDBNull(2) ? null : reader.GetInt32(2);
            projects.Add((id, name, tfsId));
          }
        }

        foreach (var project in projects)
        {
          string trimmedName = project.name.Trim();
          if (trimmedName.Length >= 6 && 
              trimmedName.Substring(0, 6).All(char.IsDigit) && 
              (trimmedName.Length == 6 || !char.IsDigit(trimmedName[6])))
          {
            string tfsIdStr = trimmedName.Substring(0, 6);
            int parsedTfsId = int.Parse(tfsIdStr);

            // Extract the remaining name
            string remaining = trimmedName.Substring(6);
            // Trim separators like space, hyphen, colon, underscore, slash, etc.
            remaining = remaining.TrimStart(' ', '-', ':', '_', '/').Trim();

            // If the remaining name is empty, fall back to the original name
            string finalName = string.IsNullOrEmpty(remaining) ? trimmedName : remaining;

            // Check if finalName already exists in Projects (excluding this project itself)
            var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id, TfsId FROM Projects WHERE Name = @name AND Id != @id";
            checkCmd.Parameters.AddWithValue("@name", finalName);
            checkCmd.Parameters.AddWithValue("@id", project.id);

            long? conflictingId = null;
            int? conflictingTfsId = null;
            using (var checkReader = checkCmd.ExecuteReader())
            {
              if (checkReader.Read())
              {
                conflictingId = checkReader.GetInt64(0);
                conflictingTfsId = checkReader.IsDBNull(1) ? null : checkReader.GetInt32(1);
              }
            }

            if (conflictingId.HasValue)
            {
              // Duplicate/Conflict exists! We need to merge them.
              // 1. Update TimeEntries pointing to project.id to point to conflictingId
              var updateEntriesCmd = connection.CreateCommand();
              updateEntriesCmd.Transaction = transaction;
              updateEntriesCmd.CommandText = "UPDATE TimeEntries SET ProjectId = @newId WHERE ProjectId = @oldId";
              updateEntriesCmd.Parameters.AddWithValue("@newId", conflictingId.Value);
              updateEntriesCmd.Parameters.AddWithValue("@oldId", project.id);
              updateEntriesCmd.ExecuteNonQuery();

              // 2. Update conflicting project's TFS ID if it's not set
              if (!conflictingTfsId.HasValue)
              {
                var updateConflictingCmd = connection.CreateCommand();
                updateConflictingCmd.Transaction = transaction;
                updateConflictingCmd.CommandText = "UPDATE Projects SET TfsId = @tfsId WHERE Id = @id";
                updateConflictingCmd.Parameters.AddWithValue("@tfsId", parsedTfsId);
                updateConflictingCmd.Parameters.AddWithValue("@id", conflictingId.Value);
                updateConflictingCmd.ExecuteNonQuery();
              }

              // 3. Delete the duplicate project
              var deleteProjectCmd = connection.CreateCommand();
              deleteProjectCmd.Transaction = transaction;
              deleteProjectCmd.CommandText = "DELETE FROM Projects WHERE Id = @id";
              deleteProjectCmd.Parameters.AddWithValue("@id", project.id);
              deleteProjectCmd.ExecuteNonQuery();

              Log.Information($"Projekt '{project.name}' (ID: {project.id}) in '{finalName}' (ID: {conflictingId.Value}) gemergt. TFS-ID: {parsedTfsId}.");
            }
            else
            {
              // No conflict, just update this project's Name and TfsId
              var updateProjectCmd = connection.CreateCommand();
              updateProjectCmd.Transaction = transaction;
              updateProjectCmd.CommandText = "UPDATE Projects SET Name = @name, TfsId = @tfsId WHERE Id = @id";
              updateProjectCmd.Parameters.AddWithValue("@name", finalName);
              updateProjectCmd.Parameters.AddWithValue("@tfsId", parsedTfsId);
              updateProjectCmd.Parameters.AddWithValue("@id", project.id);
              updateProjectCmd.ExecuteNonQuery();

              Log.Information($"Projekt '{project.name}' in '{finalName}' umbenannt und TFS-ID {parsedTfsId} zugewiesen.");
            }
          }
        }

        transaction.Commit();
        InvalidateReadCache(directoryPath);
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler bei der Konvertierung der alten Projekte zu TFS-IDs: {ex.Message}");
        throw;
      }
    }

    public static List<ProjectInfo> GetAllProjects(string directoryPath)
    {
      var list = new List<ProjectInfo>();
      if (!DatabaseExists(directoryPath)) return list;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT p.Id, p.Name, p.TfsId, COUNT(te.Id), COALESCE(SUM(te.DurationTicks), 0), MIN(te.EntryDate), MAX(te.EntryDate), p.IsArchived
        FROM   Projects p
        LEFT JOIN TimeEntries te ON te.ProjectId = p.Id
        GROUP BY p.Id, p.Name, p.TfsId, p.IsArchived
        ORDER BY p.Name";

      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        list.Add(new ProjectInfo
        {
          Id = reader.GetInt64(0),
          Name = reader.GetString(1),
          TfsId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
          UsageCount = reader.GetInt32(3),
          TotalDuration = TimeSpan.FromTicks(reader.GetInt64(4)),
          FirstUsedDate = reader.IsDBNull(5) ? null : DateTime.TryParse(reader.GetString(5), out var f) ? f : null,
          LastUsedDate = reader.IsDBNull(6) ? null : DateTime.TryParse(reader.GetString(6), out var l) ? l : null,
          IsArchived = reader.GetInt64(7) != 0,
          CanBeArchived = CanArchiveProject(reader.GetString(1))
        });
      }
      return list;
    }

    /// <summary>
    /// Whether a project may be archived: not Pause, Feierabend, "Gelöscht" and not an absence name
    /// (Urlaub, Krankheit, ...) - those must always stay available in the editor.
    /// </summary>
    public static bool CanArchiveProject(string projectName)
    {
      if (string.IsNullOrWhiteSpace(projectName)) return false;
      string trimmed = projectName.Trim();
      return !trimmed.Equals("Pause", StringComparison.OrdinalIgnoreCase)
          && !trimmed.Equals("Feierabend", StringComparison.OrdinalIgnoreCase)
          && !trimmed.Equals("Gelöscht", StringComparison.OrdinalIgnoreCase)
          && !IsAbsenceProject(trimmed);
    }

    /// <summary>
    /// Archives or restores a project. Archived projects are only hidden from the editor's autocomplete
    /// (<see cref="GetUniqueProjects"/>); the dashboard, the lists, the project search and rows that
    /// already use the project are unchanged. Returns false when the project does not exist or cannot be
    /// archived (<see cref="CanArchiveProject"/>).
    /// </summary>
    public static bool SetProjectArchived(string directoryPath, long projectId, bool archived)
    {
      if (!DatabaseExists(directoryPath)) return false;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var select = connection.CreateCommand();
      select.CommandText = "SELECT Name FROM Projects WHERE Id = @id";
      select.Parameters.AddWithValue("@id", projectId);
      if (select.ExecuteScalar() is not string name) return false;
      if (archived && !CanArchiveProject(name)) return false;

      var update = connection.CreateCommand();
      update.CommandText = "UPDATE Projects SET IsArchived = @archived WHERE Id = @id";
      update.Parameters.AddWithValue("@archived", archived ? 1 : 0);
      update.Parameters.AddWithValue("@id", projectId);
      update.ExecuteNonQuery();

      InvalidateReadCache(directoryPath);
      return true;
    }

    public static void AddProject(string directoryPath, string name, int? tfsId)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      ParseProjectNameAndTfsId(name, out string cleanedName, out int? extractedTfsId);
      int? finalTfsId = tfsId ?? extractedTfsId;

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = "INSERT INTO Projects (Name, TfsId) VALUES (@name, @tfsId)";
      command.Parameters.AddWithValue("@name", cleanedName);
      if (finalTfsId.HasValue)
        command.Parameters.AddWithValue("@tfsId", finalTfsId.Value);
      else
        command.Parameters.AddWithValue("@tfsId", DBNull.Value);

      command.ExecuteNonQuery();
      InvalidateReadCache(directoryPath);
    }

    public static void DeleteProject(string directoryPath, long projectId)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      using var transaction = connection.BeginTransaction();
      try
      {
        // 1. Get or create the fallback project "Gelöscht"
        long fallbackId = GetOrCreateProjectId(connection, transaction, "Gelöscht");

        // 2. Re-assign all TimeEntries referencing this project to the fallback ID
        var updateEntriesCmd = connection.CreateCommand();
        updateEntriesCmd.Transaction = transaction;
        updateEntriesCmd.CommandText = "UPDATE TimeEntries SET ProjectId = @fallbackId WHERE ProjectId = @projectId";
        updateEntriesCmd.Parameters.AddWithValue("@fallbackId", fallbackId);
        updateEntriesCmd.Parameters.AddWithValue("@projectId", projectId);
        updateEntriesCmd.ExecuteNonQuery();

        // 3. Delete the project
        var deleteProjectCmd = connection.CreateCommand();
        deleteProjectCmd.Transaction = transaction;
        deleteProjectCmd.CommandText = "DELETE FROM Projects WHERE Id = @projectId";
        deleteProjectCmd.Parameters.AddWithValue("@projectId", projectId);
        deleteProjectCmd.ExecuteNonQuery();

        transaction.Commit();
        InvalidateReadCache(directoryPath);
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Löschen des Projekts {projectId}: {ex.Message}");
        throw;
      }
    }

    public static void UpdateProject(string directoryPath, long projectId, string name, int? tfsId)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = "UPDATE Projects SET Name = @name, TfsId = @tfsId WHERE Id = @projectId";
      command.Parameters.AddWithValue("@name", name);
      command.Parameters.AddWithValue("@projectId", projectId);
      if (tfsId.HasValue)
        command.Parameters.AddWithValue("@tfsId", tfsId.Value);
      else
        command.Parameters.AddWithValue("@tfsId", DBNull.Value);

      command.ExecuteNonQuery();
      InvalidateReadCache(directoryPath);
    }

    public static void MergeProjects(string directoryPath, long sourceId, long targetId, int? newTfsId)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      using var transaction = connection.BeginTransaction();
      try
      {
        // 1. Update TimeEntries to point to targetId
        var updateEntriesCmd = connection.CreateCommand();
        updateEntriesCmd.Transaction = transaction;
        updateEntriesCmd.CommandText = "UPDATE TimeEntries SET ProjectId = @targetId WHERE ProjectId = @sourceId";
        updateEntriesCmd.Parameters.AddWithValue("@targetId", targetId);
        updateEntriesCmd.Parameters.AddWithValue("@sourceId", sourceId);
        updateEntriesCmd.ExecuteNonQuery();

        // 2. Update target project's TFS ID if provided
        if (newTfsId.HasValue)
        {
          var updateTfsIdCmd = connection.CreateCommand();
          updateTfsIdCmd.Transaction = transaction;
          updateTfsIdCmd.CommandText = "UPDATE Projects SET TfsId = @tfsId WHERE Id = @targetId AND TfsId IS NULL";
          updateTfsIdCmd.Parameters.AddWithValue("@tfsId", newTfsId.Value);
          updateTfsIdCmd.Parameters.AddWithValue("@targetId", targetId);
          updateTfsIdCmd.ExecuteNonQuery();
        }

        // 3. Delete source project
        var deleteProjectCmd = connection.CreateCommand();
        deleteProjectCmd.Transaction = transaction;
        deleteProjectCmd.CommandText = "DELETE FROM Projects WHERE Id = @sourceId";
        deleteProjectCmd.Parameters.AddWithValue("@sourceId", sourceId);
        deleteProjectCmd.ExecuteNonQuery();

        transaction.Commit();
        InvalidateReadCache(directoryPath);
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Zusammenführen der Projekte (Source: {sourceId}, Target: {targetId}): {ex.Message}");
        throw;
      }
    }

    /// <summary>
    /// Returns the Projects.Id for a given name, inserting a new row if needed.
    /// </summary>
    internal static long GetOrCreateProjectId(SqliteConnection connection, SqliteTransaction transaction, string projectName)
    {
      ParseProjectNameAndTfsId(projectName, out string cleanedName, out int? extractedTfsId);

      // 1. Try to find by cleanedName first
      var selectCmd = connection.CreateCommand();
      selectCmd.Transaction = transaction;
      selectCmd.CommandText = "SELECT Id, TfsId FROM Projects WHERE Name = @name";
      selectCmd.Parameters.AddWithValue("@name", cleanedName);

      using (var reader = selectCmd.ExecuteReader())
      {
        if (reader.Read())
        {
          long existingId = reader.GetInt64(0);
          int? existingTfsId = reader.IsDBNull(1) ? null : reader.GetInt32(1);

          if (extractedTfsId.HasValue && !existingTfsId.HasValue)
          {
            var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = "UPDATE Projects SET TfsId = @tfsId WHERE Id = @id";
            updateCmd.Parameters.AddWithValue("@tfsId", extractedTfsId.Value);
            updateCmd.Parameters.AddWithValue("@id", existingId);
            updateCmd.ExecuteNonQuery();
          }

          return existingId;
        }
      }

      // 2. If extractedTfsId is present, try to find by TfsId
      if (extractedTfsId.HasValue)
      {
        var selectByTfsCmd = connection.CreateCommand();
        selectByTfsCmd.Transaction = transaction;
        selectByTfsCmd.CommandText = "SELECT Id FROM Projects WHERE TfsId = @tfsId";
        selectByTfsCmd.Parameters.AddWithValue("@tfsId", extractedTfsId.Value);
        var res = selectByTfsCmd.ExecuteScalar();
        if (res != null && res != DBNull.Value)
        {
          return Convert.ToInt64(res);
        }
      }

      // 3. Create new project with cleanedName and extractedTfsId
      var insertCmd = connection.CreateCommand();
      insertCmd.Transaction = transaction;
      insertCmd.CommandText = "INSERT INTO Projects (Name, TfsId) VALUES (@name, @tfsId)";
      insertCmd.Parameters.AddWithValue("@name", cleanedName);
      if (extractedTfsId.HasValue)
        insertCmd.Parameters.AddWithValue("@tfsId", extractedTfsId.Value);
      else
        insertCmd.Parameters.AddWithValue("@tfsId", DBNull.Value);
      insertCmd.ExecuteNonQuery();

      var getIdCmd = connection.CreateCommand();
      getIdCmd.Transaction = transaction;
      getIdCmd.CommandText = "SELECT Id FROM Projects WHERE Name = @name";
      getIdCmd.Parameters.AddWithValue("@name", cleanedName);
      return Convert.ToInt64(getIdCmd.ExecuteScalar()!);
    }

    // index: the objects of summaryObjects by name (ordinal, same as the former linear search with
    // ==), so a period read with thousands of entries does not scan the whole list per entry.
    private static void AddOrUpdateSummaryObject(List<SummaryObject> summaryObjects, Dictionary<string, SummaryObject> index, string summaryObjectName, TimeSpan duration, int? tfsId = null)
    {
      if (duration <= TimeSpan.Zero) return;
      if (index.TryGetValue(summaryObjectName, out var existing))
      {
        existing.Duration += duration;
        if (tfsId.HasValue)
        {
          existing.TfsId = tfsId;
        }
      }
      else
      {
        var created = new SummaryObject(summaryObjectName, duration, tfsId: tfsId);
        summaryObjects.Add(created);
        index[summaryObjectName] = created;
      }
    }

    // -------------------------------------------------------------------------
    public static Dictionary<DateTime, DayDetails> LoadMonthDayDetails(string directoryPath, DateTime displayDate)
    {
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return new Dictionary<DateTime, DayDetails>();
      InitializeDatabase(directoryPath);

      var month = new DateTime(displayDate.Year, displayDate.Month, 1);
      try
      {
        var cached = GetOrLoadCached(directoryPath,
                                     c => c.Months.TryGetValue(month, out var m) ? m : null,
                                     (c, v) => c.Months[month] = v,
                                     () => ReadMonthDayDetails(directoryPath, month));
        return new Dictionary<DateTime, DayDetails>(cached);
      }
      catch (Exception ex)
      {
        Log.Error($"Fehler beim Laden der detaillierten Monatsdaten: {ex.Message}");
        return new Dictionary<DateTime, DayDetails>();
      }
    }

    // The month plus 10 days before and 14 after (the calendar grid shows 42 days from the Monday of the first week,
    // i.e. up to 41 days after the 1st - a February that starts on a Monday ends its sixth row 3 days beyond +10, and
    // the weekly sums of the calendar need every day of a week it shows).
    private static Dictionary<DateTime, DayDetails> ReadMonthDayDetails(string directoryPath, DateTime month)
    {
      var dict = new Dictionary<DateTime, DayDetails>();
      DateTime start = month.AddDays(-10);
      DateTime end = month.AddMonths(1).AddDays(14);

      string fromStr = start.ToString("yyyy-MM-dd");
      string toStr   = end.ToString("yyyy-MM-dd");

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.EntryDate, te.DurationTicks, p.Name
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  te.EntryDate >= @from AND te.EntryDate <= @to AND te.DurationTicks > 0
        ORDER BY te.EntryDate";
      command.Parameters.AddWithValue("@from", fromStr);
      command.Parameters.AddWithValue("@to",   toStr);

      using var reader = command.ExecuteReader();
      var tempDict = new Dictionary<DateTime, (TimeSpan totalDuration, Dictionary<string, TimeSpan> projectDurations)>();

      while (reader.Read())
      {
        string entryDateStr = reader.GetString(0);
        TimeSpan duration = TimeSpan.FromTicks(reader.GetInt64(1));
        string project = reader.GetString(2);

        if (!DateTime.TryParseExact(entryDateStr, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime dt)) continue;
        dt = dt.Date;

        if (!tempDict.ContainsKey(dt))
        {
          tempDict[dt] = (TimeSpan.Zero, new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase));
        }

        var item = tempDict[dt];
        if (!string.Equals(project, "Pause", StringComparison.OrdinalIgnoreCase) && !string.Equals(project, "Feierabend", StringComparison.OrdinalIgnoreCase))
        {
          item.totalDuration += duration;
        }
        if (!item.projectDurations.ContainsKey(project))
          item.projectDurations[project] = TimeSpan.Zero;
        item.projectDurations[project] += duration;
        tempDict[dt] = item;
      }

      var targetConfig = GetTargetHoursConfig(directoryPath);

      foreach (var kvp in tempDict)
      {
        DateTime date = kvp.Key;
        TimeSpan totalDuration = kvp.Value.totalDuration;
        var projDict = kvp.Value.projectDurations;

        string primaryAbsence = string.Empty;
        TimeSpan maxAbsenceDur = TimeSpan.Zero;

        foreach (var projKvp in projDict)
        {
          if (IsAbsenceProject(projKvp.Key) && projKvp.Value > maxAbsenceDur)
          {
            maxAbsenceDur = projKvp.Value;
            primaryAbsence = projKvp.Key;
          }
        }

        // The work projects (largest first) and the numbers of the overtime rule, so the calendar can show what the
        // day was spent on and add up a week without reading anything else.
        var projects = new List<DayProject>();
        TimeSpan work = TimeSpan.Zero;
        TimeSpan credit = TimeSpan.Zero;
        foreach (var projKvp in projDict)
        {
          if (projKvp.Key.Equals("Pause", StringComparison.OrdinalIgnoreCase) || projKvp.Key.Equals("Feierabend", StringComparison.OrdinalIgnoreCase)) continue;

          if (IsAbsenceProject(projKvp.Key))
          {
            if (!IsOvertimeReductionAbsence(projKvp.Key)) credit += projKvp.Value;
          }
          else
          {
            work += projKvp.Value;
            projects.Add(new DayProject(projKvp.Key, projKvp.Value));
          }
        }
        projects.Sort((a, b) => b.Duration.CompareTo(a.Duration));

        dict[date] = new DayDetails
        {
          Duration = totalDuration,
          PrimaryAbsence = primaryAbsence,
          TargetHours = targetConfig.GetTargetHoursForDate(date),
          Work = work,
          // On a public holiday a booked absence is not credited on top (see ReadRange).
          AbsenceCredit = targetConfig.IsHoliday(date) ? TimeSpan.Zero : credit,
          Projects = projects
        };
      }

      return dict;
    }

    public static Dictionary<DateTime, TimeSpan> LoadMonthDurations(string directoryPath, DateTime displayDate)
    {
      var dayDetails = LoadMonthDayDetails(directoryPath, displayDate);
      var dict = new Dictionary<DateTime, TimeSpan>();
      foreach (var kvp in dayDetails)
      {
        dict[kvp.Key] = kvp.Value.Duration;
      }
      return dict;
    }

    public static (List<SummaryObject> dailySummaries, List<SummaryObject> projectSummaries, List<DayStat> dayStats)
        ReadFilesInRange(string directoryPath, DateTime fromDate, DateTime toDate, string searchProject = "", CancellationToken cancellationToken = default)
    {
      var read = ReadRange(directoryPath, fromDate, toDate, searchProject, null, cancellationToken);
      return (read.DailySummaries, read.ProjectSummaries, read.DayStats);
    }

    // Everything one pass over the rows of a period produces. DayBalances is filled only without a
    // project search (a search sums up one project, not a day's overtime arithmetic).
    private sealed record RangeRead(List<SummaryObject> DailySummaries, List<SummaryObject> ProjectSummaries, List<DayStat> DayStats, List<DayBalance> DayBalances);

    // targetConfig: the per-day target of the DayBalances comes from it (null = a target of 0 for every day).
    private static RangeRead ReadRange(string directoryPath, DateTime fromDate, DateTime toDate, string searchProject, TargetHoursConfig? targetConfig, CancellationToken cancellationToken)
    {
      List<SummaryObject> dailySummaries = [];
      List<SummaryObject> projectSummaries = [];
      var projectIndex = new Dictionary<string, SummaryObject>();
      List<DayStat> dayStats = [];
      List<DayBalance> dayBalances = [];

      if (!DatabaseExists(directoryPath)) return new RangeRead(dailySummaries, projectSummaries, dayStats, dayBalances);
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      string fromStr = fromDate.ToString("yyyy-MM-dd");
      string toStr   = toDate.ToString("yyyy-MM-dd");

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.EntryDate, te.StartTime, te.EndTime, te.DurationTicks, p.Name, p.TfsId
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  te.EntryDate >= @from AND te.EntryDate <= @to
        ORDER BY te.EntryDate, te.StartTime";
      command.Parameters.AddWithValue("@from", fromStr);
      command.Parameters.AddWithValue("@to",   toStr);

      using var reader = command.ExecuteReader();
      var entriesByDate = new Dictionary<string, List<(TimeSpan duration, string project, TimeSpan start, TimeSpan end, int? tfsId)>>();

      while (reader.Read())
      {
        cancellationToken.ThrowIfCancellationRequested();
        string   entryDate = reader.GetString(0);
        TimeSpan start     = TimeSpan.Parse(reader.GetString(1));
        TimeSpan end       = TimeSpan.Parse(reader.GetString(2));
        TimeSpan duration  = TimeSpan.FromTicks(reader.GetInt64(3));
        string   project   = reader.GetString(4);
        int?     tfsId     = reader.IsDBNull(5) ? null : reader.GetInt32(5);

        if (!entriesByDate.ContainsKey(entryDate))
          entriesByDate[entryDate] = [];
        entriesByDate[entryDate].Add((duration, project, start, end, tfsId));
      }

      foreach (var kvp in entriesByDate.OrderBy(x => x.Key))
      {
        cancellationToken.ThrowIfCancellationRequested();
        DateTime date       = DateTime.ParseExact(kvp.Key, "yyyy-MM-dd", null);
        TimeSpan dailyTotal = TimeSpan.Zero;
        TimeSpan breakTotal = TimeSpan.Zero;
        TimeSpan dayStart   = kvp.Value.First().start;
        TimeSpan dayEnd     = kvp.Value.Last().end;

        string primaryAbsence = string.Empty;
        TimeSpan maxAbsenceDur = TimeSpan.Zero;
        string mainWorkProject = string.Empty;
        TimeSpan maxWorkDur = TimeSpan.Zero;

        TimeSpan actualWorkTotal = TimeSpan.Zero;
        TimeSpan absenceCreditTotal = TimeSpan.Zero;

        foreach (var entry in kvp.Value)
        {
          if (entry.project.Equals("Pause", StringComparison.OrdinalIgnoreCase))
          {
            breakTotal += entry.duration;
          }
          else if (!excludedProjects.Contains(entry.project))
          {
            if (string.IsNullOrEmpty(searchProject))
            {
              dailyTotal += entry.duration;
              AddOrUpdateSummaryObject(projectSummaries, projectIndex, entry.project, entry.duration, entry.tfsId);
              if (IsAbsenceProject(entry.project))
              {
                // Freizeitausgleich/Zeitausgleich give no credit: the day's target still counts in full.
                if (!IsOvertimeReductionAbsence(entry.project))
                {
                  absenceCreditTotal += entry.duration;
                }
                if (entry.duration > maxAbsenceDur)
                {
                  maxAbsenceDur = entry.duration;
                  primaryAbsence = entry.project;
                }
              }
              else
              {
                actualWorkTotal += entry.duration;
                if (entry.duration > maxWorkDur)
                {
                  maxWorkDur = entry.duration;
                  mainWorkProject = entry.project;
                }
              }
            }
            else if (searchProject == entry.project)
            {
              dailyTotal += entry.duration;
              if (!IsAbsenceProject(entry.project))
              {
                actualWorkTotal += entry.duration;
              }
              AddOrUpdateSummaryObject(projectSummaries, projectIndex, "Gesamt", entry.duration, entry.tfsId);
              AddOrUpdateSummaryObject(projectSummaries, projectIndex, date.ToString("ddd dd.MM.yyyy"), entry.duration, entry.tfsId);
            }
          }
        }

        if (dailyTotal > TimeSpan.Zero)
        {
          string primaryProj = !string.IsNullOrEmpty(primaryAbsence) ? primaryAbsence : mainWorkProject;
          bool hasWarning = false;
          string? warningMsg = null;

          if (Properties.Settings.Default.EnableBreakWarnings && actualWorkTotal > TimeSpan.Zero)
          {
            var warning = ArbZgHelper.CheckRules(actualWorkTotal, breakTotal);
            if (warning.HasWarning)
            {
              hasWarning = true;
              warningMsg = warning.Message;
            }
          }

          dailySummaries.Add(new SummaryObject(TimeHelper.FormatDateTime(date), dailyTotal, date.ToString("yyyyMMdd"), primaryProject: primaryProj, hasWarning: hasWarning, warningMessage: warningMsg, date: date));
          dayStats.Add(new DayStat(dailyTotal, breakTotal, dayStart, dayEnd));

          if (string.IsNullOrEmpty(searchProject))
          {
            // On a public holiday the target is 0 and a booked absence is not credited on top
            // (otherwise a manual "Feiertag" there would turn into +8 h); work counts fully.
            bool isHoliday = targetConfig != null && targetConfig.IsHoliday(date);
            TimeSpan target = targetConfig == null ? TimeSpan.Zero : TimeSpan.FromHours(targetConfig.GetTargetHoursForDate(date));
            dayBalances.Add(new DayBalance(date, actualWorkTotal, isHoliday ? TimeSpan.Zero : absenceCreditTotal, target));
          }
        }
      }

      return new RangeRead(dailySummaries, projectSummaries, dayStats, dayBalances);
    }

    public static List<string> GetUniqueProjects(string directoryPath)
    {
      var projects = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
      {
        "Pause", "Feierabend", "Urlaub", "Berufsschule", "Krankheit", "Freizeitausgleich"
      };

      if (!DatabaseExists(directoryPath)) return projects.OrderBy(p => p).ToList();
      InitializeDatabase(directoryPath);

      try
      {
        return new List<string>(GetOrLoadCached(directoryPath, c => c.UniqueProjects, (c, v) => c.UniqueProjects = v,
                                                () => ReadUniqueProjects(directoryPath, projects)));
      }
      catch (Exception ex)
      {
        // Not cached, so the next call tries the database again.
        Log.Warning($"Fehler beim Ermitteln der Projektnamen aus DB: {ex.Message}");
        return projects.OrderBy(p => p).ToList();
      }
    }

    private static List<string> ReadUniqueProjects(string directoryPath, HashSet<string> defaults)
    {
      var projects = new HashSet<string>(defaults, StringComparer.OrdinalIgnoreCase);
      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      var command = connection.CreateCommand();
      // Join via FK; exclude cap entries (DurationTicks == 0)
      command.CommandText = @"
        SELECT DISTINCT p.Name
        FROM   Projects    p
        JOIN   TimeEntries te ON te.ProjectId = p.Id
        WHERE  te.DurationTicks > 0 AND p.IsArchived = 0";
      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        string name = reader.GetString(0);
        if (!string.IsNullOrEmpty(name))
          projects.Add(name);
      }

      return projects.OrderBy(p => p).ToList();
    }

    /// <summary>
    /// The work projects used most recently (latest entry first), for the edge tracker's project picker.
    /// Only entries since <paramref name="today"/> minus <paramref name="days"/> are looked at (the
    /// EntryDate index keeps this cheap); Pause, Feierabend, absences and archived projects are left out.
    /// </summary>
    public static List<string> GetRecentProjects(string directoryPath, DateTime today, int limit = 8, int days = 60)
    {
      var result = new List<string>();
      if (!DatabaseExists(directoryPath) || limit <= 0) return result;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT   p.Name, MAX(te.EntryDate || ' ' || te.StartTime) AS LastUse
        FROM     TimeEntries te
        JOIN     Projects    p  ON p.Id = te.ProjectId
        WHERE    te.EntryDate >= @since AND te.EntryDate <= @to AND te.DurationTicks > 0 AND p.IsArchived = 0
        GROUP BY p.Id
        ORDER BY LastUse DESC";
      command.Parameters.AddWithValue("@since", today.Date.AddDays(-days).ToString("yyyy-MM-dd"));
      command.Parameters.AddWithValue("@to", today.Date.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      while (reader.Read() && result.Count < limit)
      {
        string name = reader.GetString(0);
        if (Helpers.LiveTracker.IsWorkProject(name))
        {
          result.Add(name);
        }
      }
      return result;
    }

    public static List<SummaryObject> GetProjectDays(string directoryPath, string projectName)
    {
      var days = new List<SummaryObject>();
      if (!DatabaseExists(directoryPath)) return days;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.EntryDate, SUM(te.DurationTicks)
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  p.Name = @project
        GROUP BY te.EntryDate
        HAVING SUM(te.DurationTicks) > 0
        ORDER BY te.EntryDate DESC";
      command.Parameters.AddWithValue("@project", projectName);

      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        string   entryDateStr = reader.GetString(0);
        DateTime date         = DateTime.ParseExact(entryDateStr, "yyyy-MM-dd", null);
        TimeSpan duration     = TimeSpan.FromTicks(reader.GetInt64(1));
        days.Add(new SummaryObject(TimeHelper.FormatDateTime(date), duration, date.ToString("yyyyMMdd"), date: date));
      }

      return days;
    }

    /// <summary>
    /// Renames a project. With the normalised schema this is a single UPDATE on
    /// the Projects table – no TimeEntries rows are touched at all.
    /// </summary>
    public static void RenameProjectInAllFiles(string directoryPath, string oldProjectName, string newProjectName)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      Log.Information($"Starte Projektumbenennung: '{oldProjectName}' -> '{newProjectName}'");

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      var command = connection.CreateCommand();
      command.CommandText = "UPDATE Projects SET Name = @new WHERE Name = @old";
      command.Parameters.AddWithValue("@new", newProjectName);
      command.Parameters.AddWithValue("@old", oldProjectName);
      int rows = command.ExecuteNonQuery();
      InvalidateReadCache(directoryPath);

      Log.Information($"Projektumbenennung abgeschlossen. {rows} Projekt-Eintrag aktualisiert (alle TimeEntries automatisch via FK).");
    }

    public static void SaveEntriesForDate(string directoryPath, DateTime date, List<TimeEntryItem> entries)
    {
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      using var transaction = connection.BeginTransaction();

      try
      {
        string dateStr = date.ToString("yyyy-MM-dd");

        var deleteCmd = connection.CreateCommand();
        deleteCmd.Transaction = transaction;
        deleteCmd.CommandText = "DELETE FROM TimeEntries WHERE EntryDate = @date";
        deleteCmd.Parameters.AddWithValue("@date", dateStr);
        deleteCmd.ExecuteNonQuery();

        TimeSpan previousTime    = TimeSpan.Zero;
        string   previousProject = string.Empty;

        foreach (var entry in entries)
        {
          if (string.IsNullOrEmpty(entry.Time) || entry.Time.Length < 4) continue;

          string timeString = entry.Time.Replace(":", "");
          if (!TimeSpan.TryParseExact(timeString, "hhmm", null, out var currentTime)) continue;

          if (previousTime != TimeSpan.Zero && !string.IsNullOrEmpty(previousProject))
          {
            TimeSpan duration  = currentTime - previousTime;
            long     projectId = GetOrCreateProjectId(connection, transaction, previousProject);

            var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = @"
              INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
              VALUES (@date, @start, @end, @ticks, @projectId)";
            insertCmd.Parameters.AddWithValue("@date",      dateStr);
            insertCmd.Parameters.AddWithValue("@start",     previousTime.ToString());
            insertCmd.Parameters.AddWithValue("@end",       currentTime.ToString());
            insertCmd.Parameters.AddWithValue("@ticks",     duration.Ticks);
            insertCmd.Parameters.AddWithValue("@projectId", projectId);
            insertCmd.ExecuteNonQuery();
          }

          previousTime    = currentTime;
          previousProject = entry.Project ?? string.Empty;
        }

        // Insert the final cap entry (StartTime == EndTime, DurationTicks == 0). A last row that has a
        // time but no project yet (blank or whitespace) gets no cap: GetOrCreateProjectId would create a
        // project with an empty name for it. The segment before it is already stored above.
        if (previousTime != TimeSpan.Zero && !string.IsNullOrWhiteSpace(previousProject))
        {
          long projectId = GetOrCreateProjectId(connection, transaction, previousProject);

          var insertCmd = connection.CreateCommand();
          insertCmd.Transaction = transaction;
          insertCmd.CommandText = @"
            INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
            VALUES (@date, @start, @end, 0, @projectId)";
          insertCmd.Parameters.AddWithValue("@date",      dateStr);
          insertCmd.Parameters.AddWithValue("@start",     previousTime.ToString());
          insertCmd.Parameters.AddWithValue("@end",       previousTime.ToString());
          insertCmd.Parameters.AddWithValue("@projectId", projectId);
          insertCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        InvalidateReadCache(directoryPath);
        Log.Information($"Eintraege fuer den {dateStr} erfolgreich in der Datenbank gespeichert.");
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Speichern in die Datenbank: {ex.Message}");
        throw;
      }
    }

    /// <summary>
    /// The stored rows of every date from <paramref name="fromDate"/> to <paramref name="toDate"/> in ONE query
    /// (the bare EntryDate text filter uses the index), grouped per date in date order, rows in start-time order.
    /// For the plausibility check, which needs the raw rows (cap rows included), not the editor's list. A row whose
    /// time cannot be parsed is skipped (logged). Checks <paramref name="cancellationToken"/> per row.
    /// </summary>
    public static List<PlausibilityDay> LoadDayRows(string directoryPath, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
      var days = new List<PlausibilityDay>();
      if (!DatabaseExists(directoryPath)) return days;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.EntryDate, te.StartTime, te.EndTime, te.DurationTicks, p.Name
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  te.EntryDate >= @from AND te.EntryDate <= @to
        ORDER BY te.EntryDate, te.StartTime, te.Id";
      command.Parameters.AddWithValue("@from", fromDate.ToString("yyyy-MM-dd"));
      command.Parameters.AddWithValue("@to", toDate.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      string? currentDate = null;
      DateTime currentDay = default;
      List<StoredRow> currentRows = [];

      void Flush()
      {
        if (currentDate != null && currentRows.Count > 0) days.Add(new PlausibilityDay(currentDay, currentRows));
        currentRows = [];
      }

      while (reader.Read())
      {
        cancellationToken.ThrowIfCancellationRequested();
        string dateText = reader.GetString(0);
        if (!TimeSpan.TryParse(reader.GetString(1), out var start) || !TimeSpan.TryParse(reader.GetString(2), out var end)
            || !DateTime.TryParseExact(dateText, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
        {
          Log.Warning($"Datenprüfung: Zeile mit ungültigem Datum/Zeit übersprungen ({dateText}).");
          continue;
        }

        if (dateText != currentDate)
        {
          Flush();
          currentDate = dateText;
          currentDay = date.Date;
        }
        currentRows.Add(new StoredRow(start, end, TimeSpan.FromTicks(reader.GetInt64(3)), reader.GetString(4)));
      }
      Flush();

      return days;
    }

    public static List<TimeEntryItem> GetEntriesForDate(string directoryPath, DateTime date)
    {
      var items = new List<TimeEntryItem>();
      if (!DatabaseExists(directoryPath)) return items;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT te.StartTime, p.Name, te.EndTime
        FROM   TimeEntries te
        JOIN   Projects    p  ON p.Id = te.ProjectId
        WHERE  te.EntryDate = @date
        ORDER BY te.StartTime";
      command.Parameters.AddWithValue("@date", date.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      TimeSpan lastStartTime = TimeSpan.Zero;
      TimeSpan lastEndTime   = TimeSpan.Zero;
      bool     hasRecords    = false;

      while (reader.Read())
      {
        TimeSpan start   = TimeSpan.Parse(reader.GetString(0));
        string   project = reader.GetString(1);
        lastEndTime   = TimeSpan.Parse(reader.GetString(2));
        lastStartTime = start;
        hasRecords    = true;

        items.Add(new TimeEntryItem { Time = start.ToString(@"hh\:mm"), Project = project });
      }

      // Backwards compatibility: legacy records without a cap row get Feierabend appended
      if (hasRecords && lastStartTime != lastEndTime)
      {
        items.Add(new TimeEntryItem { Time = lastEndTime.ToString(@"hh\:mm"), Project = "Feierabend" });
      }

      return items;
    }

    // -------------------------------------------------------------------------
    // Keystroke activity (optional "Aktivitäts-Zeitleiste" - see
    // KeystrokeActivityService and TextEditorControl). Only ever a per-minute COUNT of key
    // presses is stored - never which key, never any resulting text - so this is no more
    // sensitive than the DurationTicks numbers already sitting next to it in this database.
    // -------------------------------------------------------------------------

    /// <summary>
    /// Adds (never overwrites) keystroke counts for a batch of per-minute buckets, in one
    /// transaction. Safe to call frequently with small batches (see
    /// KeystrokeActivityService's periodic flush) - existing counts for a bucket are
    /// incremented, not replaced, so a flush can never lose a previous flush's counts.
    /// No-ops quietly (rather than creating a database) when the target folder has no
    /// database yet, same as every other read/write in this file.
    /// </summary>
    public static void SaveKeystrokeCounts(string directoryPath, IEnumerable<(DateTime Date, int MinuteOfDay, long Count)> buckets)
    {
      if (string.IsNullOrEmpty(directoryPath)) return;
      var list = buckets as IList<(DateTime Date, int MinuteOfDay, long Count)> ?? buckets.ToList();
      if (list.Count == 0) return;

      InitializeDatabase(directoryPath);
      if (!DatabaseExists(directoryPath)) return;

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      EnsureKeystrokeActivityTable(connection);

      using var transaction = connection.BeginTransaction();
      try
      {
        foreach (var bucket in list)
        {
          if (bucket.Count <= 0) continue;

          var cmd = connection.CreateCommand();
          cmd.Transaction = transaction;
          cmd.CommandText = @"
            INSERT INTO KeystrokeActivity (EntryDate, MinuteOfDay, KeyCount)
            VALUES (@date, @minute, @count)
            ON CONFLICT(EntryDate, MinuteOfDay) DO UPDATE SET KeyCount = KeyCount + excluded.KeyCount";
          cmd.Parameters.AddWithValue("@date", bucket.Date.ToString("yyyy-MM-dd"));
          cmd.Parameters.AddWithValue("@minute", bucket.MinuteOfDay);
          cmd.Parameters.AddWithValue("@count", bucket.Count);
          cmd.ExecuteNonQuery();
        }

        transaction.Commit();
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error(ex, "Fehler beim Speichern der Tastatur-Aktivität");
      }
    }

    /// <summary>
    /// Returns every recorded keystroke bucket for one day, keyed by minute-of-day
    /// (0..1439). Used by TextEditorControl to compute each row's keystrokes-per-minute rate
    /// for the optional activity timeline. Empty when the feature has never been enabled or
    /// no database exists yet - callers should treat that the same as "no data", not an error.
    /// </summary>
    public static Dictionary<int, long> GetKeystrokeMinuteCounts(string directoryPath, DateTime date)
    {
      var result = new Dictionary<int, long>();
      if (string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return result;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      EnsureKeystrokeActivityTable(connection);

      var command = connection.CreateCommand();
      command.CommandText = "SELECT MinuteOfDay, KeyCount FROM KeystrokeActivity WHERE EntryDate = @date";
      command.Parameters.AddWithValue("@date", date.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        result[reader.GetInt32(0)] = reader.GetInt64(1);
      }
      return result;
    }

    /// <summary>
    /// Deletes keystroke buckets older than <paramref name="retentionDays"/>. Called
    /// opportunistically from KeystrokeActivityService's flush so the table doesn't grow
    /// forever - a minute-resolution table is small (at most 1440 rows/day) but there is no
    /// reason to keep counts for days nobody will ever look at again.
    /// </summary>
    public static void PruneOldKeystrokeActivity(string directoryPath, int retentionDays = 180)
    {
      if (retentionDays <= 0 || string.IsNullOrEmpty(directoryPath) || !DatabaseExists(directoryPath)) return;
      try
      {
        // Without this, a fresh v3 database that hasn't been touched by any other
        // KeystrokeActivity method yet (e.g. this is the very first call, right at app
        // startup) still has no KeystrokeActivity table - InitializeDatabase is what runs
        // the v3->v4 migration that creates it.
        InitializeDatabase(directoryPath);

        using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
        connection.Open();
        EnsureKeystrokeActivityTable(connection);

        var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM KeystrokeActivity WHERE EntryDate < @cutoff";
        cmd.Parameters.AddWithValue("@cutoff", DateTime.Today.AddDays(-retentionDays).ToString("yyyy-MM-dd"));
        cmd.ExecuteNonQuery();
      }
      catch (Exception ex)
      {
        Log.Warning(ex, "Alte Tastatur-Aktivitätsdaten konnten nicht bereinigt werden");
      }
    }

    public static List<DateTime> GetDatesWithExistingEntries(string directoryPath, DateTime startDate, DateTime endDate, bool skipWeekends)
    {
      var datesWithEntries = new List<DateTime>();
      if (!DatabaseExists(directoryPath)) return datesWithEntries;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();

      var command = connection.CreateCommand();
      command.CommandText = @"
        SELECT DISTINCT EntryDate
        FROM   TimeEntries
        WHERE  EntryDate >= @startDate AND EntryDate <= @endDate";
      command.Parameters.AddWithValue("@startDate", startDate.Date.ToString("yyyy-MM-dd"));
      command.Parameters.AddWithValue("@endDate", endDate.Date.ToString("yyyy-MM-dd"));

      using var reader = command.ExecuteReader();
      while (reader.Read())
      {
        if (DateTime.TryParse(reader.GetString(0), out var entryDate))
        {
          if (skipWeekends && (entryDate.DayOfWeek == DayOfWeek.Saturday || entryDate.DayOfWeek == DayOfWeek.Sunday))
          {
            continue;
          }
          datesWithEntries.Add(entryDate.Date);
        }
      }

      datesWithEntries.Sort();
      return datesWithEntries;
    }

    public static int SaveAbsenceRange(string directoryPath, DateTime startDate, DateTime endDate, string projectName, bool skipWeekends, bool useTargetHours, double customHoursPerDay)
    {
      if (!DatabaseExists(directoryPath)) return 0;
      InitializeDatabase(directoryPath);

      var targetConfig = GetTargetHoursConfig(directoryPath);
      int savedDays = 0;

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      using var transaction = connection.BeginTransaction();

      try
      {
        for (DateTime dt = startDate.Date; dt <= endDate.Date; dt = dt.AddDays(1))
        {
          if (skipWeekends && (dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday))
          {
            continue;
          }

          // Computed public holidays are never booked (in either hours mode): the day is already free.
          if (targetConfig.IsHoliday(dt)) continue;

          double hours = useTargetHours ? targetConfig.GetTargetHoursForDate(dt) : customHoursPerDay;
          if (hours <= 0) continue;

          string dateStr = dt.ToString("yyyy-MM-dd");

          var deleteCmd = connection.CreateCommand();
          deleteCmd.Transaction = transaction;
          deleteCmd.CommandText = "DELETE FROM TimeEntries WHERE EntryDate = @date";
          deleteCmd.Parameters.AddWithValue("@date", dateStr);
          deleteCmd.ExecuteNonQuery();

          TimeSpan startTime = new TimeSpan(8, 0, 0);
          TimeSpan endTime = startTime + TimeSpan.FromHours(hours);
          TimeSpan duration = TimeSpan.FromHours(hours);

          long projectId = GetOrCreateProjectId(connection, transaction, projectName);

          var insertCmd = connection.CreateCommand();
          insertCmd.Transaction = transaction;
          insertCmd.CommandText = @"
            INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
            VALUES (@date, @start, @end, @ticks, @projectId)";
          insertCmd.Parameters.AddWithValue("@date", dateStr);
          insertCmd.Parameters.AddWithValue("@start", startTime.ToString(@"hh\:mm\:ss"));
          insertCmd.Parameters.AddWithValue("@end", endTime.ToString(@"hh\:mm\:ss"));
          insertCmd.Parameters.AddWithValue("@ticks", duration.Ticks);
          insertCmd.Parameters.AddWithValue("@projectId", projectId);
          insertCmd.ExecuteNonQuery();

          // Cap entry
          var capCmd = connection.CreateCommand();
          capCmd.Transaction = transaction;
          capCmd.CommandText = @"
            INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
            VALUES (@date, @start, @end, 0, @projectId)";
          capCmd.Parameters.AddWithValue("@date", dateStr);
          capCmd.Parameters.AddWithValue("@start", endTime.ToString(@"hh\:mm\:ss"));
          capCmd.Parameters.AddWithValue("@end", endTime.ToString(@"hh\:mm\:ss"));
          capCmd.Parameters.AddWithValue("@projectId", projectId);
          capCmd.ExecuteNonQuery();

          savedDays++;
        }

        transaction.Commit();
        InvalidateReadCache(directoryPath);
        Log.Information($"Abwesenheits-Zeitraum ({projectName}) vom {startDate:yyyy-MM-dd} bis {endDate:yyyy-MM-dd} für {savedDays} Tage gespeichert.");
        return savedDays;
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Speichern des Abwesenheits-Zeitraums: {ex.Message}");
        throw;
      }
    }

    /// <summary>
    /// Records what is stored for every date from <paramref name="from"/> to <paramref name="to"/>
    /// (inclusive; a date without entries is included with no rows), so a destructive action on that
    /// range (a booking that overwrites days, removing absences) can be undone with
    /// <see cref="RestoreDays"/>. The raw rows are kept, not the editor's (time, project) list, so the
    /// restore is exact (seconds, cap rows and legacy rows included).
    /// </summary>
    public static List<DaySnapshot> SnapshotDays(string directoryPath, DateTime from, DateTime to)
    {
      var snapshot = new List<DaySnapshot>();
      from = from.Date;
      to = to.Date;
      if (to < from) return snapshot;

      var rowsByDate = new Dictionary<DateTime, List<DayRow>>();
      if (DatabaseExists(directoryPath))
      {
        InitializeDatabase(directoryPath);

        using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = @"
          SELECT te.EntryDate, te.StartTime, te.EndTime, te.DurationTicks, p.Name
          FROM   TimeEntries te
          JOIN   Projects    p  ON p.Id = te.ProjectId
          WHERE  te.EntryDate >= @from AND te.EntryDate <= @to
          ORDER BY te.EntryDate, te.StartTime, te.Id";
        command.Parameters.AddWithValue("@from", from.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("@to", to.ToString("yyyy-MM-dd"));

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
          if (!DateTime.TryParseExact(reader.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime date)) continue;

          if (!rowsByDate.TryGetValue(date.Date, out var rows))
          {
            rowsByDate[date.Date] = rows = new List<DayRow>();
          }
          rows.Add(new DayRow(reader.GetString(1), reader.GetString(2), reader.GetInt64(3), reader.GetString(4)));
        }
      }

      for (DateTime dt = from; dt <= to; dt = dt.AddDays(1))
      {
        snapshot.Add(new DaySnapshot(dt, rowsByDate.TryGetValue(dt, out var found) ? found : new List<DayRow>()));
      }
      return snapshot;
    }

    /// <summary>
    /// Puts every date of a snapshot back the way it was: the day's current entries are deleted and the
    /// snapshot's rows inserted (a date with no rows ends up without entries). One transaction.
    /// </summary>
    public static void RestoreDays(string directoryPath, IEnumerable<DaySnapshot> snapshot)
    {
      if (!DatabaseExists(directoryPath)) return;
      InitializeDatabase(directoryPath);

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      using var transaction = connection.BeginTransaction();

      try
      {
        foreach (var day in snapshot)
        {
          string dateStr = day.Date.ToString("yyyy-MM-dd");

          var deleteCmd = connection.CreateCommand();
          deleteCmd.Transaction = transaction;
          deleteCmd.CommandText = "DELETE FROM TimeEntries WHERE EntryDate = @date";
          deleteCmd.Parameters.AddWithValue("@date", dateStr);
          deleteCmd.ExecuteNonQuery();

          foreach (var row in day.Rows)
          {
            long projectId = GetOrCreateProjectId(connection, transaction, row.Project);

            var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = @"
              INSERT INTO TimeEntries (EntryDate, StartTime, EndTime, DurationTicks, ProjectId)
              VALUES (@date, @start, @end, @ticks, @projectId)";
            insertCmd.Parameters.AddWithValue("@date", dateStr);
            insertCmd.Parameters.AddWithValue("@start", row.StartTime);
            insertCmd.Parameters.AddWithValue("@end", row.EndTime);
            insertCmd.Parameters.AddWithValue("@ticks", row.DurationTicks);
            insertCmd.Parameters.AddWithValue("@projectId", projectId);
            insertCmd.ExecuteNonQuery();
          }
        }

        transaction.Commit();
        InvalidateReadCache(directoryPath);
        Log.Information($"Tage wiederhergestellt ({snapshot.Count()} Tage).");
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Wiederherstellen der Tage: {ex.Message}");
        throw;
      }
    }

    public static int DeleteAbsenceRange(string directoryPath, DateTime startDate, DateTime endDate, bool skipWeekends)
    {
      if (!DatabaseExists(directoryPath)) return 0;
      InitializeDatabase(directoryPath);

      int deletedDays = 0;

      using var connection = new SqliteConnection($"Data Source={GetDatabasePath(directoryPath)}");
      connection.Open();
      using var transaction = connection.BeginTransaction();

      try
      {
        for (DateTime dt = startDate.Date; dt <= endDate.Date; dt = dt.AddDays(1))
        {
          if (skipWeekends && (dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday))
          {
            continue;
          }

          string dateStr = dt.ToString("yyyy-MM-dd");

          var deleteCmd = connection.CreateCommand();
          deleteCmd.Transaction = transaction;
          deleteCmd.CommandText = "DELETE FROM TimeEntries WHERE EntryDate = @date";
          deleteCmd.Parameters.AddWithValue("@date", dateStr);
          int rows = deleteCmd.ExecuteNonQuery();
          if (rows > 0)
          {
            deletedDays++;
          }
        }

        transaction.Commit();
        InvalidateReadCache(directoryPath);
        Log.Information($"Abwesenheits-Zeitraum gelöscht vom {startDate:yyyy-MM-dd} bis {endDate:yyyy-MM-dd} ({deletedDays} Tage).");
        return deletedDays;
      }
      catch (Exception ex)
      {
        transaction.Rollback();
        Log.Error($"Fehler beim Löschen des Abwesenheits-Zeitraums: {ex.Message}");
        throw;
      }
    }
  }
}


