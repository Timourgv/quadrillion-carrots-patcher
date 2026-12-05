# Quadrillion Carrots Patcher

A tiny Windows tool for the game *Quadrillion Carrots* that multiplies what
every carrot sale pays. Pick a scale from **x2 to x128**, click Apply, and the
game pays that much from then on - until you change it again or click Undo.

> **Unofficial fan tool.** Not affiliated with or endorsed by the game's
> developer. It patches your own copy of the game, at your own risk, and
> requires a legally owned copy of the game.

## Download

Grab `QuadrillionCarrotsPatcher-v1.0.zip` from
[Releases](../../releases), unzip it, and copy
`Quadrillion Carrots Patcher.exe` into the game's install folder - the folder
that contains `GameAssembly.dll`.

## Usage

1. Make sure the game is not running (the patcher checks and refuses
   otherwise).
2. Double-click the exe, pick a scale (x2 ... x128), click **Apply**.
3. Start the game and sell carrots.
4. **Undo** restores the original game file at any time. A
   `GameAssembly.dll.bak` backup is created automatically on first use -
   keep it.

## How it works

The tool patches two spots in the game's compiled code: the constant that
initializes the carrot sell price, and an upgrade hook that would otherwise
overwrite it at startup. The scale is written as an exponent shift on the
price float, so every value from x2 to x128 is a one-line change, and the
patcher detects any already-installed scale so you can switch freely. If the
game's code does not match the expected patterns (for example after a game
update), the patcher refuses instead of writing anything.

## Building from source

No SDK, no Visual Studio needed. The build script uses the C# compiler that
ships with every Windows 10/11 machine.

1. Clone or download this repository.
2. Double-click `Build Patcher Exe.bat`.

If `carrot.ico` is present it is embedded as the exe and window icon;
otherwise the build still succeeds without it.

## Warnings

- This is an unofficial mod tool. The MIT license covers the tool's own code
  only, not the game.
- Do not distribute patched game files (for example your own
  `GameAssembly.dll` or its `.bak` backup) - share this tool instead.
- A game update may change the game's internals. The patcher detects a
  mismatch and refuses to patch rather than corrupting anything.
- Windows 10/11 only (.NET Framework 4.x, preinstalled).

## License

MIT - see [LICENSE](LICENSE).
