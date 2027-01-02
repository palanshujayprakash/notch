using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NotchDesk
{
    public static class NativeApi
    {
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        public const byte VK_VOLUME_MUTE = 0xAD;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint Low;
            public uint High;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint RegisterClipboardFormat(string lpszFormat);

        [DllImport("user32.dll")]
        private static extern bool IsClipboardFormatAvailable(uint format);

        private static ulong _prevIdle;
        private static ulong _prevKernel;
        private static ulong _prevUser;
        private static bool _hasPrevCpu;

        private static uint _fmtExcludeMonitor;
        private static uint _fmtCanIncludeHistory;
        private static uint _fmtCloudClipboard;
        private static bool _clipFormatsInit;

        public static void HideFromAltTab(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int style = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_TOOLWINDOW);
            }
            catch { }
        }

        public static void SendKeyTap(byte vk)
        {
            try
            {
                INPUT[] inputs = new INPUT[2];
                inputs[0].type = 1; // INPUT_KEYBOARD
                inputs[0].U.ki.wVk = vk;
                inputs[0].U.ki.dwFlags = 0;
                inputs[1].type = 1;
                inputs[1].U.ki.wVk = vk;
                inputs[1].U.ki.dwFlags = KEYEVENTF_KEYUP;
                SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
            }
            catch { }
        }

        public static bool IsClipboardExcludedBySourceApp()
        {
            try
            {
                if (!_clipFormatsInit)
                {
                    _fmtExcludeMonitor = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
                    _fmtCanIncludeHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");
                    _fmtCloudClipboard = RegisterClipboardFormat("CanUploadToCloudClipboard");
                    _clipFormatsInit = true;
                }
                if (_fmtExcludeMonitor != 0 && IsClipboardFormatAvailable(_fmtExcludeMonitor))
                    return true;
                // Password managers often set ExcludeClipboardContentFromMonitorProcessing.
                if (_fmtCanIncludeHistory != 0 && IsClipboardFormatAvailable(_fmtCanIncludeHistory))
                {
                    try
                    {
                        System.Windows.IDataObject data = System.Windows.Clipboard.GetDataObject();
                        if (data != null && data.GetDataPresent("CanIncludeInClipboardHistory"))
                        {
                            object val = data.GetData("CanIncludeInClipboardHistory");
                            MemoryStream ms = val as MemoryStream;
                            if (ms != null && ms.Length >= 4)
                            {
                                byte[] buf = new byte[4];
                                ms.Position = 0;
                                ms.Read(buf, 0, 4);
                                if (BitConverter.ToInt32(buf, 0) == 0) return true;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public static string GetForegroundAppName()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "";
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "";
                if ((int)pid == Process.GetCurrentProcess().Id) return "";
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        public static bool IsSystemLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v is int) return ((int)v) != 0;
                    }
                }
            }
            catch { }
            return false; // Default to dark notch look on Win7/8 where key does not exist.
        }

        public static SystemSnapshot SampleSystem(bool includeWifi)
        {
            SystemSnapshot s = new SystemSnapshot();

            // CPU via GetSystemTimes (works Win7-Win11 without slow PerformanceCounter init)
            try
            {
                FILETIME idle, kernel, user;
                if (GetSystemTimes(out idle, out kernel, out user))
                {
                    ulong i = ToUInt64(idle);
                    ulong k = ToUInt64(kernel);
                    ulong u = ToUInt64(user);
                    if (_hasPrevCpu)
                    {
                        ulong di = i - _prevIdle;
                        ulong dk = k - _prevKernel;
                        ulong du = u - _prevUser;
                        ulong total = dk + du;
                        if (total > 0)
                        {
                            double pct = (double)(total - di) * 100.0 / (double)total;
                            if (pct < 0) pct = 0;
                            if (pct > 100) pct = 100;
                            s.CpuPercent = pct;
                            s.CpuAvailable = true;
                        }
                    }
                    _prevIdle = i;
                    _prevKernel = k;
                    _prevUser = u;
                    _hasPrevCpu = true;
                }
            }
            catch { }

            // Memory
            try
            {
                MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(mem) && mem.ullTotalPhys > 0)
                {
                    s.MemoryAvailable = true;
                    s.MemoryTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                    s.MemoryUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                    s.MemoryPercent = mem.dwMemoryLoad;
                }
            }
            catch { }

            // Disk (system drive)
            try
            {
                string sysRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                DriveInfo drive = new DriveInfo(sysRoot);
                if (drive.IsReady && drive.TotalSize > 0)
                {
                    s.DiskAvailable = true;
                    s.DiskName = drive.Name.TrimEnd('\\');
                    s.DiskTotalGb = drive.TotalSize / (1024.0 * 1024.0 * 1024.0);
                    s.DiskFreeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    s.DiskPercent = (s.DiskTotalGb - s.DiskFreeGb) * 100.0 / s.DiskTotalGb;
                }
            }
            catch { }

            // Battery (graceful desktop handling)
            try
            {
                PowerStatus ps = SystemInformation.PowerStatus;
                bool noBattery = (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == BatteryChargeStatus.NoSystemBattery;
                if (!noBattery && ps.BatteryLifePercent >= 0f && ps.BatteryLifePercent <= 1f)
                {
                    s.HasBattery = true;
                    s.BatteryPercent = (int)Math.Round(ps.BatteryLifePercent * 100f);
                    s.IsCharging = ps.PowerLineStatus == PowerLineStatus.Online;
                    s.PowerLineText = s.IsCharging ? "Plugged in" : "On battery";
                }
                else
                {
                    s.HasBattery = false;
                    s.PowerLineText = "AC power (no battery)";
                }
            }
            catch
            {
                s.HasBattery = false;
                s.PowerLineText = "Not available";
            }

            // Wi-Fi (optional query via netsh so we don't spawn a process every second)
            if (includeWifi)
            {
                string wifiText;
                int wifiSig;
                bool wifiSigOk;
                bool wifiOk = TryGetWifiStatus(out wifiText, out wifiSig, out wifiSigOk);
                s.WifiAvailable = wifiOk;
                s.WifiText = wifiText;
                s.WifiSignalAvailable = wifiSigOk;
                s.WifiSignalPercent = wifiSig;
            }

            // Brightness (graceful on desktop monitors without WMI brightness)
            int bri;
            if (TryGetBrightnessPercent(out bri))
            {
                s.BrightnessAvailable = true;
                s.BrightnessPercent = bri;
            }

            // Volume via CoreAudio COM
            int vol;
            bool muted;
            if (CoreAudioVolume.TryGet(out vol, out muted))
            {
                s.VolumeAvailable = true;
                s.VolumePercent = vol;
                s.IsMuted = muted;
            }
            else
            {
                s.VolumeAvailable = false;
            }

            return s;
        }

        private static bool TryGetWifiStatus(out string text, out int signalPercent, out bool hasSignal)
        {
            text = "Not available";
            signalPercent = 0;
            hasSignal = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netsh", "wlan show interfaces");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(1500);
                    string ssid = "";
                    string signal = "";
                    string state = "";
                    string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.StartsWith("State", StringComparison.OrdinalIgnoreCase) && line.Contains(":"))
                            state = line.Substring(line.IndexOf(':') + 1).Trim();
                        else if (line.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) && !line.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase) && line.Contains(":"))
                            ssid = line.Substring(line.IndexOf(':') + 1).Trim();
                        else if (line.StartsWith("Signal", StringComparison.OrdinalIgnoreCase) && line.Contains(":"))
                            signal = line.Substring(line.IndexOf(':') + 1).Trim();
                    }
                    if (!string.IsNullOrEmpty(signal))
                    {
                        int parsed;
                        if (int.TryParse(signal.Replace("%", "").Trim(), out parsed))
                        {
                            signalPercent = Math.Max(0, Math.Min(100, parsed));
                            hasSignal = true;
                        }
                    }
                    if (state.Equals("connected", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ssid))
                    {
                        text = string.IsNullOrEmpty(signal) ? ssid : (ssid + " (" + signal + ")");
                        return true;
                    }
                    if (!string.IsNullOrEmpty(state))
                    {
                        text = "Wi-Fi: " + state;
                        return false;
                    }
                }
            }
            catch { }
            text = "No Wi-Fi / Ethernet";
            return false;
        }

        public static bool TryGetBrightnessPercent(out int percent)
        {
            percent = 0;
            try
            {
                using (System.Management.ManagementObjectSearcher searcher =
                    new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    using (System.Management.ManagementObjectCollection results = searcher.Get())
                    {
                        foreach (System.Management.ManagementBaseObject obj in results)
                        {
                            object raw = obj["CurrentBrightness"];
                            if (raw != null)
                            {
                                percent = Math.Max(0, Math.Min(100, Convert.ToInt32(raw)));
                                return true;
                            }
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static ulong ToUInt64(FILETIME ft)
        {
            return ((ulong)ft.High << 32) | ft.Low;
        }

        public static string GetWindowsSupportNote()
        {
            Version v = Environment.OSVersion.Version;
            if (v.Major >= 10)
                return "Windows 10/11 detected (full support including optional SMTC media metadata).";
            if (v.Major == 6 && v.Minor >= 2)
                return "Windows 8/8.1 detected (core features supported; media title metadata requires Win10+).";
            if (v.Major == 6 && v.Minor == 1)
                return "Windows 7 detected (core features supported with .NET 4.5+; media metadata and modern TLS 1.2+ depend on OS updates).";
            return "Windows " + v.ToString() + " detected (untested version).";
        }
    }

    // CoreAudio COM interop for system master volume (Windows Vista/7/8/10/11).
    internal static class CoreAudioVolume
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int NotImpl1();
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int f(); int g(); int h(); int i();
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int j();
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int k(); int l(); int m(); int n();
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        private static IAudioEndpointVolume GetEndpoint()
        {
            Type t = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
            if (t == null) return null;
            IMMDeviceEnumerator enumerator = Activator.CreateInstance(t) as IMMDeviceEnumerator;
            if (enumerator == null) return null;
            IMMDevice device;
            int hr = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
            if (hr != 0 || device == null) return null;
            Guid iid = IID_IAudioEndpointVolume;
            object obj;
            hr = device.Activate(ref iid, 23, IntPtr.Zero, out obj);
            if (hr != 0 || obj == null) return null;
            return obj as IAudioEndpointVolume;
        }

        public static bool TryGet(out int percent, out bool muted)
        {
            percent = 0;
            muted = false;
            try
            {
                IAudioEndpointVolume vol = GetEndpoint();
                if (vol == null) return false;
                float level;
                vol.GetMasterVolumeLevelScalar(out level);
                vol.GetMute(out muted);
                percent = (int)Math.Round(level * 100f);
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TrySet(int percent)
        {
            try
            {
                IAudioEndpointVolume vol = GetEndpoint();
                if (vol == null) return false;
                float level = Math.Max(0f, Math.Min(1f, percent / 100f));
                Guid ctx = Guid.Empty;
                vol.SetMasterVolumeLevelScalar(level, ref ctx);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryToggleMute(out bool muted)
        {
            muted = false;
            try
            {
                IAudioEndpointVolume vol = GetEndpoint();
                if (vol == null) return false;
                vol.GetMute(out muted);
                muted = !muted;
                Guid ctx = Guid.Empty;
                vol.SetMute(muted, ref ctx);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    // Per-user Windows startup entry (HKCU\...\Run — no admin rights, Win7-Win11).
    public static class StartupManager
    {
        public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "NotchDesk";

        public static string FormatCommand(string exePath)
        {
            string clean = (exePath ?? "").Trim().Trim('"');
            return "\"" + clean + "\" --startup";
        }

        public static string GetCurrentExePath()
        {
            try
            {
                using (Process p = Process.GetCurrentProcess())
                {
                    if (p.MainModule != null && !string.IsNullOrEmpty(p.MainModule.FileName))
                        return p.MainModule.FileName;
                }
            }
            catch { }
            return System.Reflection.Assembly.GetExecutingAssembly().Location;
        }

        public static bool IsEnabled()
        {
            return IsEnabled(DefaultRunKeyPath, ValueName);
        }

        public static bool IsEnabled(string subKeyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKeyPath, false))
                {
                    if (key == null) return false;
                    string val = key.GetValue(valueName) as string;
                    return !string.IsNullOrWhiteSpace(val);
                }
            }
            catch
            {
                return false;
            }
        }

        public static string GetCommand(string subKeyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKeyPath, false))
                {
                    if (key == null) return "";
                    return (key.GetValue(valueName) as string) ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        public static bool SetEnabled(bool enabled, out string error)
        {
            return SetEnabled(enabled, GetCurrentExePath(), DefaultRunKeyPath, ValueName, out error);
        }

        public static bool SetEnabled(bool enabled, string exePath, string subKeyPath, string valueName, out string error)
        {
            error = "";
            try
            {
                if (enabled)
                {
                    if (string.IsNullOrWhiteSpace(exePath))
                    {
                        error = "Executable path is unavailable.";
                        return false;
                    }
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(subKeyPath))
                    {
                        if (key == null)
                        {
                            error = "Could not open per-user startup registry key.";
                            return false;
                        }
                        key.SetValue(valueName, FormatCommand(exePath), RegistryValueKind.String);
                    }
                }
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKeyPath, true))
                    {
                        if (key != null && key.GetValue(valueName) != null)
                        {
                            key.DeleteValue(valueName, false);
                        }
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
    }
}
