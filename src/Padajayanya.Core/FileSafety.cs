namespace Padajayanya.Core;

public static class FileSafety
{
    /// <summary>
    /// Returns an error message when writing to <paramref name="path"/> would
    /// write through a symbolic link (the file itself or its directory),
    /// otherwise null.
    /// </summary>
    public static string? CheckWritable(string path)
    {
        var file = new FileInfo(path);
        if (file.LinkTarget is not null)
        {
            return $"{path} is a symlink to {file.LinkTarget}; not writing through it";
        }

        for (var directory = file.Directory; directory is not null; directory = directory.Parent)
        {
            if (!directory.Exists)
            {
                continue;
            }

            if (directory.LinkTarget is not null)
            {
                return $"{directory.FullName} is a symlink to {directory.LinkTarget}; not writing through it";
            }

            // Only the nearest existing directory matters for where the file lands.
            break;
        }

        return null;
    }

    /// <summary>
    /// Writes to a temporary file in the same directory, then renames it over
    /// the target, so that a reader never sees a partly written file.
    /// </summary>
    public static void AtomicWrite(string path, string content)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".{Path.GetFileName(path)}.pj-tmp");
        File.WriteAllText(temporary, content);
        if (File.Exists(path) && !OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
        }

        File.Move(temporary, path, overwrite: true);
    }
}
