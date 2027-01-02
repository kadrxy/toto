<p align="center">
  <img src="docs/images/hero.webp" alt="TOTO, The Outlast Trials Overlay: the trial you are in and your own note for it. It only reads the game's log file." width="100%">
</p>

<p align="center">
  <a href="https://github.com/kadrxy/toto/releases/latest"><img src="https://img.shields.io/github/v/release/kadrxy/toto?label=release&color=E5484D" alt="Latest release"></a>
  <a href="https://github.com/kadrxy/toto/releases"><img src="https://img.shields.io/github/downloads/kadrxy/toto/TrialsOverlay.zip?displayAssetName=false&label=downloads&color=2b2d31" alt="Total downloads"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2b2d31" alt="Windows 10 and 11">
  <img src="https://img.shields.io/badge/languages-10-2b2d31" alt="10 languages">
  <img src="https://img.shields.io/badge/reads-log%20file%20only-2b2d31" alt="Reads the log file only">
</p>

<h3 align="center">
  <a href="https://github.com/kadrxy/toto/releases/latest/download/TrialsOverlay.zip">Download for Windows</a>
  &nbsp;·&nbsp; <a href="#install">Install</a>
  &nbsp;·&nbsp; <a href="#what-it-never-does">Is it safe?</a>
  &nbsp;·&nbsp; <a href="https://github.com/kadrxy/toto/discussions">Ask a question</a>
</h3>

> **The server has moved (30 December 2026).** If your TOTO is 26.12.2 or older, or says it cannot reach its server, you do not have to
> download it again: close TOTO, open `server.txt` in its folder with Notepad, replace what is in it with
> `https://toto.kadrxy.com`, save, and sign in with Discord once more. It updates itself after that.

TOTO is a free companion app and notebook for **The Outlast Trials**. It shows the trial you are in, sums up the match and
keeps your own note for every trial. It can also show the trial on a small island on top of the game.

![Writing a note for the trial that is running](docs/images/demo.webp)

## What it does

- **Shows the trial.** Its name, map and difficulty, a clock, and the region with your ping to it. In Escalation also the
  stage you are on.
- **Keeps your notes.** One note for every trial. Write it next to the running trial, or on the Notebook page, where every
  trial is in one list.
- **Stays on top of the game.** A small island shows the trial and its time. F2 adds the map and the difficulty, and your
  grade and score when the trial is over.
- **Shows the modifiers.** The trial's modifiers in their own panel, with the game's icons and names.
- **Sums up the match.** Each player's grade, score, rigs and Imposter tools when the match is over (Modern theme).
- **Looks the way you like.** Two themes and four island designs. The island and the modifier panel can be moved and
  resized.
- **Speaks ten languages.** English, Turkish, German, French, Spanish, Italian, Polish, Russian, Chinese and Arabic.

The island is off until you turn it on. The modifier panel comes with it and has its own switch.

![The island: a trial starts, the trial runs, the info row, back in the lobby](docs/images/island.webp)

### If you used an earlier version

Versions up to 2.2.0 also had entry and lists of puzzle codes. This version does not have them. The codes you saved are
still on your computer, in `%LOCALAPPDATA%\TrialsOverlay\answers.json`. This version does not read or change that file.

## Install

