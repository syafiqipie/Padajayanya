namespace Padajayanya.Core.Adapters;

public abstract class ToolAdapterBase(ToolEnvironment env) : IToolAdapter
{
    protected ToolEnvironment Env { get; } = env;

    public abstract string Id { get; }
    public abstract ToolCapabilities Capabilities { get; }
    protected abstract string ExecutableName { get; }
    protected abstract string ConfigDirectory { get; }

    public virtual bool IsInstalled() => Env.FindExecutable(ExecutableName) is not null;
    public virtual bool IsInitialized() => true;
    public abstract ToolSettings ReadCurrent();
    public abstract IReadOnlyList<string> ListNativeThemes();
    public virtual bool AcceptsTheme(string theme) => ListNativeThemes().Contains(theme, StringComparer.Ordinal);
    public virtual ChangePlan PlanInit() => new(Id);
    public abstract ChangePlan Plan(ToolSettings desired);
    public virtual string? Reload() => null;

    protected static string? ReadText(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

    /// <summary>The path with all symbolic links resolved, or the path itself when it cannot be resolved.</summary>
    protected static string RealPath(string path)
    {
        try
        {
            return new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
        }
        catch (IOException)
        {
            return path;
        }
    }

    protected ChangePlan NotInitialized()
    {
        var plan = new ChangePlan(Id);
        plan.Errors.Add("not set up yet; run `pj init`");
        return plan;
    }

    /// <summary>
    /// Sends a signal to this user's processes with exactly this name.
    /// Use only for programs that are known to handle the signal: the
    /// default action of SIGUSR1 and SIGUSR2 is to end the process.
    /// </summary>
    protected string? SignalProcesses(string signal, string processName)
    {
        var result = Env.Processes.Run("pkill", [$"-{signal}", "-x", "-u", Env.UserName, processName]);
        return result.ExitCode switch
        {
            0 => $"sent SIG{signal} to running {processName} processes",
            1 => null, // no matching process
            _ => $"could not signal {processName}: {result.StdErr.Trim()}",
        };
    }

    /// <summary>File names without extension in a directory, sorted.</summary>
    protected static IEnumerable<string> FileStems(string directory, string pattern) =>
        Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, pattern).Select(Path.GetFileNameWithoutExtension).OfType<string>()
            : [];
}
