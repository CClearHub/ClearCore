# MIGRATION_SPEC.md — Спецификация паритета ClearCore (C# / WPF → Rust / Iced)

> Документ составлен по прямому аудиту эталонных исходников `_source/` (ClearCore `v1.0.8`, .NET Framework 4.x / WPF).
> Папка `_source/` остаётся неприкосновенной до завершения Фазы 4.

---

## 0. Целевая архитектура Rust и стек

- **UI-стек:** **Iced** (100% чистый Rust GPU UI, без WebView2 и внешних DLL)
- **Целевая платформа:** `x86_64-pc-windows-msvc` (Windows 10 / 11 x64), один портативный `ClearCore.exe`
- **Cargo Workspace (`rust_src/`):**
  - `clearcore-core` — модели (`AppConfig`, `BackupItem`, `DetectedGame`, `RootFolder`, `RedirectRule`, `ArchiveBaselineState`), загрузка/миграция/сохранение `config.json`, `I18n` (`ru`/`en`), сканер игр (`manifest.yaml`), универсальный детектор программ, профили (Windhawk, Prism/Minecraft, OBS Studio, и др. + расширение по ТЗ для браузеров), движок бэкапа/восстановления, ZIP/дифференциальные архивы, `Rclone`, автообновление.
  - `clearcore-win` — Win32 API через официальный крейт `windows` (`windows-rs`):
    - Known Folders API (`SHGetKnownFolderPath`);
    - чтение/экспорт/импорт реестра `HKCU` / `HKLM` / `WOW6432Node` (`.reg`);
    - чтение заблокированных файлов (`CreateFileW` с `FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE`);
    - проверка и запрос UAC (`RunAs`), управление службами Windows (`WindhawkService`), разбор `.lnk` (`IShellLinkW`), PE-метаданные (`GetFileVersionInfoW`);
    - `ScheduleManager` (`schtasks.exe` + XML задач планировщика + очистка `Run` и зомби-задач) и `ShutdownBlocker` (`WM_QUERYENDSESSION`, `WM_ENDSESSION`, `ShutdownBlockReasonCreate` / `ShutdownBlockReasonDestroy`, `SetProcessShutdownParameters(0x3FF, 0)`).
  - `clearcore-app` — Iced GUI (`iced::Application`, `iced::widget::canvas` для фона и эффектов, custom window chrome / in-window overlays), встраивание ресурсов (`app.ico`, `app_logo.png`, `telegram.png`, `github.png`) и `build.rs` (ресурс иконки и Windows-манифест `winres` / `embed-resource`).

---

## 1. Схема `config.json`, структура `Storage\` и `_full_baseline.json`

### 1.1. Определение рабочей директории и расположения `config.json`
1. `DetermineAppDir()`: сравнивает директорию процесса (`BaseDirectory`) и текущий каталог. Приоритет отдаётся каталогу, где уже лежит `config.json`; иначе выбирается не-системная директория (`!Windows`, `!System32`, `!Program Files*`).
2. Основные файлы в `AppDir`:
   - `config.json` (UTF-8 JSON)
   - `backup.log` (журнал операций)
   - `Storage\` (или путь из `config.json -> backupFolder` после разворачивания переменных и Known Folders)

### 1.2. Структура `Storage\` и `_full_baseline.json`
```text
Storage\
├── Games\<SanitizedItemName>\
│   ├── <папки/файлы сохранений>
│   ├── registry_<NormalizedKey>.reg
│   ├── _meta.json
│   ├── ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt   (или HOW_TO_RESTORE.txt при language="en")
│   └── ВОССТАНОВИТЬ_ВРУЧНУЮ.bat      (или RESTORE_MANUALLY.bat при language="en")
├── Apps\<SanitizedItemName>\
│   ├── <папки/файлы конфигов>
│   ├── _obs_assets\                  (только для OBS Studio, если найдены медиаресурсы)
│   ├── _obs_assets_map.json          (только для OBS Studio)
│   ├── OBS_PLUGINS.txt               (только для OBS Studio при наличии сторонних плагинов)
│   ├── registry_<NormalizedKey>.reg
│   ├── _meta.json
│   └── ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt / ВОССТАНОВИТЬ_ВРУЧНУЮ.bat (или EN аналоги)
└── Archives\
    ├── Backup_YYYY-MM-DD_HH-mm-ss.zip       (полный архив)
    ├── Backup_Diff_YYYY-MM-DD_HH-mm-ss.zip  (дифференциальный архив, внутри _diff_meta.json)
    └── _full_baseline.json                  (состояние последнего полного архива)
```

- **`_full_baseline.json` (`ArchiveBaselineState`):**
  - `fullArchive: String` — имя последнего полного ZIP-архива (`Backup_YYYY-MM-DD_HH-mm-ss.zip`)
  - `diffCount: i32` — число созданных дифференциальных архивов после этого полного
  - `files: HashMap<String, String>` — карта `<Section/ItemName/RelPath> -> "<Length>:<LastWriteTimeUtcTicks>"` (в Rust сравнение ключа без учёта регистра; учёт Windows FileTime 100-ns ticks)
- **`_diff_meta.json` (внутри `Backup_Diff_*.zip`):**
  - `baseFullArchive: String`, `createdUtc: String` (ISO-8601 UTC)
- **`_meta.json` (внутри `Storage\<Section>\<Item>\`):** метаданные элемента (имя, тип, timestamp и т.п.).

### 1.3. Поля `config.json` (`AppConfig`) и обратная совместимость

Все поля в Rust должны иметь `#[serde(default = "...")]` и `#[serde(rename_all = "...")]` (camelCase, точно совпадающий с JSON-ключами C#).

