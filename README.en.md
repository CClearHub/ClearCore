<div align="center">

<img src="assets/banner.webp" alt="ClearCore — Liquid Glass 3D" width="100%" />

# ClearCore

**Portable Windows backup & restore for game saves, app settings, and registry keys.**  
Single `.exe` with zero installation, native Rust core, and a GPU-accelerated **Liquid Glass 3D** interface.

[![Release](https://img.shields.io/github/v/release/CClearHub/ClearCore?style=flat-square&labelColor=111111&color=2b2b2b)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-2b2b2b?style=flat-square&labelColor=111111&logo=windows&logoColor=e5e5e5)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Rust](https://img.shields.io/badge/Rust-wgpu%20%2B%20Iced-2b2b2b?style=flat-square&labelColor=111111&logo=rust&logoColor=e5e5e5)](https://github.com/CClearHub/ClearCore/releases/latest)
[![License](https://img.shields.io/badge/license-All%20Rights%20Reserved-2b2b2b?style=flat-square&labelColor=111111)](LICENSE)

<br />
<a href="https://t.me/clear_hub">
  <img src="assets/telegram-banner-en.webp" alt="Telegram — ClearHub" width="720" />
</a>
<br />

[Features](#features) · [Why Rust](#why-clearcore-is-written-in-rust) · [Quick Start](#quick-start) · [Settings](#settings)

**[RU](README.md) | EN**

</div>

---

## Features

- **Automatic save scanner for 12,500+ games.** Supports Steam, Epic Games, GOG, Origin / EA, Ubisoft Connect, Microsoft Store, and custom game folders. The save database updates directly from the app.
- **Any app, any path.** Drag & drop a `.lnk` or `.exe` into the window and ClearCore locates its data in `AppData`, `ProgramData`, `Documents`, portable folders, and the Windows Registry.
- **Safe incremental backups.** Save as plain folders, ZIP archives (including differential backups), or both. *Only Constructive* mode prevents overwriting a good backup if source files go missing.
- **Smart PC & drive migration.** Automatically remaps `%USERPROFILE%`, `%APPDATA%`, drive letters, and custom path redirects on restore, and warns about running browsers or missing admin rights.
- **Scheduled automation.** Optional backup on Windows logon and before shutdown via Windows Task Scheduler (with shutdown-block protection until the backup finishes).
- **Cloud sync & mods.** Upload backups to any [rclone](https://rclone.org/) remote (Google Drive, OneDrive, Yandex Disk, etc.) and store lightweight `.pw.toml` mod references instead of gigabytes of mod files.
- **GPU-accelerated UI.** Monochrome Light/Dark modes, animated shader background with custom color, real **Liquid Glass 3D** and **Dynamic Blur** (or classic flat mode), English & Russian UI.

---

## Why ClearCore is Written in Rust

Moving from C# / WPF to **Rust + wgpu** brings clear everyday benefits:

- **Instant startup (~16 ms).** Opens immediately with zero runtime warm-up.
- **Tiny footprint.** Uses ~**31 MB RAM** and ~**0.27% CPU** at idle so it never gets in the way of your games.
- **Single portable `.exe`.** No .NET Framework, Java, or external runtimes required — just download and run.
- **Rock-solid file & registry handling.** Rust's memory safety prevents crashes and leaks when backing up thousands of files.
- **Smooth 60 FPS GPU UI.** Animated silk backdrop and **Liquid Glass 3D** run directly on DirectX 12 / Vulkan.

| Metric (Windows 11, Ryzen 7 9800X3D) | Legacy (C# / WPF) | Current (Rust) |
| --- | --- | --- |
| Cold start to first window | 568.6 ms | **16.4 ms** |
| Idle CPU usage | ~2–3% | **0.27%** |
| Idle memory (Working set) | 122 MB | **31 MB** |
| Dependencies | .NET Framework 4.x | **None (single `.exe`)** |

---

## Quick Start

1. **Download** `ClearCore.exe` from [Releases](https://github.com/CClearHub/ClearCore/releases/latest) and place it in any folder.
2. **Add games & apps:** open the game scanner (magnifying glass) or click `+` to add an app manually.
3. **Click the bolt button** to create a backup inside `Storage\` next to the executable.
4. **To restore,** open the restore menu, select what you need, and restore on the same or a new PC.

> [!NOTE]
> Run as Administrator when backing up or restoring paths inside `C:\Program Files\` or `HKLM` registry keys.

Requirements: Windows 10 or 11 (x64) with DirectX 12 or Vulkan support.

---

## Settings

- **General:** language & UI scale (`100%–200%`), scanner & cloud-store filters, backup format & retention limits, startup/shutdown automation, `Storage` path, manifest updates, `rclone` cloud sync, custom game folders, exclusions, and path redirects.
- **Appearance:**
  - **Mode:** Light / Dark.
  - **Animated background:** toggle & custom wave color.
  - **Glass:** `Liquid Glass (3D)`, `Dynamic Blur`, or `Off`.
  - **Transparency:** quick toggle for interface transparency.

---

<div align="center">

[Download Latest Release](https://github.com/CClearHub/ClearCore/releases/latest) · [Telegram — ClearHub](https://t.me/clear_hub) · [License (All Rights Reserved)](LICENSE)

</div>
