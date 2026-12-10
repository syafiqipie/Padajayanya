using System.Text;
using Padajayanya.Core.Editing;
using Tomlyn;
using Tomlyn.Model;

namespace Padajayanya.Core;

/// <summary>An override for one tool: either another theme set or a native theme.</summary>
public sealed record ThemeOverride(string? Set, string? Native);

/// <summary>What the user chose. Stored in <c>~/.config/padajayanya/state.toml</c>.</summary>
public sealed class PjState
{
    public string? ThemeSet { get; set; }

    /// <summary>The set that <c>pj mode light</c> switches to.</summary>
    public string? LightSet { get; set; }

    /// <summary>The set that <c>pj mode dark</c> switches to.</summary>
    public string? DarkSet { get; set; }

    public string? Font { get; set; }
    public SortedDictionary<string, ThemeOverride> Overrides { get; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, string> FontOverrides { get; } = new(StringComparer.Ordinal);

    public PjState Clone()
    {
        var copy = new PjState { ThemeSet = ThemeSet, LightSet = LightSet, DarkSet = DarkSet, Font = Font };
        foreach (var (key, value) in Overrides) copy.Overrides[key] = value;
        foreach (var (key, value) in FontOverrides) copy.FontOverrides[key] = value;
        return copy;
    }
}

public sealed class StateStore(ToolEnvironment env)
{
    public string FilePath => Path.Combine(env.PjConfigDir, "state.toml");

    public bool Exists => File.Exists(FilePath);

    public PjState Load() => Exists ? Parse(File.ReadAllText(FilePath)) : new PjState();

    public void Save(PjState state) => FileSafety.AtomicWrite(FilePath, Serialize(state));

    public static PjState Parse(string text)
    {
        var model = TomlSerializer.Deserialize<TomlTable>(text)!;
        var state = new PjState
        {
            ThemeSet = model.TryGetValue("theme_set", out var set) ? set as string : null,
            LightSet = model.TryGetValue("light_set", out var light) ? light as string : null,
            DarkSet = model.TryGetValue("dark_set", out var dark) ? dark as string : null,
            Font = model.TryGetValue("font", out var font) ? font as string : null,
        };

        if (model.TryGetValue("overrides", out var overrides) && overrides is TomlTable overrideTable)
        {
            foreach (var (tool, value) in overrideTable)
            {
                if (value is TomlTable entry)
                {
                    state.Overrides[tool] = new ThemeOverride(
                        entry.TryGetValue("set", out var s) ? s as string : null,
                        entry.TryGetValue("native", out var n) ? n as string : null);
                }
            }
        }

        if (model.TryGetValue("font_overrides", out var fontOverrides) && fontOverrides is TomlTable fontTable)
        {
            foreach (var (tool, value) in fontTable)
            {
                if (value is string family)
                {
                    state.FontOverrides[tool] = family;
                }
            }
        }

        return state;
    }

    public static string Serialize(PjState state)
    {
        var text = new StringBuilder();
        text.AppendLine("# Padajayanya state. Written by pj; use pj commands to change it.");
        if (state.ThemeSet is not null) text.AppendLine($"theme_set = {TomlText.Quote(state.ThemeSet)}");
        if (state.LightSet is not null) text.AppendLine($"light_set = {TomlText.Quote(state.LightSet)}");
        if (state.DarkSet is not null) text.AppendLine($"dark_set = {TomlText.Quote(state.DarkSet)}");
        if (state.Font is not null) text.AppendLine($"font = {TomlText.Quote(state.Font)}");

        foreach (var (tool, entry) in state.Overrides)
        {
            text.AppendLine().AppendLine($"[overrides.{tool}]");
            if (entry.Set is not null) text.AppendLine($"set = {TomlText.Quote(entry.Set)}");
            if (entry.Native is not null) text.AppendLine($"native = {TomlText.Quote(entry.Native)}");
        }

        if (state.FontOverrides.Count > 0)
        {
            text.AppendLine().AppendLine("[font_overrides]");
            foreach (var (tool, family) in state.FontOverrides)
            {
                text.AppendLine($"{tool} = {TomlText.Quote(family)}");
            }
        }

        return text.ToString();
    }
}
