using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NotchDesk
{
    public static class ModulesB
    {
        private static string _icsStatus = "";
        private static string _aiStatus = "";
        private static string _connStatus = "";

        // 9. Calendar & Reminders
        public static UIElement BuildCalendar(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            StackPanel addP = new StackPanel();
            addP.Children.Add(ThemeManager.Title(p, "Add Local Event / Reminder", 12.5));
            StackPanel r1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
            System.Windows.Controls.TextBox titleBox = ThemeManager.Input(p, "", 220);
            titleBox.ToolTip = "Event title";
            System.Windows.Controls.TextBox dateBox = ThemeManager.Input(p, DateTime.Now.ToString("yyyy-MM-dd"), 100);
            dateBox.Margin = new Thickness(6, 0, 6, 0);
            System.Windows.Controls.TextBox timeBox = ThemeManager.Input(p, "15:00", 65);
            timeBox.Margin = new Thickness(0, 0, 8, 0);
            System.Windows.Controls.CheckBox remCb = ThemeManager.Toggle(p, "Remind", true, delegate { });
            r1.Children.Add(titleBox);
            r1.Children.Add(dateBox);
            r1.Children.Add(timeBox);
            r1.Children.Add(remCb);
            r1.Children.Add(ThemeManager.ActionBtn(p, "Add", delegate
            {
                string t = (titleBox.Text ?? "").Trim();
                if (t.Length == 0) return;
                CalendarEventItem ev = new CalendarEventItem();
                ev.Title = t;
                ev.DateIso = (dateBox.Text ?? "").Trim();
                ev.TimeText = (timeBox.Text ?? "").Trim();
                ev.Remind = remCb.IsChecked == true;
                ctx.Store.Events.Add(ev);
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            addP.Children.Add(r1);
            root.Children.Add(ThemeManager.Card(p, addP));

            // Event list
            StackPanel listP = new StackPanel();
            listP.Children.Add(ThemeManager.Title(p, "Upcoming Events", 12.5));
            List<CalendarEventItem> sorted = ctx.Store.Events.OrderBy(e => e.DateIso).ThenBy(e => e.TimeText).ToList();
            if (sorted.Count == 0)
            {
                listP.Children.Add(ThemeManager.Muted(p, "No events saved yet."));
            }
            else
            {
                for (int i = 0; i < sorted.Count && i < 30; i++)
                {
                    CalendarEventItem ev = sorted[i];
                    DockPanel row = new DockPanel { Margin = new Thickness(0, 3, 0, 2) };
                    System.Windows.Controls.Button del = ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        ctx.Store.Events.Remove(ev);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    });
                    DockPanel.SetDock(del, Dock.Right);
                    row.Children.Add(del);
                    string badge = (ev.Source == "ics" ? "[ICS] " : "") + (ev.Remind ? "\u23F0 " : "");
                    row.Children.Add(ThemeManager.Muted(p, ev.DateIso + " " + ev.TimeText + "  —  " + badge + ev.Title));
                    listP.Children.Add(row);
                }
            }
            root.Children.Add(ThemeManager.Card(p, listP));

            // Optional ICS subscription (OFF by default)
            StackPanel subP = new StackPanel();
            subP.Children.Add(ThemeManager.Title(p, "Optional .ics Calendar Subscription (Off by Default)", 12.5));
            subP.Children.Add(ThemeManager.Muted(p, "Internet disclosure: Fetches read-only events from a URL you provide only when enabled and you click Sync.", 10.5));
            subP.Children.Add(ThemeManager.Toggle(p, "Enable .ics subscription sync", ctx.Store.Settings.CalendarSubEnabled, delegate
            {
                ctx.Store.Settings.CalendarSubEnabled = !ctx.Store.Settings.CalendarSubEnabled;
                ctx.SaveNow();
            }));
            StackPanel subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            System.Windows.Controls.TextBox urlBox = ThemeManager.Input(p, ctx.Store.Settings.CalendarSubUrl, 340);
            urlBox.TextChanged += delegate { ctx.Store.Settings.CalendarSubUrl = urlBox.Text; };
            subRow.Children.Add(urlBox);
            subRow.Children.Add(ThemeManager.ActionBtn(p, "Sync", delegate
            {
                if (!ctx.Store.Settings.CalendarSubEnabled)
                {
                    _icsStatus = "Enable .ics subscription sync first.";
                    ctx.RefreshCurrentView();
                    return;
                }
                string url = (urlBox.Text ?? "").Trim();
                ctx.Store.Settings.CalendarSubUrl = url;
                ctx.SaveNow();
                _icsStatus = "Syncing...";
                ctx.RefreshCurrentView();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err;
                    List<CalendarEventItem> fetched = NetworkClients.FetchIcsEvents(url, out err);
                    ctx.GetWindow().Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!string.IsNullOrEmpty(err)) _icsStatus = "Error: " + err;
                        else
                        {
                            ctx.Store.Events.RemoveAll(x => x.Source == "ics");
                            for (int k = 0; k < fetched.Count && k < 50; k++) ctx.Store.Events.Add(fetched[k]);
                            ctx.SaveNow();
                            _icsStatus = "Synced " + Math.Min(50, fetched.Count) + " events.";
                        }
                        ctx.RefreshCurrentView();
                    }));
                });
            }));
            subP.Children.Add(subRow);
            if (!string.IsNullOrEmpty(_icsStatus)) subP.Children.Add(ThemeManager.Muted(p, _icsStatus, 11));
            root.Children.Add(ThemeManager.Card(p, subP));

            return root;
        }

        // 10. Clock & World Clocks
        public static UIElement BuildClock(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();
            string fmt = ctx.Store.Settings.Use24HourClock ? "HH:mm:ss" : "h:mm:ss tt";

            StackPanel local = new StackPanel();
            local.Children.Add(ThemeManager.Muted(p, "Local Time • " + DateTime.Now.ToString("dddd, dd MMMM yyyy")));
            local.Children.Add(ThemeManager.Title(p, DateTime.Now.ToString(fmt), 28));
            local.Children.Add(ThemeManager.Toggle(p, "Use 24-hour clock", ctx.Store.Settings.Use24HourClock, delegate
            {
                ctx.Store.Settings.Use24HourClock = !ctx.Store.Settings.Use24HourClock;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));
            root.Children.Add(ThemeManager.Card(p, local));

            StackPanel wc = new StackPanel();
            wc.Children.Add(ThemeManager.Title(p, "World Clocks", 12.5));
            for (int i = 0; i < ctx.Store.Settings.WorldClocks.Count; i++)
            {
                WorldClockEntry entry = ctx.Store.Settings.WorldClocks[i];
                string display = "Timezone unavailable";
                try
                {
                    TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(entry.TimeZoneId);
                    DateTime dt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
                    display = dt.ToString(fmt + " (ddd)");
                }
                catch { }
                DockPanel row = new DockPanel { Margin = new Thickness(0, 3, 0, 2) };
                System.Windows.Controls.Button rm = ThemeManager.ActionBtn(p, "\u2715", delegate
                {
                    ctx.Store.Settings.WorldClocks.Remove(entry);
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                });
                DockPanel.SetDock(rm, Dock.Right);
                row.Children.Add(rm);
                TextBlock right = ThemeManager.Title(p, display, 13);
                right.Margin = new Thickness(0, 0, 12, 0);
                DockPanel.SetDock(right, Dock.Right);
                row.Children.Add(right);
                row.Children.Add(ThemeManager.Muted(p, entry.Label + " (" + entry.TimeZoneId + ")"));
                wc.Children.Add(row);
            }

            StackPanel addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            System.Windows.Controls.TextBox lblBox = ThemeManager.Input(p, "", 130);
            lblBox.ToolTip = "City label";
            System.Windows.Controls.ComboBox tzBox = ThemeManager.Combo(p, 260);
            tzBox.Margin = new Thickness(6, 0, 6, 0);
            System.Collections.ObjectModel.ReadOnlyCollection<TimeZoneInfo> zones = TimeZoneInfo.GetSystemTimeZones();
            foreach (TimeZoneInfo z in zones) tzBox.Items.Add(z.Id);
            if (tzBox.Items.Count > 0) tzBox.SelectedIndex = 0;
            addRow.Children.Add(lblBox);
            addRow.Children.Add(tzBox);
            addRow.Children.Add(ThemeManager.ActionBtn(p, "Add Clock", delegate
            {
                if (tzBox.SelectedItem == null) return;
                string id = tzBox.SelectedItem.ToString();
                string lbl = (lblBox.Text ?? "").Trim();
                if (lbl.Length == 0) lbl = id;
                ctx.Store.Settings.WorldClocks.Add(new WorldClockEntry(lbl, id));
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            wc.Children.Add(addRow);
            root.Children.Add(ThemeManager.Card(p, wc));
            return root;
        }

        // 11. Screen Time
        public static UIElement BuildScreenTime(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            StackPanel head = new StackPanel();
            head.Children.Add(ThemeManager.Muted(p, "Stored strictly locally in " + ctx.Storage.DataFile + ". Date: " + ctx.Store.ScreenTime.DateKey, 10.5));
            StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            acts.Children.Add(ThemeManager.Toggle(p, "Track foreground app usage", ctx.Store.Settings.ScreenTimeEnabled, delegate
            {
                ctx.Store.Settings.ScreenTimeEnabled = !ctx.Store.Settings.ScreenTimeEnabled;
                ctx.SaveNow();
            }));
            acts.Children.Add(ThemeManager.ActionBtn(p, "Reset Today's Data", delegate
            {
                ctx.Storage.ClearScreenTime(ctx.Store);
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));
            head.Children.Add(acts);
            root.Children.Add(ThemeManager.Card(p, head));

            List<KeyValuePair<string, int>> items = ctx.Store.ScreenTime.AppSeconds.OrderByDescending(kv => kv.Value).Take(15).ToList();
            StackPanel list = new StackPanel();
            if (items.Count == 0)
            {
                list.Children.Add(ThemeManager.Muted(p, "No active app usage recorded yet today."));
            }
            else
            {
                int maxSec = Math.Max(60, items[0].Value);
                for (int i = 0; i < items.Count; i++)
                {
                    KeyValuePair<string, int> kv = items[i];
                    TimeSpan ts = TimeSpan.FromSeconds(kv.Value);
                    string dur = string.Format("{0}h {1}m {2}s", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
                    int limitMin = 0;
                    ctx.Store.Settings.AppDailyLimitsMinutes.TryGetValue(kv.Key, out limitMin);

                    StackPanel row = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
                    DockPanel top = new DockPanel();
                    TextBlock limText = ThemeManager.Muted(p, limitMin > 0 ? ("Limit: " + limitMin + "m  •  " + dur) : dur);
                    DockPanel.SetDock(limText, Dock.Right);
                    top.Children.Add(limText);
                    top.Children.Add(ThemeManager.Title(p, kv.Key, 12));
                    row.Children.Add(top);
                    row.Children.Add(ThemeManager.Bar(p, kv.Value, maxSec));
                    list.Children.Add(row);
                }
            }
            root.Children.Add(ThemeManager.Card(p, list));

            // Optional daily limit editor
            StackPanel limP = new StackPanel();
            limP.Children.Add(ThemeManager.Title(p, "Set Optional Daily Limit (minutes)", 12));
            StackPanel lRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            System.Windows.Controls.TextBox appBox = ThemeManager.Input(p, "", 160);
            appBox.ToolTip = "Process name (e.g. chrome, code)";
            System.Windows.Controls.TextBox minBox = ThemeManager.Input(p, "60", 70);
            minBox.Margin = new Thickness(6, 0, 6, 0);
            lRow.Children.Add(appBox);
            lRow.Children.Add(minBox);
            lRow.Children.Add(ThemeManager.ActionBtn(p, "Save Limit", delegate
            {
                string app = (appBox.Text ?? "").Trim();
                int m;
                if (app.Length == 0 || !int.TryParse(minBox.Text, out m)) return;
                if (m <= 0) ctx.Store.Settings.AppDailyLimitsMinutes.Remove(app);
                else ctx.Store.Settings.AppDailyLimitsMinutes[app] = m;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            limP.Children.Add(lRow);
            root.Children.Add(ThemeManager.Card(p, limP));
            return root;
        }

        // 12. System Status (live gauges + sparkline graphs + volume control)
        public static UIElement BuildSystem(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            SystemSnapshot s = ctx.SystemSnap;
            StackPanel root = new StackPanel();

            // 5 compact metric cards (CPU, RAM, DISK, Wi-Fi, Battery) with live ring gauge + sparkline graph
            System.Windows.Controls.Primitives.UniformGrid grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 6) };

            grid.Children.Add(BuildSysMetricCard(
                p, "CPU",
                s.CpuAvailable ? (double?)s.CpuPercent : null,
                s.CpuAvailable ? string.Format("{0:0}% load", s.CpuPercent) : "Sampling...",
                ctx.CpuHistory,
                p.ActiveTileBg,
                false));

            grid.Children.Add(BuildSysMetricCard(
                p, "RAM",
                s.MemoryAvailable ? (double?)s.MemoryPercent : null,
                s.MemoryAvailable ? string.Format("{0:0.0}/{1:0.0}G", s.MemoryUsedGb, s.MemoryTotalGb) : "Unavailable",
                ctx.RamHistory,
                p.ActiveTileBg,
                false));

            grid.Children.Add(BuildSysMetricCard(
                p, "DISK " + (s.DiskName ?? ""),
                s.DiskAvailable ? (double?)s.DiskPercent : null,
                s.DiskAvailable ? string.Format("{0:0}G free", s.DiskFreeGb) : "Unavailable",
                ctx.DiskHistory,
                p.ActiveTileBg,
                false));

            string wifiSub = !string.IsNullOrEmpty(s.WifiText) ? s.WifiText : "Checking...";
            if (wifiSub.Length > 15) wifiSub = wifiSub.Substring(0, 15) + "...";
            grid.Children.Add(BuildSysMetricCard(
                p, "WI-FI",
                s.WifiSignalAvailable ? (double?)s.WifiSignalPercent : null,
                wifiSub,
                ctx.WifiHistory,
                p.ActiveTileBg,
                false));

            string batSub = s.HasBattery ? (s.IsCharging ? "Charging" : "Battery") : "AC Power";
            grid.Children.Add(BuildSysMetricCard(
                p, "BATTERY",
                s.HasBattery ? (double?)s.BatteryPercent : null,
                batSub,
                ctx.BatteryHistory,
                s.HasBattery && s.IsCharging ? p.Success : p.ActiveTileBg,
                true));

            root.Children.Add(grid);

            // Compact Master Volume control + optional brightness readout
            StackPanel volRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            string volLbl = s.VolumeAvailable ? (s.IsMuted ? "Muted" : s.VolumePercent + "%") : "N/A";
            volRow.Children.Add(ThemeManager.VectorIcon(s.IsMuted ? ThemeManager.IconVolumeMute : ThemeManager.IconVolume, p.TextMuted, 13, 1.65));
            TextBlock vTxt = new TextBlock { Text = "  Volume: " + volLbl, FontSize = 11, Foreground = p.TextPrimary, VerticalAlignment = VerticalAlignment.Center, Width = 86 };
            volRow.Children.Add(vTxt);
            if (s.VolumeAvailable)
            {
                Slider sl = new Slider { Minimum = 0, Maximum = 100, Value = s.VolumePercent, Width = 240, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
                sl.ValueChanged += delegate
                {
                    int nv = (int)Math.Round(sl.Value);
                    CoreAudioVolume.TrySet(nv);
                    vTxt.Text = "  Volume: " + nv + "%";
                };
                volRow.Children.Add(sl);
                volRow.Children.Add(ThemeManager.ActionBtn(p, s.IsMuted ? "Unmute" : "Mute", delegate
                {
                    bool m;
                    CoreAudioVolume.TryToggleMute(out m);
                    ctx.SystemSnap = NativeApi.SampleSystem(false);
                    ctx.RefreshCurrentView();
                }));
            }
            if (s.BrightnessAvailable)
            {
                TextBlock briTxt = new TextBlock
                {
                    Text = "   •   Brightness: " + s.BrightnessPercent + "%",
                    FontSize = 11,
                    Foreground = p.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                volRow.Children.Add(briTxt);
            }
            root.Children.Add(ThemeManager.Card(p, volRow, new Thickness(0), new Thickness(10, 6, 10, 6), 12));
            return root;
        }

        private static Border BuildSysMetricCard(ThemePalette p, string label, double? percent, string subText, List<double> history, Brush stroke, bool isLast)
        {
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(ThemeManager.RingGauge(p, label, percent, 44));
            TextBlock sub = new TextBlock
            {
                Text = subText,
                FontSize = 9,
                Foreground = p.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 108,
                Margin = new Thickness(0, 2, 0, 4)
            };
            sp.Children.Add(sub);
            sp.Children.Add(ThemeManager.Sparkline(p, history, 104, 24, stroke));
            return ThemeManager.Card(p, sp, new Thickness(0, 0, isLast ? 0 : 6, 0), new Thickness(6, 6, 6, 6), 12);
        }

        // 13. Message Banner
        public static UIElement BuildBanner(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel card = new StackPanel();
            card.Children.Add(ThemeManager.Title(p, "Custom Notch Status Banner", 12.5));
            card.Children.Add(ThemeManager.Muted(p, "Shown in the collapsed top notch pill. Leave blank to display active timer, media, or CPU/RAM."));
            System.Windows.Controls.TextBox msg = ThemeManager.Input(p, ctx.Store.Settings.BannerMessage, 420);
            msg.Margin = new Thickness(0, 8, 0, 8);
            card.Children.Add(msg);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(ThemeManager.ActionBtn(p, "Update Banner", delegate
            {
                ctx.Store.Settings.BannerMessage = (msg.Text ?? "").Trim();
                ctx.SaveNow();
                ctx.RebuildShell();
            }, true));
            row.Children.Add(ThemeManager.ActionBtn(p, "Clear", delegate
            {
                ctx.Store.Settings.BannerMessage = "";
                ctx.SaveNow();
                ctx.RebuildShell();
            }));
            card.Children.Add(row);

            StackPanel presets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            string[] list = new string[] { "Deep Focus", "In a Meeting", "Be Right Back", "Heads Down" };
            for (int i = 0; i < list.Length; i++)
            {
                string pr = list[i];
                presets.Children.Add(ThemeManager.ActionBtn(p, pr, delegate
                {
                    ctx.Store.Settings.BannerMessage = pr;
                    ctx.SaveNow();
                    ctx.RebuildShell();
                }));
            }
            card.Children.Add(presets);
            return ThemeManager.Card(p, card);
        }

        // 14. AI Coding Usage (local-only)
        public static UIElement BuildAiUsage(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            StackPanel cfg = new StackPanel();
            cfg.Children.Add(ThemeManager.Muted(p, "Privacy: Reads only local tool folders on this PC (~/.claude, ~/.codex, ~/.gemini, ~/.cursor). Never requests API keys or sends logs anywhere.", 11));
            cfg.Children.Add(ThemeManager.Toggle(p, "Allow local AI tool folder scanning", ctx.Store.Settings.AiUsageScanEnabled, delegate
            {
                ctx.Store.Settings.AiUsageScanEnabled = !ctx.Store.Settings.AiUsageScanEnabled;
                ctx.SaveNow();
            }));
            cfg.Children.Add(ThemeManager.ActionBtn(p, "Scan Local Folders", delegate
            {
                if (!ctx.Store.Settings.AiUsageScanEnabled)
                {
                    _aiStatus = "Enable local scanning first.";
                    ctx.RefreshCurrentView();
                    return;
                }
                _aiStatus = "Scanning...";
                ctx.RefreshCurrentView();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    List<AiUsageEntry> found = AiUsageScanner.ScanLocal();
                    ctx.GetWindow().Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ctx.AiEntries = found;
                        _aiStatus = "Scanned " + DateTime.Now.ToString("HH:mm:ss");
                        ctx.RefreshCurrentView();
                    }));
                });
            }, true));
            if (!string.IsNullOrEmpty(_aiStatus)) cfg.Children.Add(ThemeManager.Muted(p, _aiStatus, 10.5));
            root.Children.Add(ThemeManager.Card(p, cfg));

            if (ctx.AiEntries == null || ctx.AiEntries.Count == 0)
            {
                root.Children.Add(ThemeManager.Card(p, ThemeManager.Muted(p, "No scan performed yet. No usage data is assumed or fabricated.")));
            }
            else
            {
                for (int i = 0; i < ctx.AiEntries.Count; i++)
                {
                    AiUsageEntry e = ctx.AiEntries[i];
                    StackPanel ep = new StackPanel();
                    ep.Children.Add(ThemeManager.Title(p, e.ToolName, 12));
                    ep.Children.Add(ThemeManager.Muted(p, e.Summary));
                    ep.Children.Add(ThemeManager.Muted(p, e.PathChecked, 10));
                    root.Children.Add(ThemeManager.Card(p, ep));
                }
            }
            return root;
        }

        // 15. Website Analytics & Revenue Connectors (ALL OFF by default, DPAPI encrypted tokens)
        public static UIElement BuildAnalytics(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();
            root.Children.Add(ThemeManager.Card(p, ThemeManager.Muted(p,
                "Privacy: All connectors are disabled by default. No requests occur until you enable a connector, enter your token (encrypted with Windows DPAPI), and click Refresh. Tokens are never logged.", 11)));

            if (!string.IsNullOrEmpty(_connStatus))
                root.Children.Add(ThemeManager.Muted(p, _connStatus, 11));

            for (int i = 0; i < ctx.Store.Settings.Connectors.Count; i++)
            {
                ConnectorConfig c = ctx.Store.Settings.Connectors[i];
                StackPanel cp = new StackPanel();
                DockPanel head = new DockPanel();
                head.Children.Add(ThemeManager.Toggle(p, "Enabled", c.Enabled, delegate
                {
                    c.Enabled = !c.Enabled;
                    ctx.SaveNow();
                }));
                head.Children.Add(ThemeManager.Title(p, c.Name, 12.5));
                cp.Children.Add(head);

                StackPanel fRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
                System.Windows.Controls.TextBox siteBox = ThemeManager.Input(p, c.SiteId, 130);
                siteBox.ToolTip = "Site ID (Plausible)";
                System.Windows.Controls.TextBox endBox = ThemeManager.Input(p, c.EndpointUrl, 210);
                endBox.Margin = new Thickness(6, 0, 6, 0);
                endBox.ToolTip = "Optional custom endpoint URL";
                PasswordBox tokBox = new PasswordBox { Width = 170, Padding = new Thickness(5, 3, 5, 3) };
                tokBox.ToolTip = "API token (leave blank to keep existing saved token)";
                fRow.Children.Add(siteBox);
                fRow.Children.Add(endBox);
                fRow.Children.Add(tokBox);
                cp.Children.Add(fRow);

                StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
                btns.Children.Add(ThemeManager.ActionBtn(p, "Save Config", delegate
                {
                    c.SiteId = (siteBox.Text ?? "").Trim();
                    c.EndpointUrl = (endBox.Text ?? "").Trim();
                    if (!string.IsNullOrEmpty(tokBox.Password))
                        c.ProtectedToken = SecretProtector.Protect(tokBox.Password);
                    ctx.SaveNow();
                    _connStatus = "Saved " + c.Name + " settings (token DPAPI encrypted).";
                    ctx.RefreshCurrentView();
                }));
                btns.Children.Add(ThemeManager.ActionBtn(p, "Refresh", delegate
                {
                    if (!c.Enabled)
                    {
                        _connStatus = "Enable " + c.Name + " first.";
                        ctx.RefreshCurrentView();
                        return;
                    }
                    _connStatus = "Fetching " + c.Name + "...";
                    ctx.RefreshCurrentView();
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string err;
                        string val = NetworkClients.FetchConnectorMetric(c, out err);
                        ctx.GetWindow().Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!string.IsNullOrEmpty(err)) { c.LastError = err; _connStatus = c.Name + " error: " + err; }
                            else
                            {
                                c.LastError = "";
                                c.LastValue = val;
                                c.LastUpdatedIso = DateTime.Now.ToString("HH:mm");
                                _connStatus = c.Name + " updated.";
                            }
                            ctx.SaveNow();
                            ctx.RefreshCurrentView();
                        }));
                    });
                }, true));
                btns.Children.Add(ThemeManager.ActionBtn(p, "Clear Token", delegate
                {
                    c.ProtectedToken = "";
                    c.Enabled = false;
                    c.LastValue = "";
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }));
                cp.Children.Add(btns);

                string state = !string.IsNullOrEmpty(c.LastValue)
                    ? (c.LastValue + " (updated " + c.LastUpdatedIso + ")")
                    : (!string.IsNullOrEmpty(c.LastError) ? ("Last error: " + c.LastError) : "Not connected / no data fetched.");
                cp.Children.Add(ThemeManager.Muted(p, state, 11));
                root.Children.Add(ThemeManager.Card(p, cp));
            }
            return root;
        }

        // 16. Music Controls
        public static UIElement BuildMusic(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel card = new StackPanel();
            card.Children.Add(ThemeManager.Title(p, "Music & Media Controls", 13));
            if (ctx.Media != null && ctx.Media.MetadataAvailable && !string.IsNullOrEmpty(ctx.Media.Title))
            {
                card.Children.Add(ThemeManager.Title(p, ctx.Media.Title, 18));
                card.Children.Add(ThemeManager.Muted(p, ctx.Media.Artist + (string.IsNullOrEmpty(ctx.Media.Status) ? "" : "  •  " + ctx.Media.Status)));
            }
            else
            {
                card.Children.Add(ThemeManager.Muted(p, (ctx.Media != null && !string.IsNullOrEmpty(ctx.Media.Note)) ? ctx.Media.Note : "No track metadata available. Hardware media keys still control Spotify, browsers, and media players."));
            }

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 8) };
            btns.Children.Add(ThemeManager.ActionBtn(p, "\u23EE Previous", delegate { NativeApi.SendKeyTap(NativeApi.VK_MEDIA_PREV_TRACK); }));
            btns.Children.Add(ThemeManager.ActionBtn(p, "\u23EF Play / Pause", delegate { NativeApi.SendKeyTap(NativeApi.VK_MEDIA_PLAY_PAUSE); }, true));
            btns.Children.Add(ThemeManager.ActionBtn(p, "\u23ED Next", delegate { NativeApi.SendKeyTap(NativeApi.VK_MEDIA_NEXT_TRACK); }));
            btns.Children.Add(ThemeManager.ActionBtn(p, "\uD83D\uDD07 Mute", delegate { NativeApi.SendKeyTap(NativeApi.VK_VOLUME_MUTE); }));
            card.Children.Add(btns);

            card.Children.Add(ThemeManager.Toggle(p, "Read track metadata via Windows 10+ SMTC (auto-skips on Win7/8)", ctx.Store.Settings.SmtcMediaEnabled, delegate
            {
                ctx.Store.Settings.SmtcMediaEnabled = !ctx.Store.Settings.SmtcMediaEnabled;
                ctx.SaveNow();
            }));
            return ThemeManager.Card(p, card);
        }

        // 17. Settings & Visual Extras
        public static UIElement BuildSettings(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            // Display & Visuals
            StackPanel vis = new StackPanel();
            vis.Children.Add(ThemeManager.Title(p, "Appearance & Visual Extras", 12.5));
            StackPanel themeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
            string[] modes = new string[] { "System", "Dark", "Light" };
            for (int i = 0; i < modes.Length; i++)
            {
                string m = modes[i];
                themeRow.Children.Add(ThemeManager.ActionBtn(p, m + " Theme", delegate
                {
                    ctx.Store.Settings.ThemeMode = m;
                    ctx.SaveNow();
                    ctx.RebuildShell();
                }, string.Equals(ctx.Store.Settings.ThemeMode, m, StringComparison.OrdinalIgnoreCase)));
            }
            vis.Children.Add(themeRow);

            vis.Children.Add(ThemeManager.Toggle(p, "Always on top of other windows", ctx.Store.Settings.AlwaysOnTop, delegate
            {
                ctx.Store.Settings.AlwaysOnTop = !ctx.Store.Settings.AlwaysOnTop;
                ctx.SaveNow();
                ctx.RebuildShell();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Auto-collapse when mouse leaves notch", ctx.Store.Settings.AutoCollapseOnLeave, delegate
            {
                ctx.Store.Settings.AutoCollapseOnLeave = !ctx.Store.Settings.AutoCollapseOnLeave;
                ctx.SaveNow();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Edge lighting glow", ctx.Store.Settings.EdgeLighting, delegate
            {
                ctx.Store.Settings.EdgeLighting = !ctx.Store.Settings.EdgeLighting;
                ctx.SaveNow();
                ctx.RebuildShell();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Animated companion indicator", ctx.Store.Settings.CompanionEnabled, delegate
            {
                ctx.Store.Settings.CompanionEnabled = !ctx.Store.Settings.CompanionEnabled;
                ctx.SaveNow();
                ctx.RebuildShell();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Filter sensitive clipboard entries (passwords, API keys, JWTs)", ctx.Store.Settings.FilterSensitiveClipboard, delegate
            {
                ctx.Store.Settings.FilterSensitiveClipboard = !ctx.Store.Settings.FilterSensitiveClipboard;
                ctx.SaveNow();
            }));

            // Monitor selector
            StackPanel monRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            monRow.Children.Add(ThemeManager.Muted(p, "Monitor: "));
            System.Windows.Controls.ComboBox monBox = ThemeManager.Combo(p, 240);
            System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                monBox.Items.Add(string.Format("#{0}: {1}x{2}{3}", i + 1, screens[i].Bounds.Width, screens[i].Bounds.Height, screens[i].Primary ? " (Primary)" : ""));
            }
            if (ctx.Store.Settings.MonitorIndex >= 0 && ctx.Store.Settings.MonitorIndex < screens.Length)
                monBox.SelectedIndex = ctx.Store.Settings.MonitorIndex;
            else if (monBox.Items.Count > 0) monBox.SelectedIndex = 0;
            monBox.SelectionChanged += delegate
            {
                if (monBox.SelectedIndex >= 0)
                {
                    ctx.Store.Settings.MonitorIndex = monBox.SelectedIndex;
                    ctx.SaveNow();
                    ctx.GetWindow().PositionOnMonitor();
                }
            };
            monRow.Children.Add(monBox);
            vis.Children.Add(monRow);
            root.Children.Add(ThemeManager.Card(p, vis));

            // Module enable/disable toggles
            StackPanel modP = new StackPanel();
            modP.Children.Add(ThemeManager.Title(p, "Enabled Modules", 12.5));
            WrapPanel wraps = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < ModuleCatalog.All.Length; i++)
            {
                ModuleMeta meta = ModuleCatalog.All[i];
                if (!meta.CanDisable) continue;
                System.Windows.Controls.CheckBox cb = ThemeManager.Toggle(p, meta.Label, ctx.Store.Settings.IsModuleEnabled(meta.Id), delegate
                {
                    bool cur = ctx.Store.Settings.IsModuleEnabled(meta.Id);
                    ctx.Store.Settings.SetModuleEnabled(meta.Id, !cur);
                    ctx.SaveNow();
                    ctx.RebuildShell();
                });
                cb.Width = 135;
                wraps.Children.Add(cb);
            }
            modP.Children.Add(wraps);
            root.Children.Add(ThemeManager.Card(p, modP));

            // About, Windows compat & privacy controls
            StackPanel about = new StackPanel();
            about.Children.Add(ThemeManager.Title(p, "Privacy, Data & Windows Compatibility", 12.5));
            about.Children.Add(ThemeManager.Muted(p, NativeApi.GetWindowsSupportNote()));
            about.Children.Add(ThemeManager.Muted(p, "Local data file: " + ctx.Storage.DataFile));
            about.Children.Add(ThemeManager.Muted(p, "100% Free • No subscriptions, trials, license keys, ads, paywalls, or telemetry."));
            StackPanel dRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            dRow.Children.Add(ThemeManager.ActionBtn(p, "Open Data Folder", delegate
            {
                try { ctx.Storage.EnsureDirs(); System.Diagnostics.Process.Start("explorer.exe", "\"" + ctx.Storage.RootDir + "\""); } catch { }
            }));
            dRow.Children.Add(ThemeManager.ActionBtn(p, "Clear Local Data", delegate
            {
                MessageBoxResult r = System.Windows.MessageBox.Show("Clear clipboard history, notes, shortcuts, file shelf, events, and screen time?", "NotchDesk", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes)
                {
                    ctx.Storage.ClearAllData(ctx.Store);
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }
            }));
            about.Children.Add(dRow);
            root.Children.Add(ThemeManager.Card(p, about));

            return root;
        }
    }
}
