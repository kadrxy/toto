# TOTO: The Outlast Trials Overlay

TOTO (The Outlast Trials Overlay) is a Windows companion app for The Outlast Trials. The source here is release 2.2.0, and
the window shows the name "The Outlast Trials Overlay".

It shows the current trial's name, difficulty, time, matchmaking region and the game's last ping to it, and lets you save
the trial's puzzle codes. The code is entered on a picture of the in-game puzzle (symbols and digits); trials whose code
design is not built yet show "No info yet". After a trial it shows how everyone did. Optionally, a small floating island at
the top of the game's screen shows the trial and the code you found and lets you type a code without leaving the game, a
panel shows the trial's modifiers, and in Hunt another one shows the rival team's names.

This is a fan-made tool. It is not affiliated with or endorsed by Red Barrels. The Outlast Trials and its art belong to
Red Barrels; the game art the app displays is not in this repository.

This repository is the source of release 2.2.0 (the app) and the server it talks to. It is published so that anyone
can read it and check what the program does.

## Screenshots

These are rendered by the repository's own preview tool (`tools/RenderPreview`) from fake sample data.

The window has two themes, Modern (the default) and Outlast:

| | |
|---|---|
| ![Modern: code candidates](docs/images/modern-candidates.png) | ![Modern: a code found](docs/images/modern-found.png) |
| ![Outlast: the File design](docs/images/outlast-file.png) | ![Outlast: the statistics](docs/images/statistics.png) |
| ![Settings: the layout of the panels](docs/images/settings-layout.png) | ![Modern: the notes page](docs/images/notes.png) |

The floating island (the game is behind it; only the island is drawn here):

| | |
|---|---|
| ![The island, compact](docs/images/island-compact.png) | ![The island, a code found](docs/images/island-found.png) |
| ![The island, entering a code](docs/images/island-entry-murder.png) | ![The island, code candidates](docs/images/island-candidates-murder.png) |

The modifier panel:

![The modifier panel](docs/images/modifier-panel.png)

## How it works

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

## What it never does

These rules are written down as the project's anti-goals and are enforced by tests, not only by habit:

- It never opens, enumerates or queries the game process, never reads or writes its memory, never injects code or
  loads modules into another process.
- It installs no input hooks and sends no synthetic input or window messages to the game. The only keyboard
  feature is registered hotkeys (`RegisterHotKey`).
- It does not hide from capture or detection (no display-affinity calls; honest window title and exe name; the main
  window stays in the taskbar). The island is a small tool window that never covers the whole screen.
- Network access goes to one place only: the server named in `server.txt` next to the exe, over https. All of that
  code is in one file, `src/TrialsOverlay.App/ServiceClient.cs`.
- It writes files only inside `%LOCALAPPDATA%\TrialsOverlay\`, plus its own program folder while installing an update.
  All of that code is in one file, `src/TrialsOverlay.App/DataFolder.cs`.
- The registry is touched in one place, `src/TrialsOverlay.App/StartupEntry.cs`: the one value `TrialsOverlay` under the
  current user's `Run` key, only for the "Start with Windows" switch (off by default).
- The only two places that start a process are `src/TrialsOverlay.App/LinkOpener.cs` (opens your browser for a link on
  the app's own server host) and `src/TrialsOverlay.App/Relauncher.cs` (starts the app's own exe again after an update).
- The only native (P/Invoke) calls are a short list of `user32.dll` functions, all in `src/TrialsOverlay.App/Native.cs`.

### How the rules are enforced

`dotnet test` runs a safety guard over the source and over the built assemblies. If any rule is broken, the tests fail.

- `tests/TrialsOverlay.Core.Tests/SafetyScanner.cs` scans every `.cs`, `.xaml` and project file under `src/` as text.
  It rejects banned tokens (process APIs, network types, file-writing calls, DPAPI and others) everywhere except in
  the single file that is allowed to use them, rejects P/Invoke outside `user32.dll` and its function allowlist,
  rejects NuGet package references, and rejects any `://` in code other than the `xmlns` and `pack://` forms.
- `tests/TrialsOverlay.Core.Tests/AssemblyGuard.cs` inspects the compiled App and Core assemblies (metadata and the IL
  of every method body). It lists the types and members the program may use, ties each risky member (file moves,
  directory creation, `Process.Start`, the HTTP types, the crypto calls) to the one class allowed to call it, and
  limits which assemblies may be referenced. A call from any other class is reported.
- `tests/TrialsOverlay.Core.Tests/SafetyGuardTests.cs` and `AssemblyGuardTests.cs` test the guard itself with
  examples that must and must not be flagged, so the guard cannot quietly stop working.

