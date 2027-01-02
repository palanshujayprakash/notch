using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using NotchDesk;
using AppContext = NotchDesk.AppContext;

namespace NotchDeskStress
{
    internal static class ModuleStressTests
    {
        private const int Iterations = 1000;
        private static int _moduleFailures;
        private static string _firstError = "";
        private static int _firstIter = -1;
        private static readonly List<string> Results = new List<string>();
        private static int _totalFailedModules;

        private static void Check(bool cond, int iter, string msg)
        {
            if (!cond)
            {
                _moduleFailures++;
                if (_firstIter < 0)
                {
                    _firstIter = iter;
                    _firstError = msg;
                }
            }
        }

        private static AppContext CreateTestCtx(string tempRoot)
        {
            AppContext ctx = new AppContext();
            ctx.Storage = new LocalStorage(tempRoot);
            ctx.Store = ctx.Storage.Load();
            ctx.Theme = ThemeManager.Build("Dark", "#3A3A44", false);
            ctx.Timer = new TimerEngine();
            ctx.Weather = new WeatherSnapshot();
            ctx.Media = new MediaSnapshot();
            ctx.SystemSnap = new SystemSnapshot { PowerLineText = "AC power (no battery)" };
            ctx.CpuHistory = new List<double>();
            ctx.RamHistory = new List<double>();
            ctx.DiskHistory = new List<double>();
            ctx.WifiHistory = new List<double>();
            ctx.BatteryHistory = new List<double>();
            ctx.CurrencyRates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            ctx.AiEntries = new List<AiUsageEntry>();
            ctx.SaveStatus = "OK";
            ctx.WinNotifStatus = "Off";
            ctx.LyricsTrackKey = "";
            ctx.ArtworkTrackKey = "";
            ctx.RefreshCurrentView = delegate { };
            ctx.RebuildShell = delegate { };
            ctx.Navigate = delegate { };
            ctx.SaveNow = delegate { };
            ctx.SaveSoon = delegate { };
            ctx.Notify = delegate { };
            ctx.Toast = delegate { };
            ctx.GetWindow = delegate { return null; };
            return ctx;
        }

