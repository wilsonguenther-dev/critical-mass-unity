# How to press and how to look

You play a game on another computer. You see it only in pictures. After each command the game stands still until your next one, so take
all the time you want to look and think.

Go to the folder of this page first. Pick a name for yourself and put it first in every command. Here it is `NAME`.

    python3 drive.py NAME start        a fresh game; gives the first picture (this can take a few minutes)
    python3 drive.py NAME end          when you are done

**Press keys for a time.** You get one picture, taken when the time is over. Open the picture to see where you are.

    python3 drive.py NAME hold w 1.5
    python3 drive.py NAME hold w+shift 2
    python3 drive.py NAME hold up+left 0.5
    python3 drive.py NAME hold nothing 1

**Move the mouse**, alone or while you hold keys: first how far to the right, then how far down. Negative numbers go left and up.

    python3 drive.py NAME hold mouse 300 0 0.5
    python3 drive.py NAME hold w 1.5 mouse -200 50

**Mouse buttons** are held like keys: `left-button`, `right-button`, `middle-button`.

    python3 drive.py NAME hold left-button 0.2
    python3 drive.py NAME hold w+left-button 1

You can walk on from one step to the next. Every other key or button is pressed anew each time you write it.

**Click on something in the picture:** how far from the left, how far from the top. The picture is 960 wide and 540 high.

    python3 drive.py NAME click 480 270

**Look again** without any time going by:

    python3 drive.py NAME look

Keys: the letters `a` to `z`, the digits `0` to `9`, `up` `down` `left` `right` (the arrows), `space` `enter` `esc` `tab` `shift` `ctrl`
`alt` `backspace` `comma` `dot` `slash` `minus` `equals`, `f3` to `f12`. Join keys with `+`.

Times go from 0.05 to 20 seconds. Short times show you more: in 3 seconds a lot can happen that you do not see.

One command at a time. A command with a mistake in it does nothing in the game; the answer says what to write instead. If somebody else is playing,
the answer says so: wait, and try again later.
