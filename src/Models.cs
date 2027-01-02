using System;
using System.Collections.Generic;

namespace NotchDesk
{
    public enum ModuleId
    {
        Home,
        Clipboard,
        Notes,
        Links,
        Weather,
        Converter,
        Files,
        Focus,
        Calendar,
        Clock,
        ScreenTime,
        System,
        Banner,
        AiUsage,
        Music,
        Settings
    }

    public class ModuleMeta
    {
        public ModuleId Id;
        public string Label;
        public string ShortIcon;
        public bool CanDisable;

        public ModuleMeta(ModuleId id, string label, string shortIcon, bool canDisable)
        {
            Id = id;
            Label = label;
            ShortIcon = shortIcon;
            CanDisable = canDisable;
        }
    }

    public static class ModuleCatalog
    {
        public static readonly ModuleMeta[] All = new ModuleMeta[]
        {
            new ModuleMeta(ModuleId.Home, "Home", "\u2302", false),
            new ModuleMeta(ModuleId.Clipboard, "Clipboard", "\u25A3", true),
            new ModuleMeta(ModuleId.Notes, "Notes", "\u270E", true),
            new ModuleMeta(ModuleId.Links, "Links", "\u260D", true),
            new ModuleMeta(ModuleId.Weather, "Weather", "\u2601", true),
            new ModuleMeta(ModuleId.Converter, "Convert", "\u21C4", true),
            new ModuleMeta(ModuleId.Files, "Files", "\u25A8", true),
            new ModuleMeta(ModuleId.Focus, "Focus", "\u25F4", true),
            new ModuleMeta(ModuleId.Calendar, "Calendar", "\u25A6", true),
            new ModuleMeta(ModuleId.Clock, "Clock", "\u25D4", true),
            new ModuleMeta(ModuleId.ScreenTime, "Screen Time", "\u25D5", true),
            new ModuleMeta(ModuleId.System, "System", "\u2699", true),
            new ModuleMeta(ModuleId.Banner, "Banner", "\u2691", true),
            new ModuleMeta(ModuleId.AiUsage, "AI Usage", "\u2726", true),
            new ModuleMeta(ModuleId.Music, "Music", "\u266B", true),
            new ModuleMeta(ModuleId.Settings, "Settings", "\u2630", false)
        };

        public static ModuleMeta Find(ModuleId id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return All[0];
        }
    }

    public class AppSettings
    {
        public bool AlwaysOnTop { get; set; }
        public bool LaunchAtStartup { get; set; }
        public string ThemeMode { get; set; } // "System", "Dark", "Light"
        public int MonitorIndex { get; set; }
        public bool Use24HourClock { get; set; }
        public string TempUnit { get; set; } // "C" or "F"
        public bool EdgeLighting { get; set; }
        public bool LiquidGlassEnabled { get; set; }
        public string AccentHex { get; set; }
        public bool CompanionEnabled { get; set; }
        public bool BuddyGreetingEnabled { get; set; }
        public string BuddyUserName { get; set; }
        public bool ShowNotchNotifications { get; set; }
        public bool MirrorNotchToWindowsTray { get; set; }
        public bool ShowWindowsNotificationsInNotch { get; set; }
        public bool LyricsOnlineEnabled { get; set; }
        public bool AutoCollapseOnLeave { get; set; }
        public bool FilterSensitiveClipboard { get; set; }
        public int ClipboardMaxItems { get; set; }
        public string BannerMessage { get; set; }
        public string SearchEngine { get; set; } // "DuckDuckGo", "Google", "Bing", "Brave"

        // Optional network integrations (ALL OFF by default)
        public bool WeatherEnabled { get; set; }
        public string WeatherCity { get; set; }
        public double WeatherLat { get; set; }
        public double WeatherLon { get; set; }
        public bool CurrencyOnlineEnabled { get; set; }
        public bool SmtcMediaEnabled { get; set; }
        public bool AiUsageScanEnabled { get; set; }
        public bool ScreenTimeEnabled { get; set; }
        public bool PlaySoundOnTimer { get; set; }

        // Optional ICS calendar subscription (OFF by default)
        public bool CalendarSubEnabled { get; set; }
        public string CalendarSubUrl { get; set; }

        // Pomodoro defaults (minutes)
        public int FocusMinutes { get; set; }
        public int ShortBreakMinutes { get; set; }
        public int LongBreakMinutes { get; set; }
        public bool FocusAutoTransition { get; set; }

        public List<string> EnabledModules { get; set; }
        public List<WorldClockEntry> WorldClocks { get; set; }
        public Dictionary<string, int> AppDailyLimitsMinutes { get; set; }
        public List<ConnectorConfig> Connectors { get; set; }

