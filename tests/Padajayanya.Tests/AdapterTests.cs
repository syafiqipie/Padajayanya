using System.Text.Json;
using Padajayanya.Core;
using Padajayanya.Core.Adapters;
using Padajayanya.Core.Editing;

namespace Padajayanya.Tests;

public class AdapterTests
{
    private static void ApplyOrFail(TempHome home, ChangePlan plan)
    {
        Assert.False(plan.IsBlocked, string.Join("; ", plan.Errors));
        var result = new PlanApplier(home.Env).Apply([plan]);
        Assert.True(result.Success, string.Join("; ", result.Errors));
    }

    private static TempHome AlacrittyHome()
    {
        var home = new TempHome("alacritty");
        home.WriteConfig("alacritty/alacritty-theme/themes/light_one.toml", "[colors.primary]\nbackground = '#ffffff'\n");
        home.WriteConfig("alacritty/alacritty-theme/themes/dark_one.toml", "[colors.primary]\nbackground = '#000000'\n");
        home.WriteConfig("alacritty/alacritty.toml",
            "[general]\n# import = [\"alacritty-theme/themes/dark_one.toml\"]\nimport = [\"alacritty-theme/themes/light_one.toml\"]\n" +
            "[font]\nnormal = {family = \"Iosevka\", style = \"Regular\"}\n\n[[keyboard.bindings]]\nkey = \"Return\"\n");
        return home;
    }

    [Fact]
    public void Alacritty_Init_KeepsTheCurrentLook()
    {
        using var home = AlacrittyHome();
        var adapter = new AlacrittyAdapter(home.Env);
        var before = adapter.ReadCurrent();
        Assert.Equal(new ToolSettings("light_one", "Iosevka"), before);

        ApplyOrFail(home, adapter.PlanInit());

        Assert.True(adapter.IsInitialized());
        Assert.Equal(before, adapter.ReadCurrent());
        var main = home.ReadConfig("alacritty/alacritty.toml");
        Assert.Contains("import = [\"padajayanya-theme.toml\", \"padajayanya-font.toml\"]", main);
        Assert.Contains("# [font]", main);
        Assert.Contains("[[keyboard.bindings]]", main);
        Assert.Contains("background = '#ffffff'", home.ReadConfig("alacritty/padajayanya-theme.toml"));
    }

    [Fact]
    public void Alacritty_Plan_ChangesOnlyOwnedFiles()
    {
        using var home = AlacrittyHome();
        var adapter = new AlacrittyAdapter(home.Env);
        ApplyOrFail(home, adapter.PlanInit());
        var main = home.ReadConfig("alacritty/alacritty.toml");

        ApplyOrFail(home, adapter.Plan(new ToolSettings("dark_one", "0xProto Nerd Font")));

        Assert.Equal(main, home.ReadConfig("alacritty/alacritty.toml"));
        Assert.Equal(new ToolSettings("dark_one", "0xProto Nerd Font"), adapter.ReadCurrent());
        Assert.True(adapter.AcceptsTheme("dark_one"));
        Assert.False(adapter.AcceptsTheme("missing"));
    }

    [Fact]
    public void Alacritty_Plan_BeforeInit_IsBlocked()
    {
        using var home = AlacrittyHome();
        Assert.True(new AlacrittyAdapter(home.Env).Plan(new ToolSettings("dark_one", null)).IsBlocked);
    }

    [Fact]
    public void Ghostty_ReadsLastValueAcrossIncludes()
    {
        using var home = new TempHome("ghostty");
        home.WriteConfig("ghostty/config", "theme = Main Theme\nfont-family = Main Font\nconfig-file = cosmetics\nconfig-file = ?missing\n");
        home.WriteConfig("ghostty/cosmetics", "# theme = Old\ntheme = Everforest Light Med\nfont-family = \"\"\nfont-family = Iosevka\n");
        var adapter = new GhosttyAdapter(home.Env);

        Assert.Equal(new ToolSettings("Everforest Light Med", "Iosevka"), adapter.ReadCurrent());
    }

