# Playing the game from a command line

`play.py` plays as a person does, with a virtual keyboard, mouse and controller, and answers with pictures. Between two commands
the game stands still: world, view and sound. Nothing but pictures and the clock comes back; `truth.jsonl` (positions, health, events,
frame times, fighters without a body) arrives at the end, for the review. Do not read it while you play.

    cd tools/hands
    python3 play.py start --editor                       # title page; prints the first picture
    python3 play.py do "click:480,300; 2"                # a place on the 960 wide picture, from its top left corner
    python3 play.py do "w 1.5; w+shift look:300,0 1; w+lmb 0.5"
    python3 play.py still "at:kaiju from:6,4,6"          # the free camera; the game does not move
    python3 play.py turn-round "at:me radius:3 height:1.5"
    python3 play.py end

**Somebody who knows nothing** gets `PLAY-ME.md` and uses `drive.py`: one line in, one picture's path out, settings empty as on a new computer,
a name that locks the game for one player at a time. What the game wrote down stays in `~/.cm-hands/CHECKOUT/runs/NAME-TIME/truth.jsonl`, for us.

Every start in the Editor reloads the code first. The project enters Play without that, and then what the last run left in static fields stays:
on 1 January no button of the title page worked for a newcomer, because the menu still waited for a moment of the old run's clock.

Look at `sheet.jpg` of a step first: all its pictures in one, each with its second. Then open the one that matters.

**A list** is pieces divided by `;`. Each piece ends with its seconds; what it names is held that long. A number alone waits.

| Word | What it does |
|---|---|
| `w` `space` `shift` `1` `f5` `esc` `comma` ... | key held |
| `lmb` `rmb` `mmb` | mouse button held |
| `look:200,-50` | mouse moves that many pixels over the piece; right and down are positive |
| `tap:e` `click` `click:x,y` `rclick` `wheel:-1` | pressed once; seconds may be left out (not for `wheel`) |
| `point:x,y` | cursor goes to a place on the picture |
| `pad:a,lb` `padtap:start` `ls:0,1` `rs:1,0` `lt:1` `rt:1` | controller; it is plugged in at its first use |

`do --shots 8` takes more pictures a second (4), `--wide 1280` larger ones. `live` plays a list and lets the game run on.
Camera: `at:` me, hill, kaiju, egg, fighter:N or x,height,z; `from:x,height,z` seen from the target, or `eye:x,height,z`; `fov:40`.
`play.py code 'return UnityEngine.Time.timeScale;'` runs C# in the Editor: to turn a switch or a number while the game stands still,
never to read where the others are while you play.
Limits: 120 s and 480 pictures a command.

**truth.jsonl**, one line each: `sample` (five a second: camera, score, every fighter), `event`, `unseen` and `seen` (a fighter in view
without a body), `engine` (once a second: ms by part, draw calls, triangles, garbage, memory), `slow` (a frame over 25 ms or with a
garbage collection, and what took the time), `log` (warnings and errors), `bad` (drawn with an empty mesh or a broken material),
`picture`, `command`, `fault`. In the Editor `main_ms` holds the Editor's own windows too; `game_ms` is the game.

## Taking over the Editor on the other Mac

One driver at a time. `start` takes `~/cm-remote/hands-driver.lock` there and `end` gives it back; its `owner` file says who plays.
Only when that run is surely over: `play.py free-wheel`. `play.py status` shows the run begun from this checkout.
A session belongs to the checkout and the computer it was begun in (`~/.cm-hands/CHECKOUT/session.json`): every other command is refused for anybody
else and says whose game it is. `CM_HANDS_HOME` names another folder; two players in one checkout each set `CM_HANDS_WHO` to their own name.

1. The project is `~/cm-remote/hands-project`: a copy of this checkout, with `com.unity.pipeline` added to its `Packages/manifest.json`
   (never in this repository). Bring new code over with rsync, leaving out `/Packages`, `/Library` and `.git`.
2. Is an Editor open? `unity status` (`~/.unity/bin`). If not, start the Hub, then
   `unity open ~/cm-remote/hands-project --editor-path ~/cm-remote/Unity/6000.3.28f1/Unity.app`. Only one Editor.
   A sign-in, licence or terms window is for the owner: stop there and say so. Do not use `--non-interactive`: it adds a switch that
   accepts the terms for that run.
3. `play.py start --editor` mutes the Editor, records no replay and presses Play. Above 20 percent battery only.

## A built player, and the files

`play.py start --app Builds/macOS/CriticalMass.app` copies a build over and starts it with `-hands FOLDER` through
`tools/remote/air-run.sh` (its lock, its care for settings). The switch works from the command line only, and the folder must exist.

The run's folder holds `cmd-000001.txt` (written by the player, whole, under another name first) and the game's answer
`000001/p01-0.25s.jpg`, `000001/answer.json` (written last). `000000` is the title page. First line of a command: step, live, look,
camera or end; then `shots`, `wide`, `do` or `view`. `fake_game.py` follows the same files without a game;
`python3 test_play.py [HOST]` tests `play.py` against it.