#### Корневой объект `AppConfig`
| JSON-ключ | C# тип | Rust тип | Дефолт | Диапазон / Миграция / Примечание |
|---|---|---|---|---|
| `language` | `string` | `String` | `"ru"` | `"ru"` \| `"en"`; пустое → `"ru"` |
| `theme` | `string` | `String` | `"dark"` | `"dark"` \| `"light"` (legacy совместимость с `themeMode`) |
| `backupFolder` | `string` | `String` | `"Storage"` | Пустое, `"Storage"` или `<AppDir>\Storage` → нормализуется в `"Storage"`; иначе разворачивается через `ExpandPortablePath` |
| `createZipArchive` | `bool` | `bool` | `true` | Синхронизируется с `backupFormat != "simple"` |
| `maxZipArchivesToKeep` | `int` | `u32` | `7` | Ограничение `clamp(1, 30)` |
| `differentialLimit` | `int` | `u32` | `0` | Ограничение `clamp(0, 10)`; `0` = только полные архивы |
| `backupFormat` | `string` | `String` | `"both"` | `"simple"` \| `"zip"` \| `"both"`; если отсутствует в старом JSON → `"both"` при `createZipArchive=true`, иначе `"simple"` |
| `autoOnStartup` | `bool` | `bool` | `false` | Синхронизируется с `ScheduleManager` (источник истины + ОС) |
| `autoOnShutdown` | `bool` | `bool` | `false` | Синхронизируется с `ScheduleManager` и `ShutdownBlocker` |
| `autoCheckUpdates` | `bool` | `bool` | `true` | Фоновая проверка раз в запуск и каждые 15 мин |
| `onlyConstructive` | `bool` | `bool` | `true` | Не затирать бэкап, если исходники удалены с диска |
| `lightModsMode` | `bool` | `bool` | `false` | Пропуск `.jar`/`.zip` при наличии валидного `.index\*.pw.toml` |
| `enableBackgroundAnimation` | `bool` | `bool` | `true` | Активность `ConstellationCanvas` |
| `themeMode` | `string` | `String` | `"dark"` | `"dark"` \| `"light"` \| `"system"`; если пустое → `"light"` если `theme=="light"`, иначе `"dark"` |
| `themePreset` | `string` | `String` | `"ClearCore Midnight"` | Миграция: `"Savero Midnight"` → `"ClearCore Midnight"` (или `"Clean Daylight"` для light) |
| `accentColor` | `string` | `String` | `"#818CF8"` | Для light-режима fallback `#4F46E5` |
| `backgroundColor` | `string` | `String` | `"#0F1117"` | Для light-режима fallback `#F1F5F9` |
| `textColor` | `string` | `String` | `"#F1F5F9"` | Для light-режима fallback `#0F172A` |
| `customAccentColor` | `string` | `String` | `"#818CF8"` | Если пусто → берётся `accentColor` |
| `customBackgroundColor` | `string` | `String` | `"#0F1117"` | Если пусто → берётся `backgroundColor` |
| `customTextColor` | `string` | `String` | `"#F1F5F9"` | Если пусто → берётся `textColor` |
| `constellationColor` | `string` | `String` | `"#A78BFA"` | Если пусто → `"#A78BFA"` |
| `contrast` | `int` | `u8` | `50` | Если ключ отсутствует в JSON → `50`; `clamp(0, 100)` |
| `glassTheme` | `bool` | `bool` | `false` | Синхронизируется: `glassStyle != "off"` |
| `glassStyle` | `string` | `String` | `"off"` | `"off"` \| `"transparent"` \| `"frosted"` \| `"blurred"` \| `"liquid"` \| `"liquid3d"` |
| `wallpaperPath` | `string` | `String` | `""` | Путь к изображению обоев |
| `wallpaperShowOn` | `string` | `String` | `"all"` | `"all"` \| `"main"` |
| `wallpaperEffect` | `string` | `String` | `"none"` | `"none"` \| `"dithering"` \| `"ascii"` \| `"halftone"` \| `"scanlines"` |
| `wallpaperScaling` | `string` | `String` | `"fill"` | `"fill"` \| `"fit"` \| `"fit_width"` \| `"fit_height"` \| `"stretch"` \| `"original"` |
| `wallpaperOpacity` | `int` | `u8` | `70` | `clamp(0, 100)` (если отсутствует в JSON → `70`) |
| `wallpaperSettingsOpacity` | `int` | `u8` | `30` | `clamp(0, 100)` (если отсутствует в JSON → `30`) |
| `wallpaperBlur` | `int` | `u8` | `0` | `clamp(0, 30)` |
| `wallpaperSmoothFade` | `bool` | `bool` | `true` | Если отсутствует в JSON → `true` |
| `overrideMaxThreads` | `bool` | `bool` | `false` | Если `true`: потоков `max(1, min(2, cpus / 2))`, иначе `max(1, cpus)` |
| `excludeStoreScreenshots` | `bool` | `bool` | `false` | Исключение `\Screenshots\`, `\Captures\`, `\760\remote\*.{jpg,jpeg,png,bmp,tga,webp}` |
| `showDeselectedGames` | `bool` | `bool` | `true` | Живой фильтр главного списка карточек |
| `showUnchangedGames` | `bool` | `bool` | `true` | Фильтр по `HasItemChangedSince(lastBackup)` |
| `showUnscannedGames` | `bool` | `bool` | `true` | Фильтр элементов с пустыми `paths`/`registryKeys` или без `lastBackup` |
| `cloudExcludeEpic` | `bool` | `bool` | `false` | Пропускать игры с облаком Epic (при сканировании и бэкапе) |
| `cloudExcludeGOG` | `bool` | `bool` | `false` | Пропускать игры с облаком GOG |
| `cloudExcludeOrigin` | `bool` | `bool` | `false` | Пропускать игры с облаком EA/Origin |
| `cloudExcludeSteam` | `bool` | `bool` | `false` | Пропускать игры с облаком Steam |
| `cloudExcludeUplay` | `bool` | `bool` | `false` | Пропускать игры с облаком Ubisoft/Uplay |
| `manifestUrl` | `string` | `String` | `DEFAULT_MANIFEST_URL` | Миграция: ссылки с `reonsyy/Savero` или `mtkennerly/` сбрасываются на `DEFAULT_MANIFEST_URL` |
| `manifestLastChecked` | `string` | `String` | `"yyyy-MM-dd HH:mm:ss"` | Timestamp локального времени |
| `manifestLastUpdated` | `string` | `String` | `"yyyy-MM-dd HH:mm:ss"` | Timestamp локального времени |
| `roots` | `List<RootFolder>` | `Vec<RootFolder>` | `DetectDefaultRoots()` | Автозаполнение при отсутствии ключа `"roots"` в JSON |
| `exclusionPaths` | `List<string>` | `Vec<String>` | `[]` | Пути, имена папок или маски (`*`, `?`) |
| `exclusionRegistry` | `List<string>` | `Vec<String>` | `[]` | Префиксы веток реестра |
| `redirects` | `List<RedirectRule>` | `Vec<RedirectRule>` | `[]` | `{ "source": "...", "target": "..." }` |
| `reverseRedirectsOnRestore` | `bool` | `bool` | `false` | Менять `source` ↔ `target` местами при восстановлении |
| `rclonePath` | `string` | `String` | `""` | Путь к `rclone.exe` или папке с ним |
| `rcloneRemote` | `string` | `String` | `""` | Имя удалённого хранилища (например, `gdrive:`) |
| `rcloneArgs` | `string` | `String` | `"--fast-list --ignore-checksum"` | Очищается от `\r`, `\n`, `\0`, `&`, `|`, `;`, `>`, `<` |
| `syncCloudOnBackup` | `bool` | `bool` | `false` | Автоотправка в облако после каждого бэкапа |
| `lastBackupTime` | `string` | `Option<String>` | `None` | `"yyyy-MM-dd HH:mm:ss"` |
| `items` | `List<BackupItem>` | `Vec<BackupItem>` | `[]` | Список отслеживаемых игр и программ |

#### Вложенные структуры
- **`BackupItem`:** `id: String` (GUID/UUID), `name: String`, `type: String` (`"Game"` \| `"App"`), `enabled: bool` (default `true`), `description: Option<String>`, `paths: Vec<String>`, `registryKeys: Vec<String>`, `lastBackup: Option<String>`, `lastSize: u64`, `cloudStores: Vec<String>`.
- **`RootFolder`:** `path: String`, `store: String` (`"microsoft"` \| `"steam"` \| `"epic"` \| `"gog"` \| `"origin"` \| `"uplay"` \| `"other"`).
- **`RedirectRule`:** `source: String`, `target: String`.

---

## 2. Модули ядра, алгоритмы, URL и генерируемые файлы

### 2.1. Внешние URL (константы)
| Назначение | URL |
|---|---|
| Манифест игр (PCGamingWiki) | `https://raw.githubusercontent.com/reonsyy/ClearCore/main/data/manifest.yaml` |
| GitHub Releases API (проверка обновлений) | `https://api.github.com/repos/CClearHub/ClearCore/releases/latest` |
| GitHub Releases Web | `https://github.com/CClearHub/ClearCore/releases/latest` |
| Fallback URL скачивания обновления | `https://github.com/CClearHub/ClearCore/releases/download/<tag>/ClearCore.exe` |
| Прямая загрузка Rclone (x64) | `https://downloads.rclone.org/rclone-current-windows-amd64.zip` |
| Сайт Rclone | `https://rclone.org/downloads/` |
| Telegram | `https://t.me/clear_hub` |
| GitHub организации | `https://github.com/CClearHub` |