    [Fact]
    public void Ghostty_InitThenPlan_OwnedFileWins()
    {
        using var home = new TempHome("ghostty");
        home.WriteConfig("ghostty/config", "config-file = cosmetics\n");
        home.WriteConfig("ghostty/cosmetics", "theme = Everforest Light Med\nfont-family = Iosevka\n");
        var adapter = new GhosttyAdapter(home.Env);

        ApplyOrFail(home, adapter.PlanInit());
        Assert.True(adapter.IsInitialized());
        Assert.EndsWith("config-file = padajayanya\n", home.ReadConfig("ghostty/config"));

        ApplyOrFail(home, adapter.Plan(new ToolSettings("Everforest Dark Hard", null)));
        Assert.Equal(new ToolSettings("Everforest Dark Hard", "Iosevka"), adapter.ReadCurrent());
        Assert.Equal("theme = Everforest Light Med\nfont-family = Iosevka\n", home.ReadConfig("ghostty/cosmetics"));
    }

    [Fact]
    public void Ghostty_ListNativeThemes_RemovesSourceSuffix()
    {
        using var home = new TempHome("ghostty");
        home.Processes.Handler = (_, _) => new ProcessResult(0, "Everforest Dark Hard (resources)\nMine (user)\n", "");
        Assert.Equal(
            ["Everforest Dark Hard", "Mine", "pj Everforest Dark", "pj Everforest Light"],
            new GhosttyAdapter(home.Env).ListNativeThemes());
    }

    [Fact]
    public void Ghostty_Plan_InstallsBuiltInThemeOnlyWhenUsed()
    {
        using var home = new TempHome("ghostty");
        home.WriteConfig("ghostty/config", "theme = Nord\n");
        var adapter = new GhosttyAdapter(home.Env);
        ApplyOrFail(home, adapter.PlanInit());

        var nord = adapter.Plan(new ToolSettings("Nord", null));
        Assert.DoesNotContain(nord.Actions.OfType<WriteFileAction>(), w => w.Path.Contains("/themes/"));

        ApplyOrFail(home, adapter.Plan(new ToolSettings("pj Everforest Dark", null)));
        var theme = home.ReadConfig("ghostty/themes/pj Everforest Dark");
        Assert.StartsWith(OwnedFile.Header("pj Everforest Dark"), theme);
        Assert.Contains("background = #2d353b", theme);
        Assert.Equal("pj Everforest Dark", adapter.ReadCurrent().Theme);

        // Applying the same theme again writes nothing.
        Assert.False(adapter.Plan(new ToolSettings("pj Everforest Dark", null)).HasChanges);
    }

    [Fact]
    public void Helix_Plan_InsertsThemeKey_AndReloadSignalsOnlyHx()
    {
        using var home = new TempHome("hx");
        home.WriteConfig("helix/config.toml", "# theme = \"monokai_pro\"\neditor.cursorline = true\n");
        var adapter = HelixLikeAdapter.Helix(home.Env);

        ApplyOrFail(home, adapter.Plan(new ToolSettings("everforest_light", null)));
        Assert.Equal("# theme = \"monokai_pro\"\neditor.cursorline = true\ntheme = \"everforest_light\"\n", home.ReadConfig("helix/config.toml"));

        adapter.Reload();
        var call = Assert.Single(home.Processes.Calls);
        Assert.Equal("pkill", call.File);
        Assert.Equal(["-USR1", "-x", "-u", "tester", "hx"], call.Args);
    }

    [Fact]
    public void Mitos_FindsRuntimeThroughHomebrewWrapperScript()
    {
        using var home = new TempHome();
        var cellar = Path.Combine(home.Root, "Cellar", "mitos", "0.3.0");
        var runtime = Path.Combine(cellar, "libexec", "runtime");
        Directory.CreateDirectory(Path.Combine(runtime, "themes"));
        File.WriteAllText(Path.Combine(runtime, "themes", "everforest_light.toml"), "");
        var wrapper = Path.Combine(cellar, "bin", "ms");
        Directory.CreateDirectory(Path.GetDirectoryName(wrapper)!);
        File.WriteAllText(wrapper, $"#!/bin/bash\nMITOS_RUNTIME=\"${{MITOS_RUNTIME:-{runtime}}}\" exec \"{cellar}/libexec/bin/ms\" \"$@\"\n");
        var env = new ToolEnvironment
        {
            Home = home.Root, ConfigHome = home.Env.ConfigHome, StateHome = home.Env.StateHome,
            UserName = "tester", IsMacOS = false, Processes = home.Processes,
            FindExecutable = name => name == "ms" ? wrapper : null,
        };

        var adapter = HelixLikeAdapter.Mitos(env);

        Assert.Contains(runtime, adapter.RuntimeDirectories());
        Assert.Contains("everforest_light", adapter.ListNativeThemes());
    }

