using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Wakebyte;
using Wakebyte.Localization;
using Wakebyte.Services;

internal static class FeatureChecks
{
    public static async Task RunAsync(Func<string, Func<Task>, Task> check, Action<bool, string> assert, string root)
    {
        var localizer = Localizer.Current;
        await check("Language files have matching keys and format placeholders", () =>
        {
            assert(localizer.Languages.Count > 0 && localizer.Languages.All(x => Path.GetDirectoryName(x.FilePath) == Path.Combine(AppContext.BaseDirectory, "Lang")), "default language directory is not next to the executable");
            var files = localizer.Languages.Select(x => JsonSerializer.Deserialize<LanguageFile>(File.ReadAllText(x.FilePath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!).ToArray();
            var english = files.Single(x => x.Code == "EN_US");
            foreach (var file in files)
            {
                assert(file.Strings.Keys.Order().SequenceEqual(english.Strings.Keys.Order()), "missing translation keys: " + file.Code);
                foreach (var pair in english.Strings)
                {
                    var placeholders = (string text) => Regex.Matches(text, @"\{\d+(?:[^}]*)\}").Select(x => x.Value).Order();
                    assert(placeholders(pair.Value).SequenceEqual(placeholders(file.Strings[pair.Key])), "format mismatch: " + pair.Key);
                }
            }
            return Task.CompletedTask;
        });
        await check("Additional languages are discovered with system detection and English fallback", async () =>
        {
            var directory = Path.Combine(root, "languages"); Directory.CreateDirectory(directory);
            foreach (var file in localizer.Languages) File.Copy(file.FilePath, Path.Combine(directory, Path.GetFileName(file.FilePath)));
            var german = new LanguageFile { Code = "DE", Culture = "de-DE", Name = "Deutsch", Strings = new() { ["ustawienia"] = "Einstellungen" } };
            await File.WriteAllTextAsync(Path.Combine(directory, "DE.json"), JsonSerializer.Serialize(german));
            await File.WriteAllTextAsync(Path.Combine(directory, "broken.json"), "{}");
            try
            {
                localizer.Reload(directory);
                assert(localizer.Languages.Count == 3 && localizer.LoadErrors.Contains("broken.json"), "discovery or validation");
                assert(localizer.Detect(CultureInfo.GetCultureInfo("de-AT")) == "DE", "regional language detection");
                assert(localizer.Detect(CultureInfo.GetCultureInfo("ja-JP")) == "EN_US", "unsupported language fallback");
                localizer.Select("System", CultureInfo.GetCultureInfo("de-DE"));
                assert(L.T("ustawienia") == "Einstellungen" && L.T("anuluj") == "Cancel", "missing key fallback");
                await File.WriteAllTextAsync(Path.Combine(directory, "DE.json"), "broken");
                localizer.Select("DE"); assert(L.T("ustawienia") == "Settings", "edited malformed language crashed selection");
            }
            finally { localizer.Reload(); localizer.Select("PL"); }
        });
        await check("Touch edges and corner resize clamp without moving opposite edges", () =>
        {
            var size = new Size(640, 480);
            assert(BorderlessFrame.HitTest(size, new Point(630, 250), PointerType.Touch) == WindowEdge.East, "touch edge too small");
            assert(BorderlessFrame.HitTest(size, new Point(630, 250), PointerType.Mouse) is null, "mouse edge unexpectedly large");
            assert(BorderlessFrame.HitTest(size, new Point(616, 456), PointerType.Touch) == WindowEdge.SouthEast, "touch corner");
            assert(BorderlessFrame.HitTest(size, new Point(632, 250), PointerType.Pen) == WindowEdge.East, "pen edge");
            assert(BorderlessFrame.AllowsPointer(PointerType.Pen, false, false, false, false), "pen rejected when IsPrimary is false");
            assert(!BorderlessFrame.AllowsPointer(PointerType.Pen, true, true, false, true) && !BorderlessFrame.AllowsPointer(PointerType.Pen, true, false, true, true), "pen right/eraser accepted");
            assert(BorderlessFrame.SupportsHoverCursor(PointerType.Pen) && BorderlessFrame.SupportsHoverCursor(PointerType.Mouse) && !BorderlessFrame.SupportsHoverCursor(PointerType.Touch), "hover cursor pointer types");
            assert(BorderlessFrame.CursorKindFor(WindowEdge.East) == StandardCursorType.SizeWestEast && BorderlessFrame.CursorKindFor(WindowEdge.NorthWest) == StandardCursorType.TopLeftCorner && BorderlessFrame.CursorKindFor(WindowEdge.SouthEast) == StandardCursorType.BottomRightCorner && BorderlessFrame.CursorKindFor(null) is null, "resize cursor mapping");
            assert(BorderlessFrame.AllowsPointer(PointerType.Mouse, true, false, false, false) && !BorderlessFrame.AllowsPointer(PointerType.Mouse, false, false, false, true), "mouse button rule");
            assert(BorderlessFrame.AllowsPointer(PointerType.Touch, false, false, false, true) && !BorderlessFrame.AllowsPointer(PointerType.Touch, false, false, false, false), "touch primary rule");
            var resized = BorderlessFrame.Resize(new Rect(100, 100, 640, 480), new Vector(1000, 1000), WindowEdge.NorthWest, new Size(420, 360), new Size(1200, 900));
            assert(resized.Width == 420 && resized.Height == 360 && resized.Right == 740 && resized.Bottom == 580, "minimum or opposite corner changed");
            return Task.CompletedTask;
        });
        await using var session = HeadlessUnitTestSession.StartNew(typeof(UiTestApp));
        await check("Device grid shrinks tiles, wraps rows and retains consistent row heights", () => session.Dispatch(() =>
        {
            assert(DeviceGridPanel.MinimumCardWidth == 300 && DeviceGridPanel.Gap == 12, "device grid size constants");
            var panel = new DeviceGridPanel();
            for (var i = 0; i < 11; i++) panel.Children.Add(new Border { Child = new Border { Height = 150 + i % 3 * 20 } });
            foreach (var width in new[] { 2200d, 1800, 1450, 1100, 800, 690, 612, 320 })
            {
                panel.Measure(new Size(width, double.PositiveInfinity)); panel.Arrange(new Rect(0, 0, width, panel.DesiredSize.Height));
                var columns = DeviceGridPanel.Columns(width);
                assert(columns >= 1 && panel.Children.All(x => x.Bounds.Right <= width + 1), $"grid horizontal overflow at {width}: {panel.Children.Max(x => x.Bounds.Right)}");
                assert(panel.Children[0].Bounds.Width <= 2 * DeviceGridPanel.MinimumCardWidth + DeviceGridPanel.Gap, "tile stretched instead of adding columns");
                for (var rowStart = 0; rowStart < panel.Children.Count; rowStart += columns)
                {
                    var row = panel.Children.Skip(rowStart).Take(columns).ToList();
                    var maxDesired = row.Max(x => x.DesiredSize.Height);
                    assert(row.All(x => Math.Abs(x.Bounds.Height - maxDesired) <= 0.5), $"row heights differ at {width}");
                    assert(row.All(x => Math.Abs(x.Bounds.Y - row[0].Bounds.Y) <= 0.5), $"row not aligned at {width}");
                }
                if (columns > 1) assert(panel.Children[1].Bounds.Y == 0 && panel.Children[1].Bounds.X > 0, "devices not alongside");
                assert(panel.Children[columns].Bounds.Y >= panel.Children.Take(columns).Max(x => x.Bounds.Bottom) + DeviceGridPanel.Gap, "rows overlap");
            }
            assert(DeviceGridPanel.Columns(2200) == 7 && DeviceGridPanel.Columns(1800) == 5, "large display column count");
            assert(DeviceGridPanel.Columns(612) == 2 && DeviceGridPanel.Columns(611) == 1, "minimum card width boundary");
            return true;
        }, CancellationToken.None));
        await check("Device connection status combines availability and SSH and notifies changes", () =>
        {
            var computer = new Computer { Availability = Reachability.Unconfirmed, SshAvailable = false };
            var notifications = 0; computer.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Computer.ConnectionSummary)) notifications++; };
            assert(computer.ConnectionSummary == computer.StatusLabel + " | " + computer.StatusDetails, "status not combined");
            computer.Availability = Reachability.Available; computer.SshAvailable = true; computer.IsBusy = true; computer.Operation = "Testing";
            assert(notifications == 4 && computer.ConnectionSummary.EndsWith(" | Testing"), "status binding remains stale");
            return Task.CompletedTask;
        });
        await check("Counter tiles filter devices, preserve search, and show selection and hover", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "counter-filters"); var store = new DataStore(directory);
            await store.WriteAsync("computers.json", Enumerable.Range(1, 3).Select(i => new Computer { Name = "Device " + i, Host = "127.0.0.1", Mac = "AA:BB:CC:DD:EE:FE", System = "Debian", SshEnabled = false }).ToList());
            var main = new MainWindow(directory) { Height = 800 }; main.Show();
            for (var i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var list = main.FindControl<ItemsControl>("DeviceList")!; var devices = list.Items.Cast<Computer>().ToArray();
            devices[0].Availability = Reachability.Available; devices[1].Availability = Reachability.Unconfirmed; devices[2].Availability = Reachability.Unknown;
            var all = main.FindControl<Button>("AllFilter")!; var online = main.FindControl<Button>("OnlineFilter")!; var offline = main.FindControl<Button>("OfflineFilter")!;
            all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(all.Classes.Contains("selected") && list.Items.Count == 3, "all selection");
            online.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(online.Classes.Contains("selected") && !all.Classes.Contains("selected") && list.Items.Count == 1 && ((Computer)list.Items.Single()!).Online, "online filter");
            offline.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); assert(list.Items.Count == 2 && offline.Classes.Contains("selected"), "unconfirmed filter");
            main.FindControl<TextBox>("SearchBox")!.Text = "Device 2"; offline.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); assert(list.Items.Count == 1, "search combined with status");
            all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); assert(list.Items.Count == 1 && all.Classes.Contains("selected"), "status click lost search");
            main.FindControl<TextBox>("SearchBox")!.Text = "";
            assert(main.GetVisualDescendants().OfType<Button>().Count(x => x.Classes.Contains("counterFilter")) == 3, "redundant filters remain");
            assert(new[] { all, online, offline }.All(x => x.CornerRadius.TopLeft == 4 && x.CornerRadius.BottomRight == 4), "counter panel corners are not 4 DIP");
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark; await Task.Delay(40);
            var presenter = offline.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(); var before = ((ISolidColorBrush)presenter.Background!).Color;
            var center = offline.TranslatePoint(new Point(offline.Bounds.Width / 2, offline.Bounds.Height / 2), main)!.Value;
            main.MouseMove(center); await Task.Delay(30);
            assert(((ISolidColorBrush)presenter.Background!).Color != before, "dark filter has no hover highlight");
            var action = main.GetVisualDescendants().OfType<Button>().First(x => x.Classes.Contains("deviceAction") && x.Classes.Contains("primary"));
            var summary = main.GetVisualDescendants().OfType<TextBlock>().First(x => x.Classes.Contains("connectionSummary"));
            var heading = summary.GetVisualParent() as StackPanel;
            assert(summary.Text!.Contains(" | ") && heading is not null && Grid.GetColumn(heading) == 1 && heading.Children[0] is TextBlock { Classes: var titleClasses } && titleClasses.Contains("deviceName"), "name and status are not grouped to the right of the icon");
            assert(summary.Bounds.Y >= heading!.Children[0].Bounds.Bottom, "status overlaps name");
            var address = main.GetVisualDescendants().OfType<TextBlock>().First(x => x.Classes.Contains("deviceAddress"));
            var system = main.GetVisualDescendants().OfType<TextBlock>().First(x => x.Classes.Contains("deviceSystem"));
            assert(address.GetVisualParent() is WrapPanel && system.GetVisualParent() == address.GetVisualParent(), "system label is separated from address");
            var content = action.GetVisualDescendants().OfType<StackPanel>().First(); var offset = content.TranslatePoint(new Point(content.Bounds.Width / 2, content.Bounds.Height / 2), action)!.Value;
            assert(Math.Abs(offset.X - action.Bounds.Width / 2) <= 1 && Math.Abs(offset.Y - action.Bounds.Height / 2) <= 1, "action content not centered");
            var icon = content.Children.OfType<Viewbox>().Single(); var text = content.Children.OfType<TextBlock>().Single();
            assert(Math.Abs(icon.Bounds.Center.Y - text.Bounds.Center.Y) <= 1, "icon/text vertical centers differ");
            var actionPresenter = action.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(); var actionBefore = ((ISolidColorBrush)actionPresenter.Background!).Color;
            main.MouseMove(action.TranslatePoint(new Point(action.Bounds.Width / 2, action.Bounds.Height / 2), main)!.Value); await Task.Delay(30);
            assert(((ISolidColorBrush)actionPresenter.Background!).Color != actionBefore, "dark action has no hover highlight");
            main.Close(); Application.Current.RequestedThemeVariant = ThemeVariant.Default; return true;
        }, CancellationToken.None));
        await check("Escape dismisses settings and activity dialog without saving preferences", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "escape-settings"); var settings = new SettingsWindow(new SettingsService(directory)); settings.Show(); await Task.Delay(30);
            var combo = settings.FindControl<ComboBox>("ThemeInput")!; combo.Focus(); combo.IsDropDownOpen = true; await Task.Delay(30);
            settings.KeyPress(Key.Escape, Avalonia.Input.RawInputModifiers.None, PhysicalKey.Escape, null); settings.KeyRelease(Key.Escape, Avalonia.Input.RawInputModifiers.None, PhysicalKey.Escape, null); await Task.Delay(30);
            assert(settings.IsVisible && !combo.IsDropDownOpen, "first Escape should close dropdown");
            settings.KeyPress(Key.Escape, Avalonia.Input.RawInputModifiers.None, PhysicalKey.Escape, null); assert(!settings.IsVisible && !File.Exists(Path.Combine(directory, "settings.json")), "Escape saved preferences or left settings open");
            var owner = new Window(); owner.Show(); var info = Dialogs.Info(owner, "Activity log", "Test history"); var dialog = owner.OwnedWindows.Single(); await Task.Delay(30);
            dialog.KeyPress(Key.Escape, Avalonia.Input.RawInputModifiers.None, PhysicalKey.Escape, null); await info; assert(!dialog.IsVisible && owner.IsVisible, "Escape closed wrong window"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("Maximize and restore preserve normal dimensions and position repeatedly", () => session.Dispatch(async () =>
        {
            var window = new Window { Width = 640, Height = 480, Position = new PixelPoint(70, 80) }; WindowBar.Decorate(window); window.Show(); await Task.Delay(30);
            for (var i = 0; i < 3; i++)
            {
                var position = window.Position; var size = window.Bounds.Size;
                BorderlessFrame.ToggleMaximize(window); assert(window.WindowState == WindowState.Maximized, "maximize failed");
                window.Width = 1800; window.Height = 1000;
                BorderlessFrame.ToggleMaximize(window); await Task.Delay(40);
                assert(window.WindowState == WindowState.Normal && window.Bounds.Size == size && window.Position == position, $"restored {window.Bounds.Size} instead of {size}");
            }
            window.Close(); return true;
        }, CancellationToken.None));
        await check("Settings selectors, buttons and dropdown popup use 4 DIP application styling", () => session.Dispatch(async () =>
        {
            var settings = new SettingsWindow(new SettingsService(Path.Combine(root, "selector-settings"))); settings.Show(); await Task.Delay(40);
            var about = settings.FindControl<AboutPanel>("AboutPanel")!;
            assert(about.FindControl<SelectableTextBlock>("VersionValue")!.Text == BuildInfo.VersionDisplay && about.FindControl<SelectableTextBlock>("BuildValue")!.Text == BuildInfo.BuildId, "about version/build fields wrong");
            assert(about.FindControl<SelectableTextBlock>("VersionValue")!.Text != about.FindControl<SelectableTextBlock>("BuildValue")!.Text, "version and build are not separate");
            assert(about.FindControl<Button>("WebsiteLink")!.Tag as string == "https://bartku.eu" && about.FindControl<Button>("GithubLink")!.Tag as string == "https://github.bartku.eu", "about active links wrong");
            assert(about.FindControl<Button>("WebsiteLink")!.IsEnabled && about.FindControl<Button>("GithubLink")!.IsEnabled && !about.FindControl<Button>("FacebookLink")!.IsEnabled && !about.FindControl<Button>("XLink")!.IsEnabled, "about link enabled states wrong");
            assert(about.FindControl<TextBlock>("CopyrightText")!.Text == $"© {DateTime.Now.Year} BARTKU.EU" && about.FindControl<TextBlock>("RuntimeInfo")!.IsVisible, "about copyright/technical info missing");
            var web = about.FindControl<Button>("WebsiteLink")!; var gh = about.FindControl<Button>("GithubLink")!; var fb = about.FindControl<Button>("FacebookLink")!; var x = about.FindControl<Button>("XLink")!;
            assert(ToolTip.GetTip(web)?.ToString() == L.T("otworz_strone_bartku") && AutomationProperties.GetName(web) == L.T("otworz_strone_bartku") && ToolTip.GetTip(gh)?.ToString() == L.T("otworz_github_bartku") && AutomationProperties.GetName(gh) == L.T("otworz_github_bartku"), "about link tooltip/accessibility missing");
            assert(!fb.IsEnabled && !x.IsEnabled && fb.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == L.T("wkrotce")) && x.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == L.T("wkrotce")), "about inactive social slots wrong");
            var compactGrid = about.FindControl<Grid>("PanelGrid")!; var compactSep = about.FindControl<Border>("Separator")!;
            assert(compactGrid.RowDefinitions!.Count == 3 && compactGrid.ColumnDefinitions!.Count == 1 && compactSep.Height == 1 && double.IsNaN(compactSep.Width), "about compact layout not stacked");
            var saveSettings = settings.FindControl<Button>("SaveSettingsButton")!;
            assert(saveSettings.CornerRadius == new CornerRadius(4), "button corners are not 4 DIP");
            foreach (var name in new[] { "ThemeInput", "LanguageInput" })
            {
                var combo = settings.FindControl<ComboBox>(name)!; assert(combo.CornerRadius == new CornerRadius(4), "selector corners"); combo.IsDropDownOpen = true; await Task.Delay(40);
                var popup = combo.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>().Single();
                var popupBorder = popup.Child as Border;
                assert(popupBorder is { CornerRadius.TopLeft: 4, Padding.Left: 6 }, $"popup styling: {popup.Child?.GetType().Name}, {popupBorder?.Name}, {popupBorder?.CornerRadius}, {popupBorder?.Padding}");
                using (var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)Math.Ceiling(popupBorder!.Bounds.Width), (int)Math.Ceiling(popupBorder.Bounds.Height)))) { bitmap.Render(popupBorder); bitmap.Save(Path.Combine(root, name + "-popup.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions()); }
                combo.IsDropDownOpen = false;
            }
            settings.Close(); return true;
        }, CancellationToken.None));
        await check("Activity messages switch language after reload and retain unknown legacy text", async () =>
        {
            localizer.Select("PL"); var store = new DataStore(Path.Combine(root, "translated-log")); var log = new ActivityLog(store);
            var action = L.T("wylaczanie"); var result = L.F("polecenie_zakonczylo_sie_kodem_sprawdz_uprawnienia_konta_tryb_su", 127);
            await log.AppendAsync("My Debian", action, result);
            var saved = new ActivityLog(store); await saved.LoadAsync(); localizer.Select("EN_US");
            assert(saved.Entries[0].DisplayAction == L.T("wylaczanie") && saved.Entries[0].DisplayResult == L.F("polecenie_zakonczylo_sie_kodem_sprawdz_uprawnienia_konta_tryb_su", 127), "new log not translated");
            await store.WriteAsync("legacy.json", new[] { new LogEntry(DateTimeOffset.Now, "Original name", action, result) });
            File.Copy(Path.Combine(store.DirectoryPath, "legacy.json"), Path.Combine(store.DirectoryPath, "activity.json"), true);
            await saved.LoadAsync(); assert(saved.Entries[0].DisplayResult == L.F("polecenie_zakonczylo_sie_kodem_sprawdz_uprawnienia_konta_tryb_su", 127), "legacy formatted log not recognized");
            await saved.AppendAsync("Original name", "Custom event", "Original free text"); assert(saved.Entries[0].DisplayResult == "Original free text", "unknown history changed");
            assert(saved.Entries[1].Device == "Original name" && saved.Entries[1].Result == result, "original history lost");
            localizer.Select("PL"); assert(saved.Entries[1].DisplayAction == action && saved.Entries[1].DisplayResult == result, "switch back to Polish");
            await store.WriteAsync("activity.json", saved.Entries); await store.WriteAsync("activity.json", saved.Entries);
            var broken = new LogEntry(DateTimeOffset.Now, "Test", action, result) { ActionTranslation = new LogTranslation("", []) };
            await File.WriteAllTextAsync(Path.Combine(store.DirectoryPath, "activity.json"), JsonSerializer.Serialize(new[] { broken }));
            await saved.LoadAsync(); assert(saved.Entries.Count == 2 && store.RecoveryMessages.Count > 0, "invalid log metadata ignored good backup");
        });
        await check("Caption buttons show hover feedback and close the window", () => session.Dispatch(async () =>
        {
            var window = new Window { Width = 500, Height = 400 }; WindowBar.Decorate(window); window.Show(); await Task.Delay(30);
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark; await Task.Delay(30);
            var buttons = window.GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("caption")).ToList();
            assert(buttons.Count == 3, $"caption button count {buttons.Count}");
            foreach (var button in buttons)
            {
                var presenter = button.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First();
                var before = ((ISolidColorBrush)presenter.Background!).Color;
                var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(center); await Task.Delay(30);
                assert(((ISolidColorBrush)presenter.Background!).Color != before, "caption hover missing: " + string.Join(",", button.Classes));
            }
            var close = buttons.Single(x => x.Classes.Contains("close"));
            var closeCenter = close.TranslatePoint(new Point(close.Bounds.Width / 2, close.Bounds.Height / 2), window)!.Value;
            window.MouseDown(closeCenter, MouseButton.Left); window.MouseUp(closeCenter, MouseButton.Left); await Task.Delay(50);
            assert(!window.IsVisible, "caption close click did not close the window");
            Application.Current.RequestedThemeVariant = ThemeVariant.Default; return true;
        }, CancellationToken.None));
        await check("Every custom window uses native extended client area without custom frame", () => session.Dispatch(async () =>
        {
            var window = new Window { Width = 500, Height = 400 }; WindowBar.Decorate(window); window.Show(); await Task.Delay(30);
            assert(window.WindowDecorations == WindowDecorations.BorderOnly, "window decorations are not BorderOnly");
            assert(window.ExtendClientAreaToDecorationsHint && window.ExtendClientAreaTitleBarHeightHint == 36, "native extended client area not configured");
            var root = (Grid)window.Content!;
            assert(!window.GetVisualDescendants().OfType<Border>().Any(x => x.Name == "WindowFrame"), "legacy custom window frame remains");
            assert(root.Clip is null, "custom window clip remains");
            assert(root.Margin == window.WindowDecorationMargin, "window decoration margin not applied to content");
            var bar = window.GetVisualDescendants().OfType<WindowBar>().Single();
            assert(bar.Bounds.Height == 36, $"title bar height {bar.Bounds.Height}");
            window.WindowState = WindowState.Maximized; await Task.Delay(20);
            assert(window.ExtendClientAreaToDecorationsHint && !window.GetVisualDescendants().OfType<Border>().Any(x => x.Name == "WindowFrame"), "maximized window lost native chrome");
            window.WindowState = WindowState.Normal; await Task.Delay(20); window.Close(); return true;
        }, CancellationToken.None));
        await check("Slim scrollbar removes arrows and its thumb still scrolls", () => session.Dispatch(async () =>
        {
            var scroll = Dialogs.Scroll(new Border { Height = 2400 }); var window = new Window { Width = 400, Height = 300, Content = scroll }; window.Show(); await Task.Delay(40);
            scroll.Offset = new Vector(0, 100); await Task.Delay(40);
            var bar = scroll.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Single(x => x.Orientation == Avalonia.Layout.Orientation.Vertical);
            assert(bar.Bounds.Width == 14 && !bar.GetVisualDescendants().Any(x => x.Name == "PART_LineUpButton"), "legacy scrollbar template");
            var thumb = bar.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single();
            var position = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
            var before = scroll.Offset.Y; window.MouseDown(position, MouseButton.Left); window.MouseMove(position + new Vector(0, 30)); window.MouseUp(position + new Vector(0, 30), MouseButton.Left); await Task.Delay(30);
            assert(scroll.Offset.Y > before, "thumb drag no longer scrolls"); window.Close(); return true;
        }, CancellationToken.None));
        await check("Touch moves a custom title bar and resizes its corner", () => session.Dispatch(async () =>
        {
            var window = new Window { Width = 640, Height = 480, MinWidth = 320, MinHeight = 240 };
            WindowBar.Decorate(window); window.Show(); await Task.Delay(30);
            var original = window.Position;
            using (var touch = window.TouchBegin(new Point(160, 26)))
            {
                window.TouchMove(touch, new Point(220, 66));
                assert(window.Position == original + new PixelPoint(60, 40), $"touch titlebar did not move: {original} -> {window.Position}");
                window.TouchEnd(touch, new Point(160, 26));
            }
            using (var touch = window.TouchBegin(new Point(632, 472)))
            {
                window.TouchMove(touch, new Point(682, 502));
                assert(window.Width == 690 && window.Height == 510, "touch corner did not resize");
                window.TouchEnd(touch, new Point(682, 502));
            }
            var position = window.Position;
            using (var first = window.TouchBegin(new Point(180, 160)))
            using (var second = window.TouchBegin(new Point(180, 24)))
            {
                window.TouchMove(second, new Point(220, 64));
                assert(window.Position == position, "second finger unexpectedly moved window");
                window.TouchEnd(second, new Point(220, 64)); window.TouchEnd(first, new Point(180, 160));
            }
            using (var touch = window.TouchBegin(new Point(window.Bounds.Width - 24, 24)))
                window.TouchEnd(touch, new Point(window.Bounds.Width - 24, 24));
            assert(!window.IsVisible, "touch caption Close was intercepted by resize");
            return true;
        }, CancellationToken.None));
        await check("Small main window keeps caption, add button and scroll viewport inside", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "compact");
            foreach (var size in new[] { new Size(1280, 740), new Size(853, 500), new Size(640, 480), new Size(420, 360) })
            {
                var main = new MainWindow(directory) { Width = size.Width, Height = size.Height }; main.Show(); await Task.Delay(70);
                assert(main.Classes.Contains("compact") == (size.Width < 900), "responsive navigation");
                assert(main.FindControl<Border>("Sidebar")!.Padding.Left == (size.Width < 900 ? 8 : 18), "compact styling overridden by local values");
                assert(main.GetVisualDescendants().OfType<WindowBar>().Single().Bounds.Height == 36, "main title bar height");
                assert(main.ExtendClientAreaToDecorationsHint && main.WindowDecorations == WindowDecorations.BorderOnly, "main window native chrome");
                assert(main.FindControl<Grid>("MainArea")!.Margin.Top == (size.Width < 900 ? 18 : 24), "main content top spacing below 36 DIP bar");
                assert(Grid.GetRow(main.FindControl<StackPanel>("BrandPanel")!) == 0 && Grid.GetRow(main.FindControl<Border>("Sidebar")!) == 1 && Grid.GetRow(main.FindControl<Grid>("MainArea")!) == 1, "sidebar/content not below title bar");
                assert(!main.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == L.T("twoja_przestrzen")), "redundant sidebar section label remains");
                var brandText = main.FindControl<TextBlock>("BrandText")!; var brandPanel = main.FindControl<StackPanel>("BrandPanel")!;
                assert(brandText.IsVisible && brandPanel.Bounds.Y >= 0 && brandPanel.Bounds.Bottom <= 36.5, "brand is not inside title bar");
                var nav = main.FindControl<Button>("ComputersButton")!;
                var navStack = (StackPanel)nav.Content!;
                if (size.Width < 900)
                {
                    var navCenter = nav.TranslatePoint(new Point(nav.Bounds.Width / 2, nav.Bounds.Height / 2), main)!.Value;
                    var navContentCenter = navStack.TranslatePoint(new Point(navStack.Bounds.Width / 2, navStack.Bounds.Height / 2), main)!.Value;
                    assert(Math.Abs(navCenter.X - navContentCenter.X) <= 1 && Math.Abs(navCenter.Y - navContentCenter.Y) <= 1, $"slim nav icon not centered at {size}: {navCenter} vs {navContentCenter}");
                }
                foreach (var control in main.GetVisualDescendants().OfType<Button>().Where(x => x.Classes.Contains("caption")).Append(main.FindControl<Button>("AddButton")!).Concat(new[] { main.FindControl<Button>("ScanButton")!, main.FindControl<Button>("ImportButton")!, main.FindControl<Button>("ExportButton")! }))
                {
                    var rect = control.Bounds; var point = control.TranslatePoint(new Point(), main)!.Value;
                    assert(point.X >= 0 && point.Y >= 0 && point.X + rect.Width <= main.Bounds.Width + 1 && point.Y + rect.Height <= main.Bounds.Height + 1, $"clipped action at {size}: {control.Name}");
                }
                assert(main.FindControl<ScrollViewer>("MainScroll")!.Viewport.Height > 50, "no usable scroll viewport"); main.Close();
            }
            return true;
        }, CancellationToken.None));
        await check("Small editor keeps Save visible and form scrollable in English", () => session.Dispatch(async () =>
        {
            localizer.Select("EN_US"); var owner = new Window(); owner.Show();
            var editor = new ComputerEditor { Width = 380, Height = 340 }; editor.Show(owner); await Task.Delay(50);
            var save = editor.FindControl<Button>("SaveButton")!; var point = save.TranslatePoint(new Point(), editor)!.Value;
            assert(point.X >= 0 && point.X + save.Bounds.Width <= editor.Bounds.Width && point.Y + save.Bounds.Height <= editor.Bounds.Height, "save clipped");
            var scroll = editor.FindControl<ScrollViewer>("EditorScroll")!; assert(scroll.Extent.Height > scroll.Viewport.Height && scroll.Viewport.Height > 20, "form cannot scroll");
            assert(scroll.Offset.Y == 0, "new form skipped its first fields");
            editor.Close(); owner.Close(); localizer.Select("PL"); return true;
        }, CancellationToken.None));
        await check("Themes and language persist and live XAML translations update", () => session.Dispatch(async () =>
        {
            var settings = new SettingsService(Path.Combine(root, "preferences"));
            var editor = new ComputerEditor(); editor.Show();
            await settings.SaveAsync("Light", "EN_US"); await Task.Delay(40);
            assert(Application.Current!.RequestedThemeVariant == ThemeVariant.Light, "light theme");
            assert(editor.FindControl<Button>("SaveButton")!.Content?.ToString() == "Save computer", "XAML did not update language");
            assert(Application.Current.TryFindResource("WindowBrush", ThemeVariant.Light, out var brush) && ((ISolidColorBrush)brush!).Color.R > 200, "light palette not applied");
            var reloaded = new SettingsService(Path.Combine(root, "preferences")); await reloaded.LoadAsync();
            assert(reloaded.Settings.Theme == "Light" && reloaded.Settings.Language == "EN_US", "settings not persisted");
            await settings.SaveAsync("Dark", "PL"); assert(Application.Current.RequestedThemeVariant == ThemeVariant.Dark, "dark theme");
            assert(editor.FindControl<Button>("SaveButton")!.Content?.ToString() == "Zapisz komputer", "Polish live binding");
            await settings.SaveAsync("System", "System"); assert(Application.Current.RequestedThemeVariant == ThemeVariant.Default, "OS theme following disabled");
            editor.Close(); localizer.Select("PL"); return true;
        }, CancellationToken.None));
        await check("Settings and information dialogs fit small windows", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show();
            var settings = new SettingsWindow(new SettingsService(Path.Combine(root, "small-settings"))) { Width = 360, Height = 340 };
            settings.Show(owner); await Task.Delay(30);
            var save = settings.FindControl<Button>("SaveSettingsButton")!; var point = save.TranslatePoint(new Point(), settings)!.Value;
            assert(point.X >= 0 && point.X + save.Bounds.Width <= settings.Bounds.Width && point.Y + save.Bounds.Height <= settings.Bounds.Height, "settings Save clipped");
            var smallAbout = settings.FindControl<AboutPanel>("AboutPanel")!;
            assert(smallAbout.FindControl<SelectableTextBlock>("VersionValue")!.Text == BuildInfo.VersionDisplay && smallAbout.FindControl<SelectableTextBlock>("BuildValue")!.Text == BuildInfo.BuildId, "build info absent"); settings.Close();
            var info = Dialogs.Info(owner, "Test", string.Join("\n", Enumerable.Repeat("A long activity log entry", 100)));
            var dialog = owner.OwnedWindows.Single(); dialog.Width = 360; dialog.Height = 340; await Task.Delay(30);
            var scroll = dialog.GetVisualDescendants().OfType<ScrollViewer>().First();
            assert(scroll.Extent.Height > scroll.Viewport.Height, "dialog cannot scroll"); dialog.Close(); await info; owner.Close(); return true;
        }, CancellationToken.None));
        await check("Corrupt preferences fall back without overwriting personal devices", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "broken-preferences"); Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "settings.json"); await File.WriteAllTextAsync(path, "broken");
            var settings = new SettingsService(directory); await settings.LoadAsync();
            assert(settings.Settings.Theme == "System" && settings.LoadWarning is not null && await File.ReadAllTextAsync(path) == "broken", "preferences recovery");
            return true;
        }, CancellationToken.None));
    }
}
