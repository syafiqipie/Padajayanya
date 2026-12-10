using System.Text.Json;
using System.Text.Json.Nodes;
using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// Claude Code: <c>settings.json</c> selects the custom theme
/// <c>custom:padajayanya</c>, and pj writes that theme's file,
/// <c>themes/padajayanya.json</c>. Claude Code watches the themes directory
/// and applies a changed theme file in running sessions.
/// </summary>
public sealed class ClaudeAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public const string OwnedSlug = "padajayanya";
    public const string OwnedReference = "custom:" + OwnedSlug;

    /// <summary>JSON files have no comments, so the theme name is recorded in the display name.</summary>
    private const string NamePrefix = "pj: ";

    private const string CustomPrefix = "custom:";
    private const string Auto = "auto";

    /// <summary>The documented base themes of a custom theme.</summary>
    public static readonly IReadOnlyList<string> BuiltInThemes =
        ["dark", "light", "dark-daltonized", "light-daltonized", "dark-ansi", "light-ansi"];

    public override string Id => "claude";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "claude";
    protected override string ConfigDirectory => Env.ClaudeConfigDir;

    private string SettingsPath => Path.Combine(ConfigDirectory, "settings.json");
    private string ThemesDirectory => Path.Combine(ConfigDirectory, "themes");
    private string OwnedPath => Path.Combine(ThemesDirectory, OwnedSlug + ".json");

    public override bool IsInstalled() => base.IsInstalled() || Directory.Exists(ConfigDirectory);

    public override ToolSettings ReadCurrent()
    {
        var selected = ReadSelectedTheme(out _);
        if (selected != OwnedReference)
        {
            return new ToolSettings(selected, null);
        }

        var name = ReadThemeFile(OwnedPath)?["name"]?.GetValue<string>();
        return new ToolSettings(
            name is not null && name.StartsWith(NamePrefix, StringComparison.Ordinal) ? name[NamePrefix.Length..] : OwnedReference,
            null);
    }

    public override IReadOnlyList<string> ListNativeThemes() =>
        BuiltInThemes
            .Append(Auto)
            .Concat(FileStems(ThemesDirectory, "*.json")
                .Where(slug => slug != OwnedSlug)
                .Order(StringComparer.Ordinal)
                .Select(slug => CustomPrefix + slug))
            .ToList();

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is not { } theme)
        {
            return plan;
        }

        var settings = ReadText(SettingsPath) ?? "";
        var selected = ReadSelectedTheme(out var settingsError);
        if (settingsError is not null)
        {
            plan.Errors.Add(settingsError);
            return plan;
        }

        if (theme == Auto)
        {
            SelectTheme(plan, settings, Auto);
            return plan;
        }

        var content = OwnedContent(theme, out var contentError);
        if (contentError is not null)
        {
            plan.Errors.Add(contentError);
            return plan;
        }

        if (!Directory.Exists(ThemesDirectory))
        {
            plan.Notes.Add($"{Env.ContractHome(ThemesDirectory)} is new; restart running Claude Code sessions once");
        }

        plan.WriteFile(OwnedPath, content!, $"theme {theme}");
        if (selected != OwnedReference)
        {
            SelectTheme(plan, settings, OwnedReference);
        }

        return plan;
    }

    private void SelectTheme(ChangePlan plan, string settings, string value)
    {
        plan.WriteFile(SettingsPath, JsonText.SetRootString(settings, "theme", value), $"set \"theme\" to \"{value}\"");
        plan.Notes.Add("running Claude Code sessions may need a restart to use the new \"theme\" setting");
    }

    /// <summary>The <c>theme</c> value in settings.json, or null when not set.</summary>
    private string? ReadSelectedTheme(out string? error)
    {
        error = null;
        if (ReadText(SettingsPath) is not { } text || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            return JsonText.GetRootString(text, "theme");
        }
        catch (JsonException e)
        {
            error = $"{SettingsPath} is not valid JSON: {e.Message}";
            return null;
        }
    }

    /// <summary>The owned theme file for a built-in theme, or a copy of another custom theme.</summary>
    private string? OwnedContent(string theme, out string? error)
    {
        error = null;
        string baseTheme;
        JsonObject overrides;

        if (BuiltInThemes.Contains(theme))
        {
            baseTheme = theme;
            overrides = [];
        }
        else if (theme.StartsWith(CustomPrefix, StringComparison.Ordinal)
                 && theme[CustomPrefix.Length..] is var slug
                 && slug != OwnedSlug
                 && ReadThemeFile(Path.Combine(ThemesDirectory, slug + ".json")) is { } source)
        {
            baseTheme = source["base"]?.GetValue<string>() ?? "dark";
            overrides = source["overrides"]?.DeepClone() as JsonObject ?? [];
        }
        else
        {
            error = $"unknown theme '{theme}'";
            return null;
        }

        var file = new JsonObject
        {
            ["name"] = NamePrefix + theme,
            ["base"] = baseTheme,
            ["overrides"] = overrides,
        };
        return file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }

    private static JsonObject? ReadThemeFile(string path)
    {
        if (ReadText(path) is not { } text)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text, documentOptions: new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            }) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
