# Screens outside the match at every size (a1-screens)

Branch `demo/a1-screens`. Code-only: nothing here was run in Unity. Numbers come from reading the layout code and doing
the sums; anything that needs real font metrics is marked "Unity only".

## How every screen is laid out today (one rule, already shared)

Every screen outside the match builds a canvas whose scale is `min(w / 1920, h / 1080)` (`HudLayout.Scale`) and lays its
content in a fixed 1920 x 1080 "Space" centred on that canvas. Backgrounds and washes sit on the canvas root and stretch
to the whole picture (`MenuUi.Stretch`, the wood backdrop's envelope fitter, the bold look's `HillView`, the loading
art's aspect-fill crop). Screens that follow it: first picture (`AttractMode`), photosensitivity notice, boot curtain,
home (`MainMenu` via `FlowScreen`), loading card, class choice (`ClassSelect`, `ClassCard`), settings and controls
(`PauseMenu` tabs, `ControlsCard`), credits, demo controls (`DemoPanelView`, which hugs the right edge of the real
picture on purpose), the full map (`FullMapView`), pause, feedback card. Type sizes are in the page's own units
(`UiScale`: 16, 18, 22, 28, 30, 36, 48, 64, 104) and are drawn at the canvas scale. No IMGUI or UI Toolkit screens,
except the F3 box and the version stamp (IMGUI, scaled with the height).

So the "16:9 safe frame, backgrounds fill, everything scales with the frame" rule already held. What did not hold was
the size of the small words, one TV-edge gap, two cut labels and two developer leftovers.

## The arithmetic, per size (same for every screen)

| size | canvas scale | the 16:9 page on screen | outside the page | 16 / 18 / 22 units drawn at | reading floor (units, px) |
|---|---|---|---|---|---|
| 1280 x 720 | 0.667 | 1280 x 720, full | nothing | 10.7 / 12 / 14.7 px | 27 units = 18 px |
| 1920 x 1080 | 1 | 1920 x 1080, full | nothing | 16 / 18 / 22 px | 24 units = 24 px |
| 2560 x 1080 (21:9) | 1 | 1920 x 1080, centred | 320 px each side: background only | 16 / 18 / 22 px | 24 units = 24 px |
| 3440 x 1440 (21:9) | 1.333 | 2560 x 1440, centred | 440 px each side: background only | 21 / 24 / 29 px | 24 units = 32 px |
| 1920 x 1200 (16:10) | 1 | 1920 x 1080, centred | 60 px top and bottom: background only | 16 / 18 / 22 px | 24 units = 24 px |

TV SIZE on: the page is drawn at 0.93 about its middle, so words kept 31 units from the sides and 17 from the top and
bottom land inside the outer 5 % at every size above (checked by sum in the new test). The TV floor is
`max(26 / 0.93, reading floor / 0.93)`: 28 units (26 px) at 1080p, 30 units (18.6 px) at 720p.

Nothing is stretched or squashed at any size (the page keeps 16:9; the backgrounds crop, never stretch). Nothing of the
page leaves the central 16:9 area on a wide screen. On 16:10 the page is width-limited, so its type is the 1080p size on
a 1200-high picture (the 60 px bands are background).

## Faults found, per screen, before and after

"Small" = built under 27 units (under 18 px at 720p); all but one are also under 24 units (under 24 px at 1080p).
Counted from the layout code (222 labels in these screens, 102 small).

| screen (file) | small words | other faults | after |
|---|---|---|---|
| First picture (`AttractMode`) | 0 | logo, caption panel and press line 48 to 64 units from the edge: inside a TV's outer 5 % at TV SIZE; "v dev" stamp in the corner; the system arrow in the middle of the picture with only a controller | page wears the TV space (clears the edge at TV SIZE); stamp only in the Editor and development builds; arrow hidden until the mouse is first touched when a controller is plugged in |
| Home (`MainMenu`) | 10 | "CHANGE CLASS  >" could only fit its 190 unit box at 18 units | all grow to the floor where their box has room; the label is now "CHANGE  >" (fits at 24 and 27) |
| Class choice (`ClassCard`, `ClassSelect`) | 10 + 3 | "DIFFICULTY" fit its 130 unit box only at 18 | floor; box 170 units, the pips move 40 along |
| Settings and pause (`PauseMenu`, `SettingsExtras`) | 10 + 1 | none found by sum | floor |
| Controls (`ControlsCard`) | 15 | none found by sum | floor (key chips keep their own cap, `GrowTo`) |
| Credits | 11 | none found by sum | floor |
| Loading card (`LoadingScreen`) | 3 (the non-demo step, speed and percent lines) | the demo card's words are 30 to 51 units: readable. The bar sitting full is the match-start lane's | floor; bar logic untouched |
| Full map (`FullMapView`) | 4 | none | floor |
| Demo controls (`DemoPanelView`) | 0 found with literal words | hugs the real right edge on wide screens by design | floor |
| Photosensitivity notice, boot curtain | 0 | none | floor |
| Match setup, mode, ready, starter pick, feedback card | 3 + 8 + 7 + 2 + 14 | none found by sum | floor |

Totals: 102 small words, 3 TV-edge elements, 2 cut labels, 2 developer leftovers found. All 102 small words now ask for
the floor; how many reach it depends on each box (see below). The 3 edge elements, 2 labels and 2 leftovers are fixed.

## What changed

1. One reading floor for every page (`TvSize.ReadFloor`, applied by `TvSpace` with the setting off as well as on): a
   word built smaller than 24 px at 1080p or 18 px on the actual picture grows to that size inside its own box, one-line
   boxes getting the height of the larger letters about their middle. It follows the canvas scale (window resizes), runs
   the frame a page comes up, then twice a second for new labels, and does nothing while a page is hidden (no garbage:
   kept lists). A word that has no room in its box still shrinks to fit, never cut mid-letter and never outside the box.
2. TV SIZE stays OFF by default. With it on, nothing changes at 1080p; at 720p its floor rises from 28 to 30 units.
3. First picture wears the same TV space as every other page.
4. Version stamp on the title only where the F3 box is allowed (Editor, development builds, `-debugHud`).
5. System arrow: before the mouse is ever touched, a plugged-in controller counts as the way in.
6. Two labels: "CHANGE  >" on the home class plate; DIFFICULTY given 170 units.

## What only Unity can show

Set the Game view to 1280x720, 1920x1080, 2560x1080, 3440x1440 and 1920x1200, TV SIZE off and then on, and look at:
first picture, photosensitivity notice, home, loading card, class choice (each class), every settings tab, controls,
credits, demo controls, full map, pause. Must not happen: a word overlapping another, a word outside its plank, a
grown one-line label touching the line above or below, anything in the side bars on 21:9 other than background, the
arrow showing with only a controller before the mouse moves. The new test
`TvSizeTests.OffEveryPageKeepsItsWordsOnTheirPanelsAndOffEachOtherAtTheReadingFloorAtEverySize` checks the demo pages at
the five sizes with the floor on, and logs every word still under the floor (no room in its box): that log is the
next layout list.

## Reasoned, not seen

Font widths were estimated (Bungee about 0.8 em a capital, Nunito Sans ExtraBold about 0.68); the fonts are not
downloaded here. Words set at run time (names, tips, settings values) could not be measured. The loading art's crop is
worked out when the card opens, so resizing the window during loading would stretch it until the next open.
