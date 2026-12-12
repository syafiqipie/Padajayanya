#!/usr/bin/env python3
"""Generate built-in theme sets and their tmux theme files.

For each entry in SETS, this script:

1. Checks every native theme name against `pj theme list --tool <tool>`.
2. Writes src/Padajayanya.Core/BuiltIn/themes/<name>.toml.
3. Writes src/Padajayanya.Core/BuiltIn/tmux/<name>.conf. Its colors are
   derived from the Alacritty theme of the set (alacritty-theme repository,
   in ~/.config/alacritty/alacritty-theme/themes/).
4. For btop and musikcube: uses the theme bundled with the tool when one
   matches the family (BTOP_BUNDLED, MUSIKCUBE_BUNDLED). Otherwise writes a
   theme named pj-<name>, derived from the Alacritty theme in the same way,
   to BuiltIn/btop/ or BuiltIn/musikcube/.

Usage: tools/make-theme-sets.py   (run from the repository root; needs pj on PATH)

The everforest sets are maintained by hand and are not listed in SETS;
their btop and musikcube themes are generated from EXTRA_THEMES.
fish and lsd are not covered (DESIGN.md, section 11, phase 3).
"""

import json
import subprocess
import sys
import tomllib
from pathlib import Path

ALACRITTY_THEMES = Path.home() / ".config/alacritty/alacritty-theme/themes"
OUT = Path("src/Padajayanya.Core/BuiltIn")

# name: (variant, alacritty, ghostty, helix, mitos, glow)
SETS = {
    "catppuccin-latte":     ("light", "catppuccin_latte",     "Catppuccin Latte",       "catppuccin_latte",     "catppuccin_latte",     "light"),
    "catppuccin-frappe":    ("dark",  "catppuccin_frappe",    "Catppuccin Frappe",      "catppuccin_frappe",    "catppuccin_frappe",    "dark"),
    "catppuccin-macchiato": ("dark",  "catppuccin_macchiato", "Catppuccin Macchiato",   "catppuccin_macchiato", "catppuccin_macchiato", "dark"),
    "catppuccin-mocha":     ("dark",  "catppuccin_mocha",     "Catppuccin Mocha",       "catppuccin_mocha",     "catppuccin_mocha",     "dark"),
    "gruvbox-dark":         ("dark",  "gruvbox_dark",         "Gruvbox Dark",           "gruvbox",              "gruvbox",              "dark"),
    "gruvbox-light":        ("light", "gruvbox_light",        "Gruvbox Light",          "gruvbox_light",        "gruvbox_light",        "light"),
    "tokyonight-night":     ("dark",  "tokyo_night",          "TokyoNight Night",       "tokyonight",           "tokyonight",           "tokyo-night"),
    "tokyonight-storm":     ("dark",  "tokyo_night_storm",    "TokyoNight Storm",       "tokyonight_storm",     "tokyonight_storm",     "tokyo-night"),
    "tokyonight-day":       ("light", "tokyo_night_light",    "TokyoNight Day",         "tokyonight_day",       "tokyonight_day",       "light"),
    "dracula":              ("dark",  "dracula",              "Dracula",                "dracula",              "dracula",              "dracula"),
    "nord":                 ("dark",  "nord",                 "Nord",                   "nord",                 "nord",                 "dark"),
    "nord-light":           ("light", "nord_light",           "Nord Light",             "nord_light",           "nord_light",           "light"),
    "solarized-dark":       ("dark",  "solarized_dark",       "iTerm2 Solarized Dark",  "solarized_dark",       "solarized_dark",       "dark"),
    "solarized-light":      ("light", "solarized_light",      "iTerm2 Solarized Light", "solarized_light",      "solarized_light",      "light"),
    "rose-pine":            ("dark",  "rose_pine",            "Rose Pine",              "rose_pine",            "rose_pine",            "dark"),
    "rose-pine-moon":       ("dark",  "rose_pine_moon",       "Rose Pine Moon",         "rose_pine_moon",       "rose_pine_moon",       "dark"),
    "rose-pine-dawn":       ("light", "rose_pine_dawn",       "Rose Pine Dawn",         "rose_pine_dawn",       "rose_pine_dawn",       "light"),
    "kanagawa-wave":        ("dark",  "kanagawa_wave",        "Kanagawa Wave",          "kanagawa",             "kanagawa",             "dark"),
    "kanagawa-dragon":      ("dark",  "kanagawa_dragon",      "Kanagawa Dragon",        "kanagawa-dragon",      "kanagawa-dragon",      "dark"),
    "one-dark":             ("dark",  "one_dark",             "Atom One Dark",          "onedark",              "onedark",              "dark"),
    "one-light":            ("light", "one_light",            "Atom One Light",         "onelight",             "onelight",             "light"),
    "github-dark":          ("dark",  "github_dark",          "GitHub Dark",            "github_dark",          "github_dark",          "dark"),
    "github-light":         ("light", "github_light",         "GitHub Light Default",   "github_light",         "github_light",         "light"),
    "ayu-dark":             ("dark",  "ayu_dark",             "Ayu",                    "ayu_dark",             "ayu_dark",             "dark"),
    "ayu-mirage":           ("dark",  "ayu_mirage",           "Ayu Mirage",             "ayu_mirage",           "ayu_mirage",           "dark"),
    "ayu-light":            ("light", "ayu_light",            "Ayu Light",              "ayu_light",            "ayu_light",            "light"),
    "nightfox":             ("dark",  "nightfox",             "Nightfox",               "nightfox",             "nightfox",             "dark"),
    "carbonfox":            ("dark",  "carbonfox",            "Carbonfox",              "carbonfox",            "carbonfox",            "dark"),
    "monokai-pro":          ("dark",  "monokai_pro",          "Monokai Pro",            "monokai_pro",          "monokai_pro",          "dark"),
    "sonokai":              ("dark",  "sonokai",              "Sonokai",                "sonokai",              "sonokai",              "dark"),
}

