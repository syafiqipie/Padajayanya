namespace Padajayanya.Core;

public interface IFontCatalog
{
    /// <summary>Installed font family names, sorted. Empty when they cannot be listed.</summary>
    IReadOnlyList<string> ListFamilies();
}

/// <summary>Lists fonts with fontconfig's <c>fc-list</c>.</summary>
public sealed class FcListFontCatalog(IProcessRunner processes) : IFontCatalog
{
    public IReadOnlyList<string> ListFamilies()
    {
        var result = processes.Run("fc-list", [":", "family"]);
        if (!result.Ok)
        {
            return [];
        }

        // A line can hold several names for one family, separated by commas;
        // the first is the primary name.
        return result.StdOut
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(',')[0].Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
