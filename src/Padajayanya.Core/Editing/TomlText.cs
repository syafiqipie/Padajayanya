using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;
using Tomlyn.Syntax;

namespace Padajayanya.Core.Editing;

/// <summary>
/// Reads and edits TOML text in place. Edits find the exact source span of
/// a value with the Tomlyn syntax tree and replace only that text, so
/// comments, order and formatting stay unchanged.
/// </summary>
public static class TomlText
{
    /// <summary>Reads a string at a key path, for example ("font", "normal", "family").</summary>
    public static string? GetString(string text, params string[] path) => GetValue(text, path) as string;

    /// <summary>Reads an array of strings at a key path. Returns null when absent.</summary>
    public static IReadOnlyList<string>? GetStringArray(string text, params string[] path) =>
        GetValue(text, path) is TomlArray array ? array.OfType<string>().ToList() : null;

    public static bool HasTable(string text, string table) => FindTable(Parse(text), table) is not null;

    /// <summary>Sets a top-level string key. Inserts the key when it is missing.</summary>
    public static string SetRootString(string text, string key, string value)
    {
        var document = Parse(text);
        var literal = Quote(value);
        var existing = FindRootKey(document, key);
        if (existing?.Value is not null)
        {
            return Splice(text, existing.Value.Span, literal);
        }

        var line = $"{key} = {literal}\n";
        var lastRootKey = document.KeyValues.LastOrDefault();
        if (lastRootKey is not null)
        {
            return text.Insert(LineEndAfter(text, lastRootKey.Span.Offset + lastRootKey.Span.Length - 1), line);
        }

        if (document.Tables.Any())
        {
            return line + "\n" + text;
        }

        return AppendLine(text, line);
    }

    /// <summary>Sets <c>[table] key = ["a", "b"]</c>. Creates the key or table when missing.</summary>
    public static string SetStringArray(string text, string table, string key, IEnumerable<string> values)
    {
        var document = Parse(text);
        var literal = "[" + string.Join(", ", values.Select(Quote)) + "]";

        var tableSyntax = FindTable(document, table);
        if (tableSyntax is not null)
        {
            var item = tableSyntax.Items.FirstOrDefault(kv => KeyName(kv.Key) == key);
            if (item?.Value is not null)
            {
                return Splice(text, item.Value.Span, literal);
            }

            var headerEnd = tableSyntax.CloseBracket!.Span.Offset;
            return text.Insert(LineEndAfter(text, headerEnd), $"{key} = {literal}\n");
        }

        var dotted = FindRootKey(document, $"{table}.{key}");
        if (dotted?.Value is not null)
        {
            return Splice(text, dotted.Value.Span, literal);
        }

        // A new table must come after all top-level keys: before the first
        // table header, or at the end of the file.
        var block = $"[{table}]\n{key} = {literal}\n";
        var firstTable = document.Tables.FirstOrDefault();
        return firstTable is null
            ? AppendLine(text, block)
            : text.Insert(LineStart(text, firstTable.Span.Offset), block + "\n");
    }

    /// <summary>Puts <c># </c> in front of every line of a table, header included.</summary>
    public static string CommentOutTable(string text, string table)
    {
        var tableSyntax = FindTable(Parse(text), table);
        if (tableSyntax is null)
        {
            return text;
        }

        var start = LineStart(text, tableSyntax.Span.Offset);
        var end = LineEndAfter(text, tableSyntax.Span.Offset + tableSyntax.Span.Length - 1);
        var lines = text[start..end].Split('\n');
        var commented = string.Join('\n', lines.Select(l => l.Trim().Length == 0 ? l : "# " + l));
        return text[..start] + commented + text[end..];
    }

    public static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    private static object? GetValue(string text, string[] path)
    {
        object? current = TomlSerializer.Deserialize<TomlTable>(text);
        foreach (var part in path)
        {
            if (current is not TomlTable table || !table.TryGetValue(part, out current))
            {
                return null;
            }
        }

        return current;
    }

    private static DocumentSyntax Parse(string text)
    {
        var document = SyntaxParser.Parse(text, "config.toml", true);
        if (document.HasErrors)
        {
            throw new FormatException("TOML parse error: " + string.Join("; ", document.Diagnostics));
        }

        return document;
    }

    private static string KeyName(KeySyntax? key) => key?.ToString().Trim() ?? "";

    private static KeyValueSyntax? FindRootKey(DocumentSyntax document, string key) =>
        document.KeyValues.FirstOrDefault(kv => KeyName(kv.Key) == key);

    private static TableSyntax? FindTable(DocumentSyntax document, string name) =>
        document.Tables.OfType<TableSyntax>().FirstOrDefault(t => KeyName(t.Name) == name);

    private static string Splice(string text, SourceSpan span, string replacement) =>
        text[..span.Offset] + replacement + text[(span.Offset + span.Length)..];

    private static int LineStart(string text, int offset)
    {
        var newline = offset > 0 ? text.LastIndexOf('\n', offset - 1) : -1;
        return newline + 1;
    }

    /// <summary>Index just after the newline that ends the line containing <paramref name="offset"/>.</summary>
    internal static int LineEndAfter(string text, int offset)
    {
        var newline = text.IndexOf('\n', Math.Max(offset, 0));
        return newline < 0 ? text.Length : newline + 1;
    }

    private static string AppendLine(string text, string line) =>
        text.Length == 0 || text.EndsWith('\n') ? text + line : text + "\n" + line;
}
