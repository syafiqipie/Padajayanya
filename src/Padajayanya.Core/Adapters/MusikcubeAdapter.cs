using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// musikcube: <c>settings.json</c> selects the theme <c>padajayanya</c>, and
/// pj writes that theme's file, <c>themes/padajayanya.json</c>. musikcube
/// writes all of <c>settings.json</c> when it exits, so pj changes that file
/// only once, and only while musikcube is not running. musikcube reads
/// themes at start; a change shows at its next start.
/// </summary>
public sealed partial class MusikcubeAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public const string OwnedName = "padajayanya";

    /// <summary>Records the applied theme in the owned file; musikcube ignores unknown keys.</summary>
    private const string ThemeKey = "pj_theme";

    private static readonly Lazy<IReadOnlyList<JsonObject>> BuiltInThemes = new(() =>
        BuiltInResources.List("musikcube").Select(r => Parse(r.Content)).OfType<JsonObject>().ToList());

    public override string Id => "musikcube";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "musikcube";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "musikcube");

    private string SettingsPath => Path.Combine(ConfigDirectory, "settings.json");
    private string UserThemesDirectory => Path.Combine(ConfigDirectory, "themes");
    private string OwnedPath => Path.Combine(UserThemesDirectory, OwnedName + ".json");

    public override ToolSettings ReadCurrent()
    {
        var selected = ReadSelectedTheme(out _);
        if (selected != OwnedName)
        {
            return new ToolSettings(string.IsNullOrEmpty(selected) ? null : selected, null);
        }

        return new ToolSettings(ReadThemeFile(OwnedPath)?[ThemeKey]?.GetValue<string>() ?? OwnedName, null);
    }

    public override IReadOnlyList<string> ListNativeThemes() =>
        Themes().Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is not { } theme)
        {
            return plan;
        }

        var selected = ReadSelectedTheme(out var settingsError);
        if (settingsError is not null)
        {
            plan.Errors.Add(settingsError);
            return plan;
        }

        if (!Themes().TryGetValue(theme, out var source))
        {
            plan.Errors.Add($"unknown theme '{theme}'");
            return plan;
        }

        var selectOwned = selected != OwnedName;
        if (selectOwned && IsRunning())
        {
            plan.Errors.Add("quit musikcube first: it rewrites settings.json when it exits");
            return plan;
        }

        var owned = (JsonObject)source.DeepClone();
        owned["name"] = OwnedName;
        owned[ThemeKey] = theme;
        plan.WriteFile(OwnedPath, owned.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", $"theme {theme}");

        if (selectOwned)
        {
            plan.WriteFile(
                SettingsPath,
                JsonText.SetRootString(ReadText(SettingsPath) ?? "", "ColorTheme", OwnedName),
                $"set \"ColorTheme\" to \"{OwnedName}\"");
        }

        return plan;
    }

    public override string? Reload() => IsRunning() ? "restart musikcube to see the new theme" : null;

    private bool IsRunning() =>
        Env.Processes.Run("pgrep", ["-x", "-u", Env.UserName, ExecutableName]).ExitCode == 0;

    /// <summary>All themes by name: bundled with musikcube, the user's own, and those shipped with pj.</summary>
    private Dictionary<string, JsonObject> Themes()
    {
        var themes = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var files = ApplicationThemeDirectories()
            .Append(UserThemesDirectory)
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.json"))
            .Where(f => Path.GetFullPath(f) != Path.GetFullPath(OwnedPath));

        foreach (var theme in files.Select(ReadThemeFile).OfType<JsonObject>().Concat(BuiltInThemes.Value))
        {
            if (theme["name"]?.GetValueKind() == JsonValueKind.String && theme["schemaVersion"] is not null)
            {
                themes.TryAdd(theme["name"]!.GetValue<string>(), theme);
            }
        }

        return themes;
    }

    /// <summary>
    /// The <c>themes</c> directory next to the real musikcube binary. Homebrew
    /// installs <c>musikcube</c> as a script that changes to that directory.
    /// </summary>
    private IEnumerable<string> ApplicationThemeDirectories()
    {
        if (Env.FindExecutable(ExecutableName) is { } executable)
        {
            var real = RealPath(executable);
            if (ReadText(real) is { } script && script.StartsWith("#!", StringComparison.Ordinal)
                && WrapperDirectory().Match(script) is { Success: true } match)
            {
                yield return Path.Combine(match.Groups["dir"].Value + match.Groups["rest"].Value, "themes");
            }

            yield return Path.Combine(Path.GetDirectoryName(real)!, "themes");
            yield return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(real)!, "..", "share", "musikcube", "themes"));
        }

        yield return "/usr/share/musikcube/themes";
        yield return "/usr/lib/musikcube/themes";
    }

    private string? ReadSelectedTheme(out string? error)
    {
        error = null;
        if (ReadText(SettingsPath) is not { } text || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            return JsonText.GetRootString(text, "ColorTheme");
        }
        catch (JsonException e)
        {
            error = $"{SettingsPath} is not valid JSON: {e.Message}";
            return null;
        }
    }

    private static JsonObject? ReadThemeFile(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static JsonObject? Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Matches: cd "/prefix/Cellar/musikcube/3.0.5"/share/musikcube/
    [GeneratedRegex(@"^cd ""(?<dir>[^""]+)""(?<rest>\S*)", RegexOptions.Multiline)]
    private static partial Regex WrapperDirectory();
}
