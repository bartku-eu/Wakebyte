using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wakebyte;
using Wakebyte.Localization;
using Wakebyte.Services;

/// <summary>
/// Renders documentation screenshots with the headless Avalonia platform and Skia.
/// Run with: dotnet Wakebyte.Checks.dll --screenshots docs/Screenshots --preview-screenshots
/// The --preview* argument only enables MainWindow's demo data; no user configuration is read or written.
/// </summary>
public static class Screenshots
{
    public static async Task RunAsync(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var settingsDirectory = Path.Combine(Path.GetTempPath(), "Wakebyte-Screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(settingsDirectory);

        await using var session = HeadlessUnitTestSession.StartNew(typeof(UiTestApp));
        await session.Dispatch(async () =>
        {
            Localizer.Current.Select("PL");
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;

            var main = new MainWindow { Width = 1280, Height = 780 };
            main.Show();
            await SettleAsync();
            Save(main, Path.Combine(outputDirectory, "main-dark-pl.png"));

            Application.Current.RequestedThemeVariant = ThemeVariant.Light;
            await SettleAsync();
            Save(main, Path.Combine(outputDirectory, "main-light-pl.png"));
            main.Close();

            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
            Localizer.Current.Select("EN_US");
            var english = new MainWindow { Width = 1280, Height = 780 };
            english.Show();
            await SettleAsync();
            Save(english, Path.Combine(outputDirectory, "main-dark-en.png"));
            english.Close();
            Localizer.Current.Select("PL");

            var minimum = new MainWindow { Width = 420, Height = 360 };
            minimum.Show();
            await SettleAsync();
            Save(minimum, Path.Combine(outputDirectory, "main-minimum-pl.png"));
            minimum.Close();

            var compact = new MainWindow { Width = 640, Height = 620 };
            compact.Show();
            await SettleAsync();
            Save(compact, Path.Combine(outputDirectory, "main-compact-pl.png"));
            compact.Close();

            if (Environment.GetCommandLineArgs().Contains("--preview-grid"))
            {
                var grid = new MainWindow { Width = 2200, Height = 1000 };
                grid.Show();
                await SettleAsync();
                Save(grid, Path.Combine(outputDirectory, "main-grid-dark-pl.png"));
                grid.Close();
            }

            var server = SampleComputer();
            var relay = new Computer
            {
                Name = "Raspberry Pi relay",
                Host = "192.168.1.10",
                FallbackHost = "100.64.0.10",
                Mac = "AA:BB:CC:DD:EE:10",
                System = "Inny Linux",
                IconId = "mini",
                SshEnabled = true,
                User = "pi",
                Auth = "Klucz SSH",
                KeyPath = "/home/pi/.ssh/id_ed25519"
            };
            server.FallbackHost = "100.64.0.5";
            server.RelayHostId = relay.Id;
            var editor = new ComputerEditor(server, null, new[] { server, relay })
            {
                Width = 600,
                Height = 700
            };
            editor.Show();
            await SettleAsync();
            Save(editor, Path.Combine(outputDirectory, "editor-dark-pl.png"));
            var editorScroll = editor.FindControl<ScrollViewer>("EditorScroll");
            if (editorScroll is not null) editorScroll.Offset = new Vector(0, 480);
            await SettleAsync();
            Save(editor, Path.Combine(outputDirectory, "editor-relay-dark-pl.png"));
            if (editorScroll is not null) editorScroll.Offset = new Vector(0, editorScroll.Extent.Height);
            await SettleAsync();
            Save(editor, Path.Combine(outputDirectory, "editor-ssh-dark-pl.png"));
            editor.Close();

            var subnet = LocalNetworks.Build("Ethernet", IPAddress.Parse("192.168.1.10"), IPAddress.Parse("255.255.255.0"), true)!;
            var scanner = new NetworkScanner(
                (address, ct) => Task.FromResult(address.ToString() is "192.168.1.1" or "192.168.1.50" or "192.168.1.250"),
                ct => Task.FromResult("192.168.1.1     aa-bb-cc-dd-ee-01     dynamic\n192.168.1.50     aa-bb-cc-dd-ee-02     dynamic\n192.168.1.250    18-60-24-24-2d-87     dynamic\n192.168.1.77     ff-ff-ff-ff-ff-ff     static"),
                (address, ct) => Task.FromResult(address.ToString() switch
                {
                    "192.168.1.1" => "router.local",
                    "192.168.1.50" => "workstation.local",
                    _ => "home-server.local"
                }));
            var scan = new ScanWindow(new[] { server, relay }, scanner, new[] { subnet })
            {
                Width = 760,
                Height = 600
            };
            scan.Show();
            await SettleAsync();
            Save(scan, Path.Combine(outputDirectory, "scan-dark-pl.png"));
            scan.FindControl<Button>("ScanButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await SettleAsync();
            Save(scan, Path.Combine(outputDirectory, "scan-results-dark-pl.png"));
            scan.Close();

            var settingsService = new SettingsService(settingsDirectory);
            await settingsService.SaveAsync("Dark", "PL");
            var settingsMain = new MainWindow { Width = 1160, Height = 740 };
            settingsMain.Show();
            await SettleAsync();
            settingsMain.SetPreviewSettings(settingsService);
            settingsMain.ShowPageForPreview("settings");
            await SettleAsync();
            Save(settingsMain, Path.Combine(outputDirectory, "settings-dark-pl.png"));
            Application.Current.RequestedThemeVariant = ThemeVariant.Light;
            await SettleAsync();
            Save(settingsMain, Path.Combine(outputDirectory, "settings-light-pl.png"));
            var settingsScroll = settingsMain.FindControl<ScrollViewer>("SettingsPageScroll");
            if (settingsScroll is not null)
            {
                Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
                await SettleAsync();
                settingsScroll.Offset = new Vector(0, settingsScroll.Extent.Height);
                await SettleAsync();
                Save(settingsMain, Path.Combine(outputDirectory, "about-dark-pl.png"));
                Application.Current.RequestedThemeVariant = ThemeVariant.Light;
                await SettleAsync();
                Save(settingsMain, Path.Combine(outputDirectory, "about-light-pl.png"));
            }
            settingsMain.Close();
            Application.Current.RequestedThemeVariant = ThemeVariant.Dark;

            var toastMain = new MainWindow { Width = 1160, Height = 740 };
            toastMain.Show();
            await SettleAsync();
            toastMain.ShowToast(L.F("wyslano_polecenie_wol_przez_posrednika", "Raspberry Pi relay", "wakeonlan -i 192.168.1.255 -p 9 18:60:24:24:2D:87"), false, 0);
            toastMain.ShowToast(L.T("operacja_nie_powiodla_sie") + ": " + L.T("serwer_posredni_nie_znalazl_polecenia_wakeonlan"), true, 0);
            await SettleAsync();
            Save(toastMain, Path.Combine(outputDirectory, "toast-dark-pl.png"));
            toastMain.Close();

            var activityStore = new DataStore(Path.Combine(settingsDirectory, "activity"));
            var activityLog = new ActivityLog(activityStore);
            await activityLog.LoadAsync();
            await activityLog.AppendAsync("Home server · Debian", L.T("wake_on_lan"), L.T("wyslano_pakiet_wybudzajacy_oczekiwanie_na_dostepnosc"));
            await activityLog.AppendAsync("Workstation", L.T("test_ssh"), "whoami: admin");
            await activityLog.AppendAsync("Home server · Debian", L.T("restart"), L.T("zakonczono_obserwacje_nie_udalo_sie_jednoznacznie_potwierdzic_oc"));
            var activityMain = new MainWindow { Width = 1160, Height = 740 };
            activityMain.Show();
            await SettleAsync();
            activityMain.SetPreviewLog(activityLog);
            activityMain.ShowPageForPreview("activity");
            await SettleAsync();
            Save(activityMain, Path.Combine(outputDirectory, "activity-dark-pl.png"));
            activityMain.Close();

            return true;
        }, CancellationToken.None);

        try { Directory.Delete(settingsDirectory, true); } catch (IOException) { }
        Console.WriteLine($"Screenshots written to {Path.GetFullPath(outputDirectory)}");
    }

    private static Computer SampleComputer() => new()
    {
        Name = "Home server",
        Host = "192.168.1.250",
        Mac = "18:60:24:24:2D:87",
        System = "Debian",
        IconId = "server",
        User = "admin",
        Auth = "Klucz SSH",
        Elevation = "sudo-n",
        SshEnabled = true
    };

    private static async Task SettleAsync()
    {
        // Let layout, styles and the preview timers finish before capturing.
        for (var i = 0; i < 8; i++)
        {
            await Task.Delay(60);
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static void Save(Window window, string path)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        if (frame is not null)
        {
            frame.Save(path, new PngBitmapEncoderOptions());
            return;
        }

        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(window.Bounds.Width)), Math.Max(1, (int)Math.Ceiling(window.Bounds.Height)));
        using var bitmap = new RenderTargetBitmap(size);
        bitmap.Render(window);
        bitmap.Save(path, new PngBitmapEncoderOptions());
    }
}
