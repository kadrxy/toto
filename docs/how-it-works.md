# How TOTO works

The details behind the [README](../README.md).

## The log file

The app only reads the game's own log file, `%LOCALAPPDATA%\OPP\Saved\Logs\OPP.log`. It opens it read-only and
shared (`FileShare.ReadWrite | FileShare.Delete`, see `src/TrialsOverlay.Core/LogTailer.cs`) and follows what the game
writes. The trial, its difficulty, its modifiers and the region come from that log, and so does the seed when the game
writes one. Nothing is read from the game process.

You type in the puzzle codes you found. They are saved per trial and seed in `%LOCALAPPDATA%\TrialsOverlay\answers.json`.

### Other players in the match

The game's log names the players of a match and, when it ends, lists each player's grade, score and the rigs and Imposter
tools they used. The app shows this in two places: the rival panel (the rival team's names, during a Hunt only) and the
summary card in the window's lobby view after a match (Modern theme only). Another player's name or profile id is kept in memory
only: it is never written to a file and never sent to the server.

### Trials without a seed

Since 2026-12-08 the game no longer writes a trial's seed to the log. The app still lets you enter and save the code of
such a trial; it is kept as a code without a seed. The trial's end screen shows a REF number. If you type it into the
small field on the seed row (or press F1 on the end screen, see below), the app links the run to the seed that REF
stands for, and the code is saved under that seed. The REF is optional and is only kept in memory.

### Code candidates

For trials where a code is built from pieces (the murder, the broadcast, the beguile and the decoder puzzles), the app
narrows the code down while you play. It compares the pieces you have found so far with the codes the community has
shared, and shows the codes that still fit. When one code is left, it is shown as found.

## The floating island

The island is off by default. Turn it on in Settings > General (the game must run in borderless window mode).

- It is a small pill at the top centre of the game's screen; place and size are yours to change in Settings > Layout. It shows only while The Outlast Trials is in front, and it is
  never drawn in exclusive fullscreen.
- It is click-through: it never takes focus and the mouse goes straight to the game.
- It shows the trial, a start card before the trial begins, the code you found or the candidates (as a larger card for
  8 seconds, then as a small pill), and a short "saved" card. It shows no ping.
- It hides and shows again with Ctrl+Shift+H, together with the two panels.
- It comes in four designs: Classic, Strip, Capsule and Dossier. Pick one in Settings > Design; the change shows at once.
- F2 shows or hides a row with the trial's map and difficulty and, once the trial is over, the grade and score. The row is
  off by default and F2 does nothing while the island is hidden.
- The modifier panel (bottom left) shows the trial's modifiers with their icons and names; the rival panel (top right)
  shows the rival team in a Hunt. Both come with the island, follow the same rules, and each has its own switch, place and
  size in Settings > Layout.
- The three shortcuts (hide, info row, quick entry) can be changed in Settings > Shortcuts.

### Quick entry (F1)

When the island shows a code you can type, a small F1 key cap appears on it. Press F1 and type the code with the keys
the island shows (for example digits for the murder puzzle and the panel keys for the broadcast puzzle). Enter saves it, Esc closes it, and it closes by itself after 8 seconds without a key. What you typed is kept. On the end screen
of a trial without a seed, F1 opens the REF field instead. Puzzles that need a symbol picked with the mouse have no quick
entry; use the window for those.

The keys work through `RegisterHotKey` only (the three shortcuts, and the short quick-entry keys while quick entry is
open). They are registered only while the game is in front and released at once when quick entry closes, when you hide
the island, when the game leaves the front or when the app closes. Nothing is sent to the game. If another program already
holds a key, the island says so in one line.
