namespace Padajayanya.Core;

/// <summary>
/// Paths, process access and platform facts used by all adapters.
/// Tests create their own instance with temporary directories.
/// </summary>
public sealed class ToolEnvironment
{
    public required string Home { get; init; }
    public required string ConfigHome { get; init; }
    public required string StateHome { get; init; }
    public required string UserName { get; init; }
    public required bool IsMacOS { get; init; }
    public required IProcessRunner Processes { get; init; }
    public Func<string, string?> FindExecutable { get; init; } = PathLookup.Find;

    /// <summary>Claude Code's configuration directory: <c>$CLAUDE_CONFIG_DIR</c>, else <c>~/.claude</c>.</summary>
    public string ClaudeConfigDir
    {
        get => claudeConfigDir ?? Path.Combine(Home, ".claude");
        init => claudeConfigDir = value;
    }

    private readonly string? claudeConfigDir;

    /// <summary>Directory for Padajayanya's own configuration.</summary>
    public string PjConfigDir => Path.Combine(ConfigHome, "padajayanya");

    /// <summary>Directory for Padajayanya's backups and other state.</summary>
    public string PjStateDir => Path.Combine(StateHome, "padajayanya");

    public static ToolEnvironment FromSystem()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        string Xdg(string variable, string fallback)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            return string.IsNullOrEmpty(value) ? Path.Combine(home, fallback) : value;
        }

        return new ToolEnvironment
        {
            Home = home,
            ConfigHome = Xdg("XDG_CONFIG_HOME", ".config"),
            StateHome = Xdg("XDG_STATE_HOME", Path.Combine(".local", "state")),
            UserName = Environment.UserName,
            IsMacOS = OperatingSystem.IsMacOS(),
            Processes = new SystemProcessRunner(),
            ClaudeConfigDir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } claude
                ? claude
                : Path.Combine(home, ".claude"),
        };
    }

    /// <summary>Expands a leading <c>~/</c> to the home directory.</summary>
    public string ExpandHome(string path) =>
        path == "~" ? Home
        : path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Home, path[2..])
        : path;

    /// <summary>Writes a path under the home directory as <c>~/...</c>.</summary>
    public string ContractHome(string path)
    {
        var prefix = Home.EndsWith('/') ? Home : Home + "/";
        return path.StartsWith(prefix, StringComparison.Ordinal) ? "~/" + path[prefix.Length..] : path;
    }
}

/// <summary>Finds executables on PATH and in common package-manager directories.</summary>
public static class PathLookup
{
    // A GUI program started outside a shell may not have these on PATH.
    private static readonly string[] ExtraDirectories =
    [
        "/opt/homebrew/bin",
        "/usr/local/bin",
        "/home/linuxbrew/.linuxbrew/bin",
    ];

    public static string? Find(string name)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var directories = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Concat(ExtraDirectories)
            .Append(Path.Combine(home, ".local", "bin"));

        foreach (var directory in directories)
        {
            var candidate = Path.Combine(directory, name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