        public AppSettings()
        {
            AlwaysOnTop = true;
            LaunchAtStartup = true;
            ThemeMode = "System";
            MonitorIndex = 0;
            Use24HourClock = false;
            TempUnit = "C";
            EdgeLighting = true;
            LiquidGlassEnabled = false;
            AccentHex = "#3A3A44";
            CompanionEnabled = true;
            BuddyGreetingEnabled = true;
            BuddyUserName = "";
            ShowNotchNotifications = true;
            MirrorNotchToWindowsTray = false;
            ShowWindowsNotificationsInNotch = false;
            LyricsOnlineEnabled = false;
            AutoCollapseOnLeave = true;
            FilterSensitiveClipboard = true;
            ClipboardMaxItems = 80;
            BannerMessage = "";
            SearchEngine = "DuckDuckGo";

            WeatherEnabled = false;
            WeatherCity = "";
            WeatherLat = 0;
            WeatherLon = 0;
            CurrencyOnlineEnabled = false;
            SmtcMediaEnabled = true;
            AiUsageScanEnabled = false;
            ScreenTimeEnabled = true;
            PlaySoundOnTimer = true;

            CalendarSubEnabled = false;
            CalendarSubUrl = "";

            FocusMinutes = 25;
            ShortBreakMinutes = 5;
            LongBreakMinutes = 15;
            FocusAutoTransition = false;

            EnabledModules = new List<string>();
            for (int i = 0; i < ModuleCatalog.All.Length; i++)
            {
                EnabledModules.Add(ModuleCatalog.All[i].Id.ToString());
            }

            WorldClocks = new List<WorldClockEntry>();
            WorldClocks.Add(new WorldClockEntry("UTC", "UTC"));
            WorldClocks.Add(new WorldClockEntry("London", "GMT Standard Time"));
            WorldClocks.Add(new WorldClockEntry("Tokyo", "Tokyo Standard Time"));

            AppDailyLimitsMinutes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            Connectors = new List<ConnectorConfig>();
            Connectors.Add(new ConnectorConfig("plausible", "Plausible Analytics"));
            Connectors.Add(new ConnectorConfig("datafast", "DataFast Analytics"));
            Connectors.Add(new ConnectorConfig("stripe", "Stripe Revenue"));
            Connectors.Add(new ConnectorConfig("gumroad", "Gumroad Revenue"));
        }

        public bool IsModuleEnabled(ModuleId id)
        {
            ModuleMeta meta = ModuleCatalog.Find(id);
            if (!meta.CanDisable) return true;
            if (EnabledModules == null) return true;
            return EnabledModules.Contains(id.ToString());
        }

        public void SetModuleEnabled(ModuleId id, bool enabled)
        {
            ModuleMeta meta = ModuleCatalog.Find(id);
            if (!meta.CanDisable) return;
            if (EnabledModules == null) EnabledModules = new List<string>();
            string key = id.ToString();
            if (enabled)
            {
                if (!EnabledModules.Contains(key)) EnabledModules.Add(key);
            }
            else
            {
                EnabledModules.Remove(key);
            }
        }
    }

    public class ClipboardItem
    {
        public string Id { get; set; }
        public string Kind { get; set; } // "text", "link", "image"
        public string Text { get; set; }
        public string ImagePath { get; set; }
        public bool Pinned { get; set; }
        public string CreatedIso { get; set; }