    [Fact]
    public void Fish_Plan_PassesThemeAsArgument()
    {
        using var home = new TempHome("fish");
        var adapter = new FishAdapter(home.Env);
        ApplyOrFail(home, adapter.PlanInit());
        Assert.Contains("--on-variable padajayanya_fish_theme", home.ReadConfig("fish/conf.d/padajayanya.fish"));

        var plan = adapter.Plan(new ToolSettings("Catppuccin; rm -rf ~", null));

        var command = Assert.IsType<RunCommandAction>(Assert.Single(plan.Actions));
        Assert.Equal(["-c", "set -U padajayanya_fish_theme $argv[1]", "Catppuccin; rm -rf ~"], command.Arguments);
    }

    [Fact]
    public void Fish_Plan_InstallsBuiltInThemeBeforeSettingTheVariable()
    {
        using var home = new TempHome("fish");
        var adapter = new FishAdapter(home.Env);
        ApplyOrFail(home, adapter.PlanInit());
        Assert.Contains("pj-everforest-dark", adapter.ListNativeThemes());

        var plan = adapter.Plan(new ToolSettings("pj-everforest-dark", null));

        Assert.Collection(
            plan.Actions,
            first => Assert.EndsWith("fish/themes/pj-everforest-dark.theme", Assert.IsType<WriteFileAction>(first).Path),
            second => Assert.IsType<RunCommandAction>(second));
        var content = Assert.IsType<WriteFileAction>(plan.Actions[0]).NewContent;
        Assert.StartsWith(OwnedFile.Header("pj-everforest-dark"), content);
        Assert.Contains("fish_pager_color_completion d3c6aa", content);
    }

    [Fact]
    public void Lsd_Init_SavesCurrentColorsAsLibraryTheme()
    {
        using var home = new TempHome("lsd");
        home.WriteConfig("lsd/config.yaml", "color:\n  theme: custom\n");
        home.WriteConfig("lsd/colors.yaml", "---\nuser: 25\n");
        var adapter = new LsdAdapter(home.Env);

        ApplyOrFail(home, adapter.PlanInit());

        Assert.Equal("initial", adapter.ReadCurrent().Theme);
        Assert.EndsWith("---\nuser: 25\n", home.ReadConfig("lsd/colors.yaml"));
        Assert.Equal("---\nuser: 25\n", home.ReadConfig("padajayanya/library/lsd/initial.yaml"));
        Assert.Contains("initial", adapter.ListNativeThemes());
    }

    [Fact]
    public void Tmux_InitThenPlan_UsesBuiltInTheme()
    {
        using var home = new TempHome("tmux");
        home.WriteConfig("tmux/tmux.conf", "set -g mouse on\n");
        var adapter = new TmuxAdapter(home.Env);

        ApplyOrFail(home, adapter.PlanInit());
        Assert.True(adapter.IsInitialized());
        Assert.EndsWith("source-file \"~/.config/tmux/padajayanya.conf\"\n", home.ReadConfig("tmux/tmux.conf"));
        Assert.Contains("everforest-dark", adapter.ListNativeThemes());

        ApplyOrFail(home, adapter.Plan(new ToolSettings("everforest-dark", null)));
        Assert.Equal("everforest-dark", adapter.ReadCurrent().Theme);
        Assert.Contains("#343f44", home.ReadConfig("tmux/padajayanya.conf"));
    }

    [Fact]
    public void Glow_AcceptsBuiltInStylesOnly_OrExistingFiles()
    {
        using var home = new TempHome("glow");
        var adapter = new GlowAdapter(home.Env);
        Assert.True(adapter.AcceptsTheme("dark"));
        Assert.False(adapter.AcceptsTheme("everforest"));
        var json = home.WriteConfig("glow/mine.json", "{}");
        Assert.True(adapter.AcceptsTheme(json));
    }

    [Fact]
    public void Workspace_PlanApply_RejectsUnknownTheme()
    {
        using var home = new TempHome("glow");
        var ws = Workspace.Load(home.Env);
        var state = new PjState();
        state.Overrides["glow"] = new ThemeOverride(null, "no-such-style");

        var plan = Assert.Single(ws.PlanApply(state));
        Assert.True(plan.IsBlocked);
    }

