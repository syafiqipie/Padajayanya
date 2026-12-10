using Padajayanya.Core;

namespace Padajayanya.Cli;

/// <summary>Text output: aligned tables and change plans.</summary>
internal static class Output
{
    public static void Table(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
    {
        var all = rows.Prepend(headers).ToList();
        var widths = Enumerable.Range(0, headers.Count)
            .Select(i => all.Max(r => r[i].Length))
            .ToArray();
        foreach (var row in all)
        {
            Console.WriteLine(string.Join("  ", row.Select((cell, i) => cell.PadRight(widths[i]))).TrimEnd());
        }
    }

    public static void Plans(IReadOnlyList<ChangePlan> plans, ToolEnvironment env, bool showDiff)
    {
        if (plans.Count == 0)
        {
            Console.WriteLine("No changes.");
            return;
        }

        foreach (var plan in plans)
        {
            Console.WriteLine($"{plan.ToolId}:");
            foreach (var error in plan.Errors)
            {
                Console.WriteLine($"  error: {error}");
            }

            foreach (var action in plan.Actions)
            {
                switch (action)
                {
                    case WriteFileAction write:
                        var verb = write.OldContent is null ? "create" : "change";
                        Console.WriteLine($"  {verb} {env.ContractHome(write.Path)}: {write.Description}");
                        if (showDiff)
                        {
                            foreach (var line in LineDiff.Changes(write.OldContent ?? "", write.NewContent))
                            {
                                Console.WriteLine("      " + line);
                            }
                        }

                        break;
                    case RunCommandAction command:
                        Console.WriteLine($"  run: {command.Description}");
                        break;
                }
            }

            foreach (var note in plan.Notes)
            {
                Console.WriteLine($"  note: {note}");
            }
        }
    }

    /// <summary>Without --verbose: only the errors and notes of the plans, one line each.</summary>
    public static void Problems(IReadOnlyList<ChangePlan> plans)
    {
        foreach (var plan in plans)
        {
            foreach (var error in plan.Errors)
            {
                Console.Error.WriteLine($"error: {plan.ToolId}: {error}");
            }

            foreach (var note in plan.Notes)
            {
                Console.WriteLine($"note: {plan.ToolId}: {note}");
            }
        }
    }

    /// <summary>Prints errors, and with <paramref name="verbose"/> also what was written and reloaded. Returns the exit code.</summary>
    public static int Result(ApplyResult result, IReadOnlyList<(string Tool, string Note)> reloads, ToolEnvironment env, bool verbose)
    {
        foreach (var error in result.Errors)
        {
            Console.Error.WriteLine($"error: {error}");
        }

        if (!verbose)
        {
            return result.Success ? 0 : 1;
        }

        foreach (var path in result.Written)
        {
            Console.WriteLine($"wrote {env.ContractHome(path)}");
        }

        foreach (var command in result.CommandsRun)
        {
            Console.WriteLine($"ran: {command}");
        }

        if (result.BackupDirectory is not null)
        {
            Console.WriteLine($"backups: {env.ContractHome(result.BackupDirectory)}");
        }

        foreach (var (tool, note) in reloads)
        {
            Console.WriteLine($"{tool}: {note}");
        }

        return result.Success ? 0 : 1;
    }
}

/// <summary>A line diff based on the longest common subsequence. Returns only changed lines, removals first.</summary>
internal static class LineDiff
{
    public static IEnumerable<string> Changes(string before, string after)
    {
        var a = Lines(before);
        var b = Lines(after);
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && a[x] == b[y])
            {
                x++;
                y++;
            }
            else if (x < a.Length && (y == b.Length || lcs[x + 1, y] >= lcs[x, y + 1]))
            {
                yield return "- " + a[x++];
            }
            else
            {
                yield return "+ " + b[y++];
            }
        }
    }

    /// <summary>Splits into lines; the newline at the end of the last line does not start another line.</summary>
    private static string[] Lines(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        var lines = text.Split('\n');
        return text.EndsWith('\n') ? lines[..^1] : lines;
    }
}
