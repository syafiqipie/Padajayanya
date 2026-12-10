using System.Text.RegularExpressions;
using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// Ghostty: the main config ends with <c>config-file = padajayanya</c>; the
/// owned file holds <c>theme</c> and <c>font-family</c>. Ghostty loads
/// included files after the file that names them, so the last include wins.
/// Themes shipped with pj (<c>BuiltIn/ghostty/</c>) are written to the
/// user theme directory when a plan uses them.
/// </summary>
public sealed partial class GhosttyAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public const string OwnedFileName = "padajayanya";
    private const int MaxIncludeDepth = 8;
    private IReadOnlyList<string>? themes;

    public override string Id => "ghostty";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme | ToolCapabilities.Font;
    protected override string ExecutableName => "ghostty";

    protected override string ConfigDirectory
    {
        get
        {
            var xdg = Path.Combine(Env.ConfigHome, "ghostty");
            var mac = Path.Combine(Env.Home, "Library", "Application Support", "com.mitchellh.ghostty");
            return Env.IsMacOS && !Directory.Exists(xdg) && Directory.Exists(mac) ? mac : xdg;
        }
    }

    private string MainPath
    {
        get
        {
            var modern = Path.Combine(ConfigDirectory, "config.ghostty");
            return File.Exists(modern) ? modern : Path.Combine(ConfigDirectory, "config");
        }
    }

    private string OwnedPath => Path.Combine(ConfigDirectory, OwnedFileName);

    private string ThemesDirectory => Path.Combine(ConfigDirectory, "themes");

    /// <summary>Ghostty themes shipped with pj, by theme name.</summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> BuiltInThemes = new(() =>
        BuiltInResources.List("ghostty").ToDictionary(r => r.Name, r => r.Content, StringComparer.Ordinal));

    public override bool IsInitialized() =>
        ReadText(MainPath) is { } main
        && ParseLines(main).Any(e => e.Key == "config-file" && IncludeName(e.Value) == OwnedFileName)
        && OwnedFile.IsOwned(OwnedPath);

    public override ToolSettings ReadCurrent()
    {
        var effective = new EffectiveValues();
        Load(MainPath, effective, 0);
        return new ToolSettings(effective.Theme, effective.Fonts.FirstOrDefault());
    }

    public override IReadOnlyList<string> ListNativeThemes()
    {
        if (themes is not null)
        {
            return themes;
        }

        var executable = Env.FindExecutable(ExecutableName);
        var result = executable is null ? null : Env.Processes.Run(executable, ["+list-themes", "--plain"]);
        themes = result is { Ok: true }
            ? result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(l => SourceSuffix().Replace(l, ""))
                .Concat(BuiltInThemes.Value.Keys)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [.. BuiltInThemes.Value.Keys];
        return themes;
    }

    public override ChangePlan PlanInit()
    {
        var plan = new ChangePlan(Id);
        var main = ReadText(MainPath);
        if (main is null)
        {
            plan.Errors.Add($"{MainPath} not found");
            return plan;
        }

        var current = ReadCurrent();
        plan.WriteFile(OwnedPath, OwnedContent(current.Theme, current.Font), "create the pj file with the current theme and font");

        if (!ParseLines(main).Any(e => e.Key == "config-file" && IncludeName(e.Value) == OwnedFileName))
        {
            var separator = main.Length == 0 || main.EndsWith('\n') ? "" : "\n";
            plan.WriteFile(MainPath, main + separator + $"config-file = {OwnedFileName}\n", "include the pj file last");
        }

        return plan;
    }

    public override ChangePlan Plan(ToolSettings desired)
    {
        if (!IsInitialized())
        {
            return NotInitialized();
        }

        var owned = new EffectiveValues();
        Load(OwnedPath, owned, MaxIncludeDepth);
        var plan = new ChangePlan(Id);
        if (desired.Theme is not null && BuiltInThemes.Value.TryGetValue(desired.Theme, out var themeContent))
        {
            plan.WriteFile(
                Path.Combine(ThemesDirectory, desired.Theme),
                OwnedFile.Header(desired.Theme) + themeContent,
                $"install the pj theme '{desired.Theme}'");
        }

        plan.WriteFile(
            OwnedPath,
            OwnedContent(desired.Theme ?? owned.Theme, desired.Font ?? owned.Fonts.FirstOrDefault()),
            string.Join(", ", new[] { desired.Theme is null ? null : $"theme {desired.Theme}", desired.Font is null ? null : $"font {desired.Font}" }.OfType<string>()));
        return plan;
    }

    public override string? Reload() =>
        Env.IsMacOS
            ? "reload Ghostty with its reload_config key binding"
            : SignalProcesses("USR2", "ghostty");

    private static string OwnedContent(string? theme, string? font)
    {
        var text = OwnedFile.Header(theme);
        if (theme is not null)
        {
            text += $"theme = {theme}\n";
        }

        if (font is not null)
        {
            // An empty value clears font-family entries from earlier files.
            text += "font-family = \"\"\n" + $"font-family = \"{font}\"\n";
        }

        return text;
    }

    private sealed class EffectiveValues
    {
        public string? Theme { get; set; }
        public List<string> Fonts { get; } = [];
    }

    private void Load(string path, EffectiveValues values, int depth)
    {
        if (depth > MaxIncludeDepth || ReadText(path) is not { } text)
        {
            return;
        }

        var includes = new List<string>();
        foreach (var (key, value) in ParseLines(text))
        {
            switch (key)
            {
                case "theme":
                    values.Theme = value;
                    break;
                case "font-family" when value.Length == 0:
                    values.Fonts.Clear();
                    break;
                case "font-family":
                    values.Fonts.Add(value);
                    break;
                case "config-file":
                    includes.Add(value);
                    break;
            }
        }

        var directory = Path.GetDirectoryName(path)!;
        foreach (var include in includes)
        {
            var name = Env.ExpandHome(IncludeName(include));
            Load(Path.IsPathRooted(name) ? name : Path.Combine(directory, name), values, depth + 1);
        }
    }

    /// <summary>Removes the optional-include marker <c>?</c>.</summary>
    private static string IncludeName(string value) => value.StartsWith('?') ? value[1..] : value;

    private static IEnumerable<(string Key, string Value)> ParseLines(string text)
    {
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var equals = line.IndexOf('=');
            if (equals < 0)
            {
                continue;
            }

            var value = line[(equals + 1)..].Trim();
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            {
                value = value[1..^1];
            }

            yield return (line[..equals].Trim(), value);
        }
    }

    [GeneratedRegex(@"\s+\((resources|user)\)$")]
    private static partial Regex SourceSuffix();
}
