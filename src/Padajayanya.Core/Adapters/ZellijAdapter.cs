using System.Text.RegularExpressions;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// zellij: the top-level <c>theme "name"</c> line of <c>config.kdl</c>.
/// Not tested against a real zellij installation yet.
/// </summary>
public sealed partial class ZellijAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public override string Id => "zellij";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "zellij";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "zellij");
    private string ConfigPath => Path.Combine(ConfigDirectory, "config.kdl");

    public override ToolSettings ReadCurrent()
    {
        var match = ReadText(ConfigPath) is { } text ? ThemeLine().Match(text) : Match.Empty;
        return new ToolSettings(match.Success ? match.Groups["value"].Value : null, null);
    }

    public override IReadOnlyList<string> ListNativeThemes() => [];

    // Zellij has many built-in themes and no command that lists them.
    public override bool AcceptsTheme(string theme) => !theme.Contains('"');

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is null)
        {
            return plan;
        }

        var text = ReadText(ConfigPath) ?? "";
        var match = ThemeLine().Match(text);
        var updated = match.Success
            ? text[..match.Groups["value"].Index] + desired.Theme + text[(match.Groups["value"].Index + match.Groups["value"].Length)..]
            : text + (text.Length == 0 || text.EndsWith('\n') ? "" : "\n") + $"theme \"{desired.Theme}\"\n";
        plan.WriteFile(ConfigPath, updated, $"theme {desired.Theme}");
        return plan;
    }

    public override string? Reload() => "zellij reloads its configuration automatically";

    [GeneratedRegex(@"^theme[ \t]+""(?<value>[^""]*)""", RegexOptions.Multiline)]
    private static partial Regex ThemeLine();
}
