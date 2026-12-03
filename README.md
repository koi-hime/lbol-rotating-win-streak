# Rotating Win Streak

A Lost Branch of Legend mode that tracks a persistent win streak and cycles through an ordered roster of characters.

## How it works

- The default roster is Reimu, Marisa, Sakuya, Cirno, and Koishi.
- Use the green **Rotating Win Streak** button on the character selection screen to review the current wins, characters cleared, and next character before starting.
- The game continues through its normal character type and difficulty setup.
- A win advances to the next roster character. Completing the roster wraps back to its first character.
- A loss resets wins and cleared characters. The follow-up choices let you restart as Reimu A, retry the failed character and type, or choose the next roster character and its type.
- If you defer the loss choice, click the rotating streak button to reopen it.
- The in-run overlay shows the current streak, the character being played, and the next character after a win.

## Configuration and saved progress

Edit `CharacterIds` in the Entity Sideloader **Mod Configuration** screen, or in `BepInEx/config/koihime.lbol.rotatingwinstreak.cfg`, to set the ordered roster. Enter the character IDs used by the installed character mods, separated by commas. Changing the roster resets the streak so the saved progress cannot point at a different rotation. Internal progress fields remain in the local config file but are hidden from the in-game settings screen.

Progress is stored alongside the mod's BepInEx config on the local installation. It is not part of Steam Cloud saves.

## Build

Build `RotatingWinStreak.slnx` with the project's `Directory.Build.props.user` configured for the local LBoL installation. VS Code tasks are available for building, watching, deploying, and publishing.
