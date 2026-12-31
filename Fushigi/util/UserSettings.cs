using Fushigi.gl.Bfres;
using Fushigi.ui;
using Newtonsoft.Json;

namespace Fushigi.util
{
    public static class UserSettings
    {
        public static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Fushigi"
            );
        public static readonly string SettingsFile = Path.Combine(SettingsDir, "UserSettings.json");
        public static readonly int MaxRecents = 10;
        static Settings AppSettings;

        struct Settings
        {
            public string RomFSPath;
            public string RomFSModPath;
            public float BackupFreqMinutes = 10;
            public Dictionary<string, string> ModPaths;
            public List<string> RecentCourses;
            public bool UseGameShaders;
            public bool UseAstcTextureCache;
            public bool HideDeletingLinkedActorsPopup;
            public bool EnableTranslation;
            public bool PrivateDRPC;
            public string Theme;
            public bool romfsReload;
            public bool allowRomfsReload;
            public bool ClickDuplicate;
            public bool dpiOverride = false;
            public float dpiVal = 1.0f;
            public bool UseShaderErrors;

            public Settings()
            {
                BackupFreqMinutes = 10;
                RomFSPath = "";
                ModPaths = [];
                RomFSModPath = "";
                RecentCourses = new List<string>(MaxRecents) { };
                UseGameShaders = false;
                UseAstcTextureCache = false;
                HideDeletingLinkedActorsPopup = false;
                EnableTranslation = true;
                Theme = "Theme";
                romfsReload = false;
                allowRomfsReload = true;
                ClickDuplicate = false;
                dpiOverride = false;
                dpiVal = 1.0f;
                UseShaderErrors = false;
            }
        }

        public static void Load()
        {
            AppSettings = new Settings();
            if (File.Exists(SettingsFile))
            {
                try
                {
                    AppSettings = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(SettingsFile));
                    AppSettings.RecentCourses = AppSettings.RecentCourses ?? new List<string>();
                }
                catch (Exception e)
                {
                    Console.WriteLine($"{e.GetType}: {e.Message}");
                    Console.WriteLine("Creating new User Settings.");
                }
            }
        }

        public static void Save()
        {
            if (!Directory.Exists(SettingsDir))
            {
                Directory.CreateDirectory(SettingsDir);
            }

            File.WriteAllText(SettingsFile, JsonConvert.SerializeObject(AppSettings, Formatting.Indented));
        }

        public static bool UseGameShaders() => AppSettings.UseGameShaders;
        public static bool UseAstcTextureCache() => AppSettings.UseAstcTextureCache;
        public static bool HideDeletingLinkedActorsPopup() => AppSettings.HideDeletingLinkedActorsPopup;

        public static void SetGameShaders(bool value)
        {
            AppSettings.UseGameShaders = value;
            Save(); //save setting
        }

        public static void SetAstcTextureCache(bool value)
        {
            AppSettings.UseAstcTextureCache = value;
            Save(); //save setting
        }

        public static void SetHideDeletingLinkedObjectsPopup(bool value)
        {
            AppSettings.HideDeletingLinkedActorsPopup = value;
            Save(); //save setting
        }

        public static void SetRomFSPath(string path)
        {
            AppSettings.RomFSPath = path;
            Save(); //save setting
        }

        public static void SetModRomFSPath(string path)
        {
            AppSettings.RomFSModPath = path;
            Save(); //save setting
        }

        public static void SetBackupFreqMinutes(float minutes)
        {
            AppSettings.BackupFreqMinutes = minutes;
            Save();
        }

        public static float GetBackupFreqMinutes()
        {
            if (AppSettings.BackupFreqMinutes == 0)
                SetBackupFreqMinutes(10);
            return AppSettings.BackupFreqMinutes;
        }

        public static void SetEnableTranslation(bool value)
        {
            AppSettings.EnableTranslation = value;
            Save();
        }
        public static void SetPrivateDRPC(bool value)
        {
            AppSettings.PrivateDRPC = value;
            Save();
        }

        public static string GetRomFSPath()
        {
            return AppSettings.RomFSPath;
        }

        public static string GetModRomFSPath()
        {
            return AppSettings.RomFSModPath;
        }

        public static bool GetEnableTranslation()
        {
            return AppSettings.EnableTranslation;
        }

        public static bool GetPrivateDRPC()
        {
            return AppSettings.PrivateDRPC;
        }

        public static void AppendModPath(string modname, string path)
        {
            AppSettings.ModPaths.Add(modname, path);
        }

        public static string GetTheme()
        {
            return AppSettings.Theme ?? "Theme";
        }
        
        public static void SetTheme(string theme)
        {
            AppSettings.Theme = theme;
            Save();
        }

        public static void SetRomfsReload(bool status)
        {
            AppSettings.romfsReload = status;
        }
        public static bool GetRomfsReload()
        {
            return AppSettings.romfsReload;
        }

        public static bool GetAllowRomfsReload()
        {
            return AppSettings.allowRomfsReload;
        }
        public static void SetAllowRomfsReload(bool value)
        {
            AppSettings.allowRomfsReload = value;
            Save();
        }
        public static void SetDPIValue(float value)
        {
            AppSettings.dpiVal = value;
            Save();
        }

        public static bool GetClickDuplicate()
        {
            return AppSettings.ClickDuplicate;
        }
        public static void SetClickDuplicate(bool value)
        {
            AppSettings.ClickDuplicate = value;
            Save();
        }
        public static float GetDPIVal()
        {
            return AppSettings.dpiVal;
        }

        public static bool GetDPIOverride()
        {
            return AppSettings.dpiOverride;
        }
        public static void ToggleDPIOverride(bool value)
        {
            AppSettings.dpiOverride = value;
            Save();
        }
        public static bool GetUseShaderErrors()
        {
            return AppSettings.UseShaderErrors;
        }
        public static void SetUseShaderErrors(bool value)
        {
            AppSettings.UseShaderErrors = value;
            Save();
        }

        public static void AppendRecentCourse(string courseName)
        {
            AppSettings.RecentCourses.Remove(courseName);
            AppSettings.RecentCourses.Add(courseName);

            if (AppSettings.RecentCourses.Count > MaxRecents)
                AppSettings.RecentCourses.RemoveAt(0);

            Save();
        }

        public static string? GetLatestCourse()
        {
            //int size = AppSettings.RecentCourses.Count;
            if (AppSettings.RecentCourses.Count == 0)
            {
                return null;
            }

            return AppSettings.RecentCourses.Last();
        }
    }
}
