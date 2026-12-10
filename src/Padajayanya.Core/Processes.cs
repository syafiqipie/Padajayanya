using System.ComponentModel;
using System.Diagnostics;

namespace Padajayanya.Core;

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr)
{
    public bool Ok => ExitCode == 0;
}

public interface IProcessRunner
{
    /// <summary>Runs a program without a shell and captures its output.</summary>
    ProcessResult Run(string fileName, IReadOnlyList<string> arguments, TimeSpan? timeout = null);
}

public sealed class SystemProcessRunner : IProcessRunner
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    public ProcessResult Run(string fileName, IReadOnlyList<string> arguments, TimeSpan? timeout = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo)!;
            process.StandardInput.Close();
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(timeout ?? DefaultTimeout))
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return new ProcessResult(-1, "", $"{fileName} timed out");
            }

            return new ProcessResult(process.ExitCode, stdout.Result, stderr.Result);
        }
        catch (Win32Exception e)
        {
            return new ProcessResult(-1, "", $"{fileName}: {e.Message}");
        }
    }
}
