# Rotating Win Streak

A Lost Branch of Legend mode that tracks a persistent win streak and cycles through an ordered roster of characters.

## How it works

- **Vanilla** mode uses Reimu, Marisa, Sakuya, Cirno, and Koishi.
- **Custom** mode uses the character IDs entered in the custom roster setting, including IDs from installed character mods.
- To start a new streak, select any character in the configured roster and use the green **Rotating Win Streak** button. During an active streak, the button targets the next required character.
- Use the button's confirmation dialog to review both streak counters, characters cleared, and the next character before starting. Canceling an active streak prompts for confirmation before clearing its progress.
- The initial run confirmation continues into the normal character, type, and difficulty setup. After a win, **Continue Rotation** plus one confirmation starts the next run directly with the previous run's Fate, difficulty, game mode, puzzle flags, and Jade Box choices.
- Each character requires a win with both Type A and Type B loadouts. You may clear them in either order; after one loadout wins, the other is required before the rotation advances.
- After one loadout wins, the next streak confirmation selects the character's only uncleared loadout automatically. A normal run started while this profile has streak progress prompts whether to count it as a rotating run.
- The **restart-tolerant streak** continues when a counted restart occurs. The **no-restart streak** resets on a counted restart. A normal run loss resets both counters and all cleared loadouts.
- **Require Perfect resolution** is an optional, opt-out setting. When enabled, only a True End counts as a win; a normal ending, including losing at Seija, ends the streak.
- Wins count unique loadout clears. The follow-up choices let you restart with the first roster character's Type A, retry the failed character and type, or choose the next roster character and its type.
- After a rotating-mode win, **Continue Rotation** on the results screen closes the vanilla results flow and opens one confirmation for the next required character/loadout. Confirming it starts the run without another character or difficulty confirmation.
- The loss-choice dialogs show the failed character's defeated stand; the next-character choice and challenge confirmation show the relevant character's stand portrait.
- If you defer the loss choice, click the rotating streak button to reopen it.
- The in-run overlay shows both streak counters, fully cleared characters, cleared loadouts, the current Fate mode, and the next required character/loadout.

## Configuration and saved progress

Use `RosterMode` in the Entity Sideloader **Mod Configuration** screen to choose **Vanilla** or **Custom**. In Custom mode, enter the ordered character IDs in `CharacterIds`, separated by commas. The custom text field remains available while Vanilla is selected but is ignored in that mode. `RequirePerfectResolution` controls whether a True End is required to count a win. The same settings are in `BepInEx/config/koihime.lbol.rotatingwinstreak.cfg`. Set `EnableDevLogging` under **Debugging** to enable routine info-level logs; warnings and errors are always logged. Changing the effective roster resets the streak so saved progress cannot point at a different rotation. Starting with a different Fate mode, difficulty, game mode, puzzle flags, or Jade Box selection also resets both counters and shared rotation progress; the previous rules are restored for the next streak run and the confirmation warns about changes. The first launch with the two-loadout progress format resets any previous streak once, because the old format did not record which loadout was cleared. Internal progress fields remain in the local config file but are hidden from the in-game settings screen.

The game's `ReloadTimes` counter is incremented for a station re-entry only when at least one LBoL RNG stream advanced since the station checkpoint. Resuming a suspended run does not increment it. A counted restart resets only the no-restart streak; a run loss resets both streaks and the shared rotation. The mod does not roll or advance a new run seed when recording a loss; the next seed is created by LBoL only when a new run actually starts.

Streak progress is stored separately for each LBoL game profile, keyed by its save slot and creation timestamp so renaming a profile does not detach its streak. The first profile selected after this update receives the existing shared streak once; other profiles start with independent progress. Roster settings remain shared across profiles, and changing the effective roster resets progress for the profile currently in use. Data remains in the mod's local BepInEx config and is not part of Steam Cloud saves.

**HIGH PRIORITY TODO:** After per-profile behavior is verified in-game, migrate the current plain-text progress entries to a versioned encrypted/authenticated blob. This is intended to discourage casual text-editor changes, not provide tamper-proof security against someone who controls the client.

## Build

Build the solution with the project's `Directory.Build.props.user` configured for the local LBoL installation. The generic Linux scripts resolve their project root relative to the script directory, detect the single root-level `.csproj`, and use a same-name `.slnx` or `.sln` for builds when available. Pass `--name ProjectName` to select a different root-level project, for example `bash scripts/linux/build.sh --name MyMod` or `bash scripts/linux/deploy.sh scriptengine --name MyMod`.

The project uses Krafs.Publicizer's `Unsafe` and `IgnoresAccessChecksTo` runtime strategies for LBoL's Unity/Mono runtime.

ScriptEngine deployment reads `Dependencies` from `modinfo.json` and recursively deploys matching local projects found under `LBOLModdingWorkspace` before the selected mod. To deploy the mod and its matching local dependencies to the regular LBoL `Mods` folder, run `bash scripts/linux/deploy.sh modfolder --with-dependencies` or use the matching VS Code task. A plain `modfolder` deployment still deploys only the selected project. Dependencies without a matching local project are reported and must be installed separately, such as through the Workshop. Deployment replaces only each target mod's own folder.

The reusable helpers are in [Koihime.LBoLModUtilities](../Koihime.LBoLModUtilities/README.md). The mod references the library project for compilation and requires the separately installed library plugin at runtime.

VS Code tasks are available for building, watching, deploying, and publishing.