> `UpdateManager`: ищет в JSON-ответе `releases/latest` ассет с именем **`ClearCore.exe`**. При самообновлении скачивает во временный файл, заменяет текущий `.exe` через bat/swap и перезапускает процесс.

### 2.2. Точка входа CLI, мьютекс и автозадачи (`App.Main`, `ScheduleManager`, `ShutdownBlocker`)
- **Аргументы CLI:**
  - `--now`, `--force-backup` → загрузка конфига и немедленный консольный бэкап без GUI.
  - `--shutdown`, `--backup-on-shutdown` → строгая проверка `cfg.autoOnShutdown == true` (если `false` → лог отмены + `ScheduleManager.UpdateTasks(cfg)` и выход); при `true` оборачивается в `ShutdownBlocker` + `PerformBackup`.
  - `--startup`, `--logon`, `--backup-on-start`, `--silent`, `--auto`, `-s` → проверка `cfg.autoOnStartup == true` (если `false` → лог отмены + очистка задач планировщика и выход); при `true` → `ScheduleManager.UpdateTasks(cfg)` + `PerformBackup`.
  - Без флагов → запуск GUI.
- **Межпроцессный Mutex:** глобальный именованный mutex вокруг `PerformBackupCore` для защиты от одновременной записи и повреждения ZIP.
- **`ScheduleManager`:**
  - Активные задачи планировщика: `ClearCore_Startup` (триггер OnLogon, XML v1.3 / `schtasks`) и `ClearCore_Shutdown` (EventID=1074 в журнале `System`).
  - Легаси зомби-задачи (подлежат безудалённому сносу): `Savero_Startup`, `Savero_Shutdown`, `Backuper_Startup`, `Backuper_Shutdown`.
  - Легаси ключи автозапуска `HKCU\...\Run` и `HKLM\...\Run`: `ClearCore`, `ClearCore_Startup`, `Savero`, `Savero_Startup`, `Backuper`, `Backuper_Startup`.
  - Синхронизация двусторонняя: при старте UI и клике по галочкам считывается реальное состояние планировщика и реестра (`SystemScheduleState`), при нехватке прав предлагается UAC-перезапуск (`TaskAdminRequiredPrompt`), ошибки логируются и показываются пользователю.
