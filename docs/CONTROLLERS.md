# Controllers and keyboard: how to connect, what works, known limits

Written for controls-1 (2026-11-13). The in-game version of the connection steps is the CONTROLLER page of the
Controls screen (Pause, CONTROLS, or Settings, Controls, VIEW CONTROLS, then TAB / LB / RB to the CONTROLLER page).

## The three ways to play

Every action in a match and in every menu works in each of these, and the game switches live to the last one you
touched. There is no setting: move the mouse and the mouse aims; press a keyboard attack key with the mouse resting
for half a second and the keys aim again; touch a controller and the controller takes over. On-screen prompts change
with it (a keyboard player is never told to click).

The keyboard layouts follow the genre (sources in the controls-1 audit): the arrows with Z X C V on the other hand, as
in Brawlhalla's Keyboard A, Touhou and Celeste; W A S D with J K L H, as in Brawlhalla's Keyboard B; W A S D with the
mouse, as in Hades and Nuclear Throne. No keyboard-only layout puts a verb on the movement hand. The Controls screen
has four named layouts that apply in one press: ARROWS + Z X C, WASD + J K L, WASD + MOUSE and LEFT-HANDED (mouse in
the left hand; R SHIFT jump, / interact, . dig, , switch, ; ping beside the arrows). Single keys still rebind in
Settings, Controls, with a conflict warning and RESET ALL.

