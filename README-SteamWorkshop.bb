[h1]Rotating Win Streak[/h1]

A new Lost Branch of Legend game mode that tracks your win streak while rotating through an ordered roster of characters.

Each character must be cleared with both Type A and Type B loadouts before the rotation advances. How long can you keep the streak alive?

[hr]

[h2]How It Works[/h2]

[list] [*][b]Vanilla Roster:[/b] Reimu, Marisa, Sakuya, Cirno, and Koishi. [*][b]Custom Roster:[/b] Use your own ordered list of character IDs, including characters from installed character mods. [*][b]Automatic Rotation:[/b] Start with any character in your configured roster. Once a character is selected, the mode automatically targets the next required character. [*][b]Two Loadouts Required:[/b] Every character must win with both Type A and Type B. You can clear them in either order. [*][b]Automatic Loadout Selection:[/b] Once one loadout has been cleared, the next confirmation automatically selects the remaining uncleared loadout. [/list]

[h2]Starting a Streak[/h2]

[list] [*]Select any character in your configured roster. [*]Press the green [b]Rotating Win Streak[/b] button. [*]Review the confirmation dialog, which displays both streak counters, cleared characters, and the next required character. [*]Confirm to begin your run. [/list]

The initial confirmation continues into the normal character, type, and difficulty selection process.

After a victory, use [b]Continue Rotation[/b] to move directly to the next required character and loadout.

Your previous run's Fate, difficulty, game mode, puzzle flags, and Jade Box choices are carried over automatically.

[h2]Streak Rules[/h2]

There are two separate streak counters:

[list] [*][b]Restart-Tolerant Streak:[/b] Continues even when a counted restart occurs. [*][b]No-Restart Streak:[/b] Resets whenever a counted restart occurs. [/list]

Additional rules:

[list] [*]A normal run loss resets both streak counters and all cleared loadouts. [*]Wins count as unique character/loadout clears. [*]After clearing one loadout, the other becomes mandatory before rotation advances. [*]A normal run started while streak progress exists will ask whether it should count as part of the rotation. [*]After a loss, acknowledge the notice and use the normal character selection controls to choose who starts the next streak. [*]Canceling an active streak requires confirmation before its progress is cleared. [/list]

[h2]Perfect Resolution Requirement[/h2]

An optional [b]Require Perfect Resolution[/b] setting determines whether a True End is required for a victory to count.

[list] [*][b]Enabled:[/b] Only a True End counts as a win. [*][b]Disabled:[/b] Normal victory endings also count. [/list]

When enabled, a normal ending, including losing at Seija, ends the streak.

[h2]In-Game Features[/h2]

[list] [*][b]Streak Overlay:[/b] Displays both streak counters, fully cleared characters, cleared loadouts, current Fate mode, and the next required character/loadout. [*][b]Confirmation Dialog:[/b] Review your progress and upcoming run before starting. [*][b]Continue Rotation:[/b] Skip the vanilla results flow and proceed directly to the next required run after a victory. [*][b]Loss Notification:[/b] Identifies the character whose run ended and directs you back to vanilla character selection. [*][b]Localized Rules Summary:[/b] Puzzle flag and Jade Box names use localized game names, with each rules section displayed on separate lines. [/list]

[hr]

[h2]Configuration[/h2]

Configuration is available through the Entity Sideloader [b]Mod Configuration[/b] screen.

[h3]Roster Settings[/h3]

[b]RosterMode[/b]

[list] [*][b]Vanilla:[/b] Uses the default five-character roster. [*][b]Custom:[/b] Uses the character IDs specified in CharacterIds. [/list]

[b]CharacterIds[/b]

Enter an ordered, comma-separated list of character IDs.

Custom character IDs from installed character mods are supported.

The custom text field remains available when Vanilla is selected, but its contents are ignored.

[b]RequirePerfectResolution[/b]

Controls whether a True End is required for a victory to count.

[h3]Configuration File[/h3]

Settings are also available in:

[code]BepInEx/config/koihime.lbol.rotatingwinstreak.cfg[/code]

[b]Debugging[/b]

Enable [b]EnableDevLogging[/b] under the Debugging section to enable routine info-level logging. Warnings and errors are always logged.

[hr]

[h2]Progress & Save Data[/h2]

[b]Profile-Specific Progress[/b]

Streak progress is stored separately for each LBoL game profile. Profiles are identified by their save slot and creation timestamp, so renaming a profile will not detach its streak progress.

[list] [*]The first profile selected after this update receives the existing shared streak once. [*]Other profiles start with independent progress. [*]Roster settings remain shared across profiles. [*]Changing the effective roster resets progress for the currently selected profile. [/list]

[b]Important: Progress is not stored in Steam Cloud saves.[/b]

All progress is saved locally in the mod's BepInEx configuration file.

[h3]Progress Reset Conditions[/h3]

The following changes reset streak progress:

[list] [*]Changing the effective character roster. [*]Starting with a different Fate mode. [*]Changing difficulty or game mode. [*]Changing puzzle flags. [*]Changing Jade Box selections. [*]Losing a run. [/list]

When run rules change, the previous rules are restored for the next streak run, and the confirmation dialog warns you about the changes.

The first launch with the two-loadout progress format also resets any previous streak once, since the old format did not track individual loadout clears.

Internal progress fields are stored in the local configuration file but hidden from the in-game settings screen.

[hr]

[h2]Restart Tracking Details[/h2]

The mod uses the game's [code]ReloadTimes[/code] counter to track counted restarts.

[list] [*]A station re-entry counts as a restart only if at least one LBoL RNG stream has advanced since the station checkpoint. [*]Resuming a suspended run does not count as a restart. [*]A counted restart resets only the no-restart streak. [*]A run loss resets both streaks and all shared rotation progress. [/list]

Recording a loss does not generate or advance a new run seed. LBoL creates the next seed only when a new run actually starts.

[hr]

[h2]Additional Notes[/h2]

[list] [*]Roster settings are shared across profiles, but streak progress is profile-specific. [*]Progress is stored locally and is not included in Steam Cloud saves. [*]Changing the effective roster resets the current profile's progress to prevent saved progress from referencing a different rotation. [/list]
