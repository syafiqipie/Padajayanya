using Padajayanya.Core;

namespace Padajayanya.Tests;

/// <summary>Records process calls and returns preset results.</summary>
internal sealed class FakeProcessRunner : IProcessRunner
{
    public List<(string File, IReadOnlyList<string> Args)> Calls { get; } = [];
    public Func<string, IReadOnlyList<string>, ProcessResult> Handler { get; set; } =
        (_, _) => new ProcessResult(0, "", "");

    public ProcessResult Run(string fileName, IReadOnlyList<string> arguments, TimeSpan? timeout = null)
    {
        Calls.Add((fileName, arguments));
        return Handler(fileName, arguments);
    }
}

/// <summary>A temporary home directory with its own ToolEnvironment.</summary>
internal sealed class TempHome : IDisposable
{
    public TempHome(params string[] installedExecutables)
    {
        Root = Directory.CreateTempSubdirectory("pj-test-").FullName;
        var installed = installedExecutables.ToHashSet();
        Env = new ToolEnvironment
        {
            Home = Root,
            ConfigHome = Path.Combine(Root, ".config"),
            StateHome = Path.Combine(Root, ".local", "state"),
            UserName = "tester",
            IsMacOS = false,
            Processes = Processes,
            FindExecutable = name => installed.Contains(name) ? "/fake/bin/" + name : null,
        };
    }

    public string Root { get; }
    public FakeProcessRunner Processes { get; } = new();
    public ToolEnvironment Env { get; }

    /// <summary>Writes a file under ~/.config and returns its full path.</summary>
    public string WriteConfig(string relativePath, string content)
    {
        var path = Path.Combine(Env.ConfigHome, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public string ReadConfig(string relativePath) => File.ReadAllText(Path.Combine(Env.ConfigHome, relativePath));

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
