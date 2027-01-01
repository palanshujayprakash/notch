using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NotchDesk
{
    public class ThemePalette
    {
        public bool IsDark;
        public Brush ShellBg;
        public Brush ShellBorder;
        public Brush CardBg;
        public Brush CardBorder;
        public Brush InputBg;
        public Brush TextPrimary;
        public Brush TextMuted;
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
            bool dark = true;
            if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) dark = false;
            else if (string.Equals(mode, "System", StringComparison.OrdinalIgnoreCase)) dark = !NativeApi.IsSystemLightTheme();

            Color accent = ColorFromHex(accentHex, Color.FromRgb(56, 189, 248));
            ThemePalette p = new ThemePalette();
            p.IsDark = dark;
            p.AccentColor = accent;
            p.Accent = Freeze(new SolidColorBrush(accent));
            p.AccentSoft = Freeze(new SolidColorBrush(Color.FromArgb(44, accent.R, accent.G, accent.B)));
            p.Danger = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));
            p.Success = Freeze(new SolidColorBrush(Color.FromRgb(34, 197, 94)));
            p.Warning = Freeze(new SolidColorBrush(Color.FromRgb(245, 158, 11)));

            if (dark)
            {
                p.ShellBg = Freeze(new SolidColorBrush(Color.FromArgb(250, 4, 4, 5)));
                p.ShellBorder = Freeze(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)));
                p.CardBg = Freeze(new SolidColorBrush(Color.FromRgb(16, 16, 17)));
                p.CardBorder = Freeze(new SolidColorBrush(Color.FromRgb(27, 27, 29)));
                p.InputBg = Freeze(new SolidColorBrush(Color.FromRgb(12, 12, 13)));
                p.TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                p.TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
            }
            else
            {
                p.ShellBg = Freeze(new SolidColorBrush(Color.FromArgb(246, 248, 250, 252)));
                p.ShellBorder = Freeze(new SolidColorBrush(Color.FromArgb(140, 148, 163, 184)));
                p.CardBg = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                p.CardBorder = Freeze(new SolidColorBrush(Color.FromRgb(216, 224, 234)));
                p.InputBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                p.TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
                p.TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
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

        public static Border Card(ThemePalette p, UIElement child, Thickness? margin = null, Thickness? padding = null)
        {
            Border b = new Border();
            b.Background = p.CardBg;
            b.BorderBrush = p.CardBorder;
            b.BorderThickness = new Thickness(1);
            b.CornerRadius = new CornerRadius(10);
            b.Padding = padding.HasValue ? padding.Value : new Thickness(10);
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

        public static Button ActionBtn(ThemePalette p, string text, RoutedEventHandler onClick, bool primary = false)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Padding = new Thickness(10, 5, 10, 5);
            btn.Margin = new Thickness(0, 0, 6, 0);
            btn.FontSize = 12;
            btn.FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal;
            btn.Foreground = primary ? Brushes.White : p.TextPrimary;
            btn.Background = primary ? p.Accent : p.InputBg;
            btn.BorderBrush = primary ? p.Accent : p.CardBorder;
            btn.BorderThickness = new Thickness(1);
            btn.Cursor = System.Windows.Input.Cursors.Hand;
            btn.Click += onClick;
            return btn;
        }

        public static TextBox Input(ThemePalette p, string text = "", double width = double.NaN)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            if (!double.IsNaN(width)) tb.Width = width;
            tb.Padding = new Thickness(7, 4, 7, 4);
            tb.FontSize = 12;
            tb.Foreground = p.TextPrimary;
            tb.Background = p.InputBg;
            tb.BorderBrush = p.CardBorder;
            tb.BorderThickness = new Thickness(1);
            tb.CaretBrush = p.TextPrimary;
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
            pb.Foreground = p.Accent;
            pb.Background = p.InputBg;
            pb.BorderThickness = new Thickness(0);
            return pb;
        }
    }
}
