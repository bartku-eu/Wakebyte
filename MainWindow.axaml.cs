using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Wakebyte.Services;
namespace Wakebyte;

public partial class MainWindow : Window
{
    private readonly List<Computer> computers = [];
    private readonly CancellationTokenSource lifetime = new();
    private readonly NetworkProbe probe = new();
    private readonly CredentialVault vault = new();
    private DataStore store = null!;
    private ActivityLog log = null!;
    private KnownHosts hosts = null!;
    private SshWorkflow workflow = null!;
    private CancellationTokenSource? activeOperation;
    private string filter = "all";
    private bool ready;
    private SettingsService settings = null!;
    private readonly bool previewMode = Environment.GetCommandLineArgs().Any(x => x.StartsWith("--preview", StringComparison.Ordinal));
    private readonly string? dataDirectory;
    public MainWindow() : this(null) { }
    internal MainWindow(string? directory)
    {
        dataDirectory = directory;
        InitializeComponent(); BorderlessFrame.Attach(this); QuietScrolling.Attach(MainScroll);
        Refresh();
        Closing += (_, _) => { lifetime.Cancel(); activeOperation?.Cancel(); };
        VersionText.Text = BuildInfo.Display;
        SizeChanged += (_, _) => ApplyResponsiveLayout();
        Localizer.Current.LanguageChanged += LanguageChanged;
        Closed += (_, _) => Localizer.Current.LanguageChanged -= LanguageChanged;
        ApplyResponsiveLayout();
        if (!previewMode) Opened += async (_, _) => await LoadAsync();
        else SetupPreview();
    }
    private async Task LoadAsync()
    {
        try
        {
            settings = new SettingsService(dataDirectory); await settings.LoadAsync();
            store = new DataStore(dataDirectory);
            var loaded = await store.ReadAsync("computers.json", () => new List<Computer>(), DeviceValidation.ValidateList);
            computers.AddRange(loaded);
            hosts = new KnownHosts(store); await hosts.LoadAsync();
            log = new ActivityLog(store);
            string? logWarning = null;
            try { await log.LoadAsync(); } catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { logWarning = L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt"); }
            workflow = new SshWorkflow(vault, hosts, new SshService(hosts));
            ready = true; AddButton.IsEnabled = true; Refresh();
            BannerText.Text = logWarning ?? (settings.LoadWarning is {} warning ? L.T(warning) : L.T("sterowanie_w_sieci_lan_wake_on_lan_oraz_bezpieczne_polaczenia_ss"));
            UpdateActivity();
            if (store.RecoveryMessages.Count > 0) { BannerText.Text = string.Join(" ", store.RecoveryMessages); foreach (var recovery in store.RecoveryMessages) await RecordAsync(null, L.T("odzyskiwanie_danych"), recovery); }
            _ = MonitorAsync(lifetime.Token);
        }
        catch (Exception e)
        {
            ready = false; AddButton.IsEnabled = false;
            if (lifetime.IsCancellationRequested) return;
            BannerText.Text = L.T("nie_udalo_sie_wczytac_danych_zapisywanie_i_operacje_sa_zablokowa");
            await Dialogs.Info(this, L.T("nie_mozna_wczytac_danych"), e is InvalidDataException ? e.Message : L.T("sprawdz_dostep_do_katalogu_danych_uzytkownika_wakebyte_zadne_ist"));
        }
    }
    private void LanguageChanged(object? sender, EventArgs e)
    {
        Refresh();
        if (log is not null) UpdateActivity();
        if (ready) BannerText.Text = L.T("sterowanie_w_sieci_lan_wake_on_lan_oraz_bezpieczne_polaczenia_ss");
    }
    private void ApplyResponsiveLayout()
    {
        var compact = Bounds.Width < 900;
        Classes.Set("compact", compact);
        Shell.ColumnDefinitions[0].Width = new GridLength(compact ? 64 : 216);
        var stacked = Bounds.Width < 680;
        MainHeader.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "*,Auto");
        Grid.SetColumn(AddButton, stacked ? 0 : 1); Grid.SetRow(AddButton, stacked ? 1 : 0);
        AddButton.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        AddButton.Margin = stacked ? new Avalonia.Thickness(0, 12, 0, 0) : new Avalonia.Thickness(12, 0, 0, 0);
    }
    private async void SettingsClick(object? sender, RoutedEventArgs e)
    {
        if (settings is null || activeOperation is not null) return;
        await new SettingsWindow(settings).ShowDialog(this);
    }
    private void Refresh()
    {
        if (DeviceList is null) return;
        var query = SearchBox.Text?.Trim() ?? "";
        var matches = computers.Where(c => (filter == "all" || c.Online == (filter == "online")) && $"{c.Name} {c.Host} {c.Mac}".Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        DeviceList.ItemsSource = matches; EmptyState.IsVisible = matches.Count == 0;
        TotalCount.Text = computers.Count.ToString(); OnlineCount.Text = computers.Count(c => c.Online).ToString(); OfflineCount.Text = computers.Count(c => !c.Online).ToString();
        ResultLabel.Text = L.F("urzadzenia", matches.Count);
        AllFilter.Classes.Set("selected", filter == "all"); OnlineFilter.Classes.Set("selected", filter == "online"); OfflineFilter.Classes.Set("selected", filter == "offline");
    }
    private void SearchChanged(object? sender, TextChangedEventArgs e) => Refresh();
    private void AllClick(object? sender, RoutedEventArgs e) { filter = "all"; Refresh(); }
    private void OnlineClick(object? sender, RoutedEventArgs e) { filter = "online"; Refresh(); }
    private void OfflineClick(object? sender, RoutedEventArgs e) { filter = "offline"; Refresh(); }
    private async Task RecordAsync(Computer? c, string action, string result)
    {
        if (log is null) return;
        try { await log.AppendAsync(c?.Name ?? "Wakebyte", action, result); UpdateActivity(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { BannerText.Text = L.T("nie_mozna_zapisac_dziennika_dzialan_sprawdz_dostep_do_katalogu_d"); }
    }
    private void UpdateActivity() => ActivityText.Text = log.Entries.Count == 0 ? L.T("gotowe_do_pracy_dodaj_komputer_aby_rozpoczac") : string.Join("\n", log.Entries.Take(3).Select(x => $"{x.Time.ToLocalTime():HH:mm}  {x.Device} · {x.DisplayAction} · {x.DisplayResult}"));
    private async Task SaveAsync(IEnumerable<Computer> devices)
    {
        var snapshot = devices.ToList(); DeviceValidation.ValidateList(snapshot);
        await store.WriteAsync("computers.json", snapshot);
    }
    private async void AddClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        var result = await new ComputerEditor(null, TestFromEditorAsync).ShowDialog<Computer?>(this);
        if (result is null) return;
        try { await SaveAsync(computers.Append(result)); computers.Add(result); Refresh(); await RecordAsync(result, L.T("dodawanie"), L.T("zapisano_komputer")); }
        catch (Exception) { await Dialogs.Info(this, L.T("blad_zapisu"), L.T("nie_udalo_sie_zapisac_komputera_sprawdz_uprawnienia_i_wolne_miej")); }
    }
    private async Task TestFromEditorAsync(Computer computer, Window owner, CancellationToken editorCancellation) => await RunOperationAsync(computer, L.T("test_ssh"), async ct => { await RunSshAsync(computer, RemoteAction.Test, owner, false, ct); }, owner, editorCancellation);
    private async void WakeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Computer c }) return;
        await RunOperationAsync(c, L.T("wybudzanie"), async ct =>
        {
            await WakeOnLan.SendAsync(c, ct); await RecordAsync(c, L.T("wake_on_lan"), L.T("wyslano_pakiet_wybudzajacy_oczekiwanie_na_dostepnosc"));
            await ObserveAsync(c, RemoteAction.Test, ct, waking: true);
        }, this);
    }
    private async void ShutdownClick(object? sender, RoutedEventArgs e) => await RemoteClickAsync(sender, RemoteAction.PowerOff);
    private async void RestartClick(object? sender, RoutedEventArgs e) => await RemoteClickAsync(sender, RemoteAction.Reboot);
    private async Task RemoteClickAsync(object? sender, RemoteAction action)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c }) return;
        var name = action == RemoteAction.Reboot ? L.T("uruchom_ponownie") : L.T("wylacz");
        if (!await Dialogs.Confirm(this, name, L.F("operacja_zostanie_wykonana_na_zdalnym_komputerze_zapisz_na_nim_s", c.Name, c.EffectiveSshHost, RemoteCommands.Build(c, action)), name)) return;
        await RunOperationAsync(c, name, async ct => { await RunSshAsync(c, action, this, true, ct); }, this);
    }
    private async Task RunSshAsync(Computer c, RemoteAction action, Window owner, bool persist, CancellationToken ct)
    {
        var outcome = await workflow.RunAsync(owner, c, action, persist, ct);
        if (outcome is null) { await RecordAsync(c, L.T("ssh"), L.T("anulowano_przed_wyslaniem_polecenia")); return; }
        var (result, credentials) = outcome.Value;
        if (persist && result.Confirmed)
        {
            c.RememberUser = credentials.RememberUser; c.User = credentials.RememberUser ? credentials.User : "";
            c.RememberSecret = false;
            try
            {
                if (credentials.RememberSecret) { await vault.StoreAsync(c, credentials.User, credentials.Secret, ct); c.RememberSecret = true; }
                else await vault.DeleteAsync(c.Id, ct);
                await SaveAsync(computers);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                c.RememberSecret = false;
                await RecordAsync(c, L.T("poswiadczenia"), L.T("operacja_ssh_wykonana_ale_zapamietanie_danych_nie_powiodlo_sie"));
                await Dialogs.Info(owner, L.T("nie_zapamietano_danych"), L.T("operacja_ssh_zostala_wykonana_nie_udalo_sie_jednak_zapisac_wybra"));
            }
        }
        await RecordAsync(c, action switch { RemoteAction.Test => L.T("test_ssh"), RemoteAction.PowerOff => L.T("wylaczanie"), _ => L.T("restart") }, result.Message);
        if (action == RemoteAction.Test)
        {
            c.SshAvailable = true;
            if (c.EffectiveSshHost.Equals(c.Host, StringComparison.OrdinalIgnoreCase)) c.Availability = Reachability.Available;
            await Dialogs.Info(owner, L.T("polaczenie_ssh"), result.Message + L.T("to_potwierdza_logowanie_i_wykonanie_whoami_uprawnienia_do_wylacz"));
        }
        else await ObserveAsync(c, action, ct);
    }
    private async Task RunOperationAsync(Computer c, string name, Func<CancellationToken, Task> operation, Window owner, CancellationToken outerCancellation = default)
    {
        if (!ready || activeOperation is not null) return;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, outerCancellation); activeOperation = cancellation;
        c.IsBusy = true; c.Operation = name + "…"; OperationText.Text = $"{c.Name} · {name}…"; OperationPanel.IsVisible = true; AddButton.IsEnabled = false; SettingsButton.IsEnabled = false;
        await RecordAsync(c, name, L.T("rozpoczeto"));
        try { await operation(cancellation.Token); }
        catch (OperationCanceledException) { await RecordAsync(c, name, L.T("anulowano_oczekiwanie_wyslanego_polecenia_nie_mozna_cofnac")); }
        catch (Exception error)
        {
            var message = ErrorMessages.For(error); await RecordAsync(c, name, message);
            if (!lifetime.IsCancellationRequested && owner.IsVisible) await Dialogs.Info(owner, L.T("operacja_nie_powiodla_sie"), message);
        }
        finally { c.IsBusy = false; c.Operation = ""; activeOperation = null; OperationPanel.IsVisible = false; AddButton.IsEnabled = ready; SettingsButton.IsEnabled = true; Refresh(); }
    }
    private void CancelOperationClick(object? sender, RoutedEventArgs e) => activeOperation?.Cancel();
    private async Task ObserveAsync(Computer c, RemoteAction action, CancellationToken ct, bool waking = false)
    {
        var sawUnavailable = false;
        var end = DateTime.UtcNow.AddSeconds(waking ? 60 : action == RemoteAction.Reboot ? 90 : 35);
        while (DateTime.UtcNow < end)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
            var state = await probe.CheckAsync(c, ct); ApplyProbe(c, state);
            if (!state.HostResponded) sawUnavailable = true;
            if (waking && state.HostResponded) { await RecordAsync(c, L.T("wake_on_lan"), L.T("komputer_jest_dostepny_w_sieci")); return; }
            if (!waking && action == RemoteAction.PowerOff && !state.HostResponded)
            {
                await Task.Delay(TimeSpan.FromSeconds(3), ct); state = await probe.CheckAsync(c, ct); ApplyProbe(c, state);
                if (!state.HostResponded) { await RecordAsync(c, L.T("wylaczanie"), L.T("komputer_nie_odpowiada_na_proby_dostepnosci_nie_jest_to_sprzetow")); return; }
            }
            if (!waking && action == RemoteAction.Reboot && sawUnavailable && state.HostResponded) { await RecordAsync(c, L.T("restart"), L.T("zaobserwowano_przerwe_i_powrot_dostepnosci_urzadzenia")); return; }
        }
        await RecordAsync(c, waking ? L.T("wake_on_lan") : L.T("weryfikacja"), waking ? L.T("pakiet_wyslano_ale_nie_potwierdzono_dostepnosci_w_ciagu_60_s") : L.T("zakonczono_obserwacje_nie_udalo_sie_jednoznacznie_potwierdzic_oc"));
    }
    private void ApplyProbe(Computer c, ProbeResult state) { c.Availability = state.HostResponded ? Reachability.Available : Reachability.Unconfirmed; c.SshAvailable = state.SshResponded; }
    private async Task MonitorAsync(CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
            do
            {
                var snapshot = computers.ToArray();
                await Parallel.ForEachAsync(snapshot, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (c, token) =>
                {
                    if (c.IsBusy) return;
                    try { var result = await probe.CheckAsync(c, token); await Dispatcher.UIThread.InvokeAsync(() => { if (computers.Contains(c)) ApplyProbe(c, result); }); }
                    catch (Exception e) when (e is not OperationCanceledException) { /* A failed probe must not stop other devices. */ }
                });
                Refresh();
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { }
    }
    private Task DeleteCredentialsAsync(Computer c)
    {
        if (c.RememberSecret && !vault.Available) throw new InvalidOperationException(L.T("magazyn_poswiadczen_jest_niedostepny"));
        return vault.DeleteAsync(c.Id, lifetime.Token);
    }
    private void MenuClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c } button) return;
        var edit = new MenuItem { Header = L.T("edytuj_komputer") };
        edit.Click += async (_, _) =>
        {
            var result = await new ComputerEditor(c, TestFromEditorAsync).ShowDialog<Computer?>(this); if (result is null) return;
            try
            {
                if (CredentialVault.Context(c) != CredentialVault.Context(result) || c.User != result.User || !result.SshEnabled) { await DeleteCredentialsAsync(c); result.RememberSecret = false; }
                var next = computers.Select(x => x.Id == c.Id ? result : x).ToList(); await SaveAsync(next);
                result.Availability = c.Availability; result.SshAvailable = c.SshAvailable;
                computers[computers.IndexOf(c)] = result; Refresh(); await RecordAsync(result, L.T("edycja"), L.T("zapisano_zmiany"));
            }
            catch (Exception) { await Dialogs.Info(this, L.T("blad_zapisu"), L.T("nie_udalo_sie_zapisac_zmian_lub_usunac_poprzednich_poswiadczen_s")); }
        };
        var test = new MenuItem { Header = L.T("testuj_polaczenie_ssh"), IsEnabled = c.SshEnabled };
        test.Click += async (_, _) => await RunOperationAsync(c, L.T("test_ssh"), ct => RunSshAsync(c, RemoteAction.Test, this, true, ct), this);
        var forget = new MenuItem { Header = L.T("usun_zapamietane_dane_logowania") };
        forget.Click += async (_, _) =>
        {
            try { await DeleteCredentialsAsync(c); c.RememberSecret = false; c.RememberUser = false; c.User = ""; await SaveAsync(computers); await RecordAsync(c, L.T("poswiadczenia"), L.T("usunieto_zapamietane_dane_logowania")); }
            catch (Exception) { await Dialogs.Info(this, L.T("magazyn_poswiadczen"), L.T("nie_udalo_sie_usunac_wszystkich_zapisanych_danych_sprobuj_ponown")); }
        };
        var delete = new MenuItem { Header = L.T("usun_komputer") };
        delete.Click += async (_, _) =>
        {
            if (!await Dialogs.Confirm(this, L.T("usun_komputer"), L.F("usunac_z_listy_i_jego_zapamietane_dane_logowania", c.Name), L.T("usun"))) return;
            try { await DeleteCredentialsAsync(c); await SaveAsync(computers.Where(x => x.Id != c.Id)); computers.Remove(c); Refresh(); await RecordAsync(c, L.T("usuwanie"), L.T("usunieto_komputer")); }
            catch (Exception) { await Dialogs.Info(this, L.T("blad_usuwania"), L.T("nie_udalo_sie_usunac_komputera_lub_jego_poswiadczen_sprobuj_pono")); }
        };
        var menu = new ContextMenu { ItemsSource = new[] { test, edit, forget, delete } }; menu.Open(button);
    }
    private async void HistoryClick(object? sender, RoutedEventArgs e)
    {
        if (!ready) return;
        await Dialogs.Info(this, L.T("dziennik_dzialan"), log.Entries.Count == 0 ? L.T("brak_zapisanych_dzialan") : string.Join("\n\n", log.Entries.Select(x => $"{x.Time.ToLocalTime():yyyy-MM-dd HH:mm:ss} · {x.Device}\n{x.DisplayAction} · {x.DisplayResult}")));
    }
    private void SidebarDragPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e) { if (e.GetPosition(this).Y < 68 && (e.Pointer.Type != Avalonia.Input.PointerType.Mouse || e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) && e.ClickCount <= 1) BorderlessFrame.BeginMove(this, e); }
    private void SidebarDoubleTapped(object? sender, Avalonia.Input.TappedEventArgs e) { if (e.GetPosition(this).Y < 60) BorderlessFrame.ToggleMaximize(this); }
    private void SetupPreview()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("--preview-en")) Localizer.Current.Select("EN_US");
        if (args.Contains("--preview-light")) Avalonia.Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        if (args.Contains("--preview-dark")) Avalonia.Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        if (args.Contains("--preview-small")) { Width = 640; Height = 480; }
        if (args.Contains("--preview-minimum")) { Width = 420; Height = 360; }
        if (args.Contains("--preview-wide")) { Width = 1800; Height = 900; }
        computers.Add(new Computer { Name = "Home server · Debian", Host = "192.168.1.250", Mac = "18:60:24:24:2D:87", System = "Debian", IconId = "server", Availability = Reachability.Available, SshAvailable = true });
        computers.Add(new Computer { Name = "Workstation", Host = "192.168.1.42", Mac = "AA:BB:CC:DD:EE:FE", System = "Windows", Availability = Reachability.Unconfirmed, SshAvailable = false });
        if (args.Contains("--preview-grid"))
        {
            var demo = new (string Name, string System, string Icon)[]
            {
                ("Media server", "Debian", "nas"), ("Office PC", "Windows", "desktop"), ("Living room", "Fedora", "laptop"), ("Backup NAS", "Debian", "nas"),
                ("Raspberry Pi", "Inny Linux", "mini"), ("Home router", "Inny Linux", "network"), ("Laptop Anna", "Windows", "laptop"), ("Test bench", "Debian", "server")
            };
            for (var i = 0; i < demo.Length; i++)
                computers.Add(new Computer { Name = demo[i].Name, Host = $"192.168.1.{43 + i}", Mac = $"AA:BB:CC:DD:EE:{i + 1:X2}", System = demo[i].System, IconId = demo[i].Icon, Availability = i % 3 == 0 ? Reachability.Unconfirmed : Reachability.Available, SshAvailable = i % 3 != 1 });
        }
        Refresh(); AddButton.IsEnabled = true; BannerText.Text = L.T("sterowanie_w_sieci_lan_wake_on_lan_oraz_bezpieczne_polaczenia_ss");
        if (args.Contains("--preview-settings"))
            Opened += (_, _) => DispatcherTimer.RunOnce(() => { var dialog = new SettingsWindow(new SettingsService(Path.Combine(Path.GetTempPath(), "Wakebyte-Preview-Settings"))); dialog.Show(this); DispatcherTimer.RunOnce(() => { Capture(dialog, "preview-settings.png"); dialog.Close(); Close(); }, TimeSpan.FromMilliseconds(700)); }, TimeSpan.FromMilliseconds(500));
        if (args.Contains("--preview-restore")) Opened += async (_, _) =>
        {
            await Task.Delay(200);
            var size = Bounds.Size; var position = Position;
            for (var i = 0; i < 3; i++)
            {
                BorderlessFrame.ToggleMaximize(this); await Task.Delay(200);
                BorderlessFrame.ToggleMaximize(this); await Task.Delay(200);
                if (Math.Abs(Bounds.Width - size.Width) > 1 || Math.Abs(Bounds.Height - size.Height) > 1 || Math.Abs(Position.X - position.X) > 1 || Math.Abs(Position.Y - position.Y) > 1) Environment.ExitCode = 1;
            }
            Capture(this, "preview-restore.png"); Close();
        };
        if (Environment.GetCommandLineArgs().Contains("--preview-editor"))
            Opened += (_, _) => DispatcherTimer.RunOnce(() => { var editor = new ComputerEditor(); if (args.Contains("--preview-small")) { editor.Width = 380; editor.Height = 400; } editor.Show(this); DispatcherTimer.RunOnce(() => Preview(editor, editor.FindControl<ScrollViewer>("EditorScroll")!, "preview-editor.png", () => { editor.Close(); Close(); }), TimeSpan.FromSeconds(1)); }, TimeSpan.FromMilliseconds(500));
        if (Environment.GetCommandLineArgs().Contains("--preview")) Opened += (_, _) => DispatcherTimer.RunOnce(() => Preview(this, MainScroll, "preview.png", Close), TimeSpan.FromSeconds(2));
    }
    private static void Preview(Window window, ScrollViewer scroll, string path, Action close)
    {
        if (window is MainWindow main && Environment.GetCommandLineArgs().Contains("--preview-grid"))
        {
            scroll.Offset = new Avalonia.Vector(0, main.DeviceList.Bounds.Y);
            DispatcherTimer.RunOnce(() => { Capture(window, path); close(); }, TimeSpan.FromMilliseconds(250)); return;
        }
        if (Environment.GetCommandLineArgs().Contains("--preview-scrolling")) { scroll.Offset = new Avalonia.Vector(0, 180); DispatcherTimer.RunOnce(() => { Capture(window, path.Replace(".png", "-scrolling.png")); close(); }, TimeSpan.FromMilliseconds(120)); }
        else { Capture(window, path); close(); }
    }
    private static void Capture(Window window, string path)
    {
        var output = Environment.GetCommandLineArgs().FirstOrDefault(x => x.StartsWith("--preview-output=", StringComparison.Ordinal));
        if (output is not null) path = output["--preview-output=".Length..];
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height)); bitmap.Render(window); bitmap.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
}