1. Download [TrialsOverlay.zip](https://github.com/kadrxy/toto/releases/latest/download/TrialsOverlay.zip), right-click it
   and choose "Extract All". Any folder will do.
2. Install the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (x64) if you do not have
   it.
3. Run `TrialsOverlay.exe` from that folder and sign in with Discord. You also need to be in
   [our Discord server](https://discord.gg/PmJbNPhHAs); the app has a button for it.
4. For the island, turn on Settings > General > Floating island and run the game in borderless window mode.

Keep `TrialsOverlay.exe` next to `server.txt` and the `assets` folder. Opened from inside the zip or moved out alone, it
cannot sign in. For an icon on the desktop, make a shortcut instead of moving the file.

Windows SmartScreen shows a warning because the exe is not code-signed yet: choose "More info", then "Run anyway". The
[rules below](#what-it-never-does) and this source are the way to decide whether to trust it. After that the app
updates itself.

## Screenshots

| | |
|---|---|
| ![Modern theme: a running trial and its note](docs/images/modern-live.png) | ![Outlast theme: a running trial and its note](docs/images/outlast-live.png) |
| ![Notebook: every trial and its note](docs/images/notebook.png) | ![Settings: the layout of the island and the modifier panel](docs/images/settings-layout.png) |

The modifier panel:

<img src="docs/images/modifier-panel.png" alt="The modifier panel" width="420">

The pictures show made-up sample data.

## Questions

**Does it touch the game?** No. Of the game's files it reads only its logs: no game memory, no injection, no input sent to
the game. See [What it never does](#what-it-never-does).

**Is it approved by Red Barrels?** No. This is a fan-made tool, not affiliated with or endorsed by Red Barrels, so using it
is your own decision.

**Why does it need Discord?** Updates, the roadmap and the player counts come from the app's server, which gives them only
to signed-in accounts. The app opens after you sign in. If the server cannot be reached, it stays open for three days after
the last successful check. Only the `identify` scope is requested.

**Why do I have to join the Discord server?** TOTO is for the people in its
[Discord server](https://discord.gg/PmJbNPhHAs). If you are not in it yet, or you leave it, the app shows how many days you have to join
(3 days) and locks after that until you are in. An account that signs in for the first time from 3 January 2027 on joins
first.

**Where are my notes?** In `%LOCALAPPDATA%\TrialsOverlay\notes.json` on your computer. The app never sends them anywhere.

How the log, the notebook, the island and its keys work in detail: [docs/how-it-works.md](docs/how-it-works.md).

## What it never does

These rules hold for the app in this repository, and tests enforce them:

- It never opens, enumerates or queries the game process, never reads or writes its memory, never injects code or
  loads modules into another process. To know when to show the island, it asks Windows for the class name of the window in
  front and, if that is the game's, for its position and size.
- It installs no input hooks and sends no synthetic input or window messages to the game. The only system-wide keyboard
  feature is registered hotkeys (`RegisterHotKey`).
- It takes no picture of the screen.
- It does not hide from capture or detection (no display-affinity calls; honest window title and exe name). The main window
  stays in the taskbar; if you turn on "Keep running in the background when closed", closing it leaves an icon in the
  notification area. The island is a small tool window that never covers the whole screen.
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
  It rejects banned tokens (process APIs, network types, file-writing calls, the registry, DPAPI, screen capture and
  others) everywhere except in the few files that are allowed to use them, rejects P/Invoke outside `user32.dll` and its
  function allowlist, rejects NuGet package references, and rejects any `://` in code other than the `xmlns` and `pack://`
  forms in XAML.
- `tests/TrialsOverlay.Core.Tests/AssemblyGuard.cs` inspects the compiled App and Core assemblies (metadata and the IL
  of every method body). It lists the types and members the program may use, ties each risky member (file moves,
  directory creation, `Process.Start`, the HTTP types, the registry, the crypto calls) to the classes allowed to call it,
  and limits which assemblies may be referenced. A call from any other class is reported.
- `tests/TrialsOverlay.Core.Tests/SafetyGuardTests.cs` and `AssemblyGuardTests.cs` test the guard itself with
  examples that must and must not be flagged, so the guard cannot quietly stop working.

The guard has known limits: it cannot see reflection by string, a file written inside a library call it allows, or a URL
built at run time. That is why this repository is meant to be read as well, not only tested.

## Data and privacy

Your notes and your progress stay on your computer. No request carries them.

Anyone can sign in with a Discord account; the Discord scope requested is `identify` only. The app checks in with its server
when it starts and every 5 minutes while it runs. Each of these requests carries the session token, the device id and the
app's version. The server runs on Cloudflare Workers with a Postgres database; its source is not in this repository. These are the main
things it stores for this app; the list is not complete:

- your account: your Discord id and Discord name, and the first and the last time you signed in;
- your devices: a device id the app generates, a hash of the session token, creation, last use and revocation times, and
  the app version; at most two devices can be signed in at a time;
- whether your Discord account is in TOTO's Discord server, when that was last checked and since when you are not in it. The
  app's bot asks Discord for this one thing; it does not look at your other servers or messages;
- if you support TOTO: your Discord id in the list of accounts with the TOTO+ badge;
- sign-in attempts: temporary rows used for the Discord login; the session token in one is cleared the first time the app
  collects it;
- how long you had the app open on each of the last 30 days, which the owner can see; older days are deleted;
- the link of your outlasttrialsstats.com profile and the player card read from that public page (in-game name, icon,
  prestige and level);
- download tickets for updates (who downloaded which version, and when), and hourly counters that limit how often one
  account may download.

The game's log holds your game profile id. The app sends it only after you accept the consent text, and the server turns it
into the link of your profile page. You can save another link or clear it in Settings > General. After you clear it, a later
check can set the link from your game profile id again.

The server also sends the app a short announcement when there is one (a strip at the top of the lobby page that you can
close for good), the roadmap and the Murkoff notes on the What's new page, and two numbers for the lobby (Modern theme):
how many people play the game on Steam and how many have TOTO open. The Steam number is Steam's public player count;
nothing about you goes along when the server asks for it.

If you used an earlier version: codes and votes you shared are still stored under your Discord id. You can ask for them to be
deleted in [Discussions](https://github.com/kadrxy/toto/discussions).

On your computer the app keeps `notes.json`, `progress.json` (the level you entered and what your finished trials gave),
`settings.json`, the device id, the session (encrypted with Windows DPAPI) and downloaded updates in
`%LOCALAPPDATA%\TrialsOverlay\`.

## Updates

When the server reports a newer release, the app downloads the release zip from the server in the background, in
chunks, and checks its SHA-256 and an ECDSA P-256 signature before staging it. If the connection drops, the download
resumes at the first missing chunk. The signature is made offline with a private key that is not in the repository; the
matching public key is embedded in `src/TrialsOverlay.Core/UpdateSignature.cs` and pinned by a test. The zip's entries are
checked too (only `TrialsOverlay.exe`, `server.txt` and files under `assets/` with known types, no path tricks). The new
exe is put in place when the app closes, or at once with "Restart now". The code is in
`src/TrialsOverlay.App/AutoUpdater.cs` and the update parts of `DataFolder.cs`.

Each release on GitHub has `TrialsOverlay.zip` and its signature, `TrialsOverlay.zip.sig`.

Versions up to 1.4.0 hold an older public key and cannot check today's signatures. Coming from one of them, download the
latest release once by hand, unzip it over your old folder or into a new one and run it. Your settings stay: they live in
`%LOCALAPPDATA%\TrialsOverlay\`.

## Build from source

You need Windows and the .NET 8 SDK.

```
dotnet build
dotnet test
dotnet publish src/TrialsOverlay.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
powershell tools/prepare-assets.ps1
```

`dotnet build` must give 0 warnings and 0 errors, and `dotnet test` includes the safety guard. `tools/prepare-assets.ps1`
copies the fonts, translations, release notes and art into `publish/assets`. The game art is not in this repository, so the
script lists it as not found.

To look at the app without the game and without signing in, run `publish\TrialsOverlay.exe --preview`. It shows sample
trials and saves nothing. To sign in, the app needs a `server.txt` next to the exe (one https address); without one the
window stays locked. A build without a version number does not update itself.

The repository holds: `src/` (the app: `TrialsOverlay.Core` logic, `TrialsOverlay.App` WPF shell), `tests/`,
`tools/` (scripts for the assets), `locales/` (ten languages), `notes/` (the release notes the app shows), `assets/` (fonts
and the icon) and `docs/`.

## Contribute

Fixing a translation is the easiest way to help: [CONTRIBUTING.md](CONTRIBUTING.md) shows how. Bugs and ideas go to
[Issues](https://github.com/kadrxy/toto/issues/new/choose), questions to
[Discussions](https://github.com/kadrxy/toto/discussions). If TOTO helped you in a trial, a star helps other players find
it.

## Copyright

The Outlast Trials and its art belong to Red Barrels; the game art the app displays is not in this repository.

Copyright (c) 2026 Kadrxy. All rights reserved.

There is no license. The source is published so that people can read and check it; copying or redistributing it
needs permission.
