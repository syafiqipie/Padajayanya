# Padajayanya design

Status: approved for phase 1, 2026-12-10.

## 1. Purpose

Padajayanya shows and changes a small set of appearance settings across
terminal tools from one place:

- Phase 1: the color theme of each tool, and the font of each terminal
  (Alacritty, Ghostty).
- Phase 2: a "style" setting, `fancy` or `plain` (Nerd Font icons, prompt
  decoration).

All other settings of each tool are out of scope. Padajayanya never
rewrites a whole config file. It changes only the settings above.

## 2. Terms

- **Theme set**: a named entry (for example `everforest-light`) that maps
  to one theme value per tool.
- **Native theme**: a theme name as a single tool knows it (for example
  `everforest_light` in Helix, `light` in glow).
- **Override**: a theme chosen for one tool that replaces the global theme
  set for that tool only.
- **Style**: `fancy` or `plain` (phase 2).
- **Adapter**: the code that reads, writes and reloads the settings of one
  tool.
- **Owned file**: a file that Padajayanya creates and fully controls. The
  user's own config file includes it.
- **Theme library**: for a tool with no theme system of its own (tmux,
  lsd), a directory of named theme files. Applying a theme copies one
  library file to the tool's owned file.

## 3. Tools

### 3.1 Phase 1: theme and font

| Tool      | Setting     | Method                                   | Reload             |
| :-------- | :---------- | :--------------------------------------- | :----------------- |
| alacritty | theme, font | owned import files                       | automatic          |
| ghostty   | theme, font | owned `config-file` include              | SIGUSR2            |
| helix     | theme       | edit `theme` key in `config.toml`        | SIGUSR1 to `hx`    |
| mitos     | theme       | edit `theme` key in `config.toml`        | SIGUSR1 to `ms`    |
| fish      | theme       | owned `conf.d` file + universal variable | immediate          |
| glow      | theme       | edit `style` key in `glow.yml`           | next run           |
| lsd       | theme       | owned `colors.yaml`, from theme library  | next run           |
| tmux      | theme       | owned file, from theme library           | `tmux source-file` |
| zellij    | theme       | edit `theme` line in `config.kdl`        | automatic          |
| claude    | theme       | owned custom theme file                  | automatic          |
| btop      | theme       | edit `color_theme` line in `btop.conf`   | SIGUSR2            |
| musikcube | theme       | owned theme file                         | next start         |

tmux and zellij are both supported because the user may replace tmux
with zellij. Each adapter is turned off when its tool is not installed.

SIGUSR1 and SIGUSR2 are Unix signals with no fixed meaning; each program
defines its own reaction. Helix, mitos and Ghostty reload their
configuration on them (checked 2026-12-10). Signals go only to processes
of the current user, matched by exact process name.

