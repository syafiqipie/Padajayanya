using System.CommandLine;
using System.CommandLine.Completions;
using Padajayanya.Cli;
using Padajayanya.Core;
using Padajayanya.Core.Adapters;

var workspace = Workspace.Load(ToolEnvironment.FromSystem());

// A flag: the parser would otherwise offer "True" and "False" after it.
Option<bool> Flag(string name, string description, params string[] aliases)
{
    var option = new Option<bool>(name, aliases) { Description = description };
    option.CompletionSources.Clear();
    return option;
}

Option<bool> DryRunOption() => Flag("--dry-run", "Show the changes, including file differences, without writing anything");
IEnumerable<string> InstalledTools(ToolCapabilities capability) =>
    workspace.Adapters.Where(a => a.Capabilities.HasFlag(capability) && a.IsInstalled()).Select(a => a.Id);

// The parser asks every argument of a command for candidates, also an
// argument that already has a value. Offer candidates only for the
// argument that is empty or is being typed.
IEnumerable<string> IfOpen(Argument argument, CompletionContext context, Func<IEnumerable<string>> candidates) =>
    context.ParseResult.GetResult(argument)?.Tokens is [var token, ..] && token.Value != context.WordToComplete
        ? []
        : candidates();

Option<string?> ToolOption(string description, ToolCapabilities capability = ToolCapabilities.Theme)
{
    var option = new Option<string?>("--tool") { Description = description, HelpName = "tool" };
    option.CompletionSources.Add(_ => InstalledTools(capability));
    return option;
}

// pj status
var statusAll = Flag("--all", "Also list tools that are not installed");
var status = new Command("status", "Show the theme and font of each tool, and differences from the chosen values") { statusAll };
status.SetAction(r => Commands.Status(workspace, r.GetValue(statusAll)));

// pj theme ...
var listTool = ToolOption("List the native themes of this tool instead of theme sets");
var themeList = new Command("list", "List theme sets, or the native themes of one tool") { listTool };
themeList.SetAction(r => Commands.ThemeList(workspace, r.GetValue(listTool)));

// HelpName keeps the completion candidates out of the help text.
var setName = new Argument<string>("set") { Description = "Theme set name", HelpName = "set" };
setName.CompletionSources.Add(c => IfOpen(setName, c, () => workspace.Sets.All.Select(s => s.Name)));
var setTool = ToolOption("Use the set for this tool only (an override)");
var setDry = DryRunOption();
var themeSet = new Command("set", "Choose the global theme set, or a theme set for one tool") { setName, setTool, setDry };
themeSet.SetAction(r => Commands.ThemeSet(workspace, r.GetValue(setName)!, r.GetValue(setTool), r.GetValue(setDry)));

var nativeTool = new Argument<string>("tool") { Description = "Tool id", HelpName = "tool" };
var nativeTheme = new Argument<string>("theme") { Description = "Theme name as the tool knows it", HelpName = "theme" };
nativeTool.CompletionSources.Add(c => IfOpen(nativeTool, c, () => InstalledTools(ToolCapabilities.Theme)));
nativeTheme.CompletionSources.Add(context => IfOpen(nativeTheme, context, () =>
    // GetValue throws while a required argument is missing, so read the token instead.
    context.ParseResult.GetResult(nativeTool)?.Tokens is [var toolToken, ..]
    && workspace.FindAdapter(toolToken.Value) is { } adapter
    && adapter.IsInstalled()
        ? adapter.ListNativeThemes()
        : []));
var nativeDry = DryRunOption();
var themeNative = new Command("native", "Give one tool a theme by its own name (an override)") { nativeTool, nativeTheme, nativeDry };
themeNative.SetAction(r => Commands.ThemeNative(workspace, r.GetValue(nativeTool)!, r.GetValue(nativeTheme)!, r.GetValue(nativeDry)));

var resetTool = new Argument<string?>("tool") { Description = "Tool id", HelpName = "tool", Arity = ArgumentArity.ZeroOrOne };
resetTool.CompletionSources.Add(c => IfOpen(resetTool, c, () => workspace.Store.Load().Overrides.Keys));
var resetAll = Flag("--all", "Remove all theme overrides");
var resetDry = DryRunOption();
var themeReset = new Command("reset", "Remove a tool's theme override, so it follows the global set") { resetTool, resetAll, resetDry };
themeReset.SetAction(r => Commands.ThemeReset(workspace, r.GetValue(resetTool), r.GetValue(resetAll), r.GetValue(resetDry)));

