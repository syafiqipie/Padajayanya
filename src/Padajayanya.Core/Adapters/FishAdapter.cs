using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// fish: the theme name is stored in the universal variable
/// <c>padajayanya_fish_theme</c>. The owned file in <c>conf.d</c> applies it
/// at shell start and whenever the variable changes, in every running shell.
/// Themes shipped with pj (<c>BuiltIn/fish/</c>) are written to
/// <c>~/.config/fish/themes/</c>, where <c>fish_config</c> finds them, when a
/// plan uses them.
/// </summary>
public sealed class FishAdapter(ToolEnvironment env) : ToolAdapterBase(env)
{
    public const string Variable = "padajayanya_fish_theme";
    private IReadOnlyList<string>? themes;

    private static readonly Lazy<IReadOnlyDictionary<string, string>> BuiltInThemes = new(() =>
        BuiltInResources.List("fish").ToDictionary(r => Path.GetFileNameWithoutExtension(r.Name), r => r.Content, StringComparer.Ordinal));

    public override string Id => "fish";
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => "fish";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "fish");
    private string OwnedPath => Path.Combine(ConfigDirectory, "conf.d", "padajayanya.fish");
    private string ThemesDirectory => Path.Combine(ConfigDirectory, "themes");

    // conf.d files load in alphabetical order, so this file runs after
    // fish_frozen_theme.fish and its colors take effect.
    internal static readonly string OwnedContent =
        OwnedFile.Header(null) +
        $$"""
        # The theme is set by pj through the universal variable {{Variable}}.
        status is-interactive; or return

        function __padajayanya_apply_theme --on-variable {{Variable}}
            set -q {{Variable}}[1]; or return
            fish_config theme choose ${{Variable}}
        end

        __padajayanya_apply_theme

        """;

    public override bool IsInitialized() => OwnedFile.IsOwned(OwnedPath);

    public override ToolSettings ReadCurrent()
    {
        var result = RunFish($"echo ${Variable}");
        var value = result?.StdOut.Trim();
        return new ToolSettings(string.IsNullOrEmpty(value) ? null : value, null);
    }

    public override IReadOnlyList<string> ListNativeThemes()
    {
        if (themes is not null)
        {
            return themes;
        }

        var result = RunFish("fish_config theme list");
        var listed = result is { Ok: true }
            ? result.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
        themes = listed.Concat(BuiltInThemes.Value.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        return themes;
    }

    public override ChangePlan PlanInit()
    {
        var plan = new ChangePlan(Id);
        plan.WriteFile(OwnedPath, OwnedContent, "create conf.d/padajayanya.fish");
        return plan;
    }

    public override ChangePlan Plan(ToolSettings desired)
    {
        if (!IsInitialized())
        {
            return NotInitialized();
        }

        var plan = new ChangePlan(Id);

        // Written before the variable changes, so running shells find the file.
        if (desired.Theme is not null && BuiltInThemes.Value.TryGetValue(desired.Theme, out var content))
        {
            plan.WriteFile(
                Path.Combine(ThemesDirectory, desired.Theme + ".theme"),
                OwnedFile.Header(desired.Theme) + content,
                $"install the pj theme '{desired.Theme}'");
        }

        if (desired.Theme is not null && desired.Theme != ReadCurrent().Theme)
        {
            // The theme is passed as $argv[1], not inserted into the script text.
            plan.RunCommand(
                Env.FindExecutable(ExecutableName) ?? ExecutableName,
                ["-c", $"set -U {Variable} $argv[1]", desired.Theme],
                $"set universal variable {Variable} to {desired.Theme}");
        }

        return plan;
    }

    public override string? Reload() => "running fish shells apply the theme immediately";

    private ProcessResult? RunFish(string command) =>
        Env.FindExecutable(ExecutableName) is { } fish ? Env.Processes.Run(fish, ["-c", command]) : null;
}
