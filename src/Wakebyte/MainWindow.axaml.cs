using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Wakebyte.Services;
namespace Wakebyte;

public sealed record ActivityItem(string Time, string Device, string Action, string Result);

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
    private string currentPage = "computers";
    private bool ready;
    private bool loadFailed;
    private bool logUnreadable;
    private bool logSaveFailed;
    private SettingsService settings = null!;
    private readonly bool previewMode = Environment.GetCommandLineArgs().Any(x => x.StartsWith("--preview", StringComparison.Ordinal));
    private readonly string? dataDirectory;
    private readonly ToastHost toasts;
    public MainWindow() : this(null) { }
    internal MainWindow(string? directory)
    {
        dataDirectory = directory;
        InitializeComponent(); BorderlessFrame.Attach(this); QuietScrolling.Attach(MainScroll); QuietScrolling.Attach(ActivityScroll); QuietScrolling.Attach(SettingsPageScroll);
        toasts = new ToastHost(ToastStack);
        SwitchPage("computers");
        Refresh();
        Closing += (_, _) => { lifetime.Cancel(); activeOperation?.Cancel(); };
        VersionText.Text = BuildInfo.Display;
        SizeChanged += (_, _) => ApplyResponsiveLayout();
        Localizer.Current.LanguageChanged += LanguageChanged;
        Closed += (_, _) => { Localizer.Current.LanguageChanged -= LanguageChanged; toasts.Clear(); };
        ApplyResponsiveLayout();
        if (!previewMode) Opened += async (_, _) => await LoadAsync();
        else SetupPreview();
    }
    private async Task LoadAsync()
    {
        try
        {
            loadFailed = false; logUnreadable = false; logSaveFailed = false;
            settings = new SettingsService(dataDirectory); await settings.LoadAsync();
            store = new DataStore(dataDirectory);
            var loaded = await store.ReadAsync("computers.json", () => new List<Computer>(), DeviceValidation.ValidateList);
            computers.AddRange(loaded);
            foreach (var device in computers) device.IsChecking = true;
            hosts = new KnownHosts(store); await hosts.LoadAsync();
            log = new ActivityLog(store);
            try { await log.LoadAsync(); } catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException) { logUnreadable = true; }
            workflow = new SshWorkflow(vault, hosts, new SshService(hosts));
            ready = true; SetHeaderActionsEnabled(true); Refresh(); RefreshSettingsPage(); RefreshActivityPage();
            RefreshStatusBanner();
            UpdateActivity();
            if (store.RecoveryMessages.Count > 0) { foreach (var recovery in store.RecoveryMessages) await RecordAsync(null, L.T("odzyskiwanie_danych"), recovery); RefreshStatusBanner(); }
            _ = MonitorAsync(lifetime.Token);
        }
        catch (Exception e)
        {
            ready = false; SetHeaderActionsEnabled(false); loadFailed = true; RefreshStatusBanner();
            if (lifetime.IsCancellationRequested) return;
            ShowToast(L.T("nie_mozna_wczytac_danych") + ": " + (e is InvalidDataException ? e.Message : L.T("sprawdz_dostep_do_katalogu_danych_uzytkownika_wakebyte_zadne_ist")), true, 12);
        }
    }
    private void LanguageChanged(object? sender, EventArgs e)
    {
        Refresh();
        if (log is not null) UpdateActivity();
        UpdatePageHeaders();
        RefreshActivityPage();
        RefreshSettingsPage();
        RefreshStatusBanner();
    }
    private void RefreshStatusBanner()
    {
        if (BannerText is null || StatusBanner is null) return;
        if (loadFailed) { ShowStatusBanner(L.T("nie_udalo_sie_wczytac_danych_zapisywanie_i_operacje_sa_zablokowa")); return; }
        var messages = new List<string>();
        if (logUnreadable) messages.Add(L.T("dziennik_dzialan_jest_nieczytelny_lista_komputerow_zostala_wczyt"));
        if (settings?.LoadWarning is { } warning) messages.Add(L.T(warning));
        if (logSaveFailed) messages.Add(L.T("nie_mozna_zapisac_dziennika_dzialan_sprawdz_dostep_do_katalogu_d"));
        if (store is not null && store.RecoveryMessages.Count > 0) messages.AddRange(store.RecoveryMessages);
        if (messages.Count > 0) ShowStatusBanner(string.Join(" ", messages));
        else HideStatusBanner();
    }
    private void ShowStatusBanner(string message) { BannerText.Text = message; StatusBanner.IsVisible = true; }
    private void HideStatusBanner() { BannerText.Text = ""; StatusBanner.IsVisible = false; }
    private void ApplyResponsiveLayout()
    {
        var compact = Bounds.Width < 900;
        Classes.Set("compact", compact);
        Shell.ColumnDefinitions[0].Width = new GridLength(compact ? 64 : 216);
        var stacked = Bounds.Width < 680;
        MainHeader.ColumnDefinitions = new ColumnDefinitions(stacked ? "*" : "*,Auto");
        Grid.SetColumn(HeaderActions, stacked ? 0 : 1); Grid.SetRow(HeaderActions, stacked ? 1 : 0);
        HeaderActions.HorizontalAlignment = stacked ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right;
        HeaderActions.Margin = stacked ? new Avalonia.Thickness(0, 12, 0, 0) : new Avalonia.Thickness(12, 0, 0, 0);
    }
    private void ComputersPageClick(object? sender, RoutedEventArgs e)
    {
        if (activeOperation is not null) return;
        filter = "all"; Refresh(); SwitchPage("computers");
    }
    private void HistoryPageClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        SwitchPage("activity");
    }
    private void SettingsPageClick(object? sender, RoutedEventArgs e)
    {
        if (settings is null || activeOperation is not null) return;
        Localizer.Current.Reload();
        InlineSettingsError.Text = "";
        SwitchPage("settings");
    }
    private void SwitchPage(string page)
    {
        currentPage = page;
        MainScroll.IsVisible = page == "computers";
        ActivityScroll.IsVisible = page == "activity";
        SettingsPageScroll.IsVisible = page == "settings";
        HeaderActions.IsVisible = page == "computers";
        ComputersButton.Classes.Set("selected", page == "computers");
        HistoryButton.Classes.Set("selected", page == "activity");
        SettingsButton.Classes.Set("selected", page == "settings");
        UpdatePageHeaders();
        if (page == "activity") RefreshActivityPage();
        if (page == "settings") RefreshSettingsPage();
    }
    private void UpdatePageHeaders()
    {
        if (PageTitleText is null) return;
        PageTitleText.Text = currentPage switch
        {
            "activity" => L.T("dziennik_dzialan"),
            "settings" => L.T("ustawienia"),
            _ => L.T("twoje_komputery")
        };
        PageSubtitleText.Text = currentPage == "computers" ? L.T("obudz_zarzadzaj_wracaj_do_swoich_zadan") : "";
        PageSubtitleText.IsVisible = currentPage == "computers";
    }
    private void RefreshActivityPage()
    {
        if (ActivityList is null || ActivityEmptyText is null) return;
        var entries = log?.Entries ?? [];
        var rows = entries.Select(x => new ActivityItem(x.Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), x.Device, x.DisplayAction, x.DisplayResult)).ToList();
        ActivityList.ItemsSource = rows;
        ActivityList.IsVisible = rows.Count > 0;
        ActivityEmptyText.IsVisible = rows.Count == 0;
        ActivityEmptyText.Text = L.T("brak_zapisanych_dzialan");
    }
    private void RefreshSettingsPage()
    {
        if (SettingsThemeInput is null || SettingsLanguageInput is null) return;
        InlineVersionInfo.Text = BuildInfo.Display;
        InlineRuntimeInfo.Text = BuildInfo.Runtime;
        InlineLanguageNotice.Text = Localizer.Current.LoadErrors.Count == 0 ? "" : L.T("nie_udalo_sie_odczytac_czesci_plikow_jezykowych_sprawdz_ich_form");
        if (settings is null) return;
        var themes = new[] { new SettingChoice("System", L.T("system_automatycznie")), new SettingChoice("Dark", L.T("ciemny")), new SettingChoice("Light", L.T("jasny")) };
        SettingsThemeInput.ItemsSource = themes;
        SettingsThemeInput.SelectedItem = themes.FirstOrDefault(x => x.Code == settings.Settings.Theme) ?? themes[0];
        var languages = new[] { new SettingChoice("System", L.T("system_automatycznie")) }.Concat(Localizer.Current.Languages.Select(x => new SettingChoice(x.Code, x.Name))).ToArray();
        SettingsLanguageInput.ItemsSource = languages;
        SettingsLanguageInput.SelectedItem = languages.FirstOrDefault(x => x.Code == settings.Settings.Language) ?? languages[0];
        SettingsRelayCommandInput.Text = string.IsNullOrWhiteSpace(settings.Settings.RelayCommand) ? DeviceValidation.DefaultRelayCommand : settings.Settings.RelayCommand;
    }
    private async void SaveInlineSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (settings is null || SettingsThemeInput.SelectedItem is not SettingChoice theme || SettingsLanguageInput.SelectedItem is not SettingChoice language) return;
        var relayTemplate = string.IsNullOrWhiteSpace(SettingsRelayCommandInput.Text) ? DeviceValidation.DefaultRelayCommand : SettingsRelayCommandInput.Text.Trim();
        try { DeviceValidation.ValidateRelayCommand(relayTemplate); }
        catch (ArgumentException validationError) { InlineSettingsError.Text = validationError.Message; return; }
        SaveInlineSettingsButton.IsEnabled = false;
        try
        {
            await settings.SaveAsync(theme.Code, language.Code, relayTemplate);
            InlineSettingsError.Text = "";
        }
        catch (Exception) { InlineSettingsError.Text = L.T("nie_udalo_sie_zapisac_ustawien_sprawdz_dostep_do_katalogu_danych"); }
        finally { SaveInlineSettingsButton.IsEnabled = true; RefreshSettingsPage(); }
    }
    private void Refresh()
    {
        if (DeviceList is null) return;
        var query = SearchBox.Text?.Trim() ?? "";
        var matches = computers.Where(c => (filter == "all" || c.Online == (filter == "online")) && Matches(c, query)).ToList();
        DeviceList.ItemsSource = matches; EmptyState.IsVisible = matches.Count == 0;
        TotalCount.Text = computers.Count.ToString(); OnlineCount.Text = computers.Count(c => c.Online).ToString(); OfflineCount.Text = computers.Count(c => !c.Online).ToString();
        ResultLabel.Text = L.F("urzadzenia", matches.Count);
        AllFilter.Classes.Set("selected", filter == "all"); OnlineFilter.Classes.Set("selected", filter == "online"); OfflineFilter.Classes.Set("selected", filter == "offline");
    }
    private bool Matches(Computer c, string query)
    {
        if (query.Length == 0) return true;
        var relayName = c.RelayHostId is { } relayId ? computers.FirstOrDefault(x => x.Id == relayId)?.Name ?? "" : "";
        return $"{c.Name} {c.Host} {c.FallbackHost} {c.Mac} {relayName}".Contains(query, StringComparison.OrdinalIgnoreCase);
    }
    private void SearchChanged(object? sender, TextChangedEventArgs e) => Refresh();
    private void AllClick(object? sender, RoutedEventArgs e) { filter = "all"; Refresh(); }
    private void OnlineClick(object? sender, RoutedEventArgs e) { filter = "online"; Refresh(); }
    private void OfflineClick(object? sender, RoutedEventArgs e) { filter = "offline"; Refresh(); }
    private async Task RecordAsync(Computer? c, string action, string result)
    {
        if (log is null) return;
        try
        {
            await log.AppendAsync(c?.Name ?? "Wakebyte", action, result);
            if (logSaveFailed) { logSaveFailed = false; RefreshStatusBanner(); }
            UpdateActivity();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { logSaveFailed = true; RefreshStatusBanner(); ShowToast(L.T("nie_mozna_zapisac_dziennika_dzialan_sprawdz_dostep_do_katalogu_d"), true, 10); }
    }
    private void UpdateActivity()
    {
        ActivityText.Text = log is null ? L.T("gotowe_do_pracy_dodaj_komputer_aby_rozpoczac") : log.Entries.Count == 0 ? L.T("gotowe_do_pracy_dodaj_komputer_aby_rozpoczac") : string.Join("\n", log.Entries.Take(3).Select(x => $"{x.Time.ToLocalTime():HH:mm}  {x.Device} · {x.DisplayAction} · {x.DisplayResult}"));
        RefreshActivityPage();
    }
    private async Task SaveAsync(IEnumerable<Computer> devices)
    {
        var snapshot = devices.ToList(); DeviceValidation.ValidateList(snapshot);
        await store.WriteAsync("computers.json", snapshot);
    }
    private async void AddClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        var result = await new ComputerEditor(null, TestFromEditorAsync, computers.ToList(), null, settings?.Settings.RelayCommand).ShowDialog<Computer?>(this);
        if (result is null) return;
        try { await SaveAsync(computers.Append(result)); computers.Add(result); Refresh(); await RecordAsync(result, L.T("dodawanie"), L.T("zapisano_komputer")); }
        catch (Exception) { ShowToast(L.T("nie_udalo_sie_zapisac_komputera_sprawdz_uprawnienia_i_wolne_miej"), true, 10); }
    }
    private async Task TestFromEditorAsync(Computer computer, Window owner, CancellationToken editorCancellation) => await RunOperationAsync(computer, L.T("test_ssh"), async ct => { await RunSshAsync(computer, RemoteAction.Test, owner, false, ct); }, owner, editorCancellation);
    private async void WakeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Computer c }) return;
        await RunOperationAsync(c, L.T("wybudzanie"), ct => WakeAsync(c, ct), this);
    }
    private async Task WakeAsync(Computer c, CancellationToken ct)
    {
        var route = WakeRouteResolver.Resolve(c);
        if (route == WakeRoute.Unavailable) throw new InvalidOperationException(L.T("poza_siecia_lan_skonfiguruj_serwer_posredni"));
        var direct = route == WakeRoute.Direct;
        if (direct)
        {
            try
            {
                await WakeOnLan.SendAsync(c, ct);
                await RecordAsync(c, L.T("wake_on_lan"), L.T("wyslano_pakiet_wybudzajacy_oczekiwanie_na_dostepnosc"));
                ShowToast(L.F("wyslano_pakiet_wybudzajacy_oczekiwanie_na_dostepnosc"), false, 4);
            }
            catch (Exception error) when (c.RelayHostId is not null && error is SocketException or IOException)
            {
                await RecordAsync(c, L.T("wake_on_lan"), L.T("bezposrednia_wysylka_nie_powiodla_sie_probuje_przez_posrednika"));
                ShowToast(L.T("bezposrednia_wysylka_nie_powiodla_sie_probuje_przez_posrednika"), false, 4);
                direct = false;
            }
        }
        if (!direct)
        {
            if (!await WakeViaRelayAsync(c, this, ct))
            {
                await RecordAsync(c, L.T("wake_on_lan"), L.T("anulowano_przed_wyslaniem_polecenia"));
                return;
            }
        }
        await ObserveAsync(c, RemoteAction.Test, ct, waking: true);
    }
    private async Task<bool> WakeViaRelayAsync(Computer c, Window owner, CancellationToken ct)
    {
        if (c.RelayHostId is not { } relayId) throw new InvalidOperationException(L.T("brak_skonfigurowanego_serwera_posredniego"));
        var relay = computers.FirstOrDefault(x => x.Id == relayId) ?? throw new InvalidOperationException(L.T("wskazany_serwer_posredni_nie_istnieje"));
        if (!relay.SshEnabled) throw new InvalidOperationException(L.T("serwer_posredni_musi_miec_wlaczone_ssh"));
        var command = RelayCommandResolver.Resolve(c, c.RelayCommand);
        var outcome = await workflow.RunRelayAsync(owner, relay, command, true, ct);
        if (outcome is null) return false;
        var (result, credentials) = outcome.Value;
        if (result.Confirmed) await PersistCredentialsAsync(relay, credentials, owner, ct);
        var detail = result.Confirmed
            ? L.F("wyslano_polecenie_wol_przez_posrednika", relay.Name, command)
            : L.F("polecenie_posrednika_niepotwierdzone", relay.Name, result.Message);
        await RecordAsync(c, L.T("wake_on_lan_posrednik"), detail);
        ShowToast(owner, detail, !result.Confirmed, result.Confirmed ? 4 : 10);
        return true;
    }
    private async void ShutdownClick(object? sender, RoutedEventArgs e) => await RemoteClickAsync(sender, RemoteAction.PowerOff);
    private async void RestartClick(object? sender, RoutedEventArgs e) => await RemoteClickAsync(sender, RemoteAction.Reboot);
    private async Task RemoteClickAsync(object? sender, RemoteAction action)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c }) return;
        var name = action == RemoteAction.Reboot ? L.T("uruchom_ponownie") : L.T("wylacz");
        if (!await Dialogs.Confirm(this, name, L.F("operacja_zostanie_wykonana_na_zdalnym_komputerze_zapisz_na_nim_s", c.Name, c.SshAddressLabel, RemoteCommands.Build(c, action)), name)) return;
        await RunOperationAsync(c, name, async ct => { await RunSshAsync(c, action, this, true, ct); }, this);
    }
    private async Task PersistCredentialsAsync(Computer target, LoginCredentials credentials, Window owner, CancellationToken ct)
    {
        target.RememberUser = credentials.RememberUser; target.User = credentials.RememberUser ? credentials.User : "";
        target.RememberSecret = false;
        try
        {
            if (credentials.RememberSecret) { await vault.StoreAsync(target, credentials.User, credentials.Secret, ct); target.RememberSecret = true; }
            else await vault.DeleteAsync(target.Id, ct);
            await SaveAsync(computers);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            target.RememberSecret = false;
            await RecordAsync(target, L.T("poswiadczenia"), L.T("operacja_ssh_wykonana_ale_zapamietanie_danych_nie_powiodlo_sie"));
            ShowToast(owner, L.T("operacja_ssh_zostala_wykonana_nie_udalo_sie_jednak_zapisac_wybra"), true, 10);
        }
    }
    private async Task RunSshAsync(Computer c, RemoteAction action, Window owner, bool persist, CancellationToken ct)
    {
        var outcome = await workflow.RunAsync(owner, c, action, persist, ct);
        if (outcome is null) { await RecordAsync(c, L.T("ssh"), L.T("anulowano_przed_wyslaniem_polecenia")); return; }
        var (result, credentials) = outcome.Value;
        if (persist && result.Confirmed) await PersistCredentialsAsync(c, credentials, owner, ct);
        await RecordAsync(c, action switch { RemoteAction.Test => L.T("test_ssh"), RemoteAction.PowerOff => L.T("wylaczanie"), _ => L.T("restart") }, result.Message);
        if (action == RemoteAction.Test)
        {
            c.IsChecking = false;
            c.SshAvailable = true;
            if (result.UsedHost is { Length: > 0 } usedHost)
            {
                var isFallback = c.FallbackHost.Length > 0 && usedHost.Equals(c.FallbackHost, StringComparison.OrdinalIgnoreCase);
                c.Availability = Reachability.Available;
                c.ResolvedHost = usedHost;
                c.ResolvedSshHost = usedHost;
                c.ActiveRoute = isFallback ? AddressRoute.Fallback : AddressRoute.Lan;
            }
            var route = c.ActiveRoute == AddressRoute.Fallback ? L.T("tag_tailscale") : L.T("tag_lan");
            var host = result.UsedHost is { Length: > 0 } address ? $" · {route} · {address}" : "";
            ShowToast(owner, $"{L.T("polaczenie_ssh")} · {c.Name}{host}: {result.Message}", false, 5);
        }
        else
        {
            await ObserveAsync(c, action, ct);
            ShowToast(owner, result.Message, !result.Confirmed, result.Confirmed ? 5 : 10);
        }
    }
    private async Task RunOperationAsync(Computer c, string name, Func<CancellationToken, Task> operation, Window owner, CancellationToken outerCancellation = default)
    {
        if (!ready || activeOperation is not null) return;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, outerCancellation); activeOperation = cancellation;
        c.IsBusy = true; c.Operation = name + "…"; SetHeaderActionsEnabled(false); HistoryButton.IsEnabled = false; SettingsButton.IsEnabled = false;
        var host = HostFor(owner);
        var busyToast = host.ShowBusy($"{c.Name} · {name}", () => cancellation.Cancel());
        await RecordAsync(c, name, L.T("rozpoczeto"));
        try { await operation(cancellation.Token); }
        catch (OperationCanceledException)
        {
            await RecordAsync(c, name, L.T("anulowano_oczekiwanie_wyslanego_polecenia_nie_mozna_cofnac"));
            host.Show(L.T("anulowano_oczekiwanie_wyslanego_polecenia_nie_mozna_cofnac"), false, 4);
        }
        catch (Exception error)
        {
            var message = ErrorMessages.For(error); await RecordAsync(c, name, message);
            if (!lifetime.IsCancellationRequested) host.Show(L.T("operacja_nie_powiodla_sie") + ": " + message, true, 10);
        }
        finally
        {
            busyToast?.Dismiss();
            c.IsBusy = false; c.Operation = ""; activeOperation = null; SetHeaderActionsEnabled(ready); HistoryButton.IsEnabled = true; SettingsButton.IsEnabled = true; Refresh();
        }
    }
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
    internal static void ApplyProbe(Computer c, ProbeResult state)
    {
        c.IsChecking = false;
        c.Availability = state.HostResponded ? Reachability.Available : Reachability.Unconfirmed;
        c.SshAvailable = state.SshResponded;
        c.ResolvedHost = state.HostAddress ?? "";
        c.ResolvedSshHost = state.SshAddress ?? "";
        AddressRoute route = AddressRoute.Unknown;
        if (!string.IsNullOrEmpty(state.SshAddress))
        {
            var primary = c.EffectiveSshHost;
            route = state.SshAddress.Equals(primary, StringComparison.OrdinalIgnoreCase) || state.SshAddress.Equals(c.Host, StringComparison.OrdinalIgnoreCase) ? AddressRoute.Lan : AddressRoute.Fallback;
        }
        else if (!string.IsNullOrEmpty(state.HostAddress))
        {
            route = state.HostAddress.Equals(c.Host, StringComparison.OrdinalIgnoreCase) ? AddressRoute.Lan : AddressRoute.Fallback;
        }
        c.ActiveRoute = route;
    }
    private async Task MonitorAsync(CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
            do
            {
                var snapshot = computers.ToArray();
                await Parallel.ForEachAsync(snapshot, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (c, token) =>
                {
                    if (c.IsBusy) return;
                    try { var result = await probe.CheckAsync(c, token); await Dispatcher.UIThread.InvokeAsync(() => { if (computers.Contains(c)) ApplyProbe(c, result); }); }
                    catch (Exception e) when (e is not OperationCanceledException) { /* A failed probe must not stop other devices. */ }
                });
                await Dispatcher.UIThread.InvokeAsync(() => { if (!ct.IsCancellationRequested) Refresh(); });
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { }
    }
    private Task DeleteCredentialsAsync(Computer c)
    {
        if (c.RememberSecret && !vault.Available) throw new InvalidOperationException(L.T("magazyn_poswiadczen_jest_niedostepny"));
        return vault.DeleteAsync(c.Id, lifetime.Token);
    }
    private void SetHeaderActionsEnabled(bool enabled)
    {
        if (ScanButton is null) return;
        ScanButton.IsEnabled = enabled; ImportButton.IsEnabled = enabled; ExportButton.IsEnabled = enabled; AddButton.IsEnabled = enabled;
    }
    private async void ScanMenuClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        var selection = await new ScanWindow(computers.ToList()).ShowDialog<ScanSelection?>(this);
        if (selection is null) return;
        try
        {
            var next = computers.ToList();
            var added = new List<Computer>();
            foreach (var host in selection.Hosts)
            {
                if (!host.CanAdd || NetworkScanner.IsAlreadyAdded(next, host.Address, host.Mac)) continue;
                var name = string.IsNullOrWhiteSpace(host.HostName) ? host.Address : host.HostName.Trim();
                if (name.Length > 120) name = host.Address;
                var device = new Computer
                {
                    Name = name,
                    Host = host.Address,
                    Mac = host.Mac,
                    System = selection.System,
                    Broadcast = host.Broadcast,
                    SshEnabled = true,
                    IconId = "desktop"
                };
                DeviceValidation.Validate(device);
                next.Add(device); added.Add(device);
            }
            if (added.Count == 0) { ShowToast(L.T("nie_dodano_nowych_urzadzen_wszystkie_juz_istnieja"), false, 4); return; }
            await SaveAsync(next);
            computers.Clear(); computers.AddRange(next); Refresh();
            var message = L.F("dodano_urzadzenia_ze_skanu", added.Count);
            await RecordAsync(null, L.T("skanowanie_sieci"), message);
            ShowToast(message, false, 4);
        }
        catch (Exception error) { ShowToast(L.T("blad_zapisu") + ": " + TransferErrorMessage(error), true, 10); }
    }
    private async void ImportMenuClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = L.T("import_konfiguracji"),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (files.Count == 0) return;
            if (files[0].TryGetLocalPath() is not { Length: > 0 } path) throw new InvalidOperationException(L.T("nie_udalo_sie_uzyskac_sciezki_wybranego_pliku"));
            var service = new DeviceTransferService();
            var document = await service.ReadDocumentAsync(path, lifetime.Token);
            var merged = service.Merge(computers, document);
            var message = L.F("podsumowanie_importu", merged.Added, merged.Updated, merged.SkippedDuplicates) + L.T("import_nie_zawiera_hasel_ani_kluczy_zaufane_hosty_i_zapamietane_hasla_pozostaja_lokalne");
            if (merged.Notes.Count > 0) message += "\n\n" + string.Join("\n", merged.Notes);
            if (!await Dialogs.Confirm(this, L.T("import_konfiguracji"), message, L.T("importuj"))) return;
            await SaveAsync(merged.Devices);
            RestoreRuntimeState(merged.Devices);
            computers.Clear(); computers.AddRange(merged.Devices); Refresh();
            var resultLine = L.F("zaimportowano_konfiguracje", merged.Added, merged.Updated, merged.SkippedDuplicates);
            if (merged.ClearedRelayReferences > 0) resultLine += "\n" + L.F("usunieto_nieistniejace_powiazania_posrednika", merged.ClearedRelayReferences);
            if (merged.Notes.Count > 0) resultLine += "\n" + string.Join("\n", merged.Notes);
            await RecordAsync(null, L.T("import_konfiguracji"), resultLine);
            ShowToast(resultLine, false, 5);
        }
        catch (Exception error) { ShowToast(L.T("blad_importu") + ": " + TransferErrorMessage(error), true, 10); }
    }
    private void RestoreRuntimeState(IEnumerable<Computer> devices)
    {
        foreach (var device in devices)
        {
            var previous = computers.FirstOrDefault(x => x.Id == device.Id);
            if (previous is null) continue;
            device.Availability = previous.Availability; device.SshAvailable = previous.SshAvailable;
            device.ResolvedHost = previous.ResolvedHost; device.ResolvedSshHost = previous.ResolvedSshHost; device.ActiveRoute = previous.ActiveRoute;
        }
    }
    private async void ExportMenuClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null) return;
        if (computers.Count == 0) { ShowToast(L.T("brak_komputerow_do_eksportu"), false, 4); return; }
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = L.T("eksport_konfiguracji"),
                SuggestedFileName = $"wakebyte-devices-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                DefaultExtension = "json",
                FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (file is null) return;
            if (file.TryGetLocalPath() is not { Length: > 0 } path) throw new InvalidOperationException(L.T("nie_udalo_sie_uzyskac_sciezki_wybranego_pliku"));
            await new DeviceTransferService().ExportAsync(path, computers, lifetime.Token);
            var message = L.F("wyeksportowano_urzadzenia_do_pliku", computers.Count, path);
            await RecordAsync(null, L.T("eksport_konfiguracji"), message);
            ShowToast(message, false, 4);
        }
        catch (Exception error) { ShowToast(L.T("blad_eksportu") + ": " + TransferErrorMessage(error), true, 10); }
    }
    private static string TransferErrorMessage(Exception error) => error switch
    {
        InvalidDataException or ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException => error.Message,
        _ => ErrorMessages.For(error)
    };
    private async void TestSshClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c } || !c.SshEnabled) return;
        await RunOperationAsync(c, L.T("test_ssh"), ct => RunSshAsync(c, RemoteAction.Test, this, true, ct), this);
    }
    private async void EditClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c }) return;
        await EditComputerAsync(c);
    }
    private async Task EditComputerAsync(Computer c)
    {
        var result = await new ComputerEditor(c, TestFromEditorAsync, computers.ToList(), () => ForgetCredentialsAsync(c), settings?.Settings.RelayCommand).ShowDialog<Computer?>(this); if (result is null) return;
        try
        {
            if (CredentialVault.Context(c) != CredentialVault.Context(result) || c.User != result.User || !result.SshEnabled) { await DeleteCredentialsAsync(c); result.RememberSecret = false; }
            var next = computers.Select(x => x.Id == c.Id ? result : x).ToList(); await SaveAsync(next);
            result.Availability = c.Availability; result.SshAvailable = c.SshAvailable; result.ResolvedHost = c.ResolvedHost; result.ResolvedSshHost = c.ResolvedSshHost; result.ActiveRoute = c.ActiveRoute;
            computers[computers.IndexOf(c)] = result; Refresh(); await RecordAsync(result, L.T("edycja"), L.T("zapisano_zmiany"));
        }
        catch (Exception) { ShowToast(L.T("nie_udalo_sie_zapisac_zmian_lub_usunac_poprzednich_poswiadczen_s"), true, 10); }
    }
    private async void DeleteClick(object? sender, RoutedEventArgs e)
    {
        if (!ready || activeOperation is not null || sender is not Button { Tag: Computer c }) return;
        await DeleteComputerAsync(c);
    }
    private async Task ForgetCredentialsAsync(Computer c)
    {
        await DeleteCredentialsAsync(c);
        c.RememberSecret = false; c.RememberUser = false; c.User = "";
        await SaveAsync(computers);
        await RecordAsync(c, L.T("poswiadczenia"), L.T("usunieto_zapamietane_dane_logowania"));
    }
    internal async Task<bool> DeleteComputerAsync(Computer c)
    {
        var dependents = computers.Where(x => x.Id != c.Id && x.RelayHostId == c.Id).ToList();
        if (dependents.Count == 0)
        {
            if (!await Dialogs.Confirm(this, L.T("usun_komputer"), L.F("usunac_z_listy_i_jego_zapamietane_dane_logowania", c.Name), L.T("usun"))) return false;
        }
        else
        {
            var names = string.Join("\n", dependents.Select(x => "• " + x.Name));
            if (!await Dialogs.Confirm(this, L.T("usun_komputer"), L.F("usunac_serwer_posredni_uzywany_przez", c.Name, dependents.Count, names), L.T("tak"), L.T("nie"))) return false;
        }
        try
        {
            await DeleteCredentialsAsync(c);
            var previousStates = dependents.Select(x => x.RelayHostId).ToList();
            foreach (var dependent in dependents) dependent.RelayHostId = null;
            try { await SaveAsync(computers.Where(x => x.Id != c.Id).ToList()); }
            catch { for (var i = 0; i < dependents.Count; i++) dependents[i].RelayHostId = previousStates[i]; throw; }
            computers.Remove(c); Refresh();
            await RecordAsync(c, L.T("usuwanie"), dependents.Count > 0 ? L.F("usunieto_serwer_posredni_i_wyczyszczono_powiazania", dependents.Count) : L.T("usunieto_komputer"));
            return true;
        }
        catch (Exception) { ShowToast(L.T("nie_udalo_sie_usunac_komputera_lub_jego_poswiadczen_sprobuj_pono"), true, 10); return false; }
    }
    private void SidebarDragPressed(object? sender, PointerPressedEventArgs e) { if (e.GetPosition(this).Y < 68 && e.ClickCount <= 1) BorderlessFrame.BeginMove(this, e, Sidebar); }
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
        computers.Add(new Computer { Name = "Home server · Debian", Host = "192.168.1.250", FallbackHost = "100.64.0.5", Mac = "18:60:24:24:2D:87", System = "Debian", IconId = "server", Availability = Reachability.Available, SshAvailable = true, ResolvedHost = "192.168.1.250", ResolvedSshHost = "192.168.1.250", ActiveRoute = AddressRoute.Lan });
        computers.Add(new Computer { Name = "Workstation", Host = "192.168.1.42", FallbackHost = "100.64.0.42", Mac = "AA:BB:CC:DD:EE:FE", System = "Windows", Availability = Reachability.Available, SshAvailable = false, ResolvedHost = "100.64.0.42", ResolvedSshHost = "100.64.0.42", ActiveRoute = AddressRoute.Fallback });
        if (args.Contains("--preview-grid"))
        {
            var demo = new (string Name, string System, string Icon)[]
            {
                ("Media server", "Debian", "nas"), ("Office PC", "Windows", "desktop"), ("Living room", "Fedora", "laptop"), ("Backup NAS", "Debian", "nas"),
                ("Raspberry Pi", "Inny Linux", "mini"), ("Home router", "Inny Linux", "network"), ("Laptop Anna", "Windows", "laptop"), ("Test bench", "Debian", "server")
            };
            for (var i = 0; i < demo.Length; i++)
                computers.Add(new Computer { Name = demo[i].Name, Host = $"192.168.1.{43 + i}", FallbackHost = $"100.64.0.{43 + i}", Mac = $"AA:BB:CC:DD:EE:{i + 1:X2}", System = demo[i].System, IconId = demo[i].Icon, Availability = i % 3 == 0 ? Reachability.Unconfirmed : Reachability.Available, SshAvailable = i % 3 != 1, ResolvedHost = i % 2 == 0 ? $"192.168.1.{43 + i}" : $"100.64.0.{43 + i}", ActiveRoute = i % 2 == 0 ? AddressRoute.Lan : AddressRoute.Fallback });
        }
        Refresh(); SetHeaderActionsEnabled(true); HideStatusBanner();
        settings = new SettingsService(Path.Combine(Path.GetTempPath(), "Wakebyte-Preview-Settings"));
        RefreshSettingsPage(); RefreshActivityPage();
        if (args.Contains("--preview-settings"))
            Opened += (_, _) => DispatcherTimer.RunOnce(() => { settings = new SettingsService(Path.Combine(Path.GetTempPath(), "Wakebyte-Preview-Settings")); RefreshSettingsPage(); SwitchPage("settings"); DispatcherTimer.RunOnce(() => { Capture(this, "preview-settings.png"); Close(); }, TimeSpan.FromMilliseconds(700)); }, TimeSpan.FromMilliseconds(500));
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
    internal void ShowToast(string message, bool error = false, double seconds = 4) => toasts.Show(message, error, seconds);
    internal ToastHost.ToastItem? ShowBusyToast(string message, Action cancel) => toasts.ShowBusy(message, cancel);
    private ToastHost HostFor(Window owner) => owner is ComputerEditor editor ? editor.Toasts : toasts;
    private void ShowToast(Window owner, string message, bool error = false, double seconds = 4) => HostFor(owner).Show(message, error, seconds);
    internal void SetPreviewSettings(SettingsService service) { settings = service; RefreshSettingsPage(); }
    internal void SetPreviewLog(ActivityLog activityLog) { log = activityLog; RefreshActivityPage(); }
    internal void ShowPageForPreview(string page) => SwitchPage(page);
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
