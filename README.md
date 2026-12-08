# TOTO: The Outlast Trials Overlay

TOTO (The Outlast Trials Overlay) is a Windows companion window for The Outlast Trials. The source here is release 1.4.0, and
the window shows the name "The Outlast Trials Overlay".

It shows the current trial's seed, name, difficulty, modifiers, matchmaking region and the game's last ping to it, and
lets you save the trial's puzzle codes and share them with other players. For some trials the code is entered on a
picture of the in-game puzzle (symbols and digits); three trials show "coming soon" while their code design is pending.

This is a fan-made tool. It is not affiliated with or endorsed by Red Barrels. The Outlast Trials and its art belong to
Red Barrels; the game art the app displays is not in this repository.

This repository is the source of release 1.4.0 (the app) and the server it talks to. It is published so that anyone,
or any AI, can read it and check what the program does.

## Screenshots

These are rendered by the repository's own preview tool (`tools/RenderPreview`) from fake sample data.

| | |
|---|---|
| ![Saved code, design 5](docs/images/live-saved-code.png) | ![Entering a code](docs/images/code-entry.png) |
| ![Design 6](docs/images/design-poster-broadcast.png) | ![Design 7](docs/images/design-file.png) |
| ![Statistics](docs/images/statistics.png) | ![Settings](docs/images/settings-design.png) |

## How it works

The app only reads the game's own log file, `%LOCALAPPDATA%\OPP\Saved\Logs\OPP.log`. It opens it read-only and
shared (`FileShare.ReadWrite | FileShare.Delete`, see `src/TrialsOverlay.Core/LogTailer.cs`) and follows what the game
writes. The trial, its seed, the difficulty and the region come from that log. Nothing is read from the game
process.

You type in the puzzle codes you found. They are saved per trial and seed in `%LOCALAPPDATA%\TrialsOverlay\answers.json`.

## What it never does

These rules are written down as the project's anti-goals and are enforced by tests, not only by habit:

- It never opens, enumerates or queries the game process, never reads or writes its memory, never injects code or
  loads modules into another process.
- It installs no input hooks and sends no synthetic input or window messages to the game. The only keyboard
  feature is a registered hotkey (`RegisterHotKey`).
- It does not hide from capture or detection (no display-affinity calls; honest window title, exe name and tray icon).
- Network access goes to one place only: the server named in `server.txt` next to the exe, over https. All of that
  code is in one file, `src/TrialsOverlay.App/ServiceClient.cs`.
- It writes files only inside `%LOCALAPPDATA%\TrialsOverlay\`, plus its own program folder while installing an update.
  All of that code is in one file, `src/TrialsOverlay.App/DataFolder.cs`.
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
  examples that must and must not be flagged (115 and 86 tests), so the guard cannot quietly stop working.

The guard has known limits: it cannot see reflection by string, a file written through an allowed library call (such
as an image's `Save`), or a URL built at run time. That is why this repository is meant to be read as well, not only
tested.

## Data and privacy

Access is by invitation: you sign in with Discord and the server only lets in people the owner has allowed. The
server (`server/`, TypeScript on Vercel with a Postgres database) stores, per `server/lib/db.ts`:

- users: your Discord id and Discord name, first and last seen; and the player card shown next to your codes
  (in-game name, icon, prestige and level, read from your public outlasttrialsstats.com profile page);
- devices: a device id the app generates, a hash of the session token (the token itself is not kept), creation, last
  use and revocation times; at most two active devices per person;
- sign-in attempts: temporary rows used for the Discord login; the token is cleared the first time it is collected;
- contributions: the trial, seed and code you choose to share, and when;
- votes: your up or down vote on a community code;
- download tickets for updates: who downloaded which version.

The Discord scope requested is `identify` only. The game's profile id (from the game log) is sent to the server only
after you accept the consent bar in the app; the server turns it into a link to your stats page. New codes, withdrawals
and "wrong" votes are posted, with the contributor's Discord mention, to a Discord channel that only invited members
can read. Sign-ins and downloads are posted to a log channel that only the owner can read.

The app itself keeps `answers.json`, `settings.json`, `drafts.json`, the device id and the encrypted (Windows DPAPI)
session and community cache in `%LOCALAPPDATA%\TrialsOverlay\`. The code archive that seeds the server's community
list is private data and is not part of this repository.

## Updates

When the server reports a newer release, the app downloads the release zip from the server in chunks and checks its
SHA-256 and an ECDSA P-256 signature before staging it. The signature is made offline with a private key that is not in
the repository; the matching public key is embedded in `src/TrialsOverlay.Core/UpdateSignature.cs` and pinned by a
test. The zip's entries are checked too (only `TrialsOverlay.exe`, `server.txt` and files under `assets/` with known
types, no path tricks). The new exe is put in place when the app closes. The code is in
`src/TrialsOverlay.App/AutoUpdater.cs` and the update parts of `DataFolder.cs`.

## Download

Each release is under [Releases](https://github.com/kadrxy/toto/releases/latest): `TrialsOverlay.zip` is the same file
the app's self-update installs, and `TrialsOverlay.zip.sig` is its release signature. Unzip it anywhere, run
`TrialsOverlay.exe` and sign in with Discord. Access is by invitation, so the window stays locked for an account the
owner has not added; to ask for access, contact Kadrxy on Discord.

## Requirements

- Windows 10 or 11 and the .NET 8 Desktop Runtime.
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

The repository holds: `src/` (the app: `TrialsOverlay.Core` logic, `TrialsOverlay.App` WPF shell), `tests/`,
`tools/` (asset and release scripts, the preview renderer), `locales/` (ten languages), `assets/` and `server/`.

## Copyright

Copyright (c) 2026 Kadrxy. All rights reserved.

There is no license. The source is published so that people can read and check it; copying or redistributing it
needs permission.

## Contact

Please use GitHub issues.
