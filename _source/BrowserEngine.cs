using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace ClearCoreApp
{
    public enum BrowserEngineKind
    {
        None = 0,
        Chromium = 1,
        Gecko = 2
    }

    public enum ExtensionStoreKind
    {
        ChromeWebStore = 0,
        EdgeAddons = 1,
        FirefoxAmo = 2
    }

    public class BrowserProfileInfo
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public BrowserEngineKind Engine { get; set; }
        public ExtensionStoreKind Store { get; set; }
        public string[] ProcessNames { get; set; }
        public string ProfileRoot { get; set; }
        public bool IsPortable { get; set; }
    }

    internal class BrowserDescriptor
    {
        public string Id;
        public string DisplayName;
        public BrowserEngineKind Engine;
        public ExtensionStoreKind Store;
        public string[] ExeKeywords;
        public string[] ProductKeywords;
        public string[] ProcessNames;
        public Func<string[]> ResolveDataRoots;
    }

    internal class BrowserExtensionEntry
    {
        public string Id;
        public string Name;
        public string Version;
        public string Description;
        public string ProfileLabel;
        public string StoreUrl;
        public string LocalBackupFolder;
        public bool IsUnpacked;
        public bool DirectXpiBackedUp;
    }

    public static class BrowserEngine
    {
        private static readonly BrowserDescriptor[] KnownBrowsers = BuildDescriptors();

        private static BrowserDescriptor[] BuildDescriptors()
        {
            return new BrowserDescriptor[]
            {
                // Chromium family
                new BrowserDescriptor
                {
                    Id = "google_chrome",
                    DisplayName = "Google Chrome",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "chrome" },
                    ProductKeywords = new[] { "google chrome" },
                    ProcessNames = new[] { "chrome" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\Google\Chrome\User Data")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "microsoft_edge",
                    DisplayName = "Microsoft Edge",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.EdgeAddons,
                    ExeKeywords = new[] { "msedge" },
                    ProductKeywords = new[] { "microsoft edge" },
                    ProcessNames = new[] { "msedge" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\Microsoft\Edge\User Data")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "brave",
                    DisplayName = "Brave",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "brave" },
                    ProductKeywords = new[] { "brave" },
                    ProcessNames = new[] { "brave" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\BraveSoftware\Brave-Browser\User Data")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "vivaldi",
                    DisplayName = "Vivaldi",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "vivaldi" },
                    ProductKeywords = new[] { "vivaldi" },
                    ProcessNames = new[] { "vivaldi" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\Vivaldi\User Data")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "opera_gx",
                    DisplayName = "Opera GX",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "opera gx" },
                    ProductKeywords = new[] { "opera gx" },
                    ProcessNames = new[] { "opera" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\Opera Software\Opera GX Stable")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "opera",
                    DisplayName = "Opera",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "opera", "launcher" },
                    ProductKeywords = new[] { "opera internet browser", "opera browser", "opera stable", "opera" },
                    ProcessNames = new[] { "opera" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\Opera Software\Opera Stable")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "yandex_browser",
                    DisplayName = "Yandex Browser",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "yandex", "browser" },
                    ProductKeywords = new[] { "yandex browser", "яндекс браузер", "yandex" },
                    ProcessNames = new[] { "browser" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\Yandex\YandexBrowser\User Data")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "arc",
                    DisplayName = "Arc",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "arc" },
                    ProductKeywords = new[] { "arc browser", "the browser company", "arc" },
                    ProcessNames = new[] { "arc" },
                    ResolveDataRoots = () => ResolveArcRoots()
                },
                new BrowserDescriptor
                {
                    Id = "chromium",
                    DisplayName = "Chromium",
                    Engine = BrowserEngineKind.Chromium,
                    Store = ExtensionStoreKind.ChromeWebStore,
                    ExeKeywords = new[] { "chromium", "chrome" },
                    ProductKeywords = new[] { "ungoogled chromium", "chromium" },
                    ProcessNames = new[] { "chrome", "chromium" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%LOCALAPPDATA%\Chromium\User Data")
                    }
                },

                // Gecko family
                new BrowserDescriptor
                {
                    Id = "firefox",
                    DisplayName = "Mozilla Firefox",
                    Engine = BrowserEngineKind.Gecko,
                    Store = ExtensionStoreKind.FirefoxAmo,
                    ExeKeywords = new[] { "firefox" },
                    ProductKeywords = new[] { "mozilla firefox", "firefox" },
                    ProcessNames = new[] { "firefox" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\Mozilla\Firefox")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "zen",
                    DisplayName = "Zen Browser",
                    Engine = BrowserEngineKind.Gecko,
                    Store = ExtensionStoreKind.FirefoxAmo,
                    ExeKeywords = new[] { "zen" },
                    ProductKeywords = new[] { "zen browser", "zen" },
                    ProcessNames = new[] { "zen" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\zen")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "librewolf",
                    DisplayName = "LibreWolf",
                    Engine = BrowserEngineKind.Gecko,
                    Store = ExtensionStoreKind.FirefoxAmo,
                    ExeKeywords = new[] { "librewolf" },
                    ProductKeywords = new[] { "librewolf" },
                    ProcessNames = new[] { "librewolf" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\LibreWolf")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "floorp",
                    DisplayName = "Floorp",
                    Engine = BrowserEngineKind.Gecko,
                    Store = ExtensionStoreKind.FirefoxAmo,
                    ExeKeywords = new[] { "floorp" },
                    ProductKeywords = new[] { "floorp" },
                    ProcessNames = new[] { "floorp" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\Floorp")
                    }
                },
                new BrowserDescriptor
                {
                    Id = "waterfox",
                    DisplayName = "Waterfox",
                    Engine = BrowserEngineKind.Gecko,
                    Store = ExtensionStoreKind.FirefoxAmo,
                    ExeKeywords = new[] { "waterfox" },
                    ProductKeywords = new[] { "waterfox" },
                    ProcessNames = new[] { "waterfox" },
                    ResolveDataRoots = () => new[]
                    {
                        ExpandPath(@"%APPDATA%\Waterfox")
                    }
                }
            };
        }

        private static string ExpandPath(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            try { return Environment.ExpandEnvironmentVariables(raw); }
            catch { return raw; }
        }

        private static string[] ResolveArcRoots()
        {
            var list = new List<string>();
            try
            {
                string pkgs = ExpandPath(@"%LOCALAPPDATA%\Packages");
                if (Directory.Exists(pkgs))
                {
                    foreach (var d in Directory.GetDirectories(pkgs, "TheBrowserCompany.Arc_*"))
                    {
                        string ud = Path.Combine(d, "LocalCache", "Local", "Arc", "User Data");
                        if (Directory.Exists(ud)) list.Add(ud);
                    }
                }
            }
            catch { }
            string std = ExpandPath(@"%LOCALAPPDATA%\Arc\User Data");
            if (Directory.Exists(std) && !list.Contains(std, StringComparer.OrdinalIgnoreCase))
                list.Add(std);
            return list.ToArray();
        }

        private static string BuildBrowserDescription(BrowserEngineKind engine)
        {
            bool isEn = I18n.CurrentLanguage == "en";
            if (engine == BrowserEngineKind.Gecko)
            {
                return isEn
                    ? "Browser profile (settings, bookmarks, history, extensions, passwords & certs)"
                    : "Профиль браузера (настройки, закладки, история, расширения .xpi и сертификаты)";
            }
            return isEn
                ? "Browser settings (search, appearance, privacy), bookmarks (HTML) & extension catalog"
                : "Настройки браузера (поиск, вид, приватность), закладки (HTML) и каталог расширений";
        }

        private static bool LooksLikeChromiumRoot(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            if (File.Exists(Path.Combine(dir, "Local State"))) return true;
            if (File.Exists(Path.Combine(dir, "Preferences")) || File.Exists(Path.Combine(dir, "Bookmarks"))) return true;
            try
            {
                foreach (var sub in Directory.GetDirectories(dir))
                {
                    string name = Path.GetFileName(sub);
                    if (name.Equals("System Profile", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (File.Exists(Path.Combine(sub, "Preferences")) || File.Exists(Path.Combine(sub, "Bookmarks")))
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static bool LooksLikeGeckoRoot(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
            if (File.Exists(Path.Combine(dir, "profiles.ini"))) return true;
            if (File.Exists(Path.Combine(dir, "prefs.js")) &&
                (File.Exists(Path.Combine(dir, "places.sqlite")) || File.Exists(Path.Combine(dir, "extensions.json"))))
                return true;
            string profilesSub = Path.Combine(dir, "Profiles");
            if (Directory.Exists(profilesSub))
            {
                try
                {
                    foreach (var sub in Directory.GetDirectories(profilesSub))
                    {
                        if (File.Exists(Path.Combine(sub, "prefs.js")) || File.Exists(Path.Combine(sub, "places.sqlite")))
                            return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static BrowserDescriptor MatchDescriptor(string targetPath, string exeLower, string prodLower)
        {
            string pathLower = (targetPath ?? "").ToLowerInvariant();

            // Disambiguate Opera GX before Opera, Ungoogled Chromium before Chrome, Yandex before generic "browser"
            if (pathLower.Contains("opera gx") || prodLower.Contains("opera gx") || exeLower.Contains("opera gx"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "opera_gx");
            if (pathLower.Contains("opera") && (exeLower == "opera" || exeLower == "launcher" || prodLower.Contains("opera")))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "opera");
            if (pathLower.Contains("yandex") || prodLower.Contains("yandex") || prodLower.Contains("яндекс") || exeLower.Contains("yandex"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "yandex_browser");
            if (exeLower == "msedge" || prodLower.Contains("microsoft edge") || pathLower.Contains(@"\microsoft\edge"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "microsoft_edge");
            if (exeLower == "brave" || prodLower.Contains("brave") || pathLower.Contains("bravesoftware"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "brave");
            if (exeLower == "vivaldi" || prodLower.Contains("vivaldi"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "vivaldi");
            if (exeLower == "arc" || pathLower.Contains("thebrowsercompany.arc") || prodLower == "arc" || prodLower.Contains("arc browser"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "arc");
            if (prodLower.Contains("chromium") || exeLower == "chromium" || pathLower.Contains(@"\chromium\"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "chromium");
            if (exeLower == "chrome" || prodLower.Contains("google chrome") || pathLower.Contains(@"\google\chrome"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "google_chrome");

            if (exeLower == "zen" || prodLower.Contains("zen browser") || pathLower.Contains(@"\zen browser\"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "zen");
            if (exeLower == "librewolf" || prodLower.Contains("librewolf"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "librewolf");
            if (exeLower == "floorp" || prodLower.Contains("floorp"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "floorp");
            if (exeLower == "waterfox" || prodLower.Contains("waterfox"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "waterfox");
            if (exeLower == "firefox" || prodLower.Contains("firefox") || pathLower.Contains("mozilla firefox"))
                return KnownBrowsers.FirstOrDefault(b => b.Id == "firefox");

            return null;
        }

        private static string FindPortableBrowserRoot(string exeDir, out BrowserEngineKind engine)
        {
            engine = BrowserEngineKind.None;
            if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir)) return null;

            var candidates = new List<string>
            {
                Path.Combine(exeDir, "User Data"),
                Path.Combine(exeDir, "Data", "User Data"),
                Path.Combine(exeDir, "Data", "profile"),
                Path.Combine(exeDir, "Data", "Profile"),
                Path.Combine(exeDir, "Profile"),
                Path.Combine(exeDir, "Profiles"),
                Path.Combine(exeDir, "profile"),
                Path.Combine(exeDir, "Browser", "TorBrowser", "Data", "Browser")
            };

            try
            {
                string parentDir = Path.GetDirectoryName(exeDir);
                if (!string.IsNullOrEmpty(parentDir) && Directory.Exists(parentDir))
                {
                    candidates.Add(Path.Combine(parentDir, "Data", "profile"));
                    candidates.Add(Path.Combine(parentDir, "Data", "Profile"));
                    candidates.Add(Path.Combine(parentDir, "User Data"));
                    candidates.Add(Path.Combine(parentDir, "Data", "User Data"));
                    // Handle PortableApps layout: App\<BrowserName>\<browser>.exe + Data\profile
                    string grandParent = Path.GetDirectoryName(parentDir);
                    if (!string.IsNullOrEmpty(grandParent) && Directory.Exists(grandParent))
                    {
                        candidates.Add(Path.Combine(grandParent, "Data", "profile"));
                        candidates.Add(Path.Combine(grandParent, "Data", "Profile"));
                        candidates.Add(Path.Combine(grandParent, "User Data"));
                        candidates.Add(Path.Combine(grandParent, "Data", "User Data"));
                    }
                }
            }
            catch { }

            foreach (var c in candidates)
            {
                if (LooksLikeChromiumRoot(c)) { engine = BrowserEngineKind.Chromium; return c; }
                if (LooksLikeGeckoRoot(c)) { engine = BrowserEngineKind.Gecko; return c; }
            }
            return null;
        }

        public static bool TryDetectBrowserForExecutable(
            string targetPath,
            string exeDir,
            string exeLower,
            string prodLower,
            ProgramDetectionResult result)
        {
            if (result == null) return false;

            BrowserDescriptor desc = MatchDescriptor(targetPath, exeLower, prodLower);

            // 1. Check portable layout near exe first
            BrowserEngineKind portableEngine;
            string portableRoot = FindPortableBrowserRoot(exeDir, out portableEngine);
            if (!string.IsNullOrEmpty(portableRoot))
            {
                result.SuggestedType = "App";
                if (desc != null)
                    result.SuggestedName = desc.DisplayName + " (Portable)";
                else if (string.IsNullOrEmpty(result.SuggestedName))
                    result.SuggestedName = Path.GetFileNameWithoutExtension(targetPath);
                result.SuggestedDescription = BuildBrowserDescription(portableEngine);
                BackupEngine.AddUniquePath(result.Paths, BackupEngine.ConvertToPortablePath(portableRoot));
                return true;
            }

            if (desc == null) return false;

            bool foundAnyRoot = false;
            foreach (var root in desc.ResolveDataRoots())
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                bool valid = desc.Engine == BrowserEngineKind.Chromium
                    ? LooksLikeChromiumRoot(root)
                    : LooksLikeGeckoRoot(root);
                if (valid)
                {
                    BackupEngine.AddUniquePath(result.Paths, BackupEngine.ConvertToPortablePath(root));
                    foundAnyRoot = true;
                }
            }

            if (foundAnyRoot)
            {
                result.SuggestedName = desc.DisplayName;
                result.SuggestedType = "App";
                result.SuggestedDescription = BuildBrowserDescription(desc.Engine);
                return true;
            }

            return false;
        }

        public static List<DetectedGame> ScanInstalledBrowsers(AppConfig currentConfig)
        {
            var detected = new List<DetectedGame>();
            foreach (var desc in KnownBrowsers)
            {
                var foundRoots = new List<string>();
                try
                {
                    foreach (var root in desc.ResolveDataRoots())
                    {
                        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                        bool valid = desc.Engine == BrowserEngineKind.Chromium
                            ? LooksLikeChromiumRoot(root)
                            : LooksLikeGeckoRoot(root);
                        if (valid) foundRoots.Add(root);
                    }
                }
                catch { }

                if (foundRoots.Count == 0) continue;

                var portablePaths = new List<string>();
                long totalBytes = 0;
                int fileCount = 0;

                foreach (var root in foundRoots)
                {
                    string p = BackupEngine.ConvertToPortablePath(root);
                    if (!portablePaths.Contains(p, StringComparer.OrdinalIgnoreCase))
                        portablePaths.Add(p);

                    EstimateBrowserRootSize(root, desc.Engine, ref totalBytes, ref fileCount);
                }

                if (fileCount == 0 && totalBytes == 0) continue;

                bool alreadyAdded = IsBrowserAlreadyAdded(desc.DisplayName, portablePaths, currentConfig);

                detected.Add(new DetectedGame
                {
                    id = "browser_" + desc.Id,
                    name = desc.DisplayName,
                    itemType = "App",
                    description = BuildBrowserDescription(desc.Engine),
                    totalBytes = totalBytes,
                    fileCount = fileCount,
                    paths = portablePaths,
                    registryKeys = new List<string>(),
                    alreadyAdded = alreadyAdded,
                    isSelected = !alreadyAdded
                });
            }
            return detected;
        }

        private static bool IsBrowserAlreadyAdded(string displayName, List<string> portablePaths, AppConfig cfg)
        {
            if (cfg == null || cfg.items == null) return false;
            foreach (var item in cfg.items)
            {
                if (item == null) continue;
                if (!string.IsNullOrEmpty(item.name) &&
                    item.name.Equals(displayName, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (item.paths != null)
                {
                    foreach (var ip in item.paths)
                    {
                        string expIp = ExpandPath(ip).TrimEnd('\\', '/');
                        foreach (var bp in portablePaths)
                        {
                            string expBp = ExpandPath(bp).TrimEnd('\\', '/');
                            if (expIp.Equals(expBp, StringComparison.OrdinalIgnoreCase))
                                return true;
                        }
                    }
                }
            }
            return false;
        }

        private static void EstimateBrowserRootSize(string root, BrowserEngineKind engine, ref long totalBytes, ref int fileCount)
        {
            try
            {
                if (engine == BrowserEngineKind.Chromium)
                {
                    AddFileStats(Path.Combine(root, "Local State"), ref totalBytes, ref fileCount);
                    foreach (var profDir in GetChromiumProfileDirs(root))
                    {
                        AddFileStats(Path.Combine(profDir, "Preferences"), ref totalBytes, ref fileCount);
                        AddFileStats(Path.Combine(profDir, "Web Data"), ref totalBytes, ref fileCount);
                        AddFileStats(Path.Combine(profDir, "Shortcuts"), ref totalBytes, ref fileCount);
                        AddFileStats(Path.Combine(profDir, "Bookmarks"), ref totalBytes, ref fileCount);
                        AddFileStats(Path.Combine(profDir, "Bookmarks.bak"), ref totalBytes, ref fileCount);
                        AddDirStatsFiltered(Path.Combine(profDir, "Local Extension Settings"), ref totalBytes, ref fileCount);
                        AddDirStatsFiltered(Path.Combine(profDir, "Sync Extension Settings"), ref totalBytes, ref fileCount);
                        AddChromiumExtIndexedDbStats(profDir, ref totalBytes, ref fileCount);
                    }
                }
                else
                {
                    AddFileStats(Path.Combine(root, "profiles.ini"), ref totalBytes, ref fileCount);
                    foreach (var profDir in GetGeckoProfileDirs(root))
                    {
                        foreach (var fn in new[] { "prefs.js", "user.js", "xulstore.json", "handlers.json", "search.json.mozlz4", "containers.json",
                            "places.sqlite", "favicons.sqlite", "extensions.json", "extension-settings.json", "logins.json", "key4.db", "cert9.db" })
                        {
                            AddFileStats(Path.Combine(profDir, fn), ref totalBytes, ref fileCount);
                        }
                        AddDirStatsFiltered(Path.Combine(profDir, "extensions"), ref totalBytes, ref fileCount);
                        AddDirStatsFiltered(Path.Combine(profDir, "browser-extension-data"), ref totalBytes, ref fileCount);
                        AddDirStatsFiltered(Path.Combine(profDir, "chrome"), ref totalBytes, ref fileCount);
                    }
                }
            }
            catch { }
        }

        private static void AddFileStats(string filePath, ref long totalBytes, ref int fileCount)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    totalBytes += new FileInfo(filePath).Length;
                    fileCount++;
                }
            }
            catch { }
        }

        private static void AddDirStatsFiltered(string dirPath, ref long totalBytes, ref int fileCount)
        {
            if (!Directory.Exists(dirPath)) return;
            try
            {
                foreach (var fi in new DirectoryInfo(dirPath).GetFiles("*", SearchOption.AllDirectories))
                {
                    if (ShouldExcludeBrowserPath(fi.FullName)) continue;
                    totalBytes += fi.Length;
                    fileCount++;
                }
            }
            catch { }
        }

        private static void AddChromiumExtIndexedDbStats(string profDir, ref long totalBytes, ref int fileCount)
        {
            string idbDir = Path.Combine(profDir, "IndexedDB");
            if (!Directory.Exists(idbDir)) return;
            try
            {
                foreach (var sub in Directory.GetDirectories(idbDir, "chrome-extension_*"))
                    AddDirStatsFiltered(sub, ref totalBytes, ref fileCount);
            }
            catch { }
        }

        public static bool TryDetectBrowserProfileRoot(string expandedDir, string itemName, out BrowserProfileInfo info)
        {
            info = null;
            if (string.IsNullOrEmpty(expandedDir) || !Directory.Exists(expandedDir))
                return false;

            BrowserEngineKind engine = BrowserEngineKind.None;
            if (LooksLikeChromiumRoot(expandedDir))
                engine = BrowserEngineKind.Chromium;
            else if (LooksLikeGeckoRoot(expandedDir))
                engine = BrowserEngineKind.Gecko;

            if (engine == BrowserEngineKind.None)
                return false;

            string lowerDir = expandedDir.ToLowerInvariant();
            string lowerName = (itemName ?? "").ToLowerInvariant();

            BrowserDescriptor matched = null;
            if (lowerDir.Contains(@"\microsoft\edge") || lowerName.Contains("edge"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "microsoft_edge");
            else if (lowerDir.Contains(@"\brave-browser") || lowerName.Contains("brave"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "brave");
            else if (lowerDir.Contains(@"\vivaldi") || lowerName.Contains("vivaldi"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "vivaldi");
            else if (lowerDir.Contains("opera gx") || lowerName.Contains("opera gx"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "opera_gx");
            else if (lowerDir.Contains(@"\opera software") || lowerName.Contains("opera"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "opera");
            else if (lowerDir.Contains(@"\yandexbrowser") || lowerName.Contains("yandex") || lowerName.Contains("яндекс"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "yandex_browser");
            else if (lowerDir.Contains("thebrowsercompany.arc") || lowerDir.Contains(@"\arc\user data") || lowerName == "arc")
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "arc");
            else if (lowerDir.Contains(@"\chromium\") || lowerName.Contains("chromium"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "chromium");
            else if (lowerDir.Contains(@"\google\chrome") || lowerName.Contains("chrome"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "google_chrome");
            else if (lowerDir.Contains(@"\zen") || lowerName.Contains("zen"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "zen");
            else if (lowerDir.Contains(@"\librewolf") || lowerName.Contains("librewolf"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "librewolf");
            else if (lowerDir.Contains(@"\floorp") || lowerName.Contains("floorp"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "floorp");
            else if (lowerDir.Contains(@"\waterfox") || lowerName.Contains("waterfox"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "waterfox");
            else if (lowerDir.Contains(@"\mozilla\firefox") || lowerName.Contains("firefox"))
                matched = KnownBrowsers.FirstOrDefault(b => b.Id == "firefox");

            info = new BrowserProfileInfo
            {
                Id = matched != null ? matched.Id : (engine == BrowserEngineKind.Gecko ? "generic_gecko" : "generic_chromium"),
                DisplayName = matched != null ? matched.DisplayName : (!string.IsNullOrEmpty(itemName) ? itemName : (engine == BrowserEngineKind.Gecko ? "Gecko Browser" : "Chromium Browser")),
                Engine = engine,
                Store = matched != null ? matched.Store : (engine == BrowserEngineKind.Gecko ? ExtensionStoreKind.FirefoxAmo : ExtensionStoreKind.ChromeWebStore),
                ProcessNames = matched != null ? matched.ProcessNames : InferProcessNames(engine, lowerName),
                ProfileRoot = expandedDir,
                IsPortable = lowerDir.IndexOf(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).ToLowerInvariant(), StringComparison.OrdinalIgnoreCase) < 0
                    && lowerDir.IndexOf(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).ToLowerInvariant(), StringComparison.OrdinalIgnoreCase) < 0
            };
            return true;
        }

        private static string[] InferProcessNames(BrowserEngineKind engine, string lowerName)
        {
            if (engine == BrowserEngineKind.Gecko)
                return new[] { "firefox", "zen", "librewolf", "floorp", "waterfox" };
            if (lowerName.Contains("edge")) return new[] { "msedge" };
            return new[] { "chrome", "msedge", "brave", "vivaldi", "opera", "browser", "arc" };
        }

        public static List<string> GetRunningBrowsersForItems(IEnumerable<BackupItem> items)
        {
            var running = new List<string>();
            if (items == null) return running;

            foreach (var item in items)
            {
                if (item == null || item.paths == null) continue;
                foreach (var rawPath in item.paths)
                {
                    string expanded = ExpandPath(rawPath);
                    BrowserProfileInfo info;
                    if (!TryDetectBrowserProfileRoot(expanded, item.name, out info))
                        continue;

                    if (info.ProcessNames != null)
                    {
                        foreach (var procName in info.ProcessNames)
                        {
                            try
                            {
                                var procs = Process.GetProcessesByName(procName);
                                if (procs != null && procs.Length > 0)
                                {
                                    if (!running.Contains(info.DisplayName, StringComparer.OrdinalIgnoreCase))
                                        running.Add(info.DisplayName);
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            return running;
        }

        public static string BuildBrowserRestoreNote(BackupItem item, bool isEn)
        {
            if (item == null || item.paths == null) return "";
            BrowserProfileInfo info = null;
            foreach (var rawPath in item.paths)
            {
                if (TryDetectBrowserProfileRoot(ExpandPath(rawPath), item.name, out info))
                    break;
            }
            if (info == null) return "";

            var sb = new StringBuilder();
            sb.AppendLine("--------------------------------------------------------------------------------");
            if (info.Engine == BrowserEngineKind.Chromium)
            {
                if (isEn)
                {
                    sb.AppendLine("BROWSER NOTES (" + info.DisplayName + " / Chromium):");
                    sb.AppendLine("  * Important: Close " + info.DisplayName + " completely before restoring files.");
                    sb.AppendLine("  * Bookmarks: Open \"bookmarks.html\" in this folder or import it in any browser.");
                    sb.AppendLine("  * Extensions: Open \"EXTENSIONS.html\" (or \"EXTENSIONS.txt\") for 1-click store install links.");
                    sb.AppendLine("    Manual/unpacked extensions (if any) are saved in the \"UnpackedExtensions\" folder.");
                    sb.AppendLine("  * Passwords & Cookies: \"Login Data\" and \"Cookies\" are NOT transferred because Windows DPAPI /");
                    sb.AppendLine("    App-Bound Encryption prevents decrypting Chromium passwords on a new Windows installation.");
                }
                else
                {
                    sb.AppendLine("ПРИМЕЧАНИЕ ДЛЯ БРАУЗЕРА (" + info.DisplayName + " / Chromium):");
                    sb.AppendLine("  * Важно: полностью закройте " + info.DisplayName + " перед восстановлением файлов.");
                    sb.AppendLine("  * Закладки: в этой папке сохранён универсальный файл «bookmarks.html» для импорта в любой браузер.");
                    sb.AppendLine("  * Расширения: откройте «EXTENSIONS.html» (или «EXTENSIONS.txt») — там список и кнопки установки из магазина.");
                    sb.AppendLine("    Распакованные/ручные расширения (если были) сохранены целиком в папке «UnpackedExtensions».");
                    sb.AppendLine("  * Пароли и куки: файлы «Login Data» и «Cookies» не переносятся, так как на Windows они защищены");
                    sb.AppendLine("    DPAPI / App-Bound Encryption и на новой системе всё равно не расшифруются.");
                }
            }
            else
            {
                if (isEn)
                {
                    sb.AppendLine("BROWSER NOTES (" + info.DisplayName + " / Gecko):");
                    sb.AppendLine("  * Important: Close " + info.DisplayName + " completely before restoring files.");
                    sb.AppendLine("  * Profile settings, bookmarks (places.sqlite + latest bookmarkbackups), .xpi extensions,");
                    sb.AppendLine("    extension settings, logins (logins.json + key4.db) and certificates restore directly.");
                    sb.AppendLine("  * Extensions list with store links is also saved in \"EXTENSIONS.html\" and \"EXTENSIONS.txt\".");
                }
                else
                {
                    sb.AppendLine("ПРИМЕЧАНИЕ ДЛЯ БРАУЗЕРА (" + info.DisplayName + " / Gecko):");
                    sb.AppendLine("  * Важно: полностью закройте " + info.DisplayName + " перед восстановлением файлов.");
                    sb.AppendLine("  * Настройки профиля, закладки (places.sqlite + свежий файл из bookmarkbackups), расширения .xpi,");
                    sb.AppendLine("    настройки расширений, пароли (logins.json + key4.db) и сертификаты восстанавливаются напрямую.");
                    sb.AppendLine("  * Справочный каталог расширений со ссылками также сохранён в «EXTENSIONS.html» и «EXTENSIONS.txt».");
                }
            }
            return sb.ToString();
        }

        // ==========================================
        // SMART BROWSER BACKUP (CHROMIUM & GECKO)
        // ==========================================
        public static long BackupBrowserRoot(
            string sourceRoot,
            string destSubDir,
            string itemTargetDir,
            BrowserProfileInfo info,
            ref int filesCopied,
            AppConfig cfg)
        {
            long totalBytes = 0;
            if (!Directory.Exists(destSubDir))
                Directory.CreateDirectory(destSubDir);

            var catalogExtensions = new List<BrowserExtensionEntry>();

            if (info.Engine == BrowserEngineKind.Chromium)
            {
                // 1. Root Local State
                CopySingleBrowserFile(Path.Combine(sourceRoot, "Local State"), Path.Combine(destSubDir, "Local State"), ref totalBytes, ref filesCopied);

                var profileDirs = GetChromiumProfileDirs(sourceRoot);
                var bookmarkSources = new List<Tuple<string, string>>();
                string unpackedRoot = Path.Combine(itemTargetDir, "UnpackedExtensions");

                foreach (var profDir in profileDirs)
                {
                    string relProf = MakeRelativePath(sourceRoot, profDir);
                    string dstProf = string.IsNullOrEmpty(relProf) ? destSubDir : Path.Combine(destSubDir, relProf);
                    string profLabel = string.IsNullOrEmpty(relProf) ? "Default" : relProf;

                    if (!Directory.Exists(dstProf))
                        Directory.CreateDirectory(dstProf);

                    // Core settings & bookmarks (explicitly NO Login Data, NO Cookies)
                    foreach (var fileName in new[] { "Preferences", "Web Data", "Shortcuts", "Bookmarks", "Bookmarks.bak" })
                    {
                        CopySingleBrowserFile(Path.Combine(profDir, fileName), Path.Combine(dstProf, fileName), ref totalBytes, ref filesCopied);
                    }

                    // Extension settings & chrome-extension_* IndexedDB
                    CopyBrowserDirFiltered(Path.Combine(profDir, "Local Extension Settings"), Path.Combine(dstProf, "Local Extension Settings"), ref totalBytes, ref filesCopied, cfg);
                    CopyBrowserDirFiltered(Path.Combine(profDir, "Sync Extension Settings"), Path.Combine(dstProf, "Sync Extension Settings"), ref totalBytes, ref filesCopied, cfg);

                    string idbSrc = Path.Combine(profDir, "IndexedDB");
                    if (Directory.Exists(idbSrc))
                    {
                        try
                        {
                            foreach (var extIdb in Directory.GetDirectories(idbSrc, "chrome-extension_*"))
                            {
                                string dstIdb = Path.Combine(dstProf, "IndexedDB", Path.GetFileName(extIdb));
                                CopyBrowserDirFiltered(extIdb, dstIdb, ref totalBytes, ref filesCopied, cfg);
                            }
                        }
                        catch { }
                    }

                    string bmFile = Path.Combine(profDir, "Bookmarks");
                    if (File.Exists(bmFile))
                        bookmarkSources.Add(Tuple.Create(profLabel, bmFile));

                    CollectChromiumExtensionsAndUnpacked(profDir, profLabel, info.Store, unpackedRoot, catalogExtensions, ref totalBytes, ref filesCopied, cfg);
                }

                // Generate universal bookmarks.html
                if (bookmarkSources.Count > 0)
                {
                    string bmHtmlPath = Path.Combine(itemTargetDir, "bookmarks.html");
                    ExportChromiumBookmarksHtml(bookmarkSources, bmHtmlPath);
                    if (File.Exists(bmHtmlPath)) filesCopied++;
                }

                // Generate EXTENSIONS.html & EXTENSIONS.txt
                ExportBrowserExtensionsCatalog(info, catalogExtensions, itemTargetDir, ref filesCopied);
            }
            else if (info.Engine == BrowserEngineKind.Gecko)
            {
                CopySingleBrowserFile(Path.Combine(sourceRoot, "profiles.ini"), Path.Combine(destSubDir, "profiles.ini"), ref totalBytes, ref filesCopied);
                CopySingleBrowserFile(Path.Combine(sourceRoot, "installs.ini"), Path.Combine(destSubDir, "installs.ini"), ref totalBytes, ref filesCopied);

                var profileDirs = GetGeckoProfileDirs(sourceRoot);
                foreach (var profDir in profileDirs)
                {
                    string relProf = MakeRelativePath(sourceRoot, profDir);
                    string dstProf = string.IsNullOrEmpty(relProf) ? destSubDir : Path.Combine(destSubDir, relProf);
                    string profLabel = string.IsNullOrEmpty(relProf) ? Path.GetFileName(profDir) : Path.GetFileName(profDir);

                    if (!Directory.Exists(dstProf))
                        Directory.CreateDirectory(dstProf);

                    string[] directFiles = new[]
                    {
                        "prefs.js", "user.js", "xulstore.json", "handlers.json", "search.json.mozlz4", "containers.json",
                        "places.sqlite", "places.sqlite-wal", "places.sqlite-shm",
                        "favicons.sqlite", "favicons.sqlite-wal", "favicons.sqlite-shm",
                        "extensions.json", "extension-settings.json",
                        "logins.json", "key4.db", "cert9.db"
                    };
                    foreach (var fn in directFiles)
                        CopySingleBrowserFile(Path.Combine(profDir, fn), Path.Combine(dstProf, fn), ref totalBytes, ref filesCopied);

                    // Newest bookmark backup only
                    string bmBackupsSrc = Path.Combine(profDir, "bookmarkbackups");
                    if (Directory.Exists(bmBackupsSrc))
                    {
                        try
                        {
                            var latest = new DirectoryInfo(bmBackupsSrc).GetFiles()
                                .OrderByDescending(f => f.LastWriteTimeUtc)
                                .FirstOrDefault();
                            if (latest != null)
                            {
                                string dstBmDir = Path.Combine(dstProf, "bookmarkbackups");
                                if (!Directory.Exists(dstBmDir)) Directory.CreateDirectory(dstBmDir);
                                CopySingleBrowserFile(latest.FullName, Path.Combine(dstBmDir, latest.Name), ref totalBytes, ref filesCopied);
                            }
                        }
                        catch { }
                    }

                    // Custom userChrome/userContent CSS, .xpi extensions, extension data
                    CopyBrowserDirFiltered(Path.Combine(profDir, "chrome"), Path.Combine(dstProf, "chrome"), ref totalBytes, ref filesCopied, cfg);
                    CopyBrowserDirFiltered(Path.Combine(profDir, "extensions"), Path.Combine(dstProf, "extensions"), ref totalBytes, ref filesCopied, cfg);
                    CopyBrowserDirFiltered(Path.Combine(profDir, "browser-extension-data"), Path.Combine(dstProf, "browser-extension-data"), ref totalBytes, ref filesCopied, cfg);

                    string mozStorageDefault = Path.Combine(profDir, "storage", "default");
                    if (Directory.Exists(mozStorageDefault))
                    {
                        try
                        {
                            foreach (var extStorage in Directory.GetDirectories(mozStorageDefault, "moz-extension+++*"))
                            {
                                string dstSt = Path.Combine(dstProf, "storage", "default", Path.GetFileName(extStorage));
                                CopyBrowserDirFiltered(extStorage, dstSt, ref totalBytes, ref filesCopied, cfg);
                            }
                        }
                        catch { }
                    }

                    CollectGeckoExtensions(profDir, profLabel, catalogExtensions);
                }

                ExportBrowserExtensionsCatalog(info, catalogExtensions, itemTargetDir, ref filesCopied);
            }

            return totalBytes;
        }

        private static List<string> GetChromiumProfileDirs(string sourceRoot)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(sourceRoot) || !Directory.Exists(sourceRoot))
                return result;

            // Opera / Opera GX stores profile files directly at root
            if (File.Exists(Path.Combine(sourceRoot, "Preferences")) || File.Exists(Path.Combine(sourceRoot, "Bookmarks")))
                result.Add(sourceRoot);

            try
            {
                foreach (var sub in Directory.GetDirectories(sourceRoot))
                {
                    string name = Path.GetFileName(sub);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals("System Profile", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (name.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase) ||
                        File.Exists(Path.Combine(sub, "Preferences")) ||
                        File.Exists(Path.Combine(sub, "Bookmarks")))
                    {
                        if (!result.Contains(sub, StringComparer.OrdinalIgnoreCase))
                            result.Add(sub);
                    }
                }
            }
            catch { }

            return result;
        }

        private static List<string> GetGeckoProfileDirs(string sourceRoot)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(sourceRoot) || !Directory.Exists(sourceRoot))
                return result;

            // Portable single-profile layout
            if (File.Exists(Path.Combine(sourceRoot, "prefs.js")) &&
                (File.Exists(Path.Combine(sourceRoot, "places.sqlite")) || File.Exists(Path.Combine(sourceRoot, "extensions.json"))))
            {
                result.Add(sourceRoot);
            }

            string iniPath = Path.Combine(sourceRoot, "profiles.ini");
            if (File.Exists(iniPath))
            {
                try
                {
                    bool isRelative = true;
                    string pendingPath = null;

                    Action flushProfile = () =>
                    {
                        if (string.IsNullOrEmpty(pendingPath)) return;
                        string candidate = isRelative
                            ? Path.Combine(sourceRoot, pendingPath.Replace('/', '\\'))
                            : pendingPath.Replace('/', '\\');
                        if (Directory.Exists(candidate) && !result.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                            result.Add(candidate);
                        pendingPath = null;
                        isRelative = true;
                    };

                    foreach (var raw in File.ReadAllLines(iniPath, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.StartsWith("[") && line.EndsWith("]"))
                        {
                            flushProfile();
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim();
                        if (k.Equals("IsRelative", StringComparison.OrdinalIgnoreCase))
                            isRelative = (v == "1");
                        else if (k.Equals("Path", StringComparison.OrdinalIgnoreCase))
                            pendingPath = v;
                    }
                    flushProfile();
                }
                catch { }
            }

            string profilesSub = Path.Combine(sourceRoot, "Profiles");
            if (Directory.Exists(profilesSub))
            {
                try
                {
                    foreach (var sub in Directory.GetDirectories(profilesSub))
                    {
                        if ((File.Exists(Path.Combine(sub, "prefs.js")) || File.Exists(Path.Combine(sub, "places.sqlite")))
                            && !result.Contains(sub, StringComparer.OrdinalIgnoreCase))
                        {
                            result.Add(sub);
                        }
                    }
                }
                catch { }
            }

            return result;
        }

        private static string MakeRelativePath(string rootDir, string childPath)
        {
            string normRoot = rootDir.TrimEnd('\\', '/');
            string normChild = childPath.TrimEnd('\\', '/');
            if (normChild.Equals(normRoot, StringComparison.OrdinalIgnoreCase))
                return "";
            if (normChild.StartsWith(normRoot + "\\", StringComparison.OrdinalIgnoreCase))
                return normChild.Substring(normRoot.Length + 1);
            return Path.GetFileName(normChild);
        }

        private static bool ShouldExcludeBrowserPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return true;
            string lower = fullPath.Replace('/', '\\').ToLowerInvariant();
            string name = Path.GetFileName(lower);

            // Never back up Chromium DPAPI Login Data / Cookies or Windows Credential caches
            if (name == "login data" || name == "login data-journal" ||
                name == "login data for account" || name == "login data for account-journal" ||
                name == "cookies" || name == "cookies-journal" ||
                name == "ya passman data" || name == "ya passman data-journal" ||
                name == "thumbs.db" || name == "desktop.ini" ||
                name.EndsWith(".tmp") || name.EndsWith(".log") || name.EndsWith(".dmp"))
                return true;

            string[] badSegments = new[]
            {
                @"\cache\", @"\cache2\", @"\code cache\", @"\gpucache\", @"\dawncache\",
                @"\dawngraphitecache\", @"\dawnwebgpucache\", @"\shadercache\", @"\shader-cache\",
                @"\grshadercache\", @"\media cache\", @"\crashpad\", @"\crashes\", @"\minidumps\",
                @"\thumbnails\", @"\startupcache\", @"\safe browsing\", @"\safebrowsing\",
                @"\service worker\cachestorage\", @"\service worker\scriptcache\",
                @"\optimization_guide", @"\optimizationguide"
            };
            foreach (var seg in badSegments)
            {
                if (lower.Contains(seg) || lower.EndsWith(seg.TrimEnd('\\')))
                    return true;
            }
            return false;
        }

        private static void CopySingleBrowserFile(string srcPath, string dstPath, ref long totalBytes, ref int filesCopied)
        {
            try
            {
                if (!File.Exists(srcPath) || ShouldExcludeBrowserPath(srcPath)) return;
                var fi = new FileInfo(srcPath);
                bool needCopy = true;
                if (File.Exists(dstPath))
                {
                    var dfi = new FileInfo(dstPath);
                    if (dfi.Length == fi.Length && dfi.LastWriteTimeUtc >= fi.LastWriteTimeUtc)
                        needCopy = false;
                }
                if (needCopy && BackupEngine.CopyFileWithRetry(srcPath, dstPath))
                    filesCopied++;
                totalBytes += fi.Length;
            }
            catch { }
        }

        private static void CopyBrowserDirFiltered(string srcDir, string dstDir, ref long totalBytes, ref int filesCopied, AppConfig cfg)
        {
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir) || ShouldExcludeBrowserPath(srcDir))
                return;

            try
            {
                if (!Directory.Exists(dstDir))
                    Directory.CreateDirectory(dstDir);

                var di = new DirectoryInfo(srcDir);
                foreach (var fi in di.GetFiles())
                {
                    if (ShouldExcludeBrowserPath(fi.FullName)) continue;
                    CopySingleBrowserFile(fi.FullName, Path.Combine(dstDir, fi.Name), ref totalBytes, ref filesCopied);
                }
                foreach (var sub in di.GetDirectories())
                {
                    if (ShouldExcludeBrowserPath(sub.FullName + "\\")) continue;
                    CopyBrowserDirFiltered(sub.FullName, Path.Combine(dstDir, sub.Name), ref totalBytes, ref filesCopied, cfg);
                }
            }
            catch { }
        }

        // ==========================================
        // UNIVERSAL NETSCAPE BOOKMARKS.HTML EXPORT
        // ==========================================
        private static void ExportChromiumBookmarksHtml(List<Tuple<string, string>> bookmarkSources, string outputHtmlPath)
        {
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
                var sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE NETSCAPE-Bookmark-file-1>");
                sb.AppendLine("<!-- This is an automatically generated file by ClearCore.");
                sb.AppendLine("     It will be read and overwritten. DO NOT EDIT! -->");
                sb.AppendLine("<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">");
                sb.AppendLine("<TITLE>Bookmarks</TITLE>");
                sb.AppendLine("<H1>Bookmarks</H1>");
                sb.AppendLine("<DL><p>");

                bool multipleProfiles = bookmarkSources.Count > 1;
                foreach (var src in bookmarkSources)
                {
                    if (!File.Exists(src.Item2)) continue;
                    string jsonText = ReadFileSharedText(src.Item2);
                    if (string.IsNullOrWhiteSpace(jsonText)) continue;

                    var rootObj = js.DeserializeObject(jsonText) as Dictionary<string, object>;
                    if (rootObj == null || !rootObj.ContainsKey("roots")) continue;
                    var rootsDict = rootObj["roots"] as Dictionary<string, object>;
                    if (rootsDict == null) continue;

                    if (multipleProfiles)
                    {
                        sb.AppendLine("    <DT><H3>" + HtmlEncode(src.Item1) + "</H3>");
                        sb.AppendLine("    <DL><p>");
                    }

                    string baseIndent = multipleProfiles ? "        " : "    ";
                    foreach (var kv in rootsDict)
                    {
                        var folderNode = kv.Value as Dictionary<string, object>;
                        if (folderNode == null) continue;
                        var children = GetDictValue(folderNode, "children") as object[];
                        if (children == null || children.Length == 0) continue;

                        if (kv.Key == "bookmark_bar")
                        {
                            string barName = GetDictString(folderNode, "name");
                            if (string.IsNullOrEmpty(barName)) barName = "Bookmarks bar";
                            long addTs = WebKitTimeToUnix(GetDictString(folderNode, "date_added"));
                            long modTs = WebKitTimeToUnix(GetDictString(folderNode, "date_modified"));
                            sb.AppendLine(string.Format("{0}<DT><H3 ADD_DATE=\"{1}\" LAST_MODIFIED=\"{2}\" PERSONAL_TOOLBAR_FOLDER=\"true\">{3}</H3>",
                                baseIndent, addTs, modTs, HtmlEncode(barName)));
                            sb.AppendLine(baseIndent + "<DL><p>");
                            WriteBookmarkChildren(children, sb, baseIndent + "    ");
                            sb.AppendLine(baseIndent + "</DL><p>");
                        }
                        else if (kv.Key == "other")
                        {
                            // Standard Netscape import treats root items outside Toolbar as "Other bookmarks"
                            WriteBookmarkChildren(children, sb, baseIndent);
                        }
                        else
                        {
                            WriteBookmarkNode(folderNode, sb, baseIndent);
                        }
                    }

                    if (multipleProfiles)
                        sb.AppendLine("    </DL><p>");
                }

                sb.AppendLine("</DL><p>");
                File.WriteAllText(outputHtmlPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка экспорта bookmarks.html: " + ex.Message);
            }
        }

        private static void WriteBookmarkChildren(object[] children, StringBuilder sb, string indent)
        {
            if (children == null) return;
            foreach (var obj in children)
            {
                var node = obj as Dictionary<string, object>;
                if (node != null) WriteBookmarkNode(node, sb, indent);
            }
        }

        private static void WriteBookmarkNode(Dictionary<string, object> node, StringBuilder sb, string indent)
        {
            string type = GetDictString(node, "type");
            string name = GetDictString(node, "name");
            long addTs = WebKitTimeToUnix(GetDictString(node, "date_added"));

            if (string.Equals(type, "folder", StringComparison.OrdinalIgnoreCase))
            {
                long modTs = WebKitTimeToUnix(GetDictString(node, "date_modified"));
                sb.AppendLine(string.Format("{0}<DT><H3 ADD_DATE=\"{1}\" LAST_MODIFIED=\"{2}\">{3}</H3>",
                    indent, addTs, modTs, HtmlEncode(name)));
                sb.AppendLine(indent + "<DL><p>");
                var children = GetDictValue(node, "children") as object[];
                WriteBookmarkChildren(children, sb, indent + "    ");
                sb.AppendLine(indent + "</DL><p>");
            }
            else if (string.Equals(type, "url", StringComparison.OrdinalIgnoreCase))
            {
                string url = GetDictString(node, "url");
                sb.AppendLine(string.Format("{0}<DT><A HREF=\"{1}\" ADD_DATE=\"{2}\">{3}</A>",
                    indent, HtmlEncode(url), addTs, HtmlEncode(name)));
            }
        }

        private static long WebKitTimeToUnix(string microStr)
        {
            long micro;
            if (long.TryParse(microStr, out micro) && micro > 11644473600000000L)
                return (micro - 11644473600000000L) / 1000000L;
            return 0;
        }

        // ==========================================
        // EXTENSION CATALOG COLLECTION & EXPORT
        // ==========================================
        private static void CollectChromiumExtensionsAndUnpacked(
            string profDir,
            string profLabel,
            ExtensionStoreKind store,
            string unpackedRoot,
            List<BrowserExtensionEntry> entries,
            ref long totalBytes,
            ref int filesCopied,
            AppConfig cfg)
        {
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var js = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };

            // 1. Parse Preferences -> extensions.settings (finds unpacked extensions & store metadata)
            string prefsPath = Path.Combine(profDir, "Preferences");
            if (File.Exists(prefsPath))
            {
                try
                {
                    string jsonText = ReadFileSharedText(prefsPath);
                    var prefs = js.DeserializeObject(jsonText) as Dictionary<string, object>;
                    var extObj = GetDictValue(prefs, "extensions") as Dictionary<string, object>;
                    var settings = GetDictValue(extObj, "settings") as Dictionary<string, object>;
                    if (settings != null)
                    {
                        foreach (var kv in settings)
                        {
                            string extId = kv.Key;
                            var itemDict = kv.Value as Dictionary<string, object>;
                            if (itemDict == null) continue;

                            int location = GetDictInt(itemDict, "location", 1);
                            bool byDefault = GetDictBool(itemDict, "was_installed_by_default");
                            // Skip internal browser components (location 5 or 10) unless unpacked (location 4)
                            if ((location == 5 || location == 10 || byDefault) && location != 4)
                                continue;

                            var manifest = GetDictValue(itemDict, "manifest") as Dictionary<string, object>;
                            if (manifest == null) continue;

                            string extPath = GetDictString(itemDict, "path");
                            string rawName = GetDictString(manifest, "name");
                            string rawDesc = GetDictString(manifest, "description");
                            string version = GetDictString(manifest, "version");
                            string defLocale = GetDictString(manifest, "default_locale");

                            string resolvedDir = "";
                            if (!string.IsNullOrEmpty(extPath))
                            {
                                if (Path.IsPathRooted(extPath)) resolvedDir = extPath;
                                else resolvedDir = Path.Combine(profDir, "Extensions", extPath);
                            }

                            string name = ResolveChromiumMsg(rawName, resolvedDir, defLocale);
                            string desc = ResolveChromiumMsg(rawDesc, resolvedDir, defLocale);
                            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("__MSG_")) name = extId;

                            bool isUnpacked = (location == 4) && !string.IsNullOrEmpty(extPath) && Path.IsPathRooted(extPath) && Directory.Exists(extPath);
                            string localFolderRel = "";
                            if (isUnpacked)
                            {
                                string folderName = BackupEngine.SanitizeFileName(name + "_" + extId);
                                string dstUnpacked = Path.Combine(unpackedRoot, folderName);
                                CopyBrowserDirFiltered(extPath, dstUnpacked, ref totalBytes, ref filesCopied, cfg);
                                localFolderRel = @"UnpackedExtensions\" + folderName;
                            }

                            seenIds.Add(extId);
                            entries.Add(new BrowserExtensionEntry
                            {
                                Id = extId,
                                Name = name,
                                Version = version,
                                Description = desc,
                                ProfileLabel = profLabel,
                                StoreUrl = BuildChromiumStoreUrl(extId, store),
                                LocalBackupFolder = localFolderRel,
                                IsUnpacked = isUnpacked
                            });
                        }
                    }
                }
                catch { }
            }

            // 2. Fallback/supplement scan of Extensions\<id>\<version>\manifest.json
            string extsDir = Path.Combine(profDir, "Extensions");
            if (Directory.Exists(extsDir))
            {
                try
                {
                    foreach (var extDir in Directory.GetDirectories(extsDir))
                    {
                        string extId = Path.GetFileName(extDir);
                        if (string.IsNullOrEmpty(extId) || extId.Equals("Temp", StringComparison.OrdinalIgnoreCase)) continue;
                        if (seenIds.Contains(extId)) continue;

                        string latestVerDir = Directory.GetDirectories(extDir)
                            .OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                            .FirstOrDefault();
                        if (string.IsNullOrEmpty(latestVerDir)) continue;

                        string mfPath = Path.Combine(latestVerDir, "manifest.json");
                        if (!File.Exists(mfPath)) continue;

                        try
                        {
                            var mf = js.DeserializeObject(ReadFileSharedText(mfPath)) as Dictionary<string, object>;
                            if (mf == null) continue;
                            string defLocale = GetDictString(mf, "default_locale");
                            string name = ResolveChromiumMsg(GetDictString(mf, "name"), latestVerDir, defLocale);
                            string desc = ResolveChromiumMsg(GetDictString(mf, "description"), latestVerDir, defLocale);
                            string version = GetDictString(mf, "version");
                            if (string.IsNullOrWhiteSpace(name)) name = extId;

                            seenIds.Add(extId);
                            entries.Add(new BrowserExtensionEntry
                            {
                                Id = extId,
                                Name = name,
                                Version = version,
                                Description = desc,
                                ProfileLabel = profLabel,
                                StoreUrl = BuildChromiumStoreUrl(extId, store),
                                IsUnpacked = false
                            });
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }

        private static string ResolveChromiumMsg(string raw, string extVersionDir, string defaultLocale)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string trimmed = raw.Trim();
            if (!trimmed.StartsWith("__MSG_") || !trimmed.EndsWith("__") || string.IsNullOrEmpty(extVersionDir) || !Directory.Exists(extVersionDir))
                return trimmed;

            string key = trimmed.Substring(6, trimmed.Length - 8);
            string localesDir = Path.Combine(extVersionDir, "_locales");
            if (!Directory.Exists(localesDir)) return trimmed;

            var tryLocales = new List<string>();
            if (I18n.CurrentLanguage == "ru") tryLocales.Add("ru");
            if (!string.IsNullOrEmpty(defaultLocale)) tryLocales.Add(defaultLocale);
            tryLocales.Add("en");
            tryLocales.Add("en_US");
            tryLocales.Add("en_GB");

            try
            {
                foreach (var sub in Directory.GetDirectories(localesDir))
                    tryLocales.Add(Path.GetFileName(sub));
            }
            catch { }

            var js = new JavaScriptSerializer();
            foreach (var loc in tryLocales.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string msgFile = Path.Combine(localesDir, loc, "messages.json");
                if (!File.Exists(msgFile)) continue;
                try
                {
                    var dict = js.DeserializeObject(ReadFileSharedText(msgFile)) as Dictionary<string, object>;
                    if (dict == null) continue;
                    foreach (var kv in dict)
                    {
                        if (kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                        {
                            var entry = kv.Value as Dictionary<string, object>;
                            string msg = GetDictString(entry, "message");
                            if (!string.IsNullOrEmpty(msg)) return msg;
                        }
                    }
                }
                catch { }
            }
            return trimmed;
        }

        private static void CollectGeckoExtensions(string profDir, string profLabel, List<BrowserExtensionEntry> entries)
        {
            string extJson = Path.Combine(profDir, "extensions.json");
            if (!File.Exists(extJson)) return;
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
                var root = js.DeserializeObject(ReadFileSharedText(extJson)) as Dictionary<string, object>;
                var addons = GetDictValue(root, "addons") as object[];
                if (addons == null) return;

                foreach (var obj in addons)
                {
                    var addon = obj as Dictionary<string, object>;
                    if (addon == null) continue;
                    string type = GetDictString(addon, "type");
                    string loc = GetDictString(addon, "location");
                    if (!string.Equals(type, "extension", StringComparison.OrdinalIgnoreCase)) continue;
                    if (loc == "app-builtin" || loc == "app-system-defaults" || loc == "app-system-addons") continue;

                    string id = GetDictString(addon, "id");
                    string version = GetDictString(addon, "version");
                    var defLoc = GetDictValue(addon, "defaultLocale") as Dictionary<string, object>;
                    string name = GetDictString(defLoc, "name");
                    string desc = GetDictString(defLoc, "description");
                    if (string.IsNullOrWhiteSpace(name)) name = id;

                    string amoUrl = GetDictString(addon, "amoListingURL");
                    if (string.IsNullOrEmpty(amoUrl))
                    {
                        string srcUri = GetDictString(addon, "sourceURI");
                        if (!string.IsNullOrEmpty(srcUri) && srcUri.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            amoUrl = srcUri;
                    }
                    if (string.IsNullOrEmpty(amoUrl))
                        amoUrl = "https://addons.mozilla.org/firefox/search/?q=" + Uri.EscapeDataString(name);

                    entries.Add(new BrowserExtensionEntry
                    {
                        Id = id,
                        Name = name,
                        Version = version,
                        Description = desc,
                        ProfileLabel = profLabel,
                        StoreUrl = amoUrl,
                        DirectXpiBackedUp = true
                    });
                }
            }
            catch { }
        }

        private static string BuildChromiumStoreUrl(string extId, ExtensionStoreKind store)
        {
            if (store == ExtensionStoreKind.EdgeAddons)
                return "https://microsoftedge.microsoft.com/addons/detail/" + extId;
            return "https://chromewebstore.google.com/detail/" + extId;
        }

        private static void ExportBrowserExtensionsCatalog(
            BrowserProfileInfo info,
            List<BrowserExtensionEntry> entries,
            string targetDir,
            ref int filesCopied)
        {
            try
            {
                bool isEn = I18n.CurrentLanguage == "en";
                var ordered = entries
                    .OrderBy(e => e.ProfileLabel, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                // 1. TXT catalog
                var txt = new StringBuilder();
                txt.AppendLine("================================================================================");
                txt.AppendLine(string.Format("  {0} — {1} ({2})", info.DisplayName, isEn ? "EXTENSIONS CATALOG" : "КАТАЛОГ РАСШИРЕНИЙ", ordered.Count));
                txt.AppendLine("================================================================================");
                txt.AppendLine();
                foreach (var ext in ordered)
                {
                    txt.AppendLine(string.Format("[{0}] {1} (v{2})", ext.ProfileLabel, ext.Name, string.IsNullOrEmpty(ext.Version) ? "?" : ext.Version));
                    txt.AppendLine("  ID: " + ext.Id);
                    if (ext.IsUnpacked)
                        txt.AppendLine((isEn ? "  Local backup: " : "  Локальная копия: ") + ext.LocalBackupFolder);
                    else
                        txt.AppendLine((isEn ? "  Install link: " : "  Ссылка: ") + ext.StoreUrl);
                    if (ext.DirectXpiBackedUp)
                        txt.AppendLine(isEn ? "  Note: .xpi file is also backed up inside profile\\extensions\\" : "  Примечание: сам .xpi-файл также сохранён в profile\\extensions\\");
                    if (!string.IsNullOrWhiteSpace(ext.Description))
                        txt.AppendLine("  " + ext.Description);
                    txt.AppendLine();
                }
                string txtPath = Path.Combine(targetDir, "EXTENSIONS.txt");
                File.WriteAllText(txtPath, txt.ToString(), new UTF8Encoding(false));
                filesCopied++;

                // 2. Modern dark offline HTML catalog
                var html = new StringBuilder();
                html.AppendLine("<!DOCTYPE html>");
                html.AppendLine("<html lang=\"" + (isEn ? "en" : "ru") + "\">");
                html.AppendLine("<head><meta charset=\"UTF-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
                html.AppendLine("<title>" + HtmlEncode(info.DisplayName) + " — ClearCore Extensions</title>");
                html.AppendLine("<style>");
                html.AppendLine("body{margin:0;padding:32px 20px;background:#0f1117;color:#f1f5f9;font-family:'Segoe UI',system-ui,sans-serif;}");
                html.AppendLine(".wrap{max-width:920px;margin:0 auto;}");
                html.AppendLine(".hdr{background:#181c26;border:1px solid #2b3245;border-radius:16px;padding:24px 28px;margin-bottom:20px;}");
                html.AppendLine(".hdr h1{margin:0 0 6px;font-size:22px;color:#fff;}");
                html.AppendLine(".hdr p{margin:0;color:#94a3b8;font-size:14px;}");
                html.AppendLine(".card{background:#161922;border:1px solid #272d3f;border-radius:14px;padding:18px 22px;margin-bottom:12px;display:flex;justify-content:space-between;align-items:center;gap:16px;}");
                html.AppendLine(".card:hover{border-color:#818cf8;}");
                html.AppendLine(".meta{flex:1;min-width:0;}");
                html.AppendLine(".title{font-size:16px;font-weight:700;margin-bottom:4px;display:flex;align-items:center;flex-wrap:wrap;gap:8px;}");
                html.AppendLine(".badge{font-size:11px;font-weight:600;padding:2px 8px;border-radius:999px;background:rgba(129,140,248,.16);color:#a5b4fc;border:1px solid rgba(129,140,248,.35);}");
                html.AppendLine(".badge-local{background:rgba(52,211,153,.15);color:#6ee7b7;border-color:rgba(52,211,153,.35);}");
                html.AppendLine(".sub{font-size:12px;color:#64748b;font-family:Consolas,monospace;margin-bottom:6px;}");
                html.AppendLine(".desc{font-size:13.5px;color:#cbd5e1;line-height:1.4;}");
                html.AppendLine(".btn{display:inline-block;padding:9px 18px;border-radius:10px;background:#818cf8;color:#0f172a;text-decoration:none;font-weight:700;font-size:13px;white-space:nowrap;}");
                html.AppendLine(".btn:hover{background:#a5b4fc;}");
                html.AppendLine(".btn-local{background:#232838;color:#e2e8f0;border:1px solid #394158;cursor:default;}");
                html.AppendLine("</style></head><body><div class=\"wrap\">");
                html.AppendLine("<div class=\"hdr\">");
                html.AppendLine("<h1>" + HtmlEncode(info.DisplayName) + " — " + (isEn ? "Installed Extensions" : "Установленные расширения") + " (" + ordered.Count + ")</h1>");
                html.AppendLine("<p>" + (isEn
                    ? "Generated by ClearCore. Click Install to open any extension in the browser store; unpacked extensions are saved inside UnpackedExtensions."
                    : "Сформировано программой ClearCore. Нажмите «Установить» для перехода на страницу в магазине; ручные расширения сохранены целиком в папке UnpackedExtensions.") + "</p>");
                html.AppendLine("</div>");

                if (ordered.Count == 0)
                {
                    html.AppendLine("<div class=\"card\"><div class=\"desc\">" + (isEn ? "No user extensions found in this profile." : "Пользовательские расширения в этом профиле не найдены.") + "</div></div>");
                }
                else
                {
                    foreach (var ext in ordered)
                    {
                        html.AppendLine("<div class=\"card\"><div class=\"meta\">");
                        html.Append("<div class=\"title\"><span>" + HtmlEncode(ext.Name) + "</span>");
                        if (!string.IsNullOrEmpty(ext.Version))
                            html.Append("<span class=\"badge\">v" + HtmlEncode(ext.Version) + "</span>");
                        if (!string.IsNullOrEmpty(ext.ProfileLabel))
                            html.Append("<span class=\"badge\">" + HtmlEncode(ext.ProfileLabel) + "</span>");
                        if (ext.IsUnpacked)
                            html.Append("<span class=\"badge badge-local\">" + (isEn ? "Local / Unpacked" : "Локальное (скопировано)") + "</span>");
                        else if (ext.DirectXpiBackedUp)
                            html.Append("<span class=\"badge badge-local\">" + (isEn ? ".xpi backed up" : ".xpi в бэкапе") + "</span>");
                        html.AppendLine("</div>");
                        html.AppendLine("<div class=\"sub\">ID: " + HtmlEncode(ext.Id) + "</div>");
                        if (!string.IsNullOrWhiteSpace(ext.Description))
                            html.AppendLine("<div class=\"desc\">" + HtmlEncode(ext.Description) + "</div>");
                        html.AppendLine("</div>");
                        if (ext.IsUnpacked)
                        {
                            html.AppendLine("<span class=\"btn btn-local\">" + HtmlEncode(ext.LocalBackupFolder) + "</span>");
                        }
                        else
                        {
                            html.AppendLine("<a class=\"btn\" href=\"" + HtmlEncode(ext.StoreUrl) + "\" target=\"_blank\" rel=\"noopener noreferrer\">" + (isEn ? "Install" : "Установить") + "</a>");
                        }
                        html.AppendLine("</div>");
                    }
                }

                html.AppendLine("</div></body></html>");
                string htmlPath = Path.Combine(targetDir, "EXTENSIONS.html");
                File.WriteAllText(htmlPath, html.ToString(), new UTF8Encoding(false));
                filesCopied++;
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка генерации каталога расширений: " + ex.Message);
            }
        }

        private static string ReadFileSharedText(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static object GetDictValue(Dictionary<string, object> dict, string key)
        {
            if (dict == null || string.IsNullOrEmpty(key)) return null;
            object val;
            return dict.TryGetValue(key, out val) ? val : null;
        }

        private static string GetDictString(Dictionary<string, object> dict, string key)
        {
            object val = GetDictValue(dict, key);
            return val != null ? val.ToString() : "";
        }

        private static int GetDictInt(Dictionary<string, object> dict, string key, int fallback)
        {
            object val = GetDictValue(dict, key);
            if (val == null) return fallback;
            int res;
            return int.TryParse(val.ToString(), out res) ? res : fallback;
        }

        private static bool GetDictBool(Dictionary<string, object> dict, string key)
        {
            object val = GetDictValue(dict, key);
            if (val is bool) return (bool)val;
            if (val == null) return false;
            bool b;
            return bool.TryParse(val.ToString(), out b) && b;
        }

        private static string HtmlEncode(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;")
                    .Replace("<", "&lt;")
                    .Replace(">", "&gt;")
                    .Replace("\"", "&quot;")
                    .Replace("'", "&#39;");
        }
    }
}
