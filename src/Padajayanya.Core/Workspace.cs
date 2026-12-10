using Padajayanya.Core.Adapters;

namespace Padajayanya.Core;

/// <summary>Where a desired value comes from, for display.</summary>
public enum ValueSource
{
    None,
    GlobalSet,
    OverrideSet,
    OverrideNative,
    GlobalFont,
    OverrideFont,
}

public sealed record Resolved(string? Value, ValueSource Source, string Explanation);

public sealed record ToolStatus(
    IToolAdapter Adapter,
    bool Installed,
    bool Initialized,
    ToolSettings Current,
    Resolved Theme,
    Resolved? Font)
{
    public bool ThemeDrift => Theme.Value is not null && Theme.Value != Current.Theme;
    public bool FontDrift => Font?.Value is not null && Font.Value != Current.Font;
}

/// <summary>Entry point for front ends: resolves desired values, plans, applies and reloads.</summary>
public sealed class Workspace(ToolEnvironment env, IReadOnlyList<IToolAdapter> adapters, ThemeSetCatalog sets, StateStore store)
{
    public ToolEnvironment Environment { get; } = env;
    public IReadOnlyList<IToolAdapter> Adapters { get; } = adapters;
    public ThemeSetCatalog Sets { get; } = sets;
    public StateStore Store { get; } = store;

    public static Workspace Load(ToolEnvironment env) =>
        new(env, AdapterRegistry.Create(env), ThemeSetCatalog.Load(env), new StateStore(env));

    public IToolAdapter? FindAdapter(string id) =>
        Adapters.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));

    public Resolved ResolveTheme(PjState state, string toolId)
    {
        if (state.Overrides.TryGetValue(toolId, out var entry))
        {
            if (entry.Native is not null)
            {
                return new Resolved(entry.Native, ValueSource.OverrideNative, "override");
            }

            if (entry.Set is not null)
            {
                if (!Sets.TryGet(entry.Set, out var overrideSet))
                {
                    return new Resolved(null, ValueSource.OverrideSet, $"override: set '{entry.Set}' not found");
                }

                return overrideSet.Tools.TryGetValue(toolId, out var fromOverride)
                    ? new Resolved(fromOverride, ValueSource.OverrideSet, $"override: {entry.Set}")
                    : new Resolved(null, ValueSource.OverrideSet, $"override: {entry.Set} does not cover this tool");
            }
        }

        if (state.ThemeSet is null)
        {
            return new Resolved(null, ValueSource.None, "no theme set chosen");
        }

        if (!Sets.TryGet(state.ThemeSet, out var global))
        {
            return new Resolved(null, ValueSource.GlobalSet, $"set '{state.ThemeSet}' not found");
        }

        return global.Tools.TryGetValue(toolId, out var theme)
            ? new Resolved(theme, ValueSource.GlobalSet, $"global: {global.Name}")
            : new Resolved(null, ValueSource.GlobalSet, $"not covered by {global.Name}");
    }

    public Resolved? ResolveFont(PjState state, IToolAdapter adapter)
    {
        if (!adapter.Capabilities.HasFlag(ToolCapabilities.Font))
        {
            return null;
        }

        if (state.FontOverrides.TryGetValue(adapter.Id, out var family))
        {
            return new Resolved(family, ValueSource.OverrideFont, "override");
        }

        return state.Font is null
            ? new Resolved(null, ValueSource.None, "no font chosen")
            : new Resolved(state.Font, ValueSource.GlobalFont, "global");
    }

    public IReadOnlyList<ToolStatus> Status(PjState state) =>
        Adapters.Select(adapter =>
        {
            var installed = adapter.IsInstalled();
            return new ToolStatus(
                adapter,
                installed,
                installed && adapter.IsInitialized(),
                installed ? adapter.ReadCurrent() : new ToolSettings(null, null),
                ResolveTheme(state, adapter.Id),
                ResolveFont(state, adapter));
        }).ToList();

    /// <summary>Plans for every installed tool that has a desired value. Writes nothing.</summary>
    public IReadOnlyList<ChangePlan> PlanApply(PjState state)
    {
        var plans = new List<ChangePlan>();
        foreach (var adapter in Adapters.Where(a => a.IsInstalled()))
        {
            var desired = new ToolSettings(ResolveTheme(state, adapter.Id).Value, ResolveFont(state, adapter)?.Value);
            if (desired.Theme is null && desired.Font is null)
            {
                continue;
            }

            if (desired.Theme is not null && !adapter.AcceptsTheme(desired.Theme))
            {
                var rejected = new ChangePlan(adapter.Id);
                rejected.Errors.Add($"theme '{desired.Theme}' is not available; see `pj theme list --tool {adapter.Id}`");
                plans.Add(rejected);
                continue;
            }

            var plan = adapter.Plan(desired);
            if (plan.HasChanges || plan.IsBlocked || plan.Notes.Count > 0)
            {
                plans.Add(plan);
            }
        }

        return plans;
    }

    /// <summary>One-time setup plans for installed tools that are not set up yet.</summary>
    public IReadOnlyList<ChangePlan> PlanInit() =>
        Adapters
            .Where(a => a.IsInstalled() && !a.IsInitialized())
            .Select(a => a.PlanInit())
            .Where(p => p.HasChanges || p.IsBlocked || p.Notes.Count > 0)
            .ToList();

    /// <summary>
    /// A state that matches what is in effect now, so that applying it
    /// changes nothing: the font of the first terminal becomes the global
    /// font, and other terminals with a different font get an override.
    /// </summary>
    public PjState StateFromCurrent()
    {
        var state = new PjState();
        foreach (var adapter in Adapters.Where(a => a.IsInstalled() && a.Capabilities.HasFlag(ToolCapabilities.Font)))
        {
            var font = adapter.ReadCurrent().Font;
            if (font is null)
            {
                continue;
            }

            if (state.Font is null)
            {
                state.Font = font;
            }
            else if (state.Font != font)
            {
                state.FontOverrides[adapter.Id] = font;
            }
        }

        return state;
    }

    public ApplyResult Apply(IEnumerable<ChangePlan> plans) => new PlanApplier(Environment).Apply(plans);

    /// <summary>Asks each changed tool to reload; returns (tool, note) pairs.</summary>
    public IReadOnlyList<(string Tool, string Note)> Reload(IEnumerable<ChangePlan> appliedPlans) =>
        appliedPlans
            .Select(p => (p.ToolId, Note: FindAdapter(p.ToolId)?.Reload()))
            .Where(r => r.Note is not null)
            .Select(r => (r.ToolId, r.Note!))
            .ToList();
}
