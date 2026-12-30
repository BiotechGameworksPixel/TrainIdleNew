# People at the stations and the horn: swapping the art

Everything here is a placeholder drawn by Claude.

- **Draw over a PNG** in this folder: the game uses it at once. Any size works, feet at the bottom edge, facing right.
  `<Name>_Walk_0..3.png` is one round of steps (0 and 2 = legs apart, 1 and 3 = legs together).
- **Other or more people:** `Data/StationCrowd.asset` ▸ Passengers and Porters. Any number of frames, and how often each one turns up.
  The same asset sets how many people a wagon gets, how fast they walk and where.
- **Horn button:** `Art/UINew/Extras/Horn_*.png` (36 x 10, the word is a text on top), or the slots Horn Button and Horn Ready in `Data/UiTheme.asset`.
- **Horn sounds:** `Audio/Horn_Steam.wav`, `Horn_Diesel.wav`, `Horn_Electric.wav`. Which locomotive has which: Train Set ▸ Horn, or Horn on a locomotive for its own.