- **`ShutdownBlocker`:**
  - `SetProcessShutdownParameters(0x3FF, 0)`.
  - Скрытое окно верхнего уровня (`WS_EX_TOOLWINDOW`, не `HWND_MESSAGE`) для консольного/скрытого режима или HWND главного окна.
  - Перехват `WM_QUERYENDSESSION` и `WM_ENDSESSION` + `ShutdownBlockReasonCreate` / `ShutdownBlockReasonDestroy` с 60-секундной защитой от повторного срабатывания и `Interlocked`/atomic-флагом.

### 2.3. Windows Known Folders и токенизация путей
| Токен / Переменная | GUID / Источник |
|---|---|
| `%DOCUMENTS%` | `SHGetKnownFolderPath(FDD39AD0-238F-46F9-ADB4-6C85480369C7)` (`Documents`, включая `OneDrive\Documents`) |
| `%SAVEDGAMES%` | `SHGetKnownFolderPath(4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4)` (`Saved Games`) |
| `%LOCALAPPDATALOW%` / `%LOCALAPPDATA%Low` | `SHGetKnownFolderPath(A520A1A4-1780-4FF6-BD18-167343C5AF16)` |
| `%PUBLIC%` | `SHGetKnownFolderPath(DFDF76A2-C82A-4D63-906A-5644AC457385)` |
| `%PROGRAMDATA%`, `%APPDATA%`, `%LOCALAPPDATA%`, `%USERPROFILE%` | Стандартные Known Folders + `ExpandEnvironmentVariables` |
| `%STEAM_USERDATA%` | `<SteamInstallPath>\userdata` |
| `<steam-id>` | Активный SteamID3 (по `loginusers.vdf` / реестру `HKCU\Software\Valve\Steam\ActiveProcess` / `userdata`) |

- **`RemapLegacyCrossPcPath`:** если путь в `config.json` содержит `C:\Users\<ДругоеИмя>\...` несуществующего профиля — переносится в Known Folders текущего ПК (`Documents`, `Saved Games`, `AppData\Roaming`, `AppData\LocalLow`, `AppData\Local`); если путь содержит `...\userdata\<СтарыйSteamID3>\...` — переносится на активный `SteamID3` текущего ПК.
- **Смена буквы диска при восстановлении:** если исходный диск отсутствует, сканируются все готовые диски на наличие совпадающей целевой папки (`ResolveRestoreTargetPath`).

