using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wakebyte;
using Wakebyte.Localization;
using Wakebyte.Services;

/// <summary>
/// Renders documentation screenshots with the headless Avalonia platform and Skia.
/// Run with: dotnet Wakebyte.Checks.dll --screenshots Documentation/Screenshots --preview-screenshots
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

            var editor = new ComputerEditor(SampleComputer())
            {
                Width = 600,
                Height = 700
            };
            editor.Show();
            await SettleAsync();
            Save(editor, Path.Combine(outputDirectory, "editor-dark-pl.png"));
            var editorScroll = editor.FindControl<ScrollViewer>("EditorScroll");
            if (editorScroll is not null) editorScroll.Offset = new Vector(0, 560);
            await SettleAsync();
            Save(editor, Path.Combine(outputDirectory, "editor-ssh-dark-pl.png"));
            editor.Close();

            var settingsService = new SettingsService(settingsDirectory);
            await settingsService.SaveAsync("Dark", "PL");
            var settings = new SettingsWindow(settingsService)
            {
                Width = 520,
                Height = 570
            };
            settings.Show();
            await SettleAsync();
            Save(settings, Path.Combine(outputDirectory, "settings-dark-pl.png"));
            settings.Close();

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
