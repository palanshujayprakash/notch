using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace NotchDesk
{
    public static class SensitiveClipboardFilter
    {
        private static readonly Regex[] SecretPatterns = new Regex[]
        {
            new Regex(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----", RegexOptions.Compiled),
            new Regex(@"\b(sk-[A-Za-z0-9_\-]{16,})\b", RegexOptions.Compiled),
            new Regex(@"\b(gh[pousr]_[A-Za-z0-9]{20,})\b", RegexOptions.Compiled),
            new Regex(@"\b(github_pat_[A-Za-z0-9_]{20,})\b", RegexOptions.Compiled),
            new Regex(@"\b(AKIA[0-9A-Z]{16})\b", RegexOptions.Compiled),
            new Regex(@"\b(AIza[0-9A-Za-z\-_]{30,})\b", RegexOptions.Compiled),
            new Regex(@"\b(rk_live_|sk_live_|sk_test_|pk_live_)[A-Za-z0-9]{16,}\b", RegexOptions.Compiled),
            new Regex(@"\beyJ[A-Za-z0-9_\-]{10,}\.eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\b", RegexOptions.Compiled),
            new Regex(@"(?i)(password|passwd|secret|api[_\-]?key|access[_\-]?token)\s*[:=]\s*\S{6,}", RegexOptions.Compiled)
        };

        public static bool LooksSensitive(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string trimmed = text.Trim();
            if (trimmed.Length == 0) return false;

            for (int i = 0; i < SecretPatterns.Length; i++)
            {
                if (SecretPatterns[i].IsMatch(trimmed)) return true;
            }

            // Heuristic: single-token password-like string (no whitespace, not a URL/path, 12..64 chars, mixed classes).
            if (trimmed.Length >= 12 && trimmed.Length <= 64 &&
                trimmed.IndexOf(' ') < 0 && trimmed.IndexOf('\n') < 0 && trimmed.IndexOf('\r') < 0 &&
                !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                trimmed.IndexOf('\\') < 0 && trimmed.IndexOf('/') < 0)
            {
                bool hasLower = false, hasUpper = false, hasDigit = false, hasSym = false;
                for (int i = 0; i < trimmed.Length; i++)
                {
                    char c = trimmed[i];
                    if (c >= 'a' && c <= 'z') hasLower = true;
                    else if (c >= 'A' && c <= 'Z') hasUpper = true;
                    else if (c >= '0' && c <= '9') hasDigit = true;
                    else hasSym = true;
                }
                int classes = (hasLower ? 1 : 0) + (hasUpper ? 1 : 0) + (hasDigit ? 1 : 0) + (hasSym ? 1 : 0);
                if (classes >= 3 && hasSym) return true;
            }

            return false;
        }
    }

    public static class UnitConverter
    {
        public static readonly string[] Categories = new string[]
        {
            "Length", "Weight", "Temperature", "Data", "Volume", "Speed", "Time", "Currency"
        };

        private static readonly Dictionary<string, Dictionary<string, double>> Factors = BuildFactors();

        private static Dictionary<string, Dictionary<string, double>> BuildFactors()
        {
            Dictionary<string, Dictionary<string, double>> d = new Dictionary<string, Dictionary<string, double>>();

            Dictionary<string, double> len = new Dictionary<string, double>();
            len["mm"] = 0.001; len["cm"] = 0.01; len["m"] = 1.0; len["km"] = 1000.0;
            len["in"] = 0.0254; len["ft"] = 0.3048; len["yd"] = 0.9144; len["mi"] = 1609.344;
            d["Length"] = len;

            Dictionary<string, double> wt = new Dictionary<string, double>();
            wt["mg"] = 0.000001; wt["g"] = 0.001; wt["kg"] = 1.0; wt["t"] = 1000.0;
            wt["oz"] = 0.028349523125; wt["lb"] = 0.45359237;
            d["Weight"] = wt;

            Dictionary<string, double> data = new Dictionary<string, double>();
            data["B"] = 1.0; data["KB"] = 1000.0; data["MB"] = 1000000.0; data["GB"] = 1000000000.0; data["TB"] = 1000000000000.0;
            data["KiB"] = 1024.0; data["MiB"] = 1048576.0; data["GiB"] = 1073741824.0; data["TiB"] = 1099511627776.0;
            d["Data"] = data;

            Dictionary<string, double> vol = new Dictionary<string, double>();
            vol["mL"] = 0.001; vol["L"] = 1.0; vol["tsp"] = 0.00492892; vol["tbsp"] = 0.0147868;
            vol["fl oz (US)"] = 0.0295735; vol["cup (US)"] = 0.236588; vol["pt (US)"] = 0.473176; vol["gal (US)"] = 3.78541;
            d["Volume"] = vol;

            Dictionary<string, double> spd = new Dictionary<string, double>();
            spd["m/s"] = 1.0; spd["km/h"] = 1.0 / 3.6; spd["mph"] = 0.44704; spd["kn"] = 0.514444; spd["ft/s"] = 0.3048;
            d["Speed"] = spd;

            Dictionary<string, double> time = new Dictionary<string, double>();
            time["ms"] = 0.001; time["s"] = 1.0; time["min"] = 60.0; time["hr"] = 3600.0; time["day"] = 86400.0; time["week"] = 604800.0;
            d["Time"] = time;

            return d;
        }

        public static string[] GetUnits(string category)
        {
            if (category == "Temperature") return new string[] { "C", "F", "K" };
            if (category == "Currency") return new string[] { "USD", "EUR", "GBP", "INR", "JPY", "CAD", "AUD", "CHF" };
            Dictionary<string, double> map;
            if (Factors.TryGetValue(category, out map))
            {
                string[] arr = new string[map.Count];
                map.Keys.CopyTo(arr, 0);
                return arr;
            }
            return new string[0];
        }

        public static bool TryConvert(string category, double value, string fromUnit, string toUnit, Dictionary<string, double> currencyRatesFromUsd, out double result, out string error)
        {
            result = 0;
            error = "";
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                error = "Enter a valid number.";
                return false;
            }
            if (fromUnit == toUnit)
            {
                result = value;
                return true;
            }
            if (category == "Temperature")
            {
                double c = value;
                if (fromUnit == "F") c = (value - 32.0) * 5.0 / 9.0;
                else if (fromUnit == "K") c = value - 273.15;
                if (toUnit == "C") result = c;
                else if (toUnit == "F") result = (c * 9.0 / 5.0) + 32.0;
                else if (toUnit == "K") result = c + 273.15;
                return true;
            }
            if (category == "Currency")
            {
                if (currencyRatesFromUsd == null || currencyRatesFromUsd.Count == 0)
                {
                    error = "No live rates loaded. Enable online rates and click Refresh.";
                    return false;
                }
                double rf, rt;
                if (!currencyRatesFromUsd.TryGetValue(fromUnit, out rf) || !currencyRatesFromUsd.TryGetValue(toUnit, out rt) || rf <= 0)
                {
                    error = "Selected currency rate unavailable.";
                    return false;
                }
                double inUsd = value / rf;
                result = inUsd * rt;
                return true;
            }

            Dictionary<string, double> map;
            if (!Factors.TryGetValue(category, out map))
            {
                error = "Unknown category.";
                return false;
            }
            double fFrom, fTo;
            if (!map.TryGetValue(fromUnit, out fFrom) || !map.TryGetValue(toUnit, out fTo))
            {
                error = "Unknown unit.";
                return false;
            }
            result = value * fFrom / fTo;
            return true;
        }
    }

    public class TimerEngine
    {
        public string Mode; // "Pomodoro", "Countdown", "Stopwatch"
        public string Phase; // "Focus", "Short Break", "Long Break"
        public bool Running;
        public int RemainingSeconds;
        public int ElapsedSeconds;
        public int CompletedFocusSessions;
        public int FocusMinutes = 25;
        public int ShortBreakMinutes = 5;
        public int LongBreakMinutes = 15;
        public int CustomCountdownSeconds = 600;
        public bool AutoTransition;

        public TimerEngine()
        {
            Mode = "Pomodoro";
            Phase = "Focus";
            RemainingSeconds = FocusMinutes * 60;
        }

        public void SetMode(string mode)
        {
            Mode = mode;
            Running = false;
            if (mode == "Pomodoro")
            {
                Phase = "Focus";
                RemainingSeconds = FocusMinutes * 60;
            }
            else if (mode == "Countdown")
            {
                Phase = "Countdown";
                RemainingSeconds = CustomCountdownSeconds;
            }
            else
            {
                Phase = "Stopwatch";
                ElapsedSeconds = 0;
            }
        }

        public void Reset()
        {
            Running = false;
            if (Mode == "Pomodoro")
            {
                if (Phase == "Focus") RemainingSeconds = FocusMinutes * 60;
                else if (Phase == "Short Break") RemainingSeconds = ShortBreakMinutes * 60;
                else RemainingSeconds = LongBreakMinutes * 60;
            }
            else if (Mode == "Countdown")
            {
                RemainingSeconds = CustomCountdownSeconds;
            }
            else
            {
                ElapsedSeconds = 0;
            }
        }

        // Returns non-empty message when a timer phase completes.
        public string TickSecond()
        {
            if (!Running) return "";
            if (Mode == "Stopwatch")
            {
                ElapsedSeconds++;
                return "";
            }
            if (RemainingSeconds > 0) RemainingSeconds--;
            if (RemainingSeconds <= 0)
            {
                if (Mode == "Pomodoro")
                {
                    if (Phase == "Focus")
                    {
                        CompletedFocusSessions++;
                        bool isLong = (CompletedFocusSessions % 4) == 0;
                        Phase = isLong ? "Long Break" : "Short Break";
                        RemainingSeconds = (isLong ? LongBreakMinutes : ShortBreakMinutes) * 60;
                        Running = AutoTransition;
                        return isLong ? "Focus session done! Time for a long break." : "Focus session done! Time for a short break.";
                    }
                    else
                    {
                        Phase = "Focus";
                        RemainingSeconds = FocusMinutes * 60;
                        Running = AutoTransition;
                        return "Break finished. Ready to focus!";
                    }
                }
                else
                {
                    Running = false;
                    return "Countdown finished!";
                }
            }
            return "";
        }

        public string FormatDisplay()
        {
            int sec = (Mode == "Stopwatch") ? ElapsedSeconds : RemainingSeconds;
            if (sec < 0) sec = 0;
            TimeSpan ts = TimeSpan.FromSeconds(sec);
            if (ts.TotalHours >= 1)
                return string.Format("{0:00}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            return string.Format("{0:00}:{1:00}", ts.Minutes, ts.Seconds);
        }
    }

    public static class ImageTools
    {
        public static bool ConvertAndResize(string inputPath, string outputPath, string formatName, int targetWidth, int targetHeight, int jpegQuality, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
            {
                error = "Input image not found.";
                return false;
            }
            try
            {
                using (Image src = Image.FromFile(inputPath))
                {
                    int w = targetWidth > 0 ? targetWidth : src.Width;
                    int h = targetHeight > 0 ? targetHeight : src.Height;
                    if (targetWidth > 0 && targetHeight <= 0)
                        h = Math.Max(1, (int)Math.Round((double)src.Height * targetWidth / src.Width));
                    else if (targetHeight > 0 && targetWidth <= 0)
                        w = Math.Max(1, (int)Math.Round((double)src.Width * targetHeight / src.Height));

                    using (Bitmap bmp = new Bitmap(w, h))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            if (string.Equals(formatName, "JPEG", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(formatName, "JPG", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(formatName, "BMP", StringComparison.OrdinalIgnoreCase))
                            {
                                g.Clear(Color.White);
                            }
                            g.DrawImage(src, 0, 0, w, h);
                        }

                        string dir = Path.GetDirectoryName(outputPath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                        string fmt = (formatName ?? "PNG").ToUpperInvariant();
                        if (fmt == "JPEG" || fmt == "JPG")
                        {
                            ImageCodecInfo codec = FindCodec("image/jpeg");
                            if (codec != null)
                            {
                                EncoderParameters ep = new EncoderParameters(1);
                                long q = Math.Max(10, Math.Min(100, jpegQuality));
                                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, q);
                                bmp.Save(outputPath, codec, ep);
                            }
                            else
                            {
                                bmp.Save(outputPath, ImageFormat.Jpeg);
                            }
                        }
                        else if (fmt == "BMP") bmp.Save(outputPath, ImageFormat.Bmp);
                        else if (fmt == "GIF") bmp.Save(outputPath, ImageFormat.Gif);
                        else if (fmt == "TIFF" || fmt == "TIF") bmp.Save(outputPath, ImageFormat.Tiff);
                        else bmp.Save(outputPath, ImageFormat.Png);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static ImageCodecInfo FindCodec(string mime)
        {
            ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < codecs.Length; i++)
            {
                if (codecs[i].MimeType.Equals(mime, StringComparison.OrdinalIgnoreCase)) return codecs[i];
            }
            return null;
        }
    }

    // Optional local-network phone-to-PC HTTP server using TcpListener (no admin rights required).
    public class LanTransferServer
    {
        private const int MaxUploadBytes = 50 * 1024 * 1024;
        private TcpListener _listener;
        private Thread _thread;
        private volatile bool _running;
        private readonly string _uploadDir;
        private readonly Func<List<ShelfFileItem>> _getShelf;
        private readonly Action<string> _onFileReceived;

        public string Pin { get; private set; }
        public int Port { get; private set; }
        public string LanUrl { get; private set; }
        public bool IsRunning { get { return _running; } }

        public LanTransferServer(string uploadDir, Func<List<ShelfFileItem>> getShelf, Action<string> onFileReceived)
        {
            _uploadDir = uploadDir;
            _getShelf = getShelf;
            _onFileReceived = onFileReceived;
            Pin = "";
            LanUrl = "";
        }

        public bool Start(int preferredPort, out string error)
        {
            error = "";
            if (_running) return true;
            try
            {
                if (!Directory.Exists(_uploadDir)) Directory.CreateDirectory(_uploadDir);
                Pin = GeneratePin();
                _listener = new TcpListener(IPAddress.Any, preferredPort);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                string ip = GetLocalLanIp();
                LanUrl = "http://" + ip + ":" + Port + "/";
                _running = true;
                _thread = new Thread(AcceptLoop);
                _thread.IsBackground = true;
                _thread.Start();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Stop();
                return false;
            }
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
            _listener = null;
            LanUrl = "";
            Pin = "";
        }

        public static string GeneratePin()
        {
            byte[] buf = new byte[4];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(buf);
            }
            uint val = BitConverter.ToUInt32(buf, 0) % 900000u + 100000u;
            return val.ToString(CultureInfo.InvariantCulture);
        }

        public static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null) return false;
            int diff = a.Length ^ b.Length;
            int minLen = Math.Min(a.Length, b.Length);
            for (int i = 0; i < minLen; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "upload.bin";
            // Split manually instead of Path.GetFileName, which throws on illegal chars (<>:"|?*) in .NET Framework.
            int slash = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
            string baseName = (slash >= 0 && slash + 1 < name.Length) ? name.Substring(slash + 1) : name;
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < baseName.Length; i++)
            {
                char c = baseName[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (c == invalid[j]) { bad = true; break; }
                }
                sb.Append(bad ? '_' : c);
            }
            string clean = sb.ToString().Trim('.', ' ');
            return string.IsNullOrEmpty(clean) ? "upload.bin" : clean;
        }

        private static string GetLocalLanIp()
        {
            try
            {
                IPHostEntry host = Dns.GetHostEntry(Dns.GetHostName());
                for (int i = 0; i < host.AddressList.Length; i++)
                {
                    IPAddress ip = host.AddressList[i];
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    {
                        return ip.ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate { HandleClient(client); });
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 10000;
                    client.SendTimeout = 10000;
                    NetworkStream stream = client.GetStream();
                    MemoryStream headerBuf = new MemoryStream();
                    byte[] one = new byte[1];
                    int match = 0;
                    while (headerBuf.Length < 16384)
                    {
                        int n = stream.Read(one, 0, 1);
                        if (n <= 0) return;
                        byte b = one[0];
                        headerBuf.WriteByte(b);
                        if ((match == 0 && b == '\r') || (match == 1 && b == '\n') || (match == 2 && b == '\r') || (match == 3 && b == '\n'))
                        {
                            match++;
                            if (match == 4) break;
                        }
                        else
                        {
                            match = (b == '\r') ? 1 : 0;
                        }
                    }

                    string headerText = Encoding.ASCII.GetString(headerBuf.ToArray());
                    string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;
                    string[] req = lines[0].Split(' ');
                    if (req.Length < 2) return;
                    string method = req[0].ToUpperInvariant();
                    string rawTarget = req[1];
                    string path = rawTarget;
                    string query = "";
                    int qIdx = rawTarget.IndexOf('?');
                    if (qIdx >= 0)
                    {
                        path = rawTarget.Substring(0, qIdx);
                        query = rawTarget.Substring(qIdx + 1);
                    }

                    int contentLength = 0;
                    string providedPin = GetQueryParam(query, "pin");
                    string fileNameHeader = "";
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int col = lines[i].IndexOf(':');
                        if (col <= 0) continue;
                        string k = lines[i].Substring(0, col).Trim().ToLowerInvariant();
                        string v = lines[i].Substring(col + 1).Trim();
                        if (k == "content-length") int.TryParse(v, out contentLength);
                        else if (k == "x-notch-pin") providedPin = v;
                        else if (k == "x-file-name") fileNameHeader = Uri.UnescapeDataString(v);
                    }

                    if (method == "GET" && path == "/")
                    {
                        SendResponse(stream, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(BuildMobileHtml()));
                        return;
                    }

                    if (!ConstantTimeEquals(providedPin, Pin))
                    {
                        SendResponse(stream, "403 Forbidden", "application/json", Encoding.UTF8.GetBytes("{\"error\":\"Invalid PIN\"}"));
                        return;
                    }

                    if (method == "GET" && path == "/files")
                    {
                        List<ShelfFileItem> items = _getShelf();
                        List<object> outList = new List<object>();
                        for (int i = 0; i < items.Count; i++)
                        {
                            if (File.Exists(items[i].FilePath))
                            {
                                Dictionary<string, object> o = new Dictionary<string, object>();
                                o["index"] = i;
                                o["name"] = Path.GetFileName(items[i].FilePath);
                                outList.Add(o);
                            }
                        }
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        SendResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(ser.Serialize(outList)));
                        return;
                    }

                    if (method == "GET" && path == "/download")
                    {
                        int idx;
                        if (!int.TryParse(GetQueryParam(query, "idx"), out idx))
                        {
                            SendResponse(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("Invalid index"));
                            return;
                        }
                        List<ShelfFileItem> items = _getShelf();
                        if (idx < 0 || idx >= items.Count || !File.Exists(items[idx].FilePath))
                        {
                            SendResponse(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("File not found"));
                            return;
                        }
                        string fp = items[idx].FilePath;
                        byte[] bytes = File.ReadAllBytes(fp);
                        string dlName = SanitizeFileName(Path.GetFileName(fp));
                        SendResponse(stream, "200 OK", "application/octet-stream", bytes, "Content-Disposition: attachment; filename=\"" + dlName + "\"\r\n");
                        return;
                    }

                    if (method == "POST" && path == "/upload")
                    {
                        if (contentLength <= 0 || contentLength > MaxUploadBytes)
                        {
                            SendResponse(stream, "413 Payload Too Large", "application/json", Encoding.UTF8.GetBytes("{\"error\":\"File empty or exceeds 50 MB limit\"}"));
                            return;
                        }
                        byte[] body = new byte[contentLength];
                        int read = 0;
                        while (read < contentLength)
                        {
                            int n = stream.Read(body, read, contentLength - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        if (read != contentLength)
                        {
                            SendResponse(stream, "400 Bad Request", "application/json", Encoding.UTF8.GetBytes("{\"error\":\"Incomplete upload\"}"));
                            return;
                        }
                        string safeName = SanitizeFileName(fileNameHeader);
                        string dest = Path.Combine(_uploadDir, safeName);
                        if (File.Exists(dest))
                        {
                            string stem = Path.GetFileNameWithoutExtension(safeName);
                            string ext = Path.GetExtension(safeName);
                            dest = Path.Combine(_uploadDir, stem + "-" + DateTime.Now.ToString("HHmmssfff") + ext);
                        }
                        File.WriteAllBytes(dest, body);
                        if (_onFileReceived != null) _onFileReceived(dest);
                        SendResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes("{\"ok\":true,\"name\":\"" + safeName.Replace("\"", "") + "\"}"));
                        return;
                    }

                    SendResponse(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"));
                }
                catch { }
            }
        }

        private static string GetQueryParam(string query, string key)
        {
            if (string.IsNullOrEmpty(query)) return "";
            string[] parts = query.Split('&');
            for (int i = 0; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = Uri.UnescapeDataString(parts[i].Substring(0, eq));
                if (k.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(parts[i].Substring(eq + 1));
            }
            return "";
        }

        private static void SendResponse(NetworkStream stream, string status, string contentType, byte[] body, string extraHeaders = "")
        {
            string head = "HTTP/1.1 " + status + "\r\n" +
                          "Content-Type: " + contentType + "\r\n" +
                          "Content-Length: " + body.Length + "\r\n" +
                          "X-Content-Type-Options: nosniff\r\n" +
                          extraHeaders +
                          "Connection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(head);
            stream.Write(hb, 0, hb.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string BuildMobileHtml()
        {
            return "<!doctype html><html><head><meta name=viewport content='width=device-width,initial-scale=1'>" +
                   "<title>NotchDesk LAN Transfer</title>" +
                   "<style>body{font-family:system-ui,sans-serif;background:#11141a;color:#eef2f7;padding:20px;max-width:480px;margin:auto}" +
                   "input,button{width:100%;padding:12px;margin:8px 0;border-radius:10px;border:1px solid #2c3545;background:#1a202c;color:#fff;font-size:15px;box-sizing:border-box}" +
                   "button{background:#0284c7;border:none;font-weight:600}a{color:#38bdf8;display:block;padding:8px 0}</style></head>" +
                   "<body><h2>NotchDesk Local Transfer</h2><p style='color:#94a3b8;font-size:13px'>Direct local Wi-Fi transfer only. Nothing is uploaded to the cloud. Enter the 6-digit PIN shown on your PC.</p>" +
                   "<input id=pin placeholder='6-digit PIN' inputmode=numeric maxlength=6>" +
                   "<input id=file type=file><button onclick=up()>Send File to PC</button><div id=msg></div>" +
                   "<hr style='border-color:#232b38'><button onclick=list() style='background:#334155'>Load PC Shelf Files</button><div id=fl></div>" +
                   "<script>async function up(){const f=document.getElementById('file').files[0];const p=document.getElementById('pin').value.trim();" +
                   "if(!f||!p){msg.textContent='Pick a file and enter PIN';return;}msg.textContent='Sending...';" +
                   "const r=await fetch('/upload',{method:'POST',headers:{'X-Notch-Pin':p,'X-File-Name':encodeURIComponent(f.name)},body:f});" +
                   "msg.textContent=r.ok?'Sent! Check PC file shelf.':'Failed: '+await r.text();}" +
                   "async function list(){const p=document.getElementById('pin').value.trim();" +
                   "const r=await fetch('/files?pin='+encodeURIComponent(p));if(!r.ok){fl.textContent='Invalid PIN';return;}" +
                   "const d=await r.json();fl.innerHTML='';if(!d.length){fl.textContent='Shelf empty';return;}" +
                   "d.forEach(x=>{const a=document.createElement('a');a.href='/download?idx='+encodeURIComponent(x.index)+'&pin='+encodeURIComponent(p);a.textContent=x.name;fl.appendChild(a);});}</script></body></html>";
        }
    }

    // Optional local-only reader for AI coding tool usage folders. Never sends data or asks for API keys.
    public static class AiUsageScanner
    {
        public static List<AiUsageEntry> ScanLocal()
        {
            List<AiUsageEntry> results = new List<AiUsageEntry>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            results.Add(ScanDir("Claude Code (~/.claude)", Path.Combine(home, ".claude")));
            results.Add(ScanDir("Codex (~/.codex)", Path.Combine(home, ".codex")));
            results.Add(ScanDir("Gemini CLI / AGY (~/.gemini)", Path.Combine(home, ".gemini")));
            results.Add(ScanDir("Cursor (~/.cursor)", Path.Combine(home, ".cursor")));
            return results;
        }

        public static AiUsageEntry ScanDir(string label, string dirPath)
        {
            AiUsageEntry e = new AiUsageEntry();
            e.ToolName = label;
            e.PathChecked = dirPath;
            if (!Directory.Exists(dirPath))
            {
                e.Found = false;
                e.Summary = "Local folder not found";
                return e;
            }
            e.Found = true;
            try
            {
                int files = 0;
                long bytes = 0;
                int jsonLogs = 0;
                Stack<string> dirs = new Stack<string>();
                dirs.Push(dirPath);
                int visitedDirs = 0;
                while (dirs.Count > 0 && visitedDirs < 60 && files < 500)
                {
                    string cur = dirs.Pop();
                    visitedDirs++;
                    string[] list;
                    try { list = Directory.GetFiles(cur); } catch { continue; }
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (files >= 500) break;
                        try
                        {
                            FileInfo fi = new FileInfo(list[i]);
                            string ext = fi.Extension.ToLowerInvariant();
                            if (ext == ".json" || ext == ".jsonl" || ext == ".log" || ext == ".db" || ext == ".sqlite")
                            {
                                files++;
                                bytes += fi.Length;
                                if (ext == ".json" || ext == ".jsonl")
                                {
                                    jsonLogs++;
                                    if (!e.HasLimitPercent && ext == ".json" && fi.Length > 0 && fi.Length <= 262144)
                                    {
                                        double pct;
                                        string lbl;
                                        if (TryExtractLocalLimitPercent(list[i], out pct, out lbl))
                                        {
                                            e.HasLimitPercent = true;
                                            e.LimitPercent = Math.Max(0, Math.Min(100, pct));
                                            e.LimitLabel = lbl;
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                    try
                    {
                        string[] sub = Directory.GetDirectories(cur);
                        for (int i = 0; i < sub.Length; i++)
                        {
                            string name = Path.GetFileName(sub[i]).ToLowerInvariant();
                            if (name != "node_modules" && name != "cache" && name != "extensions")
                                dirs.Push(sub[i]);
                        }
                    }
                    catch { }
                }
                e.FileCount = files;
                e.TotalBytes = bytes;
                double mb = bytes / (1024.0 * 1024.0);
                e.Summary = files > 0
                    ? string.Format("{0} local data/log files ({1} JSON/JSONL, {2:0.00} MB)", files, jsonLogs, mb)
                    : "Folder exists, no usage log files detected";
            }
            catch (Exception ex)
            {
                e.Summary = "Could not scan: " + ex.Message;
            }
            return e;
        }

        private static bool TryExtractLocalLimitPercent(string jsonPath, out double percent, out string label)
        {
            percent = 0;
            label = "";
            try
            {
                string raw = File.ReadAllText(jsonPath, Encoding.UTF8);
                if (raw.IndexOf("limit", StringComparison.OrdinalIgnoreCase) < 0 &&
                    raw.IndexOf("quota", StringComparison.OrdinalIgnoreCase) < 0 &&
                    raw.IndexOf("percent", StringComparison.OrdinalIgnoreCase) < 0 &&
                    raw.IndexOf("utilization", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                object root = ser.DeserializeObject(raw);
                Dictionary<string, object> dict = root as Dictionary<string, object>;
                if (dict == null) return false;
                return FindLimitInDict(dict, Path.GetFileName(jsonPath), 0, out percent, out label);
            }
            catch
            {
                return false;
            }
        }

        private static bool FindLimitInDict(Dictionary<string, object> d, string sourceName, int depth, out double percent, out string label)
        {
            percent = 0;
            label = "";
            if (d == null || depth > 4) return false;

            double used = -1, limit = -1;
            foreach (KeyValuePair<string, object> kv in d)
            {
                string k = (kv.Key ?? "").ToLowerInvariant();
                double num;
                if (TryToDouble(kv.Value, out num))
                {
                    if ((k == "usage_percent" || k == "used_percent" || k == "utilization" || k == "quota_percent") && num >= 0 && num <= 100)
                    {
                        percent = num;
                        label = string.Format("{0:0}% used (from {1})", percent, sourceName);
                        return true;
                    }
                    if (k == "used" || k == "usage" || k == "requests_used" || k == "tokens_used") used = num;
                    if (k == "limit" || k == "quota" || k == "max" || k == "requests_limit" || k == "tokens_limit") limit = num;
                }
            }
            if (used >= 0 && limit > 0)
            {
                percent = Math.Max(0, Math.Min(100, used * 100.0 / limit));
                label = string.Format(CultureInfo.InvariantCulture, "{0:0.##} / {1:0.##} ({2:0}% from {3})", used, limit, percent, sourceName);
                return true;
            }
            foreach (KeyValuePair<string, object> kv in d)
            {
                Dictionary<string, object> child = kv.Value as Dictionary<string, object>;
                if (child != null && FindLimitInDict(child, sourceName, depth + 1, out percent, out label))
                    return true;
            }
            return false;
        }

        private static bool TryToDouble(object o, out double val)
        {
            val = 0;
            if (o == null || o is bool || o is string) return false;
            try
            {
                val = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                return !double.IsNaN(val) && !double.IsInfinity(val);
            }
            catch { return false; }
        }
    }

    public static class BuddyGreeting
    {
        public static string GetGreeting(DateTime localNow, string userName)
        {
            int h = localNow.Hour;
            string prefix;
            if (h >= 5 && h < 12) prefix = "Good morning";
            else if (h >= 12 && h < 17) prefix = "Good afternoon";
            else if (h >= 17 && h < 21) prefix = "Good evening";
            else prefix = "Good night";

            string clean = (userName ?? "").Trim();
            return string.IsNullOrEmpty(clean) ? (prefix + "!") : (prefix + ", " + clean + "!");
        }
    }

    public static class LrcParser
    {
        private static readonly Regex TagRegex = new Regex(@"\[(\d{1,2}):(\d{2})(?:[\.:](\d{1,3}))?\]", RegexOptions.Compiled);

        public static List<LyricLine> Parse(string lrcText)
        {
            List<LyricLine> list = new List<LyricLine>();
            if (string.IsNullOrEmpty(lrcText)) return list;
            string[] lines = lrcText.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                MatchCollection matches = TagRegex.Matches(raw);
                if (matches.Count == 0) continue;
                string text = TagRegex.Replace(raw, "").Trim();
                if (text.Length == 0) continue;
                for (int m = 0; m < matches.Count; m++)
                {
                    Match mt = matches[m];
                    int min, sec;
                    if (!int.TryParse(mt.Groups[1].Value, out min)) continue;
                    if (!int.TryParse(mt.Groups[2].Value, out sec)) continue;
                    double frac = 0;
                    if (mt.Groups[3].Success)
                    {
                        string fs = mt.Groups[3].Value;
                        int fv;
                        if (int.TryParse(fs, out fv))
                        {
                            frac = fs.Length == 1 ? fv / 10.0 : (fs.Length == 2 ? fv / 100.0 : fv / 1000.0);
                        }
                    }
                    list.Add(new LyricLine(min * 60 + sec + frac, text));
                }
            }
            list.Sort(delegate(LyricLine a, LyricLine b) { return a.TimeSeconds.CompareTo(b.TimeSeconds); });
            return list;
        }

        public static int FindActiveIndex(List<LyricLine> lines, double positionSeconds)
        {
            if (lines == null || lines.Count == 0) return -1;
            int idx = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].TimeSeconds <= positionSeconds + 0.15) idx = i;
                else break;
            }
            return idx;
        }

        private static readonly Regex NoiseBrackets = new Regex(@"\s*[\(\[](?:official\s*(?:music\s*)?(?:video|audio|lyric(?:s)?(?:\s*video)?|visualizer|hd|4k)|lyric(?:s)?(?:\s*video)?|audio|visualizer|hd|4k|explicit|clean|remaster(?:ed)?(?:\s*\d{4})?)[\)\]]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex NoiseTail = new Regex(@"\s*[\|\-]\s*(?:youtube|youtube\s*music|spotify|soundcloud|apple\s*music|official\s*(?:video|audio))\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string CleanTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return "";
            string t = NoiseBrackets.Replace(title, "");
            t = NoiseTail.Replace(t, "");
            return t.Trim();
        }

        public static string CleanArtist(string artist)
        {
            if (string.IsNullOrEmpty(artist)) return "";
            string a = artist.Trim();
            if (a.EndsWith("- Topic", StringComparison.OrdinalIgnoreCase))
                a = a.Substring(0, a.Length - 7).Trim();
            a = NoiseTail.Replace(a, "");
            return a.Trim();
        }

        public static void NormalizeQuery(string rawTitle, string rawArtist, out string title, out string artist)
        {
            title = CleanTitle(rawTitle);
            artist = CleanArtist(rawArtist);
            if (string.IsNullOrEmpty(artist))
            {
                int sep = title.IndexOf(" - ", StringComparison.Ordinal);
                if (sep > 0 && sep + 3 < title.Length)
                {
                    artist = CleanArtist(title.Substring(0, sep));
                    title = CleanTitle(title.Substring(sep + 3));
                }
            }
        }
    }

    public static class DownloadsMonitor
    {
        private static readonly string[] PartialExts = new string[] { ".crdownload", ".part", ".opdownload", ".download", ".tmp" };

        public static DownloadEntry GetCurrentOrLatest(string customDir)
        {
            try
            {
                string dir = customDir;
                if (string.IsNullOrEmpty(dir))
                {
                    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    dir = Path.Combine(home, "Downloads");
                }
                if (!Directory.Exists(dir)) return null;

                FileInfo bestPartial = null;
                FileInfo bestDone = null;
                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(files[i]);
                        if ((fi.Attributes & FileAttributes.Hidden) == FileAttributes.Hidden ||
                            (fi.Attributes & FileAttributes.System) == FileAttributes.System)
                            continue;
                        string name = fi.Name;
                        if (string.Equals(name, "desktop.ini", StringComparison.OrdinalIgnoreCase) || name.StartsWith("~$"))
                            continue;

                        string ext = fi.Extension.ToLowerInvariant();
                        bool isPartial = false;
                        for (int j = 0; j < PartialExts.Length; j++)
                        {
                            if (ext == PartialExts[j]) { isPartial = true; break; }
                        }
                        if (isPartial)
                        {
                            if (bestPartial == null || fi.LastWriteTimeUtc > bestPartial.LastWriteTimeUtc)
                                bestPartial = fi;
                        }
                        else
                        {
                            if (bestDone == null || fi.LastWriteTimeUtc > bestDone.LastWriteTimeUtc)
                                bestDone = fi;
                        }
                    }
                    catch { }
                }

                FileInfo pick = (bestPartial != null && (DateTime.UtcNow - bestPartial.LastWriteTimeUtc).TotalMinutes < 30)
                    ? bestPartial
                    : bestDone;
                if (pick == null) return null;

                return new DownloadEntry
                {
                    FilePath = pick.FullName,
                    FileName = pick.Name,
                    SizeBytes = pick.Length,
                    IsInProgress = (pick == bestPartial),
                    ModifiedLocal = pick.LastWriteTime
                };
            }
            catch
            {
                return null;
            }
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return string.Format("{0:0.0} KB", bytes / 1024.0);
            if (bytes < 1024L * 1024L * 1024L) return string.Format("{0:0.0} MB", bytes / (1024.0 * 1024.0));
            return string.Format("{0:0.00} GB", bytes / (1024.0 * 1024.0 * 1024.0));
        }
    }

    // Optional internet clients — ONLY invoked when user explicitly enables & triggers them.
    public static class NetworkClients
    {
        private static void EnsureTls12()
        {
            try
            {
                // TLS 1.2 (3072) on .NET 4.5+; ignored safely on older frameworks.
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch { }
        }

        private static string HttpGet(string url, Dictionary<string, string> headers, int timeoutMs)
        {
            EnsureTls12();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "NotchDesk/1.0 (Windows Desktop Local App)";
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                {
                    req.Headers[kv.Key] = kv.Value;
                }
            }
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        public static WeatherSnapshot FetchWeather(string cityQuery, out string error)
        {
            error = "";
            WeatherSnapshot ws = new WeatherSnapshot();
            try
            {
                if (string.IsNullOrEmpty(cityQuery) || cityQuery.Trim().Length == 0)
                {
                    error = "Enter a city name first.";
                    return ws;
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string geoUrl = "https://geocoding-api.open-meteo.com/v1/search?name=" + Uri.EscapeDataString(cityQuery.Trim()) + "&count=1&format=json";
                string geoRaw = HttpGet(geoUrl, null, 8000);
                Dictionary<string, object> geo = ser.Deserialize<Dictionary<string, object>>(geoRaw);
                if (geo == null || !geo.ContainsKey("results"))
                {
                    error = "City not found.";
                    return ws;
                }
                System.Collections.ArrayList results = geo["results"] as System.Collections.ArrayList;
                if (results == null || results.Count == 0)
                {
                    error = "City not found.";
                    return ws;
                }
                Dictionary<string, object> first = results[0] as Dictionary<string, object>;
                double lat = Convert.ToDouble(first["latitude"], CultureInfo.InvariantCulture);
                double lon = Convert.ToDouble(first["longitude"], CultureInfo.InvariantCulture);
                string name = first.ContainsKey("name") ? Convert.ToString(first["name"]) : cityQuery;
                string country = first.ContainsKey("country") ? Convert.ToString(first["country"]) : "";
                ws.LocationLabel = string.IsNullOrEmpty(country) ? name : (name + ", " + country);

                string wUrl = string.Format(CultureInfo.InvariantCulture,
                    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=4",
                    lat, lon);
                string wRaw = HttpGet(wUrl, null, 8000);
                Dictionary<string, object> w = ser.Deserialize<Dictionary<string, object>>(wRaw);
                Dictionary<string, object> cur = w["current"] as Dictionary<string, object>;
                ws.TempC = Convert.ToDouble(cur["temperature_2m"], CultureInfo.InvariantCulture);
                ws.FeelsLikeC = Convert.ToDouble(cur["apparent_temperature"], CultureInfo.InvariantCulture);
                ws.Humidity = Convert.ToInt32(cur["relative_humidity_2m"], CultureInfo.InvariantCulture);
                ws.WindKmh = Convert.ToDouble(cur["wind_speed_10m"], CultureInfo.InvariantCulture);
                ws.Condition = WmoCodeText(Convert.ToInt32(cur["weather_code"], CultureInfo.InvariantCulture));
                ws.UpdatedLocal = DateTime.Now;
                ws.Available = true;

                if (w.ContainsKey("daily"))
                {
                    Dictionary<string, object> daily = w["daily"] as Dictionary<string, object>;
                    System.Collections.ArrayList dates = daily["time"] as System.Collections.ArrayList;
                    System.Collections.ArrayList highs = daily["temperature_2m_max"] as System.Collections.ArrayList;
                    System.Collections.ArrayList lows = daily["temperature_2m_min"] as System.Collections.ArrayList;
                    System.Collections.ArrayList codes = daily["weather_code"] as System.Collections.ArrayList;
                    for (int i = 0; i < dates.Count && i < 4; i++)
                    {
                        WeatherDay d = new WeatherDay();
                        DateTime dt;
                        d.DayLabel = DateTime.TryParse(Convert.ToString(dates[i]), out dt) ? dt.ToString("ddd") : Convert.ToString(dates[i]);
                        d.HighC = Convert.ToDouble(highs[i], CultureInfo.InvariantCulture);
                        d.LowC = Convert.ToDouble(lows[i], CultureInfo.InvariantCulture);
                        d.Condition = WmoCodeText(Convert.ToInt32(codes[i], CultureInfo.InvariantCulture));
                        ws.Forecast.Add(d);
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return ws;
        }

        private static string WmoCodeText(int code)
        {
            if (code == 0) return "Clear";
            if (code <= 3) return "Cloudy";
            if (code == 45 || code == 48) return "Fog";
            if (code >= 51 && code <= 67) return "Rain";
            if (code >= 71 && code <= 77) return "Snow";
            if (code >= 80 && code <= 82) return "Showers";
            if (code >= 95) return "Thunderstorm";
            return "Mixed";
        }

        public static Dictionary<string, double> FetchCurrencyRatesFromUsd(out string error)
        {
            error = "";
            Dictionary<string, double> map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string raw = HttpGet("https://api.frankfurter.app/latest?from=USD&to=EUR,GBP,INR,JPY,CAD,AUD,CHF", null, 8000);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(raw);
                Dictionary<string, object> rates = root["rates"] as Dictionary<string, object>;
                map["USD"] = 1.0;
                foreach (KeyValuePair<string, object> kv in rates)
                {
                    map[kv.Key] = Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return map;
        }

        public static List<CalendarEventItem> FetchIcsEvents(string url, out string error)
        {
            error = "";
            List<CalendarEventItem> list = new List<CalendarEventItem>();
            if (string.IsNullOrEmpty(url) || (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            {
                error = "Enter a valid http(s) .ics URL.";
                return list;
            }
            try
            {
                string raw = HttpGet(url.Trim(), null, 8000);
                string[] lines = raw.Replace("\r\n ", "").Replace("\n ", "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                CalendarEventItem cur = null;
                for (int i = 0; i < lines.Length; i++)
                {
                    string l = lines[i];
                    if (l == "BEGIN:VEVENT") cur = new CalendarEventItem { Source = "ics" };
                    else if (l == "END:VEVENT" && cur != null)
                    {
                        if (!string.IsNullOrEmpty(cur.Title)) list.Add(cur);
                        cur = null;
                    }
                    else if (cur != null)
                    {
                        if (l.StartsWith("SUMMARY:")) cur.Title = l.Substring(8).Trim();
                        else if (l.StartsWith("DTSTART"))
                        {
                            int col = l.IndexOf(':');
                            if (col > 0)
                            {
                                string v = l.Substring(col + 1).Trim();
                                if (v.Length >= 8)
                                    cur.DateIso = v.Substring(0, 4) + "-" + v.Substring(4, 2) + "-" + v.Substring(6, 2);
                                if (v.Length >= 13 && v[8] == 'T')
                                    cur.TimeText = v.Substring(9, 2) + ":" + v.Substring(11, 2);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            return list;
        }

        public static List<LyricLine> FetchSyncedLyrics(string title, string artist, double durationSeconds, out string error)
        {
            error = "";
            List<LyricLine> empty = new List<LyricLine>();
            string qTitle, qArtist;
            LrcParser.NormalizeQuery(title, artist, out qTitle, out qArtist);
            if (string.IsNullOrEmpty(qTitle)) { error = "Lyrics unavailable"; return empty; }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            // 1. Try exact match (/api/get)
            try
            {
                StringBuilder url = new StringBuilder("https://lrclib.net/api/get?track_name=");
                url.Append(Uri.EscapeDataString(qTitle));
                if (!string.IsNullOrEmpty(qArtist))
                    url.Append("&artist_name=").Append(Uri.EscapeDataString(qArtist));
                if (durationSeconds > 1)
                    url.Append("&duration=").Append(((int)Math.Round(durationSeconds)).ToString(CultureInfo.InvariantCulture));

                string raw = HttpGet(url.ToString(), null, 6000);
                Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(raw);
                List<LyricLine> parsed = ExtractSyncedFromObj(obj);
                if (parsed.Count > 0) return parsed;
            }
            catch { }

            // 2. Fall back to fuzzy search (/api/search) choosing best synced match closest in duration
            try
            {
                StringBuilder sUrl = new StringBuilder("https://lrclib.net/api/search?track_name=");
                sUrl.Append(Uri.EscapeDataString(qTitle));
                if (!string.IsNullOrEmpty(qArtist))
                    sUrl.Append("&artist_name=").Append(Uri.EscapeDataString(qArtist));

                string raw = HttpGet(sUrl.ToString(), null, 7000);
                System.Collections.ArrayList arr = ser.Deserialize<System.Collections.ArrayList>(raw);
                if (arr != null && arr.Count > 0)
                {
                    Dictionary<string, object> best = null;
                    double bestDiff = double.MaxValue;
                    for (int i = 0; i < arr.Count; i++)
                    {
                        Dictionary<string, object> cand = arr[i] as Dictionary<string, object>;
                        if (cand == null) continue;
                        string synced = cand.ContainsKey("syncedLyrics") && cand["syncedLyrics"] != null ? Convert.ToString(cand["syncedLyrics"]) : "";
                        if (string.IsNullOrEmpty(synced)) continue;
                        double diff = 0;
                        if (durationSeconds > 1 && cand.ContainsKey("duration") && cand["duration"] != null)
                        {
                            double cd;
                            if (double.TryParse(Convert.ToString(cand["duration"], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out cd))
                                diff = Math.Abs(cd - durationSeconds);
                        }
                        if (best == null || diff < bestDiff)
                        {
                            best = cand;
                            bestDiff = diff;
                        }
                    }
                    if (best != null)
                    {
                        List<LyricLine> parsed = ExtractSyncedFromObj(best);
                        if (parsed.Count > 0) return parsed;
                    }
                }
            }
            catch { }

            error = "Lyrics unavailable";
            return empty;
        }

        private static List<LyricLine> ExtractSyncedFromObj(Dictionary<string, object> obj)
        {
            if (obj == null || !obj.ContainsKey("syncedLyrics") || obj["syncedLyrics"] == null)
                return new List<LyricLine>();
            string synced = Convert.ToString(obj["syncedLyrics"]);
            return string.IsNullOrEmpty(synced) ? new List<LyricLine>() : LrcParser.Parse(synced);
        }

        public static string FetchConnectorMetric(ConnectorConfig cfg, out string error)
        {
            error = "";
            if (cfg == null || !cfg.Enabled)
            {
                error = "Connector is disabled.";
                return "";
            }
            string token = SecretProtector.Unprotect(cfg.ProtectedToken);
            if (string.IsNullOrEmpty(token))
            {
                error = "No API token saved for this connector.";
                return "";
            }
            try
            {
                Dictionary<string, string> headers = new Dictionary<string, string>();
                string id = (cfg.Id ?? "").ToLowerInvariant();
                string url = (cfg.EndpointUrl ?? "").Trim();

                if (id == "plausible")
                {
                    if (string.IsNullOrEmpty(cfg.SiteId)) { error = "Site ID is required."; return ""; }
                    if (string.IsNullOrEmpty(url)) url = "https://plausible.io/api/v1/stats/realtime/visitors?site_id=" + Uri.EscapeDataString(cfg.SiteId);
                    headers["Authorization"] = "Bearer " + token;
                    string raw = HttpGet(url, headers, 8000);
                    return raw.Trim() + " active visitors";
                }
                if (id == "datafast")
                {
                    if (string.IsNullOrEmpty(url)) { error = "Enter your DataFast API endpoint URL."; return ""; }
                    headers["Authorization"] = "Bearer " + token;
                    string raw = HttpGet(url, headers, 8000);
                    return raw.Length > 120 ? raw.Substring(0, 120) + "..." : raw;
                }
                if (id == "stripe")
                {
                    headers["Authorization"] = "Bearer " + token;
                    string raw = HttpGet(string.IsNullOrEmpty(url) ? "https://api.stripe.com/v1/balance" : url, headers, 8000);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(raw);
                    if (obj != null && obj.ContainsKey("available"))
                    {
                        System.Collections.ArrayList arr = obj["available"] as System.Collections.ArrayList;
                        if (arr != null && arr.Count > 0)
                        {
                            Dictionary<string, object> first = arr[0] as Dictionary<string, object>;
                            double amt = Convert.ToDouble(first["amount"], CultureInfo.InvariantCulture) / 100.0;
                            string cur = Convert.ToString(first["currency"]).ToUpperInvariant();
                            return string.Format(CultureInfo.InvariantCulture, "Available: {0:0.00} {1}", amt, cur);
                        }
                    }
                    return "Balance fetched";
                }
                if (id == "gumroad")
                {
                    string gUrl = string.IsNullOrEmpty(url) ? ("https://api.gumroad.com/v2/sales?access_token=" + Uri.EscapeDataString(token)) : url;
                    string raw = HttpGet(gUrl, null, 8000);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(raw);
                    if (obj != null && obj.ContainsKey("sales"))
                    {
                        System.Collections.ArrayList sales = obj["sales"] as System.Collections.ArrayList;
                        return (sales != null ? sales.Count : 0) + " recent sales fetched";
                    }
                    return "Sales data fetched";
                }
                error = "Unsupported connector.";
                return "";
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return "";
            }
        }
    }

    // Persistent Win10+ SMTC media worker: fast polling, artwork extraction, live timeline + seek, graceful fallback.
    public static class MediaTracker
    {
        private static readonly object _procLock = new object();
        private static Process _worker;
        private static StreamWriter _stdin;
        private static StreamReader _stdout;
        private static int _pollBusy;

        private const string WorkerScript =
            "try { Add-Type -AssemblyName System.Runtime.WindowsRuntime; " +
            "$asTaskG = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]; " +
            "$asTaskAct = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]; " +
            "Function Await($op,$rt){ $t=$asTaskG.MakeGenericMethod($rt).Invoke($null,@($op)); $t.Wait(2000)|Out-Null; return $t.Result }; " +
            "Function PickSession($m){ $all=$m.GetSessions(); foreach($x in $all){ try{ if($x.GetPlaybackInfo().PlaybackStatus -eq 'Playing'){ return $x } }catch{} }; $c=$m.GetCurrentSession(); if($null -ne $c){ return $c }; foreach($x in $all){ return $x }; return $null }; " +
            "$mgr = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager,Windows.Media.Control,ContentType=WindowsRuntime]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]); " +
            "[Console]::Out.WriteLine('READY'); [Console]::Out.Flush(); " +
            "while(($cmd=[Console]::In.ReadLine()) -ne $null){ " +
            "if($cmd -eq 'EXIT'){ break }; " +
            "try { " +
            "$s = PickSession $mgr; " +
            "if($null -eq $s){ [Console]::Out.WriteLine('NONE'); [Console]::Out.Flush(); continue }; " +
            "if($cmd -eq 'POLL'){ " +
            "$info = Await ($s.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties]); " +
            "$pb = $s.GetPlaybackInfo(); $tl = $s.GetTimelineProperties(); " +
            "$dur = [Math]::Max(0, ($tl.EndTime - $tl.StartTime).TotalSeconds); " +
            "$pos = [Math]::Max(0, ($tl.Position - $tl.StartTime).TotalSeconds); " +
            "if($pb.PlaybackStatus -eq 'Playing' -and $tl.LastUpdatedTime.Year -gt 1970){ $pos = $pos + ([DateTimeOffset]::UtcNow - $tl.LastUpdatedTime).TotalSeconds }; " +
            "if($dur -gt 0 -and $pos -gt $dur){ $pos = $dur }; " +
            "$t = ($info.Title -replace '[|\\r\\n]',' '); $a = ($info.Artist -replace '[|\\r\\n]',' '); $al = ($info.AlbumTitle -replace '[|\\r\\n]',' '); " +
            "$pStr = $pos.ToString('0.0', [System.Globalization.CultureInfo]::InvariantCulture); $dStr = $dur.ToString('0.0', [System.Globalization.CultureInfo]::InvariantCulture); " +
            "$hasArt = if($null -ne $info.Thumbnail){ '1' } else { '0' }; " +
            "[Console]::Out.WriteLine('OK|' + $t + '|' + $a + '|' + $pb.PlaybackStatus + '|' + $pStr + '|' + $dStr + '|' + $al + '|' + $hasArt); " +
            "} elseif($cmd -eq 'ART'){ " +
            "$info = Await ($s.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties]); " +
            "if($null -eq $info.Thumbnail){ [Console]::Out.WriteLine('NOART'); } else { " +
            "$st = Await ($info.Thumbnail.OpenReadAsync()) ([Windows.Storage.Streams.IRandomAccessStreamWithContentType]); " +
            "$net = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($st); " +
            "$ms = New-Object System.IO.MemoryStream; $net.CopyTo($ms); $bytes = $ms.ToArray(); $net.Dispose(); $ms.Dispose(); " +
            "if($bytes.Length -gt 0 -and $bytes.Length -le 450000){ [Console]::Out.WriteLine('ART|' + [Convert]::ToBase64String($bytes)) } else { [Console]::Out.WriteLine('NOART') } } " +
            "} elseif($cmd -eq 'PLAYPAUSE'){ Await ($s.TryTogglePlayPauseAsync()) ([bool]) | Out-Null; [Console]::Out.WriteLine('ACK') " +
            "} elseif($cmd -eq 'NEXT'){ Await ($s.TrySkipNextAsync()) ([bool]) | Out-Null; [Console]::Out.WriteLine('ACK') " +
            "} elseif($cmd -eq 'PREV'){ Await ($s.TrySkipPreviousAsync()) ([bool]) | Out-Null; [Console]::Out.WriteLine('ACK') " +
            "} elseif($cmd.StartsWith('SEEK ')){ " +
            "$sec = [double]::Parse($cmd.Substring(5), [System.Globalization.CultureInfo]::InvariantCulture); " +
            "$tl = $s.GetTimelineProperties(); $ticks = $tl.StartTime.Ticks + [long]($sec * 10000000); " +
            "Await ($s.TryChangePlaybackPositionAsync($ticks)) ([bool]) | Out-Null; [Console]::Out.WriteLine('ACK') " +
            "} else { [Console]::Out.WriteLine('ERR') } " +
            "} catch { [Console]::Out.WriteLine('ERR') }; [Console]::Out.Flush() } } catch { [Console]::Out.WriteLine('FATAL'); [Console]::Out.Flush() }";

        private static bool EnsureWorker()
        {
            if (Environment.OSVersion.Version.Major < 10) return false;
            try
            {
                if (_worker != null && !_worker.HasExited) return true;
                ShutdownInternal();
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + WorkerScript.Replace("\"", "\\\"") + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                _worker = Process.Start(psi);
                _stdin = _worker.StandardInput;
                _stdout = _worker.StandardOutput;
                string ready = _stdout.ReadLine();
                if (ready != "READY")
                {
                    ShutdownInternal();
                    return false;
                }
                return true;
            }
            catch
            {
                ShutdownInternal();
                return false;
            }
        }

        private static string SendRawLocked(string cmd)
        {
            if (!EnsureWorker()) return "UNAVAIL";
            try
            {
                _stdin.WriteLine(cmd);
                _stdin.Flush();
                string line = _stdout.ReadLine();
                return line ?? "ERR";
            }
            catch
            {
                ShutdownInternal();
                return "ERR";
            }
        }

        public static void PollAsync(bool enabled, bool fetchArtwork, Action<MediaSnapshot> callback)
        {
            if (!enabled)
            {
                MediaSnapshot off = new MediaSnapshot();
                off.Note = "Track metadata reading is off in Settings.";
                callback(off);
                return;
            }
            if (Environment.OSVersion.Version.Major < 10)
            {
                MediaSnapshot oldOs = new MediaSnapshot();
                oldOs.Note = "Track titles/artwork/seek need Windows 10+. Playback buttons still work.";
                callback(oldOs);
                return;
            }
            if (Interlocked.CompareExchange(ref _pollBusy, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                MediaSnapshot snap = new MediaSnapshot();
                try
                {
                    lock (_procLock)
                    {
                        string output = SendRawLocked("POLL");
                        if (output.StartsWith("OK|"))
                        {
                            string[] parts = output.Split('|');
                            snap.MetadataAvailable = true;
                            snap.Title = parts.Length > 1 ? parts[1].Trim() : "";
                            snap.Artist = parts.Length > 2 ? parts[2].Trim() : "";
                            snap.Status = parts.Length > 3 ? parts[3].Trim() : "";
                            double pos, dur;
                            if (parts.Length > 5 &&
                                double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out pos) &&
                                double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out dur) &&
                                dur > 0)
                            {
                                snap.HasTimeline = true;
                                snap.PositionSeconds = Math.Max(0, Math.Min(dur, pos));
                                snap.DurationSeconds = dur;
                                snap.SampledUtc = DateTime.UtcNow;
                            }
                            bool hasArt = parts.Length > 7 && parts[7].Trim() == "1";
                            if (fetchArtwork && hasArt)
                            {
                                string artLine = SendRawLocked("ART");
                                if (artLine.StartsWith("ART|"))
                                    snap.ArtworkBase64 = artLine.Substring(4).Trim();
                            }
                        }
                        else if (output == "NONE")
                        {
                            snap.Note = "Nothing currently playing.";
                        }
                        else
                        {
                            snap.Note = "Media metadata unavailable. Playback buttons still work.";
                        }
                    }
                }
                catch
                {
                    snap.Note = "Media metadata unavailable. Playback buttons still work.";
                }
                finally
                {
                    Interlocked.Exchange(ref _pollBusy, 0);
                }
                callback(snap);
            });
        }

        public static void SendCommandAsync(string smtcCmd, byte fallbackVk)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = false;
                if (Environment.OSVersion.Version.Major >= 10)
                {
                    lock (_procLock)
                    {
                        string resp = SendRawLocked(smtcCmd);
                        if (resp == "ACK") ok = true;
                    }
                }
                if (!ok && fallbackVk != 0)
                {
                    NativeApi.SendKeyTap(fallbackVk);
                }
            });
        }

        public static void SeekAsync(double targetSeconds)
        {
            if (Environment.OSVersion.Version.Major < 10) return;
            double clamped = Math.Max(0, targetSeconds);
            string cmd = "SEEK " + clamped.ToString("0.0", CultureInfo.InvariantCulture);
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (_procLock)
                {
                    SendRawLocked(cmd);
                }
            });
        }

        public static void Shutdown()
        {
            lock (_procLock)
            {
                ShutdownInternal();
            }
        }

        private static void ShutdownInternal()
        {
            try
            {
                if (_stdin != null) { _stdin.WriteLine("EXIT"); _stdin.Flush(); }
            }
            catch { }
            try { if (_worker != null && !_worker.HasExited) _worker.Kill(); } catch { }
            try { if (_worker != null) _worker.Dispose(); } catch { }
            _worker = null;
            _stdin = null;
            _stdout = null;
        }
    }

    // Optional Win10/11 UserNotificationListener bridge (honest degradation when unpackaged access is denied or on Win7/8).
    public static class WindowsNotificationBridge
    {
        private static int _busy;

        public static void PollAsync(bool enabled, Action<List<NotchNotificationItem>, string> callback)
        {
            if (!enabled) return;
            if (Environment.OSVersion.Version.Major < 10)
            {
                callback(new List<NotchNotificationItem>(), "Windows notification mirroring requires Windows 10+.");
                return;
            }
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<NotchNotificationItem> items = new List<NotchNotificationItem>();
                string status = "";
                try
                {
                    string script =
                        "try { Add-Type -AssemblyName System.Runtime.WindowsRuntime; " +
                        "$asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]; " +
                        "Function Await($op,$rt){ $t=$asTaskGeneric.MakeGenericMethod($rt).Invoke($null,@($op)); $t.Wait(2000)|Out-Null; return $t.Result }; " +
                        "$l = [Windows.UI.Notifications.Management.UserNotificationListener,Windows.UI.Notifications.Management,ContentType=WindowsRuntime]::Current; " +
                        "$acc = Await ($l.RequestAccessAsync()) ([Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus]); " +
                        "if($acc -ne 'Allowed'){ Write-Output ('DENIED|' + $acc); exit }; " +
                        "$list = Await ($l.GetNotificationsAsync([Windows.UI.Notifications.NotificationKinds]::Toast)) ([System.Collections.Generic.IReadOnlyList[Windows.UI.Notifications.UserNotification]]); " +
                        "foreach($n in ($list | Select-Object -Last 5)){ " +
                        "$app = $n.AppInfo.DisplayInfo.DisplayName -replace '[|\\r\\n]',' '; " +
                        "$txt = ($n.Notification.Visual.GetBinding('ToastGeneric').GetTextElements() | ForEach-Object { $_.Text }) -join ' - '; " +
                        "$txt = $txt -replace '[|\\r\\n]',' '; " +
                        "Write-Output ('ITEM|' + $n.Id + '|' + $app + '|' + $txt) } } catch { Write-Output 'UNAVAIL' }";

                    ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script.Replace("\"", "\\\"") + "\"");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    using (Process p = Process.Start(psi))
                    {
                        string output = p.StandardOutput.ReadToEnd().Trim();
                        p.WaitForExit(3500);
                        if (output.StartsWith("DENIED|"))
                        {
                            status = "Windows blocked notification access (" + output.Substring(7).Trim() + "). Grant permission in Windows Settings -> Privacy -> Notifications.";
                        }
                        else if (output == "UNAVAIL")
                        {
                            status = "Windows notification listener unavailable for unpackaged desktop build on this Windows version.";
                        }
                        else
                        {
                            string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            for (int i = 0; i < lines.Length; i++)
                            {
                                if (!lines[i].StartsWith("ITEM|")) continue;
                                string[] parts = lines[i].Split('|');
                                if (parts.Length < 4) continue;
                                items.Add(new NotchNotificationItem
                                {
                                    Id = "win_" + parts[1].Trim(),
                                    Kind = "win",
                                    Title = string.IsNullOrEmpty(parts[2].Trim()) ? "Windows" : parts[2].Trim(),
                                    Detail = parts[3].Trim()
                                });
                            }
                            status = "Listening for Windows notifications.";
                        }
                    }
                }
                catch
                {
                    status = "Could not query Windows notifications.";
                }
                finally
                {
                    Interlocked.Exchange(ref _busy, 0);
                }
                callback(items, status);
            });
        }
    }
}
