using Padajayanya.Core;

namespace Padajayanya.Tests;

public class PlanApplierTests
{
    [Fact]
    public void Apply_BacksUpAndWrites()
    {
        using var home = new TempHome();
        var path = home.WriteConfig("glow/glow.yml", "style: light\n");
        var plan = new ChangePlan("glow");
        plan.WriteFile(path, "style: dark\n", "test");

        var result = new PlanApplier(home.Env).Apply([plan]);

        Assert.True(result.Success);
        Assert.Equal("style: dark\n", File.ReadAllText(path));
        var backup = Path.Combine(result.BackupDirectory!, ".config", "glow", "glow.yml");
        Assert.Equal("style: light\n", File.ReadAllText(backup));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.pj-tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Plan_RefusesSymlinks()
    {
        using var home = new TempHome();
        var target = home.WriteConfig("elsewhere/config.toml", "theme = \"a\"\n");
        var link = Path.Combine(home.Env.ConfigHome, "helix", "config.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        File.CreateSymbolicLink(link, target);

        var plan = new ChangePlan("helix");
        plan.WriteFile(link, "theme = \"b\"\n", "test");

        Assert.True(plan.IsBlocked);
        Assert.Contains("symlink", plan.Errors[0]);
        Assert.Equal("theme = \"a\"\n", File.ReadAllText(target));
    }

    [Fact]
    public void Apply_RefusesFilesChangedAfterPlanning()
    {
        using var home = new TempHome();
        var path = home.WriteConfig("glow/glow.yml", "style: light\n");
        var plan = new ChangePlan("glow");
        plan.WriteFile(path, "style: dark\n", "test");
        File.WriteAllText(path, "style: pink\n");

        var result = new PlanApplier(home.Env).Apply([plan]);

        Assert.False(result.Success);
        Assert.Equal("style: pink\n", File.ReadAllText(path));
    }

    [Fact]
    public void WriteFile_SkipsUnchangedContent()
    {
        using var home = new TempHome();
        var path = home.WriteConfig("glow/glow.yml", "style: light\n");
        var plan = new ChangePlan("glow");
        plan.WriteFile(path, "style: light\n", "test");
        Assert.False(plan.HasChanges);
    }
}
