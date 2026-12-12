# Padajayanya

Padajayanya (`pj`) shows and changes the color theme of several terminal
tools, and the font of the terminals, from one command. One command
switches all tools to the same theme family, for example Everforest or
Catppuccin, and switches between its light and dark versions.

`pj` changes only the theme and font settings. It does not change any
other setting of a tool. See `DESIGN.md` for the design.

## How this project was made

This project is fully vibe coded: an AI coding assistant (Claude Code)
wrote all of the code, tests and documentation, following the owner's
requests and decisions in conversation. The owner did not write or
review the code line by line. Read the code before you rely on it, and
use `--dry-run` before applying changes to your own configuration files.

## Terms

- **Theme set**: a named mapping from one theme family to one theme per
  tool. Example: `gruvbox-dark`.
- **Native theme**: a theme name as one tool knows it. Example: Helix
  calls Gruvbox `gruvbox`, Ghostty calls it `Gruvbox Dark`.
- **Variant**: `light` or `dark`. Each built-in theme set has one.
- **Mode**: the variant of the current theme set.
- **Pair**: the set of the other variant that belongs to a set. Example:
  the pair of `gruvbox-dark` is `gruvbox-light`.
- **Override**: a theme chosen for one tool. It replaces the global theme
  set for that tool only, until it is reset.
- **Owned file**: a file that `pj` creates and controls. The tool's own
  config file includes it. Manual edits to an owned file are overwritten.

## Supported tools

| Tool      | Theme | Font | When a change takes effect                          |
| :-------- | :---- | :--- | :-------------------------------------------------- |
| alacritty | yes   | yes  | immediately                                         |
| ghostty   | yes   | yes  | immediately (Linux); after a manual reload on macOS |
| helix     | yes   | no   | immediately, in running `hx`                        |
| mitos     | yes   | no   | immediately, in running `ms`                        |
| fish      | yes   | no   | immediately, in shells started after `pj init`      |
| glow      | yes   | no   | next run                                            |
| lsd       | yes   | no   | next run                                            |
| tmux      | yes   | no   | immediately, in the running tmux server             |
| zellij    | yes   | no   | immediately (not tested)                            |
| btop      | yes   | no   | immediately (btop 1.3.1 or later)                   |
| musikcube | yes   | no   | next start of musikcube                             |
| claude    | yes   | no   | immediately (the first change may need a restart)  |

Tools that are not installed are skipped. `claude` is Claude Code.

musikcube writes its whole `settings.json` when it exits. The first theme
change therefore needs musikcube to be closed; `pj` reports an error
while it runs. Later changes only write a theme file and work at any
time.

The built-in theme sets do not cover lsd yet. For fish, `pj` ships a
generated theme per set, `pj-<set>`, with readable autosuggestions and
completion descriptions in both light and dark mode.

## Install

Requires the .NET 10 SDK.

```
dotnet publish src/Padajayanya.Cli -c Release -o ~/.local/share/padajayanya
ln -s ~/.local/share/padajayanya/pj ~/.local/bin/pj
pj completions fish > ~/.config/fish/completions/pj.fish
```

The fish completion script asks `pj` for its candidates on each Tab, so
it does not need to be written again after an update. It completes
commands, theme sets, tool names, native themes and font names.

## First use

`pj init` prepares each tool once. It adds an include line or an owned
file, so that `pj` can change the theme. It does not change how any tool
looks.

```
pj status            # what each tool uses now
pj init --dry-run    # show the setup changes, without writing
pj init              # apply them, after confirmation
```

Run `pj init` again after installing another supported tool. Claude Code
needs no `pj init` step.

## Change the theme of all tools

```
pj theme list                    # all theme sets; * marks the current one
pj theme set gruvbox-dark        # switch all tools to Gruvbox dark
```

Every command that writes files accepts `--dry-run`. It prints each
planned change, with the changed lines of each file, and writes nothing:

```
pj theme set gruvbox-dark --dry-run
```

There are 32 built-in theme sets:

| Family      | Light            | Dark                                                      |
| :---------- | :--------------- | :-------------------------------------------------------- |
| ayu         | ayu-light        | ayu-dark, ayu-mirage                                      |
| catppuccin  | catppuccin-latte | catppuccin-frappe, catppuccin-macchiato, catppuccin-mocha |
| everforest  | everforest-light | everforest-dark                                           |
| github      | github-light     | github-dark                                               |
| gruvbox     | gruvbox-light    | gruvbox-dark                                              |
| nord        | nord-light       | nord                                                      |
| one         | one-light        | one-dark                                                  |
| rose-pine   | rose-pine-dawn   | rose-pine, rose-pine-moon                                 |
| solarized   | solarized-light  | solarized-dark                                            |
| tokyonight  | tokyonight-day   | tokyonight-night, tokyonight-storm                        |
| (dark only) | -                | carbonfox, dracula, kanagawa-dragon, kanagawa-wave        |
| (dark only) | -                | monokai-pro, nightfox, sonokai                            |

## Switch between light and dark

```
pj mode              # show the current mode, and the light and dark sets
pj mode toggle       # switch to the set of the other variant
pj mode light        # switch to the light set
pj mode dark         # switch to the dark set
```

`pj` keeps one light set and one dark set. `pj theme set <set>` stores
the set as the light or dark set, according to its variant. If the set
has a pair, the pair becomes the set of the other variant.

