using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
using System.Threading;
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
        public List<double> CpuHistory;
        public List<double> RamHistory;
        public List<double> DiskHistory;
        public List<double> WifiHistory;
        public List<double> BatteryHistory;
        public Dictionary<string, double> CurrencyRates;
        public DateTime CurrencyUpdatedLocal;
        public List<AiUsageEntry> AiEntries;
        public string SaveStatus;
        public string WinNotifStatus;
        public string LyricsTrackKey;
        public string ArtworkTrackKey;
        public BitmapImage ArtworkImage;
        public bool MusicSeeking;
        public Action RefreshCurrentView;
        public Action RebuildShell;
        public Action<ModuleId> Navigate;
        public Action SaveNow;
        public Action SaveSoon;
        public Action<string, string> Notify;
        public Action<string, string, string> Toast;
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
        private DispatcherTimer _osdPollTimer;
        private DispatcherTimer _osdHideTimer;
        private DispatcherTimer _toastHideTimer;
        private DispatcherTimer _winNotifTimer;
        private DispatcherTimer _greetingTimer;
        private HashSet<string> _seenWinNotifIds = new HashSet<string>();
        private bool _toastVisible;
        private bool _osdInit;
        private int _osdTick;
        private int _lastOsdVol = -1;
        private bool _lastOsdMuted;
        private int _lastOsdBright = -1;
        private bool _brightnessSupported = true;
        private bool _osdVisible;
        private bool _dirtySave;
        private bool _expanded;
        private bool _suppressAutoExpand;
        private bool _shellVisible = true;
        private bool _isExiting;
        private bool _cleanedUp;
        private bool _shownTrayHint;
        private ModuleId _activeModule = ModuleId.Home;
        private int _tickCount;
        private int _lastClipboardHash;
        private string _lastClipboardText = "";

        private Border _rootBorder;
        private Grid _rootStack;
        private Grid _pillGrid;
        private Grid _toastPill;
        private StackPanel _toastPillIcon;
        private TextBlock _toastPillTitle;
        private TextBlock _toastPillDetail;
        private Grid _toastExpandedBar;
        private StackPanel _toastExpIcon;
        private TextBlock _toastExpTitle;
        private TextBlock _toastExpDetail;
        private Grid _osdPill;
        private StackPanel _osdPillIcon;
        private Border _osdPillFill;
        private Grid _osdPillTrack;
        private TextBlock _osdPillText;
        private Grid _osdExpandedBar;
        private StackPanel _osdExpIcon;
        private Border _osdExpFill;
        private Grid _osdExpTrack;
        private TextBlock _osdExpText;
        private Ellipse _companionDot;
        private Border _pillArt;
        private TextBlock _pillClock;
        private TextBlock _pillCenter;
        private TextBlock _pillRight;
        private TextBlock _pillChevron;
        private Grid _expandedContainer;
        private Grid _headerBar;
        private StackPanel _headerLogoHost;
        private Border _headerDividerLeft;
        private TextBlock _headerDate;
        private StackPanel _headerBatteryHost;
        private Border _headerDividerRight;
        private StackPanel _headerActionsHost;
        private Border _dockBorder;
        private StackPanel _dockStrip;
        private ScrollViewer _contentScroll;
        private ContentControl _contentHost;
        private TextBlock _statusFooter;
        private TextBlock _moduleHeaderTitle;

        private const double CollapsedWidth = 250;
        private const double CollapsedHeight = 28;
        private const double ExpandedDefaultWidth = 680;
        private const double ExpandedDefaultHeight = 268;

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
            _ctx.CpuHistory = new List<double>();
            _ctx.RamHistory = new List<double>();
            _ctx.DiskHistory = new List<double>();
            _ctx.WifiHistory = new List<double>();
            _ctx.BatteryHistory = new List<double>();
            RecordSystemHistory(_ctx.SystemSnap);
            _ctx.CurrencyRates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            _ctx.AiEntries = new List<AiUsageEntry>();
            _ctx.SaveStatus = "Local storage ready";
            _ctx.WinNotifStatus = "Off by default (Windows 10/11 only).";
            _ctx.LyricsTrackKey = "";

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
            _ctx.Toast = delegate(string k, string t, string d) { ShowNotchToast(k, t, d); };
            _ctx.GetWindow = delegate { return this; };

            ConfigureWindow();
            BuildShellVisuals();
            ApplyThemeAndShell();
            PositionOnMonitor();

            if (!smokeTest)
            {
                string startupErr;
                if (!StartupManager.SetEnabled(_ctx.Store.Settings.LaunchAtStartup, out startupErr))
                {
                    _ctx.SaveStatus = "Startup entry error: " + startupErr;
                }
                SetupTrayIcon();
                SetupTimers();
                SourceInitialized += OnSourceInitialized;
                System.Windows.Application.Current.SessionEnding += delegate
                {
                    _isExiting = true;
                    Cleanup();
                };
                Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
                {
                    if (!_isExiting)
                    {
                        e.Cancel = true;
                        HideToTray();
                        return;
                    }
                    Cleanup();
                };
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

            _rootStack = new Grid();

            // Collapsed notch pill header
            _pillGrid = new Grid();
            _pillGrid.Height = CollapsedHeight - 5;
            _pillGrid.Margin = new Thickness(9, 0, 9, 0);
            _pillGrid.Cursor = System.Windows.Input.Cursors.Hand;
            _pillGrid.Background = System.Windows.Media.Brushes.Transparent;
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pillGrid.MouseLeftButtonUp += delegate { ToggleExpanded(true); };

            StackPanel leftPill = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _companionDot = new Ellipse { Width = 6, Height = 6, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            _pillArt = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 5, 0), Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
            _pillClock = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            leftPill.Children.Add(_companionDot);
            leftPill.Children.Add(_pillArt);
            leftPill.Children.Add(_pillClock);
            Grid.SetColumn(leftPill, 0);
            _pillGrid.Children.Add(leftPill);

            _pillCenter = new TextBlock
            {
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(5, 0, 5, 0)
            };
            Grid.SetColumn(_pillCenter, 1);
            _pillGrid.Children.Add(_pillCenter);

            StackPanel rightPill = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pillRight = new TextBlock { FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
            _pillChevron = new TextBlock { Text = "\u25BE", FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            rightPill.Children.Add(_pillRight);
            rightPill.Children.Add(_pillChevron);
            Grid.SetColumn(rightPill, 2);
            _pillGrid.Children.Add(rightPill);

            _rootStack.Children.Add(_pillGrid);

            // Compact notch notification toast (matches reference: icon + bold title + muted detail + dismiss)
            _toastPill = new Grid();
            _toastPill.Height = CollapsedHeight - 5;
            _toastPill.Margin = new Thickness(9, 0, 7, 0);
            _toastPill.Visibility = Visibility.Collapsed;
            _toastPill.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _toastPill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _toastPill.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _toastPillIcon = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            Grid.SetColumn(_toastPillIcon, 0);
            _toastPill.Children.Add(_toastPillIcon);
            StackPanel toastTextCol = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
            _toastPillTitle = new TextBlock { FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 100 };
            _toastPillDetail = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 88 };
            toastTextCol.Children.Add(_toastPillTitle);
            toastTextCol.Children.Add(_toastPillDetail);
            Grid.SetColumn(toastTextCol, 1);
            _toastPill.Children.Add(toastTextCol);
            System.Windows.Controls.Button toastClose = new System.Windows.Controls.Button
            {
                Content = "\u2715",
                FontSize = 9.5,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 2, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Dismiss notification"
            };
            toastClose.Foreground = System.Windows.Media.Brushes.Gray;
            toastClose.Click += delegate { HideNotchToast(); };
            Grid.SetColumn(toastClose, 2);
            _toastPill.Children.Add(toastClose);
            _rootStack.Children.Add(_toastPill);

            // Temporary Volume / Brightness OSD inside collapsed notch pill
            _osdPill = new Grid();
            _osdPill.Height = CollapsedHeight - 5;
            _osdPill.Margin = new Thickness(10, 0, 10, 0);
            _osdPill.Visibility = Visibility.Collapsed;
            _osdPill.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _osdPill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _osdPill.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _osdPillIcon = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(_osdPillIcon, 0);
            _osdPill.Children.Add(_osdPillIcon);

            _osdPillTrack = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center };
            Border osdPillTrackBg = new Border { CornerRadius = new CornerRadius(3), Height = 6 };
            osdPillTrackBg.Tag = "osdTrack";
            _osdPillFill = new Border { CornerRadius = new CornerRadius(3), Height = 6, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Width = 0 };
            _osdPillTrack.Children.Add(osdPillTrackBg);
            _osdPillTrack.Children.Add(_osdPillFill);
            Grid.SetColumn(_osdPillTrack, 1);
            _osdPill.Children.Add(_osdPillTrack);

            _osdPillText = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), MinWidth = 28, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(_osdPillText, 2);
            _osdPill.Children.Add(_osdPillText);
            _rootStack.Children.Add(_osdPill);

            // Expanded panel body (Grid root constrains height so dock stays pinned at bottom on every tab)
            _expandedContainer = new Grid();
            _expandedContainer.Visibility = Visibility.Collapsed;
            _expandedContainer.Margin = new Thickness(14, 10, 14, 11);
            _expandedContainer.VerticalAlignment = VerticalAlignment.Stretch;
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) }); // fixed top header
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // scrollable content
            _expandedContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(50) }); // fixed bottom icon dock

            // Single-row clean header bar
            _headerBar = new Grid { Margin = new Thickness(2, 0, 2, 10) };
            _headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel headerLeft = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _headerLogoHost = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            _moduleHeaderTitle = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _headerDividerLeft = new Border { Width = 1, Height = 16, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            _headerDate = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            headerLeft.Children.Add(_headerLogoHost);
            headerLeft.Children.Add(_moduleHeaderTitle);
            headerLeft.Children.Add(_headerDividerLeft);
            headerLeft.Children.Add(_headerDate);
            Grid.SetColumn(headerLeft, 0);
            _headerBar.Children.Add(headerLeft);

            // Temporary Volume / Brightness OSD inline in the expanded header center
            _osdExpandedBar = new Grid
            {
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(12, 0, 12, 0),
                Width = 170
            };
            _osdExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _osdExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _osdExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _osdExpIcon = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            Grid.SetColumn(_osdExpIcon, 0);
            _osdExpandedBar.Children.Add(_osdExpIcon);
            _osdExpTrack = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center };
            Border osdExpBg = new Border { CornerRadius = new CornerRadius(3), Height = 6 };
            osdExpBg.Tag = "osdTrack";
            _osdExpFill = new Border { CornerRadius = new CornerRadius(3), Height = 6, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Width = 0 };
            _osdExpTrack.Children.Add(osdExpBg);
            _osdExpTrack.Children.Add(_osdExpFill);
            Grid.SetColumn(_osdExpTrack, 1);
            _osdExpandedBar.Children.Add(_osdExpTrack);
            _osdExpText = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0), MinWidth = 30, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(_osdExpText, 2);
            _osdExpandedBar.Children.Add(_osdExpText);
            Grid.SetColumn(_osdExpandedBar, 1);
            _headerBar.Children.Add(_osdExpandedBar);

            // Compact inline notification toast in expanded header center (zero panel resizing)
            _toastExpandedBar = new Grid
            {
                Visibility = Visibility.Collapsed,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0),
                MaxWidth = 225
            };
            _toastExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _toastExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _toastExpandedBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _toastExpIcon = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            Grid.SetColumn(_toastExpIcon, 0);
            _toastExpandedBar.Children.Add(_toastExpIcon);
            StackPanel expTxt = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _toastExpTitle = new TextBlock { FontSize = 11, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 95 };
            _toastExpDetail = new TextBlock { FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 85 };
            expTxt.Children.Add(_toastExpTitle);
            expTxt.Children.Add(_toastExpDetail);
            Grid.SetColumn(expTxt, 1);
            _toastExpandedBar.Children.Add(expTxt);
            System.Windows.Controls.Button toastExpClose = new System.Windows.Controls.Button
            {
                Content = "\u2715",
                FontSize = 9.5,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(5, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Dismiss notification"
            };
            toastExpClose.Foreground = System.Windows.Media.Brushes.Gray;
            toastExpClose.Click += delegate { HideNotchToast(); };
            Grid.SetColumn(toastExpClose, 2);
            _toastExpandedBar.Children.Add(toastExpClose);
            Grid.SetColumn(_toastExpandedBar, 1);
            _headerBar.Children.Add(_toastExpandedBar);

            StackPanel headerRight = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _headerBatteryHost = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _headerDividerRight = new Border { Width = 1, Height = 16, Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _headerActionsHost = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headerRight.Children.Add(_headerBatteryHost);
            headerRight.Children.Add(_headerDividerRight);
            headerRight.Children.Add(_headerActionsHost);
            Grid.SetColumn(headerRight, 2);
            _headerBar.Children.Add(headerRight);
            Grid.SetRow(_headerBar, 0);
            _expandedContainer.Children.Add(_headerBar);

            _contentHost = new ContentControl();
            _contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalAlignment = VerticalAlignment.Stretch,
                Content = _contentHost,
                Padding = new Thickness(0, 0, 2, 0)
            };
            Grid.SetRow(_contentScroll, 1);
            _expandedContainer.Children.Add(_contentScroll);

            // Bottom icon navigation dock (pinned to exact fixed height & position across all tabs)
            _dockBorder = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Margin = new Thickness(0, 9, 0, 0),
                Padding = new Thickness(0, 8, 0, 0),
                Height = 41,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            ScrollViewer dockScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalAlignment = VerticalAlignment.Center
            };
            _dockStrip = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            dockScroll.Content = _dockStrip;
            _dockBorder.Child = dockScroll;
            Grid.SetRow(_dockBorder, 2);
            _expandedContainer.Children.Add(_dockBorder);

            _statusFooter = new TextBlock
            {
                Visibility = Visibility.Collapsed
            };
            _dockBorder.ToolTip = "";

            _rootStack.Children.Add(_expandedContainer);
            _rootBorder.Child = _rootStack;
            Content = _rootBorder;
        }

        private void ApplyThemeAndShell()
        {
            _ctx.Theme = ThemeManager.Build(_ctx.Store.Settings.ThemeMode, _ctx.Store.Settings.AccentHex, _ctx.Store.Settings.LiquidGlassEnabled);
            ThemePalette p = _ctx.Theme;
            Topmost = _ctx.Store.Settings.AlwaysOnTop;

            _rootBorder.Background = p.ShellBg;
            _rootBorder.CornerRadius = _expanded ? new CornerRadius(0, 0, 26, 26) : new CornerRadius(0, 0, 14, 14);
            _rootBorder.BorderBrush = p.IsGlass ? p.ShellBorder : (_ctx.Store.Settings.EdgeLighting ? p.Accent : p.ShellBorder);

            if (p.IsGlass)
            {
                DropShadowEffect glassShadow = new DropShadowEffect();
                glassShadow.Color = Colors.Black;
                glassShadow.BlurRadius = 20;
                glassShadow.ShadowDepth = 4;
                glassShadow.Opacity = p.IsDark ? 0.42 : 0.22;
                _rootBorder.Effect = glassShadow;
                if (!_smokeTest)
                {
                    DoubleAnimation fade = new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(220));
                    _rootBorder.BeginAnimation(OpacityProperty, fade);
                }
            }
            else if (_ctx.Store.Settings.EdgeLighting)
            {
                DropShadowEffect glow = new DropShadowEffect();
                glow.Color = p.AccentColor;
                glow.BlurRadius = 14;
                glow.ShadowDepth = 0;
                glow.Opacity = 0.28;
                _rootBorder.Effect = glow;
            }
            else
            {
                DropShadowEffect soft = new DropShadowEffect();
                soft.Color = Colors.Black;
                soft.BlurRadius = 18;
                soft.ShadowDepth = 4;
                soft.Opacity = 0.45;
                _rootBorder.Effect = soft;
            }

            _toastPillTitle.Foreground = p.TextPrimary;
            _toastPillDetail.Foreground = p.TextMuted;
            _toastExpTitle.Foreground = p.TextPrimary;
            _toastExpDetail.Foreground = p.TextMuted;

            _pillClock.Foreground = p.TextPrimary;
            _pillCenter.Foreground = p.TextMuted;
            _pillRight.Foreground = p.Success;
            _pillChevron.Foreground = p.TextMuted;
            _moduleHeaderTitle.Foreground = p.TextPrimary;
            _headerDate.Foreground = p.TextMuted;
            _headerDividerLeft.Background = p.Divider;
            _headerDividerRight.Background = p.Divider;
            _dockBorder.BorderBrush = p.Divider;
            _statusFooter.Foreground = p.TextMuted;
            _osdPillText.Foreground = p.TextPrimary;
            _osdPillFill.Background = p.ActiveTileBg;
            _osdExpText.Foreground = p.TextPrimary;
            _osdExpFill.Background = p.ActiveTileBg;
            if (_osdPillTrack.Children.Count > 0 && _osdPillTrack.Children[0] is Border)
                ((Border)_osdPillTrack.Children[0]).Background = p.TrackBg;
            if (_osdExpTrack.Children.Count > 0 && _osdExpTrack.Children[0] is Border)
                ((Border)_osdExpTrack.Children[0]).Background = p.TrackBg;
            _companionDot.Fill = p.ActiveTileBg;
            _companionDot.Visibility = _ctx.Store.Settings.CompanionEnabled ? Visibility.Visible : Visibility.Collapsed;

            _headerLogoHost.Children.Clear();
            _headerLogoHost.Children.Add(ThemeManager.BuildBrandBadge(p));

            UpdateHeaderStatus();
            RebuildHeaderActions();
            UpdateCompanionAnimation();
            RebuildTabs();
            UpdatePillSummary();
            if (_expanded) RenderModule(_activeModule);
            PositionOnMonitor();
        }

        private void UpdateHeaderStatus()
        {
            ThemePalette p = _ctx.Theme;
            _headerDate.Text = DateTime.Now.ToString("dddd, d MMM");
            _headerBatteryHost.Children.Clear();

            if (_ctx.SystemSnap != null && _ctx.SystemSnap.HasBattery)
            {
                TextBlock pct = new TextBlock
                {
                    Text = _ctx.SystemSnap.BatteryPercent + "%",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0)
                };
                _headerBatteryHost.Children.Add(pct);

                Border batBody = new Border
                {
                    Width = 22,
                    Height = 12,
                    CornerRadius = new CornerRadius(3),
                    Background = _ctx.SystemSnap.IsCharging ? p.Success : p.TrackBg,
                    BorderBrush = _ctx.SystemSnap.IsCharging ? p.Success : p.IconMuted,
                    BorderThickness = new Thickness(1),
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (_ctx.SystemSnap.IsCharging)
                {
                    batBody.Child = ThemeManager.VectorIcon("M13,2 L6,13 H12 L11,22 L18,11 H12 Z", System.Windows.Media.Brushes.White, 8, 1, true);
                }
                else
                {
                    Border fill = new Border
                    {
                        Width = Math.Max(2, 18.0 * _ctx.SystemSnap.BatteryPercent / 100.0),
                        Height = 8,
                        CornerRadius = new CornerRadius(1.5),
                        Background = _ctx.SystemSnap.BatteryPercent <= 20 ? p.Danger : p.TextPrimary,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                        Margin = new Thickness(1)
                    };
                    batBody.Child = fill;
                }
                _headerBatteryHost.Children.Add(batBody);
                _headerBatteryHost.Children.Add(new Border
                {
                    Width = 2,
                    Height = 5,
                    CornerRadius = new CornerRadius(0, 1, 1, 0),
                    Background = p.IconMuted,
                    Margin = new Thickness(1, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else
            {
                _headerBatteryHost.Children.Add(new TextBlock
                {
                    Text = "AC Power",
                    FontSize = 11.5,
                    Foreground = p.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
        }

        private void RebuildHeaderActions()
        {
            ThemePalette p = _ctx.Theme;
            _headerActionsHost.Children.Clear();
            _headerActionsHost.Children.Add(ThemeManager.IconBtn(
                p,
                ThemeManager.VectorIcon(ThemeManager.IconNoteSmall, p.IconMuted, 15, 1.65),
                "Quick Notes",
                delegate { SwitchModule(ModuleId.Notes, true); },
                false, 30, 8));
            _headerActionsHost.Children.Add(ThemeManager.IconBtn(
                p,
                ThemeManager.VectorIcon(ThemeManager.IconPin, _ctx.Store.Settings.AlwaysOnTop ? p.TextPrimary : p.IconMuted, 15, 1.65),
                _ctx.Store.Settings.AlwaysOnTop ? "Always on Top: ON (click to unpin)" : "Always on Top: OFF (click to pin)",
                delegate
                {
                    _ctx.Store.Settings.AlwaysOnTop = !_ctx.Store.Settings.AlwaysOnTop;
                    Topmost = _ctx.Store.Settings.AlwaysOnTop;
                    ScheduleSave();
                    ApplyThemeAndShell();
                },
                false, 30, 8));
            _headerActionsHost.Children.Add(ThemeManager.IconBtn(
                p,
                ThemeManager.VectorIcon(ThemeManager.GetModulePathData(ModuleId.Settings), p.IconMuted, 15, 1.65),
                "Settings",
                delegate { SwitchModule(ModuleId.Settings, true); },
                _activeModule == ModuleId.Settings, 30, 8));
            _headerActionsHost.Children.Add(ThemeManager.IconBtn(
                p,
                ThemeManager.VectorIcon(ThemeManager.IconClose, p.IconMuted, 14, 1.8),
                "Hide to system tray (keeps running)",
                delegate { HideToTray(); },
                false, 30, 8));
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
            _dockStrip.Children.Clear();
            ThemePalette p = _ctx.Theme;
            ModuleId[] dockOrder = new ModuleId[]
            {
                ModuleId.Home, ModuleId.System, ModuleId.Clipboard, ModuleId.Notes, ModuleId.Focus,
                ModuleId.Files, ModuleId.Weather, ModuleId.Clock, ModuleId.Converter, ModuleId.Links,
                ModuleId.Banner, ModuleId.ScreenTime, ModuleId.Calendar, ModuleId.Music,
                ModuleId.AiUsage
            };
            for (int i = 0; i < dockOrder.Length; i++)
            {
                ModuleId id = dockOrder[i];
                if (!_ctx.Store.Settings.IsModuleEnabled(id)) continue;
                ModuleMeta meta = ModuleCatalog.Find(id);
                bool active = (id == _activeModule);
                UIElement icon = ThemeManager.VectorIcon(
                    ThemeManager.GetModulePathData(id),
                    active ? p.ActiveTileFg : p.IconMuted,
                    14.5,
                    1.65);
                ModuleId target = id;
                _dockStrip.Children.Add(ThemeManager.IconBtn(
                    p,
                    icon,
                    meta.Label,
                    delegate { SwitchModule(target, false); },
                    active,
                    32,
                    9));
            }
            _dockStrip.Children.Add(new Border
            {
                Width = 1,
                Height = 16,
                Background = p.Divider,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _dockStrip.Children.Add(ThemeManager.IconBtn(
                p,
                ThemeManager.VectorIcon(ThemeManager.IconPlus, _activeModule == ModuleId.Settings ? p.ActiveTileFg : p.IconMuted, 14.5, 1.7),
                "Manage Modules & Settings",
                delegate { SwitchModule(ModuleId.Settings, false); },
                _activeModule == ModuleId.Settings,
                32,
                9));
        }

        private void SwitchModule(ModuleId id, bool forceExpand)
        {
            if (!_ctx.Store.Settings.IsModuleEnabled(id)) id = ModuleId.Home;
            _activeModule = id;
            if (forceExpand && !_expanded) SetExpanded(true);
            RebuildTabs();
            RebuildHeaderActions();
            RenderModule(id);
        }

        private void RenderModule(ModuleId id)
        {
            ModuleMeta meta = ModuleCatalog.Find(id);
            _moduleHeaderTitle.Text = meta.Label;
            UpdateHeaderStatus();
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
                case ModuleId.Music: return ModulesB.BuildMusic(_ctx);
                case ModuleId.Settings: return ModulesB.BuildSettings(_ctx);
                default: return ModulesA.BuildHome(_ctx);
            }
        }

        public int SmokeVerifyAllModules()
        {
            if (CollapsedWidth != 250 || CollapsedHeight != 28)
                throw new InvalidOperationException("Unexpected collapsed notch dimensions.");
            if (ExpandedDefaultWidth != 680 || ExpandedDefaultHeight != 268)
                throw new InvalidOperationException("Unexpected expanded panel dimensions.");
            if (!_ctx.Store.Settings.AutoCollapseOnLeave)
                throw new InvalidOperationException("Expected AutoCollapseOnLeave enabled by default.");
            if (_expandedContainer.RowDefinitions[2].Height.Value != 50 || _dockBorder.Height != 41)
                throw new InvalidOperationException("Bottom icon dock height must remain fixed.");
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
            _pillGrid.Visibility = (!expand && !_osdVisible && !_toastVisible) ? Visibility.Visible : Visibility.Collapsed;
            _toastPill.Visibility = (!expand && !_osdVisible && _toastVisible) ? Visibility.Visible : Visibility.Collapsed;
            _toastExpandedBar.Visibility = (expand && !_osdVisible && _toastVisible) ? Visibility.Visible : Visibility.Collapsed;
            _osdPill.Visibility = (!expand && _osdVisible) ? Visibility.Visible : Visibility.Collapsed;
            _osdExpandedBar.Visibility = (expand && _osdVisible) ? Visibility.Visible : Visibility.Collapsed;
            _expandedContainer.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
            _rootBorder.CornerRadius = expand ? new CornerRadius(0, 0, 26, 26) : new CornerRadius(0, 0, 14, 14);
            if (expand)
            {
                bool hadWifi = _ctx.SystemSnap.WifiAvailable || !string.IsNullOrEmpty(_ctx.SystemSnap.WifiText);
                _ctx.SystemSnap = NativeApi.SampleSystem(true);
                RecordSystemHistory(_ctx.SystemSnap);
                RebuildHeaderActions();
                RenderModule(_activeModule);
                if (!hadWifi) UpdateHeaderStatus();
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

                double targetW = _expanded ? Math.Min(ExpandedDefaultWidth, Math.Max(420, areaWidth - 24)) : Math.Min(CollapsedWidth, Math.Max(220, areaWidth - 24));
                double targetH = _expanded ? Math.Min(ExpandedDefaultHeight, Math.Max(220, areaHeight - 16)) : CollapsedHeight;

                SizeToContent = SizeToContent.Manual;
                Width = targetW;
                MaxHeight = targetH;
                Height = targetH;
                Left = areaLeft + (screen.Bounds.Width * sx - targetW) / 2.0;
                Top = areaTop;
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
            _mediaTimer.Interval = TimeSpan.FromSeconds(2);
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

            _osdHideTimer = new DispatcherTimer();
            _osdHideTimer.Interval = TimeSpan.FromMilliseconds(1600);
            _osdHideTimer.Tick += delegate
            {
                _osdHideTimer.Stop();
                HideOsd();
            };

            _osdPollTimer = new DispatcherTimer();
            _osdPollTimer.Interval = TimeSpan.FromMilliseconds(220);
            _osdPollTimer.Tick += OnOsdPollTick;
            _osdPollTimer.Start();

            _toastHideTimer = new DispatcherTimer();
            _toastHideTimer.Interval = TimeSpan.FromMilliseconds(3800);
            _toastHideTimer.Tick += delegate
            {
                _toastHideTimer.Stop();
                HideNotchToast();
            };

            _winNotifTimer = new DispatcherTimer();
            _winNotifTimer.Interval = TimeSpan.FromSeconds(8);
            _winNotifTimer.Tick += delegate { PollWindowsNotifications(); };
            _winNotifTimer.Start();

            _greetingTimer = new DispatcherTimer();
            _greetingTimer.Interval = TimeSpan.FromMilliseconds(750);
            _greetingTimer.Tick += delegate
            {
                _greetingTimer.Stop();
                if (_ctx.Store.Settings.BuddyGreetingEnabled && _ctx.Store.Settings.ShowNotchNotifications)
                {
                    string greet = BuddyGreeting.GetGreeting(DateTime.Now, _ctx.Store.Settings.BuddyUserName);
                    ShowNotchToast("buddy", greet, "");
                }
            };
            _greetingTimer.Start();
        }

        private void PollWindowsNotifications()
        {
            if (!_ctx.Store.Settings.ShowWindowsNotificationsInNotch || !_ctx.Store.Settings.ShowNotchNotifications) return;
            WindowsNotificationBridge.PollAsync(true, delegate(List<NotchNotificationItem> list, string status)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _ctx.WinNotifStatus = status;
                    if (list == null || list.Count == 0) return;
                    // Seed existing notifications on very first poll to avoid spamming old history.
                    bool firstSeed = (_seenWinNotifIds.Count == 0);
                    for (int i = 0; i < list.Count; i++)
                    {
                        NotchNotificationItem n = list[i];
                        if (_seenWinNotifIds.Contains(n.Id)) continue;
                        _seenWinNotifIds.Add(n.Id);
                        if (!firstSeed) ShowNotchToast("win", n.Title, n.Detail);
                    }
                    if (_seenWinNotifIds.Count > 200) _seenWinNotifIds.Clear();
                }));
            });
        }

        private void ShowNotchToast(string kind, string title, string detail)
        {
            if (!_ctx.Store.Settings.ShowNotchNotifications) return;
            ThemePalette p = _ctx.Theme;
            UIElement iconEl = BuildToastIcon(p, kind);
            _toastPillIcon.Children.Clear();
            _toastPillIcon.Children.Add(iconEl);
            _toastPillTitle.Text = title ?? "";
            _toastPillDetail.Text = string.IsNullOrEmpty(detail) ? "" : ("· " + detail);
            _toastPillDetail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;

            _toastExpIcon.Children.Clear();
            _toastExpIcon.Children.Add(BuildToastIcon(p, kind));
            _toastExpTitle.Text = title ?? "";
            _toastExpDetail.Text = string.IsNullOrEmpty(detail) ? "" : ("· " + detail);
            _toastExpDetail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;

            _toastVisible = true;
            if (!_osdVisible)
            {
                if (_expanded)
                {
                    _toastExpandedBar.Visibility = Visibility.Visible;
                }
                else
                {
                    _pillGrid.Visibility = Visibility.Collapsed;
                    _toastPill.Visibility = Visibility.Visible;
                }
                if (!_smokeTest)
                {
                    DoubleAnimation fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180));
                    (_expanded ? (UIElement)_toastExpandedBar : _toastPill).BeginAnimation(OpacityProperty, fade);
                }
            }
            if (_toastHideTimer != null)
            {
                _toastHideTimer.Stop();
                _toastHideTimer.Start();
            }
        }

        private UIElement BuildToastIcon(ThemePalette p, string kind)
        {
            if (kind == "buddy") return ThemeManager.BuildBuddyMini(p);
            if (kind == "clip") return ThemeManager.VectorIcon(ThemeManager.GetModulePathData(ModuleId.Clipboard), p.TextPrimary, 14, 1.65);
            if (kind == "file") return ThemeManager.VectorIcon(ThemeManager.IconDownload, p.TextPrimary, 14, 1.65);
            if (kind == "timer") return ThemeManager.VectorIcon(ThemeManager.GetModulePathData(ModuleId.Focus), p.TextPrimary, 14, 1.65);
            return ThemeManager.VectorIcon(ThemeManager.IconBell, p.TextPrimary, 14, 1.65);
        }

        private void HideNotchToast()
        {
            _toastVisible = false;
            _toastPill.Visibility = Visibility.Collapsed;
            _toastExpandedBar.Visibility = Visibility.Collapsed;
            if (!_expanded && !_osdVisible) _pillGrid.Visibility = Visibility.Visible;
        }

        private void OnOsdPollTick(object sender, EventArgs e)
        {
            _osdTick++;
            int vol;
            bool muted;
            bool hasVol = CoreAudioVolume.TryGet(out vol, out muted);

            int bri = _lastOsdBright;
            bool hasBri = false;
            if (_brightnessSupported && (_osdTick == 1 || _osdTick % 4 == 0))
            {
                hasBri = NativeApi.TryGetBrightnessPercent(out bri);
                if (!hasBri && _osdTick == 1) _brightnessSupported = false;
            }

            if (!_osdInit)
            {
                if (hasVol) { _lastOsdVol = vol; _lastOsdMuted = muted; }
                if (hasBri) { _lastOsdBright = bri; }
                _osdInit = true;
                return;
            }

            if (hasVol && (vol != _lastOsdVol || muted != _lastOsdMuted))
            {
                _lastOsdVol = vol;
                _lastOsdMuted = muted;
                ShowOsd(false, vol, muted);
                return;
            }

            if (hasBri && bri != _lastOsdBright)
            {
                _lastOsdBright = bri;
                ShowOsd(true, bri, false);
            }
        }

        private void ShowOsd(bool isBrightness, int percent, bool muted)
        {
            ThemePalette p = _ctx.Theme;
            int clamped = Math.Max(0, Math.Min(100, percent));
            string iconPath = isBrightness ? ThemeManager.IconSun : (muted ? ThemeManager.IconVolumeMute : ThemeManager.IconVolume);
            string label = (!isBrightness && muted) ? "Mute" : (clamped + "%");

            _osdPillIcon.Children.Clear();
            _osdPillIcon.Children.Add(ThemeManager.VectorIcon(iconPath, p.TextPrimary, 14, 1.7));
            _osdPillText.Text = label;
            double pillTrackW = Math.Max(60, CollapsedWidth - 94);
            _osdPillFill.Width = (!isBrightness && muted) ? 0 : Math.Round(pillTrackW * clamped / 100.0);

            _osdExpIcon.Children.Clear();
            _osdExpIcon.Children.Add(ThemeManager.VectorIcon(iconPath, p.TextPrimary, 14, 1.7));
            _osdExpText.Text = label;
            double expTrackW = 92;
            _osdExpFill.Width = (!isBrightness && muted) ? 0 : Math.Round(expTrackW * clamped / 100.0);

            _osdVisible = true;
            if (_expanded)
            {
                _toastExpandedBar.Visibility = Visibility.Collapsed;
                _osdExpandedBar.Visibility = Visibility.Visible;
            }
            else
            {
                _pillGrid.Visibility = Visibility.Collapsed;
                _toastPill.Visibility = Visibility.Collapsed;
                _osdPill.Visibility = Visibility.Visible;
            }

            _osdHideTimer.Stop();
            _osdHideTimer.Start();
        }

        private void HideOsd()
        {
            _osdVisible = false;
            _osdPill.Visibility = Visibility.Collapsed;
            _osdExpandedBar.Visibility = Visibility.Collapsed;
            if (_expanded)
            {
                if (_toastVisible) _toastExpandedBar.Visibility = Visibility.Visible;
            }
            else
            {
                if (_toastVisible) _toastPill.Visibility = Visibility.Visible;
                else _pillGrid.Visibility = Visibility.Visible;
            }
        }

        private void RecordSystemHistory(SystemSnapshot s)
        {
            if (s == null) return;
            if (s.CpuAvailable) PushSample(_ctx.CpuHistory, s.CpuPercent);
            if (s.MemoryAvailable) PushSample(_ctx.RamHistory, s.MemoryPercent);
            if (s.DiskAvailable) PushSample(_ctx.DiskHistory, s.DiskPercent);
            if (s.WifiSignalAvailable) PushSample(_ctx.WifiHistory, s.WifiSignalPercent);
            if (s.HasBattery) PushSample(_ctx.BatteryHistory, s.BatteryPercent);
        }

        private static void PushSample(List<double> list, double value)
        {
            if (list == null) return;
            list.Add(Math.Max(0, Math.Min(100, value)));
            while (list.Count > 30) list.RemoveAt(0);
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
                    fresh.WifiSignalAvailable = _ctx.SystemSnap.WifiSignalAvailable;
                    fresh.WifiSignalPercent = _ctx.SystemSnap.WifiSignalPercent;
                }
                _ctx.SystemSnap = fresh;
                RecordSystemHistory(fresh);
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
                if (_activeModule == ModuleId.Clock || _activeModule == ModuleId.Focus || (_activeModule == ModuleId.Music && _ctx.Media != null && _ctx.Media.MetadataAvailable))
                {
                    if (_activeModule == ModuleId.Clock || _ctx.Timer.Running || (_activeModule == ModuleId.Music && !_ctx.MusicSeeking && _ctx.Media.HasTimeline))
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
            bool needArt = (_ctx.Media == null || !_ctx.Media.MetadataAvailable || _ctx.ArtworkTrackKey != _ctx.LyricsTrackKey || string.IsNullOrEmpty(_ctx.Media.ArtworkBase64));
            MediaTracker.PollAsync(_ctx.Store.Settings.SmtcMediaEnabled, needArt, delegate(MediaSnapshot snap)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    string key = (snap.Title ?? "") + "|" + (snap.Artist ?? "");
                    bool sameTrack = (snap.MetadataAvailable && !string.IsNullOrEmpty(snap.Title) && key == _ctx.LyricsTrackKey && _ctx.Media != null);
                    if (sameTrack)
                    {
                        snap.SyncedLyrics = _ctx.Media.SyncedLyrics;
                        snap.LyricsStatus = _ctx.Media.LyricsStatus;
                        if (string.IsNullOrEmpty(snap.ArtworkBase64))
                            snap.ArtworkBase64 = _ctx.Media.ArtworkBase64;
                        else
                        {
                            _ctx.ArtworkImage = ThemeManager.DecodeArtwork(snap.ArtworkBase64);
                            _ctx.ArtworkTrackKey = key;
                        }
                    }
                    else if (snap.MetadataAvailable && !string.IsNullOrEmpty(snap.Title))
                    {
                        _ctx.LyricsTrackKey = key;
                        _ctx.ArtworkTrackKey = !string.IsNullOrEmpty(snap.ArtworkBase64) ? key : "";
                        _ctx.ArtworkImage = ThemeManager.DecodeArtwork(snap.ArtworkBase64);

                        if (_ctx.Store.Settings.LyricsOnlineEnabled)
                        {
                            snap.LyricsStatus = "Looking up lyrics...";
                            string qt = snap.Title;
                            string qa = snap.Artist;
                            double qd = snap.DurationSeconds;
                            string qk = key;
                            ThreadPool.QueueUserWorkItem(delegate
                            {
                                string err;
                                List<LyricLine> lines = NetworkClients.FetchSyncedLyrics(qt, qa, qd, out err);
                                Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    if (_ctx.LyricsTrackKey != qk || _ctx.Media == null) return;
                                    _ctx.Media.SyncedLyrics = lines;
                                    _ctx.Media.LyricsStatus = string.IsNullOrEmpty(err) ? "Synced via LRCLIB" : "Lyrics unavailable";
                                    if (_expanded && _activeModule == ModuleId.Music && !_ctx.MusicSeeking) RenderModule(ModuleId.Music);
                                    UpdatePillSummary();
                                }));
                            });
                        }
                        else
                        {
                            snap.LyricsStatus = "Lyrics unavailable (online LRCLIB lookup is off)";
                        }
                    }
                    else
                    {
                        _ctx.LyricsTrackKey = "";
                        _ctx.ArtworkTrackKey = "";
                        _ctx.ArtworkImage = null;
                    }
                    _ctx.Media = snap;
                    UpdatePillSummary();
                    if (_expanded && _activeModule == ModuleId.Music && !_ctx.MusicSeeking && !sameTrack)
                        RenderModule(ModuleId.Music);
                }));
            });
        }

        private void UpdatePillSummary()
        {
            string fmt = _ctx.Store.Settings.Use24HourClock ? "HH:mm" : "h:mm tt";
            _pillClock.Text = DateTime.Now.ToString(fmt);

            bool mediaPlaying = _ctx.Media != null && _ctx.Media.MetadataAvailable && !string.IsNullOrEmpty(_ctx.Media.Title) &&
                                string.Equals(_ctx.Media.Status, "Playing", StringComparison.OrdinalIgnoreCase);

            if (mediaPlaying && _ctx.ArtworkImage != null)
            {
                _pillArt.Background = new ImageBrush(_ctx.ArtworkImage) { Stretch = Stretch.UniformToFill };
                _pillArt.Visibility = Visibility.Visible;
                _companionDot.Visibility = Visibility.Collapsed;
            }
            else
            {
                _pillArt.Visibility = Visibility.Collapsed;
                _companionDot.Visibility = _ctx.Store.Settings.CompanionEnabled ? Visibility.Visible : Visibility.Collapsed;
            }

            string center = "";
            if (!string.IsNullOrEmpty(_ctx.Store.Settings.BannerMessage))
            {
                center = _ctx.Store.Settings.BannerMessage;
            }
            else if (_ctx.Timer.Running)
            {
                center = _ctx.Timer.Phase + " " + _ctx.Timer.FormatDisplay();
            }
            else if (mediaPlaying)
            {
                if (_ctx.Media.SyncedLyrics != null && _ctx.Media.SyncedLyrics.Count > 0 && _ctx.Media.HasTimeline)
                {
                    double pos = _ctx.Media.PositionSeconds + Math.Max(0, (DateTime.UtcNow - _ctx.Media.SampledUtc).TotalSeconds);
                    int li = LrcParser.FindActiveIndex(_ctx.Media.SyncedLyrics, pos);
                    center = li >= 0 ? _ctx.Media.SyncedLyrics[li].Text : ("\u266B " + _ctx.Media.Title);
                }
                else
                {
                    center = "\u266B " + _ctx.Media.Title;
                }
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
                    ShowNotchToast("clip", "Copied", item.Kind == "link" ? "Link" : "Text");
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
                    ShowNotchToast("clip", "Copied", "Image");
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

        private void HideToTray()
        {
            _suppressAutoExpand = true;
            SetExpanded(false);
            _shellVisible = false;
            Visibility = Visibility.Hidden;
            if (!_shownTrayHint)
            {
                _shownTrayHint = true;
                ShowNotification("NotchDesk", "Still running in the system tray. Double-click the tray icon to reopen, or right-click → Exit NotchDesk to quit.");
            }
        }

        private void ShowFromTray(bool expand)
        {
            _suppressAutoExpand = false;
            _shellVisible = true;
            Visibility = Visibility.Visible;
            PositionOnMonitor();
            if (expand)
            {
                SetExpanded(true);
            }
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "NotchDesk (Free Local Notch)";
            _trayIcon.Icon = SystemIcons.Application;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate
            {
                if (!_shellVisible) ShowFromTray(true);
                else ToggleExpanded();
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripItem toggleVisItem = menu.Items.Add("Hide Notch", null, delegate
            {
                if (_shellVisible) HideToTray();
                else ShowFromTray(false);
            });
            menu.Items.Add("Expand / Collapse", null, delegate
            {
                if (!_shellVisible) ShowFromTray(true);
                else ToggleExpanded();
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
            menu.Items.Add("Settings", null, delegate
            {
                if (!_shellVisible) ShowFromTray(true);
                SwitchModule(ModuleId.Settings, true);
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit NotchDesk", null, delegate
            {
                _isExiting = true;
                Cleanup();
                System.Windows.Application.Current.Shutdown();
            });
            menu.Opening += delegate
            {
                toggleVisItem.Text = _shellVisible ? "Hide Notch" : "Show Notch";
            };
            _trayIcon.ContextMenuStrip = menu;
        }

        private void ShowNotification(string title, string message)
        {
            if (_ctx.Store.Settings.ShowNotchNotifications)
            {
                string kind = "info";
                if ((title ?? "").IndexOf("Timer", StringComparison.OrdinalIgnoreCase) >= 0) kind = "timer";
                else if ((title ?? "").IndexOf("File", StringComparison.OrdinalIgnoreCase) >= 0) kind = "file";
                else if ((title ?? "").IndexOf("Clipboard", StringComparison.OrdinalIgnoreCase) >= 0) kind = "clip";
                ShowNotchToast(kind, title, message);
            }
            if (_ctx.Store.Settings.MirrorNotchToWindowsTray && _trayIcon != null && _trayIcon.Visible)
            {
                try { _trayIcon.ShowBalloonTip(3500, title, message, ToolTipIcon.Info); } catch { }
            }
            _ctx.SaveStatus = title + ": " + message;
            if (_statusFooter != null) _statusFooter.Text = _ctx.SaveStatus;
        }

        public void Cleanup()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            try { if (_tickTimer != null) _tickTimer.Stop(); } catch { }
            try { if (_mediaTimer != null) _mediaTimer.Stop(); } catch { }
            try { if (_saveTimer != null) _saveTimer.Stop(); } catch { }
            try { if (_osdPollTimer != null) _osdPollTimer.Stop(); } catch { }
            try { if (_osdHideTimer != null) _osdHideTimer.Stop(); } catch { }
            try { if (_toastHideTimer != null) _toastHideTimer.Stop(); } catch { }
            try { if (_winNotifTimer != null) _winNotifTimer.Stop(); } catch { }
            try { if (_greetingTimer != null) _greetingTimer.Stop(); } catch { }
            try { if (_ctx.LanServer != null) _ctx.LanServer.Stop(); } catch { }
            try { MediaTracker.Shutdown(); } catch { }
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
