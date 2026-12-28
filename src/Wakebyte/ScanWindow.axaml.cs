using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Wakebyte.Services;
namespace Wakebyte;

public sealed class ScanRow : INotifyPropertyChanged
{
    private bool selected;
    public ScanRow(ScanHostResult result, bool alreadyAdded) { Result = result; AlreadyAdded = alreadyAdded; }
    public ScanHostResult Result { get; }
    public bool AlreadyAdded { get; }
    public string Address => Result.Address;
    public string HostName => Result.HostName;
    public string MacLabel => Result.Mac.Length == 0 ? "MAC: —" : "MAC: " + Result.Mac;
    public bool CanSelect => Result.CanAdd && !AlreadyAdded;
    public string Status => AlreadyAdded ? L.T("juz_na_liscie") : !Result.CanAdd ? L.T("brak_adresu_mac") : L.T("gotowy_do_dodania");
    public bool IsSelected { get => selected; set { if (selected == value) return; selected = value; Changed(); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
public partial class ScanWindow : Window
{
    private readonly IReadOnlyList<Computer> existing;
    private readonly NetworkScanner scanner;
    private readonly IReadOnlyList<LocalSubnet> subnets;
    private readonly ObservableCollection<ScanRow> rows = [];
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? scanCancellation;
    private bool scanning;
    public ScanWindow() : this([], null) { }
    public ScanWindow(IReadOnlyList<Computer> existing) : this(existing, null, null) { }
    internal ScanWindow(IReadOnlyList<Computer> existing, NetworkScanner? scanner, IReadOnlyList<LocalSubnet>? subnets = null)
    {
        this.existing = existing; this.scanner = scanner ?? new NetworkScanner();
        InitializeComponent(); BorderlessFrame.Attach(this);
        this.subnets = subnets ?? LocalNetworks.GetScanSubnets();
        InterfaceInput.ItemsSource = this.subnets;
        if (this.subnets.Count > 0) InterfaceInput.SelectedIndex = 0;
        SystemInput.SelectedIndex = 0;
        ResultsList.ItemsSource = rows;
        InterfaceInput.SelectionChanged += (_, _) => { if (!scanning) rows.Clear(); UpdateScope(); };
        Closed += (_, _) => { scanCancellation?.Cancel(); lifetime.Cancel(); };
        UpdateScope(); UpdateButtons();
        StatusText.Text = this.subnets.Count == 0 ? L.T("brak_prywatnych_interfejsow_sieciowych") : L.T("wybierz_podsiec_i_rozpocznij_skanowanie");
    }
    private LocalSubnet? SelectedSubnet => InterfaceInput.SelectedItem as LocalSubnet;
    private void UpdateScope()
    {
        var subnet = SelectedSubnet;
        ScopeText.Text = subnet is null ? L.T("brak_prywatnych_interfejsow_sieciowych") : L.F("zakres_skanu", subnet.Cidr, LocalNetworks.EnumerateHosts(subnet).Count);
        UpdateButtons();
    }
    private void UpdateButtons()
    {
        if (ScanButton is null || AddSelectedButton is null) return;
        ScanButton.IsEnabled = !scanning && SelectedSubnet is not null;
        InterfaceInput.IsEnabled = !scanning && subnets.Count > 0;
        SystemInput.IsEnabled = !scanning;
        AddSelectedButton.IsEnabled = !scanning && rows.Any(x => x.IsSelected && x.CanSelect);
    }
    private async void ScanClick(object? sender, RoutedEventArgs e)
    {
        if (scanning || SelectedSubnet is not { } subnet) return;
        rows.Clear(); UpdateButtons();
        scanning = true; UpdateButtons();
        scanCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token = scanCancellation.Token;
        var total = LocalNetworks.EnumerateHosts(subnet).Count;
        StatusText.Text = L.F("sprawdzono_adresy", 0, total);
        var progress = new Progress<ScanProgress>(value => { if (scanning && !token.IsCancellationRequested) StatusText.Text = L.F("sprawdzono_adresy", value.Completed, value.Total); });
        try
        {
            var results = await scanner.ScanAsync(subnet, progress, token);
            if (token.IsCancellationRequested) return;
            foreach (var result in results)
            {
                var row = new ScanRow(result, NetworkScanner.IsAlreadyAdded(existing, result.Address, result.Mac));
                row.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(ScanRow.IsSelected)) UpdateButtons(); };
                rows.Add(row);
            }
            StatusText.Text = results.Count == 0 ? L.T("nie_znaleziono_urzadzen_w_sieci") : L.F("znaleziono_urzadzenia_w_sieci", results.Count);
        }
        catch (OperationCanceledException)
        {
            if (!lifetime.IsCancellationRequested) StatusText.Text = L.T("anulowano_skanowanie");
        }
        catch (Exception error) { StatusText.Text = L.F("blad_skanowania", error.Message); }
        finally
        {
            if (scanCancellation is not null && scanCancellation.Token == token) { scanCancellation.Dispose(); scanCancellation = null; }
            scanning = false; UpdateButtons();
        }
    }
    private void CancelClick(object? sender, RoutedEventArgs e)
    {
        if (scanning) { StatusText.Text = L.T("anulowanie_skanowania"); scanCancellation?.Cancel(); }
        else Close(null);
    }
    private void AddSelectedClick(object? sender, RoutedEventArgs e)
    {
        var selected = rows.Where(x => x.IsSelected && x.CanSelect).Select(x => x.Result).ToList();
        if (selected.Count == 0) { StatusText.Text = L.T("wybierz_co_najmniej_jedno_urzadzenie_do_dodania"); return; }
        var system = SystemInput.SelectedIndex switch { 1 => "Fedora", 2 => "Debian", 3 => "Inny Linux", _ => "Windows" };
        Close(new ScanSelection(selected, system));
    }
}
