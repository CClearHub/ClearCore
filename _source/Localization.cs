using System;
using System.Collections.Generic;

namespace ClearCoreApp
{
    public static class I18n
    {
        private static string _lang = "ru";

        public static string CurrentLanguage
        {
            get { return _lang; }
            set { _lang = value == "en" ? "en" : "ru"; }
        }

        private static readonly Dictionary<string, Dictionary<string, string>> Strings = new Dictionary<string, Dictionary<string, string>>
        {
            {
                "ru", new Dictionary<string, string>
                {
                    { "AppTitle", "ClearCore • Резервные копии игр и программ" },
                    { "AppSubtitle", "Резервное копирование игр и программ" },
                    { "TabScanner", "1. СКАНЕР ИГР" },
                    { "TabAddProgram", "2. ДОБАВИТЬ" },
                    { "TabBackup", "3. РЕЗЕРВНАЯ КОПИЯ" },
                    { "BtnBackupNow", "4. СОЗДАТЬ БЭКАП" },
                    { "TabRestore", "5. ВОССТАНОВЛЕНИЕ" },
                    { "BtnOpenStorage", "6. ПАПКА БЭКАПОВ" },
                    { "TabOther", "НАСТРОЙКИ" },

                    { "BtnAddCustom", "➕ Добавить элемент" },
                    { "BtnRestore", "🔄 Восстановить..." },
                    { "BtnScanGames", "1. Сканировать игры (12 500+)" },

                    { "TabScannerTip", "Сканер игр — автоматический поиск сохранений по базе 12 500+ игр (PCGamingWiki)" },
                    { "TabAddProgramTip", "Добавить программу / игру по ярлыку (.lnk / .exe) или свой путь / ветку реестра вручную" },
                    { "TabBackupTip", "Список отслеживаемых игр и программ для резервного копирования" },
                    { "BtnBackupNowTip", "Создать резервную копию всех отмеченных игр и программ прямо сейчас" },
                    { "TabRestoreTip", "Восстановить сохранения игр и настройки программ из резервной копии" },
                    { "BtnOpenStorageTip", "Открыть папку на диске, где хранятся созданные бэкапы и архивы" },
                    { "BtnTelegramTip", "Telegram — ClearHub\nОбновление ClearCore — Полезные программы и общение" },
                    { "BtnGitHubTip", "GitHub — ClearHub\nИсходный код и релизы ClearCore • github.com/CClearHub" },
                    { "TabOtherTip", "Параметры приложения, расписание, облако и фильтры" },
                    { "TrackedItemsHeader", "Ваши игры и программы:" },

                    { "FilterAll", "Все" },
                    { "FilterGames", "🎮 Игры" },
                    { "FilterApps", "💻 Программы" },

                    { "StatusReady", "Готов к работе" },
                    { "StatusBackingUp", "Выполняется бэкап..." },
                    { "StatusDone", "Готово!" },
                    { "LastBackupLabel", "Последний бэкап:" },
                    { "NeverBackedUp", "Не архивировалось" },
                    { "TotalItemsLabel", "Всего элементов: {0} (активно: {1})" },

                    { "EmptyTitle", "Список резервных копий пуст" },
                    { "EmptySubtitle", "Нажмите на значок поиска слева сверху для сканирования игр или «+» для добавления программ\nи любых папок, файлов или веток реестра вручную." },

                    { "CardGameBadge", "🎮 ИГРА" },
                    { "CardAppBadge", "💻 СОФТ" },
                    { "CardOpenBackupTip", "Открыть папку бэкапа (для ручного копирования сейвов)" },
                    { "CardOpenLiveTip", "Открыть исходную папку на диске" },
                    { "CardDeleteTip", "Удалить из списка" },
                    { "CardDeleteConfirm", "Удалить «{0}» из конфигурации бэкапа?" },
                    { "CardDeleteTitle", "Подтверждение" },
                    { "ConfirmBackupNowTitle", "Создание резервной копии" },
                    { "ConfirmBackupNowMsg", "Вы действительно хотите запустить создание бэкапа для всех активных игр и программ прямо сейчас?" },
                    { "CardOnlyRegistryNote", "Этот элемент сохраняет только ветки реестра Windows (файловые пути не заданы)." },

                    // Section: SETTINGS (Настройки)
                    { "OtherTitle", "Настройки приложения" },
                    { "LanguageLabel", "Язык интерфейса:" },
                    { "ThemeLabel", "Тема оформления:" },
                    { "ThemeDark", "Тёмная (Dark)" },
                    { "ThemeLight", "Светлая (Light)" },
                    { "AutoCheckUpdates", "Проверять обновления программы при каждом запуске" },
                    { "BtnCheckUpdates", "Проверить сейчас" },
                    { "ChkBgAnim", "Анимированный фон" },

                    { "SectionScanning", "Поиск игр и сохранений (Сканирование):" },
                    { "OverrideMaxThreads", "Ограничить количество потоков процессора (перезапуск)" },
                    { "ExcludeScreenshots", "Не сохранять скриншоты из игр (экономит место на диске)" },
                    { "ShowDeselected", "Показывать выключенные игры в списке" },
                    { "ShowUnchanged", "Показывать игры без новых сохранений" },
                    { "ShowUnscanned", "Показывать еще не проверенные сканером игры" },
                    { "ExcludeCloudHeader", "Не делать копии игр с облачными сохранениями для магазинов:" },

                    { "SectionBackup", "Параметры создания копий (Резервирование):" },
                    { "RetentionFull", "Хранить полных ZIP-архивов:" },
                    { "RetentionDiff", "Дифференциальных копий:" },
                    { "FormatLabel", "Формат сохранения:" },
                    { "FormatSimple", "Простой (папки)" },
                    { "FormatZip", "ZIP-архив" },
                    { "FormatBoth", "Простой + ZIP-архив" },
                    { "AutoStartup", "Автоматический бэкап при входе в Windows" },
                    { "AutoShutdown", "Автоматический бэкап перед выключением ПК" },
                    { "OnlyConstructive", "Защита: не делать бэкап, если сейвы на диске были удалены" },
                    { "LightModsMode", "Лёгкий режим для модов (.pw.toml — докачивать по сети)" },
                    { "StoragePathLabel", "Куда сохранять бэкапы (папка на диске):" },
                    { "BtnBrowse", "Обзор..." },

                    { "SectionManifest", "База данных сохранений (12 500+ игр):" },
                    { "BtnUpdateManifest", "Обновить базу игр" },
                    { "ManifestChecked", "Проверено:" },
                    { "ManifestUpdated", "Обновлено:" },

                    { "SectionCloud", "Облачное хранилище (Google Drive, Яндекс, OneDrive):" },
                    { "RcloneLabel", "Утилита Rclone:" },
                    { "RcloneStatusDisabled", "Внимание: Облачные копии отключены, потому что Rclone недоступно." },
                    { "BtnGetRclone", "Получить Rclone" },
                    { "BtnBrowseRclone", "📁 Обзор..." },
                    { "BtnSyncCloudNow", "⚡ Отправить в облако сейчас" },
                    { "ChkSyncCloudOnBackup", "Отправлять в облако автоматически после каждого бэкапа" },
                    { "CloudRemoteLabel", "Облачный диск (Remote):" },
                    { "CloudArgsLabel", "Параметры Rclone:" },
                    { "RcloneFound", "✔ Rclone активен: {0}" },
                    { "RcloneNotFound", "⚠ Rclone не найден (укажите путь к rclone.exe или нажмите «Обзор...»)" },

                    { "SectionRoots", "Папки с установленными играми на диске:" },
                    { "BtnAddRoot", "➕ Добавить папку с играми" },
                    { "StoreMicrosoft", "Microsoft Store" },
                    { "StoreSteam", "Steam" },
                    { "StoreEpic", "Epic Games" },
                    { "StoreGOG", "GOG" },
                    { "StoreOther", "Другое" },

                    { "SectionExclusions", "Исключения (что НЕ нужно копировать):" },
                    { "ExclusionPaths", "Папки и файлы:" },
                    { "ExclusionRegistry", "Ветки реестра:" },
                    { "BtnAddExFolder", "➕ Папка" },
                    { "BtnAddExFile", "➕ Файл" },
                    { "BtnAddExManual", "➕ Вручную" },
                    { "BtnAddExRegistry", "➕ Добавить исключение" },
                    { "NoExclusions", "Нет активных исключений (бэкапится всё)" },

                    { "SectionRedirects", "Перенаправление путей (перенос на другой ПК или диск):" },
                    { "ReverseRedirects", "При восстановлении менять исходный и целевой пути местами" },
                    { "BtnAddRedirect", "➕ Добавить правило" },
                    { "NoRedirects", "Нет правил перенаправления" },
                    { "RedirectSource", "Откуда:" },
                    { "RedirectTarget", "Куда:" },

                    // INFO [i] POPUP / TOOLTIP DESCRIPTIONS (RU)
                    { "InfoSettingsTitle", "Настройки приложения" },
                    { "InfoSettingsDesc", "Основные параметры программы: выбор языка интерфейса (русский / английский), переключение темы оформления (тёмная / светлая) и проверка наличия обновлений приложения." },

                    { "InfoScanningTitle", "Сканирование" },
                    { "InfoScanningDesc", "Настройка алгоритма поиска сохранений: количество потоков процессора, фильтрация скриншотов из магазинов и исключение игр, которые уже автоматически синхронизируются через официальные облачные сервисы (Steam Cloud, Epic Games, GOG, EA, Uplay)." },

                    { "InfoBackupTitle", "Параметры создания копий (Резервирование)" },
                    { "InfoBackupDesc", "ПОЛНОЕ РУКОВОДСТВО ПО ПАРАМЕТРАМ РЕЗЕРВИРОВАНИЯ:\n\n1. Хранить полных ZIP-архивов:\nСколько полных архивных копий сохранять на диске (от 1 до 30). Каждый полный архив содержит 100% файлов всех ваших сохранений. Когда создается новый архив сверх лимита, самый старый автоматически удаляется для экономии места.\n\n2. Дифференциальных копий:\nОблегченные промежуточные мини-архивы. Вместо полной копии всех файлов сохраняются только те файлы, которые реально изменились со времени последнего полного бэкапа.\n• 0 (рекомендуется) — отключено, каждый раз создается надежный полный архив.\n• 1–10 — количество быстрых промежуточных архивов между полными копиями.\n\n3. Формат сохранения:\n• Простой (папки): сейвы хранятся в виде открытых папок на диске (Storage\\Games и Storage\\Apps). Удобно сразу открывать и вручную смотреть/редактировать файлы.\n• ZIP-архив: упаковывает все сохранения в единый сжатый архив с датой. Защищает от случайных изменений и экономит место на диске.\n• Простой + ZIP-архив (по умолчанию): совмещает оба режима — у вас всегда есть и открытая свежая папка с файлами, и датированные ZIP-архивы в Storage\\Archives.\n\n4. Автоматический бэкап при входе в Windows:\nПри входе пользователя в систему программа тихо в фоне обновляет резервные копии.\n\n5. Автоматический бэкап перед выключением ПК:\nПри нажатии «Завершение работы» или перезагрузке Windows программа сохраняет актуальные сейвы перед выключением.\n\n6. Защита: не делать бэкап, если сейвы на диске были удалены:\nЗащита от потери данных. Если игра или программа была удалена, либо сейвы стёрлись с диска, ClearCore не перезапишет бэкап пустышкой, сохранив существующие резервные копии нетронутыми.\n\n7. Куда сохранять бэкапы (папка на диске):\nПо умолчанию указано «Storage» — бэкапы создаются прямо рядом с ClearCore.exe. Также можно указать путь на другой диск (например, E:\\Backups) или в папку облака." },

                    { "InfoManifestTitle", "Манифест (База 12 500+ игр)" },
                    { "InfoManifestDesc", "База знаний PCGamingWiki (12 500+ игр), содержащая проверенные пути к сохранениям и веткам реестра Windows. Кнопка «Обновить манифест» скачивает самую свежую версию базы с официального репозитория GitHub." },

                    { "InfoCloudTitle", "Облачное хранилище (Rclone)" },
                    { "InfoCloudDesc", "ПОЛНОЕ РУКОВОДСТВО ПО ОБЛАЧНОМУ ХРАНИЛИЩУ:\n\n1. Утилита Rclone:\nБесплатная надежная программа с открытым исходным кодом, выступающая мостом между ClearCore и 40+ облачными сервисами (Google Drive, Яндекс.Диск, OneDrive, Dropbox, MEGA, Mail.ru Облако, WebDAV и др.).\n\n2. Облачный диск (Remote):\nНазвание вашего подключенного облака в Rclone (например, «gdrive:» или «yandex:»). Когда вы один раз подключаете облачный аккаунт через команду rclone config, ему присваивается имя (Remote). Выбирая его в этом списке, вы указываете ClearCore, на какой именно облачный диск отправлять бэкапы.\n\n3. Параметры Rclone (--fast-list --ignore-checksum):\nКоманды ускорения и оптимизации передачи файлов:\n• --fast-list: получает дерево каталогов облака одним общим запросом вместо сотен медленных обращений по отдельным папкам (ускоряет работу в разы).\n• --ignore-checksum: сравнивает файлы по дате изменения и размеру без медленного подсчета тяжелых хэш-сумм, что экономит процессор и трафик.\n\n4. Отправлять в облако автоматически после каждого бэкапа:\nЕсли галочка включена, после завершения любого бэкапа (по кнопке, при входе в систему или перед выключением ПК) ClearCore автоматически и тихо выгрузит свежие архивы на ваш облачный диск. Если интернета нет, бэкап сохранится локально на диске и выгрузится при следующем подключении." },

                    { "InfoRootsTitle", "Корневые папки установки для игр" },
                    { "InfoRootsDesc", "Каталоги установки (библиотеки Steam, Epic Games, GOG, любые пользовательские папки с играми), в которых сканер ищет установленные игры. Вы можете добавлять любые свои папки через кнопку «➕ Добавить корневую папку»." },

                    { "InfoExclusionsTitle", "Исключения из резервной копии" },
                    { "InfoExclusionsDesc", "Черный список папок, файлов или веток реестра, которые программа должна полностью игнорировать при создании бэкапа (например, временные кэши шейдеров, тяжелые дампы или лог-файлы)." },

                    { "InfoRedirectsTitle", "Перенаправления" },
                    { "InfoRedirectsDesc", "Правила подмены путей для удобного переноса сохранений между разными компьютерами, если на новом ПК игра установлена по другому адресу или на другой диск." },

                    // Checkbox Tooltips (RU)
                    { "ChkBgAnimDesc", "Плавный интерактивный фон с эффектом жидкого стекла и световых волн" },
                    { "AutoCheckUpdatesDesc", "При запуске программы автоматически проверять наличие новых версий ClearCore на GitHub и уведомлять о доступных обновлениях." },
                    { "OverrideMaxThreadsDesc", "Позволяет вручную ограничить или увеличить количество параллельных потоков процессора для сканирования и бэкапа (для применения требуется перезапуск программы)." },
                    { "ExcludeScreenshotsDesc", "Не включать в резервные копии пользовательские скриншоты игр, созданные встроенными средствами магазинов (Steam, Epic и др.), экономя место на диске." },
                    { "ShowDeselectedDesc", "Отображать в списке игры и программы, для которых снята галочка создания резервной копии." },
                    { "ShowUnchangedDesc", "Отображать игры, в сохранениях которых не было обнаружено новых изменений с момента последнего бэкапа." },
                    { "ShowUnscannedDesc", "Отображать игры из базы манифеста, папки сохранений которых ещё не проверялись сканером." },
                    { "CloudExcludeEpicDesc", "Не создавать локальные резервные копии игр из Epic Games Store, если для них активна синхронизация с Epic Cloud." },
                    { "CloudExcludeGOGDesc", "Не создавать локальные резервные копии игр из GOG Galaxy, если для них активна синхронизация с GOG Cloud." },
                    { "CloudExcludeOriginDesc", "Не создавать локальные резервные копии игр из EA App / Origin, если для них активна синхронизация с облаком EA." },
                    { "CloudExcludeSteamDesc", "Не создавать локальные резервные копии игр из Steam, если для них включена синхронизация Steam Cloud." },
                    { "CloudExcludeUplayDesc", "Не создавать локальные резервные копии игр из Ubisoft Connect / Uplay с поддержкой облачных сохранений Ubisoft." },
                    { "AutoStartupDesc", "Автоматически выполнять быстрое резервное копирование при входе пользователя в Windows." },
                    { "AutoShutdownDesc", "Автоматически сохранять свежие копии сохранений перед выключением или перезагрузкой компьютера." },
                    { "OnlyConstructiveDesc", "Безопасный режим: отменять создание бэкапа, если на диске файлы сохранений были удалены, чтобы случайно не перезаписать исправную копию пустыми данными." },
                    { "LightModsModeDesc", "Экономия места для сборок с .index\\*.pw.toml: не архивировать .jar/.zip моды, у которых есть ссылка download.url (автоматически докачаются при восстановлении). Все ручные моды копируются целиком." },
                    { "ChkSyncCloudOnBackupDesc", "Автоматически отправлять созданные бэкапы в настроенное облачное хранилище (Rclone) сразу после завершения локального бэкапа." },
                    { "ReverseRedirectsDesc", "При восстановлении на другом компьютере применять правила перенаправления путей в обратном порядке." },
                    { "CardChkDesc", "Включить или отключить создание резервной копии для этого элемента." },
                    { "RestoreItemChkDesc", "Отметьте этот элемент, чтобы восстановить его файлы и настройки из резервной копии." },
                    { "ScannerGameChkDesc", "Отметьте, чтобы добавить найденную игру в список для резервного копирования." },

                    { "RetentionFullDesc", "Количество полных архивных слепков, которые программа хранит на диске. При создании архива сверх лимита самый старый архив автоматически удаляется, экономя место." },
                    { "RetentionDiffDesc", "Дифференциальная копия — это легкий мини-архив, куда сохраняются только те файлы, которые изменились со времени последнего полного бэкапа.\n• 0 (по умолчанию): отключено, каждый раз создается надежный полный архив.\n• 1–10: количество быстрых промежуточных архивов между полными копиями." },
                    { "FormatDesc", "Формат сохранения резервных копий:\n• Простой (папки): открытые папки на диске (Storage\\Games и Storage\\Apps). Удобно сразу открывать и смотреть/редактировать файлы.\n• ZIP-архив: упаковывает все сохранения в один сжатый файл с датой. Защищает от случайных изменений и экономит место.\n• Простой + ZIP-архив (по умолчанию): сохраняет и открытую папку, и создает ZIP-архив." },
                    { "StoragePathDesc", "Целевая папка для резервных копий.\nПо умолчанию «Storage» — бэкапы создаются прямо рядом с ClearCore.exe. Также можно указать путь на другой диск (например, E:\\Backups) или в папку облака." },
                    { "CloudRemoteDesc", "Имя вашего подключенного облачного хранилища в Rclone (например, gdrive: или yandex:). Задается при первой настройке через rclone config." },
                    { "CloudArgsDesc", "Системные флаги для ускорения передачи файлов в Rclone:\n• --fast-list: получает дерево каталогов одним запросом (ускоряет работу в разы).\n• --ignore-checksum: сравнивает файлы по дате и размеру без вычисления хэшей." },
                    { "RclonePathDesc", "Путь к исполняемому файлу rclone.exe. Если положить rclone.exe в папку с ClearCore, программа найдет его автоматически." },

                    // Settings tabs & Appearance
                    { "SettingsTitle", "Настройки" },
                    { "SettingsTabGeneral", "Общие" },
                    { "SettingsTabAppearance", "Оформление" },
                    { "GeneralSubtitle", "Язык, сканирование, расписание, облако и пути." },
                    { "AppearanceSubtitle", "Как ClearCore выглядит на этом устройстве." },
                    { "AppearanceSectionVisual", "Внешний вид" },
                    { "ModeLabel", "Режим" },
                    { "ModeLight", "Светлая" },
                    { "ModeDark", "Тёмная" },
                    { "ModeSystem", "Системная" },
                    { "ThemePresetLabel", "Тема" },
                    { "CleanDaylightContrastHint", "Выкрутите контрастность на 100%, чтобы насладиться темой!" },
                    { "ThemeCustom", "Своя (Custom)" },
                    { "AccentLabel", "Акцент" },
                    { "BackgroundLabel", "Фон" },
                    { "TextColorLabel", "Текст" },
                    { "BtnResetColor", "Сбросить" },
                    { "ContrastLabel", "Контраст" },
                    { "GlassThemeLabel", "Стекло" },
                    { "GlassOff", "Выкл." },
                    { "GlassTransparent", "Прозрачное" },
                    { "GlassFrosted", "Матовое" },
                    { "GlassBlurred", "Размытое" },
                    { "GlassLiquid", "Liquid Glass" },
                    { "GlassLiquid3D", "Liquid Glass 3D" },
                    { "ColorPickerTitle", "Цвет выбранной темы" },
                    { "ColorPickerSubtitle", "Выберите оттенок или введите HEX-код" },
                    { "BtnApplyColor", "Применить" },
                    { "BtnCancel", "Отмена" },
                    { "AnimatedBgLabel", "Анимированный фон" },
                    { "WallpaperTitle", "Обои" },
                    { "BadgeNew", "Новое" },
                    { "BtnChooseWallpaper", "Выбрать" },
                    { "BtnReplaceWallpaper", "Заменить" },
                    { "BtnRemoveWallpaper", "Удалить" },
                    { "PreviewMainLabel", "Предпросмотр главного экрана" },
                    { "PreviewSettingsLabel", "Предпросмотр в настройках" },
                    { "PreviewMainPlaceholder", "Ваши игры и программы" },
                    { "PreviewSettingsOverlayText", "Интерфейс остаётся хорошо видимым поверх обоев." },
                    { "WallpaperShowOnLabel", "Показывать" },
                    { "ShowOnAll", "На всех экранах" },
                    { "ShowOnMain", "Только на главном экране" },
                    { "WallpaperEffectLabel", "Эффект" },
                    { "EffectNone", "Нет" },
                    { "EffectDithering", "Дизеринг" },
                    { "EffectAscii", "ASCII" },
                    { "EffectHalftone", "Полутон" },
                    { "EffectScanlines", "Строки развёртки" },
                    { "WallpaperScalingLabel", "Масштабирование изображения" },
                    { "ScaleFill", "Заполнить" },
                    { "ScaleFit", "Вписать" },
                    { "ScaleFitWidth", "По ширине" },
                    { "ScaleFitHeight", "По высоте" },
                    { "ScaleStretch", "Растянуть" },
                    { "ScaleOriginal", "Исходный размер" },
                    { "WallpaperVisibilityLabel", "Видимость" },
                    { "WallpaperSettingsVisibilityLabel", "Видимость в настройках" },
                    { "WallpaperBlurLabel", "Размытие изображения" },
                    { "WallpaperSmoothFadeLabel", "Плавный переход к фону" },
                    { "ShutdownBlockReason", "ClearCore: сохранение резервной копии перед выключением ПК..." },
                    { "TaskErrorTitle", "Ошибка Планировщика задач" },
                    { "TaskAdminRequiredTitle", "Требуются права администратора" },
                    { "TaskAdminRequiredPrompt", "Для изменения или удаления задачи автобэкапа в Планировщике задач Windows требуются права администратора.\n\nПовторить операцию с правами администратора (UAC)?" },
                    { "TaskSyncFailedMsg", "Не удалось синхронизировать настройку с Windows. Состояние переключателя возвращено к реальному состоянию системы.\n\nПодробности:\n{0}" },
                    { "TaskDesyncFailedMsg", "В Windows обнаружены активные или устаревшие задачи автобэкапа, которые не удалось удалить автоматически. Настройки синхронизированы с реальным состоянием системы.\n\nПодробности:\n{0}" },
                    { "StorageNotWritableTitle", "Папка недоступна для записи" },
                    { "StorageNotWritableMsg", "Не удаётся записать файлы в указанную папку для бэкапов:\n{0}\n\nПричина: {1}\n\nВыберите другую папку с правами записи (например, на другом диске или в папке пользователя)." },
                    { "FilteredEmptyTitle", "Все элементы скрыты фильтрами" },
                    { "FilteredEmptySubtitle", "Элементы есть в списке, но скрыты текущими фильтрами отображения (в разделе «Настройки → Общие → Поиск игр и сохранений»)." },
                    { "ItemsHiddenSuffix", " (скрыто фильтром: {0})" },
                    { "ManifestInvalidMsg", "Скачанный файл базы данных повреждён или имеет неверный формат. Предыдущая локальная база игр сохранена без изменений." },
                    { "RestoreFromZipNotice", "Восстановление из ZIP-архива..." },
                    { "RootMissingTip", "Папка или диск сейчас недоступны (отключён внешний диск или путь не существует)." },
                    { "RcloneInvalidRemoteMsg", "Сначала выберите настроенное облачное хранилище (Remote) в списке. Если список пуст — настройте подключение через «rclone config»." }
                }
            },
            {
                "en", new Dictionary<string, string>
                {
                    { "AppTitle", "ClearCore • Game & App Backup" },
                    { "AppSubtitle", "Backup of games and programs" },
                    { "TabScanner", "1. GAME SCANNER" },
                    { "TabAddProgram", "2. ADD ITEM" },
                    { "TabBackup", "3. BACKUP LIST" },
                    { "BtnBackupNow", "4. BACKUP NOW" },
                    { "TabRestore", "5. RESTORE" },
                    { "BtnOpenStorage", "6. BACKUP FOLDER" },
                    { "TabOther", "SETTINGS" },

                    { "BtnAddCustom", "➕ Add Item" },
                    { "BtnRestore", "🔄 Restore..." },
                    { "BtnScanGames", "1. Scan Games (12,500+)" },

                    { "TabScannerTip", "Game Scanner — auto-detect game saves across drives via PCGamingWiki (12,500+ games)" },
                    { "TabAddProgramTip", "Add program / game from shortcut (.lnk / .exe) or manually add any folder or registry key" },
                    { "TabBackupTip", "View the list of your tracked games and applications" },
                    { "BtnBackupNowTip", "Create a fresh backup of all selected games and apps now" },
                    { "TabRestoreTip", "Restore game saves, configs, and registry from backups" },
                    { "BtnOpenStorageTip", "Open backup storage folder in Windows Explorer" },
                    { "BtnTelegramTip", "Telegram — ClearHub\nClearCore Updates — Useful Apps & Community" },
                    { "BtnGitHubTip", "GitHub — ClearHub\nSource code & ClearCore releases • github.com/CClearHub" },
                    { "TabOtherTip", "Application settings: archives, autostart, cloud sync, exclusions, and roots" },
                    { "TrackedItemsHeader", "Your tracked games and apps:" },

                    { "FilterAll", "All" },
                    { "FilterGames", "🎮 Games" },
                    { "FilterApps", "💻 Apps" },

                    { "StatusReady", "Ready" },
                    { "StatusBackingUp", "Backing up..." },
                    { "StatusDone", "Done!" },
                    { "LastBackupLabel", "Last backup:" },
                    { "NeverBackedUp", "Never" },
                    { "TotalItemsLabel", "Total items: {0} (active: {1})" },

                    { "EmptyTitle", "Your backup list is empty" },
                    { "EmptySubtitle", "Click the search icon above to scan game saves or «+» for auto-detection\nand manually adding any custom folder, file, or registry key." },

                    { "CardGameBadge", "🎮 GAME" },
                    { "CardAppBadge", "💻 APP" },
                    { "CardOpenBackupTip", "Open backup folder (for manual copy)" },
                    { "CardOpenLiveTip", "Open live folder on disk" },
                    { "CardDeleteTip", "Remove from list" },
                    { "CardDeleteConfirm", "Remove «{0}» from backup configuration?" },
                    { "CardDeleteTitle", "Confirmation" },
                    { "ConfirmBackupNowTitle", "Create Backup" },
                    { "ConfirmBackupNowMsg", "Do you really want to run backup for all active games and applications now?" },
                    { "CardOnlyRegistryNote", "This item only backs up Windows registry keys (no file paths specified)." },

                    // Section: SETTINGS
                    { "OtherTitle", "Application Settings" },
                    { "LanguageLabel", "Interface language:" },
                    { "ThemeLabel", "Color theme:" },
                    { "ThemeDark", "Dark" },
                    { "ThemeLight", "Light" },
                    { "AutoCheckUpdates", "Check for updates on every application launch" },
                    { "BtnCheckUpdates", "Check Now" },
                    { "ChkBgAnim", "Animated background" },

                    { "SectionScanning", "Game & Save Detection (Scanning):" },
                    { "OverrideMaxThreads", "Limit CPU scanning threads (requires restart)" },
                    { "ExcludeScreenshots", "Do not backup in-game screenshots (saves disk space)" },
                    { "ShowDeselected", "Show deselected games in list" },
                    { "ShowUnchanged", "Show games with no new saves" },
                    { "ShowUnscanned", "Show unscanned games from manifest" },
                    { "ExcludeCloudHeader", "Skip local backup for games with cloud saves on platforms:" },

                    { "SectionBackup", "Backup Creation Options:" },
                    { "RetentionFull", "Full ZIP archives to keep:" },
                    { "RetentionDiff", "Differential copies:" },
                    { "FormatLabel", "Storage format:" },
                    { "FormatSimple", "Plain folders" },
                    { "FormatZip", "ZIP archive" },
                    { "FormatBoth", "Plain + ZIP archive" },
                    { "AutoStartup", "Automatic backup on Windows logon" },
                    { "AutoShutdown", "Automatic backup before PC shutdown" },
                    { "OnlyConstructive", "Protection: skip backup if local saves were deleted" },
                    { "LightModsMode", "Light mode for mods (.pw.toml — re-download on restore)" },
                    { "StoragePathLabel", "Where to store backups (folder on disk):" },
                    { "BtnBrowse", "Browse..." },

                    { "SectionManifest", "Save Games Database (12,500+ titles):" },
                    { "BtnUpdateManifest", "Update game database" },
                    { "ManifestChecked", "Checked:" },
                    { "ManifestUpdated", "Updated:" },

                    { "SectionCloud", "Cloud Storage (Google Drive, OneDrive, Dropbox):" },
                    { "RcloneLabel", "Rclone utility:" },
                    { "RcloneStatusDisabled", "Notice: Cloud backups are disabled because Rclone is unavailable." },
                    { "BtnGetRclone", "Get Rclone" },
                    { "BtnBrowseRclone", "📁 Browse..." },
                    { "BtnSyncCloudNow", "⚡ Upload to Cloud Now" },
                    { "ChkSyncCloudOnBackup", "Upload to cloud automatically after each backup" },
                    { "CloudRemoteLabel", "Cloud storage (Remote):" },
                    { "CloudArgsLabel", "Rclone arguments:" },
                    { "RcloneFound", "✔ Rclone active: {0}" },
                    { "RcloneNotFound", "⚠ Rclone not found (specify path to rclone.exe or click «Browse...»)" },

                    { "SectionRoots", "Game Installation Folders on Disk:" },
                    { "BtnAddRoot", "➕ Add Game Folder" },
                    { "StoreMicrosoft", "Microsoft Store" },
                    { "StoreSteam", "Steam" },
                    { "StoreEpic", "Epic Games" },
                    { "StoreGOG", "GOG" },
                    { "StoreOther", "Other" },

                    { "SectionExclusions", "Exclusions (what NOT to backup):" },
                    { "ExclusionPaths", "Folders and files:" },
                    { "ExclusionRegistry", "Registry keys:" },
                    { "BtnAddExFolder", "➕ Folder" },
                    { "BtnAddExFile", "➕ File" },
                    { "BtnAddExManual", "➕ Custom" },
                    { "BtnAddExRegistry", "➕ Add Exclusion" },
                    { "NoExclusions", "No active exclusions (everything is backed up)" },

                    { "SectionRedirects", "Path Redirection (transfer to another PC or drive):" },
                    { "ReverseRedirects", "Reverse source and target paths on restore" },
                    { "BtnAddRedirect", "➕ Add Redirect" },
                    { "NoRedirects", "No redirect rules" },
                    { "RedirectSource", "Source:" },
                    { "RedirectTarget", "Target:" },

                    // INFO [i] POPUP / TOOLTIP DESCRIPTIONS (EN)
                    { "InfoSettingsTitle", "Application Settings" },
                    { "InfoSettingsDesc", "General program settings: language selection (Russian / English), theme switching (Dark / Light), and checking for application updates." },

                    { "InfoScanningTitle", "Scanning" },
                    { "InfoScanningDesc", "Save detection settings: CPU thread limit, filtering out store screenshots, and excluding games that already sync automatically via cloud providers (Steam Cloud, Epic Games, GOG, EA, Uplay)." },

                    { "InfoBackupTitle", "Backup Parameters (Options)" },
                    { "InfoBackupDesc", "COMPLETE GUIDE TO BACKUP OPTIONS:\n\n1. Retain Full ZIP Archives:\nNumber of full archive snapshots stored on disk (1 to 30). Each full archive contains 100% of all tracked saves. When a new archive is created exceeding the limit, the oldest archive is automatically deleted to free disk space.\n\n2. Differential Copies:\nLightweight intermediate snapshots. Instead of saving all files, a differential copy only stores files that changed since the last full backup.\n• 0 (recommended) — disabled, always creates reliable full ZIP archives.\n• 1–10 — number of fast differential copies between full archives.\n\n3. Storage Format:\n• Plain (folders): saves files as open directories (Storage\\Games and Storage\\Apps) for direct access and editing.\n• ZIP Archive: bundles all saves into a single compressed file with date stamp. Protects against accidental corruption and saves space.\n• Plain + ZIP (default): saves both open folders and timestamped ZIP archives in Storage\\Archives.\n\n4. Automatic Backup on Windows Logon:\nSilently updates backups in background when you log into Windows.\n\n5. Automatic Backup before Shutdown:\nAutomatically backs up fresh save files when Windows starts shutting down or rebooting.\n\n6. Data Loss Protection (onlyConstructive):\nIf a game was uninstalled or saves deleted from disk, ClearCore will not overwrite your backup with missing data, preserving existing backups intact.\n\n7. Target Backup Folder:\nDefault is 'Storage' next to ClearCore.exe. You can also specify any external drive (e.g. E:\\Backups) or cloud folder." },

                    { "InfoManifestTitle", "Manifest (12,500+ Games)" },
                    { "InfoManifestDesc", "The PCGamingWiki database (12,500+ games) containing verified save locations and Windows registry keys. The 'Update manifest' button downloads the latest database from GitHub." },

                    { "InfoCloudTitle", "Cloud Storage (Rclone)" },
                    { "InfoCloudDesc", "COMPLETE GUIDE TO CLOUD STORAGE:\n\n1. Rclone Utility:\nA free, open-source command-line tool connecting ClearCore to 40+ cloud providers (Google Drive, Yandex Disk, OneDrive, Dropbox, MEGA, WebDAV, etc.).\n\n2. Cloud Remote:\nThe name of your configured cloud remote in Rclone (e.g. 'gdrive:' or 'yandex:'), set up via 'rclone config'.\n\n3. Rclone Arguments (--fast-list --ignore-checksum):\nPerformance flags:\n• --fast-list: queries directory trees in single bulk API requests.\n• --ignore-checksum: compares files by modification date and size without heavy hashing.\n\n4. Upload Automatically after each Backup:\nWhen enabled, ClearCore will upload fresh archives to your remote cloud disk right after local backup finishes." },

                    { "InfoRootsTitle", "Game Installation Root Folders" },
                    { "InfoRootsDesc", "Game installation directories (Steam libraries, Epic Games, GOG, custom game folders) where the scanner detects installed games. You can add any custom game folders using the '➕ Add Root Folder' button." },

                    { "InfoExclusionsTitle", "Backup Exclusions" },
                    { "InfoExclusionsDesc", "Blacklist of paths, files, or registry keys that ClearCore should completely ignore during backup operations (e.g., temporary shader caches, crash dumps, or log files)." },

                    { "InfoRedirectsTitle", "Redirects" },
                    { "InfoRedirectsDesc", "Path redirection rules for transferring saves between different computers when the game is installed in a different location or drive." },

                    // Checkbox Tooltips (EN)
                    { "ChkBgAnimDesc", "Smooth interactive liquid-glass background with flowing caustic light waves" },
                    { "AutoCheckUpdatesDesc", "Automatically check for newer ClearCore releases on GitHub at application launch and notify if an update is available." },
                    { "OverrideMaxThreadsDesc", "Allows manually overriding the number of CPU threads used for parallel game scanning and backup (requires application restart)." },
                    { "ExcludeScreenshotsDesc", "Do not include launcher-specific screenshots (Steam, Epic, etc.) in backups to save disk storage." },
                    { "ShowDeselectedDesc", "Show games and apps in the list even if backup is disabled for them." },
                    { "ShowUnchangedDesc", "Show games whose save files have not changed since the last backup operation." },
                    { "ShowUnscannedDesc", "Show games from the manifest database whose save folders have not been scanned yet." },
                    { "CloudExcludeEpicDesc", "Skip local backup for Epic Games Store titles that already support Epic Cloud saves." },
                    { "CloudExcludeGOGDesc", "Skip local backup for GOG Galaxy titles that already support GOG Cloud saves." },
                    { "CloudExcludeOriginDesc", "Skip local backup for EA App / Origin titles that already support EA Cloud saves." },
                    { "CloudExcludeSteamDesc", "Skip local backup for Steam titles that already have Steam Cloud saves enabled." },
                    { "CloudExcludeUplayDesc", "Skip local backup for Ubisoft Connect / Uplay titles with Ubisoft cloud save support." },
                    { "AutoStartupDesc", "Automatically execute a quick silent backup when user logs into Windows." },
                    { "AutoShutdownDesc", "Automatically backup all game saves when the computer shuts down or restarts." },
                    { "OnlyConstructiveDesc", "Data loss protection: skip backup if local save files were removed, preventing overwriting good backups with missing data." },
                    { "LightModsModeDesc", "Space saver for modpacks using .index\\*.pw.toml: skip .jar/.zip mods with a valid download.url (auto-downloaded with hash check on restore). Manual mods are always copied in full." },
                    { "ChkSyncCloudOnBackupDesc", "Automatically upload backups to configured Rclone cloud storage right after local backup finishes." },
                    { "ReverseRedirectsDesc", "Apply path redirect rules in reverse when restoring saves on a different machine." },
                    { "CardChkDesc", "Enable or disable backup for this item." },
                    { "RestoreItemChkDesc", "Select this item to restore its files and configurations from backup." },
                    { "ScannerGameChkDesc", "Select to add this detected game to your active backup list." },

                    { "RetentionFullDesc", "Number of full ZIP archives kept on disk. When creating an archive exceeding the limit, the oldest archive is automatically deleted to save space." },
                    { "RetentionDiffDesc", "Differential backup is a lightweight archive storing only files changed since the last full backup.\n• 0 (default): disabled, always creates a reliable full archive.\n• 1–10: number of fast intermediate differential copies between full archives." },
                    { "FormatDesc", "Backup storage format:\n• Plain (folders): uncompressed folders (Storage\\Games and Storage\\Apps) for quick manual inspection.\n• ZIP archive: compresses everything into a timestamped ZIP file to save disk space.\n• Plain + ZIP (default): saves both open folders and timestamped archives." },
                    { "StoragePathDesc", "Destination folder for backups.\nDefault is 'Storage' next to ClearCore.exe. You can also specify an external HDD (e.g. E:\\Backups) or cloud folder." },
                    { "CloudRemoteDesc", "Name of your configured Rclone remote storage (e.g., gdrive: or yandex:), set up via 'rclone config'." },
                    { "CloudArgsDesc", "Rclone flags for faster synchronization:\n• --fast-list: queries directory trees in single bulk API requests.\n• --ignore-checksum: compares files by timestamp and size without slow hashing." },
                    { "RclonePathDesc", "Path to rclone.exe. If placed next to ClearCore, it is detected automatically." },

                    // Settings tabs & Appearance
                    { "SettingsTitle", "Settings" },
                    { "SettingsTabGeneral", "General" },
                    { "SettingsTabAppearance", "Appearance" },
                    { "GeneralSubtitle", "Language, scanning, schedule, cloud sync, and paths." },
                    { "AppearanceSubtitle", "How ClearCore looks on this device." },
                    { "AppearanceSectionVisual", "Visual" },
                    { "ModeLabel", "Mode" },
                    { "ModeLight", "Light" },
                    { "ModeDark", "Dark" },
                    { "ModeSystem", "System" },
                    { "ThemePresetLabel", "Theme" },
                    { "CleanDaylightContrastHint", "Turn contrast up to 100% to enjoy this theme!" },
                    { "ThemeCustom", "Custom" },
                    { "AccentLabel", "Accent" },
                    { "BackgroundLabel", "Background" },
                    { "TextColorLabel", "Text" },
                    { "BtnResetColor", "Reset" },
                    { "ContrastLabel", "Contrast" },
                    { "GlassThemeLabel", "Glass" },
                    { "GlassOff", "Off" },
                    { "GlassTransparent", "Transparent" },
                    { "GlassFrosted", "Frosted" },
                    { "GlassBlurred", "Blurred" },
                    { "GlassLiquid", "Liquid Glass" },
                    { "GlassLiquid3D", "Liquid Glass 3D" },
                    { "ColorPickerTitle", "Selected Theme Color" },
                    { "ColorPickerSubtitle", "Pick a shade or enter a HEX code" },
                    { "BtnApplyColor", "Apply" },
                    { "BtnCancel", "Cancel" },
                    { "AnimatedBgLabel", "Animated background" },
                    { "WallpaperTitle", "Wallpaper" },
                    { "BadgeNew", "New" },
                    { "BtnChooseWallpaper", "Choose" },
                    { "BtnReplaceWallpaper", "Replace" },
                    { "BtnRemoveWallpaper", "Remove" },
                    { "PreviewMainLabel", "Main screen preview" },
                    { "PreviewSettingsLabel", "Settings preview" },
                    { "PreviewMainPlaceholder", "Your games and apps" },
                    { "PreviewSettingsOverlayText", "Interface stays clearly legible over wallpaper." },
                    { "WallpaperShowOnLabel", "Show on" },
                    { "ShowOnAll", "All screens" },
                    { "ShowOnMain", "Main screen only" },
                    { "WallpaperEffectLabel", "Effect" },
                    { "EffectNone", "None" },
                    { "EffectDithering", "Dithering" },
                    { "EffectAscii", "ASCII" },
                    { "EffectHalftone", "Halftone" },
                    { "EffectScanlines", "Scanlines" },
                    { "WallpaperScalingLabel", "Image scaling" },
                    { "ScaleFill", "Fill" },
                    { "ScaleFit", "Fit" },
                    { "ScaleFitWidth", "Fit width" },
                    { "ScaleFitHeight", "Fit height" },
                    { "ScaleStretch", "Stretch" },
                    { "ScaleOriginal", "Original size" },
                    { "WallpaperVisibilityLabel", "Visibility" },
                    { "WallpaperSettingsVisibilityLabel", "Visibility in settings" },
                    { "WallpaperBlurLabel", "Image blur" },
                    { "WallpaperSmoothFadeLabel", "Smooth fade to background" },
                    { "ShutdownBlockReason", "ClearCore: saving backup before PC shutdown..." },
                    { "TaskErrorTitle", "Task Scheduler Error" },
                    { "TaskAdminRequiredTitle", "Administrator Privileges Required" },
                    { "TaskAdminRequiredPrompt", "Administrator privileges are required to modify or remove the auto-backup task in Windows Task Scheduler.\n\nRetry with administrator privileges (UAC)?" },
                    { "TaskSyncFailedMsg", "Failed to synchronize this setting with Windows. The checkbox has been reverted to match the actual OS state.\n\nDetails:\n{0}" },
                    { "TaskDesyncFailedMsg", "Active or legacy auto-backup tasks were detected in Windows and could not be removed automatically. Settings have been synced to match actual OS state.\n\nDetails:\n{0}" },
                    { "StorageNotWritableTitle", "Folder Not Writable" },
                    { "StorageNotWritableMsg", "Cannot write files to the selected backup folder:\n{0}\n\nReason: {1}\n\nPlease choose another folder with write permissions (for example, on another drive or inside your user folder)." },
                    { "FilteredEmptyTitle", "All items hidden by filters" },
                    { "FilteredEmptySubtitle", "Items exist in your list, but are hidden by current visibility filters (see «Settings → General → Scanning»)." },
                    { "ItemsHiddenSuffix", " (hidden by filters: {0})" },
                    { "ManifestInvalidMsg", "The downloaded database file is corrupted or invalid. Your previous local game database has been preserved." },
                    { "RestoreFromZipNotice", "Restoring from ZIP archive..." },
                    { "RootMissingTip", "Folder or drive is currently unavailable (external drive disconnected or path does not exist)." },
                    { "RcloneInvalidRemoteMsg", "Please select a configured cloud remote first. If the list is empty, configure a remote using «rclone config»." }
                }
            }
        };

        public static string T(string key, params object[] args)
        {
            Dictionary<string, string> dict;
            if (!Strings.TryGetValue(_lang, out dict))
            {
                dict = Strings["ru"];
            }

            string val;
            if (!dict.TryGetValue(key, out val))
            {
                if (Strings["ru"].TryGetValue(key, out val))
                {
                    // Fallback to ru
                }
                else
                {
                    val = key;
                }
            }

            if (args != null && args.Length > 0)
            {
                try { return string.Format(val, args); }
                catch { return val; }
            }
            return val;
        }
    }
}