var theme = new Command("theme", "Theme sets and per-tool themes") { themeList, themeSet, themeNative, themeReset };

// pj font ...
var fontList = new Command("list", "List installed font families");
fontList.SetAction(_ => Commands.FontList(workspace));

var fontFamily = new Argument<string>("family") { Description = "Font family name", HelpName = "family" };
fontFamily.CompletionSources.Add(c => IfOpen(fontFamily, c, () => new FcListFontCatalog(workspace.Environment.Processes).ListFamilies()));
var fontTool = ToolOption("Set the font of this terminal only (an override)", ToolCapabilities.Font);
var fontDry = DryRunOption();
var fontSet = new Command("set", "Set the font of all terminals, or of one") { fontFamily, fontTool, fontDry };
fontSet.SetAction(r => Commands.FontSet(workspace, r.GetValue(fontFamily)!, r.GetValue(fontTool), r.GetValue(fontDry)));

var font = new Command("font", "Terminal font") { fontList, fontSet };

// pj apply, pj init
var applyDry = DryRunOption();
var apply = new Command("apply", "Write the chosen values to all tools again") { applyDry };
apply.SetAction(r => Commands.Apply(workspace, r.GetValue(applyDry)));

var initDry = DryRunOption();
var initYes = Flag("--yes", "Apply without asking for confirmation");
var init = new Command("init", "One-time setup: create the files pj manages, without changing any appearance") { initDry, initYes };
init.SetAction(r => Commands.Init(workspace, r.GetValue(initDry), r.GetValue(initYes)));

// pj mode [light|dark|toggle]
var modeName = new Argument<string?>("mode") { Description = "light, dark, or toggle; omit to show the current mode", Arity = ArgumentArity.ZeroOrOne };
modeName.AcceptOnlyFromAmong("light", "dark", "toggle");
var modeDry = DryRunOption();
var mode = new Command("mode", "Switch between the light and the dark theme set") { modeName, modeDry };
mode.SetAction(r => Commands.Mode(workspace, r.GetValue(modeName), r.GetValue(modeDry)));

// pj completions <shell>
var completionsShell = new Argument<string>("shell") { Description = "Shell name; only fish is supported" };
completionsShell.CompletionSources.Add("fish");
var completions = new Command("completions", "Print the shell completion script") { completionsShell };
completions.SetAction(r => Completion.PrintScript(r.GetValue(completionsShell)!));

var root = new RootCommand("pj (Padajayanya): show and change the theme and font of terminal tools")
{
    status, theme, mode, font, apply, init, completions,
};

var verbose = Flag("--verbose", "Print each change, the files written, backups and reloads", "-v");
verbose.Recursive = true;
root.Options.Add(verbose);

// Called by the completion script: pj __complete <current word> <words before it...>
if (args is [Completion.Command, var currentWord, .. var previousWords])
{
    return Completion.PrintCandidates(root, currentWord, previousWords);
}

var parsed = root.Parse(args);
Commands.Verbose = parsed.GetValue(verbose);
return parsed.Invoke();

namespace Padajayanya.Cli
{
    internal static class Commands
    {
        /// <summary>Set by --verbose: print the plan and the result of commands that write files.</summary>
        public static bool Verbose { get; set; }

        public static int Status(Workspace ws, bool all)
        {
            var state = ws.Store.Load();
            if (!ws.Store.Exists)
            {
                Console.WriteLine("Not set up yet. Run `pj init`.");
            }

            Console.WriteLine($"Theme set: {state.ThemeSet ?? "-"}");
            Console.WriteLine($"Mode:      {ws.CurrentMode(state) ?? "-"} (light: {state.LightSet ?? "-"}, dark: {state.DarkSet ?? "-"})");
            Console.WriteLine($"Font:      {state.Font ?? "-"}");
            foreach (var (tool, entry) in state.Overrides)
            {
                Console.WriteLine($"Override:  {tool} = {entry.Native ?? entry.Set} ({(entry.Native is null ? "set" : "native")})");
            }

            foreach (var (tool, family) in state.FontOverrides)
            {
                Console.WriteLine($"Override:  {tool} font = {family}");
            }

            Console.WriteLine();
            var rows = ws.Status(state)
                .Where(s => all || s.Installed)
                .Select(s => (IReadOnlyList<string>)
                [
                    s.Adapter.Id,
                    !s.Installed ? "not installed"
                        : !s.Initialized ? "needs init"
                        : s.ThemeDrift || s.FontDrift ? "differs"
                        : "ok",
                    s.Current.Theme ?? "-",
                    s.Theme.Value ?? "-",
                    s.Theme.Explanation,
                    s.Font is null ? ""
                        : s.FontDrift ? $"{s.Current.Font ?? "-"} (wanted {s.Font.Value})"
                        : s.Current.Font ?? "-",
                ]);
            Output.Table(["TOOL", "STATUS", "THEME", "WANTED", "FROM", "FONT"], rows);
            return 0;
        }

