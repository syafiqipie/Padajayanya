namespace Padajayanya.Core.Adapters;

public static class AdapterRegistry
{
    /// <summary>All adapters, in display order.</summary>
    public static IReadOnlyList<IToolAdapter> Create(ToolEnvironment env) =>
    [
        new AlacrittyAdapter(env),
        new GhosttyAdapter(env),
        HelixLikeAdapter.Helix(env),
        HelixLikeAdapter.Mitos(env),
        new FishAdapter(env),
        new GlowAdapter(env),
        new LsdAdapter(env),
        new TmuxAdapter(env),
        new ZellijAdapter(env),
        new BtopAdapter(env),
        new MusikcubeAdapter(env),
        new ClaudeAdapter(env),
    ];
}
