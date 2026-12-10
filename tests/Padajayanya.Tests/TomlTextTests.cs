using Padajayanya.Core.Editing;

namespace Padajayanya.Tests;

public class TomlTextTests
{
    [Fact]
    public void SetRootString_ReplacesOnlyTheValue()
    {
        var text = "# my editor ❯\neditor.cursorline = true\ntheme = \"old\" # keep this comment\n\n[keys.normal]\nx = \"y\"\n";
        var result = TomlText.SetRootString(text, "theme", "everforest_light");
        Assert.Equal(text.Replace("\"old\"", "\"everforest_light\""), result);
    }

    [Fact]
    public void SetRootString_InsertsAfterLastRootKey_WhenMissing()
    {
        var text = "# theme = \"monokai\"\neditor.cursorline = true\n\n[keys.normal]\nx = \"y\"\n";
        var result = TomlText.SetRootString(text, "theme", "nord");
        Assert.Equal("# theme = \"monokai\"\neditor.cursorline = true\ntheme = \"nord\"\n\n[keys.normal]\nx = \"y\"\n", result);
        Assert.Equal("nord", TomlText.GetString(result, "theme"));
    }

    [Fact]
    public void SetRootString_InsertsAtTop_WhenOnlyTablesExist()
    {
        var result = TomlText.SetRootString("[editor]\nline-number = \"relative\"\n", "theme", "nord");
        Assert.StartsWith("theme = \"nord\"\n", result);
        Assert.Equal("nord", TomlText.GetString(result, "theme"));
        Assert.Equal("relative", TomlText.GetString(result, "editor", "line-number"));
    }

    [Fact]
    public void SetRootString_EscapesQuotes()
    {
        var result = TomlText.SetRootString("", "theme", "a\"b");
        Assert.Equal("a\"b", TomlText.GetString(result, "theme"));
    }

    [Fact]
    public void SetStringArray_ReplacesExistingArray_AndKeepsComments()
    {
        var text = "[general]\n# import = [\"x.toml\"]\nimport = [\"themes/a.toml\"]\n[window]\n";
        var result = TomlText.SetStringArray(text, "general", "import", ["p.toml", "q.toml"]);
        Assert.Equal("[general]\n# import = [\"x.toml\"]\nimport = [\"p.toml\", \"q.toml\"]\n[window]\n", result);
    }

    [Fact]
    public void SetStringArray_CreatesTableBeforeOtherTables()
    {
        var text = "working_directory = \"/tmp\"\n\n[window]\nopacity = 1.0\n";
        var result = TomlText.SetStringArray(text, "general", "import", ["p.toml"]);
        Assert.Equal(["p.toml"], TomlText.GetStringArray(result, "general", "import"));
        Assert.Equal("/tmp", TomlText.GetString(result, "working_directory"));
    }

    [Fact]
    public void CommentOutTable_CommentsHeaderAndItems_Only()
    {
        var text = "[font]\nnormal = {family = \"Iosevka\"}\n# old = 1\n\n[[keyboard.bindings]]\nkey = \"Return\"\n";
        var result = TomlText.CommentOutTable(text, "font");
        Assert.Equal("# [font]\n# normal = {family = \"Iosevka\"}\n# old = 1\n\n[[keyboard.bindings]]\nkey = \"Return\"\n", result);
        Assert.False(TomlText.HasTable(result, "font"));
    }

    [Fact]
    public void GetString_ReadsInlineTables()
    {
        Assert.Equal("Iosevka", TomlText.GetString("[font]\nnormal = {family = \"Iosevka\", style = \"Regular\"}\n", "font", "normal", "family"));
    }
}