**alacritty.** The main `alacritty.toml` imports two owned files:
`padajayanya-theme.toml` (a copy of the chosen theme's colors) and
`padajayanya-font.toml` (the `[font]` table). Alacritty loads imports
first and lets the main file override them, so the main file must not
define `[colors]` or `[font]` itself. Native themes are the files in
`~/.config/alacritty/alacritty-theme/themes/`.

**ghostty.** The main `config` includes one owned file with
`config-file = padajayanya`, placed after all other `config-file` lines.
The owned file holds `theme = ...` and `font-family = ...`. Ghostty loads
included files in order after the file that names them, so the owned file
takes precedence. Ghostty theme names differ from the other tools (for
example `Everforest Light Med`), so theme sets have a separate `ghostty`
entry. Native themes come from `ghostty +list-themes --plain`, plus the
themes that ship with pj.

Ghostty's own Everforest themes do not match Everforest: `Everforest
Light Med` uses the dark variant's colors 1 to 6, and `Everforest Dark
Hard` uses the light variant's bright colors. pj therefore ships
`pj Everforest Light` and `pj Everforest Dark` in `BuiltIn/ghostty/`,
with the colors of the alacritty-theme files `everforest_light` and
`everforest_dark`. When a plan uses one of them, pj writes it as an owned
file to `~/.config/ghostty/themes/<name>`. Ghostty's own themes stay
available as native themes.

**helix, mitos.** Helix has no include mechanism. The adapter edits the
top-level `theme` key in place: it finds the exact position of the value
with a TOML syntax tree and replaces only that text. If the key does not
exist, it inserts one line before the first table header. Native themes
are the built-in themes in the runtime directory plus
`<config>/themes/`. Mitos is a second instance of the same adapter:

- executable and process name: `ms`
- user config: `~/.config/mitos/`
- runtime directory: `$MITOS_RUNTIME` if set, else
  `<real path of ms>/../../libexec/runtime`. Homebrew installs `ms` as a
  wrapper script, so the version in the path is not hard-coded.

**fish.** The owned file `conf.d/padajayanya.fish`:

1. Reads the universal variable `padajayanya_fish_theme` at shell start
   and runs `fish_config theme choose` with its value.
2. Defines a function with `--on-variable padajayanya_fish_theme`, so
   every running shell changes theme when the variable changes.

Padajayanya changes the fish theme only by setting this variable. Native
themes come from `fish_config theme list`. Fish loads `conf.d` files in
alphabetical order, so `padajayanya.fish` runs after
`fish_frozen_theme.fish` (a file that `fish_config` writes) and its colors
take effect. Padajayanya does not change or remove that file.

**glow.** The adapter edits the top-level `style` key in `glow.yml`.
Native themes: `auto`, `dark`, `light`, `dracula`, `tokyo-night`, `pink`,
`notty`, `ascii`, or a path to a JSON style file.

**lsd.** `colors.yaml` is an owned file. `config.yaml` keeps
`color.theme: custom`. Library: `~/.config/padajayanya/library/lsd/`.

**tmux.** The owned file `~/.config/tmux/padajayanya.conf` sets status
bar, pane border and message colors. `tmux.conf` contains one
`source-file` line for it, as its last line. Library:
`~/.config/padajayanya/library/tmux/`, plus built-in files.

**zellij.** The adapter edits the `theme` line in `config.kdl`. Zellij is
not installed at the time of writing; this adapter is not tested yet.

**claude.** Claude Code (`claude`). Configuration directory:
`$CLAUDE_CONFIG_DIR` if set, else `~/.claude`.

- `settings.json` selects a theme with the top-level `theme` key. A
  custom theme is selected as `custom:<slug>`, where
  `themes/<slug>.json` is its file.
- A custom theme file has `name` (display label), `base` (one of `dark`,
  `light`, `dark-daltonized`, `light-daltonized`, `dark-ansi`,
  `light-ansi`) and `overrides` (color token to color value).
- Claude Code watches `themes/` and applies a changed theme file in
  running sessions. The documentation does not say whether a changed
  `theme` key in `settings.json` applies without a restart.

Method:

1. The owned file is `themes/padajayanya.json`. JSON has no comments, so
   the applied theme is recorded in the `name` field as
   `pj: <theme>`. This name appears in the Claude Code `/theme` picker.
2. On the first change, pj sets `"theme": "custom:padajayanya"` in
   `settings.json`. It replaces only that value. Later changes write only
   the owned file, so they apply without a restart.
3. Native themes: the six base themes, `auto`, and `custom:<slug>` for
   every other file in `themes/`. A base theme becomes the `base` field
   with no overrides. `custom:<slug>` copies that file's `base` and
   `overrides`. `auto` sets the `theme` key to `auto` and leaves the owned
   file unchanged, because a custom theme cannot follow the terminal
   background.
4. The built-in theme sets use `light-ansi` and `dark-ansi`. These use
   the terminal's 16 ANSI colors, so Claude Code follows the terminal
   theme.
5. No `pj init` step is needed: until the first change, pj only reads
   `settings.json`.
6. A `theme` key in a project's `.claude/settings.json` takes precedence
   over the user file. pj does not manage project files.

**btop.** The adapter edits the `color_theme` line in `btop.conf` and
sends SIGUSR2, which btop 1.3.1 and later handle as a configuration
reload. For older versions it reports that btop needs a restart. btop
writes `btop.conf` on exit only after a change in its own menu. Native
themes: `Default`, `TTY`, the bundled themes (`<prefix>/share/btop/themes`)
and `~/.config/btop/themes`. pj ships generated themes in `BuiltIn/btop/`
and writes one to the user theme directory when a plan uses it.

**musikcube.** musikcube selects a theme by the `name` field of a theme
file, through the `ColorTheme` key in `settings.json`. It reads bundled
themes and `~/.config/musikcube/themes/*.json` at start, and writes the
whole `settings.json` when it exits (checked in the 3.0.5 source).
Method, as for Claude Code:

1. The owned file is `themes/padajayanya.json`, a copy of the chosen
   theme with `name` set to `padajayanya`. The extra key `pj_theme`
   records the chosen theme; musikcube ignores unknown keys.
2. The first change sets `ColorTheme` to `padajayanya`. While musikcube
   runs, pj refuses this change, because musikcube would overwrite it.
   Later changes write only the owned file.
3. Native themes: the bundled themes (found through the executable, also
   through the Homebrew wrapper script), the user's theme files, and the
   generated themes in `BuiltIn/musikcube/`. Generated themes give each
   color as hex and as the nearest xterm 256-color index, for the
   `UsePaletteColors` setting.

### 3.2 Phase 2: style

| Tool      | `fancy`                       | `plain`                        |
| :-------- | :---------------------------- | :----------------------------- |
| alacritty | Nerd Font family              | user's plain font family       |
| ghostty   | Nerd Font family              | user's plain font family       |
| lsd       | `icons.when: always`          | `icons.when: never`            |
| yazi      | default (Nerd Font) icons     | `[icon]` rules with plain text |
| fish      | fancy `fish_prompt`           | plain `fish_prompt`            |
| helix     | full gutter, breadcrumb (TBD) | minimal gutter (TBD)           |

`fancy` requires a Nerd Font in the terminal. If the terminal font is not
a Nerd Font, Padajayanya either switches the font (when a Nerd Font is
configured as the fancy font) or reports a warning.

Yazi has no phase 1 setting. Its theme is not managed.

## 4. Architecture

```
src/Padajayanya.Core     models, theme sets, state, adapters, file writing
src/Padajayanya.Cli      command-line interface (executable `pj`)
src/Padajayanya.Gui      Avalonia desktop interface (phase 1c)
tests/Padajayanya.Tests  unit tests for Core
```

- Language and runtime: C#, .NET 10.
- GUI toolkit: Avalonia (runs on Linux and macOS).
- Cli and Gui contain no logic beyond input, output and presentation.

### 4.1 Adapter interface

```csharp
public interface IToolAdapter
{
    string Id { get; }                      // "helix", "glow", ...
    ToolCapabilities Capabilities { get; }  // Theme, Font
    bool IsInstalled();
    bool IsInitialized();                   // owned files are in place
    ToolSettings ReadCurrent();             // values in the real files
    IReadOnlyList<string> ListNativeThemes();
    bool AcceptsTheme(string theme);        // checked before planning
    ChangePlan PlanInit();                  // one-time setup (section 8)
    ChangePlan Plan(ToolSettings desired);  // changes, not applied
    string? Reload();                       // best effort; returns a note
}
```

A `ChangePlan` is an ordered list of actions: write a file, or run a
command (for example `fish -c 'set -U ...'`). `Plan` does not write. The
CLI prints the plan for `--dry-run`. The GUI shows it before applying. A
separate component applies the plan (section 6).

## 5. Data

### 5.1 Theme set definition

Built-in sets ship with the application. User sets live in
`~/.config/padajayanya/themes/<name>.toml` and replace built-in sets of
the same name.

```toml
name = "everforest-light"
variant = "light"            # "light" or "dark"
pair = "everforest-dark"     # optional: the set of the other variant

[tools]                      # native theme per tool
alacritty = "everforest_light"
ghostty   = "Everforest Light Med"
helix     = "everforest_light"
mitos     = "everforest_light"
glow      = "light"
tmux      = "everforest-light"
claude    = "light-ansi"
# A tool with no entry is left unchanged and reported as
# "not covered by this set".
```

Built-in sets: everforest-light and everforest-dark (written by hand),
plus 30 sets generated by `tools/make-theme-sets.py` (catppuccin, gruvbox,
tokyonight, dracula, nord, solarized, rose-pine, kanagawa, one, github,
ayu, nightfox, carbonfox, monokai-pro, sonokai). The script:

- checks each native name against `pj theme list --tool <tool>`;
- writes the set file and a tmux library file per set. The tmux colors
  are derived from the set's Alacritty theme: background, foreground,
  green and blue, plus mixes of background and foreground.

A family is included only when Alacritty, Ghostty, Helix and mitos all
have a theme for it. glow uses `dracula` or `tokyo-night` where they
match, else `light` or `dark`. Claude Code uses `light-ansi` or
`dark-ansi`. fish uses a generated theme `pj-<set>` in every set. No
built-in set covers lsd before phase 3.

Generated fish themes keep text readable: the text color is the most
readable of the foreground, black and white when the foreground has a
contrast below 4.5:1 (as in `nord_light`); secondary text
(autosuggestions, descriptions, comments) reaches 4.5:1; accent colors
are moved towards the text color only when below 3:1.

### 5.2 State

`~/.config/padajayanya/state.toml` records what the user chose:

```toml
theme_set = "everforest-light"
light_set = "everforest-light" # used by `pj mode light`
dark_set  = "everforest-dark"  # used by `pj mode dark`
font      = "Iosevka"          # all terminals

[overrides.glow]
native = "dark"

[overrides.tmux]
set = "everforest-dark"

[font_overrides]
ghostty = "CaskaydiaCove Nerd Font"
```

- An override is either a native theme or another theme set.
- `pj theme set <set>` stores the set in `light_set` or `dark_set`,
  according to its variant. If the set has a `pair`, the pair is stored
  in the other slot.
- `pj mode light|dark|toggle` sets `theme_set` to `light_set` or
  `dark_set`. If that slot is empty, the pair of the current set is used.
  The mode is the variant of `theme_set`; it is not stored separately.
- Overrides apply in both modes.
- Changing `theme_set` does not clear overrides. Overrides are removed
  only by an explicit reset.
- The real config files are the source of truth for what is applied.
  `status` compares them with the state and reports each difference
  ("drift") instead of hiding it.

## 6. File-writing rules

1. If a target path is a symlink, do not write. Report the path and its
   target.
2. Change only the specific key or line. Keep comments, order and
   formatting.
3. Write to a temporary file in the same directory, then rename it over
   the target, so that a reader never sees a half-written file.
4. Before the first change to an existing file in a run, copy it to
   `~/.local/state/padajayanya/backups/<timestamp>/`. Do not put backup
   files next to the config files.
5. Owned files start with a comment saying that Padajayanya generated
   them and that manual edits will be overwritten, followed by a line
   `# pj-theme: <name>` that records the applied theme.

## 7. Command-line interface

Executable name: `pj`.

```
pj status                         theme and font per tool; drift
pj theme list [--tool <tool>]     theme sets, or native themes of a tool
pj theme set <set>                set the global theme set
pj theme set <set> --tool <tool>  override one tool with a theme set
pj theme native <tool> <theme>    override one tool with a native theme
pj theme reset <tool> | --all     remove overrides
pj mode [light|dark|toggle]       switch to the light or dark set; show both
pj font list                      installed font families
pj font set <family> [--tool <t>] set the font of all terminals, or one
pj apply                          write the state to all files again
pj init                           one-time setup (section 8)
pj completions fish               print the fish completion script
```

Shell completion: the fish script runs the hidden command
`pj __complete <current word> <previous words...>`, which prints one
candidate per line, with a description after a tab. Candidates come from
the command definitions and from completion sources: theme set names,
installed tool ids, the native themes of the tool given earlier on the
line, override names, and installed font families. Other shells can use
the same hidden command later.

Commands that write files print only errors and notes by default. The
global option `--verbose` (`-v`) also prints the plan, the files
written, the backup directory and the reload results.

Every command that writes files accepts `--dry-run`, which prints each
planned change with the changed lines of each file. `pj init` always
prints the changed lines and asks for confirmation; `--yes` skips the
question.

## 8. Setup (`pj init`)

`pj init` shows each change and applies it only after confirmation:

- alacritty: set the `import` list in `alacritty.toml` to the two owned
  files, and comment out the `[font]` table.
- ghostty: append `config-file = padajayanya` to `config`.
- fish: create `conf.d/padajayanya.fish`.
- lsd: copy the current `colors.yaml` into the library as `initial`.
- tmux: append the `source-file` line to `tmux.conf`.
- Create `state.toml` from the current values in the real files.

Each owned file is created with the value that is currently in effect, so
`pj init` does not change the appearance of any tool.

## 9. Graphical interface

- One window. One row per installed tool: tool name, current theme,
  whether it follows the global set or has an override, drift marker.
- Top area: global theme set picker, font picker that shows each family
  in its own font, style switch (phase 2).
- A change shows the planned file changes, then applies them.
- On niri, it opens as a normal window; a niri key binding can start it.

## 10. Platforms

- Linux (openSUSE Tumbleweed, niri, Noctalia): primary.
- macOS: secondary. Config paths of each adapter are resolved per
  platform. Paths to verify on macOS: glow, lsd, zellij, ghostty.
- Homebrew prefix: `/home/linuxbrew/.linuxbrew` on Linux,
  `/opt/homebrew` on Apple silicon macOS. Adapters resolve paths from the
  executable location, not from a fixed prefix.
- Font listing uses `fc-list` on Linux, through a small interface in Core.
  The macOS implementation is to be decided.

## 11. Phases

1. Theme and font.
   - 1a. Core and CLI: theme sets, overrides, font, all adapters in
     section 3.1, Linux. Done 2026-12-10.
   - 1b. Light and dark mode inside pj: set pairs, `pj mode`. Done
     2026-12-10.
   - 1c. GUI.
2. Style (`fancy` / `plain`), section 3.2.
3. Custom fish and lsd themes, so that theme sets cover them:
   - fish: done 2026-12-12. Every set has a generated theme `pj-<set>`,
     written to `~/.config/fish/themes/` when used, which
     `fish_config theme choose` reads like built-in themes.
   - lsd: theme files added to the lsd theme library, and `lsd` entries
     in the built-in theme sets.
4. macOS paths and testing.
5. Later, and possibly never: connect `pj mode` to the system light/dark
   setting.
   - Noctalia (checked 2026-12-10, version 5.4.1): `noctalia msg
     theme-mode-set <mode>` switches the system. The hook
     `hooks.theme_mode_changed` runs commands on a change, with
     `NOCTALIA_THEME_MODE` set.
   - Other Linux desktops: the freedesktop portal setting
     `org.freedesktop.appearance color-scheme` and its change signal.
   - macOS: the system appearance setting.
6. Later: generate tmux, lsd and glow themes from a color palette instead
   of keeping library files.

## 12. Open questions

1. Does Avalonia run on Wayland directly, or through XWayland
   (`xwayland-satellite` is installed)? Deferred to the GUI phase.

## 13. Decisions

- Ghostty is in scope (theme and font).
- Mitos runs as `ms`, installed with Homebrew on both platforms.
- Noctalia does not apply colors to the managed tools.
- Executable name: `pj`.
- Starship is not used. The fish prompt in phase 2 is a plain fish
  function.
- Yazi is managed only in phase 2 (icons).
- `fish_frozen_theme.fish` is not touched by Padajayanya.
- tmux and lsd themes come from a theme library in phase 1. Palette
  generation is deferred.
- Claude Code is managed in phase 1 (theme only), added 2026-12-10.
- fish themes were brought forward from phase 3 on 2026-12-12: the fish
  theme frozen by `fish_config` (Catppuccin Latte) was unreadable in dark
  mode. Until lsd is done, the built-in theme sets have no `lsd` entry.
