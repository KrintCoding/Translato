# Development

## Requirements

- Windows 10 version 2004 or later, or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (the version is pinned in `global.json`)
- Visual Studio 2026 or VS Code with C# Dev Kit, if you want an IDE
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`), only for building the installer

```powershell
winget install Microsoft.DotNet.SDK.10
```

## Build

```powershell
dotnet build src/Translato/Translato.csproj -c Release -p:Platform=x64
```

The recognition models (about 51 MB) are not stored in the repository. If `src/Translato/OcrModels` is missing them, the build runs `tools/get-ocr-models.ps1`, which downloads them and checks their SHA-256. The first build therefore needs an internet connection. Run the script yourself to download the models again.

To build a folder ready for distribution:

```powershell
dotnet publish src/Translato/Translato.csproj -c Release -r win-x64 -p:Platform=x64 -o artifacts/publish
```

Publishing fails if the models are missing. It also copies `LICENSE.txt`, `THIRD-PARTY-NOTICES.md` and the third-party license texts (`licenses\`) into the output.

Local builds have no repository URL, so they never check for updates. CI sets it with `-p:RepositoryUrl=https://github.com/<owner>/<repo>`.

## Tests

`tools/Translato.Smoke` checks recognition, translation and layout without showing anything on the screen.

```powershell
dotnet run --project tools/Translato.Smoke -- --selftest
dotnet run --project tools/Translato.Smoke -- --suite artifacts/suite --fake
```

| Option | What it does |
|---|---|
| `--selftest` | Quick checks: language detection, text splitting for MyMemory, server address rules, key masking, rendering. Returns a non-zero exit code on failure. |
| `--suite <folder> [filter]` | Renders 10 test scenes (dialogue, table, two columns, quest log, settings menu, mixed sizes, light page, stylized text, chat, a GitHub README list) and saves an "original \| translation" image for each. `filter` runs only scenes whose name contains it. |
| `<image> [output.png] [source] [target]` | Translates your own image. Defaults: `smoke-result.png`, `en`, `ru`. |
| `--preview <folder> [width height]` | Renders the style preview for every preset. |

Options for `--suite` and image mode:

| Option | Effect |
|---|---|
| `--fake` | Replaces translation with a placeholder of similar length. No network access. |
| `--auto` | Detects the source language automatically. |
| `--windows-ocr` | Uses Windows OCR instead of the built-in recognition. |
| `--plain` | Turns off image enhancement for Windows OCR. |
| `--original` | Draws the original text below the translation. |
| `--grouped` | Same, with the source text collected at the bottom. |
| `--romaji` | Adds the reading in Latin letters under Japanese text. |
| `--area x,y,w,h` | Recognizes only this part of the image, like a small selection on the screen. |
| `--preset <name>` | Uses another translation style, for example `light`. |

The **Build** workflow (`.github/workflows/build.yml`) runs on every push to `main` and every pull request. It builds the app, runs `--selftest` and runs the suite with `--fake`, then uploads the images as the `smoke-suite` artifact.

## Installer

Publish to `artifacts/publish` first, then:

```powershell
iscc /DAppVersion=1.0.0 installer/Translato.iss
```

The result is `artifacts/installer/Translato-1.0.0-Setup.exe`. The terms shown during setup are in `installer/terms.<lang>.txt`.

For a test install on a PC where Translato is already installed, pass a different `/DAppIdValue={{...}}`. Otherwise the test install replaces the existing one.

## Releases

Push a tag such as `v1.1.0`. The **Release** workflow (`.github/workflows/release.yml`) then:

1. Runs `--selftest` and stops if a check fails.
2. Publishes the app with the version from the tag and the repository URL.
3. Builds the installer and the portable zip.
4. Creates a **draft** release with both files.

Check the draft and publish it. Installed copies find the update within 12 hours. A tag with a suffix, such as `v1.2.0-beta.1`, creates a pre-release, which automatic updates ignore.

## Project layout

```
src/Translato/
  Core/          settings, key storage, language detection, layout, pinned areas, updates
  Native/        Win32: hotkeys and mouse hooks, overlay, area selection, area frame and toolbar, tray
  Ocr/           built-in recognition (PaddleOCR models via RapidOcrNet), Windows OCR with image enhancement, recognition pack install
  Translation/   translation services, cache, MyMemory fallback
  Pages/         WinUI 3 pages
  Strings/       interface translations (<lang>.json; missing keys fall back to en.json)
installer/       Inno Setup script and setup terms
tools/           Translato.Smoke (headless checks), get-ocr-models.ps1, make-icon.ps1
```

**Overlay windows.** Translations are drawn in plain Win32 windows with per-pixel alpha (`UpdateLayeredWindow`). They are excluded from screen capture (`WDA_EXCLUDEFROMCAPTURE`), so they don't end up in the next recognition pass.

## Debugging switches

Set these environment variables before starting Translato.

| Variable | Effect |
|---|---|
| `TRANSLATO_SHOW_IN_CAPTURE=1` | Translation windows become visible to screen capture |
| `TRANSLATO_TEST_PIN=x,y,width,height` | Pins an area on start, without touching saved pinned areas |
| `TRANSLATO_FAKE_TRANSLATE=<ms>` | No network: every translation is `[target] original`, returned after the given delay |
| `TRANSLATO_DUMP_OVERLAY=<folder>` | Saves every frame drawn by the overlay, area frame and toolbar as PNG |
