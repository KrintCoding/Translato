<div align="center">

<img src="src/Translato/Assets/AppIcon.png" width="88" alt="" />

# Translato

**Translate text anywhere on your screen and read it in place.**

Select text in a game, video or app, and Translato draws the translation over the original.<br>
Text is recognized on your PC. Translation is free out of the box.

<br>

<a href="../../releases/latest"><img src="https://img.shields.io/badge/Download_for_Windows-0078D4?style=for-the-badge&logo=windows11&logoColor=white" alt="Download for Windows" height="40" /></a>

<a href="https://ko-fi.com/krint"><img src="https://img.shields.io/badge/Ko--fi-Support_me-FF5E5B?style=for-the-badge&logo=kofi&logoColor=white" alt="Ko-fi" height="32" /></a> <a href="https://www.patreon.com/cw/Krint"><img src="https://img.shields.io/badge/Patreon-Support_me-F96854?style=for-the-badge&logo=patreon&logoColor=white" alt="Patreon" height="32" /></a>

<br><br>

![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square)
![x64](https://img.shields.io/badge/arch-x64-0078D4?style=flat-square)
![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-2ea44f?style=flat-square)
![.NET 10 · WinUI 3](https://img.shields.io/badge/.NET%2010-WinUI%203-512BD4?style=flat-square)
![Interface: 15 languages](https://img.shields.io/badge/interface-15%20languages-555?style=flat-square)
![No telemetry](https://img.shields.io/badge/telemetry-none-555?style=flat-square)

<img src="https://flagcdn.com/20x15/gb.png" width="20" height="15" alt=""> [English](README.md) · <img src="https://flagcdn.com/20x15/ru.png" width="20" height="15" alt=""> [Русский](README.ru.md) · <img src="https://flagcdn.com/20x15/ua.png" width="20" height="15" alt=""> [Українська](README.uk.md)

[Download](../../releases/latest) · [Features](#features) · [Install](#install) · [Languages](#languages) · [Privacy](#privacy) · [FAQ](#faq) · [Questions and bugs](#questions-and-bugs) · [Support](#support-the-project)

<br>

<img src="docs/images/hero.png" alt="An English subtitle on the left, and the same frame with a Russian translation drawn over it on the right" width="100%" />

</div>

## Features

<table>
<tr>
<td width="50%" valign="top">

### Translate with one key
Press <kbd>F8</kbd>, drag a frame around the text and read the translation where the text was. Click anywhere to hide it. No copying and no extra window to watch.

</td>
<td width="50%" valign="top">

### Pinned areas
Press <kbd>Shift</kbd>+<kbd>F8</kbd> to pin a subtitle line, dialogue box or chat. Translato translates it again every time the text changes. Resize, move or pause it, and it returns after a restart.

</td>
</tr>
<tr>
<td valign="top">

### Recognition on your PC
Built-in PaddleOCR models read the text without an internet connection and without language packs. Only the recognized text goes to the translation service. Screenshots are never saved or sent.

</td>
<td valign="top">

### Your choice of service
MyMemory works for free with no sign-up. Add a key for DeepL, Microsoft, Google, OpenAI, Claude, Gemini or OpenRouter, or keep everything on your PC with Ollama.

</td>
</tr>
<tr>
<td valign="top">

### Keeps the original layout
Columns, menus, tables and lists stay apart. The translation matches the size and colors of the original. Pick a translucent, subtitle or light style, or set the font, colors, outline and shadow yourself.

</td>
<td valign="top">

### Fits into Windows 11
Mica, light and dark themes, a tray icon and start with Windows. The interface is available in 15 languages. API keys are kept in Windows Credential Manager.

</td>
</tr>
</table>

## Screenshots

<table>
<tr>
<td width="50%"><img src="docs/images/en-home.png" alt="Home page with the source and target language" /></td>
<td width="50%"><img src="docs/images/en-look.png" alt="Translation appearance page with a live preview" /></td>
</tr>
<tr>
<td align="center"><sub><b>Home.</b> Languages and the translation service in one place</sub></td>
<td align="center"><sub><b>Translation appearance.</b> Every change shows up in the preview</sub></td>
</tr>
<tr>
<td><img src="docs/images/pinned-area.png" alt="A pinned area with its frame and toolbar" /></td>
<td><img src="docs/images/en-translation.png" alt="Translation services page" /></td>
</tr>
<tr>
<td align="center"><sub><b>Pinned area.</b> Hover to resize, move, pause or close it</sub></td>
<td align="center"><sub><b>Translation.</b> Free service or your own key</sub></td>
</tr>
</table>

## Install

### System requirements

- Windows 10 version 2004 (build 19041) or later, or Windows 11
- x64 processor
- An internet connection for translation, unless you use Ollama or your own LibreTranslate server

### Installer (recommended)

1. Download `Translato-<version>-Setup.exe` from [Releases](../../releases/latest).
2. Run it. By default Translato is installed for your account only, to `%LocalAppData%\Programs\Translato`, and needs no administrator rights. Setup also offers an install for all users.
3. The installed version updates itself. See [Updates](#updates).

### Portable

Download `Translato-<version>-Portable-x64.zip`, extract it to any folder and run `Translato.exe`. The portable version doesn't check for updates. Settings are still stored in `%AppData%\Translato`.

### "Windows protected your PC"

Translato isn't code-signed yet, so Microsoft Defender SmartScreen may block the first run of a new download. Click **More info**, then **Run anyway**. Releases are built from this repository by GitHub Actions, and you can [build Translato yourself](docs/DEVELOPMENT.md).

### Uninstall

Uninstall Translato in Windows **Settings → Apps**. Your settings in `%AppData%\Translato` and your API keys in Credential Manager stay on the PC. To remove the keys, delete them on the **Translation** page before you uninstall, or in Credential Manager (entries that start with `Translato/`).

## Get started

1. Press <kbd>F8</kbd> and drag a frame around text anywhere on the screen.
2. Read the translation. Click anywhere to hide it.
3. For text that keeps changing, such as subtitles or chat, press <kbd>Shift</kbd>+<kbd>F8</kbd> and select the area to pin it.

The source language is detected automatically. The target language and the translation service are on the **Home** page.

| Action | Default |
|---|---|
| Select and translate | <kbd>F8</kbd> |
| Pin area | <kbd>Shift</kbd>+<kbd>F8</kbd> |
| Cancel selection | <kbd>Esc</kbd> or right-click |
| Hide translation | Click anywhere. The click isn't passed to the app below. |

You can change the shortcuts on the **Shortcuts** page and use a key, a key combination, mouse button 4 or 5, or the middle mouse button. The tray menu can also translate the full screen and remove all pinned areas.

## How it works

1. **Capture.** Translato copies the selected area of the screen into memory. Its own windows are excluded from capture, so an old translation never ends up in the next one.
2. **Recognition.** The built-in PaddleOCR models (through RapidOcrNet and ONNX Runtime) or Windows OCR find lines and words on your PC.
3. **Layout.** Words are grouped into paragraphs, columns and list items. Text size and colors are taken from the original.
4. **Translation.** The text goes to the service you selected. Repeated text is taken from an in-memory cache.
5. **Overlay.** The translation is drawn in a transparent window over the original text.

A pinned area repeats these steps whenever the text in it changes.

## Languages

Translato reads the text on your screen, then a translation service translates it. The **source language** is the language of the text on the screen. Leave it on **Detect automatically** or pick one of 33 languages on the **Home** page. The **target language** can be any of the same 33 languages, as long as your translation service supports it.

The built-in recognition needs no internet connection and nothing to install. It reads 25 languages:

| Script | Languages |
|---|---|
| Latin | <img src="https://flagcdn.com/20x15/gb.png" width="20" height="15" alt=""> English · <img src="https://flagcdn.com/20x15/cz.png" width="20" height="15" alt=""> Czech · <img src="https://flagcdn.com/20x15/dk.png" width="20" height="15" alt=""> Danish · <img src="https://flagcdn.com/20x15/nl.png" width="20" height="15" alt=""> Dutch · <img src="https://flagcdn.com/20x15/fi.png" width="20" height="15" alt=""> Finnish · <img src="https://flagcdn.com/20x15/fr.png" width="20" height="15" alt=""> French · <img src="https://flagcdn.com/20x15/de.png" width="20" height="15" alt=""> German · <img src="https://flagcdn.com/20x15/hu.png" width="20" height="15" alt=""> Hungarian · <img src="https://flagcdn.com/20x15/id.png" width="20" height="15" alt=""> Indonesian · <img src="https://flagcdn.com/20x15/it.png" width="20" height="15" alt=""> Italian · <img src="https://flagcdn.com/20x15/no.png" width="20" height="15" alt=""> Norwegian · <img src="https://flagcdn.com/20x15/pl.png" width="20" height="15" alt=""> Polish · <img src="https://flagcdn.com/20x15/pt.png" width="20" height="15" alt=""> Portuguese · <img src="https://flagcdn.com/20x15/ro.png" width="20" height="15" alt=""> Romanian · <img src="https://flagcdn.com/20x15/es.png" width="20" height="15" alt=""> Spanish · <img src="https://flagcdn.com/20x15/se.png" width="20" height="15" alt=""> Swedish · <img src="https://flagcdn.com/20x15/tr.png" width="20" height="15" alt=""> Turkish · <img src="https://flagcdn.com/20x15/vn.png" width="20" height="15" alt=""> Vietnamese |
| Cyrillic | <img src="https://flagcdn.com/20x15/ru.png" width="20" height="15" alt=""> Russian · <img src="https://flagcdn.com/20x15/ua.png" width="20" height="15" alt=""> Ukrainian · <img src="https://flagcdn.com/20x15/by.png" width="20" height="15" alt=""> Belarusian |
| East Asian | <img src="https://flagcdn.com/20x15/cn.png" width="20" height="15" alt=""> Chinese (Simplified) · <img src="https://flagcdn.com/20x15/tw.png" width="20" height="15" alt=""> Chinese (Traditional) · <img src="https://flagcdn.com/20x15/jp.png" width="20" height="15" alt=""> Japanese · <img src="https://flagcdn.com/20x15/kr.png" width="20" height="15" alt=""> Korean |

Some languages need Windows OCR or aren't recognized at all:

| Language | Recognition |
|---|---|
| <img src="https://flagcdn.com/20x15/gr.png" width="20" height="15" alt=""> Greek, <img src="https://flagcdn.com/20x15/sa.png" width="20" height="15" alt=""> Arabic | Windows OCR. Install the recognition pack on the **Text recognition** page. |
| <img src="https://flagcdn.com/20x15/bg.png" width="20" height="15" alt=""> Bulgarian, <img src="https://flagcdn.com/20x15/rs.png" width="20" height="15" alt=""> Serbian, <img src="https://flagcdn.com/20x15/kz.png" width="20" height="15" alt=""> Kazakh | The built-in Cyrillic model reads them, but letters that Russian and Ukrainian don't use may be misread. For Bulgarian and Serbian, Windows OCR with the language's pack is more accurate. |
| <img src="https://flagcdn.com/20x15/il.png" width="20" height="15" alt=""> Hebrew, <img src="https://flagcdn.com/20x15/in.png" width="20" height="15" alt=""> Hindi, <img src="https://flagcdn.com/20x15/th.png" width="20" height="15" alt=""> Thai | Windows doesn't offer a recognition pack for them, so Translato can translate into these languages but can't read them on the screen. |

To use Windows OCR, open **Text recognition**, set **Recognition engine** to **Windows OCR** and install packs with **Add a language**. Windows asks for administrator permission and downloads the pack through Windows Update, which can take a few minutes. You can use Windows OCR for every language if you prefer it.

**Interface languages:** <img src="https://flagcdn.com/20x15/gb.png" width="20" height="15" alt=""> English · <img src="https://flagcdn.com/20x15/cn.png" width="20" height="15" alt=""> Chinese (Simplified) · <img src="https://flagcdn.com/20x15/tw.png" width="20" height="15" alt=""> Chinese (Traditional) · <img src="https://flagcdn.com/20x15/fr.png" width="20" height="15" alt=""> French · <img src="https://flagcdn.com/20x15/de.png" width="20" height="15" alt=""> German · <img src="https://flagcdn.com/20x15/it.png" width="20" height="15" alt=""> Italian · <img src="https://flagcdn.com/20x15/jp.png" width="20" height="15" alt=""> Japanese · <img src="https://flagcdn.com/20x15/kz.png" width="20" height="15" alt=""> Kazakh · <img src="https://flagcdn.com/20x15/kr.png" width="20" height="15" alt=""> Korean · <img src="https://flagcdn.com/20x15/pl.png" width="20" height="15" alt=""> Polish · <img src="https://flagcdn.com/20x15/br.png" width="20" height="15" alt=""> Portuguese (Brazil) · <img src="https://flagcdn.com/20x15/ru.png" width="20" height="15" alt=""> Russian · <img src="https://flagcdn.com/20x15/es.png" width="20" height="15" alt=""> Spanish · <img src="https://flagcdn.com/20x15/tr.png" width="20" height="15" alt=""> Turkish · <img src="https://flagcdn.com/20x15/ua.png" width="20" height="15" alt=""> Ukrainian. By default the interface follows the Windows display language.

## Translation services

| Service | Key | Free tier |
|---|---|---|
| **MyMemory** (default) | Not needed | 5,000 characters per day, 50,000 with an email address |
| **DeepL** | Required. Free and Pro keys are detected automatically. | 500,000 characters per month |
| **Microsoft Translator** (Azure) | Required, plus the region for a regional resource | 2 million characters per month |
| **Google Cloud Translation** | Required | 500,000 characters per month, billing account required |
| **LibreTranslate** | Optional on your own server. libretranslate.com requires one. | No limit on your own server |
| **OpenAI**, **Anthropic Claude**, **Google Gemini**, **OpenRouter** | Required | Depends on the service |
| **Ollama** | Not needed | Runs on your PC |
| **Custom server** (OpenAI-compatible, such as LM Studio or vLLM) | Optional | Depends on the server |

Free tiers are set by each service and can change.

**Fallback translation.** If a cloud service fails or runs out of quota, MyMemory translates the text instead. Turn this off on the **Translation** page under **Fallback translation**. LibreTranslate, Ollama and custom servers never fall back, so their text doesn't leave the server you chose.

Free translation is provided by [MyMemory](https://mymemory.translated.net) (Translated). Translato follows its [terms of use](https://mymemory.translated.net/terms-and-conditions): one paragraph per request, at most 4 requests at a time, repeated text from the cache, and no attempts to get around the limits.

## Privacy

| | |
|---|---|
| **Screenshots** | Kept in memory only. Never saved or sent. |
| **Recognized text** | Sent to the translation service you selected. If a cloud service fails and **Fallback translation** is on (default), it is sent to MyMemory instead. Each service has its own data policy. MyMemory, for example, keeps submitted text in its translation memory. For private text, use Ollama. |
| **MyMemory email** | Optional. Sent only to MyMemory, to raise the daily limit. |
| **API keys** | Stored in Windows Credential Manager on this PC. Each key is sent only to its own service, over HTTPS. Plain HTTP is allowed only for a server on this PC. Keys are never written to settings or logs. |
| **Updates** | See [Updates](#updates). GitHub sees your IP address and the Translato version. |
| **Files on your PC** | `%AppData%\Translato`: settings (including the MyMemory email), error log and fonts you added. `%LocalAppData%\Translato.Update`: downloaded updates, deleted after they are installed. |
| **Telemetry** | None. Translato has no server of its own. |

### Updates

The installed version asks GitHub (api.github.com) for the latest release 20 seconds after it starts and then every 12 hours. The portable version never checks.

- With **Update automatically** on (default), Translato downloads the new installer, checks its SHA-256 checksum against the one GitHub publishes for the file and installs it the next time Translato starts. An update without a checksum is skipped.
- With it off, the new version only shows up in **Settings → About**, where you can install it.
- If Translato is installed for all users, it only notifies you about a new version. Install it from **Settings → About**, which requires administrator rights.

Pre-releases are never installed automatically.

## FAQ

<details>
<summary><b>The translation doesn't appear over my game</b></summary>

Games in exclusive fullscreen mode draw over every other window. Switch the game to borderless or windowed mode.
</details>

<details>
<summary><b>Some text isn't recognized</b></summary>

Very stylized fonts and tiny text can be missed. Select a slightly larger area around the text, check that the source language is right, or try the other engine in **Text recognition → Recognition engine**.
</details>

<details>
<summary><b>F8 is already used by another app</b></summary>

Translato reports "Shortcut already in use". Pick another key, combination or mouse button on the **Shortcuts** page.
</details>

<details>
<summary><b>MyMemory says the daily limit is used up</b></summary>

Enter your email on the **Translation** page to raise the limit to 50,000 characters per day, or switch to another service.
</details>

<details>
<summary><b>Does Translato work offline?</b></summary>

The built-in recognition does. Translation needs a service: use Ollama on your PC, or a LibreTranslate or OpenAI-compatible server on your network, to translate without the internet.
</details>

<details>
<summary><b>Will the translation show up in my screenshots or stream?</b></summary>

No. Translation windows are excluded from screen capture, so Translato doesn't read its own output. As a result, they don't appear in screenshots, recordings or streams either. To hide the main window from capture too, turn on **Settings → Hide window from screen capture**.
</details>

<details>
<summary><b>Is there an ARM64 version?</b></summary>

Not yet. The project builds for ARM64, but that build hasn't been tested, so releases are x64 only.
</details>

## Build from source

You need the .NET 10 SDK:

```powershell
dotnet build src/Translato/Translato.csproj -c Release -p:Platform=x64
```

The first build downloads the recognition models (about 51 MB). Tests, the installer, releases and the project layout are described in [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md).

## Questions and bugs

- **Found a bug?** [Open an issue](https://github.com/KrintCoding/Translato/issues/new/choose) and describe the steps that lead to it. The form asks for your Windows and Translato versions.
- **Have an idea or a question?** [Open an issue](https://github.com/KrintCoding/Translato/issues/new/choose) as well. Before posting, check the [FAQ](#faq) and [existing issues](https://github.com/KrintCoding/Translato/issues).
- **Found a security problem?** Don't post it publicly. Report it privately as described in [SECURITY.md](SECURITY.md).

You can write in English, Russian or Ukrainian.

## Contributing

Bug reports, interface translations and pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) first. To report a vulnerability, follow [SECURITY.md](SECURITY.md) instead of opening a public issue.

## Support the project

Translato is free and has no ads. If it saves you time, you can support its development:

<a href="https://ko-fi.com/krint"><img src="https://img.shields.io/badge/Ko--fi-Support_me-FF5E5B?style=for-the-badge&logo=kofi&logoColor=white" alt="Ko-fi" height="32" /></a> <a href="https://www.patreon.com/cw/Krint"><img src="https://img.shields.io/badge/Patreon-Support_me-F96854?style=for-the-badge&logo=patreon&logoColor=white" alt="Patreon" height="32" /></a>

- [Ko-fi](https://ko-fi.com/krint): a one-time tip
- [Patreon](https://www.patreon.com/cw/Krint): a monthly subscription

A star on GitHub and a bug report help too.

## License

Copyright © 2026 Krint.

Translato is free software under the [GNU General Public License v3.0](LICENSE) or any later version. You may use, study, share and modify it. If you distribute a modified version or a program based on Translato's code, you must release its source code under the same license and keep the copyright notices.

## Credits

- Text recognition uses [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) models (Apache-2.0) in the ONNX format from [RapidOCR](https://github.com/RapidAI/RapidOCR), run by [RapidOcrNet](https://github.com/BobLd/RapidOcrNet) and [ONNX Runtime](https://github.com/microsoft/onnxruntime).
- Free translation is provided by [MyMemory](https://mymemory.translated.net) by Translated.
- The style preview uses a frame from *Tears of Steel*, © Blender Foundation | [mango.blender.org](https://mango.blender.org), licensed under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), cropped and resized.

All third-party components and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
