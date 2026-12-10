namespace Padajayanya.Core;

public sealed class ApplyResult
{
    public List<string> Written { get; } = [];
    public List<string> CommandsRun { get; } = [];
    public List<string> Errors { get; } = [];
    public string? BackupDirectory { get; set; }
    public List<ChangePlan> AppliedPlans { get; } = [];
    public bool Success => Errors.Count == 0;
}

/// <summary>Applies change plans: checks every write first, backs up, then writes.</summary>
public sealed class PlanApplier(ToolEnvironment env)
{
    public ApplyResult Apply(IEnumerable<ChangePlan> plans)
    {
        var result = new ApplyResult();
        var runnable = plans.Where(p => !p.IsBlocked && p.HasChanges).ToList();

        foreach (var write in runnable.SelectMany(p => p.Actions).OfType<WriteFileAction>())
        {
            var safetyError = FileSafety.CheckWritable(write.Path);
            if (safetyError is not null)
            {
                result.Errors.Add(safetyError);
                continue;
            }

            var current = File.Exists(write.Path) ? File.ReadAllText(write.Path) : null;
            if (current != write.OldContent)
            {
                result.Errors.Add($"{write.Path} changed after the plan was made; run the command again");
            }
        }

        if (!result.Success)
        {
            return result;
        }

        var backupRoot = Path.Combine(env.PjStateDir, "backups", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var backedUp = new HashSet<string>(StringComparer.Ordinal);

        foreach (var plan in runnable)
        {
            var planFailed = false;
            foreach (var action in plan.Actions)
            {
                switch (action)
                {
                    case WriteFileAction write:
                        if (write.OldContent is not null && backedUp.Add(write.Path))
                        {
                            var backupPath = Path.Combine(backupRoot, RelativeBackupPath(write.Path));
                            Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                            File.WriteAllText(backupPath, write.OldContent);
                            result.BackupDirectory = backupRoot;
                        }

                        FileSafety.AtomicWrite(write.Path, write.NewContent);
                        result.Written.Add(write.Path);
                        break;

                    case RunCommandAction command:
                        var run = env.Processes.Run(command.FileName, command.Arguments);
                        if (!run.Ok)
                        {
                            result.Errors.Add($"{plan.ToolId}: {command.Description} failed: {run.StdErr.Trim()}");
                            planFailed = true;
                        }
                        else
                        {
                            result.CommandsRun.Add(command.Description);
                        }

                        break;
                }

                if (planFailed)
                {
                    break;
                }
            }

            if (!planFailed)
            {
                result.AppliedPlans.Add(plan);
            }
        }

        return result;
    }

    private string RelativeBackupPath(string path)
    {
        var full = Path.GetFullPath(path);
        var home = Path.GetFullPath(env.Home);
        return full.StartsWith(home + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? Path.GetRelativePath(home, full)
            : full.TrimStart(Path.DirectorySeparatorChar);
    }
}
