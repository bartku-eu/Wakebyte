using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wakebyte;
using Wakebyte.Services;
public static class UiTestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont();
}
public static class UiChecks
{
    public static async Task RunAsync(Func<string, Func<Task>, Task> check, Action<bool, string> assert, string root, Computer fixture, KnownHosts knownHosts)
    {
        await using var session = HeadlessUnitTestSession.StartNew(typeof(UiTestApp));
        await check("UI editor saves identity, icon and Linux profile", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show();
            var c = new Computer { Name = "UI test", Host = "test.local", Mac = "AA:BB:CC:DD:EE:FE", System = "Debian", IconId = "server", Elevation = "sudo-password", UseCustomCommands = true, PowerOffCommand = "sudo poweroff", RebootCommand = "sudo reboot" };
            var editor = new ComputerEditor(c); var result = editor.ShowDialog<Computer?>(owner);
            editor.FindControl<ListBox>("IconInput")!.SelectedItem = DeviceIcon.Find("nas");
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var saved = await result; assert(saved?.Id == c.Id && saved.IconId == "nas" && saved.Elevation == "sudo-password" && saved.UseCustomCommands && saved.PowerOffCommand == "sudo poweroff" && saved.RebootCommand == "sudo reboot", "editor lost fields"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI editor rejects malformed input and supports WOL-only", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show(); var editor = new ComputerEditor(); var result = editor.ShowDialog<Computer?>(owner);
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert(editor.IsVisible && !string.IsNullOrEmpty(editor.FindControl<TextBlock>("ValidationText")!.Text), "invalid form accepted");
            editor.FindControl<ComboBox>("SystemInput")!.SelectedIndex = 2; editor.FindControl<TextBox>("NameInput")!.Text = "WOL only"; editor.FindControl<TextBox>("HostInput")!.Text = "192.168.1.42"; editor.FindControl<TextBox>("MacInput")!.Text = "AA:BB:CC:DD:EE:FE";
            editor.FindControl<CheckBox>("SshEnabledInput")!.IsChecked = false;
            editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            assert((await result)?.SshEnabled == false, "WOL-only not saved"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI closing editor cancels its SSH test", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show(); var cancelled = false;
            var c = new Computer { Name = "Cancel", Host = "test.local", Mac = "AA:BB:CC:DD:EE:FE" };
            var editor = new ComputerEditor(c, async (_, _, ct) => { try { await Task.Delay(10000, ct); } catch (OperationCanceledException) { cancelled = true; } }); editor.Show(owner);
            editor.FindControl<Button>("TestButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(20); assert(!editor.FindControl<Button>("SaveButton")!.IsEnabled, "save not blocked during test"); editor.Close(); await Task.Delay(40); assert(cancelled, "test survived closing editor"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI scrollbar is hidden at rest and shown only during movement", () => session.Dispatch(async () =>
        {
            var scroll = new ScrollViewer { Content = new Border { Height = 2000 }, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }; scroll.Classes.Add("quiet"); QuietScrolling.Attach(scroll);
            var owner = new Window { Width = 400, Height = 300, Content = scroll }; owner.Show(); await Task.Delay(40);
            assert(!scroll.Classes.Contains("scrolling"), "visible at rest"); scroll.Offset = new Vector(0, 100); await Task.Delay(40); assert(scroll.Classes.Contains("scrolling"), "not shown while scrolling"); await Task.Delay(1000); assert(!scroll.Classes.Contains("scrolling"), "did not hide"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI confirmation can be cancelled without accepting", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show(); using var ct = new CancellationTokenSource(); var prompt = Dialogs.Confirm(owner, "Test", "Test message", "Accept", ct.Token); ct.Cancel(); assert(!await prompt, "cancelled confirmation accepted"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI SSH cancellation closes login", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show(); var c = new Computer { Name = "Login", Host = "localhost", Mac = "AA:BB:CC:DD:EE:FE" }; var store = new DataStore(Path.Combine(root, "ui-login")); var hosts = new KnownHosts(store); await hosts.LoadAsync(); var flow = new SshWorkflow(new CredentialVault(), hosts, new SshService(hosts)); using var ct = new CancellationTokenSource(); var operation = flow.RunAsync(owner, c, RemoteAction.Test, false, ct.Token); await Task.Delay(40); assert(owner.OwnedWindows.Count > 0, "login absent"); ct.Cancel(); try { await operation; throw new Exception("login cancellation ignored"); } catch (OperationCanceledException) { }
            assert(owner.OwnedWindows.Count == 0, "login remained open"); owner.Close(); return true;
        }, CancellationToken.None));
        await check("UI main adds a computer and restores it after restart", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "ui-main"); var main = new MainWindow(directory); main.Show();
            for (int i = 0; i < 100 && !main.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            assert(main.FindControl<Button>("AddButton")!.IsEnabled, "main did not load"); main.FindControl<Button>("AddButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var editor = (ComputerEditor)main.OwnedWindows.Single(); editor.FindControl<ComboBox>("SystemInput")!.SelectedIndex = 2; editor.FindControl<TextBox>("NameInput")!.Text = "Persisted UI device"; editor.FindControl<TextBox>("HostInput")!.Text = "127.0.0.1"; editor.FindControl<TextBox>("MacInput")!.Text = "AA:BB:CC:DD:EE:FE"; editor.FindControl<CheckBox>("SshEnabledInput")!.IsChecked = false; editor.FindControl<ListBox>("IconInput")!.SelectedItem = DeviceIcon.Find("server"); editor.FindControl<Button>("SaveButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 100 && main.FindControl<ItemsControl>("DeviceList")!.Items.Count == 0; i++) await Task.Delay(20);
            assert(main.FindControl<ItemsControl>("DeviceList")!.Items.Count == 1, "device not added"); main.Close();
            var restarted = new MainWindow(directory); restarted.Show(); for (int i = 0; i < 100 && !restarted.FindControl<Button>("AddButton")!.IsEnabled; i++) await Task.Delay(20);
            var c = (Computer)restarted.FindControl<ItemsControl>("DeviceList")!.Items.Single()!; assert(c.Name == "Persisted UI device" && c.IconId == "server" && !c.SshEnabled, "restart lost config"); restarted.Close(); return true;
        }, CancellationToken.None));
        await check("UI corrupt configuration blocks modifications", () => session.Dispatch(async () =>
        {
            var directory = Path.Combine(root, "ui-corrupt"); Directory.CreateDirectory(directory); var path = Path.Combine(directory, "computers.json"); await File.WriteAllTextAsync(path, "broken"); var main = new MainWindow(directory); main.Show();
            for (int i = 0; i < 100 && main.OwnedWindows.Count == 0; i++) await Task.Delay(20);
            assert(!main.FindControl<Button>("AddButton")!.IsEnabled, "write allowed after corruption"); assert(await File.ReadAllTextAsync(path) == "broken", "corrupted data overwritten"); foreach (var child in main.OwnedWindows.ToArray()) child.Close(); main.Close(); return true;
        }, CancellationToken.None));
        if (OperatingSystem.IsWindows()) await check("UI unknown host requires explicit trust before SSH test", () => session.Dispatch(async () =>
        {
            var owner = new Window(); owner.Show(); var c = new Computer { Name = "UI trust", Host = fixture.Host, SshPort = fixture.SshPort, Mac = fixture.Mac, System = "Debian", RememberSecret = true }; var vault = new CredentialVault();
            try
            {
                await vault.StoreAsync(c, "fixture-user", "fixture-password", CancellationToken.None); var store = new DataStore(Path.Combine(root, "ui-trust")); var hosts = new KnownHosts(store); await hosts.LoadAsync(); var flow = new SshWorkflow(vault, hosts, new SshService(hosts));
                var operation = flow.RunAsync(owner, c, RemoteAction.Test, true, CancellationToken.None);
                for (int i = 0; i < 100 && owner.OwnedWindows.Count == 0; i++) await Task.Delay(30);
                assert(owner.OwnedWindows.Count == 1, "trust prompt absent"); owner.OwnedWindows.Single().Close(false); assert(await operation is null, "rejected host executed command"); assert(hosts.Get(KnownHosts.Endpoint(c)) is null, "rejected host persisted");
                operation = flow.RunAsync(owner, c, RemoteAction.Test, true, CancellationToken.None);
                for (int i = 0; i < 100 && owner.OwnedWindows.Count == 0; i++) await Task.Delay(30);
                assert(owner.OwnedWindows.Count == 1, "second trust prompt absent"); owner.OwnedWindows.Single().Close(true); var accepted = await operation; assert(accepted?.Result.Confirmed == true && hosts.Get(KnownHosts.Endpoint(c)) is not null, "approved host did not connect");
            }
            finally { await vault.DeleteAsync(c.Id, CancellationToken.None); owner.Close(); }
            return true;
        }, CancellationToken.None));
    }
}
