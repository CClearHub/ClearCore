<div align="center">

![ClearCore Banner](assets/banner.webp)

# ClearCore — Резервные копии игр, программ и реестра

[![Release](https://img.shields.io/github/v/release/CClearHub/ClearCore?style=flat-square&color=6366f1&label=Release)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/CClearHub/ClearCore/total?style=flat-square&color=0ea5e9&label=Downloads)](https://github.com/CClearHub/ClearCore/releases)
[![Stars](https://img.shields.io/github/stars/CClearHub/ClearCore?style=flat-square&color=f59e0b)](https://github.com/CClearHub/ClearCore/stargazers)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/CClearHub/ClearCore/releases/latest)
[![License](https://img.shields.io/github/license/CClearHub/ClearCore?style=flat-square&color=10b981)](LICENSE)
[![Open Source](https://img.shields.io/badge/Open%20Source-%E2%9D%A4-ef4444?style=flat-square)](https://github.com/CClearHub/ClearCore)

[![Скачать ClearCore.exe](https://img.shields.io/badge/Download-ClearCore.exe-6366f1?style=for-the-badge&logo=github&logoColor=white)](https://github.com/CClearHub/ClearCore/releases/latest)

<p><a href="https://t.me/clear_hub"><img src="assets/telegram-banner-clearhub.svg" alt="Telegram — ClearHub" width="100%" /></a></p>

**🌐 Язык: [Русский](README.md) | 🌐 Language: [English](README.EN.md)**

</div>

---

**ClearCore** — быстрая, полностью портативная утилита для Windows (нативный Rust + GPU-рендер Iced 0.13 / WGSL, без установки и внешних зависимостей), созданная для резервного копирования и умного восстановления сохранений игр, настроек программ и веток реестра.

---

<h2><code> ЧТО УМЕЕТ CLEARCORE </code></h2>

- **🎮 Автосканер игр:** сам находит установленные игры и их сохранения с помощью обновляемой базы [PCGamingWiki](https://www.pcgamingwiki.com/).
- **🚀 Универсальный поиск настроек программ:** просто перетащите ярлык `.lnk` или `.exe` — ClearCore сам найдёт данные в `AppData`, `ProgramData`, `Документах`, портативных папках, приложениях магазина Windows и реестре — без ограничений на размер файлов.
- **🧹 Умная фильтрация и лёгкий режим модов:** автоматически пропускает временный кэш, логи и отчёты о сбоях, сохраняя только важные настройки, базы и модификации. В настройках можно включить лёгкий бэкап модов с их автоматическим скачиванием при восстановлении.
- **📦 Папки + ZIP-архивы:** копирует актуальное состояние в `Storage\Games` и `Storage\Apps`, а также упаковывает снимки в `Storage\Archives\Backup_*.zip` с автоочисткой старых архивов.
- **🛡️ Безопасный режим (`Only Constructive`):** не перезатирает уже существующий бэкап, если исходные файлы на диске были случайно удалены, и защищает файлы от повреждения.
- **🔄 Умное восстановление:** при переносе на чистую Windows автоматически подстраивает `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%PROGRAMDATA%`, буквы дисков и перенаправления, умеет временно останавливать связанные службы Windows и генерирует `ВОССТАНОВИТЬ_ВРУЧНУЮ.bat` и `ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt`.
- **☁️ Облачная синхронизация и OTA-обновления:** поддержка облачных хранилищ и автоматическое обновление программы по воздуху прямо из интерфейса.
- **🎨 Современный интерфейс:** тёмная, светлая и стеклянная темы, настройка своих цветов, анимированный фон созвездий, русский и английский языки.

---

<h2><code> БЫСТРЫЙ СТАРТ </code></h2>

1. Скачайте готовый **`ClearCore.exe`** со страницы **[Releases](https://github.com/CClearHub/ClearCore/releases/latest)**.
2. Положите его в любую папку (программа портативная — рядом автоматически появятся `config.json` и папка `Storage\`).
3. Запустите **`ClearCore.exe`**.
   > Для резервного копирования или восстановления путей внутри `C:\Program Files\` и системных веток реестра `HKLM` запускайте программу **от имени администратора**.

---

<h2><code> ПОДРОБНОСТИ И СБОРКА ИЗ ИСХОДНИКОВ </code></h2>

<details>
<summary><em><code> Нажмите, чтобы раскрыть инструкцию по сборке и структуре проекта </code></em></summary>

### Сборка Rust-версии (v2.0.0+)
Требуется установленный Rust toolchain (`cargo`):

```bat
_source_rust_build.bat
```

Либо через PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File build_rust.ps1
```

### Структура репозитория
- `rust_src/` — исходный код ClearCore v2.0.0+ на Rust (`clearcore-app`, `clearcore-core`, `clearcore-win`)
- `_source/` — архивный эталон на C# / WPF, локализация (`RU` / `EN`) и скрипты сборки
- `assets/` — графика и баннер репозитория

</details>

---

<div align="center">
  <sub>Сделано на нативном Rust + Iced GPU • <a href="LICENSE">MIT License</a></sub>
</div>
