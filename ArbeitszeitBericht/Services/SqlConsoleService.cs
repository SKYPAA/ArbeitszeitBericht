using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using ArbeitszeitBericht.Helpers;
using Microsoft.Data.Sqlite;

namespace ArbeitszeitBericht.Services
{
    /// <summary>The outcome of one SQL console run: the last result set that has columns (as display strings), or an error.</summary>
    public sealed class SqlQueryResult
    {
        public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();

        /// <summary>One array per row, one display string per column; <c>null</c> is an SQL NULL.</summary>
        public IReadOnlyList<string?[]> Rows { get; init; } = Array.Empty<string?[]>();

        /// <summary>True when the rows were cut at <see cref="SqlConsoleService.MaxRows"/>.</summary>
        public bool Truncated { get; init; }

        /// <summary>Rows changed by the statements (INSERT/UPDATE/DELETE); only meaningful in write mode.</summary>
        public int RecordsAffected { get; init; }

        public int StatementCount { get; init; }
        public TimeSpan Elapsed { get; init; }

        /// <summary>The database's error message, or null when the run succeeded.</summary>
        public string? Error { get; init; }

        public bool HasResultSet => Columns.Count > 0;
    }

    /// <summary>
    /// Backs the developer SQL console: runs raw SQL against the database file. By default the file is
    /// opened read-only (SQLite itself refuses every write, so nothing can be damaged by a typo); write
    /// mode is an explicit opt-in and drops the read cache afterwards.
    /// </summary>
    public static class SqlConsoleService
    {
        /// <summary>Rows kept in memory for the grid; a bigger result is cut and flagged as truncated.</summary>
        public const int MaxRows = 5000;

        /// <summary>The "Tabellen" preset: the user tables only (no indexes, no SQLite's own sqlite_* tables).</summary>
        public const string TablesQuery = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

        /// <summary>
        /// Reads the tables and views with their columns (read-only) for the autocomplete. Never throws: an
        /// unreadable database gives an empty schema, and the keywords are still suggested.
        /// </summary>
        public static SqlSchema LoadSchema(string directoryPath)
        {
            string dbPath = DatabaseService.GetDatabasePath(directoryPath);
            if (string.IsNullOrEmpty(dbPath) || !System.IO.File.Exists(dbPath)) return SqlSchema.Empty;

            try
            {
                var builder = new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
                using var connection = new SqliteConnection(builder.ConnectionString);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    "SELECT m.name, p.name FROM sqlite_master m, pragma_table_info(m.name) p " +
                    "WHERE m.type IN ('table', 'view') AND m.name NOT LIKE 'sqlite_%' ORDER BY m.name, p.cid";

                var tables = new Dictionary<string, IReadOnlyList<string>>();
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    string table = reader.GetString(0);
                    if (!tables.TryGetValue(table, out var columns))
                    {
                        tables[table] = columns = new List<string>();
                    }
                    ((List<string>)columns).Add(reader.GetString(1));
                }
                return new SqlSchema(tables);
            }
            catch (Exception)
            {
                return SqlSchema.Empty;
            }
        }

        public static SqlQueryResult Execute(string directoryPath, string sql, bool allowWrite, CancellationToken token = default)
        {
            var watch = Stopwatch.StartNew();
            string dbPath = DatabaseService.GetDatabasePath(directoryPath);

            if (string.IsNullOrWhiteSpace(sql))
            {
                return new SqlQueryResult { Error = "Keine SQL-Anweisung eingegeben.", Elapsed = watch.Elapsed };
            }
            if (string.IsNullOrEmpty(dbPath) || !System.IO.File.Exists(dbPath))
            {
                return new SqlQueryResult { Error = "Keine Datenbank ausgewählt oder Datei nicht gefunden.", Elapsed = watch.Elapsed };
            }

            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = allowWrite ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            IReadOnlyList<string> columns = Array.Empty<string>();
            var rows = new List<string?[]>();
            bool truncated = false;
            int statements = 0;
            int affected = 0;

            try
            {
                using var connection = new SqliteConnection(builder.ConnectionString);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.CommandTimeout = 0;

                using var reader = command.ExecuteReader();
                do
                {
                    token.ThrowIfCancellationRequested();
                    statements++;

                    if (reader.FieldCount > 0)
                    {
                        // The last statement that returns columns is the one shown.
                        columns = ReadColumns(reader);
                        rows = new List<string?[]>();
                        truncated = false;
                        while (reader.Read())
                        {
                            token.ThrowIfCancellationRequested();
                            if (rows.Count >= MaxRows)
                            {
                                truncated = true;
                                break;
                            }
                            rows.Add(ReadRow(reader));
                        }
                    }
                }
                while (reader.NextResult());

                affected = Math.Max(reader.RecordsAffected, 0);
            }
            catch (OperationCanceledException)
            {
                return new SqlQueryResult { Error = "Abgebrochen.", Elapsed = watch.Elapsed };
            }
            catch (Exception ex)
            {
                return new SqlQueryResult { Error = ex.Message, Elapsed = watch.Elapsed };
            }
            finally
            {
                if (allowWrite)
                {
                    // Whatever ran may have changed the file; never serve stale cached reads.
                    DatabaseService.InvalidateReadCache(directoryPath);
                }
            }

            return new SqlQueryResult
            {
                Columns = columns,
                Rows = rows,
                Truncated = truncated,
                RecordsAffected = affected,
                StatementCount = statements,
                Elapsed = watch.Elapsed
            };
        }

        private static string[] ReadColumns(SqliteDataReader reader)
        {
            var names = new string[reader.FieldCount];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = reader.GetName(i);
            }
            return names;
        }

        private static string?[] ReadRow(SqliteDataReader reader)
        {
            var row = new string?[reader.FieldCount];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = FormatValue(reader.IsDBNull(i) ? null : reader.GetValue(i));
            }
            return row;
        }

        internal static string? FormatValue(object? value) => value switch
        {
            null => null,
            byte[] bytes => $"BLOB ({bytes.Length} Bytes)",
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
    }
}
