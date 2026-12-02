<div align="center">

<img src="assets/icon/hopkey-512.png" width="112" alt="Hopkey icon">

# Hopkey

**Find any file, folder or app in a keystroke — and jump to it from any Open/Save dialog.**

A fast, keyboard-first file search launcher for Windows 10/11, with pinyin search.

[![Latest release](https://img.shields.io/github/v/release/flashrick/Hopkey?label=release)](https://github.com/flashrick/Hopkey/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/flashrick/Hopkey/total)](https://github.com/flashrick/Hopkey/releases)
[![CI](https://github.com/flashrick/Hopkey/actions/workflows/ci.yml/badge.svg)](https://github.com/flashrick/Hopkey/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Download](https://github.com/flashrick/Hopkey/releases/latest) ·
[Features](#features) ·
[Keyboard shortcuts](#keyboard-shortcuts) ·
[Privacy](#privacy) ·
[Code signing policy](#code-signing-policy) ·
[Build from source](#build-from-source)

</div>

---

## Install

1. Install the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) if you don't have it.
2. Download `Hopkey-vX.Y.Z-win-x64.zip` from the [latest release](https://github.com/flashrick/Hopkey/releases/latest).
3. Unzip it into any folder (for example `D:\Program Files\Hopkey`) and run `Hopkey.exe`.

A short guide opens on first launch. Double-tap <kbd>Ctrl</kbd> to search. Later versions install themselves from the
tray menu (**Update to vX.Y.Z**) — no need to download again.

> [!NOTE]
> Every release zip is built from the tagged source by [GitHub Actions](https://github.com/flashrick/Hopkey/actions/workflows/release.yml),
> not on anyone's PC. Hopkey uses a global keyboard hook (for the double-<kbd>Ctrl</kbd> hotkey) and can register
> itself to start at logon, so some antivirus products' machine-learning heuristics may flag it. See
> [Code signing policy](#code-signing-policy) and [Privacy](#privacy) for exactly what it does.

## Features

### Launcher

- **Instant search** over every file and folder on your NTFS drives. Run as administrator, Hopkey reads the MFT
  directly and follows the USN journal, so the index is ready in seconds and stays live. Otherwise it crawls in
  parallel and watches for changes.
- **Pinyin** — initials, full or mixed (`bg`, `baogao`, `bgao` → 报告), including polyphones (行 xing/hang).
- **Abbreviations** for apps: `ppt` → PowerPoint, `vscode` → Visual Studio Code, `cmd` → Command Prompt. Programs
  rank above documents.
- **Filters**: several keywords, path keywords, `folder:` `file:` `app:` `ext:`, and one-click type chips
  (All / Folders / Apps / PDF …) that learn which ones you use.
- **Learns from you**: results you open often move up. Favorites (files or folders) always come first.
- **Actions** on any result: open, open folder, run as administrator, copy path or file, open in terminal,
  properties, exclude, add to favorites, keep out of history, delete to Recycle Bin.
- **Web search and calculator**: `g`, `bd`, `bing`, `gh` keywords, plus inline math.

### Favorites panel and floating ball

- A grid of your favorite files and folders (icons and names; long names scroll), centred on screen. Pick the size
  (3×2 up to 8×6); more favorites scroll. A side list filters by type (folders, documents, images, code …) by click
  or mouse wheel, and typing filters by name or pinyin.
- Open it with <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>F</kbd>, from the tray, or by clicking the optional desktop
  floating ball. The ball snaps to a screen edge and can tuck away, has adjustable opacity, hides while a game or
  fullscreen app is in front on its screen, and adds files you drop on it to favorites.

### QuickSwitch for Open/Save dialogs

- A toolbar under every file dialog lists your open Explorer folders, favorites, recent folders and a suggested folder.
- <kbd>Ctrl</kbd>+<kbd>G</kbd> jumps the dialog to the folder you were just looking at in Explorer; optional auto-jump
  when the dialog opens.
- **Type-to-search**: start typing in Explorer or a file dialog, and the result opens in that same window.

### Everyday

- **Stays out of games**: hotkeys switch off while a game or fullscreen app is in front.
- **Exclusions** by path, name, wildcard (`**\obj`) or regex; applied immediately.
- **Updates in place** from GitHub Releases, verified by SHA-256 and rolled back if anything fails.
- **Backup**: export and import all settings and usage history as one file.
- Light and dark themes, English and Chinese UI, tray icon, autostart.

## Keyboard shortcuts

| Keys | Action |
|---|---|
| <kbd>Ctrl</kbd> <kbd>Ctrl</kbd> (double-tap) | Open the launcher (configurable) |
| <kbd>Enter</kbd> | Open the selected result |
| <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | Open its folder |
| <kbd>Shift</kbd>+<kbd>Enter</kbd> | Run as administrator |
| <kbd>Alt</kbd>+<kbd>1</kbd>…<kbd>9</kbd> | Open result 1–9 |
| <kbd>Tab</kbd> or <kbd>→</kbd> | Show actions for the selected result |
| <kbd>Ctrl</kbd>+<kbd>Tab</kbd> / <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>Tab</kbd> | Next / previous type filter |
| <kbd>Ctrl</kbd>+<kbd>C</kbd> | Copy the path |
| <kbd>Shift</kbd>+<kbd>Del</kbd> | Move to Recycle Bin |
| <kbd>Esc</kbd> | Clear the query, then close |
| <kbd>Ctrl</kbd>+<kbd>G</kbd> (in a file dialog) | Jump to the current Explorer folder |
| <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>F</kbd> | Open the favorites panel (configurable) |

## Privacy

Hopkey runs entirely on your PC. It has no account, no telemetry, no analytics and no crash reporting.

This program will not transfer any information to other networked systems unless specifically requested by the user
or the person installing or operating it.

The only network traffic Hopkey makes:

| What | When | Sent |
|---|---|---|
| Update check: `GET api.github.com/repos/flashrick/Hopkey/releases/latest` | Shortly after start, then daily. Off in **Settings → About**. | Only the HTTP request itself, with `User-Agent: Hopkey/<version>`. |
| Update download from `github.com` | Only when you choose **Update** | Same as above |
| Web search (`g`, `bing`, …) | Only when you run one | Opens your default browser at that search engine |

Everything Hopkey stores stays local:

- Settings and history: `%AppData%\Hopkey\`
- Index cache, logs and staged updates: `%LocalAppData%\Hopkey\`

Delete those two folders (and Hopkey's own folder) to remove all traces. If you turned on autostart, turn it off in
Settings first, which removes the `Run` entry or the logon task.

### What Hopkey changes on your system

Nothing, until you turn it on in Settings:

| Setting | Off by default | What it does |
|---|---|---|
| Start with Windows | ✓ | Adds `Hopkey` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| Start as administrator at logon | ✓ | Registers a `Hopkey` scheduled task (needs your UAC approval) |
| Run as administrator | ✓ | Restarts Hopkey elevated so it can read the NTFS MFT (needs your UAC approval) |

The keyboard hook only watches for Hopkey's own hotkeys and the type-to-search keys. Keystrokes are never stored or
sent anywhere.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org).

- Only binaries built by this repository's [Release workflow](.github/workflows/release.yml) from a tagged commit are
  signed: `Hopkey.exe`, `Hopkey.dll`, `Hopkey.Core.dll`.
- Every signing request is approved by hand.

Team roles:

| Role | Members |
|---|---|
| Committers and reviewers | [@flashrick](https://github.com/flashrick) |
| Approvers | [@flashrick](https://github.com/flashrick) |

All team members use multi-factor authentication on GitHub and SignPath. Changes from outside contributors are
merged only through a reviewed pull request. See [Privacy](#privacy) for what the program does and doesn't send.

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows.

```powershell
dotnet build Hopkey.sln -c Release
dotnet run --project src/Hopkey.App -c Release
dotnet run --project tests/Hopkey.SelfTest -c Release --no-build   # self-test + performance benchmark
dotnet publish src/Hopkey.App -c Release -o publish                # ReadyToRun build, as released
```

C# / .NET 10 / WPF, with no third-party code dependencies. The design is in [docs/PLAN.md](docs/PLAN.md), and the
release process (including signing) in [docs/RELEASING.md](docs/RELEASING.md).

## License

[MIT](LICENSE).

The character → pinyin table (`src/Hopkey.Core/Pinyin/pinyin-data.txt`) is generated by `tools/gen-pinyin.cs` from
[mozillazg/pinyin-data](https://github.com/mozillazg/pinyin-data), MIT license
([copy](src/Hopkey.Core/Pinyin/pinyin-data.LICENSE.txt)).
