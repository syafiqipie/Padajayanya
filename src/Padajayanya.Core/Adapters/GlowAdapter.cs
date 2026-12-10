using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>glow: the top-level <c>style</c> key of <c>glow.yml</c>.</summary>
public sealed class GlowAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    private static readonly string[] BuiltInStyles =
        ["ascii", "auto", "dark", "dracula", "light", "notty", "pink", "tokyo-night"];

    public override string Id => "glow";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "glow";

    protected override string ConfigDirectory
    {
        get
        {
            var xdg = Path.Combine(Env.ConfigHome, "glow");
            var mac = Path.Combine(Env.Home, "Library", "Preferences", "glow");
            return Env.IsMacOS && !Directory.Exists(xdg) ? mac : xdg;
        }
    }

    private string ConfigPath => Path.Combine(ConfigDirectory, "glow.yml");

    public override ToolSettings ReadCurrent() =>
        new(ReadText(ConfigPath) is { } text ? YamlText.GetTopLevelScalar(text, "style") : null, null);

    public override IReadOnlyList<string> ListNativeThemes() => BuiltInStyles;

    /// <summary>A built-in style name, or a path to a JSON style file.</summary>
    public override bool AcceptsTheme(string theme) =>
        BuiltInStyles.Contains(theme) || File.Exists(Env.ExpandHome(theme));

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is not null)
        {
            plan.WriteFile(ConfigPath, YamlText.SetTopLevelScalar(ReadText(ConfigPath) ?? "", "style", desired.Theme), $"style {desired.Theme}");
        }

        return plan;
    }
}