        private static void RunModule(string name, Action<int, Random, string> body)
        {
            _moduleFailures = 0;
            _firstError = "";
            _firstIter = -1;
            string tmp = Path.Combine(Path.GetTempPath(), "NotchStress_" + name + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            Random rng = new Random(20270102 + name.GetHashCode());
            int completed = 0;
            try
            {
                for (int i = 0; i < Iterations; i++)
                {
                    try
                    {
                        body(i, rng, tmp);
                    }
                    catch (Exception ex)
                    {
                        Check(false, i, ex.GetType().Name + ": " + ex.Message);
                    }
                    completed++;
                }
            }
            finally
            {
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
            }

            if (_moduleFailures > 0 || completed != Iterations)
            {
                _totalFailedModules++;
                string line = string.Format("FAIL  {0,-12} completed={1}/{2} errors={3} firstIter={4} msg={5}",
                    name, completed, Iterations, _moduleFailures, _firstIter, _firstError);
                Console.WriteLine(line);
                Results.Add(line);
            }
            else
            {
                string line = string.Format("PASS  {0,-12} completed={1}/{2} errors=0", name, completed, Iterations);
                Console.WriteLine(line);
                Results.Add(line);
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            string only = (args != null && args.Length > 0) ? args[0].Trim() : "";
            Dictionary<string, Action<int, Random, string>> modules = new Dictionary<string, Action<int, Random, string>>(StringComparer.OrdinalIgnoreCase);

            modules["Home"] = TestHome;
            modules["Clipboard"] = TestClipboard;
            modules["Notes"] = TestNotes;
            modules["Links"] = TestLinks;
            modules["Weather"] = TestWeather;
            modules["Converter"] = TestConverter;
            modules["Files"] = TestFiles;
            modules["Focus"] = TestFocus;
            modules["Calendar"] = TestCalendar;
            modules["Clock"] = TestClock;
            modules["ScreenTime"] = TestScreenTime;
            modules["System"] = TestSystem;
            modules["Banner"] = TestBanner;
            modules["AiUsage"] = TestAiUsage;
            modules["Music"] = TestMusic;
            modules["Settings"] = TestSettings;

            // Ensure WPF app context exists for UI elements
            if (Application.Current == null)
            {
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            }

            foreach (KeyValuePair<string, Action<int, Random, string>> kv in modules)
            {
                if (!string.IsNullOrEmpty(only) && !kv.Key.Equals(only, StringComparison.OrdinalIgnoreCase)) continue;
                RunModule(kv.Key, kv.Value);
            }

            Console.WriteLine(string.Format("STRESS_SUMMARY failed_modules={0}", _totalFailedModules));
            return _totalFailedModules == 0 ? 0 : 1;
        }

        private static void TestHome(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            ctx.Theme = ThemeManager.Build((i % 2 == 0) ? "Dark" : "Light", "#3A3A44", (i % 3 == 0));
            ctx.SystemSnap.CpuAvailable = (i % 5 != 0);
            ctx.SystemSnap.CpuPercent = rng.Next(-5, 110);
            ctx.SystemSnap.MemoryAvailable = (i % 7 != 0);
            ctx.SystemSnap.MemoryPercent = rng.Next(0, 101);
            ctx.SystemSnap.DiskAvailable = (i % 9 != 0);
            ctx.SystemSnap.DiskPercent = rng.Next(0, 101);
            ctx.SystemSnap.HasBattery = (i % 2 == 0);
            ctx.SystemSnap.BatteryPercent = rng.Next(0, 101);
            ctx.Timer.SetMode((i % 3 == 0) ? "Pomodoro" : ((i % 3 == 1) ? "Countdown" : "Stopwatch"));
            ctx.Timer.Running = (i % 2 == 0);
            int apps = i % 12;
            for (int a = 0; a < apps; a++) ctx.Store.ScreenTime.AppSeconds["app" + a] = rng.Next(1, 50000);
            UIElement el = ModulesA.BuildHome(ctx);
            Check(el != null, i, "BuildHome returned null");
        }

        private static void TestClipboard(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            string[] secrets = new string[]
            {
                "sk-1234567890abcdefghij1234",
                "ghp_1234567890abcdefghij123456",
                "AKIAIOSFODNN7EXAMPLE",
                "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U",
                "password=MySecretPass1!",
                "Tr0ub4dor&3!xYz"
            };
            string[] safe = new string[]
            {
                "Normal sentence #" + i,
                "https://example.com/page/" + i,
                "Notes with Unicode: नमस्ते 🎉 " + i,
                "Short"
            };

            string sec = secrets[i % secrets.Length];
            Check(SensitiveClipboardFilter.LooksSensitive(sec), i, "Secret missed: " + sec);
            string ok = safe[i % safe.Length];
            Check(!SensitiveClipboardFilter.LooksSensitive(ok), i, "False positive on safe text: " + ok);

            // Duplicate / pin / trim / view build
            ctx.Store.Settings.ClipboardMaxItems = 10 + (i % 15);
            for (int c = 0; c < 6; c++)
            {
                ctx.Store.Clipboard.Add(new ClipboardItem
                {
                    Kind = (c % 2 == 0) ? "text" : "link",
                    Text = (c % 2 == 0) ? ("item " + i + "_" + c) : ("https://example.com/" + c),
                    Pinned = (c == 0)
                });
            }
            UIElement el = ModulesA.BuildClipboard(ctx);
            Check(el != null, i, "BuildClipboard returned null");
        }

        private static void TestNotes(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            NoteItem n = new NoteItem
            {
                Title = "Note \"quoted\" \\ " + i,
                Body = "Line 1\r\nLine 2 नमस्ते " + new string('x', i % 200),
                IsChecklist = (i % 2 == 0)
            };
            if (n.IsChecklist)
            {
                for (int k = 0; k < (i % 6); k++) n.Checklist.Add(new ChecklistEntry("Item " + k, k % 2 == 0));
            }
            ctx.Store.Notes.Add(n);
            if (i % 50 == 0)
            {
                string err;
                Check(ctx.Storage.Save(ctx.Store, out err), i, "Storage save failed: " + err);
                AppDataStore loaded = ctx.Storage.Load();
                Check(loaded.Notes.Count == ctx.Store.Notes.Count, i, "Notes count mismatch after reload");
                bool found = false;
                for (int j = 0; j < loaded.Notes.Count; j++)
                    if (loaded.Notes[j].Id == n.Id && loaded.Notes[j].Title == n.Title) found = true;
                Check(found, i, "Note content mismatch after reload");
            }
            UIElement el = ModulesA.BuildNotes(ctx);
            Check(el != null, i, "BuildNotes returned null");
        }

        private static void TestLinks(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            string[] engines = new string[] { "DuckDuckGo", "Google", "Bing", "Brave" };
            ctx.Store.Settings.SearchEngine = engines[i % engines.Length];
            string rawUrl = (i % 3 == 0) ? ("example.com/" + i) : ("https://example.org/q?a=" + i + "&b=2");
            string normalized = (rawUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || rawUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                ? rawUrl : ("https://" + rawUrl);
            ctx.Store.Links.Add(new ShortcutLink("Link " + i, normalized));
            if (i % 100 == 0)
            {
                string err;
                Check(ctx.Storage.Save(ctx.Store, out err), i, "Links save failed: " + err);
                AppDataStore loaded = ctx.Storage.Load();
                Check(loaded.Links.Count >= 1 && loaded.Links[0].Url.StartsWith("http"), i, "Link roundtrip failed");
            }
            UIElement el = ModulesA.BuildLinks(ctx);
            Check(el != null, i, "BuildLinks returned null");
        }

        private static void TestWeather(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            ctx.Store.Settings.WeatherEnabled = (i % 4 == 0);
            ctx.Store.Settings.TempUnit = (i % 2 == 0) ? "C" : "F";
            ctx.Store.Settings.WeatherCity = (i % 5 == 0) ? "" : "City" + i;

            string err;
            WeatherSnapshot blank = NetworkClients.FetchWeather("", out err);
            Check(!blank.Available && !string.IsNullOrEmpty(err), i, "Blank city must fail cleanly without network");

            if (i % 2 == 0)
            {
                ctx.Weather.Available = true;
                ctx.Weather.LocationLabel = "TestCity";
                ctx.Weather.TempC = (rng.NextDouble() * 80.0) - 30.0;
                ctx.Weather.FeelsLikeC = ctx.Weather.TempC - 1.5;
                ctx.Weather.Humidity = rng.Next(0, 101);
                ctx.Weather.WindKmh = rng.Next(0, 120);
                ctx.Weather.Condition = "Clear";
                ctx.Weather.Forecast.Add(new WeatherDay { DayLabel = "Mon", HighC = 30, LowC = 20, Condition = "Clear" });
            }
            UIElement el = ModulesA.BuildWeather(ctx);
            Check(el != null, i, "BuildWeather returned null");
        }

        private static void TestConverter(int i, Random rng, string tmp)
        {
            string cat = UnitConverter.Categories[i % UnitConverter.Categories.Length];
            string[] units = UnitConverter.GetUnits(cat);
            Check(units.Length >= 2, i, "Category has < 2 units: " + cat);
            string u1 = units[rng.Next(units.Length)];
            string u2 = units[rng.Next(units.Length)];
            double val = (i % 17 == 0) ? 0.0 : ((i % 23 == 0) ? 1e6 : Math.Round(rng.NextDouble() * 500.0 - ((cat == "Temperature") ? 100.0 : 0.0), 3));
            double res, back;
            string err;

            if (cat == "Currency")
            {
                // Offline error disclosure
                Check(!UnitConverter.TryConvert(cat, val, u1, u2, null, out res, out err) || u1 == u2, i, "Currency should reject missing rates when u1 != u2");
                Dictionary<string, double> rates = new Dictionary<string, double>();
                for (int u = 0; u < units.Length; u++) rates[units[u]] = 0.5 + (u * 0.25);
                Check(UnitConverter.TryConvert(cat, val, u1, u2, rates, out res, out err), i, "Currency convert failed: " + err);
                Check(UnitConverter.TryConvert(cat, res, u2, u1, rates, out back, out err), i, "Currency roundtrip failed");
                Check(Math.Abs(back - val) <= Math.Max(1e-4, Math.Abs(val) * 1e-6), i, "Currency roundtrip drift: " + val + " -> " + back);
            }
            else
            {
                Check(UnitConverter.TryConvert(cat, val, u1, u2, null, out res, out err), i, cat + " convert failed: " + err);
                Check(UnitConverter.TryConvert(cat, res, u2, u1, null, out back, out err), i, cat + " roundtrip failed");
                Check(Math.Abs(back - val) <= Math.Max(1e-4, Math.Abs(val) * 1e-6), i, cat + " roundtrip drift: " + val + " -> " + back);
            }

            // Invalid float inputs
            Check(!UnitConverter.TryConvert("Length", double.NaN, "m", "km", null, out res, out err), i, "NaN must fail");
            Check(!UnitConverter.TryConvert("Length", double.PositiveInfinity, "m", "km", null, out res, out err), i, "Infinity must fail");

            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                Check(ModulesA.BuildConverter(ctx) != null, i, "BuildConverter returned null");
            }
        }

        private static void TestFiles(int i, Random rng, string tmp)
        {
            // Path traversal & filename sanitizer
            string badName = (i % 2 == 0) ? ("../../evil_" + i + ".exe") : ("bad<>:\"|?*_" + i + ".txt");
            string clean = LanTransferServer.SanitizeFileName(badName);
            Check(clean.IndexOf("..") < 0 && clean.IndexOf('/') < 0 && clean.IndexOf('\\') < 0 && clean.Length > 0, i, "Unsafe filename: " + clean);

            // PIN & constant-time compare
            string pin = LanTransferServer.GeneratePin();
            Check(pin.Length == 6, i, "PIN not 6 digits: " + pin);
            Check(LanTransferServer.ConstantTimeEquals(pin, pin), i, "ConstantTimeEquals failed match");
            Check(!LanTransferServer.ConstantTimeEquals(pin, "000000") || pin == "000000", i, "ConstantTimeEquals false match");

            // Download size formatting & monitor
            Check(!string.IsNullOrEmpty(DownloadsMonitor.FormatSize((long)i * 1024L * 1024L)), i, "FormatSize empty");
            if (i % 25 == 0)
            {
                string dlDir = Path.Combine(tmp, "dl_" + i);
                Directory.CreateDirectory(dlDir);
                File.WriteAllText(Path.Combine(dlDir, "desktop.ini"), "x");
                string fn = (i % 50 == 0) ? ("movie_" + i + ".mp4.crdownload") : ("doc_" + i + ".pdf");
                File.WriteAllText(Path.Combine(dlDir, fn), "abc");
                DownloadEntry de = DownloadsMonitor.GetCurrentOrLatest(dlDir);
                Check(de != null && de.FileName == fn && de.IsInProgress == (i % 50 == 0), i, "DownloadsMonitor mismatch");
            }

            // ImageTools convert/resize every 20 iterations (covers all 5 formats)
            if (i % 20 == 0)
            {
                string[] fmts = new string[] { "PNG", "JPEG", "BMP", "GIF", "TIFF" };
                string fmt = fmts[(i / 20) % fmts.Length];
                string src = Path.Combine(tmp, "in_" + i + ".png");
                string dst = Path.Combine(tmp, "out_" + i + "." + fmt.ToLowerInvariant());
                using (Bitmap b = new Bitmap(40, 20))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.SlateGray);
                    b.Save(src, ImageFormat.Png);
                }
                string err;
                Check(ImageTools.ConvertAndResize(src, dst, fmt, 20, 0, 80, out err), i, "ImageTools failed: " + err);
                using (Image outImg = Image.FromFile(dst))
                {
                    Check(outImg.Width == 20 && outImg.Height == 10, i, "ImageTools aspect ratio broken");
                }
                Check(!ImageTools.ConvertAndResize(Path.Combine(tmp, "nope.png"), dst, "PNG", 0, 0, 80, out err), i, "Missing image must fail cleanly");
            }

            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                ctx.LanServer = new LanTransferServer(Path.Combine(tmp, "lan"), delegate { return ctx.Store.FileShelf; }, delegate { });
                Check(ModulesA.BuildFiles(ctx) != null, i, "BuildFiles returned null");
            }
        }

