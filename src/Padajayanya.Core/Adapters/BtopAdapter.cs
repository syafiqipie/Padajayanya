using System.Text.RegularExpressions;
using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// btop: the <c>color_theme</c> line in <c>btop.conf</c> names the theme.
/// btop 1.3.1 and later reload the configuration on SIGUSR2. Themes shipped
/// with pj (<c>BuiltIn/btop/</c>) are written to the user theme directory
/// when a plan uses them.
/// </summary>
public sealed partial class BtopAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    private static readonly Version FirstVersionWithReload = new(1, 3, 1);

    private static readonly Lazy<IReadOnlyDictionary<string, string>> BuiltInThemes = new(() =>
        BuiltInResources.List("btop").ToDictionary(r => Path.GetFileNameWithoutExtension(r.Name), r => r.Content, StringComparer.Ordinal));

    public override string Id => "btop";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "btop";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "btop");

    private string ConfigPath => Path.Combine(ConfigDirectory, "btop.conf");
    private string UserThemesDirectory => Path.Combine(ConfigDirectory, "themes");

    /// <summary>The bundled theme directories btop searches, relative to its executable or the system.</summary>
    private IEnumerable<string> SystemThemeDirectories()
    {
        if (Env.FindExecutable(ExecutableName) is { } executable)
        {
            var real = RealPath(executable);
            yield return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(real)!, "..", "share", "btop", "themes"));
        }

        yield return "/usr/share/btop/themes";
        yield return "/usr/local/share/btop/themes";
    }

    public override ToolSettings ReadCurrent()
    {
        if (ReadText(ConfigPath) is not { } text || ThemeLine().Match(text) is not { Success: true } match)
        {
            return new ToolSettings(null, null);
        }

        var value = match.Groups["value"].Value;
        // The value may be a path to a .theme file; the theme name is its stem.
        return new ToolSettings(value.EndsWith(".theme", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(value) : value, null);
    }

    public override IReadOnlyList<string> ListNativeThemes() =>
        new[] { "Default", "TTY" }
            .Concat(SystemThemeDirectories().SelectMany(d => FileStems(d, "*.theme")))
            .Concat(FileStems(UserThemesDirectory, "*.theme"))
            .Concat(BuiltInThemes.Value.Keys)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is not { } theme)
        {
            return plan;
        }

        if (BuiltInThemes.Value.TryGetValue(theme, out var content))
        {
            plan.WriteFile(
                Path.Combine(UserThemesDirectory, theme + ".theme"),
                OwnedFile.Header(theme) + content,
                $"install the pj theme '{theme}'");
        }

        var text = ReadText(ConfigPath) ?? "";
        var line = $"color_theme = \"{theme}\"";
        var updated = ThemeLine().IsMatch(text)
            ? ThemeLine().Replace(text, line, 1)
            : text + (text.Length == 0 || text.EndsWith('\n') ? "" : "\n") + line + "\n";
        plan.WriteFile(ConfigPath, updated, $"theme {theme}");
        return plan;
    }

    public override string? Reload()
    {
        var executable = Env.FindExecutable(ExecutableName);
        var result = executable is null ? null : Env.Processes.Run(executable, ["--version"]);
        var match = result is { Ok: true } ? VersionNumber().Match(result.StdOut) : null;
        if (match is { Success: true } && Version.Parse(match.Value) >= FirstVersionWithReload)
        {
            return SignalProcesses("USR2", ExecutableName);
        }

        return "restart btop to see the new theme";
    }

    [GeneratedRegex(@"^color_theme[ \t]*=[ \t]*""?(?<value>[^""\r\n]*)""?[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex ThemeLine();

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionNumber();
}
