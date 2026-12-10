using System.CommandLine;

namespace Padajayanya.Cli;

/// <summary>Shell completion: candidates come from the command definitions and their completion sources.</summary>
internal static class Completion
{
    public const string Command = "__complete";

    private const string FishScript = """
        # Fish completions for pj (Padajayanya). Written by `pj completions fish`.
        # pj computes the candidates, so this file does not change when pj does.
        complete --command pj --erase
        complete --command pj --no-files --arguments '(pj __complete "$(commandline --current-token)" (commandline --tokens-expanded --cut-at-cursor))'

        """;

    public static int PrintScript(string shell)
    {
        if (shell != "fish")
        {
            Console.Error.WriteLine($"error: no completion script for '{shell}'; only fish is supported");
            return 2;
        }

        Console.Write(FishScript);
        return 0;
    }

    /// <summary>
    /// Prints one candidate per line, with its description after a tab.
    /// <paramref name="previousWords"/> starts with the program name and has
    /// shell quoting already removed; <paramref name="currentWord"/> is the
    /// partly typed word at the cursor, as typed.
    /// </summary>
    public static int PrintCandidates(RootCommand root, string currentWord, IReadOnlyList<string> previousWords)
    {
        // The parser treats the word after a boolean flag as the flag's
        // possible value and then offers nothing else. Flag positions do not
        // matter for completion, so the flags are left out of the parsed line.
        var flags = BooleanFlags(root);
        var used = previousWords.Skip(1).Where(flags.ContainsKey).Select(w => flags[w]).ToHashSet();
        var words = previousWords.Skip(1).Where(w => !flags.ContainsKey(w)).Select(Quote).Append(Unquote(currentWord));
        var line = "pj " + string.Join(' ', words);

        foreach (var item in root.Parse(line).GetCompletions(line.Length))
        {
            // Skip the help aliases (-h, -?, /h, /?); --help is enough.
            if (item.Label is "-h" or "-?" || item.Label.StartsWith('/') || (flags.TryGetValue(item.Label, out var flag) && used.Contains(flag)))
            {
                continue;
            }

            var description = (item.Documentation ?? item.Detail)?.Split('\n')[0].Trim();
            Console.WriteLine(string.IsNullOrEmpty(description) ? item.Label : $"{item.Label}\t{description}");
        }

        return 0;
    }

    /// <summary>Every name and alias of the boolean options in the command tree, mapped to its option.</summary>
    private static Dictionary<string, Option> BooleanFlags(Command command)
    {
        var flags = new Dictionary<string, Option>(StringComparer.Ordinal);
        foreach (var option in command.Options.Where(o => o.ValueType == typeof(bool)))
        {
            foreach (var name in option.Aliases.Append(option.Name))
            {
                flags[name] = option;
            }
        }

        foreach (var subcommand in command.Subcommands)
        {
            foreach (var (name, option) in BooleanFlags(subcommand))
            {
                flags.TryAdd(name, option);
            }
        }

        return flags;
    }

    private static string Quote(string word) =>
        word.Length == 0 || word.Any(c => char.IsWhiteSpace(c) || c == '"') ? $"\"{word.Replace("\"", "\\\"")}\"" : word;

    /// <summary>Removes a leading quote and backslash escapes from a partly typed word.</summary>
    private static string Unquote(string word)
    {
        var text = word.TrimStart('"', '\'').Replace("\\", "");
        return text.Any(char.IsWhiteSpace) ? "\"" + text : text;
    }
}