    [Fact]
    public void Workspace_StateFromCurrent_KeepsDifferentTerminalFonts()
    {
        using var home = AlacrittyHome();
        home.WriteConfig("ghostty/config", "font-family = 0xProto Nerd Font\n");
        var env = new ToolEnvironment
        {
            Home = home.Root, ConfigHome = home.Env.ConfigHome, StateHome = home.Env.StateHome,
            UserName = "tester", IsMacOS = false, Processes = home.Processes,
            FindExecutable = name => name is "alacritty" or "ghostty" ? "/fake/" + name : null,
        };

        var state = Workspace.Load(env).StateFromCurrent();

        Assert.Equal("Iosevka", state.Font);
        Assert.Equal("0xProto Nerd Font", state.FontOverrides["ghostty"]);
    }

    [Fact]
    public void OwnedFile_HeaderAndMarker()
    {
        using var home = new TempHome();
        var path = home.WriteConfig("x.conf", OwnedFile.Header("nord") + "body\n");
        Assert.True(OwnedFile.IsOwned(path));
        Assert.Equal("nord", OwnedFile.ReadTheme(path));
    }

    private static TempHome ClaudeHome(string settings)
    {
        var home = new TempHome("claude");
        Write(home, ".claude/settings.json", settings);
        Write(home, ".claude/themes/mine.json", "{\"name\": \"mine\", \"base\": \"light\", \"overrides\": {\"text\": \"#112233\"}}");
        return home;
    }