# The set of the other variant that `pj mode` switches to. Sets without an
# entry have no counterpart in all four terminal and editor tools.
PAIRS = {
    "catppuccin-latte": "catppuccin-mocha",
    "catppuccin-frappe": "catppuccin-latte",
    "catppuccin-macchiato": "catppuccin-latte",
    "catppuccin-mocha": "catppuccin-latte",
    "gruvbox-dark": "gruvbox-light",
    "gruvbox-light": "gruvbox-dark",
    "tokyonight-night": "tokyonight-day",
    "tokyonight-storm": "tokyonight-day",
    "tokyonight-day": "tokyonight-night",
    "nord": "nord-light",
    "nord-light": "nord",
    "solarized-dark": "solarized-light",
    "solarized-light": "solarized-dark",
    "rose-pine": "rose-pine-dawn",
    "rose-pine-moon": "rose-pine-dawn",
    "rose-pine-dawn": "rose-pine",
    "one-dark": "one-light",
    "one-light": "one-dark",
    "github-dark": "github-light",
    "github-light": "github-dark",
    "ayu-dark": "ayu-light",
    "ayu-mirage": "ayu-light",
    "ayu-light": "ayu-dark",
}

# Themes bundled with btop and musikcube that match a family.
BTOP_BUNDLED = {
    "gruvbox-dark": "gruvbox_dark",
    "gruvbox-light": "gruvbox_light",
    "tokyonight-night": "tokyo-night",
    "tokyonight-storm": "tokyo-storm",
    "dracula": "dracula",
    "nord": "nord",
    "solarized-dark": "solarized_dark",
    "solarized-light": "solarized_light",
    "kanagawa-wave": "kanagawa-wave",
    "kanagawa-dragon": "kanagawa-dragon",
    "one-dark": "onedark",
    "ayu-dark": "ayu",
}
MUSIKCUBE_BUNDLED = {
    "gruvbox-dark": "gruvbox dark",
    "solarized-dark": "solarized dark",
    "solarized-light": "solarized light",
}

# Hand-maintained sets that still need generated btop or musikcube themes:
# name: (alacritty theme, generate btop, generate musikcube)
EXTRA_THEMES = {
    "everforest-light": ("everforest_light", False, True),
    "everforest-dark": ("everforest_dark", False, True),
}

TOOLS = ["alacritty", "ghostty", "helix", "mitos", "glow"]


def native_themes(tool):
    out = subprocess.run(["pj", "theme", "list", "--tool", tool], capture_output=True, text=True, check=True).stdout
    return {line[2:] for line in out.splitlines() if line.strip()}


