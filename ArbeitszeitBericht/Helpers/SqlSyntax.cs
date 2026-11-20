using System;
using System.Collections.Generic;

namespace ArbeitszeitBericht.Helpers
{
    public enum SqlTokenKind
    {
        Keyword,
        Type,
        Function,
        String,
        QuotedIdentifier,
        Number,
        Comment,
        Parameter
    }

    public readonly record struct SqlToken(int Start, int Length, SqlTokenKind Kind)
    {
        public int End => Start + Length;
    }

    /// <summary>
    /// A small SQLite tokenizer for the syntax coloring of the SQL console. It only finds the spans that get a
    /// color (identifiers and punctuation stay uncolored) and never throws: unterminated strings and comments
    /// simply run to the end of the text, so half-typed SQL is colored sensibly while the user types.
    /// </summary>
    public static class SqlSyntax
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ABORT", "ADD", "AFTER", "ALL", "ALTER", "ANALYZE", "AND", "AS", "ASC", "ATTACH", "AUTOINCREMENT",
            "BEFORE", "BEGIN", "BETWEEN", "BY", "CASCADE", "CASE", "CAST", "CHECK", "COLLATE", "COLUMN", "COMMIT",
            "CONFLICT", "CONSTRAINT", "CREATE", "CROSS", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP",
            "DATABASE", "DEFAULT", "DEFERRABLE", "DEFERRED", "DELETE", "DESC", "DETACH", "DISTINCT", "DROP",
            "EACH", "ELSE", "END", "ESCAPE", "EXCEPT", "EXCLUSIVE", "EXISTS", "EXPLAIN", "FAIL", "FALSE", "FILTER",
            "FOR", "FOREIGN", "FROM", "FULL", "GLOB", "GROUP", "HAVING", "IF", "IGNORE", "IMMEDIATE", "IN",
            "INDEX", "INDEXED", "INITIALLY", "INNER", "INSERT", "INSTEAD", "INTERSECT", "INTO", "IS", "ISNULL",
            "JOIN", "KEY", "LEFT", "LIKE", "LIMIT", "MATCH", "NATURAL", "NO", "NOT", "NOTHING", "NOTNULL", "NULL",
            "OF", "OFFSET", "ON", "OR", "ORDER", "OUTER", "OVER", "PARTITION", "PLAN", "PRAGMA", "PRIMARY",
            "QUERY", "RAISE", "RECURSIVE", "REFERENCES", "REGEXP", "REINDEX", "RELEASE", "RENAME", "REPLACE",
            "RESTRICT", "RETURNING", "RIGHT", "ROLLBACK", "ROW", "ROWS", "SAVEPOINT", "SELECT", "SET", "TABLE",
            "TEMP", "TEMPORARY", "THEN", "TO", "TRANSACTION", "TRIGGER", "TRUE", "UNION", "UNIQUE", "UPDATE",
            "USING", "VACUUM", "VALUES", "VIEW", "VIRTUAL", "WHEN", "WHERE", "WINDOW", "WITH", "WITHOUT"
        };

        private static readonly HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase)
        {
            "BLOB", "BOOLEAN", "CHAR", "DATE", "DATETIME", "DECIMAL", "DOUBLE", "FLOAT", "INT", "INTEGER",
            "NUMERIC", "REAL", "TEXT", "VARCHAR"
        };

        public static bool IsKeyword(string word) => Keywords.Contains(word);

        /// <summary>The keywords, upper case and sorted - the keyword suggestions of the SQL console.</summary>
        public static IReadOnlyList<string> KeywordNames { get; } = SortedUpper(Keywords);

        /// <summary>Common SQLite functions, upper case and sorted - the function suggestions of the SQL console.</summary>
        public static IReadOnlyList<string> FunctionNames { get; } = SortedUpper(new[]
        {
            "ABS", "AVG", "COALESCE", "COUNT", "DATE", "DATETIME", "GROUP_CONCAT", "HEX", "IFNULL", "IIF", "INSTR",
            "JULIANDAY", "LENGTH", "LOWER", "LTRIM", "MAX", "MIN", "NULLIF", "PRINTF", "QUOTE", "RANDOM", "REPLACE",
            "ROUND", "RTRIM", "STRFTIME", "SUBSTR", "SUM", "TIME", "TOTAL", "TRIM", "TYPEOF", "UNIXEPOCH", "UPPER"
        });

        private static string[] SortedUpper(IEnumerable<string> words)
        {
            var list = new List<string>();
            foreach (var word in words) list.Add(word.ToUpperInvariant());
            list.Sort(StringComparer.Ordinal);
            return list.ToArray();
        }

        public static IReadOnlyList<SqlToken> Tokenize(string text)
        {
            var tokens = new List<SqlToken>();
            int i = 0;
            int n = text.Length;

            while (i < n)
            {
                char c = text[i];

                if (c == '-' && i + 1 < n && text[i + 1] == '-')
                {
                    int end = IndexOfLineEnd(text, i);
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Comment));
                    i = end;
                }
                else if (c == '/' && i + 1 < n && text[i + 1] == '*')
                {
                    int close = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    int end = close < 0 ? n : close + 2;
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Comment));
                    i = end;
                }
                else if (c == '\'')
                {
                    int end = SkipQuoted(text, i, '\'');
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.String));
                    i = end;
                }
                else if (c == '"' || c == '`')
                {
                    int end = SkipQuoted(text, i, c);
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.QuotedIdentifier));
                    i = end;
                }
                else if (c == '[')
                {
                    int close = text.IndexOf(']', i + 1);
                    int end = close < 0 ? n : close + 1;
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.QuotedIdentifier));
                    i = end;
                }
                else if (char.IsDigit(c) || (c == '.' && i + 1 < n && char.IsDigit(text[i + 1])))
                {
                    int end = SkipNumber(text, i);
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Number));
                    i = end;
                }
                else if (c == '?' || ((c == ':' || c == '@' || c == '$') && i + 1 < n && IsWordChar(text[i + 1])))
                {
                    int end = i + 1;
                    while (end < n && IsWordChar(text[end])) end++;
                    tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Parameter));
                    i = end;
                }
                else if (IsWordStart(c))
                {
                    int end = i + 1;
                    while (end < n && IsWordChar(text[end])) end++;
                    string word = text.Substring(i, end - i);

                    // A word directly followed by "(" is a function call (COUNT(, strftime(, replace(), unless it is a
                    // keyword that merely takes a parenthesis (IN (, VALUES (, EXISTS (, ...).
                    int look = end;
                    while (look < n && (text[look] == ' ' || text[look] == '\t')) look++;
                    bool callSyntax = look < n && text[look] == '(';

                    if (Keywords.Contains(word) && !(callSyntax && word.Equals("REPLACE", StringComparison.OrdinalIgnoreCase)))
                    {
                        tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Keyword));
                    }
                    else if (Types.Contains(word))
                    {
                        tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Type));
                    }
                    else if (callSyntax)
                    {
                        tokens.Add(new SqlToken(i, end - i, SqlTokenKind.Function));
                    }
                    i = end;
                }
                else
                {
                    i++;
                }
            }

            return tokens;
        }

        private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_';
        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static int IndexOfLineEnd(string text, int from)
        {
            for (int i = from; i < text.Length; i++)
            {
                if (text[i] == '\n' || text[i] == '\r') return i;
            }
            return text.Length;
        }

        // Returns the index after the closing quote; a doubled quote inside is an escaped quote.
        private static int SkipQuoted(string text, int start, char quote)
        {
            int i = start + 1;
            while (i < text.Length)
            {
                if (text[i] == quote)
                {
                    if (i + 1 < text.Length && text[i + 1] == quote)
                    {
                        i += 2;
                        continue;
                    }
                    return i + 1;
                }
                i++;
            }
            return text.Length;
        }

        private static int SkipNumber(string text, int start)
        {
            int i = start;
            if (text[i] == '0' && i + 1 < text.Length && (text[i + 1] == 'x' || text[i + 1] == 'X'))
            {
                i += 2;
                while (i < text.Length && Uri.IsHexDigit(text[i])) i++;
                return i;
            }

            while (i < text.Length && char.IsDigit(text[i])) i++;
            if (i < text.Length && text[i] == '.')
            {
                i++;
                while (i < text.Length && char.IsDigit(text[i])) i++;
            }
            if (i < text.Length && (text[i] == 'e' || text[i] == 'E'))
            {
                int j = i + 1;
                if (j < text.Length && (text[j] == '+' || text[j] == '-')) j++;
                if (j < text.Length && char.IsDigit(text[j]))
                {
                    while (j < text.Length && char.IsDigit(text[j])) j++;
                    i = j;
                }
            }
            return i;
        }
    }
}
