using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NotchDesk
{
    public class AppContext
    {
        public AppDataStore Store;
        public LocalStorage Storage;
        public ThemePalette Theme;
        public TimerEngine Timer;
        public LanTransferServer LanServer;
        public WeatherSnapshot Weather;
        public MediaSnapshot Media;
        public SystemSnapshot SystemSnap;
        public Dictionary<string, double> CurrencyRates;
        public DateTime CurrencyUpdatedLocal;
        public List<AiUsageEntry> AiEntries;
        public string SaveStatus;
        public Action RefreshCurrentView;
        public Action RebuildShell;
        public Action<ModuleId> Navigate;
        public Action SaveNow;
        public Action SaveSoon;
        public Action<string, string> Notify;
        public Func<MainWindow> GetWindow;
    }

    public class MainWindow : Window
    {
        private readonly bool _smokeTest;
        private readonly AppContext _ctx;
        private NotifyIcon _trayIcon;
        private HwndSource _hwndSource;
        private DispatcherTimer _tickTimer;
        private DispatcherTimer _mediaTimer;
        private DispatcherTimer _saveTimer;
        private bool _dirtySave;
        private bool _expanded;
        private bool _suppressAutoExpand;
        private bool _shellVisible = true;
        private ModuleId _activeModule = ModuleId.Home;
        private int _tickCount;
        private int _lastClipboardHash;
        private string _lastClipboardText = "";

        private Border _rootBorder;
        private StackPanel _rootStack;
        private Grid _pillGrid;
        private Ellipse _companionDot;
        private TextBlock _pillClock;
        private TextBlock _pillCenter;
        private TextBlock _pillRight;
        private TextBlock _pillChevron;
        private Grid _expandedContainer;
        private WrapPanel _tabStrip;
        private ScrollViewer _contentScroll;
        private ContentControl _contentHost;
        private TextBlock _statusFooter;
        private TextBlock _moduleHeaderTitle;
        private System.Windows.Controls.Button _pinBtn;

        private const double CollapsedWidth = 280;
        private const double CollapsedHeight = 32;
        private const double ExpandedDefaultWidth = 780;
        private const double ExpandedDefaultHeight = 500;

        public MainWindow(bool smokeTest)
        {
            _smokeTest = smokeTest;
            _ctx = new AppContext();
            _ctx.Storage = new LocalStorage(smokeTest ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NotchDeskSmoke_" + Guid.NewGuid().ToString("N")) : null);
            _ctx.Store = _ctx.Storage.Load();
            _ctx.Theme = ThemeManager.Build(_ctx.Store.Settings.ThemeMode, _ctx.Store.Settings.AccentHex);
            _ctx.Timer = new TimerEngine();
            SyncTimerSettings();
            _ctx.Weather = new WeatherSnapshot();
            _ctx.Media = new MediaSnapshot();
            _ctx.Media.Note = "Waiting for media status (playback buttons always work).";
            _ctx.SystemSnap = NativeApi.SampleSystem(false);
            _ctx.CurrencyRates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            _ctx.AiEntries = new List<AiUsageEntry>();
            _ctx.SaveStatus = "Local storage ready";

            string shelfDir = System.IO.Path.Combine(_ctx.Storage.RootDir, "lan_received");
            _ctx.LanServer = new LanTransferServer(
                shelfDir,
                delegate { return _ctx.Store.FileShelf; },
                delegate(string path)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _ctx.Store.FileShelf.Insert(0, new ShelfFileItem(path));
                        ScheduleSave();
                        ShowNotification("File received", System.IO.Path.GetFileName(path) + " added to File Shelf.");
                        if (_expanded && _activeModule == ModuleId.Files) RenderModule(_activeModule);
                    }));
                });

            _ctx.RefreshCurrentView = delegate { if (_expanded) RenderModule(_activeModule); };
            _ctx.RebuildShell = delegate { ApplyThemeAndShell(); };
            _ctx.Navigate = delegate(ModuleId id) { SwitchModule(id, true); };
            _ctx.SaveNow = delegate { PersistNow(); };
            _ctx.SaveSoon = delegate { ScheduleSave(); };
            _ctx.Notify = delegate(string t, string m) { ShowNotification(t, m); };
            _ctx.GetWindow = delegate { return this; };

            ConfigureWindow();
            BuildShellVisuals();
            ApplyThemeAndShell();
            PositionOnMonitor();

            if (!smokeTest)
            {
                SetupTrayIcon();
                SetupTimers();
                SourceInitialized += OnSourceInitialized;
                Closing += delegate { Cleanup(); };
            }
        }

        private void SyncTimerSettings()
        {
            _ctx.Timer.FocusMinutes = _ctx.Store.Settings.FocusMinutes;
            _ctx.Timer.ShortBreakMinutes = _ctx.Store.Settings.ShortBreakMinutes;
            _ctx.Timer.LongBreakMinutes = _ctx.Store.Settings.LongBreakMinutes;
            _ctx.Timer.AutoTransition = _ctx.Store.Settings.FocusAutoTransition;
            if (!_ctx.Timer.Running && _ctx.Timer.Mode == "Pomodoro" && _ctx.Timer.Phase == "Focus")
                _ctx.Timer.RemainingSeconds = _ctx.Timer.FocusMinutes * 60;
        }

        private void ConfigureWindow()
        {
            Title = "NotchDesk";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = _ctx.Store.Settings.AlwaysOnTop;
            Width = CollapsedWidth;
            Height = CollapsedHeight;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            MouseEnter += delegate
            {
                if (!_expanded && !_suppressAutoExpand) SetExpanded(true);
            };
            MouseLeave += delegate
            {
                _suppressAutoExpand = false;
                if (_expanded && _ctx.Store.Settings.AutoCollapseOnLeave && !IsMouseOver)
                    SetExpanded(false);
            };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            NativeApi.HideFromAltTab(hwnd);
            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
                NativeApi.AddClipboardFormatListener(hwnd);
            }
            PositionOnMonitor();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeApi.WM_CLIPBOARDUPDATE)
            {
                Dispatcher.BeginInvoke(new Action(CaptureClipboardSafe));
            }
            return IntPtr.Zero;
        }

        private void BuildShellVisuals()
        {
            _rootBorder = new Border();
            _rootBorder.CornerRadius = new CornerRadius(0, 0, 16, 16);
            _rootBorder.BorderThickness = new Thickness(1, 0, 1, 1);
            _rootBorder.Margin = new Thickness(4, 0, 4, 4);
            _rootBorder.ClipToBounds = false;

            _rootStack = new StackPanel();

            // Collapsed notch pill header
            _pillGrid = new Grid();
            _pillGrid.Height = CollapsedHeight - 5;
            _pillGrid.Margin = new Thickness(10, 0, 10, 0);
            _pillGrid.Cursor = System.Windows.Input.Cursors.Hand;
            _pillGrid.Background = System.Windows.Media.Brushes.Transparent;
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pillGrid.MouseLeftButtonUp += delegate { ToggleExpanded(true); };

            StackPanel leftPill = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _companionDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            _pillClock = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            leftPill.Children.Add(_companionDot);
            leftPill.Children.Add(_pillClock);
            Grid.SetColumn(leftPill, 0);
            _pillGrid.Children.Add(leftPill);

            _pillCenter = new TextBlock
            {
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(6, 0, 6, 0)
            };
            Grid.SetColumn(_pillCenter, 1);
            _pillGrid.Children.Add(_pillCenter);

            StackPanel rightPill = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pillRight = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
            _pillChevron = new TextBlock { Text = "\u25BE", FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            rightPill.Children.Add(_pillRight);
            rightPill.Children.Add(_pillChevron);
            Grid.SetColumn(rightPill, 2);
            _pillGrid.Children.Add(rightPill);

            _rootStack.Children.Add(_pillGrid);

            // Expanded panel body
            _expandedContainer = new Grid();
            _expandedContainer.Visibility = Visibility.Collapsed;
            _expandedContainer.Margin = new Thickness(12, 4, 12, 10);
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // tabs
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // subheader
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // content
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // footer

            _tabStrip = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
            Grid.SetRow(_tabStrip, 0);
            _expandedContainer.Children.Add(_tabStrip);

            Grid subHeader = new Grid { Margin = new Thickness(2, 0, 2, 6) };
            subHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _moduleHeaderTitle = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_moduleHeaderTitle, 0);
            subHeader.Children.Add(_moduleHeaderTitle);

            StackPanel winControls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            _pinBtn = new System.Windows.Controls.Button
            {
                Content = "Pinned",
                FontSize = 11,
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _pinBtn.Click += delegate
            {
                _ctx.Store.Settings.AlwaysOnTop = !_ctx.Store.Settings.AlwaysOnTop;
                Topmost = _ctx.Store.Settings.AlwaysOnTop;
                ScheduleSave();
                ApplyThemeAndShell();
            };
            System.Windows.Controls.Button closeBtn = new System.Windows.Controls.Button
            {
                Content = "Collapse",
                FontSize = 11,
                Padding = new Thickness(7, 2, 7, 2),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            closeBtn.Click += delegate
            {
                _suppressAutoExpand = true;
                SetExpanded(false);
            };
            winControls.Children.Add(_pinBtn);
            winControls.Children.Add(closeBtn);
            Grid.SetColumn(winControls, 1);
            subHeader.Children.Add(winControls);
            Grid.SetRow(subHeader, 1);
            _expandedContainer.Children.Add(subHeader);

            _contentHost = new ContentControl();
            _contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _contentHost,
                Padding = new Thickness(0, 0, 4, 0)
            };
            Grid.SetRow(_contentScroll, 2);
            _expandedContainer.Children.Add(_contentScroll);

            Grid footer = new Grid { Margin = new Thickness(2, 6, 2, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _statusFooter = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_statusFooter, 0);
            footer.Children.Add(_statusFooter);
            TextBlock freeTag = new TextBlock { Text = "NotchDesk • Free • Local-first • No Telemetry", FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            freeTag.Tag = "freeTag";
            Grid.SetColumn(freeTag, 1);
            footer.Children.Add(freeTag);
            Grid.SetRow(footer, 3);
            _expandedContainer.Children.Add(footer);

            _rootStack.Children.Add(_expandedContainer);
            _rootBorder.Child = _rootStack;
            Content = _rootBorder;
        }

        private void ApplyThemeAndShell()
        {
            _ctx.Theme = ThemeManager.Build(_ctx.Store.Settings.ThemeMode, _ctx.Store.Settings.AccentHex);
            ThemePalette p = _ctx.Theme;
            Topmost = _ctx.Store.Settings.AlwaysOnTop;

            _rootBorder.Background = p.ShellBg;
            _rootBorder.BorderBrush = _ctx.Store.Settings.EdgeLighting ? p.Accent : p.ShellBorder;

            if (_ctx.Store.Settings.EdgeLighting)
            {
                DropShadowEffect glow = new DropShadowEffect();
                glow.Color = p.AccentColor;
                glow.BlurRadius = 12;
                glow.ShadowDepth = 0;
                glow.Opacity = 0.55;
                _rootBorder.Effect = glow;
            }
            else
            {
                DropShadowEffect soft = new DropShadowEffect();
                soft.Color = Colors.Black;
                soft.BlurRadius = 10;
                soft.ShadowDepth = 2;
                soft.Opacity = 0.35;
                _rootBorder.Effect = soft;
            }

            _pillClock.Foreground = p.TextPrimary;
            _pillCenter.Foreground = p.TextMuted;
            _pillRight.Foreground = p.Accent;
            _pillChevron.Foreground = p.TextMuted;
            _moduleHeaderTitle.Foreground = p.TextPrimary;
            _statusFooter.Foreground = p.TextMuted;
            if (_pinBtn != null)
            {
                _pinBtn.Content = _ctx.Store.Settings.AlwaysOnTop ? "On Top: ON" : "On Top: OFF";
                _pinBtn.Foreground = _ctx.Store.Settings.AlwaysOnTop ? p.Accent : p.TextMuted;
                _pinBtn.Background = p.InputBg;
                _pinBtn.BorderBrush = _ctx.Store.Settings.AlwaysOnTop ? p.Accent : p.CardBorder;
            }
            _companionDot.Fill = p.Accent;
            _companionDot.Visibility = _ctx.Store.Settings.CompanionEnabled ? Visibility.Visible : Visibility.Collapsed;

            UpdateCompanionAnimation();
            RebuildTabs();
            UpdatePillSummary();
            if (_expanded) RenderModule(_activeModule);
            PositionOnMonitor();
        }

        private void UpdateCompanionAnimation()
        {
            _companionDot.BeginAnimation(OpacityProperty, null);
            if (_ctx.Store.Settings.CompanionEnabled && !_smokeTest)
            {
                DoubleAnimation pulse = new DoubleAnimation(0.4, 1.0, TimeSpan.FromSeconds(1.6));
                pulse.AutoReverse = true;
                pulse.RepeatBehavior = RepeatBehavior.Forever;
                _companionDot.BeginAnimation(OpacityProperty, pulse);
            }
            else
            {
                _companionDot.Opacity = 1.0;
            }
        }

        private void RebuildTabs()
        {
            _tabStrip.Children.Clear();
            ThemePalette p = _ctx.Theme;
            for (int i = 0; i < ModuleCatalog.All.Length; i++)
            {
                ModuleMeta meta = ModuleCatalog.All[i];
                if (!_ctx.Store.Settings.IsModuleEnabled(meta.Id)) continue;
                bool active = (meta.Id == _activeModule);
                System.Windows.Controls.Button btn = new System.Windows.Controls.Button();
                btn.Content = meta.ShortIcon + " " + meta.Label;
                btn.FontSize = 11.2;
                btn.Padding = new Thickness(7, 3, 7, 3);
                btn.Margin = new Thickness(0, 0, 4, 4);
                btn.Cursor = System.Windows.Input.Cursors.Hand;
                btn.BorderThickness = new Thickness(1);
                btn.Background = active ? p.AccentSoft : p.InputBg;
                btn.BorderBrush = active ? p.Accent : p.CardBorder;
                btn.Foreground = active ? p.TextPrimary : p.TextMuted;
                ModuleId target = meta.Id;
                btn.Click += delegate { SwitchModule(target, false); };
                _tabStrip.Children.Add(btn);
            }
        }

        private void SwitchModule(ModuleId id, bool forceExpand)
        {
            if (!_ctx.Store.Settings.IsModuleEnabled(id)) id = ModuleId.Home;
            _activeModule = id;
            if (forceExpand && !_expanded) SetExpanded(true);
            RebuildTabs();
            RenderModule(id);
        }

        private void RenderModule(ModuleId id)
        {
            ModuleMeta meta = ModuleCatalog.Find(id);
            _moduleHeaderTitle.Text = meta.ShortIcon + "  " + meta.Label;
            UIElement view = BuildModuleView(id);
            _contentHost.Content = view;
            _statusFooter.Text = _ctx.SaveStatus;
        }

        private UIElement BuildModuleView(ModuleId id)
        {
            switch (id)
            {
                case ModuleId.Home: return ModulesA.BuildHome(_ctx);
                case ModuleId.Clipboard: return ModulesA.BuildClipboard(_ctx);
                case ModuleId.Notes: return ModulesA.BuildNotes(_ctx);
                case ModuleId.Links: return ModulesA.BuildLinks(_ctx);
                case ModuleId.Weather: return ModulesA.BuildWeather(_ctx);
                case ModuleId.Converter: return ModulesA.BuildConverter(_ctx);
                case ModuleId.Files: return ModulesA.BuildFiles(_ctx);
                case ModuleId.Focus: return ModulesA.BuildFocus(_ctx);
                case ModuleId.Calendar: return ModulesB.BuildCalendar(_ctx);
                case ModuleId.Clock: return ModulesB.BuildClock(_ctx);
                case ModuleId.ScreenTime: return ModulesB.BuildScreenTime(_ctx);
                case ModuleId.System: return ModulesB.BuildSystem(_ctx);
                case ModuleId.Banner: return ModulesB.BuildBanner(_ctx);
                case ModuleId.AiUsage: return ModulesB.BuildAiUsage(_ctx);
                case ModuleId.Analytics: return ModulesB.BuildAnalytics(_ctx);
                case ModuleId.Music: return ModulesB.BuildMusic(_ctx);
                case ModuleId.Settings: return ModulesB.BuildSettings(_ctx);
                default: return ModulesA.BuildHome(_ctx);
            }
        }

        public int SmokeVerifyAllModules()
        {
            if (CollapsedWidth != 280 || CollapsedHeight != 32)
                throw new InvalidOperationException("Unexpected collapsed notch dimensions.");
            if (ExpandedDefaultWidth != 780 || ExpandedDefaultHeight != 500)
                throw new InvalidOperationException("Unexpected expanded panel dimensions.");
            if (!_ctx.Store.Settings.AutoCollapseOnLeave)
                throw new InvalidOperationException("Expected AutoCollapseOnLeave enabled by default.");
            int count = 0;
            for (int i = 0; i < ModuleCatalog.All.Length; i++)
            {
                UIElement el = BuildModuleView(ModuleCatalog.All[i].Id);
                if (el == null) throw new InvalidOperationException("Null view for module " + ModuleCatalog.All[i].Id);
                count++;
            }
            return count;
        }

        private void ToggleExpanded()
        {
            ToggleExpanded(false);
        }

        private void ToggleExpanded(bool fromPointerInside)
        {
            bool next = !_expanded;
            _suppressAutoExpand = (!next && fromPointerInside);
            SetExpanded(next);
        }

        private void SetExpanded(bool expand)
        {
            _expanded = expand;
            _pillChevron.Text = expand ? "\u25B4" : "\u25BE";
            _expandedContainer.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            if (expand)
            {
                _ctx.SystemSnap = NativeApi.SampleSystem(true);
                RenderModule(_activeModule);
            }
            PositionOnMonitor();
        }

        public void PositionOnMonitor()
        {
            try
            {
                Screen[] screens = Screen.AllScreens;
                if (screens == null || screens.Length == 0) return;
                int idx = _ctx.Store.Settings.MonitorIndex;
                if (idx < 0 || idx >= screens.Length) idx = 0;
                Screen screen = screens[idx];

                // Convert physical pixels to WPF device-independent units (handles 100%, 125%, 150%, 200% DPI).
                double sx = 1.0, sy = 1.0;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    sx = src.CompositionTarget.TransformFromDevice.M11;
                    sy = src.CompositionTarget.TransformFromDevice.M22;
                }

                double areaLeft = screen.Bounds.Left * sx;
                double areaTop = screen.Bounds.Top * sy;
                double areaWidth = screen.WorkingArea.Width * sx;
                double areaHeight = screen.WorkingArea.Height * sy;

                double targetW = _expanded ? Math.Min(ExpandedDefaultWidth, Math.Max(420, areaWidth - 24)) : Math.Min(CollapsedWidth, Math.Max(260, areaWidth - 24));
                double targetH = _expanded ? Math.Min(ExpandedDefaultHeight, Math.Max(320, areaHeight - 16)) : CollapsedHeight;

                Width = targetW;
                Height = targetH;
                Left = areaLeft + (screen.Bounds.Width * sx - targetW) / 2.0;
                Top = areaTop;

                if (_expanded)
                {
                    _contentScroll.MaxHeight = Math.Max(160, targetH - 155);
                }
            }
            catch { }
        }

        private void SetupTimers()
        {
            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromSeconds(1);
            _tickTimer.Tick += OnSecondTick;
            _tickTimer.Start();

            _mediaTimer = new DispatcherTimer();
            _mediaTimer.Interval = TimeSpan.FromSeconds(5);
            _mediaTimer.Tick += delegate { PollMediaIfNeeded(); };
            _mediaTimer.Start();
            PollMediaIfNeeded();

            _saveTimer = new DispatcherTimer();
            _saveTimer.Interval = TimeSpan.FromSeconds(1.2);
            _saveTimer.Tick += delegate
            {
                _saveTimer.Stop();
                if (_dirtySave) PersistNow();
            };
        }

        private void OnSecondTick(object sender, EventArgs e)
        {
            _tickCount++;

            // Timer engine tick
            string timerDone = _ctx.Timer.TickSecond();
            if (!string.IsNullOrEmpty(timerDone))
            {
                ShowNotification("Focus Timer", timerDone);
                if (_ctx.Store.Settings.PlaySoundOnTimer)
                {
                    try { SystemSounds.Asterisk.Play(); } catch { }
                }
            }

            // System sample every 2s (include Wi-Fi query every 14s to keep CPU tiny)
            if (_tickCount % 2 == 0)
            {
                bool inclWifi = (_tickCount % 14 == 0);
                SystemSnapshot fresh = NativeApi.SampleSystem(inclWifi);
                if (!inclWifi)
                {
                    fresh.WifiAvailable = _ctx.SystemSnap.WifiAvailable;
                    fresh.WifiText = _ctx.SystemSnap.WifiText;
                }
                _ctx.SystemSnap = fresh;
            }

            // Foreground screen time tracking (1s resolution)
            if (_ctx.Store.Settings.ScreenTimeEnabled)
            {
                TrackScreenTimeSecond();
            }

            // Calendar reminders check every 15s
            if (_tickCount % 15 == 0)
            {
                CheckCalendarReminders();
            }

            UpdatePillSummary();

            // Live refresh only lightweight live views while expanded
            if (_expanded)
            {
                if (_activeModule == ModuleId.Clock || _activeModule == ModuleId.Focus)
                {
                    if (_tickCount % 1 == 0 && (_activeModule == ModuleId.Clock || _ctx.Timer.Running))
                        RenderModule(_activeModule);
                }
                else if (_activeModule == ModuleId.System && _tickCount % 2 == 0)
                {
                    RenderModule(_activeModule);
                }
                else if (_activeModule == ModuleId.Home && _tickCount % 3 == 0)
                {
                    RenderModule(_activeModule);
                }
            }
        }

        private void TrackScreenTimeSecond()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_ctx.Store.ScreenTime.DateKey != today)
            {
                _ctx.Store.ScreenTime = new ScreenTimeData();
            }
            string app = NativeApi.GetForegroundAppName();
            if (string.IsNullOrEmpty(app)) return;
            int cur;
            _ctx.Store.ScreenTime.AppSeconds.TryGetValue(app, out cur);
            cur++;
            _ctx.Store.ScreenTime.AppSeconds[app] = cur;

            int limitMin;
            if (_ctx.Store.Settings.AppDailyLimitsMinutes.TryGetValue(app, out limitMin) && limitMin > 0)
            {
                if (cur >= limitMin * 60 && !_ctx.Store.ScreenTime.WarnedApps.Contains(app))
                {
                    _ctx.Store.ScreenTime.WarnedApps.Add(app);
                    ShowNotification("Screen Time Limit", app + " reached your daily limit of " + limitMin + " min.");
                }
            }

            if (_tickCount % 30 == 0) ScheduleSave();
        }

        private void CheckCalendarReminders()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string nowHm = DateTime.Now.ToString("HH:mm");
            for (int i = 0; i < _ctx.Store.Events.Count; i++)
            {
                CalendarEventItem ev = _ctx.Store.Events[i];
                if (ev.Remind && !ev.Reminded && ev.DateIso == today && !string.IsNullOrEmpty(ev.TimeText) && string.CompareOrdinal(ev.TimeText, nowHm) <= 0)
                {
                    ev.Reminded = true;
                    ScheduleSave();
                    ShowNotification("Reminder", ev.Title + (string.IsNullOrEmpty(ev.TimeText) ? "" : " (" + ev.TimeText + ")"));
                }
            }
        }

        private void PollMediaIfNeeded()
        {
            if (!_ctx.Store.Settings.IsModuleEnabled(ModuleId.Music) && !_ctx.Store.Settings.IsModuleEnabled(ModuleId.Home)) return;
            MediaTracker.PollAsync(_ctx.Store.Settings.SmtcMediaEnabled, delegate(MediaSnapshot snap)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ctx.Media = snap;
                    UpdatePillSummary();
                }));
            });
        }

        private void UpdatePillSummary()
        {
            string fmt = _ctx.Store.Settings.Use24HourClock ? "HH:mm" : "h:mm tt";
            _pillClock.Text = DateTime.Now.ToString(fmt);

            string center = "";
            if (!string.IsNullOrEmpty(_ctx.Store.Settings.BannerMessage))
            {
                center = _ctx.Store.Settings.BannerMessage;
            }
            else if (_ctx.Timer.Running)
            {
                center = _ctx.Timer.Phase + " " + _ctx.Timer.FormatDisplay();
            }
            else if (_ctx.Media != null && _ctx.Media.MetadataAvailable && !string.IsNullOrEmpty(_ctx.Media.Title))
            {
                center = "\u266B " + _ctx.Media.Title;
            }
            else if (_ctx.SystemSnap != null && _ctx.SystemSnap.CpuAvailable)
            {
                center = string.Format("CPU {0:0}% · {1:0}%", _ctx.SystemSnap.CpuPercent, _ctx.SystemSnap.MemoryPercent);
            }
            _pillCenter.Text = center;

            if (_ctx.Timer.Running && !string.IsNullOrEmpty(_ctx.Store.Settings.BannerMessage))
                _pillRight.Text = _ctx.Timer.FormatDisplay();
            else if (_ctx.SystemSnap != null && _ctx.SystemSnap.HasBattery)
                _pillRight.Text = _ctx.SystemSnap.BatteryPercent + "%" + (_ctx.SystemSnap.IsCharging ? "+" : "");
            else if (_ctx.Weather != null && _ctx.Weather.Available)
                _pillRight.Text = FormatTemp(_ctx.Weather.TempC);
            else
                _pillRight.Text = "";
            _pillRight.Visibility = string.IsNullOrEmpty(_pillRight.Text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private string FormatTemp(double c)
        {
            if (_ctx.Store.Settings.TempUnit == "F")
                return string.Format("{0:0}°F", (c * 9.0 / 5.0) + 32.0);
            return string.Format("{0:0}°C", c);
        }

        private void CaptureClipboardSafe()
        {
            if (!_ctx.Store.Settings.IsModuleEnabled(ModuleId.Clipboard)) return;
            try
            {
                if (_ctx.Store.Settings.FilterSensitiveClipboard && NativeApi.IsClipboardExcludedBySourceApp())
                    return;

                if (System.Windows.Clipboard.ContainsText())
                {
                    string txt = System.Windows.Clipboard.GetText();
                    if (string.IsNullOrEmpty(txt)) return;
                    txt = txt.Trim();
                    if (txt.Length == 0 || txt.Length > 20000) return;
                    if (txt == _lastClipboardText) return;
                    _lastClipboardText = txt;

                    if (_ctx.Store.Settings.FilterSensitiveClipboard && SensitiveClipboardFilter.LooksSensitive(txt))
                    {
                        _ctx.SaveStatus = "Skipped sensitive clipboard text";
                        return;
                    }

                    // Move duplicate to top instead of spamming history
                    for (int i = 0; i < _ctx.Store.Clipboard.Count; i++)
                    {
                        if (_ctx.Store.Clipboard[i].Kind != "image" && _ctx.Store.Clipboard[i].Text == txt)
                        {
                            ClipboardItem existing = _ctx.Store.Clipboard[i];
                            _ctx.Store.Clipboard.RemoveAt(i);
                            existing.CreatedIso = DateTime.UtcNow.ToString("o");
                            _ctx.Store.Clipboard.Insert(0, existing);
                            ScheduleSave();
                            if (_expanded && _activeModule == ModuleId.Clipboard) RenderModule(ModuleId.Clipboard);
                            return;
                        }
                    }

                    ClipboardItem item = new ClipboardItem();
                    item.Text = txt;
                    item.Kind = (txt.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || txt.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) ? "link" : "text";
                    _ctx.Store.Clipboard.Insert(0, item);
                    TrimClipboard();
                    ScheduleSave();
                    if (_expanded && _activeModule == ModuleId.Clipboard) RenderModule(ModuleId.Clipboard);
                }
                else if (System.Windows.Clipboard.ContainsImage())
                {
                    BitmapSource img = System.Windows.Clipboard.GetImage();
                    if (img == null) return;
                    int hash = img.PixelWidth * 31 + img.PixelHeight * 17;
                    if (hash == _lastClipboardHash && _ctx.Store.Clipboard.Count > 0 && _ctx.Store.Clipboard[0].Kind == "image") return;
                    _lastClipboardHash = hash;

                    _ctx.Storage.EnsureDirs();
                    string fileName = "clip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
                    string fullPath = System.IO.Path.Combine(_ctx.Storage.ImagesDir, fileName);
                    using (FileStream fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
                    {
                        PngBitmapEncoder enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(img));
                        enc.Save(fs);
                    }
                    ClipboardItem item = new ClipboardItem();
                    item.Kind = "image";
                    item.Text = string.Format("Image {0}x{1}", img.PixelWidth, img.PixelHeight);
                    item.ImagePath = fullPath;
                    _ctx.Store.Clipboard.Insert(0, item);
                    TrimClipboard();
                    ScheduleSave();
                    if (_expanded && _activeModule == ModuleId.Clipboard) RenderModule(ModuleId.Clipboard);
                }
            }
            catch { }
        }

        private void TrimClipboard()
        {
            int max = _ctx.Store.Settings.ClipboardMaxItems;
            while (_ctx.Store.Clipboard.Count > max)
            {
                int removeIdx = -1;
                for (int i = _ctx.Store.Clipboard.Count - 1; i >= 0; i--)
                {
                    if (!_ctx.Store.Clipboard[i].Pinned) { removeIdx = i; break; }
                }
                if (removeIdx < 0) break;
                ClipboardItem rem = _ctx.Store.Clipboard[removeIdx];
                if (!string.IsNullOrEmpty(rem.ImagePath) && File.Exists(rem.ImagePath))
                {
                    try { File.Delete(rem.ImagePath); } catch { }
                }
                _ctx.Store.Clipboard.RemoveAt(removeIdx);
            }
        }

        private void ScheduleSave()
        {
            _dirtySave = true;
            if (_saveTimer != null)
            {
                _saveTimer.Stop();
                _saveTimer.Start();
            }
        }

        private void PersistNow()
        {
            _dirtySave = false;
            string err;
            if (_ctx.Storage.Save(_ctx.Store, out err))
                _ctx.SaveStatus = "Saved locally " + DateTime.Now.ToString("HH:mm:ss");
            else
                _ctx.SaveStatus = "Save error: " + err;
            if (_statusFooter != null) _statusFooter.Text = _ctx.SaveStatus;
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "NotchDesk (Free Local Notch)";
            _trayIcon.Icon = SystemIcons.Application;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ToggleExpanded(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Expand / Collapse", null, delegate { ToggleExpanded(); });
            menu.Items.Add("Show / Hide Notch", null, delegate
            {
                _shellVisible = !_shellVisible;
                Visibility = _shellVisible ? Visibility.Visible : Visibility.Hidden;
            });
            menu.Items.Add("Toggle Always on Top", null, delegate
            {
                _ctx.Store.Settings.AlwaysOnTop = !_ctx.Store.Settings.AlwaysOnTop;
                Topmost = _ctx.Store.Settings.AlwaysOnTop;
                ScheduleSave();
            });
            menu.Items.Add("Toggle Dark / Light", null, delegate
            {
                _ctx.Store.Settings.ThemeMode = _ctx.Theme.IsDark ? "Light" : "Dark";
                ScheduleSave();
                ApplyThemeAndShell();
            });
            menu.Items.Add("Settings", null, delegate { SwitchModule(ModuleId.Settings, true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit NotchDesk", null, delegate
            {
                Cleanup();
                System.Windows.Application.Current.Shutdown();
            });
            _trayIcon.ContextMenuStrip = menu;
        }

        private void ShowNotification(string title, string message)
        {
            if (_trayIcon != null && _trayIcon.Visible)
            {
                try { _trayIcon.ShowBalloonTip(3500, title, message, ToolTipIcon.Info); } catch { }
            }
            _ctx.SaveStatus = title + ": " + message;
            if (_statusFooter != null) _statusFooter.Text = _ctx.SaveStatus;
        }

        public void Cleanup()
        {
            try { if (_tickTimer != null) _tickTimer.Stop(); } catch { }
            try { if (_mediaTimer != null) _mediaTimer.Stop(); } catch { }
            try { if (_saveTimer != null) _saveTimer.Stop(); } catch { }
            try { if (_ctx.LanServer != null) _ctx.LanServer.Stop(); } catch { }
            try
            {
                if (_hwndSource != null)
                {
                    NativeApi.RemoveClipboardFormatListener(_hwndSource.Handle);
                    _hwndSource.RemoveHook(WndProc);
                }
            }
            catch { }
            try { if (!_smokeTest) PersistNow(); } catch { }
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
            }
            catch { }
            if (_smokeTest && Directory.Exists(_ctx.Storage.RootDir))
            {
                try { Directory.Delete(_ctx.Storage.RootDir, true); } catch { }
            }
        }
    }
}
