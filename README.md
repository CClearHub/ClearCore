<div align="center">

<img src="assets/banner.webp" alt="ClearCore" width="100%" />

# ClearCore

**Портативное резервное копирование и восстановление сохранений игр, настроек программ и веток реестра в Windows. Нативный Rust, интерфейс на GPU, без установки.**

[![Release](https://img.shields.io/github/v/release/CClearHub/ClearCore?style=flat-square&labelColor=161b22&color=30363d)](https://github.com/CClearHub/ClearCore/releases/latest)
[![License](https://img.shields.io/github/license/CClearHub/ClearCore?style=flat-square&labelColor=161b22&color=30363d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-30363d?style=flat-square&labelColor=161b22&logo=windows&logoColor=c9d1d9)](https://github.com/CClearHub/ClearCore/releases/latest)
[![Rust](https://img.shields.io/badge/Rust-Iced%200.13-30363d?style=flat-square&labelColor=161b22&logo=rust&logoColor=c9d1d9)](rust_src)

[Возможности](#возможности) · [Установка](#установка) · [Использование](#использование) · [Сборка](#сборка-из-исходников)

**RU | [EN](README.en.md)**

<br />
<a href="https://t.me/clear_hub">
  <img src="assets/telegram-banner.svg" alt="Telegram — ClearHub" width="680" />
</a>

</div>

---

<!-- TODO: добавить скриншот главного окна в assets/ и подключить здесь -->

## Возможности

- **Сканер сохранений игр.** Находит установленные игры и места их сохранений по манифесту из 12 500+ игр: библиотеки Steam, Epic, GOG, Origin / EA, Ubisoft, Microsoft Store и свои папки с играми. Манифест обновляется прямо из приложения.
- **Любая программа, любой путь.** Перетащите `.lnk` или `.exe` в окно, и ClearCore найдёт данные в `AppData`, `ProgramData`, «Документах», портативных папках и реестре. Папки, файлы и ветки реестра можно добавить и вручную.
- **Безопасные инкрементальные копии.** Результат: обычные папки, ZIP-архивы или оба варианта. Дифференциальные ZIP и настраиваемое хранение экономят место. Режим *Only Constructive* не перезаписывает хорошую копию, если исходные файлы пропали.
- **Умное восстановление.** Подменяет `%USERPROFILE%`, `%APPDATA%`, буквы дисков и ваши правила перенаправления путей при переносе на другой ПК или диск, предупреждает о запущенных браузерах и нехватке прав администратора, восстанавливает только выбранное.
- **Автоматизация.** Бэкап при входе в Windows и перед выключением через Планировщик задач. Защита завершения работы удерживает Windows, пока копия не будет готова. `config.json` и реальное состояние планировщика синхронизируются.
- **Облако.** Отправка папки бэкапов на любое хранилище [rclone](https://rclone.org/) (Google Drive, OneDrive, Яндекс Диск и другие) вручную или после каждого бэкапа.
- **Лёгкий режим модов.** Для игр с модами хранит ссылки `.pw.toml` вместо самих файлов модов и скачивает их заново при восстановлении.
- **Нативный интерфейс.** Rust и Iced 0.13 на wgpu (Vulkan или DX12). Анимированный шейдерный фон, 28 тем плюс свои цвета, свои обои с размытием и эффектами, русский и английский языки. Вёрстка адаптируется от 900×620 до полного экрана.

## Установка

1. Скачайте `ClearCore.exe` на странице [Releases](https://github.com/CClearHub/ClearCore/releases/latest).
2. Положите в любую папку. Приложение портативное и создаёт `config.json` и `Storage\` рядом с exe.
3. Запустите. Оно проверяет обновления в GitHub Releases и умеет заменить себя на месте.

> [!NOTE]
> Для копирования и восстановления путей в `C:\Program Files\` и веток `HKLM` запускайте от имени администратора.

Требования: Windows 10 или 11 (x64), видеокарта с поддержкой Vulkan или DirectX 12. .NET и другие среды выполнения не нужны.

## Использование

**Обычный сценарий**

1. Откройте сканер (лупа) и добавьте найденные игры, либо нажмите `+`, чтобы добавить программу или свои пути.
2. Нажмите кнопку с молнией, чтобы сделать бэкап. Результат: `Storage\Games`, `Storage\Apps` и `Storage\Archives\Backup_*.zip`.
3. Кнопкой восстановления выберите элементы и верните их на этом или новом ПК.

**Настройки → Общие:** формат копий (`simple`, `zip`, `both`), число полных и дифференциальных архивов, автобэкап при входе и перед выключением, *Only Constructive*, лёгкий режим модов, папка хранения, адрес манифеста, rclone, дополнительные папки с играми, исключения и перенаправление путей.

**Настройки → Оформление:** режим темы (светлая, тёмная, системная), пресет или свои цвета акцента, фона и текста, контраст, стекло, анимированный фон и обои.

<details>
<summary>Флаги командной строки</summary>

Их использует планировщик, их же можно применять в скриптах. Без флагов запускается интерфейс.

| Флаг | Действие |
| --- | --- |
| `--now`, `--force-backup` | Сразу сделать бэкап и выйти |
| `--startup`, `--logon`, `--backup-on-start`, `--silent`, `--auto`, `-s` | Триггер входа: синхронизировать задачи планировщика и сделать бэкап |
| `--shutdown`, `--backup-on-shutdown` | Триггер выключения: бэкап под защитой завершения работы |

Если нужная опция выключена в `config.json`, триггеры входа и выключения завершаются без бэкапа.

</details>

<details>
<summary>Файлы и структура на диске</summary>

| Путь | Назначение |
| --- | --- |
| `config.json` | Все настройки; совместим с конфигами версий 1.x на C# |
| `backup.log` | Журнал операций |
| `Storage\Games`, `Storage\Apps` | Копии в виде папок |
| `Storage\Archives\Backup_*.zip` | ZIP и дифференциальные архивы |
| `%APPDATA%\ClearCore\manifest.yaml` | Локальная копия манифеста игр |

Задачи планировщика называются `ClearCore_Startup` и `ClearCore_Shutdown`.

</details>

## Производительность

Замеры на Windows 11, Ryzen 7 9800X3D, конфиг по умолчанию, анимированный фон включён. Прежняя версия C# / WPF `v1.0.8` против Rust `v2.0.0`.

| Метрика | C# / WPF | Rust |
| --- | --- | --- |
| Холодный старт до первого окна (медиана из 3) | 568,6 мс | 16,4 мс |
| CPU в простое, окно 10 с | 37,0% системы | 0,27% системы |
| Working set в простое | 122 МБ | 31 МБ |
| Размер exe | 0,75 МБ (нужен .NET Framework 4.x) | 13,5 МБ (автономный) |

## Сборка из исходников

<details>
<summary>Требования и команды</summary>

Нужен стабильный Rust toolchain с целью MSVC под Windows.

```bat
:: релизная сборка, копирует ClearCore.exe в корень репозитория
_source_rust_build.bat
```

```powershell
powershell -ExecutionPolicy Bypass -File build_rust.ps1
```

Проверки перед каждым релизом:

```bat
cargo clippy --manifest-path rust_src/Cargo.toml --workspace --all-targets -- -D warnings
cargo test   --manifest-path rust_src/Cargo.toml --workspace
```

Структура workspace:

| Крейт | Роль |
| --- | --- |
| `rust_src/clearcore-core` | Конфиг, сканер, движок бэкапа и восстановления, фильтры, rclone, обновления |
| `rust_src/clearcore-win` | Интеграция с Windows: реестр, Планировщик задач, UAC, защита завершения, рамка окна |
| `rust_src/clearcore-app` | Приложение на Iced, экраны и WGSL-фон |
| `_source/` | Архив реализации на C# / WPF (v1.x), оставлен для справки |

</details>

## Ссылки

[Releases](https://github.com/CClearHub/ClearCore/releases) · [Telegram](https://t.me/clear_hub) · [Лицензия MIT](LICENSE)
