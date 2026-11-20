using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ArbeitszeitBericht.Helpers
{
    public enum SqlSuggestionKind
    {
        Column,
        Table,
        Function,
        Keyword
    }

    /// <summary>One suggestion; <see cref="InsertText"/> is what replaces the typed word (quoted when the name needs it).</summary>
    public sealed record SqlSuggestion(string Text, SqlSuggestionKind Kind, string? Detail = null)
    {
        public string InsertText => Kind is SqlSuggestionKind.Column or SqlSuggestionKind.Table ? SqlCompletion.QuoteIfNeeded(Text) : Text;
    }

    /// <summary>The tables (and views) of the database with their columns, for the autocomplete of the SQL console.</summary>
    public sealed class SqlSchema
    {
        public static readonly SqlSchema Empty = new(new Dictionary<string, IReadOnlyList<string>>());

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Tables { get; }

        public SqlSchema(IReadOnlyDictionary<string, IReadOnlyList<string>> tables)
        {
            // Keep the case-insensitive lookup SQL has, and the table order the caller gave.
            var copy = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in tables) copy[pair.Key] = pair.Value;
            Tables = copy;
        }

        public IReadOnlyList<string>? ColumnsOf(string table) => Tables.TryGetValue(table, out var columns) ? columns : null;
    }

    /// <summary>The suggestions for the word at the caret; <see cref="StartOffset"/> is where that word begins.</summary>
    public sealed record SqlCompletionResult(int StartOffset, string Prefix, IReadOnlyList<SqlSuggestion> Suggestions)
    {
        /// <summary>The suggestions that start with the typed prefix (case-insensitive).</summary>
        public IEnumerable<SqlSuggestion> Matching =>
            Suggestions.Where(s => s.Text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Decides what the SQL console suggests at a caret position: tables after FROM / JOIN / INTO / UPDATE,
    /// the columns of a table or alias after "name.", otherwise columns of the tables the statement uses
    /// (all tables' columns while it names none yet), table names, functions and keywords. Pure: no UI, no
    /// database - the schema is handed in.
    /// </summary>
    public static class SqlCompletion
    {
        /// <summary>Typed letters needed before the list opens by itself (Strg+Leertaste and "." need none).</summary>
        public const int AutoMinPrefix = 2;

        private static readonly HashSet<string> TableContextWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "FROM", "JOIN", "INTO", "UPDATE", "TABLE"
        };

        private static readonly Regex TableReference = new(
            @"\b(?:FROM|JOIN|UPDATE|INTO)\s+(?:""([^""]+)""|\[([^\]]+)\]|(\w+))(?:\s+(?:AS\s+)?(?:""([^""]+)""|(\w+)))?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex PlainName = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

        public static string QuoteIfNeeded(string name) =>
            PlainName.IsMatch(name) && !SqlSyntax.IsKeyword(name) ? name : "\"" + name.Replace("\"", "\"\"") + "\"";

        /// <param name="force">True for Strg+Leertaste: suggest even without a typed prefix.</param>
        /// <returns>null when nothing should be suggested here (inside a string or comment, after a number, too little typed).</returns>
        public static SqlCompletionResult? Get(string text, int caret, SqlSchema schema, bool force)
        {
            caret = Math.Clamp(caret, 0, text.Length);
            var tokens = SqlSyntax.Tokenize(text);
            if (IsInsideStringOrComment(tokens, text, caret)) return null;

            int wordStart = caret;
            while (wordStart > 0 && IsWordChar(text[wordStart - 1])) wordStart--;
            string prefix = text.Substring(wordStart, caret - wordStart);
            if (prefix.Length > 0 && char.IsDigit(prefix[0])) return null;

            string masked = Mask(text, tokens);
            int statementStart = caret == 0 ? 0 : masked.LastIndexOf(';', caret - 1) + 1;
            int semicolon = masked.IndexOf(';', caret);
            int statementEnd = semicolon < 0 ? masked.Length : semicolon;
            string statement = masked.Substring(statementStart, statementEnd - statementStart);
            var references = ParseTableReferences(statement, schema);

            // "name." -> the columns of that table / alias
            if (wordStart > 0 && masked[wordStart - 1] == '.')
            {
                int qualifierEnd = wordStart - 1;
                int qualifierStart = qualifierEnd;
                while (qualifierStart > 0 && IsWordChar(masked[qualifierStart - 1])) qualifierStart--;
                if (qualifierStart == qualifierEnd) return null;

                string qualifier = masked.Substring(qualifierStart, qualifierEnd - qualifierStart);
                string? table = ResolveQualifier(qualifier, references, schema);
                var columns = table == null ? null : schema.ColumnsOf(table);
                if (table == null || columns == null) return null;

                var suggestions = columns.Select(c => new SqlSuggestion(c, SqlSuggestionKind.Column, "Spalte · " + table)).ToList();
                return Finish(wordStart, prefix, suggestions, force: true);
            }

            if (!force && prefix.Length < AutoMinPrefix) return null;

            string previous = PreviousWord(masked, wordStart);
            var result = new List<SqlSuggestion>();

            if (TableContextWords.Contains(previous))
            {
                result.AddRange(schema.Tables.Keys.Select(t => new SqlSuggestion(t, SqlSuggestionKind.Table, "Tabelle")));
            }
            else
            {
                result.AddRange(ColumnSuggestions(references, schema));
                result.AddRange(schema.Tables.Keys.Select(t => new SqlSuggestion(t, SqlSuggestionKind.Table, "Tabelle")));
                result.AddRange(SqlSyntax.FunctionNames.Select(f => new SqlSuggestion(f, SqlSuggestionKind.Function, "Funktion")));
                result.AddRange(SqlSyntax.KeywordNames
                    .Where(k => !SqlSyntax.FunctionNames.Contains(k))
                    .Select(k => new SqlSuggestion(k, SqlSuggestionKind.Keyword, "Schlüsselwort")));
            }

            return Finish(wordStart, prefix, result, force);
        }

        private static SqlCompletionResult? Finish(int wordStart, string prefix, List<SqlSuggestion> suggestions, bool force)
        {
            var result = new SqlCompletionResult(wordStart, prefix, suggestions);
            var matches = result.Matching.ToList();
            if (matches.Count == 0) return null;

            // Typed automatically and the word is already complete (nothing but itself matches): stay quiet.
            if (!force && prefix.Length > 0 && matches.All(m => m.Text.Equals(prefix, StringComparison.OrdinalIgnoreCase))) return null;

            return result;
        }

        private static IEnumerable<SqlSuggestion> ColumnSuggestions(List<(string Table, string? Alias)> references, SqlSchema schema)
        {
            // The statement's own tables; before a FROM names one, every table's columns.
            var tables = references.Count > 0
                ? references.Select(r => r.Table).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : schema.Tables.Keys.ToList();

            var byColumn = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var table in tables)
            {
                foreach (var column in schema.ColumnsOf(table) ?? Array.Empty<string>())
                {
                    if (!byColumn.TryGetValue(column, out var owners))
                    {
                        byColumn[column] = owners = new List<string>();
                        order.Add(column);
                    }
                    owners.Add(table);
                }
            }

            return order.Select(c => new SqlSuggestion(c, SqlSuggestionKind.Column, "Spalte · " + string.Join(", ", byColumn[c])));
        }

        private static List<(string Table, string? Alias)> ParseTableReferences(string statement, SqlSchema schema)
        {
            var list = new List<(string, string?)>();
            var match = TableReference.Match(statement);
            while (match.Success)
            {
                // The table name is group 1 ("quoted"), 2 ([bracketed]) or 3 (plain); the alias group 4 or 5.
                var nameGroup = match.Groups[1].Success ? match.Groups[1] : match.Groups[2].Success ? match.Groups[2] : match.Groups[3];
                string name = nameGroup.Value;
                int nameEnd = nameGroup.Index + nameGroup.Length + (nameGroup == match.Groups[3] ? 0 : 1);

                string alias = FirstNonEmpty(match.Groups[4].Value, match.Groups[5].Value);
                bool aliasIsKeyword = alias.Length > 0 && match.Groups[4].Length == 0 && SqlSyntax.IsKeyword(alias);
                bool hasAlias = alias.Length > 0 && !aliasIsKeyword;

                if (schema.ColumnsOf(name) != null) // not a CTE, a typo or a subquery
                {
                    list.Add((name, hasAlias ? alias : null));
                }

                // Without a real alias the next word (JOIN, WHERE, ...) may start the next reference: do not swallow it.
                int next = hasAlias ? match.Index + match.Length : nameEnd;
                match = TableReference.Match(statement, next);
            }
            return list;
        }

        private static string? ResolveQualifier(string qualifier, List<(string Table, string? Alias)> references, SqlSchema schema)
        {
            foreach (var reference in references)
            {
                if (reference.Alias != null && reference.Alias.Equals(qualifier, StringComparison.OrdinalIgnoreCase)) return reference.Table;
            }
            foreach (var reference in references)
            {
                if (reference.Table.Equals(qualifier, StringComparison.OrdinalIgnoreCase)) return reference.Table;
            }
            return schema.ColumnsOf(qualifier) != null
                ? schema.Tables.Keys.First(k => k.Equals(qualifier, StringComparison.OrdinalIgnoreCase))
                : null;
        }

        // The word before the one being typed ("" when punctuation comes first).
        private static string PreviousWord(string masked, int wordStart)
        {
            int end = wordStart;
            while (end > 0 && char.IsWhiteSpace(masked[end - 1])) end--;
            int start = end;
            while (start > 0 && IsWordChar(masked[start - 1])) start--;
            return masked.Substring(start, end - start);
        }

        // Strings and comments blanked out (same length), so their words and semicolons never count.
        private static string Mask(string text, IReadOnlyList<SqlToken> tokens)
        {
            var builder = new StringBuilder(text);
            foreach (var token in tokens)
            {
                if (token.Kind is SqlTokenKind.String or SqlTokenKind.Comment)
                {
                    for (int i = token.Start; i < token.End; i++) builder[i] = ' ';
                }
            }
            return builder.ToString();
        }

        private static bool IsInsideStringOrComment(IReadOnlyList<SqlToken> tokens, string text, int caret)
        {
            foreach (var token in tokens)
            {
                if (token.Kind is not (SqlTokenKind.String or SqlTokenKind.Comment or SqlTokenKind.QuotedIdentifier)) continue;
                if (caret <= token.Start) continue;
                if (caret < token.End) return true;

                // Right at the end: still inside when the token was never closed (or is a line comment).
                if (caret == token.End && !IsClosed(token, text)) return true;
            }
            return false;
        }

        private static bool IsClosed(SqlToken token, string text)
        {
            if (token.Kind == SqlTokenKind.Comment)
            {
                return text[token.Start + 1] == '*' && token.Length >= 4 && text[token.End - 1] == '/' && text[token.End - 2] == '*';
            }
            char open = text[token.Start];
            char close = open == '[' ? ']' : open;
            return token.Length >= 2 && text[token.End - 1] == close;
        }

        private static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(v => v.Length > 0) ?? string.Empty;

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
    }
}