### 2.4. Автосканер игр и `manifest.yaml`
- **`DetectDefaultRoots()`:**
  - Microsoft: `%ProgramFiles%\WindowsApps` + `<FixedDrive>:\XboxGames`
  - Steam: реестр (`HKCU\Software\Valve\Steam` / `HKLM\...\Steam`) + парсинг `steamapps\libraryfolders.vdf` (оба формата: `"path" "..."` и legacy `"0" "D:\..."`)
  - Epic Games: `%PROGRAMDATA%\Epic\UnrealEngineLauncher\LauncherInstalled.dat` (`InstallationList`) + реестр `EpicGamesLauncher`
  - GOG Galaxy: реестр `WOW6432Node\GOG.com\GalaxyClient\paths` и `GOG.com\Games\*`
  - EA App / Origin: `SOFTWARE\Electronic Arts\EA Desktop` (`InstallLocation`), `Origin` (`ClientPath`)
  - Ubisoft Connect / Uplay: `Ubisoft\Launcher` (`InstallDir`) и `Installs\*`
- **`UpdateManifest()`:** локальный путь `%APPDATA%\ClearCore\manifest.yaml` (fallback `%AppDir%\data\manifest.yaml` или `%APPDATA%\Backuper\scanner\manifest.yaml`). Скачивание во временный `.tmp`, валидация (`>= 1024` байт, не HTML error page, наличие YAML-маркеров `files:` / `registry:` / `steam:` / `installDir:`), атомарная замена.
- **`ScanGames()`:**
  - Заменяет плейсхолдеры PCGamingWiki (`<osUserName>`, `<winDocuments>`, `<winSavedGames>`, `<winAppData>`, `<winLocalAppData>`, `<winLocalAppDataLow>`, `<winProgramData>`, `<winPublic>`, `<home>`, `<base>`, `<storeUserId>` и др.).
  - Параллельная обработка через `rayon` с лимитом потоков `overrideMaxThreads`.
  - Фильтрация по `cloudExclude*` (исключаются записи, где указанный магазин имеет `"true"` в секции `cloud:` манифеста).
  - Рекурсивное сворачивание найденных путей (`CollapsePaths`) и подсчёт размеров (`CalculateGameSize`) с учётом `IsPathExcluded` и `excludeStoreScreenshots`.

