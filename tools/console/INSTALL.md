# Playing the game on your own console

This folder has one big file (the game, ending in `.appx` or `.msix`), a folder `Dependencies` with small files it needs, and
`test-certificate.cer`, which the console does not need. It is a test build: it only runs on a console in Developer Mode.

## Once per console

1. Open the free developer account at https://storedeveloper.microsoft.com. Start there: other ways in can show an old page
   that asks for money. If any page asks for money, stop.
2. On the console, install the app **Xbox Dev Mode** from the store and open it. It shows a code.
3. On a computer, open https://partner.microsoft.com/xboxconfig/devices, type the code, choose **Agree and activate**.
   Nothing has to be created there first, and the free individual account is enough (up to three consoles at a time).
4. Back in the app on the console, choose **Switch and restart**. This takes a while. Keep 5 GB free. Your normal games do not
   run in Developer Mode; they are back when you leave it.
5. In **Dev Home** on the console, on the Home tab, open **Remote Access Settings**. Tick **Enable Xbox Device Portal**, choose
   **Set username and password**, save, and write down the address it shows (it starts with `https://` and is on your home network).
6. On a computer on the same network, open that address in a web browser. The browser warns about the certificate: that is
   normal for this address in your own house. Go on and sign in.
7. In the page's **Settings**, under **Preference Settings**, tick **Treat UWP apps as games by default**. This matters: without it the game gets
   a fifth of the memory and draws without the graphics chip.

## Each new build

1. Download the artifact from the GitHub run and unzip it. On the console, sign a user in: without one nothing installs.
2. In the web page, on **Home**, choose to add an app (the words on the buttons differ between versions). Pick the
   big file, go on, then add every file from `Dependencies`. Start the install and wait until it says it is finished. It does
   not need the certificate.
3. In Dev Home on the console, the game is in the list. Highlight it, open its details, and check that its type is **Game**.
   Start it.
4. A newer build installs over the older one and keeps your progress.

## What to look at first

- Start with the small package **CM Probe** if you have it: a turning cube with a dark outline and one line of text. The left stick
  moves it, and pressing B adds one to a number instead of closing it. The line should begin with **Direct3D12**. Take a
  picture of the screen.
- Then the game. It starts on Low pictures at 30 frames a second; Settings can change both.

## If something is wrong

- **It closes at once or stays black:** check that its type is Game (step 7 above), then start it again.
- **Getting the log:** in the web page open the file explorer page, then LocalAppData, the game's folder, `TempState`,
  `UnityPlayer.log`. `LocalState` has `crash-log.txt`. Send both.
- **Back to normal games:** in Dev Home, under **Quick Actions**, choose **Leave Dev Mode**. Never use the console's "Reset and
  remove everything" for this: it deletes games and saves.
