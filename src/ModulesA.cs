using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace NotchDesk
{
    public static class ModulesA
    {
        private static string _clipFilter = "";
        private static string _convCategory = "Length";
        private static string _convFrom = "km";
        private static string _convTo = "mi";
        private static string _convInput = "1";
        private static string _convResultText = "";
        private static string _imgInputPath = "";
        private static string _imgFormat = "PNG";
        private static string _imgWidth = "";
        private static string _imgHeight = "";
        private static string _imgStatus = "";
        private static string _weatherStatus = "";
        private static string _selectedNoteId = "";

        // 1. Home Dashboard (3-column hero layout + compact quick strip)
        public static UIElement BuildHome(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            // Top 3 hero cards matching the minimalist monochrome layout
            UniformGrid hero = new UniformGrid { Columns = 3, Margin = new Thickness(0) };

            // Card 1: SCREEN TIME
            StackPanel stP = new StackPanel();
            stP.Children.Add(ThemeManager.CardHeader(p, ThemeManager.IconBars, "SCREEN TIME"));

            int totalSec = 0;
            string topApp = "";
            int topSec = 0;
            List<int> barValues = new List<int>();
            if (ctx.Store.ScreenTime != null && ctx.Store.ScreenTime.AppSeconds != null)
            {
                foreach (KeyValuePair<string, int> kv in ctx.Store.ScreenTime.AppSeconds)
                {
                    totalSec += kv.Value;
                    barValues.Add(kv.Value);
                    if (kv.Value > topSec) { topSec = kv.Value; topApp = kv.Key; }
                }
            }
            barValues.Sort();
            int totalH = totalSec / 3600;
            int totalM = (totalSec % 3600) / 60;
            string heroTime = totalH > 0 ? string.Format("{0}h {1}m", totalH, totalM) : string.Format("{0}m", totalM);
            stP.Children.Add(new TextBlock
            {
                Text = heroTime,
                FontSize = 25,
                FontWeight = FontWeights.Bold,
                Foreground = p.TextPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            });

            StackPanel topAppRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            topAppRow.Children.Add(new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = totalSec > 0 ? p.ActiveTileBg : p.TrackBg,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            });
            topAppRow.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(topApp) ? "No usage tracked yet" : topApp,
                FontSize = 12,
                Foreground = p.TextMuted,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 170,
                VerticalAlignment = VerticalAlignment.Center
            });
            stP.Children.Add(topAppRow);

            // 7 vertical pill bars derived from real tracked apps (no fake data)
            StackPanel barsRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Height = 34,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            int barCount = 7;
            int maxBar = topSec > 0 ? topSec : 1;
            int startIdx = Math.Max(0, barValues.Count - barCount);
            int padCount = Math.Max(0, barCount - (barValues.Count - startIdx));
            for (int i = 0; i < barCount; i++)
            {
                double h = 7;
                bool isLast = (i == barCount - 1) && totalSec > 0;
                if (i >= padCount)
                {
                    int val = barValues[startIdx + (i - padCount)];
                    h = Math.Max(9, Math.Round(32.0 * val / maxBar));
                }
                barsRow.Children.Add(new Border
                {
                    Width = 11,
                    Height = h,
                    CornerRadius = new CornerRadius(4),
                    Background = isLast ? p.ActiveTileBg : p.TrackBg,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, i == barCount - 1 ? 0 : 9, 0)
                });
            }
            stP.Children.Add(barsRow);
            Border stCard = ThemeManager.Card(p, stP, new Thickness(0, 0, 7, 0), new Thickness(12, 11, 12, 11), 15);
            stCard.MinHeight = 146;
            stCard.Cursor = System.Windows.Input.Cursors.Hand;
            stCard.MouseLeftButtonUp += delegate { ctx.Navigate(ModuleId.ScreenTime); };
            hero.Children.Add(stCard);

            // Card 2: SYSTEM (3 circular vector ring gauges)
            StackPanel sysP = new StackPanel();
            sysP.Children.Add(ThemeManager.CardHeader(p, ThemeManager.GetModulePathData(ModuleId.System), "SYSTEM"));
            SystemSnapshot s = ctx.SystemSnap;
            double? cpuVal = s.CpuAvailable ? (double?)s.CpuPercent : null;
            double? ramVal = s.MemoryAvailable ? (double?)s.MemoryPercent : null;
            double? diskVal = s.DiskAvailable ? (double?)s.DiskPercent : null;

            StackPanel rings = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 18, 0, 0)
            };
            rings.Children.Add(ThemeManager.RingGauge(p, "CPU", cpuVal, 50));
            rings.Children.Add(ThemeManager.RingGauge(p, "RAM", ramVal, 50));
            rings.Children.Add(ThemeManager.RingGauge(p, "DISK", diskVal, 50));
            sysP.Children.Add(rings);
            Border sysCard = ThemeManager.Card(p, sysP, new Thickness(0, 0, 7, 0), new Thickness(10, 11, 10, 11), 15);
            sysCard.MinHeight = 146;
            sysCard.Cursor = System.Windows.Input.Cursors.Hand;
            sysCard.MouseLeftButtonUp += delegate { ctx.Navigate(ModuleId.System); };
            hero.Children.Add(sysCard);

            // Card 3: FOCUS (big timer + circular Play/Pause button)
            StackPanel focP = new StackPanel();
            focP.Children.Add(ThemeManager.CardHeader(p, ThemeManager.GetModulePathData(ModuleId.Focus), "FOCUS"));

            Grid focBody = new Grid { Margin = new Thickness(0, 18, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            focBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            focBody.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel focText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            focText.Children.Add(new TextBlock
            {
                Text = ctx.Timer.FormatDisplay(),
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                Foreground = p.TextPrimary
            });
            string phaseStatus = ctx.Timer.Running
                ? (ctx.Timer.Phase == "Focus" ? "Focusing" : ctx.Timer.Phase)
                : (ctx.Timer.Phase + " • Paused");
            focText.Children.Add(new TextBlock
            {
                Text = phaseStatus,
                FontSize = 11,
                Foreground = p.TextMuted,
                Margin = new Thickness(1, 2, 0, 0)
            });
            Grid.SetColumn(focText, 0);
            focBody.Children.Add(focText);

            Button playBtn = ThemeManager.CircleBtn(
                p,
                ThemeManager.VectorIcon(ctx.Timer.Running ? ThemeManager.IconPause : ThemeManager.IconPlay, p.TextPrimary, 14, 1.5, true),
                ctx.Timer.Running ? "Pause timer" : "Start timer",
                delegate
                {
                    ctx.Timer.Running = !ctx.Timer.Running;
                    ctx.RefreshCurrentView();
                },
                42);
            playBtn.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(playBtn, 1);
            focBody.Children.Add(playBtn);
            focP.Children.Add(focBody);

            Border focCard = ThemeManager.Card(p, focP, new Thickness(0), new Thickness(12, 11, 12, 11), 15);
            focCard.MinHeight = 146;
            focCard.Cursor = System.Windows.Input.Cursors.Hand;
            focCard.MouseLeftButtonUp += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                DependencyObject d = e.OriginalSource as DependencyObject;
                while (d != null && d != focCard)
                {
                    if (d is Button) return;
                    d = VisualTreeHelper.GetParent(d);
                }
                ctx.Navigate(ModuleId.Focus);
            };
            hero.Children.Add(focCard);
            root.Children.Add(hero);
            return root;
        }

        // 2. Clipboard History
        public static UIElement BuildClipboard(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            DockPanel topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button clearBtn = ThemeManager.ActionBtn(p, "Clear Unpinned", delegate
            {
                for (int i = ctx.Store.Clipboard.Count - 1; i >= 0; i--)
                {
                    if (!ctx.Store.Clipboard[i].Pinned)
                    {
                        string ip = ctx.Store.Clipboard[i].ImagePath;
                        if (!string.IsNullOrEmpty(ip) && File.Exists(ip)) { try { File.Delete(ip); } catch { } }
                        ctx.Store.Clipboard.RemoveAt(i);
                    }
                }
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            });
            DockPanel.SetDock(clearBtn, Dock.Right);
            topBar.Children.Add(clearBtn);

            TextBox search = ThemeManager.Input(p, _clipFilter);
            search.ToolTip = "Filter clipboard items";
            topBar.Children.Add(search);
            root.Children.Add(topBar);

            root.Children.Add(ThemeManager.Muted(p,
                ctx.Store.Settings.FilterSensitiveClipboard
                    ? "Sensitive filter ON: passwords, API keys, JWTs, and excluded app formats are skipped."
                    : "Sensitive filter OFF: all copied items will be saved locally.", 10.5));
            root.Children.Add(new TextBlock { Height = 6 });

            StackPanel listHost = new StackPanel();
            root.Children.Add(listHost);

            Action renderList = delegate
            {
                listHost.Children.Clear();
                List<ClipboardItem> ordered = new List<ClipboardItem>();
                string q = (_clipFilter ?? "").Trim();
                for (int pass = 0; pass < 2; pass++)
                {
                    bool wantPinned = (pass == 0);
                    for (int i = 0; i < ctx.Store.Clipboard.Count; i++)
                    {
                        ClipboardItem it = ctx.Store.Clipboard[i];
                        if (it.Pinned != wantPinned) continue;
                        if (q.Length > 0 && (it.Text ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        ordered.Add(it);
                    }
                }

                if (ordered.Count == 0)
                {
                    listHost.Children.Add(ThemeManager.Card(p, ThemeManager.Muted(p, "No clipboard items match. Copy text, links, or images to populate history.")));
                    return;
                }

                for (int i = 0; i < ordered.Count && i < 40; i++)
                {
                    ClipboardItem item = ordered[i];
                    StackPanel card = new StackPanel();
                    DockPanel header = new DockPanel();
                    StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal };
                    btns.Children.Add(ThemeManager.ActionBtn(p, item.Pinned ? "Unpin" : "Pin", delegate
                    {
                        item.Pinned = !item.Pinned;
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    }));
                    btns.Children.Add(ThemeManager.ActionBtn(p, "Copy", delegate
                    {
                        try
                        {
                            if (item.Kind == "image" && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
                            {
                                BitmapImage bi = new BitmapImage(new Uri(item.ImagePath));
                                Clipboard.SetImage(bi);
                            }
                            else
                            {
                                Clipboard.SetText(item.Text ?? "");
                            }
                            ctx.Notify("Clipboard", "Copied back to clipboard.");
                        }
                        catch (Exception ex) { ctx.Notify("Clipboard Error", ex.Message); }
                    }, true));
                    btns.Children.Add(ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        if (!string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath)) { try { File.Delete(item.ImagePath); } catch { } }
                        ctx.Store.Clipboard.Remove(item);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    }));
                    DockPanel.SetDock(btns, Dock.Right);
                    header.Children.Add(btns);
                    header.Children.Add(ThemeManager.Muted(p, (item.Pinned ? "\u2605 " : "") + item.Kind.ToUpperInvariant(), 10.5));
                    card.Children.Add(header);

                    if (item.Kind == "image" && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
                    {
                        try
                        {
                            BitmapImage bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.DecodePixelHeight = 64;
                            bi.UriSource = new Uri(item.ImagePath);
                            bi.EndInit();
                            card.Children.Add(new Image { Source = bi, Height = 64, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) });
                        }
                        catch { }
                    }
                    else
                    {
                        string txt = item.Text ?? "";
                        if (txt.Length > 260) txt = txt.Substring(0, 260) + "...";
                        TextBlock tb = new TextBlock { Text = txt, Foreground = p.TextPrimary, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
                        card.Children.Add(tb);
                    }
                    listHost.Children.Add(ThemeManager.Card(p, card));
                }
            };

            search.TextChanged += delegate
            {
                _clipFilter = search.Text ?? "";
                renderList();
            };
            renderList();
            return root;
        }

        // 3. Notes & Checklists
        public static UIElement BuildNotes(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            Grid layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            StackPanel newRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            newRow.Children.Add(ThemeManager.ActionBtn(p, "+ Note", delegate
            {
                NoteItem n = new NoteItem { Title = "New Note", Body = "", IsChecklist = false };
                ctx.Store.Notes.Insert(0, n);
                _selectedNoteId = n.Id;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            newRow.Children.Add(ThemeManager.ActionBtn(p, "+ List", delegate
            {
                NoteItem n = new NoteItem { Title = "New Checklist", IsChecklist = true };
                n.Checklist.Add(new ChecklistEntry("First item", false));
                ctx.Store.Notes.Insert(0, n);
                _selectedNoteId = n.Id;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));
            left.Children.Add(newRow);

            NoteItem active = null;
            for (int i = 0; i < ctx.Store.Notes.Count; i++)
            {
                if (ctx.Store.Notes[i].Id == _selectedNoteId) { active = ctx.Store.Notes[i]; break; }
            }
            if (active == null && ctx.Store.Notes.Count > 0)
            {
                active = ctx.Store.Notes[0];
                _selectedNoteId = active.Id;
            }

            for (int i = 0; i < ctx.Store.Notes.Count; i++)
            {
                NoteItem n = ctx.Store.Notes[i];
                bool isSel = (active != null && n.Id == active.Id);
                Button b = ThemeManager.ActionBtn(p, (n.IsChecklist ? "\u2611 " : "\u270E ") + (string.IsNullOrEmpty(n.Title) ? "Untitled" : n.Title), delegate
                {
                    _selectedNoteId = n.Id;
                    ctx.RefreshCurrentView();
                }, isSel);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.Margin = new Thickness(0, 0, 0, 4);
                left.Children.Add(b);
            }
            Grid.SetColumn(left, 0);
            layout.Children.Add(left);

            if (active == null)
            {
                Border empty = ThemeManager.Card(p, ThemeManager.Muted(p, "Create a note or checklist to start. Everything auto-saves locally."));
                Grid.SetColumn(empty, 1);
                layout.Children.Add(empty);
                return layout;
            }

            StackPanel editor = new StackPanel();
            DockPanel titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            Button delBtn = ThemeManager.ActionBtn(p, "Delete", delegate
            {
                ctx.Store.Notes.Remove(active);
                _selectedNoteId = "";
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            });
            DockPanel.SetDock(delBtn, Dock.Right);
            titleRow.Children.Add(delBtn);
            TextBox titleBox = ThemeManager.Input(p, active.Title);
            titleBox.TextChanged += delegate
            {
                active.Title = titleBox.Text;
                active.UpdatedIso = DateTime.UtcNow.ToString("o");
                ctx.SaveSoon();
            };
            titleRow.Children.Add(titleBox);
            editor.Children.Add(titleRow);

            if (!active.IsChecklist)
            {
                TextBox body = ThemeManager.Input(p, active.Body);
                body.AcceptsReturn = true;
                body.TextWrapping = TextWrapping.Wrap;
                body.Height = 220;
                body.VerticalContentAlignment = VerticalAlignment.Top;
                body.TextChanged += delegate
                {
                    active.Body = body.Text;
                    active.UpdatedIso = DateTime.UtcNow.ToString("o");
                    ctx.SaveSoon();
                };
                editor.Children.Add(body);
            }
            else
            {
                for (int i = 0; i < active.Checklist.Count; i++)
                {
                    ChecklistEntry entry = active.Checklist[i];
                    DockPanel row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                    Button rm = ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        active.Checklist.Remove(entry);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    });
                    DockPanel.SetDock(rm, Dock.Right);
                    row.Children.Add(rm);
                    CheckBox cb = ThemeManager.Toggle(p, "", entry.Done, delegate
                    {
                        entry.Done = !entry.Done;
                        ctx.SaveNow();
                    });
                    DockPanel.SetDock(cb, Dock.Left);
                    row.Children.Add(cb);
                    TextBox itemTxt = ThemeManager.Input(p, entry.Text);
                    itemTxt.TextChanged += delegate
                    {
                        entry.Text = itemTxt.Text;
                        ctx.SaveSoon();
                    };
                    row.Children.Add(itemTxt);
                    editor.Children.Add(row);
                }
                StackPanel addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                TextBox newEntry = ThemeManager.Input(p, "", 240);
                addRow.Children.Add(newEntry);
                addRow.Children.Add(ThemeManager.ActionBtn(p, "Add Item", delegate
                {
                    string t = (newEntry.Text ?? "").Trim();
                    if (t.Length == 0) return;
                    active.Checklist.Add(new ChecklistEntry(t, false));
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }, true));
                editor.Children.Add(addRow);
            }

            Border edCard = ThemeManager.Card(p, editor);
            Grid.SetColumn(edCard, 1);
            layout.Children.Add(edCard);
            return layout;
        }

        // 4. Links & Web Search
        public static UIElement BuildLinks(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            // Search box
            StackPanel sCard = new StackPanel();
            sCard.Children.Add(ThemeManager.Title(p, "Web Search", 12.5));
            sCard.Children.Add(ThemeManager.Muted(p, "Opens your default browser to the selected search engine (no background requests).", 10.5));
            StackPanel sRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            TextBox qBox = ThemeManager.Input(p, "", 320);
            ComboBox eng = ThemeManager.Combo(p, 120);
            string[] engines = new string[] { "DuckDuckGo", "Google", "Bing", "Brave" };
            for (int i = 0; i < engines.Length; i++) eng.Items.Add(engines[i]);
            eng.SelectedItem = ctx.Store.Settings.SearchEngine;
            if (eng.SelectedIndex < 0) eng.SelectedIndex = 0;
            eng.SelectionChanged += delegate
            {
                if (eng.SelectedItem != null) { ctx.Store.Settings.SearchEngine = eng.SelectedItem.ToString(); ctx.SaveNow(); }
            };
            sRow.Children.Add(qBox);
            sRow.Children.Add(eng);
            sRow.Children.Add(ThemeManager.ActionBtn(p, "Search", delegate
            {
                string q = (qBox.Text ?? "").Trim();
                if (q.Length == 0) return;
                string e = ctx.Store.Settings.SearchEngine ?? "DuckDuckGo";
                string url = "https://duckduckgo.com/?q=" + Uri.EscapeDataString(q);
                if (e == "Google") url = "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
                else if (e == "Bing") url = "https://www.bing.com/search?q=" + Uri.EscapeDataString(q);
                else if (e == "Brave") url = "https://search.brave.com/search?q=" + Uri.EscapeDataString(q);
                OpenUrlSafe(ctx, url);
            }, true));
            sCard.Children.Add(sRow);
            root.Children.Add(ThemeManager.Card(p, sCard));

            // Add shortcut
            StackPanel addP = new StackPanel();
            addP.Children.Add(ThemeManager.Title(p, "Saved Shortcuts", 12.5));
            StackPanel addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
            TextBox titleBox = ThemeManager.Input(p, "", 160);
            titleBox.ToolTip = "Label";
            TextBox urlBox = ThemeManager.Input(p, "https://", 280);
            urlBox.Margin = new Thickness(6, 0, 6, 0);
            addRow.Children.Add(titleBox);
            addRow.Children.Add(urlBox);
            addRow.Children.Add(ThemeManager.ActionBtn(p, "Save", delegate
            {
                string u = (urlBox.Text ?? "").Trim();
                string t = (titleBox.Text ?? "").Trim();
                if (u.Length == 0) return;
                if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    u = "https://" + u;
                if (t.Length == 0) t = u;
                ctx.Store.Links.Add(new ShortcutLink(t, u));
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }, true));
            addP.Children.Add(addRow);

            if (ctx.Store.Links.Count == 0)
            {
                addP.Children.Add(ThemeManager.Muted(p, "No shortcuts saved yet."));
            }
            else
            {
                for (int i = 0; i < ctx.Store.Links.Count; i++)
                {
                    ShortcutLink link = ctx.Store.Links[i];
                    DockPanel row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                    StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal };
                    acts.Children.Add(ThemeManager.ActionBtn(p, "Open", delegate { OpenUrlSafe(ctx, link.Url); }, true));
                    acts.Children.Add(ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        ctx.Store.Links.Remove(link);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    }));
                    DockPanel.SetDock(acts, Dock.Right);
                    row.Children.Add(acts);
                    row.Children.Add(ThemeManager.Muted(p, link.Title + "  —  " + link.Url));
                    addP.Children.Add(row);
                }
            }
            root.Children.Add(ThemeManager.Card(p, addP));
            return root;
        }

        // 5. Weather
        public static UIElement BuildWeather(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            StackPanel cfg = new StackPanel();
            cfg.Children.Add(ThemeManager.Muted(p, "Internet disclosure: Weather uses Open-Meteo (free, no API key). Requests are only made when you enable Weather and click Refresh.", 11));
            cfg.Children.Add(ThemeManager.Toggle(p, "Enable internet weather lookups", ctx.Store.Settings.WeatherEnabled, delegate
            {
                ctx.Store.Settings.WeatherEnabled = !ctx.Store.Settings.WeatherEnabled;
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            TextBox cityBox = ThemeManager.Input(p, ctx.Store.Settings.WeatherCity, 210);
            cityBox.ToolTip = "City name (e.g. London, Mumbai, Tokyo)";
            cityBox.TextChanged += delegate { ctx.Store.Settings.WeatherCity = cityBox.Text; };
            row.Children.Add(cityBox);
            row.Children.Add(ThemeManager.ActionBtn(p, ctx.Store.Settings.TempUnit == "F" ? "Unit: °F" : "Unit: °C", delegate
            {
                ctx.Store.Settings.TempUnit = (ctx.Store.Settings.TempUnit == "F") ? "C" : "F";
                ctx.SaveNow();
                ctx.RefreshCurrentView();
            }));
            row.Children.Add(ThemeManager.ActionBtn(p, "Refresh", delegate
            {
                if (!ctx.Store.Settings.WeatherEnabled)
                {
                    _weatherStatus = "Enable internet weather lookups first.";
                    ctx.RefreshCurrentView();
                    return;
                }
                string city = (cityBox.Text ?? "").Trim();
                ctx.Store.Settings.WeatherCity = city;
                ctx.SaveNow();
                _weatherStatus = "Fetching weather...";
                ctx.RefreshCurrentView();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err;
                    WeatherSnapshot ws = NetworkClients.FetchWeather(city, out err);
                    ctx.GetWindow().Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!string.IsNullOrEmpty(err)) _weatherStatus = "Error: " + err;
                        else { ctx.Weather = ws; _weatherStatus = "Updated " + ws.UpdatedLocal.ToString("HH:mm"); }
                        ctx.RefreshCurrentView();
                    }));
                });
            }, true));
            cfg.Children.Add(row);
            if (!string.IsNullOrEmpty(_weatherStatus)) cfg.Children.Add(ThemeManager.Muted(p, _weatherStatus, 11));
            root.Children.Add(ThemeManager.Card(p, cfg));

            if (ctx.Weather != null && ctx.Weather.Available)
            {
                bool f = ctx.Store.Settings.TempUnit == "F";
                StackPanel cur = new StackPanel();
                cur.Children.Add(ThemeManager.Title(p, ctx.Weather.LocationLabel, 14));
                double t = f ? ctx.Weather.TempC * 9.0 / 5.0 + 32.0 : ctx.Weather.TempC;
                double fl = f ? ctx.Weather.FeelsLikeC * 9.0 / 5.0 + 32.0 : ctx.Weather.FeelsLikeC;
                string u = f ? "°F" : "°C";
                cur.Children.Add(ThemeManager.Title(p, string.Format("{0:0.0}{1}  •  {2}", t, u, ctx.Weather.Condition), 20));
                cur.Children.Add(ThemeManager.Muted(p, string.Format("Feels like {0:0.0}{1}  •  Humidity {2}%  •  Wind {3:0.0} km/h", fl, u, ctx.Weather.Humidity, ctx.Weather.WindKmh)));
                root.Children.Add(ThemeManager.Card(p, cur));

                if (ctx.Weather.Forecast.Count > 0)
                {
                    UniformGrid fc = new UniformGrid { Columns = Math.Min(4, ctx.Weather.Forecast.Count) };
                    for (int i = 0; i < ctx.Weather.Forecast.Count; i++)
                    {
                        WeatherDay d = ctx.Weather.Forecast[i];
                        double hi = f ? d.HighC * 9.0 / 5.0 + 32.0 : d.HighC;
                        double lo = f ? d.LowC * 9.0 / 5.0 + 32.0 : d.LowC;
                        StackPanel dp = new StackPanel();
                        dp.Children.Add(ThemeManager.Title(p, d.DayLabel, 12));
                        dp.Children.Add(ThemeManager.Muted(p, d.Condition));
                        dp.Children.Add(ThemeManager.Muted(p, string.Format("{0:0}{2} / {1:0}{2}", hi, lo, u)));
                        fc.Children.Add(ThemeManager.Card(p, dp, new Thickness(0, 0, 6, 0)));
                    }
                    root.Children.Add(fc);
                }
            }
            return root;
        }

        // 6. Unit Converter
        public static UIElement BuildConverter(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();
            StackPanel card = new StackPanel();

            StackPanel top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            ComboBox catBox = ThemeManager.Combo(p, 150);
            for (int i = 0; i < UnitConverter.Categories.Length; i++) catBox.Items.Add(UnitConverter.Categories[i]);
            catBox.SelectedItem = _convCategory;
            catBox.SelectionChanged += delegate
            {
                if (catBox.SelectedItem == null) return;
                _convCategory = catBox.SelectedItem.ToString();
                string[] u = UnitConverter.GetUnits(_convCategory);
                _convFrom = u.Length > 0 ? u[0] : "";
                _convTo = u.Length > 1 ? u[1] : _convFrom;
                _convResultText = "";
                ctx.RefreshCurrentView();
            };
            top.Children.Add(catBox);
            card.Children.Add(top);

            if (_convCategory == "Currency")
            {
                card.Children.Add(ThemeManager.Muted(p, "Disclosure: Currency conversions require live rates from Frankfurter API (free, no key). Disabled until you opt in and refresh.", 10.5));
                StackPanel curRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 8) };
                curRow.Children.Add(ThemeManager.Toggle(p, "Allow live currency rates", ctx.Store.Settings.CurrencyOnlineEnabled, delegate
                {
                    ctx.Store.Settings.CurrencyOnlineEnabled = !ctx.Store.Settings.CurrencyOnlineEnabled;
                    ctx.SaveNow();
                }));
                curRow.Children.Add(ThemeManager.ActionBtn(p, "Refresh Rates", delegate
                {
                    if (!ctx.Store.Settings.CurrencyOnlineEnabled)
                    {
                        _convResultText = "Enable live currency rates first.";
                        ctx.RefreshCurrentView();
                        return;
                    }
                    _convResultText = "Loading rates...";
                    ctx.RefreshCurrentView();
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string err;
                        Dictionary<string, double> rates = NetworkClients.FetchCurrencyRatesFromUsd(out err);
                        ctx.GetWindow().Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!string.IsNullOrEmpty(err)) _convResultText = "Rate error: " + err;
                            else
                            {
                                ctx.CurrencyRates = rates;
                                ctx.CurrencyUpdatedLocal = DateTime.Now;
                                _convResultText = "Loaded " + rates.Count + " rates at " + ctx.CurrencyUpdatedLocal.ToString("HH:mm");
                            }
                            ctx.RefreshCurrentView();
                        }));
                    });
                }));
                card.Children.Add(curRow);
            }

            StackPanel convRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 8) };
            TextBox valBox = ThemeManager.Input(p, _convInput, 120);
            valBox.TextChanged += delegate { _convInput = valBox.Text; };
            string[] units = UnitConverter.GetUnits(_convCategory);
            ComboBox fromBox = ThemeManager.Combo(p, 110);
            ComboBox toBox = ThemeManager.Combo(p, 110);
            for (int i = 0; i < units.Length; i++) { fromBox.Items.Add(units[i]); toBox.Items.Add(units[i]); }
            fromBox.SelectedItem = _convFrom;
            if (fromBox.SelectedIndex < 0 && fromBox.Items.Count > 0) fromBox.SelectedIndex = 0;
            toBox.SelectedItem = _convTo;
            if (toBox.SelectedIndex < 0 && toBox.Items.Count > 1) toBox.SelectedIndex = 1;
            fromBox.SelectionChanged += delegate { if (fromBox.SelectedItem != null) _convFrom = fromBox.SelectedItem.ToString(); };
            toBox.SelectionChanged += delegate { if (toBox.SelectedItem != null) _convTo = toBox.SelectedItem.ToString(); };

            convRow.Children.Add(valBox);
            convRow.Children.Add(fromBox);
            convRow.Children.Add(new TextBlock { Text = "\u2192", Foreground = p.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 8, 0) });
            convRow.Children.Add(toBox);
            convRow.Children.Add(ThemeManager.ActionBtn(p, "Convert", delegate
            {
                double val;
                if (!double.TryParse(_convInput, NumberStyles.Float, CultureInfo.InvariantCulture, out val))
                {
                    _convResultText = "Enter a valid number.";
                }
                else
                {
                    double res;
                    string err;
                    if (UnitConverter.TryConvert(_convCategory, val, _convFrom, _convTo, ctx.CurrencyRates, out res, out err))
                        _convResultText = string.Format(CultureInfo.InvariantCulture, "{0} {1}  =  {2:0.####} {3}", val, _convFrom, res, _convTo);
                    else
                        _convResultText = err;
                }
                ctx.RefreshCurrentView();
            }, true));
            card.Children.Add(convRow);

            if (!string.IsNullOrEmpty(_convResultText))
                card.Children.Add(ThemeManager.Title(p, _convResultText, 16));

            root.Children.Add(ThemeManager.Card(p, card));
            return root;
        }

        // 7. File Tools (Current Download, Shelf with drag-out, Image Converter/Resizer, LAN Phone-to-PC Transfer)
        public static UIElement BuildFiles(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();

            // Current / most recent download card (click to open, drag out to another app/folder)
            DownloadEntry dl = DownloadsMonitor.GetCurrentOrLatest(null);
            StackPanel dlP = new StackPanel();
            dlP.Children.Add(ThemeManager.CardHeader(p, ThemeManager.IconDownload, dl != null && dl.IsInProgress ? "DOWNLOADING NOW" : "LATEST DOWNLOAD"));
            if (dl == null)
            {
                dlP.Children.Add(ThemeManager.Muted(p, "No recent download detected in your Downloads folder.", 11));
            }
            else
            {
                DockPanel dlRow = new DockPanel();
                StackPanel dlActs = new StackPanel { Orientation = Orientation.Horizontal };
                dlActs.Children.Add(ThemeManager.ActionBtn(p, "Open", delegate
                {
                    if (dl.IsInProgress) { ctx.Notify("Download", "File is still downloading."); return; }
                    if (File.Exists(dl.FilePath)) { try { Process.Start(dl.FilePath); } catch (Exception ex) { ctx.Notify("Download", ex.Message); } }
                }, true));
                dlActs.Children.Add(ThemeManager.ActionBtn(p, "Folder", delegate
                {
                    if (File.Exists(dl.FilePath)) { try { Process.Start("explorer.exe", "/select,\"" + dl.FilePath + "\""); } catch { } }
                }));
                DockPanel.SetDock(dlActs, Dock.Right);
                dlRow.Children.Add(dlActs);

                StackPanel dlMeta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
                dlMeta.ToolTip = "Click to open, or drag out to another app or folder";
                dlMeta.Children.Add(new TextBlock { Text = dl.FileName, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = p.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 360 });
                dlMeta.Children.Add(ThemeManager.Muted(p, DownloadsMonitor.FormatSize(dl.SizeBytes) + (dl.IsInProgress ? "  •  In progress" : "  •  Ready — drag to copy out"), 10.5));
                Point dragStart = new Point();
                dlMeta.PreviewMouseLeftButtonDown += delegate(object s, System.Windows.Input.MouseButtonEventArgs e)
                {
                    dragStart = e.GetPosition(null);
                };
                dlMeta.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
                {
                    if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || !File.Exists(dl.FilePath)) return;
                    Point cur = e.GetPosition(null);
                    if (Math.Abs(cur.X - dragStart.X) > 6 || Math.Abs(cur.Y - dragStart.Y) > 6)
                    {
                        try { DragDrop.DoDragDrop(dlMeta, new DataObject(DataFormats.FileDrop, new string[] { dl.FilePath }), DragDropEffects.Copy); } catch { }
                    }
                };
                dlMeta.MouseLeftButtonUp += delegate(object s, System.Windows.Input.MouseButtonEventArgs e)
                {
                    if (!dl.IsInProgress && File.Exists(dl.FilePath))
                    {
                        try { Process.Start(dl.FilePath); } catch (Exception ex) { ctx.Notify("Download", ex.Message); }
                    }
                };
                dlRow.Children.Add(dlMeta);
                dlP.Children.Add(dlRow);
            }
            root.Children.Add(ThemeManager.Card(p, dlP));

            // File shelf (drag files in AND drag parked files out)
            StackPanel shelf = new StackPanel();
            shelf.AllowDrop = true;
            shelf.Drop += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    for (int i = 0; i < files.Length; i++)
                    {
                        ctx.Store.FileShelf.Insert(0, new ShelfFileItem(files[i]));
                    }
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }
            };
            DockPanel shelfHead = new DockPanel();
            shelfHead.Children.Add(ThemeManager.ActionBtn(p, "+ Add File", delegate
            {
                OpenFileDialog dlg = new OpenFileDialog { Multiselect = true };
                if (dlg.ShowDialog() == true)
                {
                    for (int i = 0; i < dlg.FileNames.Length; i++)
                        ctx.Store.FileShelf.Insert(0, new ShelfFileItem(dlg.FileNames[i]));
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }
            }, true));
            shelfHead.Children.Add(ThemeManager.Title(p, "File Shelf (drag files here or drag out)", 12.5));
            shelf.Children.Add(shelfHead);

            if (ctx.Store.FileShelf.Count == 0)
            {
                shelf.Children.Add(ThemeManager.Muted(p, "No parked files yet. Drag local files onto this card or click + Add File."));
            }
            else
            {
                for (int i = 0; i < ctx.Store.FileShelf.Count && i < 20; i++)
                {
                    ShelfFileItem fi = ctx.Store.FileShelf[i];
                    bool exists = File.Exists(fi.FilePath);
                    DockPanel r = new DockPanel { Margin = new Thickness(0, 3, 0, 2) };
                    StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal };
                    acts.Children.Add(ThemeManager.ActionBtn(p, "Open", delegate
                    {
                        if (File.Exists(fi.FilePath)) { try { Process.Start(fi.FilePath); } catch (Exception ex) { ctx.Notify("File", ex.Message); } }
                        else ctx.Notify("File missing", fi.FilePath);
                    }));
                    acts.Children.Add(ThemeManager.ActionBtn(p, "Folder", delegate
                    {
                        if (File.Exists(fi.FilePath)) { try { Process.Start("explorer.exe", "/select,\"" + fi.FilePath + "\""); } catch { } }
                    }));
                    acts.Children.Add(ThemeManager.ActionBtn(p, "\u2715", delegate
                    {
                        ctx.Store.FileShelf.Remove(fi);
                        ctx.SaveNow();
                        ctx.RefreshCurrentView();
                    }));
                    DockPanel.SetDock(acts, Dock.Right);
                    r.Children.Add(acts);
                    TextBlock fnTxt = ThemeManager.Muted(p, Path.GetFileName(fi.FilePath) + (exists ? "" : " (missing)"));
                    fnTxt.Cursor = exists ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow;
                    fnTxt.ToolTip = exists ? "Drag out to another app or folder" : "File no longer exists";
                    Point sPt = new Point();
                    fnTxt.PreviewMouseLeftButtonDown += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { sPt = e.GetPosition(null); };
                    fnTxt.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
                    {
                        if (!exists || e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) return;
                        Point cur = e.GetPosition(null);
                        if (Math.Abs(cur.X - sPt.X) > 6 || Math.Abs(cur.Y - sPt.Y) > 6)
                        {
                            try { DragDrop.DoDragDrop(fnTxt, new DataObject(DataFormats.FileDrop, new string[] { fi.FilePath }), DragDropEffects.Copy); } catch { }
                        }
                    };
                    r.Children.Add(fnTxt);
                    shelf.Children.Add(r);
                }
            }
            root.Children.Add(ThemeManager.Card(p, shelf));

            // Image convert & resize
            StackPanel imgP = new StackPanel();
            imgP.Children.Add(ThemeManager.Title(p, "Image Converter / Resizer (100% Local)", 12.5));
            StackPanel imgRow1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
            TextBox pathBox = ThemeManager.Input(p, _imgInputPath, 340);
            pathBox.TextChanged += delegate { _imgInputPath = pathBox.Text; };
            imgRow1.Children.Add(pathBox);
            imgRow1.Children.Add(ThemeManager.ActionBtn(p, "Browse", delegate
            {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" };
                if (dlg.ShowDialog() == true) { _imgInputPath = dlg.FileName; ctx.RefreshCurrentView(); }
            }));
            imgP.Children.Add(imgRow1);

            StackPanel imgRow2 = new StackPanel { Orientation = Orientation.Horizontal };
            ComboBox fmtBox = ThemeManager.Combo(p, 90);
            string[] fmts = new string[] { "PNG", "JPEG", "BMP", "GIF", "TIFF" };
            for (int i = 0; i < fmts.Length; i++) fmtBox.Items.Add(fmts[i]);
            fmtBox.SelectedItem = _imgFormat;
            fmtBox.SelectionChanged += delegate { if (fmtBox.SelectedItem != null) _imgFormat = fmtBox.SelectedItem.ToString(); };
            TextBox wBox = ThemeManager.Input(p, _imgWidth, 70); wBox.ToolTip = "Width px (blank = auto)";
            wBox.TextChanged += delegate { _imgWidth = wBox.Text; };
            TextBox hBox = ThemeManager.Input(p, _imgHeight, 70); hBox.ToolTip = "Height px (blank = auto)";
            hBox.Margin = new Thickness(6, 0, 8, 0);
            hBox.TextChanged += delegate { _imgHeight = hBox.Text; };
            imgRow2.Children.Add(fmtBox);
            imgRow2.Children.Add(wBox);
            imgRow2.Children.Add(hBox);
            imgRow2.Children.Add(ThemeManager.ActionBtn(p, "Convert & Save", delegate
            {
                int tw = 0, th = 0;
                int.TryParse(_imgWidth, out tw);
                int.TryParse(_imgHeight, out th);
                SaveFileDialog sfd = new SaveFileDialog
                {
                    FileName = string.IsNullOrEmpty(_imgInputPath) ? "converted" : (Path.GetFileNameWithoutExtension(_imgInputPath) + "_out"),
                    DefaultExt = "." + _imgFormat.ToLowerInvariant()
                };
                if (sfd.ShowDialog() == true)
                {
                    string err;
                    if (ImageTools.ConvertAndResize(_imgInputPath, sfd.FileName, _imgFormat, tw, th, 90, out err))
                        _imgStatus = "Saved: " + sfd.FileName;
                    else
                        _imgStatus = "Error: " + err;
                    ctx.RefreshCurrentView();
                }
            }, true));
            imgP.Children.Add(imgRow2);
            if (!string.IsNullOrEmpty(_imgStatus)) imgP.Children.Add(ThemeManager.Muted(p, _imgStatus, 11));
            root.Children.Add(ThemeManager.Card(p, imgP));

            // LAN Phone-to-PC Transfer (OFF by default)
            StackPanel lanP = new StackPanel();
            lanP.Children.Add(ThemeManager.Title(p, "Local-Network Phone-to-PC Transfer (Off by Default)", 12.5));
            lanP.Children.Add(ThemeManager.Muted(p, "Serves a PIN-protected local web page on your Wi-Fi/LAN only. Files never go to a cloud service. Windows Firewall may ask to allow local network access.", 10.5));
            StackPanel lanRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            lanRow.Children.Add(ThemeManager.ActionBtn(p, ctx.LanServer.IsRunning ? "Stop LAN Server" : "Enable LAN Transfer", delegate
            {
                if (ctx.LanServer.IsRunning)
                {
                    ctx.LanServer.Stop();
                }
                else
                {
                    string err;
                    if (!ctx.LanServer.Start(0, out err))
                        ctx.Notify("LAN Transfer Error", err);
                }
                ctx.RefreshCurrentView();
            }, !ctx.LanServer.IsRunning));
            if (ctx.LanServer.IsRunning)
            {
                lanRow.Children.Add(ThemeManager.Muted(p, "Open on phone: " + ctx.LanServer.LanUrl + "   •   PIN: " + ctx.LanServer.Pin));
            }
            lanP.Children.Add(lanRow);
            root.Children.Add(ThemeManager.Card(p, lanP));

            return root;
        }

        // 8. Timers & Focus
        public static UIElement BuildFocus(AppContext ctx)
        {
            ThemePalette p = ctx.Theme;
            StackPanel root = new StackPanel();
            StackPanel card = new StackPanel();

            StackPanel modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            string[] modes = new string[] { "Pomodoro", "Countdown", "Stopwatch" };
            for (int i = 0; i < modes.Length; i++)
            {
                string m = modes[i];
                modeRow.Children.Add(ThemeManager.ActionBtn(p, m, delegate
                {
                    ctx.Timer.SetMode(m);
                    ctx.RefreshCurrentView();
                }, ctx.Timer.Mode == m));
            }
            card.Children.Add(modeRow);

            TextBlock big = ThemeManager.Title(p, ctx.Timer.FormatDisplay(), 34);
            big.Foreground = ctx.Timer.Running ? p.Accent : p.TextPrimary;
            big.HorizontalAlignment = HorizontalAlignment.Center;
            card.Children.Add(big);
            TextBlock phaseLbl = ThemeManager.Muted(p, ctx.Timer.Phase + "  •  Completed focus sessions: " + ctx.Timer.CompletedFocusSessions);
            phaseLbl.HorizontalAlignment = HorizontalAlignment.Center;
            phaseLbl.Margin = new Thickness(0, 2, 0, 10);
            card.Children.Add(phaseLbl);

            StackPanel ctrl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            ctrl.Children.Add(ThemeManager.ActionBtn(p, ctx.Timer.Running ? "Pause" : "Start", delegate
            {
                ctx.Timer.Running = !ctx.Timer.Running;
                ctx.RefreshCurrentView();
            }, true));
            ctrl.Children.Add(ThemeManager.ActionBtn(p, "Reset", delegate
            {
                ctx.Timer.Reset();
                ctx.RefreshCurrentView();
            }));
            card.Children.Add(ctrl);

            if (ctx.Timer.Mode == "Countdown")
            {
                StackPanel cdRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
                int[] mins = new int[] { 1, 5, 10, 15, 30 };
                for (int i = 0; i < mins.Length; i++)
                {
                    int mm = mins[i];
                    cdRow.Children.Add(ThemeManager.ActionBtn(p, mm + "m", delegate
                    {
                        ctx.Timer.CustomCountdownSeconds = mm * 60;
                        ctx.Timer.RemainingSeconds = mm * 60;
                        ctx.Timer.Running = false;
                        ctx.RefreshCurrentView();
                    }));
                }
                card.Children.Add(cdRow);
            }
            else if (ctx.Timer.Mode == "Pomodoro")
            {
                StackPanel pRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                pRow.Children.Add(ThemeManager.Muted(p, "Focus/Short/Long (min): "));
                TextBox fm = ThemeManager.Input(p, ctx.Store.Settings.FocusMinutes.ToString(), 42);
                TextBox sb = ThemeManager.Input(p, ctx.Store.Settings.ShortBreakMinutes.ToString(), 42);
                TextBox lb = ThemeManager.Input(p, ctx.Store.Settings.LongBreakMinutes.ToString(), 42);
                sb.Margin = new Thickness(4, 0, 4, 0);
                lb.Margin = new Thickness(0, 0, 6, 0);
                pRow.Children.Add(fm); pRow.Children.Add(sb); pRow.Children.Add(lb);
                pRow.Children.Add(ThemeManager.ActionBtn(p, "Apply", delegate
                {
                    int v;
                    if (int.TryParse(fm.Text, out v) && v >= 1) ctx.Store.Settings.FocusMinutes = v;
                    if (int.TryParse(sb.Text, out v) && v >= 1) ctx.Store.Settings.ShortBreakMinutes = v;
                    if (int.TryParse(lb.Text, out v) && v >= 1) ctx.Store.Settings.LongBreakMinutes = v;
                    ctx.Timer.FocusMinutes = ctx.Store.Settings.FocusMinutes;
                    ctx.Timer.ShortBreakMinutes = ctx.Store.Settings.ShortBreakMinutes;
                    ctx.Timer.LongBreakMinutes = ctx.Store.Settings.LongBreakMinutes;
                    ctx.Timer.Reset();
                    ctx.SaveNow();
                    ctx.RefreshCurrentView();
                }));
                card.Children.Add(pRow);
            }

            card.Children.Add(ThemeManager.Toggle(p, "Play sound when timer finishes", ctx.Store.Settings.PlaySoundOnTimer, delegate
            {
                ctx.Store.Settings.PlaySoundOnTimer = !ctx.Store.Settings.PlaySoundOnTimer;
                ctx.SaveNow();
            }));
            root.Children.Add(ThemeManager.Card(p, card));
            return root;
        }

        private static void OpenUrlSafe(AppContext ctx, string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ctx.Notify("Open URL", ex.Message);
            }
        }
    }
}
