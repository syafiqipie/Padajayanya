using Padajayanya.Core.Editing;

namespace Padajayanya.Tests;

public class YamlTextTests
{
    private const string Glow = "# style name or JSON path (default \"auto\")\nstyle: \"light\"\n# mouse support\nmouse: true\n";

    [Fact]
    public void GetTopLevelScalar_ReadsQuotedValue() =>
        Assert.Equal("light", YamlText.GetTopLevelScalar(Glow, "style"));

    [Fact]
    public void SetTopLevelScalar_ChangesOnlyTheValue() =>
        Assert.Equal(Glow.Replace("style: \"light\"", "style: \"dark\""), YamlText.SetTopLevelScalar(Glow, "style", "dark"));

    [Fact]
    public void SetTopLevelScalar_KeepsTrailingComment()
    {
        var result = YamlText.SetTopLevelScalar("style: light   # chosen by me\n", "style", "dark");
        Assert.Equal("style: \"dark\"   # chosen by me\n", result);
    }

    [Fact]
    public void SetTopLevelScalar_IgnoresIndentedKeys_AndAppendsWhenMissing()
    {
        var text = "pager:\n  style: x\n";
        var result = YamlText.SetTopLevelScalar(text, "style", "dark");
        Assert.Equal("pager:\n  style: x\nstyle: \"dark\"\n", result);
    }
}