    private static void Write(TempHome home, string relative, string content)
    {
        var path = Path.Combine(home.Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Read(TempHome home, string relative) => File.ReadAllText(Path.Combine(home.Root, relative));

    [Fact]
    public void Claude_ListsBuiltInAndCustomThemes_ButNotItsOwn()
    {
        using var home = ClaudeHome("{}");
        Write(home, ".claude/themes/padajayanya.json", "{}");
        var themes = new ClaudeAdapter(home.Env).ListNativeThemes();

        Assert.Contains("dark-ansi", themes);
        Assert.Contains("auto", themes);
        Assert.Contains("custom:mine", themes);
        Assert.DoesNotContain("custom:padajayanya", themes);
    }

    [Fact]
    public void Claude_Plan_WritesOwnedThemeAndSelectsItOnce()
    {
        using var home = ClaudeHome("{\n  \"model\": \"opus\",\n  \"theme\": \"auto\"\n}\n");
        var adapter = new ClaudeAdapter(home.Env);
        Assert.Equal("auto", adapter.ReadCurrent().Theme);

        ApplyOrFail(home, adapter.Plan(new ToolSettings("dark-ansi", null)));

        Assert.Equal("{\n  \"model\": \"opus\",\n  \"theme\": \"custom:padajayanya\"\n}\n", Read(home, ".claude/settings.json"));
        Assert.Equal("dark-ansi", adapter.ReadCurrent().Theme);

        // Later changes write only the theme file.
        var next = adapter.Plan(new ToolSettings("light-ansi", null));
        var write = Assert.IsType<WriteFileAction>(Assert.Single(next.Actions));
        Assert.EndsWith("themes/padajayanya.json", write.Path);
        ApplyOrFail(home, next);
        Assert.Equal("light-ansi", adapter.ReadCurrent().Theme);
        Assert.Contains("\"base\": \"light-ansi\"", Read(home, ".claude/themes/padajayanya.json"));
    }

    [Fact]
    public void Claude_Plan_CopiesAnotherCustomTheme()
    {
        using var home = ClaudeHome("{\"theme\": \"custom:padajayanya\"}");
        var adapter = new ClaudeAdapter(home.Env);

        ApplyOrFail(home, adapter.Plan(new ToolSettings("custom:mine", null)));

        var owned = JsonDocument.Parse(Read(home, ".claude/themes/padajayanya.json")).RootElement;
        Assert.Equal("light", owned.GetProperty("base").GetString());
        Assert.Equal("#112233", owned.GetProperty("overrides").GetProperty("text").GetString());
        Assert.Equal("custom:mine", adapter.ReadCurrent().Theme);
    }

    [Fact]
    public void Claude_Plan_Auto_SetsOnlyTheSetting()
    {
        using var home = ClaudeHome("{\"theme\": \"custom:padajayanya\"}");
        var adapter = new ClaudeAdapter(home.Env);

        ApplyOrFail(home, adapter.Plan(new ToolSettings("auto", null)));

        Assert.Equal("auto", adapter.ReadCurrent().Theme);
        Assert.False(File.Exists(Path.Combine(home.Root, ".claude/themes/padajayanya.json")));
    }

    [Fact]
    public void Claude_Plan_InvalidSettings_IsBlocked()
    {
        using var home = ClaudeHome("{ not json");
        Assert.True(new ClaudeAdapter(home.Env).Plan(new ToolSettings("dark", null)).IsBlocked);
    }

    [Fact]
    public void Btop_Plan_ReplacesThemeLine_AndInstallsBuiltInTheme()
    {
        using var home = new TempHome("btop");
        home.WriteConfig("btop/btop.conf", "#* comment\ncolor_theme = \"Default\"\ntheme_background = true\n");
        var adapter = new BtopAdapter(home.Env);
        Assert.Equal("Default", adapter.ReadCurrent().Theme);
        Assert.Contains("pj-catppuccin-mocha", adapter.ListNativeThemes());

        ApplyOrFail(home, adapter.Plan(new ToolSettings("pj-catppuccin-mocha", null)));

        Assert.Equal("#* comment\ncolor_theme = \"pj-catppuccin-mocha\"\ntheme_background = true\n", home.ReadConfig("btop/btop.conf"));
        Assert.StartsWith(OwnedFile.Header("pj-catppuccin-mocha"), home.ReadConfig("btop/themes/pj-catppuccin-mocha.theme"));
        Assert.Equal("pj-catppuccin-mocha", adapter.ReadCurrent().Theme);
    }

    [Theory]
    [InlineData("btop version: \u001b[1m1.4.7\u001b[0m", true)]
    [InlineData("btop version: 1.2.13", false)]
    public void Btop_Reload_SignalsOnlyVersionsThatReload(string versionOutput, bool signals)
    {
        using var home = new TempHome("btop");
        home.Processes.Handler = (file, args) =>
            args is ["--version"] ? new ProcessResult(0, versionOutput, "") : new ProcessResult(0, "", "");

        var note = new BtopAdapter(home.Env).Reload();

        Assert.Equal(signals, home.Processes.Calls.Any(c => c.File == "pkill" && c.Args.Contains("-USR2")));
        Assert.Equal(!signals, note == "restart btop to see the new theme");
    }

    private static TempHome MusikcubeHome(bool running)
    {
        var home = new TempHome("musikcube");
        home.Processes.Handler = (file, _) => new ProcessResult(file == "pgrep" && !running ? 1 : 0, "", "");
        home.WriteConfig("musikcube/settings.json", "{\n  \"ColorTheme\": \"mine\",\n  \"Other\": 1\n}");
        home.WriteConfig("musikcube/themes/mine.json", "{\"name\": \"mine\", \"schemaVersion\": 1, \"colors\": {\"background\": {\"hex\": \"#000000\", \"palette\": 16}}}");
        return home;
    }

    [Fact]
    public void Musikcube_Plan_SelectsOwnedThemeOnce_ThenWritesOnlyTheThemeFile()
    {
        using var home = MusikcubeHome(running: false);
        var adapter = new MusikcubeAdapter(home.Env);
        Assert.Equal("mine", adapter.ReadCurrent().Theme);
        Assert.Contains("pj-everforest-dark", adapter.ListNativeThemes());

        ApplyOrFail(home, adapter.Plan(new ToolSettings("mine", null)));
        Assert.Equal("{\n  \"ColorTheme\": \"padajayanya\",\n  \"Other\": 1\n}", home.ReadConfig("musikcube/settings.json"));
        Assert.Equal("mine", adapter.ReadCurrent().Theme);

        var next = adapter.Plan(new ToolSettings("pj-everforest-dark", null));
        var write = Assert.IsType<WriteFileAction>(Assert.Single(next.Actions));
        Assert.EndsWith("themes/padajayanya.json", write.Path);
        ApplyOrFail(home, next);

        var owned = System.Text.Json.JsonDocument.Parse(home.ReadConfig("musikcube/themes/padajayanya.json")).RootElement;
        Assert.Equal("padajayanya", owned.GetProperty("name").GetString());
        Assert.Equal(1, owned.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("pj-everforest-dark", adapter.ReadCurrent().Theme);
    }

    [Fact]
    public void Musikcube_Plan_RefusesToChangeSettingsWhileRunning()
    {
        using var home = MusikcubeHome(running: true);
        var plan = new MusikcubeAdapter(home.Env).Plan(new ToolSettings("pj-nord", null));
        Assert.True(plan.IsBlocked);
        Assert.Contains("quit musikcube first", plan.Errors.Single());
    }
}
