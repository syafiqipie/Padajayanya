using System.Text.RegularExpressions;

namespace Padajayanya.Core.Editing;

/// <summary>
/// Reads and edits a top-level scalar in YAML text by line, keeping the rest
/// of the file and any trailing comment unchanged. Only for simple
/// <c>key: value</c> lines at column 0.
/// </summary>
public static class YamlText
{
    public static string? GetTopLevelScalar(string text, string key)
    {
        var match = KeyLine(key).Match(text);
        return match.Success ? Unquote(match.Groups["value"].Value.Trim()) : null;
    }

    public static string SetTopLevelScalar(string text, string key, string value)
    {
        var literal = "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        var match = KeyLine(key).Match(text);
        if (match.Success)
        {
            var group = match.Groups["value"];
            return text[..group.Index] + literal + text[(group.Index + group.Length)..];
        }

        var line = $"{key}: {literal}\n";
        return text.Length == 0 || text.EndsWith('\n') ? text + line : text + "\n" + line;
    }

    private static Regex KeyLine(string key) => new(
        "^" + Regex.Escape(key) + @":[ \t]*(?<value>""(?:[^""\\]|\\.)*""|'[^']*'|[^#\r\n]*?)[ \t]*(?:#.*)?\r?$",
        RegexOptions.Multiline);

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        if (value.Length >= 2 && value[0] == '\'' && value[^1] == '\'')
        {
            return value[1..^1].Replace("''", "'");
        }

        return value;
    }
}
