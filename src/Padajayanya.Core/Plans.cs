namespace Padajayanya.Core;

/// <summary>One step of a change plan.</summary>
public abstract record PlanAction(string Description);

/// <summary>
/// Replace a file's content. <see cref="OldContent"/> is the content read
/// when the plan was made (null when the file did not exist); the applier
/// refuses to write if the file changed after that.
/// </summary>
public sealed record WriteFileAction(string Path, string? OldContent, string NewContent, string Description)
    : PlanAction(Description);

/// <summary>Run a program, for changes that are not file writes.</summary>
public sealed record RunCommandAction(string FileName, IReadOnlyList<string> Arguments, string Description)
    : PlanAction(Description);

/// <summary>The ordered changes for one tool. Making a plan writes nothing.</summary>
public sealed class ChangePlan(string toolId)
{
    public string ToolId { get; } = toolId;
    public List<PlanAction> Actions { get; } = [];

    /// <summary>Problems that stop this tool's changes from being applied.</summary>
    public List<string> Errors { get; } = [];

    /// <summary>Information for the user that does not block the plan.</summary>
    public List<string> Notes { get; } = [];

    public bool HasChanges => Actions.Count > 0;
    public bool IsBlocked => Errors.Count > 0;

    /// <summary>Adds a file write, unless the file already has this content.</summary>
    public void WriteFile(string path, string newContent, string description)
    {
        var safetyError = FileSafety.CheckWritable(path);
        if (safetyError is not null)
        {
            Errors.Add(safetyError);
            return;
        }

        var oldContent = File.Exists(path) ? File.ReadAllText(path) : null;
        if (oldContent == newContent)
        {
            return;
        }

        Actions.Add(new WriteFileAction(path, oldContent, newContent, description));
    }

    public void RunCommand(string fileName, IReadOnlyList<string> arguments, string description) =>
        Actions.Add(new RunCommandAction(fileName, arguments, description));
}
