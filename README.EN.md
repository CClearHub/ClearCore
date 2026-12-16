<div align="center">

![ClearCore Banner](assets/banner.webp)

# ClearCore — Game Saves, App Settings & Registry Backup Manager

[![Release](https://img.shields.io/github/v/release/CClearHub/ClearCore?style=flat-square&color=6366f1&label=Release)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/CClearHub/ClearCore/total?style=flat-square&color=0ea5e9&label=Downloads)](https://github.com/CClearHub/ClearCore/releases)
[![Stars](https://img.shields.io/github/stars/CClearHub/ClearCore?style=flat-square&color=f59e0b)](https://github.com/CClearHub/ClearCore/stargazers)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/CClearHub/ClearCore/releases/latest)
[![License](https://img.shields.io/github/license/CClearHub/ClearCore?style=flat-square&color=10b981)](LICENSE)
[![Open Source](https://img.shields.io/badge/Open%20Source-%E2%9D%A4-ef4444?style=flat-square)](https://github.com/CClearHub/ClearCore)

[![Download ClearCore.exe](https://img.shields.io/badge/Download-ClearCore.exe-6366f1?style=for-the-badge&logo=github&logoColor=white)](https://github.com/CClearHub/ClearCore/releases/latest)

<p><a href="https://t.me/clear_hub"><img src="assets/telegram-banner-clearhub-en.svg" alt="Telegram — ClearHub" width="100%" /></a></p>

**🌐 Language: [English](README.EN.md) | 🌐 Язык: [Русский](README.md)**

</div>

---

**ClearCore** is a fast, standalone portable Windows utility (native Rust + Iced 0.13 GPU/WGSL rendering, zero external runtime dependencies) designed to back up and restore game saves, application configurations, and Windows registry keys.

---

<h2><code> KEY FEATURES </code></h2>

- **🎮 Game Save Scanner:** Automatically detects installed games and their saves across custom folders using the [PCGamingWiki](https://www.pcgamingwiki.com/) database.
- **🚀 Universal App Discovery:** Drag & drop any `.lnk` shortcut or `.exe` — ClearCore automatically locates settings across `AppData`, `ProgramData`, `Documents`, portable folders, Windows Store packages, and Registry keys with zero file size limits.
- **🧹 Smart Filtering & Light Mods Mode:** Automatically skips temporary caches, logs, and crash dumps while keeping important configs, databases, and mods. Optional light mod backup mode re-downloads mods on restore.
- **📦 Folders + ZIP Archives:** Mirrors active items into `Storage\Games` and `Storage\Apps`, and creates compressed snapshots in `Storage\Archives\Backup_*.zip` with automatic rotation.
- **🛡️ Safe "Constructive" Mode:** Protects existing backups from being overwritten if source files on disk are accidentally deleted, with retry and zero-byte protection.
- **🔄 Smart Restore:** Automatically adapts `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%PROGRAMDATA%`, drive letters, and path redirects on a fresh Windows install, safely handles related Windows services, and generates `RESTORE_MANUALLY.bat` for manual recovery.
- **☁️ Cloud Sync & OTA Updates:** Built-in cloud sync support and automatic over-the-air updates right from the app.
- **🎨 Modern UI:** Dark, Light, and Glass themes, custom color palette, animated constellation background, and full English / Russian localization.

---

<h2><code> QUICK START </code></h2>

1. Download **`ClearCore.exe`** from the **[Releases](https://github.com/CClearHub/ClearCore/releases/latest)** page.
2. Place it in any folder (completely portable — creates `config.json` and `Storage\` next to itself).
3. Run **`ClearCore.exe`**.
   > Run **as Administrator** if backing up or restoring paths inside `C:\Program Files\` or `HKLM` registry keys.

---

<h2><code> BUILD FROM SOURCE </code></h2>

<details>
<summary><em><code> Click to expand build instructions and repository layout </code></em></summary>

### Build Rust Edition (v2.0.0+)
Requires the Rust toolchain (`cargo`):

```bat
_source_rust_build.bat
```

Or via PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File build_rust.ps1
```

### Repository Layout
- `rust_src/` — ClearCore v2.0.0+ Rust workspace (`clearcore-app`, `clearcore-core`, `clearcore-win`)
- `_source/` — Legacy C# / WPF reference source, localization (`RU` / `EN`), and build scripts
- `assets/` — Repository cover banner and graphics

</details>

---

<div align="center">
  <sub>Built with native Rust + Iced GPU • <a href="LICENSE">MIT License</a></sub>
</div>