| Action | Keys, left hand on W A S D | Keys, right hand on the arrows | Keys and mouse | Controller |
| --- | --- | --- | --- | --- |
| Move | W A S D | Arrow keys | W A S D or arrows | Left stick |
| Aim | Faces where you move | Faces where you move | Mouse pointer | Right stick (at rest: faces where you move) |
| Lock facing (hold, strafe) | L | L CTRL | not needed | Right stick |
| Attack (hold to repeat) | J | Z | Left click (J and Z still work) | RT / R2 |
| Class ability | K | X | Right click (K and X still work) | LT / L2 |
| Jump | SPACE | C | SPACE | A / cross |
| Dodge | L SHIFT | R CTRL | L SHIFT | RB / R1 |
| Guard (hold) / parry (tap at the last moment), class moves | ; | R SHIFT | Q | B / circle |
| Cancel attack (feint) | P | \\ | Mouse forward side button | LB / L1 inside your own swing window (else LB is Next tool) |
| Interact / carry / use station | H | V | E | X / square |
| Dig / place | U | F | F | Y / triangle |
| Next tool / switch dig and place | I (1-7 pick a Builder tool) | R | Mouse wheel | LB / L1 outside your swing window |
| Ping | G | G | G or middle click | D-pad left |
| Look around (hold) | ` | ` | ` | Hold R3 |
| Show usable terrain (hold; terrain classes) | O | O | O | R3 (outside the base ring; inside it R3 opens the station) |
| Scoreboard (hold) | TAB | TAB | TAB | View / Create |
| Full map | M | M | M | D-pad up |
| Base station | B | B | B | Click the right stick (R3) inside your base ring |
| Station: buy | ENTER | ENTER | ENTER or click | A / cross in the panel |
| Emote wheel | T | T | T | Hold the left stick (L3) 0.3 s |
| HUD cursor | L ALT | L ALT | L ALT | D-pad down |
| Minimap zoom | N | N | N | D-pad right |
| Turn the third-person camera (the high camera never turns) | , and . | , and . | Move the mouse or trackpad | Right stick |
| Third-person camera behind you at once | / | / | Middle click | D-pad down (demo only) |
| Camera view: high / third person | F5 | F5 | F5 | Settings, CAMERA (no button) |
| Pause | ESC | ESC | ESC | Menu / Options |
| Menus: move focus | W A S D or arrows | Arrows | Arrows or hover | D-pad or left stick |
| Menus: confirm / back | ENTER or SPACE / ESC | ENTER or SPACE / ESC | ENTER or click / ESC | A / B (cross / circle) |

Keyboard aim: the fighter faces the way it moves and keeps that facing when you stop. Hold lock facing to keep the
facing while you strafe.

Aim help (Settings, ACCESS: AIM HELP for MOUSE, CONTROLLER and KEYS ONLY; OFF / LOW / HIGH; mouse LOW, controller and
keys HIGH by default): from the attack press through the wind-up, and 0.4 s after, the swing turns toward the best enemy
in front of you (HIGH: within 50 degrees and your reach + 2.5 m; LOW: 25 degrees and reach + 1.5 m), aimed where it will
be 0.13 s later. With the keys or one stick in the third-person view the cone is measured around the way you move. On
HIGH an enemy touching you is hit even when nothing is ahead. Outside attacks HIGH leans the facing a little (not in
third person). It never turns the camera. Fogged enemies are never picked; a clear line is preferred. TNT throws lead
by up to 0.5 s; the Healer's press turns to the hurt ally nearest your aim when no enemy is inside her lantern reach.

Cast distance: the right stick's push sets how far roots, the healing pulse and TNT go (1 m to the ability's range);
keyboard only, a Farmer or Healer holds the ability key to reach farther (full range after 0.5 s) and casts on
release; a quick tap casts 3 m ahead, or at the enemy the aim help picks. The mouse casts at the pointer.

Hard-coded keys in a match (not rebindable): 1-7 pick a Builder tool; F12 photo; F6 auto-director (spectating). H no
longer hides the HUD (it is the J K L layout's Interact): CLEAN HUD is a setting on the ACCESS tab only.

Every key and button can be changed in Settings, Controls (five columns: W A S D hand, arrow hand, mouse, controller,
controller 2), saved between launches, with a warning when a key is already used and RESET TO DEFAULTS.

## Controller settings

On the CONTROLLER page: stick dead zone (small, medium, large), stick sensitivity (low, normal, high: how far you must
push for full speed), invert aim up/down, vibration on or off, CHANGE BUTTONS (opens the rebinding grid), RESET SETTINGS.

## Connecting a controller

The game reads controllers through Unity's Input System. Controllers with the A, B, X, Y buttons and controllers with
the cross, circle, square, triangle buttons are recognised, and the prompts draw that controller's own buttons.

### USB (both kinds, Mac and Windows)

Plug the controller in with a data cable (USB-C for the newer ones, micro-USB for older ones). It works at once; no
pairing. If nothing happens, try another cable: many charge-only cables carry no data.

### Bluetooth, controller with A B X Y buttons

1. Turn the controller on with the round centre button.
2. Hold the small pairing button on the top edge, next to the USB port, for about 3 seconds, until the centre light
   flashes quickly.
3. Mac: Apple menu, System Settings, Bluetooth. The controller appears under Nearby Devices; click Connect.
   Windows 10 / 11: Start, Settings, Bluetooth and devices, Add device, Bluetooth, then pick the controller.
4. The centre light stays on when connected. Start the game (or switch back to it).

### Bluetooth, controller with cross / circle / square / triangle buttons

1. With the controller off, hold the small Create button (Share on the older model, left of the touch pad) and the
   centre button together for about 3 seconds, until the light bar flashes quickly (the older model double-flashes).
2. Mac: System Settings, Bluetooth, click Connect next to the controller (it is listed as a wireless controller).
   Windows: Settings, Bluetooth and devices, Add device, Bluetooth, pick the wireless controller.
3. The light bar glows steadily when connected.

### Mid-match

Unplug the controller or let it switch off during a match and the game pauses with a "controller disconnected" notice.
Connect it again and the match carries on where it was; you keep control of your fighter. With two controllers
connected, the one used last plays; if that one goes, the match stops too, and the other one can carry on with it. A
controller that goes behind the loading screen stops the match as soon as that screen is gone.

### Presses while a page opens

A page does not listen for its first 0.3 seconds, so that one press never counts twice. A new press in that time is kept
and counts as soon as the page listens. The end page is the exception: it comes up in the middle of a fight, so presses
in its first 0.3 seconds are dropped. The very first page of the game takes a press from its first frame.

## Known limits (check these before telling a player it "should work")

- macOS: the newest controllers of both kinds need macOS 11.3 or later over Bluetooth; earlier macOS versions only take
  the older cross / circle model (and any controller by USB with a driver). Older A B X Y controllers without
  Bluetooth (the first model of that generation, and the 360-era wired pads) are not supported on Mac without a
  third-party driver; on Windows they work by USB or with the wireless adapter.
- Not supported on the cross / circle controller: adaptive triggers, the advanced haptics (the game uses plain two-motor
  rumble), the touch pad as a pointer, the motion sensor, the speaker and the microphone. Rumble over Bluetooth can be
  missing on some Windows setups (USB works); this has not been measured on this project's builds.
- Other controllers (for example the Nintendo-style pro controller and generic pads): those the Input System knows play
  with A B X Y labels (positions may differ from the labels on the pad); pads it only sees as a "joystick" (many
  older DirectInput pads) are not used. Steam Input, when it runs for this game, can remap buttons: turn it off for the
  game if prompts and buttons disagree.
- The glyph shapes (cross, circle, square, triangle) are drawn with the font's geometric-shape characters; if a build's
  font lacks them the integrator's capture will show empty circles. Text cells say CROSS, CIRCLE, SQUARE, TRIANGLE.
- On screen the game never names a brand: it only draws the buttons of the controller it sees.

## For developers

- Bindings: `Assets/_Game/Settings/Controls.inputactions` (groups KeyboardMouse and Gamepad; keyboard keys carry the
  binding name `WASD` or `Arrows` for their hand position, shared keys none).
- Schemes, completeness and collisions: `Assets/_Game/Runtime/Input/ControlSchemes.cs`; tests
  `Runtime.Tests/ControlSchemesTests.cs`, `Runtime.PlayTests/KeyboardAndControllerPlayTests.cs`.
- Keyboard aim and target assist: `AimResolver.ResolveKeys` (view side; the sim only receives an aim point).
- Controller family, dead zone, sensitivity, invert, vibration: `Assets/_Game/Runtime/Input/ControllerSettings.cs`.
- Hot-plug pause: `Assets/_Game/Runtime/Game/SystemEvents.cs`.

## Ground view (feat/ground-camera, 2026-11-13)

A low camera about 3 m behind and 1.6 m above a fighter, over his shoulder, with the horizon and the sky on screen.

Watching (spectating, or knocked out and waiting to respawn): CAMERA VIEW (F5, double-tap L3) switches between the
high view and ground view. Q / E or LB / RB pick the previous or next fighter (while spectating, the spectator's own
keys do it and ground view follows), right mouse drag or the right stick orbits (the camera swings back behind the
fighter 2.5 s after you let go), F6 turns the auto-director on or off (it cuts between duels, crowds, the hill,
carriers and the Kaiju, at least 4 s per shot). The minimap and Kaiju panels hide; the clock and score stay.

Playing: Settings, Game, CAMERA: THIRD PERSON, or CAMERA VIEW during a match. The mouse turns the camera (the cursor is
locked while you play; ESC frees it), or the right stick on a controller, or the keys , and . (see "Turning the
third-person camera" below). W A S D, the arrows and the left
stick move relative to the camera; attacks and abilities go toward the reticle at the screen centre. Not supported
from this camera: walk to pointer, and precise dig / place targeting
(the target is the ground point ahead of you at the reticle's distance).


## b16 finish: camera view off the View button (2026-11-22)

The Editor review found the View / Create button doing two things: hold for the scoreboard, double-tap for the camera
view. Every controller button already had a job, so the camera view moved to a double tap of the left stick (L3), and
the emote wheel on L3 now opens after a 0.3 s hold on a controller (the quick-chat wheel's rule), so a tap or a double
tap never flashes it. Keyboard T still opens the emote wheel at once. The controls screen and the rebinding rows read
the binding itself, so they show "DOUBLE-TAP L3" without a text change.


## Lane I: one job per button (2026-11-22)

Middle mouse is Ping only (it used to also pan the camera while held). Looking around with the mouse moved to the `
key (rebindable, LOOK AROUND). On a controller R3 looks only while held for 0.25 s or more, so a click on R3 opens the
base station without panning; L3 no longer changes the camera view (a stick click while sprinting did), so L3 is the
emote wheel only and the view is picked in Settings, CAMERA. LB stays Cancel inside your own swing window and Next tool
everywhere else; the HUD reads InputContext.PadLbCancels to name which. Interact taps shorter than one frame now always
reach the game.