def mix(a, b, amount):
    """Color between a and b; amount 0 gives a, 1 gives b."""
    ca = [int(a[i:i + 2], 16) for i in (1, 3, 5)]
    cb = [int(b[i:i + 2], 16) for i in (1, 3, 5)]
    return "#" + "".join(f"{round(x + (y - x) * amount):02x}" for x, y in zip(ca, cb))


def palette(alacritty):
    """Background, foreground and the six normal accent colors of an Alacritty theme."""
    colors = tomllib.loads((ALACRITTY_THEMES / f"{alacritty}.toml").read_text())["colors"]
    fix = lambda c: c.replace("0x", "#").lower()
    result = {"bg": fix(colors["primary"]["background"]), "fg": fix(colors["primary"]["foreground"])}
    for name in ["red", "green", "yellow", "blue", "magenta", "cyan"]:
        result[name] = fix(colors["normal"][name])
    result["surface1"] = mix(result["bg"], result["fg"], 0.12)
    result["surface2"] = mix(result["bg"], result["fg"], 0.25)
    result["muted"] = mix(result["bg"], result["fg"], 0.50)
    return result


def xterm_index(color):
    """Nearest color of the xterm 256-color palette, from the fixed part (16 to 255)."""
    levels = [0, 95, 135, 175, 215, 255]
    candidates = {16 + 36 * r + 6 * g + b: (levels[r], levels[g], levels[b])
                  for r in range(6) for g in range(6) for b in range(6)}
    candidates.update({232 + i: (8 + 10 * i,) * 3 for i in range(24)})
    rgb = [int(color[i:i + 2], 16) for i in (1, 3, 5)]
    return min(candidates, key=lambda k: sum((x - y) ** 2 for x, y in zip(rgb, candidates[k])))


def btop_theme(name, alacritty):
    p = palette(alacritty)
    keys = {
        "main_bg": "bg", "main_fg": "fg", "title": "fg", "hi_fg": "red",
        "selected_bg": "surface2", "selected_fg": "yellow", "inactive_fg": "muted",
        "graph_text": "fg", "meter_bg": "surface2", "proc_misc": "green",
        "cpu_box": "surface2", "mem_box": "surface2", "net_box": "surface2", "proc_box": "surface2",
        "div_line": "surface2",
    }
    gradients = {
        "temp": ("green", "yellow", "red"), "cpu": ("green", "yellow", "red"),
        "free": ("red", "yellow", "green"), "cached": ("blue", "cyan", "green"),
        "available": ("red", "yellow", "green"), "used": ("green", "yellow", "red"),
        "download": ("green", "cyan", "blue"), "upload": ("yellow", "magenta", "red"),
        "process": ("green", "magenta", "red"),
    }
    lines = [f"# {name}: generated by tools/make-theme-sets.py from the alacritty theme {alacritty}"]
    lines += [f'theme[{key}]="{p[role]}"' for key, role in keys.items()]
    for prefix, (start, middle, end) in gradients.items():
        lines += [f'theme[{prefix}_start]="{p[start]}"', f'theme[{prefix}_mid]="{p[middle]}"', f'theme[{prefix}_end]="{p[end]}"']
    return "\n".join(lines) + "\n"


def musikcube_theme(name, alacritty):
    p = palette(alacritty)
    roles = {
        "background": "bg", "foreground": "fg",
        "frame_focused": "red", "frame_important": "blue",
        "text_focused": "red", "text_active": "green", "text_disabled": "muted", "text_hidden": "surface1",
        "text_warning": "yellow", "text_error": "red",
        "overlay_background": "surface2", "overlay_foreground": "fg", "overlay_border": "blue",
        "overlay_focused_border": "red", "overlay_focused_text": "red",
        "shortcuts_background": "surface2", "shortcuts_foreground": "fg",
        "shortcuts_background_focused": "red", "shortcuts_foreground_focused": "bg",
        "button_background_normal": "fg", "button_foreground_normal": "bg",
        "button_background_active": "green", "button_foreground_active": "bg",
        "header_background": "bg", "header_foreground": "muted",
        "footer_background": "magenta", "footer_foreground": "bg",
        "banner_background": "blue", "banner_foreground": "bg",
        "list_header_background": "surface1", "list_header_foreground": "yellow",
        "list_header_highlighted_background": "yellow", "list_header_highlighted_foreground": "bg",
        "list_item_highlighted_background": "green", "list_item_highlighted_foreground": "bg",
        "list_item_active_background": "blue", "list_item_active_foreground": "bg",
        "list_item_active_highlighted_background": "cyan", "list_item_active_highlighted_foreground": "bg",
    }
    colors = {key: {"hex": p[role], "palette": xterm_index(p[role])} for key, role in roles.items()}
    return json.dumps({"name": f"pj-{name}", "schemaVersion": 1, "colors": colors}, indent=2) + "\n"


