using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// A tool with no theme system of its own. Themes are named files in a
/// library: <c>~/.config/padajayanya/library/&lt;tool&gt;/</c>, then files
/// built into Padajayanya. Applying a theme copies the file into the owned file.
/// </summary>
public abstract class LibraryAdapterBase(ToolEnvironment env) : ToolAdapterBase(env)
{
    protected abstract string LibraryExtension { get; }
    protected abstract string OwnedPath { get; }
    protected string LibraryDirectory => Path.Combine(Env.PjConfigDir, "library", Id);

    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;

    public override ToolSettings ReadCurrent() => new(OwnedFile.ReadTheme(OwnedPath), null);

    public override IReadOnlyList<string> ListNativeThemes() =>
        FileStems(LibraryDirectory, "*" + LibraryExtension)
            .Concat(BuiltInResources.List(Id).Select(r => Path.GetFileNameWithoutExtension(r.Name)))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    public override ChangePlan Plan(ToolSettings desired)
    {
        if (!IsInitialized())
        {
            return NotInitialized();
        }

        var plan = new ChangePlan(Id);
        if (desired.Theme is not null && LibraryContent(desired.Theme) is { } content)
        {
            plan.WriteFile(OwnedPath, OwnedFile.Header(desired.Theme) + content, $"theme {desired.Theme}");
        }

        return plan;
    }

    protected string? LibraryContent(string theme)
    {
        var userFile = Path.Combine(LibraryDirectory, theme + LibraryExtension);
        if (File.Exists(userFile))
        {
            return File.ReadAllText(userFile);
        }

        return BuiltInResources.List(Id)
            .Where(r => r.Name == theme + LibraryExtension)
            .Select(r => r.Content)
            .FirstOrDefault();
    }
}
