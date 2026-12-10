using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>lsd: <c>colors.yaml</c> is the owned file; <c>config.yaml</c> keeps <c>color.theme: custom</c>.</summary>
public sealed class LsdAdapter(ToolEnvironment env) : LibraryAdapterBase(env)
{
    public const string InitialThemeName = "initial";

    public override string Id => "lsd";
    protected override string ExecutableName => "lsd";
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, "lsd");
    protected override string LibraryExtension => ".yaml";
    protected override string OwnedPath => Path.Combine(ConfigDirectory, "colors.yaml");

    public override bool IsInitialized() => OwnedFile.IsOwned(OwnedPath);

    public override ChangePlan PlanInit()
    {
        var plan = new ChangePlan(Id);
        if (ReadText(OwnedPath) is { } existing)
        {
            // Keep the hand-made colors as a library theme, then mark the file as owned.
            var libraryFile = Path.Combine(LibraryDirectory, InitialThemeName + LibraryExtension);
            if (!File.Exists(libraryFile))
            {
                plan.WriteFile(libraryFile, existing, $"save the current colors.yaml as library theme '{InitialThemeName}'");
            }

            plan.WriteFile(OwnedPath, OwnedFile.Header(InitialThemeName) + existing, "mark colors.yaml as managed by pj");
        }
        else
        {
            plan.WriteFile(OwnedPath, OwnedFile.Header(null), "create an empty managed colors.yaml");
        }

        var config = ReadText(Path.Combine(ConfigDirectory, "config.yaml")) ?? "";
        if (!config.Contains("theme: custom", StringComparison.Ordinal))
        {
            plan.Notes.Add("set `color: theme: custom` in lsd's config.yaml, or lsd ignores colors.yaml");
        }

        return plan;
    }
}