The guard has known limits: it cannot see reflection by string, a file written through an allowed library call (such
as an image's `Save`), or a URL built at run time. That is why this repository is meant to be read as well, not only
tested.

## Data and privacy

Anyone can sign in with a Discord account. Your codes are saved on your computer; sending them to the community, voting and
withdrawing need the contributor permission, which the owner gives. The server (`server/`, TypeScript on Vercel with a
Postgres database) stores, per `server/lib/db.ts`:

- users: your Discord id and Discord name, first and last seen; and the player card shown next to your codes
  (in-game name, icon, prestige and level, read from your public outlasttrialsstats.com profile page), with the link of
  that page (you can set or clear it in Settings > General);
- devices: a device id the app generates, a hash of the session token (the token itself is not kept), creation, last
  use and revocation times, and the app version it runs; at most two active devices per person;
- sign-in attempts: temporary rows used for the Discord login; the token is cleared the first time it is collected;
- contributions: the trial, the code you choose to share, the seed (empty for a trial without a seed, unless you entered
  its REF), and when;
- votes: your up or down vote on a community code, and which accounts have the contributor permission;
- download tickets for updates (who downloaded which version), and hourly counters that limit how often one account may download.

The Discord scope requested is `identify` only. The game's profile id (from the game log) is sent to the server only
after you accept the consent bar in the app; the server turns it into a link to your stats page. New codes, withdrawals
and "wrong" votes are posted, with the contributor's Discord mention, to a Discord channel that only invited members
can read. Sign-ins and downloads are posted to a log channel that only the owner can read.

The app itself keeps `answers.json`, `settings.json`, `drafts.json`, the device id and the encrypted (Windows DPAPI)
session and community cache in `%LOCALAPPDATA%\TrialsOverlay\`. The code archive that seeds the server's community
list is private data and is not part of this repository.

## Updates

When the server reports a newer release, the app downloads the release zip from the server in the background, in
chunks, and checks its SHA-256 and an ECDSA P-256 signature before staging it. If the connection drops, the download
resumes at the first missing chunk. The signature is made offline with a private key that is not in the repository; the
matching public key is embedded in `src/TrialsOverlay.Core/UpdateSignature.cs` and pinned by a test. The zip's entries are
checked too (only `TrialsOverlay.exe`, `server.txt` and files under `assets/` with known types, no path tricks). The new
exe is put in place when the app closes, or at once with "Restart now". The code is in
`src/TrialsOverlay.App/AutoUpdater.cs` and the update parts of `DataFolder.cs`.

2.0.0 is signed with a new release key: the release signing key changed. Versions up to 1.4.0 embed the old public key,
so they cannot check a 2.0.0 signature. If you are on 1.4.0, it shows a download bar: download the latest release once by hand (see
below). From 2.0.0 on, updates are automatic again.

## Download

Each release is under [Releases](https://github.com/kadrxy/toto/releases/latest): `TrialsOverlay.zip` is the same file
the app's self-update installs, and `TrialsOverlay.zip.sig` is its release signature. Unzip it anywhere, run
`TrialsOverlay.exe` and sign in with Discord.

Coming from 1.4.0: download the latest zip once by hand (the app's download bar opens the page), unzip it over your old
folder or into a new one, and run it. Your saved codes and settings stay: they live in `%LOCALAPPDATA%\TrialsOverlay\`.

## Requirements

- Windows 10 or 11 and the .NET 8 Desktop Runtime.
- For the island: The Outlast Trials in borderless window mode.
- The exe is not code-signed yet, so Windows SmartScreen shows a warning. Choose "More info", then "Run anyway".
  The checks above and this source are the way to decide whether to trust it.

## Build from source

```
dotnet build
dotnet test
dotnet publish src/TrialsOverlay.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
```

`dotnet build` must give 0 warnings and 0 errors, and `dotnet test` includes the safety guard. After publishing,
`powershell tools/prepare-assets.ps1` copies fonts, translations and art into `publish/assets` (the game art it lists is copied from
the owner's own copy and is not stored in this repository).
The app needs a `server.txt` next to the exe (one https address) to sign in; without one the window stays locked.
The server's tests (`pnpm test` in `server/`) need the private code archive (`server/data/`), so they do not run from
this repository; the .NET tests do.

The repository holds: `src/` (the app: `TrialsOverlay.Core` logic, `TrialsOverlay.App` WPF shell), `tests/`,
`tools/` (asset and release scripts, the preview renderer, the release key tool), `locales/` (ten languages), `assets/` and `server/`.

## Copyright

Copyright (c) 2026 Kadrxy. All rights reserved.

There is no license. The source is published so that people can read and check it; copying or redistributing it
needs permission.

## Contact

Bugs and ideas: GitHub issues (the templates ask for what helps). Questions: GitHub Discussions.
