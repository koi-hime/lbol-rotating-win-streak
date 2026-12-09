# Requests

- the player should be able to choose which character they want to start their rotating streak with; it should not be hard locked to the order of the characters in the config.
- when starting a run, the right column should have its text wrap inside its column; it shouldn't run off the edge.
  [running off the edge](../Koihime.LBoLModUtilities//UI/examples/1140150_20261206053026_1.png)
  - also if an active streak is going on for the save profile, and the pending run to start isn't in streak mode, ask the player if they wish to do streak mode instead.
  - a streak should also be allowed to be ended manually at will without needing to fail a run
- When picking next loadout on same character, shouldn't able to pick the same loadout on the selection
  - instead, the game should just pick the other loadout automatically and start with the same run settings that started the streak
  - make it smooth as possible, less user interactions to start; there should just be one confirmationt screen to start the next run on the streak
- Win streak mode should have question setting for if it is a Perfect resolution win streak or not; losing at Seija is a standard win, not perfect win.
- When the run is lost, do *not* set the next RNG roll until the start of the next run; we don't actually need the rng rolled to the next number until a new run starts.
  - this is so other mods like alice in 5 hours (ui/qol mod) can still use the same rng seed to restart the battle that was just lost; we don't want to break mod compatibility with other mods
  - so make sure we aren't advancing rng rolls unless actually needed to do so.

## Resolved

- The initial rotating run can start from any currently selected roster character.
- Customized message-dialog columns explicitly use normal word wrapping.
- Starting an eligible normal run while a profile has streak progress asks whether to count it as a rotating run.
- The rotating button offers a second confirmation to end and clear a streak manually.
- After a loadout win, the only uncleared loadout is selected automatically. The next-run confirmation restores the previous Fate, difficulty, game mode, puzzle flags, and Jade Boxes, then starts the run.
- The optional **Require Perfect resolution** setting makes only a True End count as a streak win; a normal ending, including losing at Seija, ends the perfect-resolution streak.
- Loss handling does not generate or advance a run seed. LBoL obtains the next run's seed only when the next run starts.
