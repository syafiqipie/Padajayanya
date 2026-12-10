using System.Text;
using System.Text.Json;

namespace Padajayanya.Core.Editing;

/// <summary>
/// Reads and changes top-level string values in JSON text. A change
/// replaces only the bytes of one value, so formatting, key order and the
/// rest of the file stay as they are.
/// </summary>
public static class JsonText
{
    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>The string value of a top-level key, or null when the key is missing or not a string.</summary>
    /// <exception cref="JsonException">The text is not a JSON object.</exception>
    public static string? GetRootString(string text, string key)
    {
        var location = Locate(Encoding.UTF8.GetBytes(text), key);
        return location.ValueIsString ? location.Value : null;
    }

    /// <summary>
    /// Sets a top-level key to a string value. Replaces the existing value,
    /// or adds the key as the last property of the root object.
    /// </summary>
    /// <exception cref="JsonException">The text is not a JSON object, or the key holds a non-string value.</exception>
    public static string SetRootString(string text, string key, string value)
    {
        var encodedValue = JsonSerializer.Serialize(value);
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"{{\n  {JsonSerializer.Serialize(key)}: {encodedValue}\n}}\n";
        }

        var bytes = Encoding.UTF8.GetBytes(text);
        var start = bytes.AsSpan().StartsWith(Bom) ? Bom.Length : 0;
        var location = Locate(bytes, key);

        if (location.ValueStart >= 0)
        {
            if (!location.ValueIsString)
            {
                throw new JsonException($"'{key}' is not a string");
            }

            return Splice(bytes, location.ValueStart, location.ValueEnd, encodedValue);
        }

        // Insert after the last non-space byte before the closing brace.
        var close = location.RootEnd - 1;
        var last = close - 1;
        while (last >= start && IsSpace(bytes[last]))
        {
            last--;
        }

        var indent = location.FirstPropertyIndent ?? "  ";
        var property = $"{JsonSerializer.Serialize(key)}: {encodedValue}";
        var insert = bytes[last] switch
        {
            (byte)'{' => $"\n{indent}{property}\n",
            (byte)',' => $"\n{indent}{property}",
            _ => $",\n{indent}{property}",
        };
        return Splice(bytes, last + 1, last + 1, insert);
    }

    private static string Splice(byte[] bytes, int start, int end, string replacement)
    {
        var result = new List<byte>(bytes.Length + replacement.Length);
        result.AddRange(bytes.AsSpan(0, start));
        result.AddRange(Encoding.UTF8.GetBytes(replacement));
        result.AddRange(bytes.AsSpan(end));
        return Encoding.UTF8.GetString(result.ToArray());
    }

    private static bool IsSpace(byte b) => b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n';

    private sealed record Location(int ValueStart, int ValueEnd, bool ValueIsString, string? Value, int RootEnd, string? FirstPropertyIndent);

    /// <summary>Finds the byte range of a top-level key's value, and the end of the root object.</summary>
    private static Location Locate(byte[] bytes, string key)
    {
        var start = bytes.AsSpan().StartsWith(Bom) ? Bom.Length : 0;
        var reader = new Utf8JsonReader(bytes.AsSpan(start), ReaderOptions);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("the root is not a JSON object");
        }

        int valueStart = -1, valueEnd = -1;
        var isString = false;
        string? value = null;
        string? indent = null;

        while (reader.Read())
        {
            if (reader.CurrentDepth == 0 && reader.TokenType == JsonTokenType.EndObject)
            {
                var rootEnd = start + (int)reader.TokenStartIndex + 1;
                return new Location(valueStart, valueEnd, isString, value, rootEnd, indent);
            }

            if (reader.CurrentDepth != 1 || reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            var nameStart = start + (int)reader.TokenStartIndex;
            indent ??= IndentBefore(bytes, nameStart);
            var matches = reader.ValueTextEquals(key);
            reader.Read();
            if (!matches)
            {
                reader.Skip();
                continue;
            }

            // A later duplicate key wins, as in most JSON readers.
            valueStart = start + (int)reader.TokenStartIndex;
            isString = reader.TokenType == JsonTokenType.String;
            if (isString)
            {
                value = reader.GetString();
                valueEnd = start + (int)reader.BytesConsumed;
            }
            else
            {
                value = null;
                reader.Skip();
                valueEnd = start + (int)reader.BytesConsumed;
            }
        }

        throw new JsonException("the root object is not closed");
    }

    /// <summary>The spaces and tabs between the start of the line and <paramref name="position"/>, or null if other text precedes it.</summary>
    private static string? IndentBefore(byte[] bytes, int position)
    {
        var lineStart = position;
        while (lineStart > 0 && bytes[lineStart - 1] is (byte)' ' or (byte)'\t')
        {
            lineStart--;
        }

        return lineStart == 0 || bytes[lineStart - 1] == (byte)'\n'
            ? Encoding.UTF8.GetString(bytes, lineStart, position - lineStart)
            : null;
    }
}