## Class moves (2026-11-22)

Every class-moves verb has its own button or is a state of one button that the HUD names, so no button does two jobs at
once. GUARD / PARRY is new: Q (keys and mouse), ; (W A S D with J K L), R SHIFT (arrows with Z X C), B / circle on a
controller. Q stopped being "show usable terrain" (O and R3 keep it) and B stopped being a second class-ability button
(LT keeps it). LEFT-HANDED moves guard to ' (and to [ and ], so ; stays ping and R SHIFT stays jump). The others use
existing buttons: hold Attack to charge a heavy (a tap is still the light swing), press Attack again after a landed hit
for the next combo step, Dodge while TRAVEL is lit is a SLIDE (travel only happens with no enemy within 8 units), and the
Healer glides by holding Jump after the top of the jump. They are off in the normal build; the play build (scripting
define CM_MOVES_ON) turns them all on.

## Turning the third-person camera (2026-12-31)

A first-time player liked the camera and could not turn it: "How do you turn it?", "it doesn't turn as fast as you want",
"sometimes it don't be turning". What happened to them (AUTO FOLLOW, the default), and what happens now:

| | Before, AUTO | Before, MANUAL | Now, both |
| --- | --- | --- | --- |
| Mouse or trackpad | Nothing | Turns it, 0.14 degrees a pixel | Turns it at once, 0.14 degrees a pixel |
| Right stick | Nothing | Turns it, up to 160 degrees a second | The same, in both |
| Keyboard only (J K L or Z X C) | No key for it | No key for it | , and . up to 150 degrees a second |
| W A S D or arrows, walking on at a slant | Came round after 0.15 s | Only 3 s after the hand | AUTO: after 0.12 s |
| Straight to the side (A or D alone) | Never | Only 3 s after the hand | AUTO: after 0.12 s |
| Back (S) | After 0.6 s | Only 3 s after the hand | AUTO: after 0.12 s |
| A new key while another was held | Read from where the camera was at the first press | The same | Read from the screen as it is now |
| An enemy within 5 m, or a hit in the last 1.5 s, and 2 s after | At most 3 degrees a second | The same | The same, and 0.8 s after |

