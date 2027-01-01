using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using NotchDesk;

namespace NotchDeskTests
{
    internal static class Tests
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name);
            }
        }

        private static void AssertNear(double actual, double expected, double tol, string name)
        {
            Assert(Math.Abs(actual - expected) <= tol, name + " (got " + actual + ", expected " + expected + ")");
        }

        public static int Main()
        {
            TestDefaultPrivacySettings();
            TestUnitConverter();
            TestSensitiveClipboardFilter();
            TestTimerEngine();
            TestStorageAndDpapi();
            TestImageTools();
            TestLanServerSecurityAndTransfer();
            TestAiUsageScanner();
            TestWindowsSystemSnapshotNoCrash();

            Console.WriteLine(string.Format("TESTS_DONE passed={0} failed={1}", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void TestDefaultPrivacySettings()
        {
            AppSettings s = new AppSettings();
            Assert(!s.WeatherEnabled, "Weather OFF by default");
            Assert(!s.CurrencyOnlineEnabled, "Currency online OFF by default");
            Assert(!s.CalendarSubEnabled, "Calendar ICS subscription OFF by default");
            Assert(!s.AiUsageScanEnabled, "AI folder scanning OFF by default");
            Assert(s.AutoCollapseOnLeave, "AutoCollapseOnLeave ON by default");
            Assert(s.FilterSensitiveClipboard, "Sensitive clipboard filter ON by default");
            for (int i = 0; i < s.Connectors.Count; i++)
            {
                Assert(!s.Connectors[i].Enabled, "Connector " + s.Connectors[i].Id + " OFF by default");
                Assert(string.IsNullOrEmpty(s.Connectors[i].ProtectedToken), "Connector " + s.Connectors[i].Id + " has no hardcoded token");
            }
            Assert(s.IsModuleEnabled(ModuleId.Home), "Home enabled");
            s.SetModuleEnabled(ModuleId.Home, false);
            Assert(s.IsModuleEnabled(ModuleId.Home), "Home cannot be disabled");
            s.SetModuleEnabled(ModuleId.Weather, false);
            Assert(!s.IsModuleEnabled(ModuleId.Weather), "Weather can be disabled");
        }

        private static void TestUnitConverter()
        {
            double r;
            string err;
            Assert(UnitConverter.TryConvert("Length", 1, "km", "m", null, out r, out err), "km to m ok");
            AssertNear(r, 1000, 0.001, "1 km == 1000 m");

            Assert(UnitConverter.TryConvert("Length", 1, "mi", "km", null, out r, out err), "mi to km ok");
            AssertNear(r, 1.609344, 0.0001, "1 mi == 1.609344 km");

            Assert(UnitConverter.TryConvert("Weight", 1, "kg", "lb", null, out r, out err), "kg to lb ok");
            AssertNear(r, 2.20462, 0.001, "1 kg == 2.20462 lb");

            Assert(UnitConverter.TryConvert("Temperature", 0, "C", "F", null, out r, out err), "0C to F ok");
            AssertNear(r, 32, 0.001, "0C == 32F");

            Assert(UnitConverter.TryConvert("Temperature", 100, "C", "K", null, out r, out err), "100C to K ok");
            AssertNear(r, 373.15, 0.001, "100C == 373.15K");

            Assert(UnitConverter.TryConvert("Data", 1, "GiB", "MiB", null, out r, out err), "GiB to MiB ok");
            AssertNear(r, 1024, 0.001, "1 GiB == 1024 MiB");

            Assert(!UnitConverter.TryConvert("Currency", 10, "USD", "EUR", null, out r, out err), "Currency fails clearly offline");
            Assert(err.IndexOf("live rates", StringComparison.OrdinalIgnoreCase) >= 0, "Currency error discloses live rates requirement");

            Dictionary<string, double> rates = new Dictionary<string, double>();
            rates["USD"] = 1.0;
            rates["EUR"] = 0.9;
            Assert(UnitConverter.TryConvert("Currency", 100, "USD", "EUR", rates, out r, out err), "Currency works with loaded rates");
            AssertNear(r, 90, 0.001, "100 USD == 90 EUR at 0.9");
        }

        private static void TestSensitiveClipboardFilter()
        {
            Assert(SensitiveClipboardFilter.LooksSensitive("sk-1234567890abcdefghijklmnop"), "OpenAI-style key detected");
            Assert(SensitiveClipboardFilter.LooksSensitive("ghp_1234567890abcdefghij123456"), "GitHub token detected");
            Assert(SensitiveClipboardFilter.LooksSensitive("AKIAIOSFODNN7EXAMPLE"), "AWS access key detected");
            Assert(SensitiveClipboardFilter.LooksSensitive("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U"), "JWT detected");
            Assert(SensitiveClipboardFilter.LooksSensitive("password=SuperSecretValue1!"), "password= detected");
            Assert(SensitiveClipboardFilter.LooksSensitive("Tr0ub4dor&3!xYz"), "Password-like high-class token detected");
            Assert(!SensitiveClipboardFilter.LooksSensitive("Hello, this is a normal note for tomorrow."), "Normal sentence allowed");
            Assert(!SensitiveClipboardFilter.LooksSensitive("https://example.com/docs/getting-started"), "Normal URL allowed");
        }

        private static void TestTimerEngine()
        {
            TimerEngine t = new TimerEngine();
            t.FocusMinutes = 1;
            t.ShortBreakMinutes = 1;
            t.LongBreakMinutes = 2;
            t.SetMode("Pomodoro");
            t.RemainingSeconds = 1;
            t.Running = true;
            string done = t.TickSecond();
            Assert(!string.IsNullOrEmpty(done), "Pomodoro focus completion emits notification");
            Assert(t.CompletedFocusSessions == 1, "CompletedFocusSessions increments");
            Assert(t.Phase == "Short Break", "Transitions to Short Break");

            t.SetMode("Stopwatch");
            t.Running = true;
            t.TickSecond();
            t.TickSecond();
            Assert(t.ElapsedSeconds == 2 && t.FormatDisplay() == "00:02", "Stopwatch counts up");
        }

        private static void TestStorageAndDpapi()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "NotchDeskTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                LocalStorage st = new LocalStorage(tmp);
                AppDataStore data = st.Load();
                data.Notes.Add(new NoteItem { Title = "Persisted", Body = "Body text" });
                string secret = "test-secret-token-value-123";
                string enc = SecretProtector.Protect(secret);
                Assert(!string.IsNullOrEmpty(enc) && enc != secret, "DPAPI encrypts secret");
                Assert(SecretProtector.Unprotect(enc) == secret, "DPAPI decrypts back to exact secret");

                data.Settings.Connectors[0].ProtectedToken = enc;
                string err;
                Assert(st.Save(data, out err), "Storage Save succeeds: " + err);
                string raw = File.ReadAllText(st.DataFile);
                Assert(raw.IndexOf(secret, StringComparison.Ordinal) < 0, "Plaintext secret never written to disk");

                AppDataStore loaded = st.Load();
                Assert(loaded.Notes.Count >= 2, "Loaded store preserves notes");
                Assert(SecretProtector.Unprotect(loaded.Settings.Connectors[0].ProtectedToken) == secret, "Loaded connector token decrypts");

                st.ClearAllData(loaded);
                Assert(loaded.Notes.Count == 0 && loaded.Clipboard.Count == 0, "ClearAllData wipes local data");
            }
            finally
            {
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            }
        }

        private static void TestImageTools()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "NotchDeskImg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string src = Path.Combine(tmp, "src.png");
                string dst = Path.Combine(tmp, "dst.jpg");
                using (Bitmap b = new Bitmap(200, 100))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.CornflowerBlue);
                    b.Save(src, ImageFormat.Png);
                }
                string err;
                Assert(ImageTools.ConvertAndResize(src, dst, "JPEG", 100, 0, 85, out err), "Image resize/convert succeeded: " + err);
                using (Image outImg = Image.FromFile(dst))
                {
                    Assert(outImg.Width == 100 && outImg.Height == 50, "Aspect ratio preserved (100x50)");
                }
            }
            finally
            {
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            }
        }

        private static void TestLanServerSecurityAndTransfer()
        {
            Assert(LanTransferServer.SanitizeFileName("../../evil.exe") == "evil.exe", "Path traversal stripped");
            Assert(LanTransferServer.ConstantTimeEquals("123456", "123456"), "ConstantTimeEquals matches");
            Assert(!LanTransferServer.ConstantTimeEquals("123456", "654321"), "ConstantTimeEquals rejects mismatch");

            string tmp = Path.Combine(Path.GetTempPath(), "NotchDeskLan_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            List<ShelfFileItem> shelf = new List<ShelfFileItem>();
            string received = "";
            LanTransferServer srv = new LanTransferServer(tmp, delegate { return shelf; }, delegate(string p) { received = p; });
            try
            {
                string err;
                Assert(srv.Start(0, out err), "LAN server starts on ephemeral port without admin: " + err);
                Assert(srv.Pin.Length == 6, "Generated 6-digit PIN");

                // Wrong PIN must be rejected with 403
                bool got403 = false;
                try
                {
                    HttpWebRequest bad = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + srv.Port + "/files?pin=000000");
                    bad.Timeout = 3000;
                    using (bad.GetResponse()) { }
                }
                catch (WebException wex)
                {
                    HttpWebResponse r = wex.Response as HttpWebResponse;
                    if (r != null && r.StatusCode == HttpStatusCode.Forbidden) got403 = true;
                }
                Assert(got403, "Invalid PIN rejected with 403 Forbidden");

                // Correct PIN upload works and sanitizes path traversal filename
                byte[] payload = Encoding.UTF8.GetBytes("hello from phone");
                HttpWebRequest up = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + srv.Port + "/upload");
                up.Method = "POST";
                up.Timeout = 3000;
                up.ContentLength = payload.Length;
                up.Headers["X-Notch-Pin"] = srv.Pin;
                up.Headers["X-File-Name"] = Uri.EscapeDataString("../test_note.txt");
                using (Stream reqStream = up.GetRequestStream()) reqStream.Write(payload, 0, payload.Length);
                using (HttpWebResponse resp = (HttpWebResponse)up.GetResponse())
                {
                    Assert(resp.StatusCode == HttpStatusCode.OK, "Upload with valid PIN returns 200 OK");
                }
                Assert(!string.IsNullOrEmpty(received) && Path.GetFileName(received) == "test_note.txt" && File.Exists(received), "Uploaded file saved safely inside upload dir");
            }
            finally
            {
                srv.Stop();
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            }
        }

        private static void TestAiUsageScanner()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "NotchDeskAi_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                File.WriteAllText(Path.Combine(tmp, "session.jsonl"), "{\"event\":\"test\"}\n");
                AiUsageEntry e = AiUsageScanner.ScanDir("Test Tool", tmp);
                Assert(e.Found && e.FileCount == 1, "AI scanner counts local jsonl file");
                AiUsageEntry miss = AiUsageScanner.ScanDir("Missing", Path.Combine(tmp, "nonexistent"));
                Assert(!miss.Found, "AI scanner handles missing folder honestly");
            }
            finally
            {
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            }
        }

        private static void TestWindowsSystemSnapshotNoCrash()
        {
            SystemSnapshot s1 = NativeApi.SampleSystem(false);
            SystemSnapshot s2 = NativeApi.SampleSystem(false);
            Assert(s1.MemoryAvailable && s1.MemoryTotalGb > 0, "Memory reading valid");
            Assert(s1.DiskAvailable && s1.DiskTotalGb > 0, "Disk reading valid");
            Assert(!string.IsNullOrEmpty(s2.PowerLineText), "Battery/power line state always populated");
        }
    }
}
