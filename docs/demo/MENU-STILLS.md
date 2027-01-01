# The fighters' stills in the menus

One file per class. Choose your class, results (the figure and the small face), pause and the main menu all read it.
Replace the file, change nothing else:

`Assets/_Game/Resources/UI/Menu/bold-figure-<warrior | farmer | miner | demolitions | builder | healer>.png`

## The file

| | |
|---|---|
| Format | PNG, 8 bits a channel, sRGB, clear background (straight alpha), no shadow on the ground, no text |
| Height | 760 px; the Warrior 960 px (also on the main menu) |
| Width | what the figure needs, 480 to 660 px; the Warrior 824 px |
| Both sides | a multiple of 4, or the texture cannot be compressed |
| Crop | tight: the highest point touches the top row, the soles touch the bottom row, the widest points touch the sides |
| Edge | the figure's own dark outline, with a soft 1 to 2 px edge; no grey or white seam |
| Team | Azure cloth |

The small face on the results page is cut from the same file. The middle of the head has to be here (share of the width from
the left, share of the height from the top), with the whole head inside a square of the given share of the height:

| Class | Across | Down | Square |
|---|---|---|---|
| Warrior | 56 % | 20 % | 37 % |
| Farmer | 61 % | 19.5 % | 37 % |
| Miner | 64 % | 21.5 % | 42 % |
| Demolitionist | 57 % | 19.5 % | 37 % |
| Builder | 53.5 % | 20.5 % | 36 % |
| Healer | 48 % | 18 % | 35 % |

A figure whose head must be somewhere else: change its line in `BoldLook.Head`.

## The camera

- Flat (orthographic), 26 degrees round to the figure's right-hand side, 8 degrees above level, looking at half its height.
- Frame 2.55 times half the figure's height, 1024 x 1024 or larger, before the crop.
- First frame of the Idle clip, main tool in hand. Feet flat, both soles in the picture.

## The light

Colours as rendered (Standard view, no film curve). Directions are from the figure towards the light: x to its left, y behind it, z up.

| Light | Direction | Strength | Colour (linear) | Shadow |
|---|---|---|---|---|
| Key sun | -0.55, -0.80, 1.15 | 2.25 | 1.00, 0.94, 0.84 | yes |
| Rim sun | 0.90, 1.00, 0.70 | 1.50 | 0.75, 0.86, 1.00 | yes |
| Fill sun | 0.90, -0.80, 0.25 | 0.75 | 0.85, 0.90, 1.00 | no |
| Sky | all round | 0.60 | 0.80, 0.82, 0.90 | |

After the render, the picture is warmed from the upper left (red x 1.13, green x 1.07, blue x 0.98) and cooled towards the
lower right (0.97, 0.98, 1.04), with a thin warm rim on the upper left edges. `tools/art/menu_bold/export.py` does the
cut-out, this light and the size for a render on plain grey (#D2D2D2).

## Not final

The Healer's file is still a drawing, not a render of a model. It is 700 px high; the new one should be 760.

## The new set

New pictures of all six fighters (both teams), the small faces, the kaiju and the egg are in `New` folders beside today's
(`UI/Menu/New`, `UI/Icons/New`, `UI/BigMoments/New`), under the same names. They are on since the owners' yes
(`NewMenuPictures.Default`). The egg's four pictures have a switch of their own: they
follow the egg on the shrine (`NewKaijuEgg`). The frightened baby's follow `KaijuLook.FrightenedBaby`. Their head places and class page positions are `BoldLook.NewHead` and `ClassRack.NewOff`.
Once nobody wants to compare any more, delete the old files and move the new ones up a folder.

## The purple egg, and the kaiju with lime crystals

They follow the looks in the match, which are on since 2026-12-31, and go off with them. From a corruption of 100 of 200 the new egg (`NewKaijuEgg`) has purple pictures:
`kaiju-egg-corrupt`, `kaiju-egg-cracking-corrupt`, `map-egg-corrupt` and `portrait-kaiju-egg-corrupt`. With `KaijuLook.LimeWhenNobodys` a kaiju on
nobody's side is `bold-kaiju-lime` on the main menu and `bold-hatchling-lime` on the results page; `kaiju-hatchling-lime` is the young one on
the map, for the new set. Crimson's baby on the results page is `bold-hatchling-crimson`: the one cyan crystal of `bold-hatchling` in the red of Crimson's
kaiju, made by `tools/art/crystal_red.py`. Each has the camera, light, crop and size of the picture it stands in for, so change them together.

## The Crimson Miner

His crystals are red. `python3 tools/art/crystal_red.py` makes his own files (`<name>-miner-crimson.png`) from the shared ones by the game's
rule; run it again after any Miner picture changes, and check the crystal outlines at the top of the script. `--check` says what is out of date.
