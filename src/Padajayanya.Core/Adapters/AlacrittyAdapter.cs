using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// Alacritty: <c>alacritty.toml</c> imports two owned files, one with the
/// theme colors and one with the <c>[font]</c> table.
/// </summary>
public sealed class AlacrittyAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public const string ThemeFileName = "padajayanya-theme.toml";
    public const string FontFileName = "padajayanya-font.toml";

    public override string Id => "alacritty";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme | ToolCapabilities.Font;
    protected override string ExecutableName => "alacritty";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "alacritty");

    private string MainPath => Path.Combine(ConfigDirectory, "alacritty.toml");
    private string ThemePath => Path.Combine(ConfigDirectory, ThemeFileName);
    private string FontPath => Path.Combine(ConfigDirectory, FontFileName);
    private string ThemesDirectory => Path.Combine(ConfigDirectory, "alacritty-theme", "themes");

    public override bool IsInstalled() => base.IsInstalled() || File.Exists(MainPath);

    public override bool IsInitialized()
    {
        var main = ReadText(MainPath);
        if (main is null)
        {
            return false;
        }

        var names = Imports(main).Select(Path.GetFileName).ToList();
        return names.Contains(ThemeFileName) && names.Contains(FontFileName);
    }

    public override ToolSettings ReadCurrent()
    {
        var main = ReadText(MainPath);
        if (main is null)
        {
            return new ToolSettings(null, null);
        }

        // The main file overrides imported files, so its [font] wins when present.
        var font = TomlText.GetString(main, "font", "normal", "family");
        if (IsInitialized())
        {
            font ??= TomlText.GetString(ReadText(FontPath) ?? "", "font", "normal", "family");
            return new ToolSettings(OwnedFile.ReadTheme(ThemePath), font);
        }

        var theme = Imports(main).Select(ThemeNameOfImport).LastOrDefault(n => n is not null);
        return new ToolSettings(theme, font);
    }

    public override IReadOnlyList<string> ListNativeThemes() =>
        FileStems(ThemesDirectory, "*.toml").Order(StringComparer.Ordinal).ToList();

    public override bool AcceptsTheme(string theme) => File.Exists(ThemeFilePath(theme));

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
        var imports = Imports(main)
            .Where(i => ThemeNameOfImport(i) is null)
            .Where(i => Path.GetFileName(i) is not (ThemeFileName or FontFileName))
            .Append(ThemeFileName)
            .Append(FontFileName);

        plan.WriteFile(ThemePath, ThemeFileContent(current.Theme), $"create {ThemeFileName} with the current theme");
        plan.WriteFile(FontPath, FontFileContent(current.Font), $"create {FontFileName} with the current font");

        var newMain = TomlText.SetStringArray(main, "general", "import", imports);
        if (TomlText.HasTable(newMain, "font"))
        {
            newMain = TomlText.CommentOutTable(newMain, "font");
        }

        plan.WriteFile(MainPath, newMain, "import the pj files; comment out [font]");
        return plan;
    }

    public override ChangePlan Plan(ToolSettings desired)
    {
        if (!IsInitialized())
        {
            return NotInitialized();
        }

        var plan = new ChangePlan(Id);
        if (desired.Theme is not null)
        {
            plan.WriteFile(ThemePath, ThemeFileContent(desired.Theme), $"theme {desired.Theme}");
        }

        if (desired.Font is not null)
        {
            plan.WriteFile(FontPath, FontFileContent(desired.Font), $"font {desired.Font}");
        }

        return plan;
    }

    public override string? Reload() => "Alacritty reloads its configuration automatically";

    private static IReadOnlyList<string> Imports(string main) =>
        TomlText.GetStringArray(main, "general", "import")
        ?? TomlText.GetStringArray(main, "import") // before Alacritty 0.14
        ?? [];

    private string ThemeFilePath(string theme) => Path.Combine(ThemesDirectory, theme + ".toml");

    /// <summary>The theme name when an import points into the alacritty-theme directory.</summary>
    private string? ThemeNameOfImport(string import)
    {
        var expanded = Env.ExpandHome(import);
        var full = Path.GetFullPath(Path.IsPathRooted(expanded) ? expanded : Path.Combine(ConfigDirectory, expanded));
        return Path.GetDirectoryName(full) == Path.GetFullPath(ThemesDirectory)
            ? Path.GetFileNameWithoutExtension(full)
            : null;
    }

    private string ThemeFileContent(string? theme) =>
        theme is null
            ? OwnedFile.Header(null)
            : OwnedFile.Header(theme) + File.ReadAllText(ThemeFilePath(theme));

    private static string FontFileContent(string? font) =>
        font is null
            ? OwnedFile.Header(null)
            : OwnedFile.Header(null) + $"\n[font]\nnormal = {{ family = {TomlText.Quote(font)} }}\n";
}
