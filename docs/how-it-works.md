# How TOTO works

The details behind the [README](../README.md).

## The log file

The app reads the game's own log, `%LOCALAPPDATA%\OPP\Saved\Logs\OPP.log`. It opens it read-only and
shared (`FileShare.ReadWrite | FileShare.Delete`, see `src/TrialsOverlay.Core/LogTailer.cs`) and follows what the game
writes. The trial, its difficulty, its modifiers, its start and end, the region and the ping come from that log. Nothing is
read from the game process.

When it starts, the app also reads the older logs the game keeps in the same folder (`OPP-backup-*.log`), read-only too, so
the Progress page counts the trials you finished while the app was closed.

The clock runs from the moment the log says the trial started. If you join a trial that is already running, the log has no
start for you, so the app shows no time.

### Other players in the match

The game's log names the players of a match and, when it ends, lists each player's grade, score and the rigs and Imposter
tools they used. The app shows this in one place: the summary card in the window's lobby view after a match (Modern theme
only). Another player's name or profile id is kept in memory only: it is never written to a file and never sent to the
server.

## The notebook

You can write one note for every trial, in two places that show the same text:

- on the Live status page, with the trial you are in or the last trial you opened again from the lobby;
- on the Notebook page, which lists every trial with its note beside it. Trials with a note come first.

A note is plain text of at most 4,000 characters. It is saved by itself half a second after you stop typing, and at once
when you go to another trial or page or close the app. An empty note is removed.

The notes are in `%LOCALAPPDATA%\TrialsOverlay\notes.json` on your computer. The app never sends them anywhere, and they are
not tied to your Discord account. If the app cannot make sense of that file, it renames it to `notes.broken-<date>.json` and
starts a new one, so nothing in it is overwritten.

## The floating island

The island is off by default. Turn it on in Settings > General (the game must run in borderless window mode).

- It is a small pill at the top centre of the game's screen. Place and size are yours to change in Settings > Layout. It
  shows only while The Outlast Trials is in front.
- It is click-through: it never takes focus and the mouse goes straight to the game.
- Before the clock starts it shows a start card with the trial's photo, name, map and difficulty. During the trial it shows
  the name and the time. In the lobby it shows the last trial and its time. It shows no ping.
- It comes in four designs: Classic, Strip, Dossier and Capsule. Pick one in Settings > Design; the change shows at once.

### Keys

| Key | What it does |
|---|---|
| Ctrl+Shift+H | Hides the island and the modifier panel, and shows them again. |
| F2 | Shows or hides a row under the island with the trial's map and difficulty and, once the trial is over, your grade and score. The row is off by default. F2 does nothing while the island is hidden or shows the start card. |

Both can be changed in Settings > Shortcuts. They work through `RegisterHotKey` only. They are registered only while the
game is in front and the island is turned on, and released when the game leaves the front, when you turn the island off or
when the app closes. Nothing is sent to the game. If another program already holds a key, that key does nothing in TOTO;
pick another one in Settings > Shortcuts.

## The modifier panel

The modifier panel shows the trial's modifiers with the game's icons and names, at the bottom left of the game's screen. In
the lobby it shows those of the last trial. It comes with the island and follows the same rules: only while the game is in
front, click-through, hidden with the same key. Settings > Layout has its own switch, place, size, number per row and
direction.