        public ClipboardItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Kind = "text";
            Text = "";
            ImagePath = "";
            CreatedIso = DateTime.UtcNow.ToString("o");
        }
    }

    public class ChecklistEntry
    {
        public string Text { get; set; }
        public bool Done { get; set; }

        public ChecklistEntry() { Text = ""; }
        public ChecklistEntry(string text, bool done) { Text = text; Done = done; }
    }

    public class NoteItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public bool IsChecklist { get; set; }
        public List<ChecklistEntry> Checklist { get; set; }
        public string UpdatedIso { get; set; }

        public NoteItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "Quick Note";
            Body = "";
            Checklist = new List<ChecklistEntry>();
            UpdatedIso = DateTime.UtcNow.ToString("o");
        }
    }

    public class ShortcutLink
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }

        public ShortcutLink()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            Url = "";
        }

        public ShortcutLink(string title, string url)
        {
            Id = Guid.NewGuid().ToString("N");
            Title = title;
            Url = url;
        }
    }

    public class ShelfFileItem
    {
        public string Id { get; set; }
        public string FilePath { get; set; }
        public string AddedIso { get; set; }

        public ShelfFileItem()
        {
            Id = Guid.NewGuid().ToString("N");
            FilePath = "";
            AddedIso = DateTime.UtcNow.ToString("o");
        }

        public ShelfFileItem(string path)
        {
            Id = Guid.NewGuid().ToString("N");
            FilePath = path;
            AddedIso = DateTime.UtcNow.ToString("o");
        }
    }

    public class CalendarEventItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string DateIso { get; set; } // yyyy-MM-dd
        public string TimeText { get; set; } // HH:mm or empty
        public bool Remind { get; set; }
        public bool Reminded { get; set; }
        public string Source { get; set; } // "local" or "ics"

        public CalendarEventItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = "";
            DateIso = DateTime.Now.ToString("yyyy-MM-dd");
            TimeText = "";
            Source = "local";
        }
    }

    public class WorldClockEntry
    {
        public string Label { get; set; }
        public string TimeZoneId { get; set; }

        public WorldClockEntry() { Label = ""; TimeZoneId = "UTC"; }
        public WorldClockEntry(string label, string tzId) { Label = label; TimeZoneId = tzId; }
    }

    public class ScreenTimeData
    {
        public string DateKey { get; set; } // yyyy-MM-dd
        public Dictionary<string, int> AppSeconds { get; set; }
        public List<string> WarnedApps { get; set; }

        public ScreenTimeData()
        {
            DateKey = DateTime.Now.ToString("yyyy-MM-dd");
            AppSeconds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            WarnedApps = new List<string>();
        }
    }

    public class ConnectorConfig
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Enabled { get; set; }
        public string EndpointUrl { get; set; }
        public string SiteId { get; set; }
        public string ProtectedToken { get; set; } // DPAPI base64, never plaintext
        public string LastValue { get; set; }
        public string LastUpdatedIso { get; set; }
        public string LastError { get; set; }

        public ConnectorConfig()
        {
            Id = "";
            Name = "";
            EndpointUrl = "";
            SiteId = "";
            ProtectedToken = "";
            LastValue = "";
            LastUpdatedIso = "";
            LastError = "";
        }

        public ConnectorConfig(string id, string name) : this()
        {
            Id = id;
            Name = name;
        }
    }

    public class WeatherSnapshot
    {
        public bool Available;
        public string LocationLabel;
        public double TempC;
        public double FeelsLikeC;
        public double WindKmh;
        public int Humidity;
        public string Condition;
        public DateTime UpdatedLocal;
        public List<WeatherDay> Forecast;

        public WeatherSnapshot()
        {
            LocationLabel = "";
            Condition = "";
            Forecast = new List<WeatherDay>();
        }
    }

    public class WeatherDay
    {
        public string DayLabel;
        public double HighC;
        public double LowC;
        public string Condition;
    }

    public class LyricLine
    {
        public double TimeSeconds;
        public string Text;

        public LyricLine() { Text = ""; }
        public LyricLine(double sec, string text) { TimeSeconds = sec; Text = text; }
    }

    public class DownloadEntry
    {
        public string FilePath;
        public string FileName;
        public long SizeBytes;
        public bool IsInProgress;
        public DateTime ModifiedLocal;
    }

    public class NotchNotificationItem
    {
        public string Id;
        public string Kind; // "info", "clip", "buddy", "win", "timer", "file"
        public string Title;
        public string Detail;
        public DateTime CreatedLocal;

        public NotchNotificationItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Kind = "info";
            Title = "";
            Detail = "";
            CreatedLocal = DateTime.Now;
        }
    }

    public class MediaSnapshot
    {
        public bool MetadataAvailable;
        public string Title;
        public string Artist;
        public string Status;
        public string ArtworkBase64;
        public string Note;
        public bool HasTimeline;
        public double PositionSeconds;
        public double DurationSeconds;
        public DateTime SampledUtc;
        public List<LyricLine> SyncedLyrics;
        public string LyricsStatus;

        public MediaSnapshot()
        {
            Title = "";
            Artist = "";
            Status = "";
            ArtworkBase64 = "";
            Note = "";
            SyncedLyrics = new List<LyricLine>();
            LyricsStatus = "";
        }
    }

    public class SystemSnapshot
    {
        public double CpuPercent;
        public bool CpuAvailable;
        public double MemoryPercent;
        public double MemoryUsedGb;
        public double MemoryTotalGb;
        public bool MemoryAvailable;
        public double DiskPercent;
        public double DiskFreeGb;
        public double DiskTotalGb;
        public bool DiskAvailable;
        public string DiskName;
        public bool HasBattery;
        public int BatteryPercent;
        public bool IsCharging;
        public string PowerLineText;
        public bool WifiAvailable;
        public int WifiSignalPercent;
        public bool WifiSignalAvailable;
        public string WifiText;
        public bool BrightnessAvailable;
        public int BrightnessPercent;
        public bool VolumeAvailable;
        public int VolumePercent;
        public bool IsMuted;
    }

    public class AiUsageEntry
    {
        public string ToolName;
        public string PathChecked;
        public bool Found;
        public int FileCount;
        public long TotalBytes;
        public string Summary;
        public bool HasLimitPercent;
        public double LimitPercent;
        public string LimitLabel;
    }

    public class AppDataStore
    {
        public AppSettings Settings { get; set; }
        public List<ClipboardItem> Clipboard { get; set; }
        public List<NoteItem> Notes { get; set; }
        public List<ShortcutLink> Links { get; set; }
        public List<ShelfFileItem> FileShelf { get; set; }
        public List<CalendarEventItem> Events { get; set; }
        public ScreenTimeData ScreenTime { get; set; }

        public AppDataStore()
        {
            Settings = new AppSettings();
            Clipboard = new List<ClipboardItem>();
            Notes = new List<NoteItem>();
            Links = new List<ShortcutLink>();
            FileShelf = new List<ShelfFileItem>();
            Events = new List<CalendarEventItem>();
            ScreenTime = new ScreenTimeData();
        }
    }
}