        public static int ThemeList(Workspace ws, string? toolId)
        {
            var state = ws.Store.Load();
            if (toolId is null)
            {
                var rows = ws.Sets.All.Select(s => (IReadOnlyList<string>)
                [
                    (s.Name == state.ThemeSet ? "* " : "  ") + s.Name,
                    s.Variant ?? "-",
                    s.Source == "built-in" ? "built-in" : ws.Environment.ContractHome(s.Source),
                    string.Join(", ", s.Tools.Keys.Order(StringComparer.Ordinal)),
                ]);
                Output.Table(["  NAME", "VARIANT", "SOURCE", "TOOLS"], rows);
                return 0;
            }

            if (FindTool(ws, toolId) is not { } adapter)
            {
                return 2;
            }

            var current = adapter.ReadCurrent().Theme;
            var themes = adapter.ListNativeThemes();
            if (themes.Count == 0)
            {
                Console.WriteLine($"{adapter.Id} has no theme list; any name is passed through.");
            }

            foreach (var name in themes)
            {
                Console.WriteLine((name == current ? "* " : "  ") + name);
            }

            return 0;
        }

        public static int ThemeSet(Workspace ws, string setName, string? toolId, bool dryRun)
        {
            if (!ws.Sets.TryGet(setName, out var set))
            {
                Console.Error.WriteLine($"error: no theme set '{setName}'. Known sets: {string.Join(", ", ws.Sets.All.Select(s => s.Name))}");
                return 2;
            }

            var state = ws.Store.Load().Clone();
            if (toolId is null)
            {
                ws.ChooseSet(state, set);
            }
            else if (FindTool(ws, toolId) is { } adapter)
            {
                state.Overrides[adapter.Id] = new ThemeOverride(setName, null);
            }
            else
            {
                return 2;
            }

            return Commit(ws, state, dryRun);
        }

        public static int Mode(Workspace ws, string? mode, bool dryRun)
        {
            var state = ws.Store.Load().Clone();
            if (mode is null)
            {
                Console.WriteLine($"Mode:  {ws.CurrentMode(state) ?? "-"}");
                Console.WriteLine($"Light: {state.LightSet ?? "-"}");
                Console.WriteLine($"Dark:  {state.DarkSet ?? "-"}");
                return 0;
            }

            if (ws.SwitchMode(state, mode) is { } error)
            {
                Console.Error.WriteLine($"error: {error}");
                return 2;
            }

            return Commit(ws, state, dryRun);
        }

        public static int ThemeNative(Workspace ws, string toolId, string themeName, bool dryRun)
        {
            if (FindTool(ws, toolId) is not { } adapter)
            {
                return 2;
            }

            if (!adapter.AcceptsTheme(themeName))
            {
                Console.Error.WriteLine($"error: {adapter.Id} has no theme '{themeName}'. See `pj theme list --tool {adapter.Id}`.");
                return 2;
            }

            var state = ws.Store.Load().Clone();
            state.Overrides[adapter.Id] = new ThemeOverride(null, themeName);
            return Commit(ws, state, dryRun);
        }

        public static int ThemeReset(Workspace ws, string? toolId, bool all, bool dryRun)
        {
            var state = ws.Store.Load().Clone();
            if (all)
            {
                state.Overrides.Clear();
            }
            else if (toolId is null)
            {
                Console.Error.WriteLine("error: give a tool id, or --all");
                return 2;
            }
            else if (FindTool(ws, toolId) is { } adapter)
            {
                if (!state.Overrides.Remove(adapter.Id))
                {
                    Console.WriteLine($"{adapter.Id} has no theme override.");
                    return 0;
                }
            }
            else
            {
                return 2;
            }

            return Commit(ws, state, dryRun);
        }

