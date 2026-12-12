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
        var state = new PjState { ThemeSet = "light", LightSet = "light", DarkSet = "dark", Font = "Iosevka" };
        state.Overrides["glow"] = new ThemeOverride(null, "dark");
        state.Overrides["tmux"] = new ThemeOverride("dark", null);
        state.FontOverrides["ghostty"] = "CaskaydiaCove Nerd Font";

        var parsed = StateStore.Parse(StateStore.Serialize(state));

        Assert.Equal("light", parsed.ThemeSet);
        Assert.Equal("light", parsed.LightSet);
        Assert.Equal("dark", parsed.DarkSet);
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
        Assert.Equal("pj Everforest Light", set.Tools["ghostty"]);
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
            Assert.True(set.Tools.ContainsKey("btop"), set.Name);
            Assert.True(set.Tools.ContainsKey("musikcube"), set.Name);
            Assert.True(set.Tools.ContainsKey("fish"), set.Name);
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

    private static Workspace PairedWorkspace(TempHome home)
    {
        static ThemeSet Set(string name, string variant, string? pair) =>
            new(name, variant, new Dictionary<string, string> { ["helix"] = name }, "test", pair);

        return new(home.Env, AdapterRegistry.Create(home.Env), new ThemeSetCatalog(
        [
            Set("a-light", "light", "a-dark"),
            Set("a-dark", "dark", "a-light"),
            Set("b-dark", "dark", null),
            Set("c-light", "light", "missing"),
        ]), new StateStore(home.Env));
    }

    [Fact]
    public void ChooseSet_StoresTheSetAndItsPair()
    {
        using var home = new TempHome();
        var ws = PairedWorkspace(home);
        var state = new PjState();

        Assert.True(ws.Sets.TryGet("a-dark", out var aDark));
        ws.ChooseSet(state, aDark);
        Assert.Equal(("a-dark", "a-light", "a-dark"), (state.ThemeSet, state.LightSet, state.DarkSet));
        Assert.Equal("dark", ws.CurrentMode(state));

        // A set without a pair, or with a missing pair, keeps the other slot.
        Assert.True(ws.Sets.TryGet("b-dark", out var bDark));
        ws.ChooseSet(state, bDark);
        Assert.Equal(("b-dark", "a-light", "b-dark"), (state.ThemeSet, state.LightSet, state.DarkSet));

        Assert.True(ws.Sets.TryGet("c-light", out var cLight));
        ws.ChooseSet(state, cLight);
        Assert.Equal(("c-light", "c-light", "b-dark"), (state.ThemeSet, state.LightSet, state.DarkSet));
    }

    [Fact]
    public void SwitchMode_UsesTheStoredSets()
    {
        using var home = new TempHome();
        var ws = PairedWorkspace(home);
        var state = new PjState { ThemeSet = "a-light", LightSet = "a-light", DarkSet = "b-dark" };

        Assert.Null(ws.SwitchMode(state, "toggle"));
        Assert.Equal("b-dark", state.ThemeSet);
        Assert.Null(ws.SwitchMode(state, "toggle"));
        Assert.Equal("a-light", state.ThemeSet);
        Assert.Null(ws.SwitchMode(state, "light"));
        Assert.Equal("a-light", state.ThemeSet);
    }

    [Fact]
    public void SwitchMode_EmptySlot_UsesThePairOfTheCurrentSet()
    {
        using var home = new TempHome();
        var ws = PairedWorkspace(home);
        var state = new PjState { ThemeSet = "a-dark" };

        Assert.Null(ws.SwitchMode(state, "toggle"));
        Assert.Equal(("a-light", "a-light", "a-dark"), (state.ThemeSet, state.LightSet, state.DarkSet));
    }

    [Fact]
    public void SwitchMode_ReportsMissingSets()
    {
        using var home = new TempHome();
        var ws = PairedWorkspace(home);

        Assert.Contains("no dark theme set", ws.SwitchMode(new PjState { ThemeSet = "c-light", LightSet = "c-light" }, "toggle"));
        Assert.Contains("no longer exists", ws.SwitchMode(new PjState { DarkSet = "gone" }, "dark"));
        Assert.Contains("no light or dark variant", ws.SwitchMode(new PjState(), "toggle"));
    }

    [Fact]
    public void BuiltInPairs_PointToSetsOfTheOtherVariant()
    {
        using var home = new TempHome();
        var catalog = ThemeSetCatalog.Load(home.Env);
        foreach (var set in catalog.All.Where(s => s.Pair is not null))
        {
            Assert.True(catalog.TryGet(set.Pair!, out var pair), $"{set.Name}: pair {set.Pair} not found");
            Assert.NotEqual(set.Variant, pair.Variant);
        }
    }
}
