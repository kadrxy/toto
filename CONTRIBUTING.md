# Contributing to TOTO

Thanks for helping. Translations are the easiest way to start.

This repository is a published snapshot of the app's source. Accepted changes are carried into the app by the
maintainer and ship in the next release. There is no CLA.

## Translations

The app has ten languages. Each one is a file in `locales/`: `ar-SA`, `de-DE`, `en-US`, `es-ES`, `fr-FR`, `it-IT`,
`pl-PL`, `ru-RU`, `tr-TR` and `zh-CN` (`locales/<id>.json`). Turkish is the source language.

- Edit the `app` group: the app's own texts. Fixes to wording, typos and untranslated lines are all welcome.
- Leave the `game`, `trials` and `maps` groups alone. They hold the game's own terms and names. Change them only to
  match the game's official wording in that language, and say where you saw it.
- Keep every placeholder (for example `{name}` or `{count}`) as it is. Tests check that each text has the same placeholders in
  every language.
- A new language: please open an issue first, so we can agree on it before you do the work.

To check your change:

```
dotnet test
dotnet run --project tools/RenderPreview -- <outDir>
```

`dotnet test` must pass. RenderPreview draws every screen in every language to PNG files in `<outDir>`, with no game
needed, so you can look for text that does not fit. Screenshots of a problem screen help in a pull request.

## Bugs and ideas

Please use the issue templates: "Bug report" or "Feature request". Questions about seeds and codes go to
[Discussions](https://github.com/kadrxy/toto/discussions).

Never paste a sign-in code, a session file or anything from `%LOCALAPPDATA%\TrialsOverlay` into an issue (screenshots are
fine).

## Code changes

Small, focused pull requests are best. The app follows strict safety rules (see "What it never does" in the README) and
`dotnet test` enforces them, so a change that breaks a rule will fail the tests. For anything bigger than a fix, open an
issue first.
