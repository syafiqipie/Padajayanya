namespace Padajayanya.Core.Adapters;

[Flags]
public enum ToolCapabilities
{
    None = 0,
    Theme = 1,
    Font = 2,
}

/// <summary>Theme and font of a tool. Null means "unknown" when read, "leave unchanged" when desired.</summary>
public sealed record ToolSettings(string? Theme, string? Font);

/// <summary>Reads, plans changes to, and reloads the appearance settings of one tool.</summary>
public interface IToolAdapter
{
    string Id { get; }
    ToolCapabilities Capabilities { get; }
    bool IsInstalled();

    /// <summary>True when the owned files and include lines are in place (see <c>pj init</c>).</summary>
    bool IsInitialized();

    /// <summary>The values currently in effect, read from the real files.</summary>
    ToolSettings ReadCurrent();

    IReadOnlyList<string> ListNativeThemes();

    /// <summary>True when the tool can use this native theme name.</summary>
    bool AcceptsTheme(string theme);

    /// <summary>One-time setup. Must not change what the tool looks like.</summary>
    ChangePlan PlanInit();

    /// <summary>Changes needed to reach <paramref name="desired"/>. Writes nothing.</summary>
    ChangePlan Plan(ToolSettings desired);

    /// <summary>Makes running instances pick up the change. Returns a note for the user, or null.</summary>
    string? Reload();
}
