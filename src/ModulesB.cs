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
        private static int _calYear;
        private static int _calMonth;
        private static string _calSelectedDate = "";

        // 9. Calendar & Reminders (uses real system date, day, month, and year)
        public static UIElement BuildCalendar(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            DateTime today = DateTime.Today;
            if (_calYear == 0 || _calMonth == 0)
            {
                _calYear = today.Year;
                _calMonth = today.Month;
            }
            if (string.IsNullOrEmpty(_calSelectedDate))
                _calSelectedDate = today.ToString("yyyy-MM-dd");

            DateTime firstOfMonth = new DateTime(_calYear, _calMonth, 1);
            int daysInMonth = DateTime.DaysInMonth(_calYear, _calMonth);
            int startDow = (int)firstOfMonth.DayOfWeek; // 0 = Sun

            Grid split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Current-month real calendar grid
            StackPanel calCard = new StackPanel();
            DockPanel nav = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            StackPanel navBtns = new StackPanel { Orientation = Orientation.Horizontal };
            navBtns.Children.Add(ThemeManager.ActionBtn(p, "<", delegate
            {
                DateTime prev = firstOfMonth.AddMonths(-1);
                _calYear = prev.Year; _calMonth = prev.Month;
                ctx.RefreshCurrentView();
            }));
            navBtns.Children.Add(ThemeManager.ActionBtn(p, "Today", delegate
            {
                _calYear = today.Year; _calMonth = today.Month;
                _calSelectedDate = today.ToString("yyyy-MM-dd");
                ctx.RefreshCurrentView();
            }));
            navBtns.Children.Add(ThemeManager.ActionBtn(p, ">", delegate
            {
                DateTime next = firstOfMonth.AddMonths(1);
                _calYear = next.Year; _calMonth = next.Month;
                ctx.RefreshCurrentView();
            }));
            DockPanel.SetDock(navBtns, Dock.Right);
            nav.Children.Add(navBtns);
            nav.Children.Add(ThemeManager.Title(p, firstOfMonth.ToString("MMM yyyy"), 12));
            calCard.Children.Add(nav);

            System.Windows.Controls.Primitives.UniformGrid dowGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 2) };
            string[] dows = new string[] { "S", "M", "T", "W", "T", "F", "S" };
            for (int i = 0; i < 7; i++)
            {
                dowGrid.Children.Add(new TextBlock { Text = dows[i], FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = p.TextMuted, HorizontalAlignment = HorizontalAlignment.Center });
            }
            calCard.Children.Add(dowGrid);

            HashSet<string> eventDates = new HashSet<string>();
            for (int i = 0; i < ctx.Store.Events.Count; i++)
                if (!string.IsNullOrEmpty(ctx.Store.Events[i].DateIso)) eventDates.Add(ctx.Store.Events[i].DateIso);

            System.Windows.Controls.Primitives.UniformGrid daysGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Rows = 6 };
            for (int cell = 0; cell < 42; cell++)
            {
                int dayNum = cell - startDow + 1;
                if (dayNum < 1 || dayNum > daysInMonth)
                {
                    daysGrid.Children.Add(new Border { Height = 15 });
                    continue;
                }
                string iso = new DateTime(_calYear, _calMonth, dayNum).ToString("yyyy-MM-dd");
                bool isToday = (_calYear == today.Year && _calMonth == today.Month && dayNum == today.Day);
                bool hasEv = eventDates.Contains(iso);
                bool isSel = (iso == _calSelectedDate);

                Border b = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = isToday ? p.ActiveTileBg : (isSel ? p.HoverBg : Brushes.Transparent),
                    Height = 15,
                    Margin = new Thickness(1, 0, 1, 1),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                TextBlock dt = new TextBlock
                {
                    Text = dayNum.ToString() + (hasEv ? "•" : ""),
                    FontSize = 9,
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isToday ? p.ActiveTileFg : p.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                b.Child = dt;
                string pickIso = iso;
                b.MouseLeftButtonUp += delegate { _calSelectedDate = pickIso; ctx.RefreshCurrentView(); };
                daysGrid.Children.Add(b);
            }
            calCard.Children.Add(daysGrid);

            Border leftWrap = ThemeManager.Card(p, calCard, new Thickness(0, 0, 8, 0), new Thickness(8, 7, 8, 7), 12);
            Grid.SetColumn(leftWrap, 0);
            split.Children.Add(leftWrap);

            // Right: Events for selected day / upcoming + quick add
            StackPanel rightRoot = new StackPanel();
            StackPanel addP = new StackPanel();
            addP.Children.Add(ThemeManager.Muted(p, today.ToString("dddd, d MMMM yyyy") + "  •  Selected: " + _calSelectedDate, 10));
            StackPanel r1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            System.Windows.Controls.TextBox titleBox = ThemeManager.Input(p, "", 165);
            titleBox.ToolTip = "Event title";
            System.Windows.Controls.TextBox timeBox = ThemeManager.Input(p, "15:00", 52);
            timeBox.Margin = new Thickness(5, 0, 5, 0);
            System.Windows.Controls.CheckBox remCb = ThemeManager.Toggle(p, "Remind", true, delegate { });
            remCb.Margin = new Thickness(0, 0, 5, 0);
            r1.Children.Add(titleBox);
            r1.Children.Add(timeBox);
            r1.Children.Add(remCb);
            r1.Children.Add(ThemeManager.ActionBtn(p, "Add", delegate
            {
                string t = (titleBox.Text ?? "").Trim();
                if (t.Length == 0) return;
                CalendarEventItem ev = new CalendarEventItem();
                ev.Title = t;
                ev.DateIso = _calSelectedDate;
                ev.TimeText = (timeBox.Text ?? "").Trim();
                ev.Remind = remCb.IsChecked == true;
                ctx.Store.Events.Add(ev);
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            addP.Children.Add(r1);
            rightRoot.Children.Add(ThemeManager.Card(p, addP, new Thickness(0, 0, 0, 6), new Thickness(9, 6, 9, 6), 12));

            StackPanel listP = new StackPanel();
            List<CalendarEventItem> sorted = ctx.Store.Events.OrderBy(e => e.DateIso).ThenBy(e => e.TimeText).Take(6).ToList();
            if (sorted.Count == 0)
            {
                listP.Children.Add(ThemeManager.Muted(p, "No events saved yet.", 10.5));
            }
            else
            {
                for (int i = 0; i < sorted.Count; i++)
                {
                    CalendarEventItem ev = sorted[i];
                    DockPanel row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                    System.Windows.Controls.Button del = ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        ctx.Store.Events.Remove(ev);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    });
                    del.Padding = new Thickness(6, 1, 6, 1);
                    DockPanel.SetDock(del, Dock.Right);
                    row.Children.Add(del);
                    string badge = (ev.Source == "ics" ? "[ICS] " : "") + (ev.Remind ? "\u23F0 " : "");
                    row.Children.Add(ThemeManager.Muted(p, ev.DateIso + " " + ev.TimeText + " — " + badge + ev.Title, 10.5));
                    listP.Children.Add(row);
                }
            }
            rightRoot.Children.Add(ThemeManager.Card(p, listP, new Thickness(0, 0, 0, 6), new Thickness(9, 6, 9, 6), 12));

            // Optional ICS subscription (OFF by default)
            StackPanel subP = new StackPanel();
            subP.Children.Add(ThemeManager.Muted(p, "Optional .ics sync (off by default; uses internet when clicked):", 9.5));
            StackPanel subRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            System.Windows.Controls.CheckBox subCb = ThemeManager.Toggle(p, "On", ctx.Store.Settings.CalendarSubEnabled, delegate
            {
                ctx.Store.Settings.CalendarSubEnabled = !ctx.Store.Settings.CalendarSubEnabled;
                ctx.SaveNow();
            });
            subCb.Margin = new Thickness(0, 0, 6, 0);
            System.Windows.Controls.TextBox urlBox = ThemeManager.Input(p, ctx.Store.Settings.CalendarSubUrl, 230);
            urlBox.TextChanged += delegate { ctx.Store.Settings.CalendarSubUrl = urlBox.Text; };
            subRow.Children.Add(subCb);
            subRow.Children.Add(urlBox);
            subRow.Children.Add(ThemeManager.ActionBtn(p, "Sync", delegate
            {
                if (!ctx.Store.Settings.CalendarSubEnabled) { _icsStatus = "Enable .ics sync first."; ctx.RefreshCurrentView(); return; }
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
            if (!string.IsNullOrEmpty(_icsStatus)) subP.Children.Add(ThemeManager.Muted(p, _icsStatus, 9.5));
            rightRoot.Children.Add(ThemeManager.Card(p, subP, new Thickness(0), new Thickness(9, 6, 9, 6), 12));

            Grid.SetColumn(rightRoot, 1);
            split.Children.Add(rightRoot);
            return split;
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
                    ep.Children.Add(ThemeManager.Muted(p, e.Summary, 10.5));
                    if (e.HasLimitPercent)
                    {
                        ep.Children.Add(new TextBlock { Height = 4 });
                        ep.Children.Add(ThemeManager.Bar(p, e.LimitPercent, 100));
                        ep.Children.Add(ThemeManager.Muted(p, e.LimitLabel, 10));
                    }
                    else
                    {
                        ep.Children.Add(ThemeManager.Muted(p, "No usage limit % found in local files (never invented or fetched online).", 9.5));
                    }
                    root.Children.Add(ThemeManager.Card(p, ep, new Thickness(0, 0, 0, 6), new Thickness(10, 8, 10, 8), 12));
                }
            }
            return root;
        }

        // 15. Music Controls with album artwork, interactive seek bar, and synced lyrics (LRCLIB)
        public static UIElement BuildMusic(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            MediaSnapshot m = ctx.Media ?? new MediaSnapshot();

            Grid split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(282) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Album artwork + track details + interactive seek bar + SMTC playback controls
            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            Grid topInfo = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            topInfo.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topInfo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border artBox = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(10),
                Background = p.TrackBg,
                BorderBrush = p.CardBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (ctx.ArtworkImage != null)
            {
                artBox.Background = new ImageBrush(ctx.ArtworkImage) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                artBox.Child = ThemeManager.VectorIcon(ThemeManager.GetModulePathData(ModuleId.Music), p.TextMuted, 20, 1.5);
            }
            Grid.SetColumn(artBox, 0);
            topInfo.Children.Add(artBox);

            StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            string title = (m.MetadataAvailable && !string.IsNullOrEmpty(m.Title)) ? m.Title : "Nothing playing";
            string artist = (m.MetadataAvailable && !string.IsNullOrEmpty(m.Artist)) ? m.Artist : (!string.IsNullOrEmpty(m.Note) ? m.Note : "Media keys work with any player");
            meta.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = p.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis });
            meta.Children.Add(new TextBlock { Text = artist, FontSize = 10.5, Foreground = p.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            if (m.MetadataAvailable && !string.IsNullOrEmpty(m.Status))
                meta.Children.Add(new TextBlock { Text = m.Status, FontSize = 9.5, Foreground = p.TextMuted, Opacity = 0.75, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(meta, 1);
            topInfo.Children.Add(meta);
            left.Children.Add(topInfo);

            double curPos = 0;
            bool isPlaying = string.Equals(m.Status, "Playing", StringComparison.OrdinalIgnoreCase);
            if (m.HasTimeline && m.DurationSeconds > 0)
            {
                curPos = m.PositionSeconds;
                if (isPlaying) curPos += Math.Max(0, (DateTime.UtcNow - m.SampledUtc).TotalSeconds);
                if (curPos > m.DurationSeconds) curPos = m.DurationSeconds;

                Slider seek = new Slider
                {
                    Minimum = 0,
                    Maximum = m.DurationSeconds,
                    Value = curPos,
                    IsMoveToPointEnabled = true,
                    Height = 16,
                    Margin = new Thickness(0, 1, 0, 1)
                };
                TextBlock leftTime = ThemeManager.Muted(p, FormatMmSs(curPos), 9);
                TextBlock rightTime = ThemeManager.Muted(p, "-" + FormatMmSs(Math.Max(0, m.DurationSeconds - curPos)), 9);
                seek.PreviewMouseLeftButtonDown += delegate { ctx.MusicSeeking = true; };
                seek.ValueChanged += delegate
                {
                    if (ctx.MusicSeeking)
                    {
                        leftTime.Text = FormatMmSs(seek.Value);
                        rightTime.Text = "-" + FormatMmSs(Math.Max(0, m.DurationSeconds - seek.Value));
                    }
                };
                Action commitSeek = delegate
                {
                    if (!ctx.MusicSeeking) return;
                    double target = seek.Value;
                    ctx.MusicSeeking = false;
                    m.PositionSeconds = target;
                    m.SampledUtc = DateTime.UtcNow;
                    MediaTracker.SeekAsync(target);
                    ctx.RefreshCurrentView();
                };
                seek.PreviewMouseLeftButtonUp += delegate { commitSeek(); };
                seek.LostMouseCapture += delegate { commitSeek(); };
                left.Children.Add(seek);

                DockPanel times = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                DockPanel.SetDock(rightTime, Dock.Right);
                times.Children.Add(rightTime);
                times.Children.Add(leftTime);
                left.Children.Add(times);
            }

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) };
            btns.Children.Add(ThemeManager.IconBtn(p, ThemeManager.VectorIcon(ThemeManager.IconPrev, p.TextPrimary, 13, 1.5, true), "Previous", delegate { MediaTracker.SendCommandAsync("PREV", NativeApi.VK_MEDIA_PREV_TRACK); }, false, 28, 14));
            System.Windows.Controls.Button ppBtn = ThemeManager.CircleBtn(p, ThemeManager.VectorIcon(isPlaying ? ThemeManager.IconPause : ThemeManager.IconPlay, p.ActiveTileFg, 13, 1.5, true), "Play / Pause", delegate { MediaTracker.SendCommandAsync("PLAYPAUSE", NativeApi.VK_MEDIA_PLAY_PAUSE); }, 34);
            ppBtn.Background = p.ActiveTileBg;
            ppBtn.Margin = new Thickness(6, 0, 6, 0);
            btns.Children.Add(ppBtn);
            btns.Children.Add(ThemeManager.IconBtn(p, ThemeManager.VectorIcon(ThemeManager.IconNext, p.TextPrimary, 13, 1.5, true), "Next", delegate { MediaTracker.SendCommandAsync("NEXT", NativeApi.VK_MEDIA_NEXT_TRACK); }, false, 28, 14));
            btns.Children.Add(ThemeManager.IconBtn(p, ThemeManager.VectorIcon(ThemeManager.IconVolumeMute, p.TextMuted, 13, 1.6), "Mute", delegate { NativeApi.SendKeyTap(NativeApi.VK_VOLUME_MUTE); }, false, 28, 14));
            left.Children.Add(btns);

            left.Children.Add(ThemeManager.Toggle(p, "SMTC metadata (Win10+)", ctx.Store.Settings.SmtcMediaEnabled, delegate
            {
                ctx.Store.Settings.SmtcMediaEnabled = !ctx.Store.Settings.SmtcMediaEnabled;
                ctx.SaveNow();
            }));
            Border leftCard = ThemeManager.Card(p, left, new Thickness(0, 0, 8, 0), new Thickness(11, 8, 11, 8), 14);
            Grid.SetColumn(leftCard, 0);
            split.Children.Add(leftCard);

            // Right: Synchronized lyrics pane (optional LRCLIB)
            StackPanel right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel lHead = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            System.Windows.Controls.CheckBox lyrCb = ThemeManager.Toggle(p, "LRCLIB lyrics", ctx.Store.Settings.LyricsOnlineEnabled, delegate
            {
                ctx.Store.Settings.LyricsOnlineEnabled = !ctx.Store.Settings.LyricsOnlineEnabled;
                ctx.LyricsTrackKey = "";
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            });
            lyrCb.FontSize = 10.5;
            lyrCb.Margin = new Thickness(0);
            DockPanel.SetDock(lyrCb, Dock.Right);
            lHead.Children.Add(lyrCb);
            lHead.Children.Add(ThemeManager.Muted(p, "SYNCED LYRICS", 9.5));
            right.Children.Add(lHead);

            if (m.SyncedLyrics != null && m.SyncedLyrics.Count > 0)
            {
                int activeIdx = LrcParser.FindActiveIndex(m.SyncedLyrics, curPos);
                int start = Math.Max(0, activeIdx - 2);
                int end = Math.Min(m.SyncedLyrics.Count - 1, start + 4);
                for (int i = start; i <= end; i++)
                {
                    bool isCur = (i == activeIdx);
                    right.Children.Add(new TextBlock
                    {
                        Text = m.SyncedLyrics[i].Text,
                        FontSize = isCur ? 12.5 : 10.5,
                        FontWeight = isCur ? FontWeights.Bold : FontWeights.Normal,
                        Foreground = isCur ? p.TextPrimary : p.TextMuted,
                        Opacity = isCur ? 1.0 : 0.62,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 1.5, 0, 1.5)
                    });
                }
            }
            else
            {
                right.Children.Add(ThemeManager.Title(p, "Lyrics unavailable", 12));
                right.Children.Add(ThemeManager.Muted(p,
                    !string.IsNullOrEmpty(m.LyricsStatus)
                        ? m.LyricsStatus
                        : "Enable LRCLIB lyrics (free, no key) to match timed lyrics by title and artist.",
                    10));
            }

            Border rightCard = ThemeManager.Card(p, right, new Thickness(0), new Thickness(12, 8, 12, 8), 14);
            Grid.SetColumn(rightCard, 1);
            split.Children.Add(rightCard);
            return split;
        }

        private static string FormatMmSs(double seconds)
        {
            if (seconds < 0) seconds = 0;
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            return string.Format("{0}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);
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
            vis.Children.Add(ThemeManager.Toggle(p, "Launch at Windows sign-in", ctx.Store.Settings.LaunchAtStartup, delegate
            {
                bool next = !ctx.Store.Settings.LaunchAtStartup;
                string err;
                if (!StartupManager.SetEnabled(next, out err))
                {
                    ctx.Notify("Startup Setting", "Could not update Windows sign-in startup: " + err);
                    ctx.RefreshCurrentView();
                    return;
                }
                ctx.Store.Settings.LaunchAtStartup = next;
                ctx.SaveNow();
                ctx.Notify("Startup Setting", next ? "Enabled: NotchDesk will launch at Windows sign-in." : "Disabled: NotchDesk will not launch at Windows sign-in.");
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Auto-collapse when mouse leaves notch", ctx.Store.Settings.AutoCollapseOnLeave, delegate
            {
                ctx.Store.Settings.AutoCollapseOnLeave = !ctx.Store.Settings.AutoCollapseOnLeave;
                ctx.SaveNow();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Liquid Glass (translucent frosted panel with highlights)", ctx.Store.Settings.LiquidGlassEnabled, delegate
            {
                ctx.Store.Settings.LiquidGlassEnabled = !ctx.Store.Settings.LiquidGlassEnabled;
                ctx.SaveNow();
                ctx.RebuildShell();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Show NotchDesk notifications inside the notch", ctx.Store.Settings.ShowNotchNotifications, delegate
            {
                ctx.Store.Settings.ShowNotchNotifications = !ctx.Store.Settings.ShowNotchNotifications;
                ctx.SaveNow();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Also send Windows tray balloon notifications (may duplicate)", ctx.Store.Settings.MirrorNotchToWindowsTray, delegate
            {
                ctx.Store.Settings.MirrorNotchToWindowsTray = !ctx.Store.Settings.MirrorNotchToWindowsTray;
                ctx.SaveNow();
            }));
            vis.Children.Add(ThemeManager.Toggle(p, "Mirror Windows app notifications into notch (Win10+ optional)", ctx.Store.Settings.ShowWindowsNotificationsInNotch, delegate
            {
                ctx.Store.Settings.ShowWindowsNotificationsInNotch = !ctx.Store.Settings.ShowWindowsNotificationsInNotch;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));
            if (ctx.Store.Settings.ShowWindowsNotificationsInNotch && !string.IsNullOrEmpty(ctx.WinNotifStatus))
                vis.Children.Add(ThemeManager.Muted(p, ctx.WinNotifStatus, 10));
            vis.Children.Add(ThemeManager.Toggle(p, "Buddy greeting notification at launch (Good morning / afternoon / evening / night)", ctx.Store.Settings.BuddyGreetingEnabled, delegate
            {
                ctx.Store.Settings.BuddyGreetingEnabled = !ctx.Store.Settings.BuddyGreetingEnabled;
                ctx.SaveNow();
            }));
            StackPanel nameRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            nameRow.Children.Add(ThemeManager.Muted(p, "Greeting name (optional): "));
            System.Windows.Controls.TextBox bName = ThemeManager.Input(p, ctx.Store.Settings.BuddyUserName, 160);
            bName.TextChanged += delegate { ctx.Store.Settings.BuddyUserName = bName.Text; ctx.SaveSoon(); };
            nameRow.Children.Add(bName);
            vis.Children.Add(nameRow);
            vis.Children.Add(ThemeManager.Toggle(p, "Online synced lyrics via LRCLIB (free, no key; off by default)", ctx.Store.Settings.LyricsOnlineEnabled, delegate
            {
                ctx.Store.Settings.LyricsOnlineEnabled = !ctx.Store.Settings.LyricsOnlineEnabled;
                ctx.LyricsTrackKey = "";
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
