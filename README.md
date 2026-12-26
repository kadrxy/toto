<p align="center">
  <img src="docs/images/hero.webp" alt="TOTO, The Outlast Trials Overlay: type the pieces you found and see which puzzle codes still fit. It only reads the game's log file." width="100%">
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

TOTO is a free companion app for **The Outlast Trials**. It follows the trial you are in, helps you work out the puzzle
code from the pieces you have found, and can show it all on a small island on top of the game.

![A puzzle in four steps: seven codes fit, two codes fit, one code is left, ready to save](docs/images/demo.webp)

## What it does

- **Finds the code with you.** Enter the pieces you found on a picture of the in-game puzzle. TOTO compares them with the
  codes the community has shared and shows the ones that still fit. When one is left, that is your code.
- **Stays on top of the game.** A small island shows the trial and the code. Press F1 to type without leaving the game.
- **Shows the modifiers.** The trial's modifiers in their own panel, with the game's icons and names.
- **Names your rivals.** In Hunt, the rival team's names show at the top right.
- **Sums up the match.** Each player's grade, score, rigs and Imposter tools when the match is over (Modern theme).
- **Looks the way you like.** Two themes, four island designs, and every panel can be moved and resized.
- **Speaks ten languages.** English, Turkish, German, French, Spanish, Italian, Polish, Russian, Chinese and Arabic.

The island and the two panels are off until you turn them on.

![The island: a trial starts, two codes left, press F1 and type, found](docs/images/island.webp)

### Trials with code entry

| Trial | Enter and save the code | Narrows it down from pieces |
|---|:---:|:---:|
| Solve The Murder | ✓ | ✓ |
| Cancel the Broadcast | ✓ | ✓ |
| Beguile the Children | ✓ | ✓ |
| Exfiltrate the Prison | ✓ | ✓ |
| Empty the Vault | ✓ | ✓ |
| Sentence the Prosecuted | ✓ | ✓ |
| Poison the Medicine | ✓ | ✓ |
| Win the Truth | ✓ | |

Narrowing needs codes that players have shared for that trial, so a new trial starts with few or none.

## Install

1. Download [TrialsOverlay.zip](https://github.com/kadrxy/toto/releases/latest/download/TrialsOverlay.zip) and unzip it
   anywhere.
2. Install the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) (x64) if you do not have
   it.
3. Run `TrialsOverlay.exe` and sign in with Discord.
4. For the island, turn on Settings > General > Floating island and run the game in borderless window mode.

Windows SmartScreen shows a warning because the exe is not code-signed yet: choose "More info", then "Run anyway". The
[rules below](#what-it-never-does) and this source are the way to decide whether to trust it. After that the app
updates itself.

## Screenshots

| | |
|---|---|
| ![Modern theme: code candidates](docs/images/modern-candidates.png) | ![Outlast theme: a code found](docs/images/outlast-file.png) |
| ![Statistics and contributors](docs/images/statistics.png) | ![Settings: the layout of the panels](docs/images/settings-layout.png) |

The modifier panel:

<img src="docs/images/modifier-panel.png" alt="The modifier panel" width="420">

The screens are rendered by the repository's own preview tool (`tools/RenderPreview`) from fake sample data.

## Questions

**Does it touch the game?** No. It reads the log file the game writes and nothing else: no game memory, no injection, no
input sent to the game. See [What it never does](#what-it-never-does).

**Is it approved by Red Barrels?** No. This is a fan-made tool, not affiliated with or endorsed by Red Barrels, so using it
is your own decision.

**Why does it need Discord?** The account is what the shared codes and the updates are tied to. Only the `identify` scope
is requested.

**Do I have to share my codes?** No. They are saved on your computer. Sending one to the community is a separate step and
needs the contributor permission, which the owner gives.

How the log, seeds, REF numbers, the island and quick entry work in detail: [docs/how-it-works.md](docs/how-it-works.md).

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
the end of this section). From 2.0.0 on, updates are automatic again.

Each release has `TrialsOverlay.zip`, the same file the self-update installs, and `TrialsOverlay.zip.sig`, its release
signature. Coming from 1.4.0: unzip the latest release over your old folder or into a new one and run it. Your saved codes
and settings stay: they live in `%LOCALAPPDATA%\TrialsOverlay\`.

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
