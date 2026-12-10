using Padajayanya.Core.Editing;
using Tomlyn;
using Tomlyn.Model;

namespace Padajayanya.Core;

/// <summary>A named mapping from tool id to that tool's native theme name.</summary>
/// <param name="Pair">The set of the other variant to use with this one, for <c>pj mode</c>.</param>
public sealed record ThemeSet(string Name, string? Variant, IReadOnlyDictionary<string, string> Tools, string Source, string? Pair = null);

public sealed class ThemeSetCatalog
{
    private readonly Dictionary<string, ThemeSet> sets;

    public ThemeSetCatalog(IEnumerable<ThemeSet> sets)
    {
        this.sets = new Dictionary<string, ThemeSet>(StringComparer.Ordinal);
        foreach (var set in sets)
        {
            this.sets[set.Name] = set; // later entries (user sets) replace earlier ones
        }
    }

    public IReadOnlyCollection<ThemeSet> All => sets.Values.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();

    public bool TryGet(string name, out ThemeSet set) => sets.TryGetValue(name, out set!);

    /// <summary>Loads built-in sets, then user sets from <c>~/.config/padajayanya/themes/</c>.</summary>
    public static ThemeSetCatalog Load(ToolEnvironment env)
    {
        var all = new List<ThemeSet>();
        foreach (var (name, content) in BuiltInResources.List("themes"))
        {
            all.Add(Parse(content, Path.GetFileNameWithoutExtension(name), "built-in"));
        }

        var userDirectory = Path.Combine(env.PjConfigDir, "themes");
        if (Directory.Exists(userDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(userDirectory, "*.toml").Order(StringComparer.Ordinal))
            {
                all.Add(Parse(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file), file));
            }
        }

        return new ThemeSetCatalog(all);
    }

    public static ThemeSet Parse(string text, string fallbackName, string source)
    {
        TomlTable model;
        try
        {
            model = TomlSerializer.Deserialize<TomlTable>(text)!;
        }
        catch (TomlException e)
        {
            throw new FormatException($"{source}: {e.Message}", e);
        }

        var tools = new Dictionary<string, string>(StringComparer.Ordinal);
        if (model.TryGetValue("tools", out var toolsValue) && toolsValue is TomlTable toolsTable)
        {
            foreach (var (tool, value) in toolsTable)
            {
                if (value is string theme)
                {
                    tools[tool] = theme;
                }
            }
        }

        return new ThemeSet(
            model.TryGetValue("name", out var name) && name is string s ? s : fallbackName,
            model.TryGetValue("variant", out var variant) ? variant as string : null,
            tools,
            source,
            model.TryGetValue("pair", out var pair) ? pair as string : null);
    }
}
