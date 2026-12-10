namespace Padajayanya.Core;

/// <summary>Files shipped inside the assembly under <c>BuiltIn/</c>.</summary>
public static class BuiltInResources
{
    private const string Root = "builtin/";

    /// <summary>Returns (file name, content) for each resource in a folder, such as "themes".</summary>
    public static IReadOnlyList<(string Name, string Content)> List(string folder)
    {
        var assembly = typeof(BuiltInResources).Assembly;
        var prefix = Root + folder + "/";
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n =>
            {
                using var stream = assembly.GetManifestResourceStream(n)!;
                using var reader = new StreamReader(stream);
                return (n[prefix.Length..], reader.ReadToEnd());
            })
            .ToList();
    }
}
