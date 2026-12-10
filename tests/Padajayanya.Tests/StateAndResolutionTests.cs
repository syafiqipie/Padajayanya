using Padajayanya.Core;
using Padajayanya.Core.Adapters;

namespace Padajayanya.Tests;

public class StateAndResolutionTests
{
    private static Workspace CreateWorkspace(TempHome home) =>
        new(home.Env, AdapterRegistry.Create(home.Env), new ThemeSetCatalog(
        [
            new ThemeSet("light", "light", new Dictionary<string, string> { ["helix"] = "h-light", ["glow"] = "light" }, "test"),
            new ThemeSet("dark", "dark", new Dictionary<string, string> { ["helix"] = "h-dark" }, "test"),
        ]), new StateStore(home.Env));

    [Fact]
    public void State_RoundTrips()
    {
        var state = new PjState { ThemeSet = "light", Font = "Iosevka" };
        state.Overrides["glow"] = new ThemeOverride(null, "dark");
        state.Overrides["tmux"] = new ThemeOverride("dark", null);
        state.FontOverrides["ghostty"] = "CaskaydiaCove Nerd Font";

        var parsed = StateStore.Parse(StateStore.Serialize(state));

        Assert.Equal("light", parsed.ThemeSet);
        Assert.Equal("Iosevka", parsed.Font);
        Assert.Equal(new ThemeOverride(null, "dark"), parsed.Overrides["glow"]);
        Assert.Equal(new ThemeOverride("dark", null), parsed.Overrides["tmux"]);
        Assert.Equal("CaskaydiaCove Nerd Font", parsed.FontOverrides["ghostty"]);
    }

    [Fact]
    public void ResolveTheme_UsesOverridesBeforeTheGlobalSet()
    {
        using var home = new TempHome();
        var ws = CreateWorkspace(home);
        var state = new PjState { ThemeSet = "light" };
        state.Overrides["glow"] = new ThemeOverride(null, "pink");
        state.Overrides["helix"] = new ThemeOverride("dark", null);

        Assert.Equal(new Resolved("pink", ValueSource.OverrideNative, "override"), ws.ResolveTheme(state, "glow"));
        Assert.Equal("h-dark", ws.ResolveTheme(state, "helix").Value);
        Assert.Null(ws.ResolveTheme(state, "tmux").Value);
        Assert.Equal("not covered by light", ws.ResolveTheme(state, "tmux").Explanation);
    }

    [Fact]
    public void ResolveFont_OnlyForTerminals_WithOverride()
    {
        using var home = new TempHome();
        var ws = CreateWorkspace(home);
        var state = new PjState { Font = "Iosevka" };
        state.FontOverrides["ghostty"] = "0xProto Nerd Font";

        Assert.Equal("Iosevka", ws.ResolveFont(state, ws.FindAdapter("alacritty")!)!.Value);
        Assert.Equal("0xProto Nerd Font", ws.ResolveFont(state, ws.FindAdapter("ghostty")!)!.Value);
        Assert.Null(ws.ResolveFont(state, ws.FindAdapter("helix")!));
    }

    [Fact]
    public void BuiltInThemeSets_Load()
    {
        using var home = new TempHome();
        var catalog = ThemeSetCatalog.Load(home.Env);
        Assert.True(catalog.TryGet("everforest-light", out var set));
        Assert.Equal("Everforest Light Med", set.Tools["ghostty"]);
    }

    [Fact]
    public void BuiltInThemeSets_AreConsistent()
    {
        using var home = new TempHome();
        var tmuxThemes = BuiltInResources.List("tmux").Select(r => Path.GetFileNameWithoutExtension(r.Name)).ToHashSet();
        var sets = ThemeSetCatalog.Load(home.Env).All;

        Assert.True(sets.Count >= 30);
        foreach (var set in sets)
        {
            Assert.Contains(set.Variant, new[] { "light", "dark" });
            Assert.Contains(set.Tools["tmux"], tmuxThemes);
            Assert.Equal(set.Variant + "-ansi", set.Tools["claude"]);
        }
    }

    [Fact]
    public void UserThemeSet_ReplacesBuiltInSetOfSameName()
    {
        using var home = new TempHome();
        home.WriteConfig("padajayanya/themes/everforest-light.toml", "name = \"everforest-light\"\n[tools]\nglow = \"dark\"\n");
        Assert.True(ThemeSetCatalog.Load(home.Env).TryGet("everforest-light", out var set));
        Assert.Equal("dark", set.Tools["glow"]);
        Assert.False(set.Tools.ContainsKey("ghostty"));
    }
}