J K L and Z X C are attack, ability and the like; they never turned a camera.

Degrees the camera has come round in AUTO, at normal speed (the curve at 60 pictures a second; before, worked out from its
spring and its waiting time):

| Turn | After 0.25 s | After 0.5 s | After 1 s | Before |
| --- | --- | --- | --- | --- |
| 45 | 13 | 38 | 45 | 6, 29, 44 |
| 90 | 21 | 74 | 90 | 0, 0, 0 to the side |
| 180 | 21 | 97 | 177 | 0, 0, 128 |

It never turns faster than 320 degrees a second at normal speed and never passes its mark. His hand wins: the follow
waits until it has been still for 0.8 s (2.5 s when he walks to the side or back: he steers with one hand and strafes with the other)
and then comes up to speed over 0.8 s. It stays where it is while he stands, swings, guards, aims a throw, slides along a wall, and for
the first 1.5 s of a walk to the side or back before an enemy he can see within 8 m.

Middle click, the / key or, in the demo, D-pad down brings it behind him at once, in a fight too. Hand turning is on by default,
in AUTO and in MANUAL.

CAMERA SPEED is on the demo's Controls tab (SLOW, NORMAL, FAST, VERY FAST); it is the LOOK SENSITIVITY of the Video tab. The
left-handed layout uses , . and / for other things, so there the mouse turns the camera and middle click brings it back. The top-down camera never turns.

## The demo with a controller (2026-12-31)

The whole demo, from the title to the results and back, can be played with only a controller. This layout is the one that
counts in the demo; where the table at the top differs, this one is right.

| In the match | Button |
| --- | --- |
| Move / aim | Left stick / right stick (in third person the right stick turns the camera) |
| Attack / class ability | RT / LT |
| Jump / dodge | A / RB |
| Pick up, feed the egg, use | X (hold) |
| Dig, place, build | Y |
| Next tool | LB (inside your own swing: cancel it) |
| Throw biomass | B: tap for a few, hold 0.35 s and let go for all |
| Scoreboard | Hold View |
| Pause | Menu |
| Full map | D-pad up. Left stick moves it, LT / RT zoom, B closes |
| Demo controls | D-pad left. B closes |
| Switch class | Demo controls, pick a head, A |
| Minimap zoom | D-pad right |
| Emote / show usable ground | Hold L3 / R3 |
| Third-person camera behind you at once | D-pad down |

| On a page or a board | Button |
| --- | --- |
| Move the outline | D-pad or left stick |
| Choose / back | A / B |
| Change a value | D-pad left and right |
| Next or previous tab | RB / LB |
| Knocked out: choose the class you come back as | D-pad or left stick, then A |

- A controller player always sees which item is chosen: it has a cream ring, on the demo controls and the knocked-out board
  too, also while the button is held down there. The look of it has a switch in the code, `BoldFocus.Default` (on since the
  owners' yes of 2026-12-31). On: one 6 px cream outline for every device, the chosen item 4 % larger, open tabs underlined, not gold.
- Lists stop at their ends.
- The prompts follow the device used last. While a controller is in use, the keyboard and mouse take over on a click, on
  a mouse move of more than 12 px in a tenth of a second, or on a key the game uses. A stick takes over past a quarter of
  its travel, a button at once. The pointer is hidden while a controller is in use.
- Rumble: Controls, CONTROLLER page, VIBRATION.

### TV SIZE (Settings, ACCESS; off by default)

One switch for playing from a sofa. Off, nothing changes. On:

- pages are drawn at 93 % and the match boxes move in, so that nothing that matters is in the outer 5 % of the picture;
- the match boxes are larger, and small words grow to 26 px at 1080p where their own box has the room;
- the knocked-out board stands in the lower third, away from the fight;
- the settings are sorted into COMFORT, CONTROLS, SOUND and PICTURE, from the next time the menu is built.

Code: `Runtime/Hud/Style/TvSize.cs`, `Runtime/Hud/Demo/DemoHud.cs`. Tests: `Runtime.Tests/Demo/TvSizeTests.cs`,
`Runtime.Tests/Demo/ControllerTests.cs`, and the walk through the demo on a virtual controller in
`Runtime.PlayTests/Demo/ControllerWalkPlayTests.cs`.
