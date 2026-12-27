# Contributing to TOTO

Thanks for helping. Translations are the easiest way to start.

This repository is a published snapshot of the app's source. Accepted changes are carried into the app by the
maintainer and ship in the next release. There is no CLA.

## Translations

The app has ten languages. Each one is a file in `locales/`: `ar-SA`, `de-DE`, `en-US`, `es-ES`, `fr-FR`, `it-IT`,
`pl-PL`, `ru-RU`, `tr-TR` and `zh-CN` (`locales/<id>.json`). Turkish is the source language.

- Edit the `app` group: the app's own texts. Fixes to wording, typos and untranslated lines are all welcome.
- Leave the `game`, `trials`, `maps` and `variators` groups alone. They hold the game's own terms and names. Change them
  only to match the game's official wording in that language, and say where you saw it.
- Keep every placeholder (for example `{name}` or `{version}`) as it is. Tests check that each text has the same
  placeholders in every language.
- English is in two places: `locales/en-US.json` and `src/TrialsOverlay.Core/EnglishText.cs`. Change both; a test compares
  them.
- A new language: please open an issue first, so we can agree on it before you do the work.

To check your change, on Windows with the .NET 8 SDK:

```
dotnet test
dotnet publish src/TrialsOverlay.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o publish
powershell tools/prepare-assets.ps1
publish\TrialsOverlay.exe --preview
```

`dotnet test` must pass. The last line opens the app with sample trials: no game and no sign-in needed, and nothing is
saved. Close a running TOTO first. Pick the language in Settings > General and look for text that does not fit. The game
art is not in this repository, so its pictures are missing there. Screenshots of a problem screen help in a pull request.

## Bugs and ideas

Please use the issue templates: "Bug report" or "Feature request". Questions go to
[Discussions](https://github.com/kadrxy/toto/discussions).

Never paste a sign-in code, a session file or anything from `%LOCALAPPDATA%\TrialsOverlay` into an issue (screenshots are
fine).

## Code changes

Small, focused pull requests are best. The app follows strict safety rules (see
["What it never does"](README.md#what-it-never-does) in the README) and `dotnet test` enforces them, so a change that
breaks a rule will fail the tests. For anything bigger than a fix, open an issue first.
