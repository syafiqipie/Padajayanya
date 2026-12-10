using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>tmux: the last line of tmux.conf sources the owned file <c>padajayanya.conf</c>.</summary>
public sealed class TmuxAdapter(ToolEnvironment env) : LibraryAdapterBase(env)
{
    public override string Id => "tmux";
    protected override string ExecutableName => "tmux";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "tmux");
    protected override string LibraryExtension => ".conf";
    protected override string OwnedPath => Path.Combine(ConfigDirectory, "padajayanya.conf");

    private string MainPath
    {
        get
        {
            var xdg = Path.Combine(ConfigDirectory, "tmux.conf");
            var classic = Path.Combine(Env.Home, ".tmux.conf");
            return !File.Exists(xdg) && File.Exists(classic) ? classic : xdg;
        }
    }

    private string SourceLine => $"source-file \"{Env.ContractHome(OwnedPath)}\"";

    public override bool IsInitialized() =>
        OwnedFile.IsOwned(OwnedPath)
        && ReadText(MainPath) is { } main
        && main.Split('\n').Any(l => !l.TrimStart().StartsWith('#') && l.Contains("source-file") && l.Contains("padajayanya.conf"));

    public override ChangePlan PlanInit()
    {
        var plan = new ChangePlan(Id);
        if (!OwnedFile.IsOwned(OwnedPath))
        {
            // Empty at first, so tmux looks the same until a theme is applied.
            plan.WriteFile(OwnedPath, OwnedFile.Header(null), "create an empty padajayanya.conf");
        }

        var main = ReadText(MainPath) ?? "";
        if (!main.Contains("padajayanya.conf", StringComparison.Ordinal))
        {
            var separator = main.Length == 0 || main.EndsWith('\n') ? "" : "\n";
            plan.WriteFile(MainPath, main + separator + "\n# Theme managed by pj (Padajayanya)\n" + SourceLine + "\n", "source padajayanya.conf last");
        }

        return plan;
    }

    public override string? Reload()
    {
        var tmux = Env.FindExecutable(ExecutableName);
        if (tmux is null)
        {
            return null;
        }

        return Env.Processes.Run(tmux, ["source-file", OwnedPath]).Ok
            ? "reloaded the running tmux server"
            : null; // no server running
    }
}
