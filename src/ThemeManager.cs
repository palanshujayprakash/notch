using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NotchDesk
{
    public class ThemePalette
    {
        public bool IsDark;
        public bool IsGlass;
        public Brush ShellBg;
        public Brush ShellBorder;
        public Brush CardBg;
        public Brush CardBorder;
        public Brush InputBg;
        public Brush Divider;
        public Brush TrackBg;
        public Brush TextPrimary;
        public Brush TextMuted;
        public Brush ActiveTileBg;
        public Brush ActiveTileFg;
        public Brush IconMuted;
        public Brush HoverBg;
        public Brush CircleBtnBg;
        public Brush Accent;
        public Brush AccentSoft;
        public Brush Danger;
        public Brush Success;
        public Brush Warning;
        public Color AccentColor;
    }

    public static class ThemeManager
    {
        public static ThemePalette Build(string mode, string accentHex)
        {
            return Build(mode, accentHex, false);
        }

        public static ThemePalette Build(string mode, string accentHex, bool liquidGlass)
        {
            bool dark = true;
            if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) dark = false;
            else if (string.Equals(mode, "System", StringComparison.OrdinalIgnoreCase)) dark = !NativeApi.IsSystemLightTheme();

            Color accent = ColorFromHex(accentHex, Color.FromRgb(228, 228, 231));
            ThemePalette p = new ThemePalette();
            p.IsDark = dark;
            p.IsGlass = liquidGlass;
            p.AccentColor = accent;
            p.Accent = Freeze(new SolidColorBrush(accent));
            p.AccentSoft = Freeze(new SolidColorBrush(Color.FromArgb(40, accent.R, accent.G, accent.B)));
            p.Danger = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));
            p.Success = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 102)));
            p.Warning = Freeze(new SolidColorBrush(Color.FromRgb(245, 158, 11)));

            if (liquidGlass)
            {
                LinearGradientBrush glassShell = new LinearGradientBrush(
                    dark ? Color.FromArgb(172, 26, 28, 40) : Color.FromArgb(190, 245, 248, 255),
                    dark ? Color.FromArgb(148, 10, 12, 18) : Color.FromArgb(165, 224, 230, 242),
                    new Point(0, 0), new Point(1, 1));
                glassShell.Freeze();

                LinearGradientBrush glassBorder = new LinearGradientBrush(
                    Color.FromArgb(dark ? (byte)125 : (byte)190, 255, 255, 255),
                    Color.FromArgb(dark ? (byte)45 : (byte)110, 255, 255, 255),
                    new Point(0, 0), new Point(1, 1));
                glassBorder.Freeze();

                p.ShellBg = glassShell;
                p.ShellBorder = glassBorder;
                p.CardBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(118, 28, 30, 42) : Color.FromArgb(150, 255, 255, 255)));
                p.CardBorder = Freeze(new SolidColorBrush(dark ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(140, 255, 255, 255)));
                p.InputBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(128, 14, 16, 24) : Color.FromArgb(155, 235, 240, 248)));
                p.Divider = Freeze(new SolidColorBrush(dark ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(65, 15, 23, 42)));
                p.TrackBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(75, 255, 255, 255) : Color.FromArgb(50, 15, 23, 42)));
                p.TextPrimary = Freeze(new SolidColorBrush(dark ? Color.FromRgb(250, 250, 252) : Color.FromRgb(15, 18, 26)));
                p.TextMuted = Freeze(new SolidColorBrush(dark ? Color.FromRgb(198, 202, 214) : Color.FromRgb(64, 72, 88)));
                p.ActiveTileBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(228, 255, 255, 255) : Color.FromArgb(230, 15, 18, 26)));
                p.ActiveTileFg = Freeze(new SolidColorBrush(dark ? Color.FromRgb(12, 14, 20) : Color.FromRgb(255, 255, 255)));
                p.IconMuted = Freeze(new SolidColorBrush(dark ? Color.FromRgb(205, 210, 222) : Color.FromRgb(60, 68, 84)));
                p.HoverBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(40, 15, 23, 42)));
                p.CircleBtnBg = Freeze(new SolidColorBrush(dark ? Color.FromArgb(95, 255, 255, 255) : Color.FromArgb(65, 15, 23, 42)));
            }
            else if (dark)
            {
                p.ShellBg = Freeze(new SolidColorBrush(Color.FromRgb(6, 6, 8)));
                p.ShellBorder = Freeze(new SolidColorBrush(Color.FromRgb(30, 30, 35)));
                p.CardBg = Freeze(new SolidColorBrush(Color.FromRgb(17, 17, 20)));
                p.CardBorder = Freeze(new SolidColorBrush(Color.FromRgb(32, 32, 38)));
                p.InputBg = Freeze(new SolidColorBrush(Color.FromRgb(12, 12, 15)));
                p.Divider = Freeze(new SolidColorBrush(Color.FromRgb(34, 34, 40)));
                p.TrackBg = Freeze(new SolidColorBrush(Color.FromRgb(36, 36, 42)));
                p.TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(245, 245, 247)));
                p.TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(138, 138, 147)));
                p.ActiveTileBg = Freeze(new SolidColorBrush(Color.FromRgb(250, 250, 252)));
                p.ActiveTileFg = Freeze(new SolidColorBrush(Color.FromRgb(10, 10, 12)));
                p.IconMuted = Freeze(new SolidColorBrush(Color.FromRgb(132, 132, 142)));
                p.HoverBg = Freeze(new SolidColorBrush(Color.FromRgb(28, 28, 33)));
                p.CircleBtnBg = Freeze(new SolidColorBrush(Color.FromRgb(38, 38, 43)));
            }
            else
            {
                p.ShellBg = Freeze(new SolidColorBrush(Color.FromRgb(246, 246, 248)));
                p.ShellBorder = Freeze(new SolidColorBrush(Color.FromRgb(216, 216, 224)));
                p.CardBg = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                p.CardBorder = Freeze(new SolidColorBrush(Color.FromRgb(226, 226, 232)));
                p.InputBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 241, 245)));
                p.Divider = Freeze(new SolidColorBrush(Color.FromRgb(224, 224, 230)));
                p.TrackBg = Freeze(new SolidColorBrush(Color.FromRgb(228, 228, 234)));
                p.TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(15, 15, 19)));
                p.TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(106, 106, 118)));
                p.ActiveTileBg = Freeze(new SolidColorBrush(Color.FromRgb(15, 15, 19)));
                p.ActiveTileFg = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                p.IconMuted = Freeze(new SolidColorBrush(Color.FromRgb(110, 110, 122)));
                p.HoverBg = Freeze(new SolidColorBrush(Color.FromRgb(232, 232, 238)));
                p.CircleBtnBg = Freeze(new SolidColorBrush(Color.FromRgb(228, 228, 234)));
            }
            return p;
        }

        public static Color ColorFromHex(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrEmpty(hex))
                {
                    object c = ColorConverter.ConvertFromString(hex);
                    if (c is Color) return (Color)c;
                }
            }
            catch { }
            return fallback;
        }

        private static Brush Freeze(SolidColorBrush b)
        {
            b.Freeze();
            return b;
        }

        public static Border Card(ThemePalette p, UIElement child, Thickness? margin = null, Thickness? padding = null, double radius = 16)
        {
            Border b = new Border();
            b.Background = p.CardBg;
            b.BorderBrush = p.CardBorder;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(radius);
            b.Padding = padding.HasValue ? padding.Value : new Thickness(12);
            b.Margin = margin.HasValue ? margin.Value : new Thickness(0, 0, 0, 8);
            b.Child = child;
            return b;
        }

        public static TextBlock Title(ThemePalette p, string text, double size = 14)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = size;
            t.FontWeight = FontWeights.SemiBold;
            t.Foreground = p.TextPrimary;
            return t;
        }

        public static TextBlock Muted(ThemePalette p, string text, double size = 11.5)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = size;
            t.Foreground = p.TextMuted;
            t.TextWrapping = TextWrapping.Wrap;
            return t;
        }

        public static TextBlock CardLabel(ThemePalette p, string iconPath, string text)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = 10.5;
            t.FontWeight = FontWeights.SemiBold;
            t.Foreground = p.TextMuted;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        public static StackPanel CardHeader(ThemePalette p, string iconPath, string text)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            UIElement ic = VectorIcon(iconPath, p.TextMuted, 12.5, 1.6);
            FrameworkElement fe = ic as FrameworkElement;
            if (fe != null)
            {
                fe.Margin = new Thickness(0, 0, 6, 0);
                fe.VerticalAlignment = VerticalAlignment.Center;
            }
            sp.Children.Add(ic);
            sp.Children.Add(CardLabel(p, iconPath, text));
            return sp;
        }

        private static ControlTemplate RoundedButtonTemplate(double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(Button.HorizontalContentAlignmentProperty));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, new TemplateBindingExtension(Button.VerticalContentAlignmentProperty));
            bd.AppendChild(cp);

            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88, "bd"));
            tpl.Triggers.Add(hover);

            Trigger press = new Trigger { Property = Button.IsPressedProperty, Value = true };
            press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.72, "bd"));
            tpl.Triggers.Add(press);

            return tpl;
        }

        public static Button ActionBtn(ThemePalette p, string text, RoutedEventHandler onClick, bool primary = false)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Padding = new Thickness(11, 5, 11, 5);
            btn.Margin = new Thickness(0, 0, 6, 0);
            btn.FontSize = 11.5;
            btn.FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal;
            btn.Foreground = primary ? p.ActiveTileFg : p.TextPrimary;
            btn.Background = primary ? p.ActiveTileBg : p.CircleBtnBg;
            btn.BorderBrush = primary ? p.ActiveTileBg : p.CardBorder;
            btn.BorderThickness = new Thickness(1);
            btn.HorizontalContentAlignment = HorizontalAlignment.Center;
            btn.VerticalContentAlignment = VerticalAlignment.Center;
            btn.Template = RoundedButtonTemplate(8);
            btn.Cursor = Cursors.Hand;
            btn.Click += onClick;
            return btn;
        }

        public static Button IconBtn(ThemePalette p, UIElement icon, string tooltip, RoutedEventHandler onClick, bool active = false, double size = 34, double radius = 10)
        {
            Button btn = new Button();
            btn.Content = icon;
            btn.Width = size;
            btn.Height = size;
            btn.Padding = new Thickness(0);
            btn.Margin = new Thickness(2, 0, 2, 0);
            btn.Background = active ? p.ActiveTileBg : Brushes.Transparent;
            btn.BorderBrush = Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.HorizontalContentAlignment = HorizontalAlignment.Center;
            btn.VerticalContentAlignment = VerticalAlignment.Center;
            btn.Template = RoundedButtonTemplate(radius);
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;
            if (!active)
            {
                btn.MouseEnter += delegate { btn.Background = p.HoverBg; };
                btn.MouseLeave += delegate { btn.Background = Brushes.Transparent; };
            }
            btn.Click += onClick;
            return btn;
        }

        public static Button CircleBtn(ThemePalette p, UIElement icon, string tooltip, RoutedEventHandler onClick, double size = 46)
        {
            Button btn = new Button();
            btn.Content = icon;
            btn.Width = size;
            btn.Height = size;
            btn.Padding = new Thickness(0);
            btn.Background = p.CircleBtnBg;
            btn.BorderBrush = p.CardBorder;
            btn.BorderThickness = new Thickness(1);
            btn.HorizontalContentAlignment = HorizontalAlignment.Center;
            btn.VerticalContentAlignment = VerticalAlignment.Center;
            btn.Template = RoundedButtonTemplate(size / 2.0);
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;
            btn.Click += onClick;
            return btn;
        }

        public static TextBox Input(ThemePalette p, string text = "", double width = double.NaN)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            if (!double.IsNaN(width)) tb.Width = width;
            tb.Padding = new Thickness(8, 5, 8, 5);
            tb.FontSize = 12;
            tb.Foreground = p.TextPrimary;
            tb.Background = p.InputBg;
            tb.BorderBrush = p.CardBorder;
            tb.BorderThickness = new Thickness(1);
            tb.CaretBrush = p.TextPrimary;
            ControlTemplate tpl = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(TextBox.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(TextBox.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(TextBox.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            FrameworkElementFactory sv = new FrameworkElementFactory(typeof(ScrollViewer));
            sv.Name = "PART_ContentHost";
            sv.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
            bd.AppendChild(sv);
            tpl.VisualTree = bd;
            tb.Template = tpl;
            return tb;
        }

        public static ComboBox Combo(ThemePalette p, double width = 140)
        {
            ComboBox cb = new ComboBox();
            cb.Width = width;
            cb.FontSize = 12;
            cb.Margin = new Thickness(0, 0, 6, 0);
            return cb;
        }

        public static CheckBox Toggle(ThemePalette p, string label, bool isChecked, RoutedEventHandler onChanged)
        {
            CheckBox cb = new CheckBox();
            cb.Content = label;
            cb.IsChecked = isChecked;
            cb.Foreground = p.TextPrimary;
            cb.FontSize = 12;
            cb.Margin = new Thickness(0, 3, 0, 3);
            cb.VerticalContentAlignment = VerticalAlignment.Center;
            cb.Checked += onChanged;
            cb.Unchecked += onChanged;
            return cb;
        }

        public static ProgressBar Bar(ThemePalette p, double value, double max = 100)
        {
            ProgressBar pb = new ProgressBar();
            pb.Minimum = 0;
            pb.Maximum = max;
            pb.Value = Math.Max(0, Math.Min(max, value));
            pb.Height = 6;
            pb.Foreground = p.ActiveTileBg;
            pb.Background = p.TrackBg;
            pb.BorderThickness = new Thickness(0);
            return pb;
        }

        public static FrameworkElement VectorIcon(string pathData, Brush stroke, double size = 16, double thickness = 1.75, bool fill = false)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(pathData);
            if (fill)
            {
                path.Fill = stroke;
                path.Stroke = null;
            }
            else
            {
                path.Stroke = stroke;
                path.StrokeThickness = thickness;
                path.StrokeStartLineCap = PenLineCap.Round;
                path.StrokeEndLineCap = PenLineCap.Round;
                path.StrokeLineJoin = PenLineJoin.Round;
            }
            path.Stretch = Stretch.Uniform;
            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Child = path;
            vb.Stretch = Stretch.Uniform;
            return vb;
        }

        // Original compact NotchDesk brand badge (rounded tile + two minimal notch bars).
        public static UIElement BuildBrandBadge(ThemePalette p)
        {
            Border tile = new Border();
            tile.Width = 28;
            tile.Height = 22;
            tile.CornerRadius = new CornerRadius(7);
            tile.Background = p.ActiveTileBg;
            tile.VerticalAlignment = VerticalAlignment.Center;

            StackPanel eyes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            eyes.Children.Add(new Border { Width = 5, Height = 8, CornerRadius = new CornerRadius(2.5), Background = p.ActiveTileFg, Margin = new Thickness(0, 0, 4, 0) });
            eyes.Children.Add(new Border { Width = 5, Height = 8, CornerRadius = new CornerRadius(2.5), Background = p.ActiveTileFg });
            tile.Child = eyes;
            return tile;
        }

        // Circular vector arc gauge for Home SYSTEM card (CPU / RAM / DISK).
        public static UIElement RingGauge(ThemePalette p, string label, double? percent, double size = 66)
        {
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(2.5, 0, 2.5, 0) };
            Grid g = new Grid { Width = size, Height = size };

            double stroke = 4;
            Ellipse track = new Ellipse();
            track.Width = size;
            track.Height = size;
            track.Stroke = p.TrackBg;
            track.StrokeThickness = stroke;
            g.Children.Add(track);

            double val = percent.HasValue ? Math.Max(0, Math.Min(100, percent.Value)) : 0;
            if (percent.HasValue && val > 0.5)
            {
                double r = (size - stroke) / 2.0;
                double cx = size / 2.0;
                double cy = size / 2.0;
                double angle = Math.Min(359.5, val * 3.6);
                double rad = (angle - 90.0) * Math.PI / 180.0;
                Point start = new Point(cx, cy - r);
                Point end = new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
                bool largeArc = angle > 180.0;

                PathFigure fig = new PathFigure { StartPoint = start, IsClosed = false };
                fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, largeArc, SweepDirection.Clockwise, true));
                PathGeometry geo = new PathGeometry();
                geo.Figures.Add(fig);

                Path arc = new Path();
                arc.Data = geo;
                arc.Stroke = p.ActiveTileBg;
                arc.StrokeThickness = stroke;
                arc.StrokeStartLineCap = PenLineCap.Round;
                arc.StrokeEndLineCap = PenLineCap.Round;
                g.Children.Add(arc);
            }

            TextBlock txt = new TextBlock();
            txt.Text = percent.HasValue ? string.Format("{0:0}%", val) : "--";
            txt.FontSize = 10.5;
            txt.FontWeight = FontWeights.SemiBold;
            txt.Foreground = p.TextPrimary;
            txt.HorizontalAlignment = HorizontalAlignment.Center;
            txt.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(txt);

            sp.Children.Add(g);
            TextBlock lbl = new TextBlock();
            lbl.Text = label;
            lbl.FontSize = 9;
            lbl.FontWeight = FontWeights.SemiBold;
            lbl.Foreground = p.TextMuted;
            lbl.HorizontalAlignment = HorizontalAlignment.Center;
            lbl.Margin = new Thickness(0, 5, 0, 0);
            sp.Children.Add(lbl);
            return sp;
        }

        public static string GetModulePathData(ModuleId id)
        {
            switch (id)
            {
                case ModuleId.Home: return "M3,10.5 L12,3 L21,10.5 V20 A1,1 0 0 1 20,21 H15 V14 H9 V21 H4 A1,1 0 0 1 3,20 Z";
                case ModuleId.System: return "M7,7 H17 V17 H7 Z M9,2 V5 M15,2 V5 M9,19 V22 M15,19 V22 M2,9 H5 M2,15 H5 M19,9 H22 M19,15 H22";
                case ModuleId.Clipboard: return "M9,4 H15 V7 H9 Z M7,5 H5 V21 H19 V5 H17 M8,12 H16 M8,16 H14";
                case ModuleId.Notes: return "M5,3 H19 V15 L14,20 H5 Z M14,15 H19 M14,15 V20";
                case ModuleId.Focus: return "M12,6 A7,7 0 1 1 5,13 A7,7 0 0 1 12,6 Z M9,2 H15 M12,10 V13 L14.5,14.5";
                case ModuleId.Files: return "M3,6 H10 L12,8 H21 V19 H3 Z";
                case ModuleId.Weather: return "M7,18 H18 A3.5,3.5 0 0 0 18.5,11 A5,5 0 0 0 9,9 A4,4 0 0 0 7,18 Z";
                case ModuleId.Clock: return "M12,3 A9,9 0 1 1 3,12 A9,9 0 0 1 12,3 Z M12,7 V12 L15.5,14";
                case ModuleId.Converter: return "M3,8 H21 V16 H3 Z M7,8 V11 M11,8 V12 M15,8 V11 M19,8 V12";
                case ModuleId.Links: return "M10,14 L14,10 M9,17 L7,19 A3,3 0 0 1 3,15 L6,12 A3,3 0 0 1 10,12 M15,7 L17,5 A3,3 0 0 1 21,9 L18,12 A3,3 0 0 1 14,12";
                case ModuleId.Banner: return "M3,5 H21 V19 H3 Z M6,10 H18 M6,14 H14";
                case ModuleId.ScreenTime: return "M5,19 V12 M10,19 V6 M15,19 V10 M20,19 V14";
                case ModuleId.Calendar: return "M4,6 H20 V20 H4 Z M4,10 H20 M8,3 V6 M16,3 V6";
                case ModuleId.AiUsage: return "M12,3 L14.2,9.8 L21,12 L14.2,14.2 L12,21 L9.8,14.2 L3,12 L9.8,9.8 Z";
                case ModuleId.Music: return "M9,18 A2.5,2.5 0 1 1 9,13 A2.5,2.5 0 0 1 9,18 Z M19,16 A2.5,2.5 0 1 1 19,11 A2.5,2.5 0 0 1 19,16 Z M11.5,15.5 V5 L21.5,3 V13.5";
                case ModuleId.Settings: return "M12,8 A4,4 0 1 1 8,12 A4,4 0 0 1 12,8 Z M12,2 V4.5 M12,19.5 V22 M2,12 H4.5 M19.5,12 H22 M5,5 L7,7 M17,17 L19,19 M19,5 L17,7 M7,17 L5,19";
                default: return "M4,4 H20 V20 H4 Z";
            }
        }

        // Live sparkline graph (0..100 scale) for System module.
        public static UIElement Sparkline(ThemePalette p, System.Collections.Generic.List<double> values, double width, double height, Brush stroke)
        {
            Grid host = new Grid { Width = width, Height = height, ClipToBounds = true };
            Border bg = new Border
            {
                Background = p.InputBg,
                BorderBrush = p.CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6)
            };
            host.Children.Add(bg);

            if (values == null || values.Count < 2)
            {
                TextBlock wait = new TextBlock
                {
                    Text = "Sampling...",
                    FontSize = 9,
                    Foreground = p.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                host.Children.Add(wait);
                return host;
            }

            Canvas canvas = new Canvas { Width = width - 4, Height = height - 4, Margin = new Thickness(2) };
            double cw = width - 4;
            double ch = height - 6;
            PointCollection pts = new PointCollection();
            PointCollection area = new PointCollection();
            area.Add(new Point(0, ch + 2));

            int count = values.Count;
            double step = (count > 1) ? (cw / (count - 1)) : cw;
            for (int i = 0; i < count; i++)
            {
                double v = Math.Max(0, Math.Min(100, values[i]));
                double x = i * step;
                double y = (ch - (ch * v / 100.0)) + 1;
                pts.Add(new Point(x, y));
                area.Add(new Point(x, y));
            }
            area.Add(new Point((count - 1) * step, ch + 2));

            Color c = (stroke is SolidColorBrush) ? ((SolidColorBrush)stroke).Color : Color.FromRgb(245, 245, 247);
            Polygon fillPoly = new Polygon
            {
                Points = area,
                Fill = new SolidColorBrush(Color.FromArgb(40, c.R, c.G, c.B)),
                StrokeThickness = 0
            };
            Polyline line = new Polyline
            {
                Points = pts,
                Stroke = stroke,
                StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(fillPoly);
            canvas.Children.Add(line);
            host.Children.Add(canvas);
            return host;
        }

        public const string IconPlus = "M12,5 V19 M5,12 H19";
        public const string IconClose = "M6,6 L18,18 M18,6 L6,18";
        public const string IconPin = "M9,4 H15 L14,10 L17,13 V15 H7 V13 L10,10 Z M12,15 V21";
        public const string IconPlay = "M8,5 L19,12 L8,19 Z";
        public const string IconPause = "M8,5 H11 V19 H8 Z M13,5 H16 V19 H13 Z";
        public const string IconPrev = "M19,5 L9,12 L19,19 Z M6,5 H8 V19 H6 Z";
        public const string IconNext = "M5,5 L15,12 L5,19 Z M16,5 H18 V19 H16 Z";
        public const string IconNoteSmall = "M5,3 H19 V15 L14,20 H5 Z M14,15 H19 M14,15 V20";
        public const string IconBars = "M5,19 V13 M10,19 V7 M15,19 V11 M20,19 V15";
        public const string IconVolume = "M11,5 L6,9 H3 V15 H6 L11,19 Z M15.5,8.5 A5,5 0 0 1 15.5,15.5 M18.5,6 A9,9 0 0 1 18.5,18";
        public const string IconVolumeMute = "M11,5 L6,9 H3 V15 H6 L11,19 Z M16,9 L21,15 M21,9 L16,15";
        public const string IconSun = "M12,8 A4,4 0 1 1 8,12 A4,4 0 0 1 12,8 Z M12,2 V4.5 M12,19.5 V22 M2,12 H4.5 M19.5,12 H22 M5,5 L6.8,6.8 M17.2,17.2 L19,19 M19,5 L17.2,6.8 M6.8,17.2 L5,19";
        public const string IconBell = "M6,16 V11 A6,6 0 0 1 18,11 V16 L20,18 H4 Z M10,20 A2,2 0 0 0 14,20";
        public const string IconDownload = "M12,3 V15 M7,10 L12,15 L17,10 M5,20 H19";

        // Original minimal geometric smiling buddy badge for greeting toasts.
        public static UIElement BuildBuddyMini(ThemePalette p)
        {
            Border face = new Border
            {
                Width = 22,
                Height = 18,
                CornerRadius = new CornerRadius(6),
                Background = p.ActiveTileBg,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Border { Width = 3, Height = 5, CornerRadius = new CornerRadius(1.5), Background = p.ActiveTileFg, Margin = new Thickness(0, 0, 4, 0) });
            sp.Children.Add(new Border { Width = 3, Height = 5, CornerRadius = new CornerRadius(1.5), Background = p.ActiveTileFg });
            face.Child = sp;
            return face;
        }

        public static System.Windows.Media.Imaging.BitmapImage DecodeArtwork(string base64)
        {
            if (string.IsNullOrEmpty(base64)) return null;
            try
            {
                byte[] bytes = Convert.FromBase64String(base64);
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes))
                {
                    System.Windows.Media.Imaging.BitmapImage img = new System.Windows.Media.Imaging.BitmapImage();
                    img.BeginInit();
                    img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