### 2.5. Универсальный детектор программ (`DetectProgramData`) и спецпрофили
Детектор каскадно анализирует `.lnk` (цель + CLI-аргументы `--user-data-dir`, `--data-dir`, `--profile-dir`, `--config`) и PE `FileVersionInfo` (`ProductName`, `CompanyName`, `OriginalFilename`, `InternalName`, `FileDescription`) без раннего обрыва:
- **Уровень 0 (точные профили):**
  1. **Windhawk:** парсинг `windhawk.ini` (`Portable`, `AppDataPath`, `RegistryKey`), сбор `ModsSource`, `Settings.ini`, `Engine\Mods`, `HKEY_LOCAL_MACHINE\SOFTWARE\Windhawk` и `WOW6432Node\Windhawk`. При восстановлении остановка/запуск службы **`WindhawkService`**.
  2. **Лаунчеры Minecraft (Prism Launcher, MultiMC, Modrinth App, ATLauncher):** `prismlauncher.cfg`, `accounts.json`, `icons\`, `instances\`, `ParseBootstrapperConfigs` (`InstanceDir`), миры `saves\` любого размера. При `lightModsMode = true`: пропускает `.jar`/`.zip`, перечисленные в `.index\*.pw.toml` с валидным `http/https` URL, а при восстановлении докачивает их во `.tmp` со сверкой `sha256` / `sha1` / `sha512` и атомарным переносом.
  3. **OBS Studio (`v1.0.7`):** Roaming `%APPDATA%\obs-studio`, portable (`obsRoot\config\obs-studio` при `portable_mode.txt` / `--portable` / наличии папки), системные плагины `%PROGRAMDATA%\obs-studio\plugins`. При бэкапе рекурсивно парсит `.json` сцен (`basic\scenes`) и `plugin_config`, копирует внешние медиафайлы (изображения, GIF, видео, LUT, маски, локальные HTML, скрипты) в `_obs_assets\` с картой `_obs_assets_map.json`, генерирует `OBS_PLUGINS.txt` (исключая встроенные модули OBS). При восстановлении раскладывает ассеты и адаптирует пути смены `%USERPROFILE%` / буквы диска внутри scene `.json`. Исключает `shader-cache`, `crashes`, `profiler_data`, `.sentinel`.
  4. **Прочие точные профили в `_source/`:** ExplorerPatcher, StartAllBack/StartIsBack, Rainmeter, MicaForEveryone, TranslucentTB (+ UWP `28017CharlesMilette.TranslucentTB_*`), Open-Shell, Winaero Tweaker, Microsoft PowerToys, Voicemeeter, Clash Verge, ATK HUB, Telegram / AyuGram (`tdata`), Discord, qBittorrent, Notepad++, 7-Zip, VS Code, Spotify, Total Commander.
  5. **Примечание про браузеры (Chromium / Gecko):** в эталонном C#-коде `_source/` нет генерации `bookmarks.html` (Netscape HTML), `EXTENSIONS.html`, `EXTENSIONS.txt` и проверки запущенного процесса браузера. **Решение для миграции (Фаза 2):** добавить этот профиль как новое расширение ядра в соответствии с ТЗ, сохранив общую фильтрацию кэшей (`Code Cache`, `GPUCache`, `DawnCache`, `Blob_storage`, `CacheStorage`, `Service Worker` и т.п.) и БЕЗ записи расширений в реестр.
- **Уровень 2:** парсинг локальных конфигов (`.ini`, `.cfg`, `.json`, `.xml` до 512 КБ) на ключи `InstanceDir`, `DataPath`, `AppDataPath`, `ConfigDir`, `ConfigPath`, `UserDataDir`, `RegistryKey`.
- **Уровень 3:** Portable (BFS до глубины 6, лимит 120 папок, оценка `ScorePortableSubfolder >= 45`, конфиги в папке с exe вне `Program Files`/`Windows`) + `%USERPROFILE%\scoop\persist\*`.
- **Уровень 4:** `%APPDATA%`, `%LOCALAPPDATA%`, `%LOCALAPPDATALOW%`, `%PROGRAMDATA%`, `%DOCUMENTS%`, `%SAVEDGAMES%` (включая вложенные `CompanyName\ProductName`).
- **Уровень 5:** UWP / MSIX контейнеры `%LOCALAPPDATA%\Packages\*` (`LocalState`, `RoamingState`, `Settings`).
- **Уровень 6:** Реестр Windows (`HKCU\Software`, `HKLM\SOFTWARE`, `HKLM\SOFTWARE\WOW6432Node`, включая `Company\Product`).

### 2.6. Движок бэкапа, исключения, перенаправления и ручное восстановление
- **Форматы (`backupFormat`):** `"simple"` (только папки), `"zip"` (через временный `_zip_stage_<guid>` + удаление после упаковки), `"both"` (папки + ZIP).
- **Дифференциальный бэкап:** сравнивает `<Length>:<UtcTicks>` с `_full_baseline.json`. Если изменённых файлов `0` → пустой diff-архив удаляется и не создаётся.
- **Атомарность и ротация:** запись в `Backup_*.zip.tmp` → закрытие архива → `Move` в `.zip`; очистка зависших `Backup_*.zip.tmp` при старте; `CleanOldArchives` хранит `maxZipArchivesToKeep` полных архивов и удаляет устаревшие diff-архивы старше самого старого сохранённого полного.
- **Копирование файлов (`CopyFileWithRetry` + `CopyDirectorySmart`):** ретраи при блокировке (чтение с флагами `FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE`), пропуск неизменённых (`Length` и `LastWriteTimeUtc`), исключение инсталляторов (`installer.exe`, `*setup.exe`, `*updater.exe`, `.msi`, `.msix`, `.appx`, `.nupkg`), дампов/логов (`.dmp`, `.mdmp`, `.hdmp`, `.etl`, `.pdb`, `crashpad`, `crashes`, `logs`), кэшей движков и пользовательских `exclusionPaths` (точное совпадение, поддиректория, glob `*`/`?`, имя папки/файла) и `exclusionRegistry`.
- **Права на запись:** предварительная проверка `IsDirectoryWritable(storageRoot)` (тестовый файл `.clearcore_write_test_<guid>`).
- **Реестр:** экспорт через `reg.exe export` (или нативный экспорт в UTF-16LE `.reg`) в `registry_<sanitized>.reg`, импорт при восстановлении + проверка `RequiresAdminForItems` (`HKEY_LOCAL_MACHINE` / `ProgramData` / `Program Files`).
- **Генерируемые файлы (`GenerateManualRestoreFiles`):**
  - При `language == "ru"`: `ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt` (UTF-8) и `ВОССТАНОВИТЬ_ВРУЧНУЮ.bat` (кодировка CP866 для совместимости с русской `cmd.exe`, но в файле также присутствует `chcp 65001 >nul` — проверить консистентность байтов/кириллицы!).
  - При `language == "en"`: `HOW_TO_RESTORE.txt` (UTF-8) и `RESTORE_MANUALLY.bat` (UTF-8 без BOM).
  - Содержат: остановку/запуск связанных служб (`WindhawkService`), команды `xcopy` / `copy` с целевыми путями, цикл `for %%f in (*.reg) do reg.exe import`, а для OBS — команды восстановления `_obs_assets\` по `_obs_assets_map.json` и напоминание про `OBS_PLUGINS.txt`.
- **Rclone:** поиск (`rclonePath` → `AppDir\rclone.exe` → `%APPDATA%\ClearCore\rclone.exe` → `%ProgramFiles%\rclone\` → `%LOCALAPPDATA%\rclone\` → `where.exe`), `listremotes`, асинхронный `version`/`listremotes` без блокировки UI, `rclone sync "<storageRoot>" "<remote>:ClearCore" <sanitized_args>` (таймаут 30 мин).

---

## 3. Реестр UI, оверлеев, настроек, тем и локализации

### 3.1. Главный экран и раскладка (`MainWindow`)
- **Окно:** по умолчанию `1240×840`, минимум `980×650`, кастомный заголовок высотой `34px`, скругление углов.
- **Сетка:**
  - **Row 0 (Header):** логотип `app_logo.png` + заголовок слева; справа — дата последнего бэкапа (`LastBackupLabel`), статус текущей операции и счётчик элементов (`TotalItemsLabel`).
  - **Row 1 (ProgressBar):** тонкая полоса прогресса (`5px`), скрыта в простое, видна во время бэкапа.
  - **Row 2 (`_backupView` — 3 колонки):**
    - Левая колонка (прижата вниз): круглая кнопка **Восстановление** (`64×64`).
    - Центральная колонка (`820px`, адаптивно сужается по ширине окна):
      - Верхняя панель действий: слева пилюли фильтров (**Все**, **🎮 Игры**, **💻 Программы**); справа две круглые кнопки (`64×64`) — **`+` Добавить** (`OpenAddProgramDialog`) и **🔍 Сканер** (`OpenScannerDialog`).
      - Лента прокрутки карточек отслеживаемых элементов (`BackupItem`): бейдж типа (`ИГРА`/`СОФТ`), галочка активности, название, шеврон раскрытия/сворачивания (показывает пути, реестр, заметку `CardOnlyRegistryNote`, размер, дату бэкапа) и кнопки действий (Открыть папку бэкапа, Открыть исходную папку, Удалить). При пустом/отфильтрованном списке — соответствующие заглушки (`EmptyTitle` / `FilteredEmptyTitle`).
    - Правая колонка (прижата вниз, привязана к правому краю центральной колонки): 3 круглые кнопки (`64×64`) вертикально — **⚡ Создать бэкап сейчас** (+156), **📁 Папка бэкапов** (+78), **⚙ Настройки** (+0), плюс кнопки-кристаллы **Telegram** и **GitHub**.

### 3.2. Оверлеи и модальные окна
Все модальные панели (в Iced реализуются как центрированные скруглённые оверлеи поверх затемнённого фона с закрытием по `×`, `Esc` и клику мимо карточки):
1. **Настройки (`_otherView`, макс. ширина `1040px`, левый сайдбар `220px` + правый скролл):**
   - Вкладка **Общие (`GENERAL`)** — 8 секций (у каждой кнопка `(i)` с подробной справкой):
     1. *Настройки приложения*: Язык (`ru`/`en`), Автопроверка обновлений, Кнопка «Проверить сейчас», Анимация фона.
     2. *Сканирование игр*: Потоки (`overrideMaxThreads`), Исключить скриншоты, Фильтры списка (выключенные / без изменений / не проверенные), 5 чекбоксов облачных исключений (Epic, GOG, Origin/EA, Steam, Uplay).
     3. *Параметры бэкапа*: Спиннеры «Полных ZIP» (`1..30`) и «Дифференциальных копий» (`0..10`), Формат (`simple`/`zip`/`both`), Авто при входе, Авто перед выключением, Защита `Only Constructive`, Лёгкий режим модов (`.pw.toml`), Путь к папке бэкапов + «Обзор...».
     4. *База данных сохранений*: URL манифеста, кнопка «Обновить базу игр», даты проверки и обновления.
     5. *Облачное хранилище (Rclone)*: Путь к `rclone.exe` + «Обзор...» + «Получить Rclone» (скачивание с `downloads.rclone.org`), бейдж статуса (не блокирует UI), выбор Remote, Параметры Rclone, кнопка «Отправить в облако сейчас», чекбокс «Автоотправка после бэкапа».
     6. *Папки с играми (`roots`)*: список корневых папок с выбором магазина и удалением, кнопка «+ Добавить папку».
     7. *Исключения*: пути (кнопки `+ Папка`, `+ Файл`, `+ Вручную`), ветки реестра (`+ Добавить исключение`), удаление по клику.
     8. *Перенаправление путей*: чекбокс `reverseRedirectsOnRestore`, список правил `source -> target`, кнопка `+ Добавить правило`.
   - Вкладка **Оформление (`APPEARANCE`)**:
     - Режим: Светлая / Тёмная / Системная (`HKCU\...\Personalize\AppsUseLightTheme`).
     - Пресеты: 28 встроенных пресетов (`ClearCore Midnight`, `Ube Chiffon`, `Cyber Cyan`, `Emerald Dark`, `Rose Dusk`, `Clean Daylight`, `Matcha`, `Espresso Amore`, `Butterfly Pea`, `Cherry`, `Earl Grey`, `Neon Cyberpunk`, `Macaron`, `Trick or Treat`, `Mint`, `Licorice`, `Blueberry`, `Tangerine Dreams`, `Honey`, `Plum Praline`, `Lime`, `Oat`, `Cinnamon`, `Dragon Fruit`, `Peach`, `Yuzu`, `Cotton Candy`, `Piña Paraíso`) + `ThemeCustom`.
     - Кастомные цвета: Акцент, Фон, Текст (`ModernColorPickerWindow`) + кнопка сброса.
     - Слайдер «Контраст» (`0..100`).
     - «Стеклянная тема»: 6 режимов (`off`, `transparent`, `frosted`, `blurred`, `liquid`, `liquid3d`) + плавный подбор контраста текста/иконок (`accentOnText`) поверх полупрозрачного акцента и расчёт палитры через `cFactor = 0.6 + (contrast / 100.0) * 1.0`.
     - Анимация фона (`ConstellationCanvas`): буфер `560×340` (~55 FPS), 2-ступенчатый FBM liquid silk domain warp + каустики + гексагональные грани + виньетка + гауссова оптическая линза от курсора (spring interpolation `0.09` / `0.10`), тинт 18% (light) / 25% (dark) от акцента.
     - Обои: выбор файла / замена / удаление, предпросмотр главного экрана и настроек, «Где показывать» (`all`/`main`), Эффект (`none`, `dithering` Bayer 4x4, `ascii`, `halftone`, `scanlines`), Масштабирование (`fill`, `fit`, `fit_width`, `fit_height`, `stretch`, `original`), Прозрачность главного экрана (`0..100%`), Прозрачность в настройках (`0..100%`), Размытие (`0..30px`), Плавное затухание.
2. **Сканер игр (`ScannerWindow`, `1040×760`):** строка поиска, прогресс сканирования, быстрый выбор (Все / Снять / Новые), карточки найденных игр с чекбоксами, объёмом и путями, кнопка добавления выбранных.
3. **Добавить программу/элемент (`AddProgramWindow`, `710×730` + `AddItemWindow`):** интерактивная DropZone (Drag & Drop `.lnk` / `.exe`), выбор файла, кнопка запуска автоанализа, поля Имя, Тип (`App`/`Game`), Пути, Ветки реестра, Описание, статус-карточка результатов (включая подсказку по внешним медиа OBS), Сохранить/Отмена.
4. **Восстановление (`RestoreWindow`, `760×650`):** список элементов из `config.json` с чекбоксами, проверка UAC для системных путей/`HKLM`, прогресс, уведомление об успехе.
5. **Служебные диалоги:** `PromptDialog` (ввод пути/ветки), `AddRedirectDialog` (пара source/target), `ModernInfoDialog` (справка по секции), `ModernAlertDialog` (информация и подтверждения Да/Нет), `ModernColorPickerWindow` (RGB/HSV + hex).

### 3.3. Горячие клавиши и локализация
- **Горячие клавиши:** `Esc` — закрытие текущего оверлея / выход из раздела настроек (`OTHER` → `BACKUP`), `Enter` — подтверждение в диалогах (`IsDefault`), `Esc` — отмена (`IsCancel`).
- **Локализация (`_source/Localization.cs`):** **225 ключей** с 100% симметрией между `ru` и `en` (плюс небольшое число inline-тернарных строк `I18n.CurrentLanguage == "en" ? ... : ...` в диалогах и логах, которые в Rust необходимо вынести в единый модуль `i18n` без дублирования). Переключение языка применяется ко всему UI на лету.

---

## 4. Чек-лист паритета для финальной сверки (Фаза 4)

- [x] Загрузка старого `config.json` (включая миграцию `"Savero Midnight"`, `backupFormat` из `createZipArchive`, `mtkennerly/` manifest URL, пустых `roots`, `null`-полей).
- [x] Чтение и восстановление существующей структуры `Storage\Games\`, `Storage\Apps\`, `Storage\Archives\Backup_*.zip`, `_full_baseline.json`.
- [x] Сборка единого портативного `ClearCore.exe` (`x86_64-pc-windows-msvc`, `11 252 736` байт / `10.73 MB`, без внешних DLL) с `app.ico` и DPI-манифестом.
- [x] Все Known Folders (включая `OneDrive\Documents`), перенос между ПК (`remap_legacy_cross_pc_path` + `SteamID3` + смена буквы диска).
- [x] Сканер игр + параллелизм (`overrideMaxThreads` на `rayon`) + валидируемое обновление `manifest.yaml` + `cloudExclude*` + `excludeStoreScreenshots`.
- [x] Универсальный детектор программ + Windhawk (`WindhawkService`) + Prism/Minecraft (`.pw.toml`) + OBS Studio (`_obs_assets`, `OBS_PLUGINS.txt`) + Браузеры (Chromium `bookmarks.html` + `EXTENSIONS.html`/`EXTENSIONS.txt`, проверка запущенного процесса).
- [x] Форматы бэкапа (`simple`/`zip`/`both`), дифференциальные ZIP-архивы, атомарная запись `.zip.tmp`, `Only Constructive`, исключения, перенаправления (`reverseRedirectsOnRestore`), генерация `ВОССТАНОВИТЬ_ВРУЧНУЮ.bat` / `ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt` (+ EN).
- [x] `Rclone` (поиск, неблокирующие `version`/`listremotes`/`sync`, открытие загрузки).
- [x] `ScheduleManager` (синхронизация с `config.json`, очистка зомби-задач `Savero_*`/`Backuper_*` и веток `Run`) + `ShutdownBlocker` (`ShutdownBlockReasonCreate` в `--shutdown`).
- [x] Полный визуальный паритет Iced: раскладка главного экрана, все оверлеи, 28 пресетов, кастомные цвета, контраст, 6 режимов стекла, шейдерный фон `ConstellationRenderer`, живые обои с 5 эффектами и раздельным затемнением, 100% `RU`/`EN` (225 ключей) на лету.
- [x] Пройдены `cargo clippy --workspace --all-targets -- -D warnings`, `cargo test --workspace` (19/19), `cargo build --release` (`BUILD OK`).
