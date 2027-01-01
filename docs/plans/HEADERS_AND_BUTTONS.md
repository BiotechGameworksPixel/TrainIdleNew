# Bigger headers and different button types

Status: started and paused on 2027-01-01. Nothing of it is in the game.

Sarp: "Need to make the headers of the other things significant as well, as they are small and not that eyecatching atm." and "Need some different button types as all the buttons being the same doesn't work as much."

The finished drafts (button pictures and changed scripts) are in `Backups/Started_headers_buttons_2027-01-01`. Look at `newbuttons.png` there first. `edit.py` makes the script changes again, `art.py` draws the pictures. Nothing was compiled or seen in the game yet.

## Buttons (our proposal)

| Role | Look |
|---|---|
| Buy | Sarp's yellow, unchanged |
| A window's main action | the big orange one, unchanged |
| Everyday | Sarp's new light row (Buttons_12 to 14) with a dark label, instead of mauve |
| Opens another window | blue, pointed like a signpost |
| Sell, retire, cancel | red with cut corners, like a stop sign |
| Tab of a window | like a folder's tab; the open one is light with an orange edge |
| Filter, choice, switch | round ends; green when it is on |

## Headers (our proposal)

- Window titles and section headings in the size of the event window's title (1.334), headings with a thin copper line under them. The narrow column of the Research window takes 1.067.
- Names on rows and train cards from 0.8 to 1.067. The settings rows stay as they are. Check the Contracts first: long names may not fit.

## What is left

1. Put the drafts back, unless the files have changed since; then make the same changes by hand.
2. Use the Tab and Choice styles in Inventory, Research, the auto-store button (the Profile and the route window are in the draft).
3. Small builder methods that change the existing prefabs and the theme's slots, without a rebuild. `EnsureTheme` only fills empty slots, so `buttonNeutral` and `buttonOpen` must be set to the new pictures.
4. The Shop's prefab and scripts belong to the Shop redesign: give it the styles to use.
5. Compile, a quick look at 190% and 100%, then the docs.