def tmux_conf(name, alacritty):
    p = palette(alacritty)
    bg, fg, green, blue = p["bg"], p["fg"], p["green"], p["blue"]
    bar = mix(bg, fg, 0.10)
    line = mix(bg, fg, 0.22)
    muted = mix(bg, fg, 0.55)
    return f"""# {name}: generated by tools/make-theme-sets.py from the alacritty theme {alacritty}
set -g status-style "bg={bar},fg={fg}"
set -g message-style "bg={bar},fg={fg}"
set -g message-command-style "bg={bar},fg={fg}"
set -g mode-style "bg={line},fg={fg}"
set -g pane-border-style "fg={line}"
set -g pane-active-border-style "fg={green}"
setw -g window-status-style "fg={muted}"
setw -g window-status-current-style "bold,fg={blue}"
set -g display-panes-colour "{muted}"
set -g display-panes-active-colour "{green}"
setw -g clock-mode-colour "{green}"
"""


def main():
    available = {tool: native_themes(tool) for tool in TOOLS + ["btop", "musikcube"]}
    missing = [
        f"{name}: {tool} has no theme '{theme}'"
        for name, (_, *themes) in SETS.items()
        for tool, theme in zip(TOOLS, themes)
        if theme not in available[tool]
    ]
    missing += [
        f"{name}: pair '{pair}' is not a set of the other variant"
        for name, pair in PAIRS.items()
        if name not in SETS or pair not in SETS or SETS[pair][0] == SETS[name][0]
    ]
    missing += [f"{name}: btop has no theme '{t}'" for name, t in BTOP_BUNDLED.items() if t not in available["btop"]]
    missing += [f"{name}: musikcube has no theme '{t}'" for name, t in MUSIKCUBE_BUNDLED.items() if t not in available["musikcube"]]
    if missing:
        sys.exit("\n".join(missing))

    for kind in ["btop", "musikcube"]:
        for old in (OUT / kind).glob("pj-*"):
            old.unlink()

    def write_generated(name, alacritty, btop, musikcube):
        if btop:
            (OUT / "btop" / f"pj-{name}.theme").write_text(btop_theme(name, alacritty))
        if musikcube:
            (OUT / "musikcube" / f"pj-{name}.json").write_text(musikcube_theme(name, alacritty))

    for name, (alacritty, btop, musikcube) in EXTRA_THEMES.items():
        write_generated(name, alacritty, btop, musikcube)

    for name, (variant, alacritty, ghostty, helix, mitos, glow) in SETS.items():
        btop = BTOP_BUNDLED.get(name, f"pj-{name}")
        musikcube = MUSIKCUBE_BUNDLED.get(name, f"pj-{name}")
        write_generated(name, alacritty, name not in BTOP_BUNDLED, name not in MUSIKCUBE_BUNDLED)
        (OUT / "themes" / f"{name}.toml").write_text(
            f'name = "{name}"\n'
            f'variant = "{variant}"\n'
            + (f'pair = "{PAIRS[name]}"\n' if name in PAIRS else "")
            + f"\n"
            f"[tools]\n"
            f'alacritty = "{alacritty}"\n'
            f'ghostty   = "{ghostty}"\n'
            f'helix     = "{helix}"\n'
            f'mitos     = "{mitos}"\n'
            f'glow      = "{glow}"\n'
            f'tmux      = "{name}"\n'
            f'btop      = "{btop}"\n'
            f'musikcube = "{musikcube}"\n'
            f'claude    = "{variant}-ansi"\n'
        )
        (OUT / "tmux" / f"{name}.conf").write_text(tmux_conf(name, alacritty))

    print(f"wrote {len(SETS)} theme sets")


main()
