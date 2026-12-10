# Padajayanya

`pj` shows and changes the color theme and font of terminal tools from one
place: Alacritty, Ghostty, Helix, mitos, fish, glow, lsd, tmux and zellij.

See `DESIGN.md` for the design.

## Build and test

Requires the .NET 10 SDK.

```
dotnet build
dotnet test
```

## Install

```
dotnet publish src/Padajayanya.Cli -c Release -o ~/.local/share/padajayanya
ln -s ~/.local/share/padajayanya/pj ~/.local/bin/pj
pj completions fish > ~/.config/fish/completions/pj.fish
```

The fish completion script calls `pj` for its candidates, so it does not
need to be written again after an update.

## First use

```
pj status            # what each tool uses now
pj init --dry-run    # the one-time setup changes, without writing
pj init              # apply them, after confirmation
pj theme list
pj theme set everforest-dark --dry-run
pj theme set everforest-dark
```

Every changed file is first copied to
`~/.local/state/padajayanya/backups/<timestamp>/`.