Example:

```
pj theme set catppuccin-mocha    # dark: catppuccin-mocha, light: catppuccin-latte
pj mode toggle                   # now catppuccin-latte
pj theme set dracula             # dark: dracula; light stays catppuccin-latte
pj mode toggle                   # now catppuccin-latte
```

`pj mode` does not change the light or dark setting of the desktop.

## Change the theme of one tool

An override gives one tool a different theme. Overrides stay in place
when the theme set or mode changes, until they are reset.

```
pj theme list --tool helix                # native themes of Helix
pj theme native helix catppuccin_mocha    # Helix uses this theme
pj theme set nord --tool tmux             # tmux uses the nord set
pj theme reset helix                      # Helix follows the theme set again
pj theme reset --all                      # remove all overrides
```

## Change the font

The font applies to Alacritty and Ghostty.

```
pj font list                                          # installed font families
pj font set "JetBrainsMono Nerd Font"                 # all terminals
pj font set "CaskaydiaCove Nerd Font" --tool ghostty  # Ghostty only
```

## Check and repair

`pj status` shows, for each tool, the theme and font in its files, the
values that `pj` wants, and where each wanted value comes from. The
status `differs` means that a file was changed outside `pj`.

```
pj status
pj status --all      # also list tools that are not installed
pj apply             # write the chosen values to all tools again
```

## Command reference

| Command                                | Effect                                               |
| :------------------------------------- | :--------------------------------------------------- |
| `pj status [--all]`                    | Show theme and font per tool, and differences        |
| `pj theme list [--tool <tool>]`        | List theme sets, or the native themes of a tool      |
| `pj theme set <set>`                   | Choose the global theme set                          |
| `pj theme set <set> --tool <tool>`     | Override one tool with a theme set                   |
| `pj theme native <tool> <theme>`       | Override one tool with a native theme                |
| `pj theme reset <tool>`                | Remove the override of one tool                      |
| `pj theme reset --all`                 | Remove all overrides                                 |
| `pj mode [light\|dark\|toggle]`        | Switch to the light or dark set; show both           |
| `pj font list`                         | List installed font families                         |
| `pj font set <family> [--tool <tool>]` | Set the font of all terminals, or of one             |
| `pj apply`                             | Write the chosen values to all tools again           |
| `pj init [--yes]`                      | One-time setup; asks for confirmation unless `--yes` |
| `pj completions fish`                  | Print the fish completion script                     |

Commands that write files print nothing when they succeed, except notes
that need action, such as a restart. Errors are always printed.

- `--verbose` or `-v`: also print each change, the files written, the
  backup folder and the reloads.
- `--dry-run`: print each planned change, with the changed lines of each
  file, and write nothing.

`pj <command> --help` shows the options of a command.

## Your own theme sets

A file `~/.config/padajayanya/themes/<name>.toml` defines a theme set. A
file with the name of a built-in set replaces that set.

```toml
name = "my-dark"
variant = "dark"                 # "light" or "dark"
pair = "everforest-light"        # optional: the set for the other variant

[tools]                          # native theme per tool
alacritty = "gruvbox_dark"
ghostty   = "Gruvbox Dark"
helix     = "gruvbox"
mitos     = "gruvbox"
glow      = "dark"
tmux      = "gruvbox-dark"       # a tmux library theme, see below
claude    = "dark-ansi"
fish      = "nord"
```

A tool without an entry keeps its current theme.

tmux and lsd have no theme names of their own, so `pj` keeps a library of
theme files for them:

- tmux: the built-in files, plus
  `~/.config/padajayanya/library/tmux/<name>.conf`.
- lsd: `~/.config/padajayanya/library/lsd/<name>.yaml`. `pj init` saves
  the existing `colors.yaml` there as `initial`.

## Files

| Path                                         | Content                                          |
| :------------------------------------------- | :----------------------------------------------- |
| `~/.config/padajayanya/state.toml`           | Chosen set, light and dark sets, font, overrides |
| `~/.config/padajayanya/themes/`              | Your own theme sets                              |
| `~/.config/padajayanya/library/`             | tmux and lsd theme files                         |
| `~/.local/state/padajayanya/backups/<time>/` | Copies of files before each change               |

Before `pj` changes an existing file, it copies the file to the backup
folder. To undo a change, copy the file back from there.

`pj` does not write through symbolic links. If a config file is a
symbolic link, for example from a dotfile manager, `pj` reports it and
writes nothing to that file.

## Known limits

- Ghostty: the reload sets the font size of the focused window back to
  the configured size, if it was changed with a key binding.
- Claude Code: the first change sets `"theme": "custom:padajayanya"` in
  `~/.claude/settings.json`. Running sessions may need a restart once.
- zellij: supported but not tested.
- btop, musikcube and fish: for families without a bundled theme, `pj`
  ships generated themes named `pj-<set>`, derived from the Alacritty
  colors. fish always uses the generated theme.
- macOS: the paths are prepared but not tested. Font listing uses
  `fc-list`.

## Development

```
dotnet build
dotnet test
```

`tools/make-theme-sets.py` generates the built-in theme sets and their
tmux files. Add a line to its `SETS` table, and optionally to `PAIRS`,
then run it from the repository root. It checks every native theme name
against the installed tools.
