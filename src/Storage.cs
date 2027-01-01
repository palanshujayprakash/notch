using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace NotchDesk
{
    public class LocalStorage
    {
        private readonly string _rootDir;
        private readonly string _dataFile;
        private readonly string _imagesDir;
        private readonly object _lock = new object();
        private readonly JavaScriptSerializer _json;

        public string RootDir { get { return _rootDir; } }
        public string ImagesDir { get { return _imagesDir; } }
        public string DataFile { get { return _dataFile; } }

        public LocalStorage(string customRootDir)
        {
            if (string.IsNullOrEmpty(customRootDir))
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                _rootDir = Path.Combine(appData, "NotchDesk");
            }
            else
            {
                _rootDir = customRootDir;
            }
            _dataFile = Path.Combine(_rootDir, "data.json");
            _imagesDir = Path.Combine(_rootDir, "clipboard_images");
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 8 * 1024 * 1024;
        }

        public void EnsureDirs()
        {
            if (!Directory.Exists(_rootDir)) Directory.CreateDirectory(_rootDir);
            if (!Directory.Exists(_imagesDir)) Directory.CreateDirectory(_imagesDir);
        }

        public AppDataStore Load()
        {
            lock (_lock)
            {
                try
                {
                    EnsureDirs();
                    if (!File.Exists(_dataFile))
                    {
                        return CreateDefaultStore();
                    }
                    string raw = File.ReadAllText(_dataFile, Encoding.UTF8);
                    AppDataStore store = _json.Deserialize<AppDataStore>(raw);
                    if (store == null) return CreateDefaultStore();
                    Normalize(store);
                    return store;
                }
                catch
                {
                    // Keep app runnable if data.json is corrupt; preserve a backup copy.
                    try
                    {
                        if (File.Exists(_dataFile))
                        {
                            string bak = _dataFile + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".bak";
                            File.Copy(_dataFile, bak, true);
                        }
                    }
                    catch { }
                    return CreateDefaultStore();
                }
            }
        }

        public bool Save(AppDataStore store, out string error)
        {
            error = "";
            lock (_lock)
            {
                try
                {
                    EnsureDirs();
                    Normalize(store);
                    string raw = _json.Serialize(store);
                    string tmp = _dataFile + ".tmp";
                    File.WriteAllText(tmp, raw, Encoding.UTF8);
                    if (File.Exists(_dataFile))
                    {
                        File.Replace(tmp, _dataFile, null);
                    }
                    else
                    {
                        File.Move(tmp, _dataFile);
                    }
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return false;
                }
            }
        }

        public void ClearAllData(AppDataStore store)
        {
            lock (_lock)
            {
                store.Clipboard.Clear();
                store.Notes.Clear();
                store.Links.Clear();
                store.FileShelf.Clear();
                store.Events.Clear();
                store.ScreenTime = new ScreenTimeData();
                try
                {
                    if (Directory.Exists(_imagesDir))
                    {
                        string[] files = Directory.GetFiles(_imagesDir);
                        for (int i = 0; i < files.Length; i++)
                        {
                            try { File.Delete(files[i]); } catch { }
                        }
                    }
                }
                catch { }
            }
        }

        public void ClearScreenTime(AppDataStore store)
        {
            lock (_lock)
            {
                store.ScreenTime = new ScreenTimeData();
            }
        }

        private static AppDataStore CreateDefaultStore()
        {
            AppDataStore store = new AppDataStore();
            NoteItem welcome = new NoteItem();
            welcome.Title = "Welcome to NotchDesk";
            welcome.Body = "Free, local-first notch panel. All optional internet features and LAN transfer are off by default until you enable them.";
            store.Notes.Add(welcome);
            return store;
        }

        private static void Normalize(AppDataStore store)
        {
            if (store.Settings == null) store.Settings = new AppSettings();
            if (store.Settings.EnabledModules == null || store.Settings.EnabledModules.Count == 0)
            {
                store.Settings.EnabledModules = new AppSettings().EnabledModules;
            }
            if (store.Settings.WorldClocks == null) store.Settings.WorldClocks = new AppSettings().WorldClocks;
            if (store.Settings.AppDailyLimitsMinutes == null) store.Settings.AppDailyLimitsMinutes = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (store.Settings.Connectors == null || store.Settings.Connectors.Count == 0)
            {
                store.Settings.Connectors = new AppSettings().Connectors;
            }
            if (store.Settings.ClipboardMaxItems < 10) store.Settings.ClipboardMaxItems = 10;
            if (store.Settings.ClipboardMaxItems > 500) store.Settings.ClipboardMaxItems = 500;
            if (store.Settings.FocusMinutes < 1) store.Settings.FocusMinutes = 25;
            if (store.Settings.ShortBreakMinutes < 1) store.Settings.ShortBreakMinutes = 5;
            if (store.Settings.LongBreakMinutes < 1) store.Settings.LongBreakMinutes = 15;

            if (store.Clipboard == null) store.Clipboard = new System.Collections.Generic.List<ClipboardItem>();
            if (store.Notes == null) store.Notes = new System.Collections.Generic.List<NoteItem>();
            if (store.Links == null) store.Links = new System.Collections.Generic.List<ShortcutLink>();
            if (store.FileShelf == null) store.FileShelf = new System.Collections.Generic.List<ShelfFileItem>();
            if (store.Events == null) store.Events = new System.Collections.Generic.List<CalendarEventItem>();
            if (store.ScreenTime == null) store.ScreenTime = new ScreenTimeData();
            if (store.ScreenTime.AppSeconds == null) store.ScreenTime.AppSeconds = new System.Collections.Generic.Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (store.ScreenTime.WarnedApps == null) store.ScreenTime.WarnedApps = new System.Collections.Generic.List<string>();

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (store.ScreenTime.DateKey != today)
            {
                store.ScreenTime.DateKey = today;
                store.ScreenTime.AppSeconds.Clear();
                store.ScreenTime.WarnedApps.Clear();
            }
        }
    }

    public static class SecretProtector
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NotchDesk.LocalSecret.v1");

        public static string Protect(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return "";
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(plainText);
                byte[] enc = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(enc);
            }
            catch
            {
                return "";
            }
        }

        public static string Unprotect(string protectedBase64)
        {
            if (string.IsNullOrEmpty(protectedBase64)) return "";
            try
            {
                byte[] enc = Convert.FromBase64String(protectedBase64);
                byte[] dec = ProtectedData.Unprotect(enc, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(dec);
            }
            catch
            {
                return "";
            }
        }
    }
}
