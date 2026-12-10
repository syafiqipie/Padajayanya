using System.Text.RegularExpressions;
using Padajayanya.Core.Editing;

namespace Padajayanya.Core.Adapters;

/// <summary>
/// Helix and editors that use the same config format (mitos). The theme is
/// the top-level <c>theme</c> key of <c>config.toml</c>; running instances
/// reload their configuration on SIGUSR1.
/// </summary>
public sealed class HelixLikeAdapter(
    ToolEnvironment env,
    string id,
    string executable,
    string configDirectoryName,
    string runtimeVariable,
    IReadOnlyList<string> systemRuntimeDirectories) : ToolAdapterBase(env)
{
    public static HelixLikeAdapter Helix(ToolEnvironment env) => new(
        env, "helix", "hx", "helix", "HELIX_RUNTIME",
        ["/usr/lib64/helix/runtime", "/usr/lib/helix/runtime", "/usr/share/helix/runtime"]);

    public static HelixLikeAdapter Mitos(ToolEnvironment env) => new(env, "mitos", "ms", "mitos", "MITOS_RUNTIME", []);

    public override string Id => id;
    public override ToolCapabilities Capabilities => ToolCapabilities.Theme;
    protected override string ExecutableName => executable;
    protected override string ConfigDirectory => Path.Combine(Env.ConfigHome, configDirectoryName);
    private string ConfigPath => Path.Combine(ConfigDirectory, "config.toml");

    public override ToolSettings ReadCurrent() =>
        new(ReadText(ConfigPath) is { } text ? TomlText.GetString(text, "theme") : null, null);

    public override IReadOnlyList<string> ListNativeThemes() =>
        RuntimeDirectories()
            .Select(d => Path.Combine(d, "themes"))
            .Append(Path.Combine(ConfigDirectory, "themes"))
            .SelectMany(d => FileStems(d, "*.toml"))
            .Append("default")
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

    public override ChangePlan Plan(ToolSettings desired)
    {
        var plan = new ChangePlan(Id);
        if (desired.Theme is not null)
        {
            plan.WriteFile(ConfigPath, TomlText.SetRootString(ReadText(ConfigPath) ?? "", "theme", desired.Theme), $"theme {desired.Theme}");
        }

        return plan;
    }

    public override string? Reload() => SignalProcesses("USR1", ExecutableName);

    /// <summary>
    /// Candidate runtime directories, in the order the editor searches them.
    /// Homebrew installs the executable as a wrapper script that sets the
    /// runtime variable, so the script is read for that value.
    /// </summary>
    internal IReadOnlyList<string> RuntimeDirectories()
    {
        var directories = new List<string>();
        if (Environment.GetEnvironmentVariable(runtimeVariable) is { Length: > 0 } fromEnvironment)
        {
            directories.Add(fromEnvironment);
        }

        directories.Add(Path.Combine(ConfigDirectory, "runtime"));

        if (Env.FindExecutable(executable) is { } found)
        {
            var real = File.ResolveLinkTarget(found, returnFinalTarget: true)?.FullName ?? found;
            if (WrapperRuntime(real) is { } wrapped)
            {
                directories.Add(wrapped);
            }

            var binDirectory = Path.GetDirectoryName(real)!;
            directories.Add(Path.Combine(binDirectory, "runtime"));
            directories.Add(Path.GetFullPath(Path.Combine(binDirectory, "..", "libexec", "runtime")));
        }

        directories.AddRange(systemRuntimeDirectories);
        return directories.Where(Directory.Exists).Distinct(StringComparer.Ordinal).ToList();
    }

    private string? WrapperRuntime(string path)
    {
        try
        {
            using var reader = new StreamReader(path);
            var buffer = new char[4096];
            var length = reader.Read(buffer, 0, buffer.Length);
            var head = new string(buffer, 0, length);
            if (!head.StartsWith("#!", StringComparison.Ordinal))
            {
                return null;
            }

            var variable = Regex.Escape(runtimeVariable);
            var match = Regex.Match(head, variable + @"=""?\$\{" + variable + @":-([^}]+)\}");
            return match.Success ? match.Groups[1].Value : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
