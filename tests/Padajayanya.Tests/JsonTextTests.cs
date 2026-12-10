using System.Text.Json;
using Padajayanya.Core.Editing;

namespace Padajayanya.Tests;

public class JsonTextTests
{
    private const string Settings = "{\n  \"model\": \"opus\",\n  \"env\": {\n    \"theme\": \"nested\"\n  },\n  \"theme\": \"auto\"\n}\n";

    [Fact]
    public void GetRootString_IgnoresNestedKeys()
    {
        Assert.Equal("auto", JsonText.GetRootString(Settings, "theme"));
        Assert.Null(JsonText.GetRootString(Settings, "missing"));
        Assert.Null(JsonText.GetRootString(Settings, "env"));
    }

    [Fact]
    public void SetRootString_ReplacesOnlyTheValue()
    {
        var result = JsonText.SetRootString(Settings, "theme", "custom:padajayanya");
        Assert.Equal(Settings.Replace("\"theme\": \"auto\"", "\"theme\": \"custom:padajayanya\""), result);
    }

    [Fact]
    public void SetRootString_KeepsNonAsciiTextBeforeTheValue()
    {
        var text = "{\n  \"note\": \"Padajayanya – ñ\",\n  \"theme\": \"dark\"\n}\n";
        Assert.Equal(text.Replace("\"dark\"", "\"light\""), JsonText.SetRootString(text, "theme", "light"));
    }

    [Theory]
    [InlineData("{\n  \"model\": \"opus\"\n}\n", "{\n  \"model\": \"opus\",\n  \"theme\": \"x\"\n}\n")]
    [InlineData("{\n    \"a\": {\"b\": 1}\n}", "{\n    \"a\": {\"b\": 1},\n    \"theme\": \"x\"\n}")]
    [InlineData("{}\n", "{\n  \"theme\": \"x\"\n}\n")]
    [InlineData("", "{\n  \"theme\": \"x\"\n}\n")]
    public void SetRootString_AddsMissingKeyAsLastProperty(string input, string expected)
    {
        var result = JsonText.SetRootString(input, "theme", "x");
        Assert.Equal(expected, result);
        Assert.Equal("x", JsonText.GetRootString(result, "theme"));
    }

    [Fact]
    public void SetRootString_RejectsNonStringValueAndInvalidJson()
    {
        Assert.ThrowsAny<JsonException>(() => JsonText.SetRootString("{\"theme\": 1}", "theme", "x"));
        Assert.ThrowsAny<JsonException>(() => JsonText.SetRootString("{\"theme\": ", "theme", "x"));
        Assert.ThrowsAny<JsonException>(() => JsonText.GetRootString("[1]", "theme"));
    }
}
