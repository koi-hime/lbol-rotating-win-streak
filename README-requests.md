# Resolved

- Increased the horizontal space between customized dialog columns. Puzzle flags and Jade Boxes now display localized names, with each rules section on a separate line.
- After a streak loss, the notice explains that the player can choose any character through vanilla character selection before starting a new streak.
- After a character win and the `Continue Rotation` button is clicked, the `Confirm` button should be clickable; there might be a flag not set for the character selected that is prevent the confirm button from being clicked on. Log is attached, probably something wrong with the `TryPromptForRotatingMode` method; i never saw this prompt appear when it was suppose to after confirming that i want to start another run with next loadout right after a run clear.

## Pending

- when true ending is set for the streak config, and only a standard ending is reached, the dialog display for it need to be adjusted; the text is disappaered for some reason.
- this is also when a run is abandoned as well?