        public static int FontList(Workspace ws)
        {
            var families = new FcListFontCatalog(ws.Environment.Processes).ListFamilies();
            if (families.Count == 0)
            {
                Console.Error.WriteLine("error: could not list fonts (fc-list is not available)");
                return 1;
            }

            var current = ws.Store.Load().Font;
            foreach (var family in families)
            {
                Console.WriteLine((family == current ? "* " : "  ") + family);
            }

            return 0;
        }

        public static int FontSet(Workspace ws, string family, string? toolId, bool dryRun)
        {
            var families = new FcListFontCatalog(ws.Environment.Processes).ListFamilies();
            if (families.Count > 0 && !families.Contains(family, StringComparer.Ordinal))
            {
                Console.Error.WriteLine($"error: font family '{family}' is not installed. See `pj font list`.");
                return 2;
            }

            var state = ws.Store.Load().Clone();
            if (toolId is null)
            {
                state.Font = family;
            }
            else if (FindTool(ws, toolId) is { } adapter)
            {
                if (!adapter.Capabilities.HasFlag(ToolCapabilities.Font))
                {
                    Console.Error.WriteLine($"error: pj does not manage the font of {adapter.Id}");
                    return 2;
                }

                state.FontOverrides[adapter.Id] = family;
            }
            else
            {
                return 2;
            }

            return Commit(ws, state, dryRun);
        }

        public static int Apply(Workspace ws, bool dryRun) => Commit(ws, ws.Store.Load(), dryRun);

        public static int Init(Workspace ws, bool dryRun, bool yes)
        {
            var plans = ws.PlanInit();
            var createState = !ws.Store.Exists;
            if (plans.Count == 0 && !createState)
            {
                Console.WriteLine("Already set up.");
                return 0;
            }

            // The plan is shown before asking for confirmation; with --yes it is a log.
            var showPlan = dryRun || !yes || Verbose;
            if (showPlan)
            {
                Output.Plans(plans, ws.Environment, showDiff: true);
            }
            else
            {
                Output.Problems(plans);
            }

            var initialState = ws.StateFromCurrent();
            if (createState && showPlan)
            {
                Console.WriteLine($"pj:\n  create {ws.Environment.ContractHome(ws.Store.FilePath)} with font {initialState.Font ?? "-"}");
            }

            if (dryRun)
            {
                Console.WriteLine("\nDry run: nothing was written.");
                return 0;
            }

            if (!yes && !Confirm("Apply these changes?"))
            {
                Console.WriteLine("Nothing was written.");
                return 1;
            }

            var result = ws.Apply(plans);
            if (result.Success && createState)
            {
                ws.Store.Save(initialState);
                if (Verbose)
                {
                    Console.WriteLine($"wrote {ws.Environment.ContractHome(ws.Store.FilePath)}");
                }
            }

            var code = Output.Result(result, [], ws.Environment, Verbose);
            return plans.Any(p => p.IsBlocked) ? 1 : code;
        }

        private static int Commit(Workspace ws, PjState state, bool dryRun)
        {
            var plans = ws.PlanApply(state);
            if (dryRun || Verbose)
            {
                Output.Plans(plans, ws.Environment, showDiff: dryRun);
            }
            else
            {
                Output.Problems(plans);
            }

            if (dryRun)
            {
                Console.WriteLine("\nDry run: nothing was written.");
                return 0;
            }

            var result = ws.Apply(plans);
            var shouldSaveState = result.Written.Count > 0 || result.CommandsRun.Count > 0 || result.Success;
            if (shouldSaveState)
            {
                ws.Store.Save(state);
            }

            var code = Output.Result(result, ws.Reload(result.AppliedPlans), ws.Environment, Verbose);
            return plans.Any(p => p.IsBlocked) ? 1 : code;
        }

        private static IToolAdapter? FindTool(Workspace ws, string id)
        {
            var adapter = ws.FindAdapter(id);
            if (adapter is null)
            {
                Console.Error.WriteLine($"error: unknown tool '{id}'. Tools: {string.Join(", ", ws.Adapters.Select(a => a.Id))}");
            }

            return adapter;
        }

        private static bool Confirm(string question)
        {
            Console.Write($"\n{question} [y/N] ");
            var answer = Console.ReadLine()?.Trim();
            return string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                || string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase);
        }
    }
}
