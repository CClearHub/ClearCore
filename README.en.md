<div align="center">

<img src="assets/banner.webp" alt="ClearCore" width="100%" />

# ClearCore

**Portable backup and restore for game saves, application settings and registry keys on Windows. Native Rust, GPU-rendered UI, no installer.**

[![Release](https://img.shields.io/github/v/release/CClearHub/ClearCore?style=flat-square&labelColor=161b22&color=30363d)](https://github.com/CClearHub/ClearCore/releases/latest)
[![License](https://img.shields.io/github/license/CClearHub/ClearCore?style=flat-square&labelColor=161b22&color=30363d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-30363d?style=flat-square&labelColor=161b22&logo=windows&logoColor=c9d1d9)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Rust](https://img.shields.io/badge/Rust-Iced%200.13-30363d?style=flat-square&labelColor=161b22&logo=rust&logoColor=c9d1d9)](rust_src)

[Features](#features) · [Installation](#installation) · [Usage](#usage) · [Build from source](#build-from-source)

**[RU](README.md) | EN**

<br />
<a href="https://t.me/clear_hub">
  <img src="assets/telegram-banner-en.svg" alt="Telegram — ClearHub" width="680" />
</a>

</div>

---

<!-- TODO: add a screenshot of the main window to assets/ and reference it here -->

## Features

- **Game save scanner.** Finds installed games and their save locations from a manifest of 12,500+ titles, across Steam, Epic, GOG, Origin / EA, Ubisoft and Microsoft Store libraries plus custom game folders. The manifest updates from inside the app.
- **Any program, any path.** Drop a `.lnk` or `.exe` on the window and ClearCore detects its data in `AppData`, `ProgramData`, Documents, portable folders and the registry. Folders, files and registry keys can also be added by hand.
- **Safe, incremental backups.** Output is plain folders, ZIP archives, or both. Differential ZIPs and configurable retention keep disk usage down. *Only Constructive* mode refuses to overwrite a good backup when the source files have disappeared.
- **Smart restore.** Remaps `%USERPROFILE%`, `%APPDATA%`, drive letters and custom path redirects when moving to another PC or disk, warns about running browsers and missing administrator rights, and can restore only the items you select.
- **Automation.** Backup at Windows logon and before shutdown through Task Scheduler. A shutdown guard keeps Windows waiting until the backup finishes. The app keeps `config.json` and the real scheduler state in sync.
- **Cloud sync.** Pushes the backup folder to any [rclone](https://rclone.org/) remote (Google Drive, OneDrive, Yandex Disk and others), manually or after every backup.
- **Light mods mode.** For modded games, stores `.pw.toml` references instead of the mod files and downloads them again on restore.
- **Native UI.** Rust and Iced 0.13 on wgpu (Vulkan or DX12). Built-in animated shader background, 28 theme presets plus custom colors, custom wallpapers with blur and effects, Russian and English. The layout adapts from 900×620 up to full screen.

## Installation

1. Download `ClearCore.exe` from [Releases](https://github.com/CClearHub/ClearCore/releases/latest).
2. Put it in any folder. The app is portable and creates `config.json` and `Storage\` next to the executable.
3. Run it. It checks GitHub Releases for updates and can replace itself in place.

> [!NOTE]
> Run as Administrator to back up or restore paths under `C:\Program Files\` and `HKLM` registry keys.

Requirements: Windows 10 or 11 (x64), a GPU with Vulkan or DirectX 12 support. No .NET or other runtime is needed.

## Usage

**Typical flow**

1. Open the scanner (magnifier) and add the games it found, or use `+` to add a program or custom paths.
2. Press the lightning button to back up now. Output goes to `Storage\Games`, `Storage\Apps` and `Storage\Archives\Backup_*.zip`.
3. Use the restore button to pick items and put them back, on this PC or a new one.

**Settings → General** controls backup format (`simple`, `zip`, `both`), number of full and differential archives to keep, auto-backup on logon and on shutdown, *Only Constructive*, light mods mode, the storage folder, the manifest URL, rclone, extra game folders, exclusions and path redirects.

**Settings → Appearance** controls theme mode (light, dark, system), preset or custom accent, background and text colors, contrast, glass style, the animated background and wallpapers.

<details>
<summary>Command-line flags</summary>

Used by the scheduled tasks and available for scripting. Without flags the GUI starts.

| Flag | Action |
| --- | --- |
| `--now`, `--force-backup` | Run a backup immediately and exit |
| `--startup`, `--logon`, `--backup-on-start`, `--silent`, `--auto`, `-s` | Logon trigger: re-sync scheduled tasks, then back up |
| `--shutdown`, `--backup-on-shutdown` | Shutdown trigger: back up under a shutdown block |

Startup and shutdown triggers exit without backing up when the matching option is off in `config.json`.

</details>

<details>
<summary>Files and layout on disk</summary>

| Path | Purpose |
| --- | --- |
| `config.json` | All settings; compatible with configs from the 1.x C# versions |
| `backup.log` | Operation log |
| `Storage\Games`, `Storage\Apps` | Mirrored folder backups |
| `Storage\Archives\Backup_*.zip` | ZIP and differential archives |
| `%APPDATA%\ClearCore\manifest.yaml` | Local copy of the game manifest |

Scheduled tasks are named `ClearCore_Startup` and `ClearCore_Shutdown`.

</details>

## Performance

Measured on Windows 11, Ryzen 7 9800X3D, default config with the animated background on. Legacy C# / WPF `v1.0.8` against Rust `v2.0.0`.

| Metric | C# / WPF | Rust |
| --- | --- | --- |
| Cold start to first window (median of 3) | 568.6 ms | 16.4 ms |
| Idle CPU, 10 s window | 37.0% of system | 0.27% of system |
| Working set at idle | 122 MB | 31 MB |
| Executable size | 0.75 MB (needs .NET Framework 4.x) | 13.5 MB (self-contained) |


## Build from source

<details>
<summary>Prerequisites and commands</summary>

Requires the stable Rust toolchain with the MSVC target on Windows.

```bat
:: release build, copies ClearCore.exe to the repository root
_source_rust_build.bat
```

```powershell
powershell -ExecutionPolicy Bypass -File build_rust.ps1
```

Checks used before each release:

```bat
cargo clippy --manifest-path rust_src/Cargo.toml --workspace --all-targets -- -D warnings
cargo test   --manifest-path rust_src/Cargo.toml --workspace
```

Workspace layout:

| Crate | Role |
| --- | --- |
| `rust_src/clearcore-core` | Config, scanner, backup and restore engine, filters, rclone, updater |
| `rust_src/clearcore-win` | Windows integration: registry, Task Scheduler, UAC, shutdown block, window chrome |
| `rust_src/clearcore-app` | Iced application, views and WGSL background |
| `_source/` | Archived C# / WPF implementation (v1.x), kept for reference |

</details>

## Links

[Releases](https://github.com/CClearHub/ClearCore/releases) · [Telegram](https://t.me/clear_hub) · [MIT License](LICENSE)
