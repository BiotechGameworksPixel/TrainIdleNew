# Map art: how to replace it

Paint over a PNG and keep its file name: every map redraws with it, in the open Editor too. 1 PNG pixel = 1 map pixel.
Transparent and half-transparent pixels work (the soft shadows under the trees are part of each picture).

| Folder | What | Size |
|---|---|---|
| `World/Spr_World_Ground.png` | The painted ground: land, sea, lakes, rivers, forest floors | **must stay 692 × 424** |
| `World/Spr_World_Haze.png` | The veil over the later regions (transparent over Pine Valley) | **must stay 692 × 424** |
| `World/Spr_Map_PinLocked.png` | Pin of a locked station | 12 × 12 |
| `Props/Spr_World_*.png` | Trees, pines, mountains, mesas, fields, rocks, boats… One file per kind: one repaint changes all of them | any; it stands on its bottom centre |
| `Towns/Spr_MapTown*.png` | The towns behind the pins | any; it stands on its bottom centre |
| `../UI/Spr_Map_StationPin.png` | Pin of an open station | 12 × 12 |
| `../UI/MapTracks/Spr_MapTrack_RailsBed.png` | The rails: a 6 × 7 tile repeated along the track, cream rails and copper sleepers on a dark bed (`Spr_MapTrack_Rails.png` is another one, without a bed) | any |

- **Where things stand:** TrainIdle ▸ Map ▸ Map Maker (map `Data/Map/Map_PineValley`). The ground and the haze are locked there so you don't grab them by accident.
- **Which picture a town has:** the station's asset ▸ Map Town Sprites. Several pictures = it grows with the town level (Small → Medium → Large).
- **Region names on the map** are Names in the Map Maker, not part of the painting.
- A river or lake is part of the ground picture. Lakes and rivers drawn with the Map Maker's own tools go on top of it.
