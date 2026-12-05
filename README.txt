Quadrillion Carrots - Price Patcher
====================================

WHAT THIS IS
A tiny patcher for the game "Quadrillion Carrots" that multiplies what
every carrot sale pays. Pick a scale from x2 to x128, click Apply, and
the change is permanent (until you change it again or click Undo).

REQUIREMENTS
- Windows 10 or 11 (no installs needed)
- The game "Quadrillion Carrots"

HOW TO USE
1. Copy "Quadrillion Carrots Patcher.exe" into the game's install
   folder (the one that contains GameAssembly.dll).
2. Make sure the game is NOT running.
3. Double-click the exe, pick a scale (x2 ... x128), click Apply.
4. Start the game and sell carrots.

UNDO
Click Undo to restore the original GameAssembly.dll. A backup
(GameAssembly.dll.bak) is created automatically the first time you
patch. Keep it if you think you might want to undo.

NOTES
- The patcher refuses to patch while the game is running.
- Only the carrot sell price is touched; nothing else changes.
- A game update may change the game's internals; the patcher detects
  that and refuses rather than breaking anything.
- This is an unofficial fan tool for your own copy of the game. Use it
  at your own risk; the game's developers are not involved.

SOURCE
The full C# source, the icon and the build script are in the "source"
folder. The exe builds with the C# compiler that ships with Windows,
no installs needed. See the GitHub repository for details.