        private static void TestFocus(int i, Random rng, string tmp)
        {
            TimerEngine t = new TimerEngine();
            t.FocusMinutes = 1 + (i % 3);
            t.ShortBreakMinutes = 1;
            t.LongBreakMinutes = 2;
            t.AutoTransition = (i % 2 == 0);
            t.SetMode("Pomodoro");
            t.Running = true;
            t.RemainingSeconds = 1;
            string done = t.TickSecond();
            Check(!string.IsNullOrEmpty(done), i, "Focus completion did not emit notification");
            Check(t.CompletedFocusSessions == 1 && t.Phase == "Short Break", i, "Focus -> Short Break transition failed");
            Check(t.Running == t.AutoTransition, i, "AutoTransition state mismatch");

            // 4th session should trigger Long Break
            t.CompletedFocusSessions = 3;
            t.Phase = "Focus";
            t.RemainingSeconds = 1;
            t.Running = true;
            t.TickSecond();
            Check(t.Phase == "Long Break", i, "4th focus session must transition to Long Break");

            // Countdown & Stopwatch
            t.SetMode("Countdown");
            t.CustomCountdownSeconds = 5;
            t.Reset();
            t.Running = true;
            for (int k = 0; k < 5; k++) t.TickSecond();
            Check(!t.Running && t.RemainingSeconds == 0, i, "Countdown did not stop at 0");

            t.SetMode("Stopwatch");
            t.Running = true;
            t.TickSecond();
            t.TickSecond();
            Check(t.ElapsedSeconds == 2 && t.FormatDisplay() == "00:02", i, "Stopwatch mismatch");

            // Negative clamping in both Countdown and Stopwatch modes
            t.ElapsedSeconds = -5;
            Check(t.FormatDisplay() == "00:00", i, "Negative stopwatch time should display 00:00");
            t.SetMode("Countdown");
            t.RemainingSeconds = -5;
            Check(t.FormatDisplay() == "00:00", i, "Negative countdown time should display 00:00");

            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                Check(ModulesA.BuildFocus(ctx) != null, i, "BuildFocus returned null");
            }
        }

        private static void TestCalendar(int i, Random rng, string tmp)
        {
            int year = 2024 + (i % 10);
            int month = 1 + (i % 12);
            int dim = DateTime.DaysInMonth(year, month);
            DateTime first = new DateTime(year, month, 1);
            Check(dim >= 28 && dim <= 31, i, "Invalid days in month");
            if (month == 2 && DateTime.IsLeapYear(year)) Check(dim == 29, i, "Leap year Feb should be 29");
            if (month == 2 && !DateTime.IsLeapYear(year)) Check(dim == 28, i, "Non-leap Feb should be 28");

            string err;
            List<CalendarEventItem> badIcs = NetworkClients.FetchIcsEvents("ftp://invalid.local/a.ics", out err);
            Check(badIcs.Count == 0 && !string.IsNullOrEmpty(err), i, "Non-http ICS URL must be rejected");

            if (i % 50 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                ctx.Store.Events.Add(new CalendarEventItem
                {
                    Title = "Ev " + i,
                    DateIso = first.ToString("yyyy-MM-dd"),
                    TimeText = "10:00",
                    Remind = true
                });
                Check(ModulesB.BuildCalendar(ctx) != null, i, "BuildCalendar returned null");
            }
        }

        private static void TestClock(int i, Random rng, string tmp)
        {
            System.Collections.ObjectModel.ReadOnlyCollection<TimeZoneInfo> zones = TimeZoneInfo.GetSystemTimeZones();
            Check(zones.Count > 0, i, "No system timezones");
            TimeZoneInfo tz = zones[i % zones.Count];
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            string fmt = (i % 2 == 0) ? "HH:mm:ss" : "h:mm:ss tt";
            Check(!string.IsNullOrEmpty(local.ToString(fmt)), i, "Time formatting empty");

            // Invalid timezone ID should not crash BuildClock
            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                ctx.Store.Settings.Use24HourClock = (i % 2 == 0);
                ctx.Store.Settings.WorldClocks.Add(new WorldClockEntry("BadTZ", "No/Such_Zone_" + i));
                Check(ModulesB.BuildClock(ctx) != null, i, "BuildClock crashed on bad timezone");
            }
        }

        private static void TestScreenTime(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            string app = "app_" + (i % 8);
            ctx.Store.ScreenTime.AppSeconds[app] = (i % 500) * 10;
            ctx.Store.Settings.AppDailyLimitsMinutes[app] = 60;
            if (i % 50 == 0)
            {
                ctx.Storage.ClearScreenTime(ctx.Store);
                Check(ctx.Store.ScreenTime.AppSeconds.Count == 0, i, "ClearScreenTime did not clear data");
                ctx.Store.ScreenTime.DateKey = "1999-01-01";
                ctx.Store.ScreenTime.AppSeconds["oldapp"] = 999;
                string err;
                ctx.Storage.Save(ctx.Store, out err);
                AppDataStore reloaded = ctx.Storage.Load();
                Check(reloaded.ScreenTime.DateKey == DateTime.Now.ToString("yyyy-MM-dd") && reloaded.ScreenTime.AppSeconds.Count == 0, i, "Stale day ScreenTime did not roll over");
            }
            if (i % 100 == 0)
            {
                Check(ModulesB.BuildScreenTime(ctx) != null, i, "BuildScreenTime returned null");
            }
        }

        private static void TestSystem(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            ctx.SystemSnap.CpuAvailable = (i % 4 != 0);
            ctx.SystemSnap.CpuPercent = rng.Next(-10, 120);
            ctx.SystemSnap.MemoryAvailable = (i % 5 != 0);
            ctx.SystemSnap.MemoryPercent = rng.Next(0, 101);
            ctx.SystemSnap.DiskAvailable = (i % 6 != 0);
            ctx.SystemSnap.DiskPercent = rng.Next(0, 101);
            ctx.SystemSnap.WifiSignalAvailable = (i % 2 == 0);
            ctx.SystemSnap.WifiSignalPercent = rng.Next(0, 101);
            ctx.SystemSnap.WifiText = (i % 2 == 0) ? "HomeWiFi (82%)" : "No Wi-Fi / Ethernet";
            ctx.SystemSnap.HasBattery = (i % 2 == 0);
            ctx.SystemSnap.BatteryPercent = rng.Next(0, 101);
            ctx.SystemSnap.BrightnessAvailable = (i % 3 == 0);
            ctx.SystemSnap.BrightnessPercent = rng.Next(0, 101);

            int samples = i % 31;
            for (int s = 0; s < samples; s++)
            {
                ctx.CpuHistory.Add(rng.Next(-5, 110));
                ctx.RamHistory.Add(rng.Next(0, 101));
            }
            Check(ThemeManager.RingGauge(ctx.Theme, "CPU", ctx.SystemSnap.CpuAvailable ? (double?)ctx.SystemSnap.CpuPercent : null, 44) != null, i, "RingGauge null");
            Check(ThemeManager.Sparkline(ctx.Theme, ctx.CpuHistory, 104, 24, ctx.Theme.ActiveTileBg) != null, i, "Sparkline null");
            if (i % 50 == 0)
            {
                Check(ModulesB.BuildSystem(ctx) != null, i, "BuildSystem null");
            }
        }

        private static void TestBanner(int i, Random rng, string tmp)
        {
            AppContext ctx = CreateTestCtx(tmp);
            string[] msgs = new string[] { "", "   ", "Deep Focus", "In a Meeting", "Be Right Back", "Heads Down", new string('A', 200), "Coding 🚀" };
            ctx.Store.Settings.BannerMessage = msgs[i % msgs.Length].Trim();
            if (i % 100 == 0)
            {
                string err;
                Check(ctx.Storage.Save(ctx.Store, out err), i, "Banner save failed: " + err);
                AppDataStore loaded = ctx.Storage.Load();
                Check(loaded.Settings.BannerMessage == ctx.Store.Settings.BannerMessage, i, "Banner roundtrip mismatch");
                Check(ModulesB.BuildBanner(ctx) != null, i, "BuildBanner null");
            }
        }

        private static void TestAiUsage(int i, Random rng, string tmp)
        {
            string dir = Path.Combine(tmp, "ai_" + i);
            if (i % 4 == 0)
            {
                AiUsageEntry miss = AiUsageScanner.ScanDir("Missing", dir);
                Check(!miss.Found && !miss.HasLimitPercent, i, "Missing AI folder must not invent limit");
            }
            else if (i % 4 == 1)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "log.jsonl"), "{\"msg\":\"ok\"}\n");
                AiUsageEntry e = AiUsageScanner.ScanDir("NoQuota", dir);
                Check(e.Found && e.FileCount == 1 && !e.HasLimitPercent, i, "No-quota folder must not invent %");
            }
            else if (i % 4 == 2)
            {
                Directory.CreateDirectory(dir);
                int used = rng.Next(0, 150);
                File.WriteAllText(Path.Combine(dir, "quota.json"), "{\"quota\":{\"used\":" + used + ",\"limit\":100}}");
                AiUsageEntry e = AiUsageScanner.ScanDir("WithQuota", dir);
                double expected = Math.Max(0, Math.Min(100, used));
                Check(e.HasLimitPercent && Math.Abs(e.LimitPercent - expected) < 0.01, i, "Quota % mismatch: got " + e.LimitPercent + " expected " + expected);
            }
            else
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bad.json"), "{not valid json!! limit: 100");
                File.WriteAllText(Path.Combine(dir, "zero.json"), "{\"used\":5,\"limit\":0}");
                AiUsageEntry e = AiUsageScanner.ScanDir("Corrupt", dir);
                Check(e.Found && !e.HasLimitPercent, i, "Corrupt/zero-limit JSON must fail safely");
            }
            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                Check(ModulesB.BuildAiUsage(ctx) != null, i, "BuildAiUsage null");
            }
        }

        private static void TestMusic(int i, Random rng, string tmp)
        {
            // LRC parse: unsorted, multi-tag, millis, malformed
            string lrc = "[00:20.00]Third\n[bad]ignore\n[00:05.50][00:10.250]Chorus\n[00:02.0]First\n";
            List<LyricLine> lines = LrcParser.Parse(lrc);
            Check(lines.Count == 4, i, "Expected 4 LRC lines, got " + lines.Count);
            Check(lines[0].TimeSeconds <= lines[1].TimeSeconds && lines[1].TimeSeconds <= lines[2].TimeSeconds, i, "LRC lines not sorted");
            double pos = rng.NextDouble() * 30.0;
            int idx = LrcParser.FindActiveIndex(lines, pos);
            Check(idx >= 0 && idx < lines.Count, i, "Active lyric index out of bounds");
            Check(LrcParser.FindActiveIndex(new List<LyricLine>(), pos) == -1, i, "Empty lyric list should return -1");

            // Normalization
            string ct, ca;
            LrcParser.NormalizeQuery("Track " + i + " (Official Video) | YouTube", "Artist " + i + " - Topic", out ct, out ca);
            Check(ct == "Track " + i && ca == "Artist " + i, i, "Normalization failed: " + ct + " | " + ca);

            // Artwork decode safety
            Check(ThemeManager.DecodeArtwork("") == null, i, "Empty artwork must return null");
            Check(ThemeManager.DecodeArtwork("!!!not-base64!!!") == null, i, "Corrupt artwork must return null");

            if (i % 50 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                ctx.Media.MetadataAvailable = true;
                ctx.Media.Title = "Song " + i;
                ctx.Media.Artist = "Artist " + i;
                ctx.Media.Status = (i % 100 == 0) ? "Playing" : "Paused";
                ctx.Media.HasTimeline = true;
                ctx.Media.DurationSeconds = 200;
                ctx.Media.PositionSeconds = pos;
                ctx.Media.SampledUtc = DateTime.UtcNow;
                ctx.Media.SyncedLyrics = lines;
                Check(ModulesB.BuildMusic(ctx) != null, i, "BuildMusic null");
            }
        }

        private static void TestSettings(int i, Random rng, string tmp)
        {
            AppSettings s = new AppSettings();
            Check(!s.WeatherEnabled && !s.CurrencyOnlineEnabled && !s.CalendarSubEnabled && !s.AiUsageScanEnabled && !s.LyricsOnlineEnabled && !s.ShowWindowsNotificationsInNotch, i, "Privacy opt-in defaults violated");
            Check(s.ShowNotchNotifications && !s.MirrorNotchToWindowsTray, i, "Notification dedupe defaults violated");
            s.SetModuleEnabled(ModuleId.Home, false);
            s.SetModuleEnabled(ModuleId.Settings, false);
            Check(s.IsModuleEnabled(ModuleId.Home) && s.IsModuleEnabled(ModuleId.Settings), i, "Core modules must not be disableable");

            ModuleId[] toggleable = new ModuleId[] { ModuleId.Clipboard, ModuleId.Notes, ModuleId.Links, ModuleId.Weather, ModuleId.Converter, ModuleId.Files, ModuleId.Focus, ModuleId.Calendar, ModuleId.Clock, ModuleId.ScreenTime, ModuleId.System, ModuleId.Banner, ModuleId.AiUsage, ModuleId.Music };
            ModuleId pick = toggleable[i % toggleable.Length];
            s.SetModuleEnabled(pick, false);
            Check(!s.IsModuleEnabled(pick), i, "Disable failed for " + pick);
            s.SetModuleEnabled(pick, true);
            Check(s.IsModuleEnabled(pick), i, "Enable failed for " + pick);

            // Buddy greeting across all 24 hours
            int hr = i % 24;
            string g = BuddyGreeting.GetGreeting(new DateTime(2027, 1, 2, hr, 0, 0), (i % 2 == 0) ? "Alex" : "");
            if (hr >= 5 && hr < 12) Check(g.StartsWith("Good morning"), i, "Wrong morning greeting: " + g);
            else if (hr >= 12 && hr < 17) Check(g.StartsWith("Good afternoon"), i, "Wrong afternoon greeting: " + g);
            else if (hr >= 17 && hr < 21) Check(g.StartsWith("Good evening"), i, "Wrong evening greeting: " + g);
            else Check(g.StartsWith("Good night"), i, "Wrong night greeting: " + g);

            // DPAPI roundtrip every 25 iterations
            if (i % 25 == 0)
            {
                string sec = "secret_" + i + "_token";
                string enc = SecretProtector.Protect(sec);
                Check(enc != sec && SecretProtector.Unprotect(enc) == sec, i, "DPAPI roundtrip failed");
            }

            // Registry StartupManager test on disposable key every 200 iterations
            if (i % 200 == 0)
            {
                string key = @"Software\NotchDeskStress_" + Guid.NewGuid().ToString("N");
                try
                {
                    string err;
                    Check(StartupManager.SetEnabled(true, @"C:\Test\NotchDesk.exe", key, "NotchDesk", out err), i, "Startup enable failed: " + err);
                    Check(StartupManager.IsEnabled(key, "NotchDesk"), i, "Startup IsEnabled false");
                    Check(StartupManager.SetEnabled(false, @"C:\Test\NotchDesk.exe", key, "NotchDesk", out err), i, "Startup disable failed: " + err);
                    Check(!StartupManager.IsEnabled(key, "NotchDesk"), i, "Startup still enabled after delete");
                }
                finally
                {
                    try { Registry.CurrentUser.DeleteSubKeyTree(key, false); } catch { }
                }
            }

            // Corrupt JSON recovery every 250 iterations
            if (i % 250 == 0)
            {
                string corDir = Path.Combine(tmp, "cor_" + i);
                Directory.CreateDirectory(corDir);
                File.WriteAllText(Path.Combine(corDir, "data.json"), "{corrupt json");
                LocalStorage ls = new LocalStorage(corDir);
                AppDataStore rec = ls.Load();
                Check(rec != null && rec.Settings != null, i, "Corrupt JSON recovery failed");
            }

            if (i % 100 == 0)
            {
                AppContext ctx = CreateTestCtx(tmp);
                ctx.Store.Settings.LiquidGlassEnabled = (i % 200 == 0);
                Check(ModulesB.BuildSettings(ctx) != null, i, "BuildSettings null");
            }
        }
    }
}
