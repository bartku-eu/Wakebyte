using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Avalonia.Media;
using Wakebyte.Services;
namespace Wakebyte;

public enum Reachability { Unknown, Available, Unconfirmed }
public enum AddressRoute { Unknown, Lan, Fallback }
public sealed class Computer : INotifyPropertyChanged
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public string FallbackHost { get; set; } = "";
    public string Mac { get; set; } = "";
    public string System { get; set; } = "Windows";
    public int SshPort { get; set; } = 22;
    public int WolPort { get; set; } = 9;
    public string Broadcast { get; set; } = "255.255.255.255";
    public string SshHost { get; set; } = "";
    public bool SshEnabled { get; set; } = true;
    public string User { get; set; } = "";
    public bool RememberUser { get; set; }
    public bool RememberSecret { get; set; }
    public string Auth { get; set; } = "Hasło";
    public string KeyPath { get; set; } = "";
    public string IconId { get; set; } = "desktop";
    public string Elevation { get; set; } = "sudo-n";
    public int TimeoutSeconds { get; set; } = 12;
    public bool UseCustomCommands { get; set; }
    public string PowerOffCommand { get; set; } = "";
    public string RebootCommand { get; set; } = "";
    public bool CustomSudoPassword { get; set; }
    public Guid? RelayHostId { get; set; }
    public string RelayCommand { get; set; } = DeviceValidation.DefaultRelayCommand;
    private Reachability availability;
    private bool? sshAvailable;
    private bool busy;
    private bool checking;
    private string operation = "";
    private string resolvedHost = "";
    private string resolvedSshHost = "";
    private AddressRoute activeRoute;
    [JsonIgnore] public Reachability Availability { get => availability; set { availability = value; Changed(); Changed(nameof(Online)); Changed(nameof(StatusLabel)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool? SshAvailable { get => sshAvailable; set { sshAvailable = value; Changed(); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool IsBusy { get => busy; set { busy = value; Changed(); Changed(nameof(ActionsEnabled)); Changed(nameof(SshActionsEnabled)); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool IsChecking { get => checking; set { checking = value; Changed(); Changed(nameof(StatusLabel)); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public string Operation { get => operation; set { operation = value; Changed(); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public string ResolvedHost { get => resolvedHost; set { resolvedHost = value; Changed(); Changed(nameof(ActiveEndpointLabel)); } }
    [JsonIgnore] public string ResolvedSshHost { get => resolvedSshHost; set { resolvedSshHost = value; Changed(); } }
    [JsonIgnore] public AddressRoute ActiveRoute { get => activeRoute; set { activeRoute = value; Changed(); Changed(nameof(ResolvedHostViaFallback)); Changed(nameof(ActiveEndpointLabel)); Changed(nameof(HasActiveRouteTag)); Changed(nameof(ActiveRouteTag)); } }
    [JsonIgnore] public bool HasActiveRouteTag => activeRoute is AddressRoute.Lan or AddressRoute.Fallback;
    [JsonIgnore] public string ActiveRouteTag => activeRoute == AddressRoute.Lan ? L.T("tag_lan") : activeRoute == AddressRoute.Fallback ? L.T("tag_tailscale") : "";
    [JsonIgnore] public bool ResolvedHostViaFallback { get => activeRoute == AddressRoute.Fallback; set => ActiveRoute = value ? AddressRoute.Fallback : AddressRoute.Lan; }
    [JsonIgnore] public bool Online => Availability == Reachability.Available;
    [JsonIgnore] public bool ActionsEnabled => !IsBusy;
    [JsonIgnore] public bool SshActionsEnabled => !IsBusy && SshEnabled;
    [JsonIgnore] public string EffectiveSshHost => string.IsNullOrWhiteSpace(SshHost) ? Host : SshHost;
    [JsonIgnore] public string SshAddressLabel => string.IsNullOrWhiteSpace(FallbackHost) || FallbackHost.Equals(EffectiveSshHost, StringComparison.OrdinalIgnoreCase)
        ? $"{EffectiveSshHost}:{SshPort}" : $"{EffectiveSshHost}:{SshPort} / {FallbackHost}:{SshPort}";
    [JsonIgnore] public string ActiveEndpointLabel => string.IsNullOrEmpty(resolvedHost) ? L.T("brak_danych_o_aktywnym_adresie")
        : activeRoute == AddressRoute.Fallback ? L.F("aktywny_adres_zapasowy", resolvedHost) : L.F("aktywny_adres_lan", resolvedHost);
    [JsonIgnore] public Geometry IconGeometry => DeviceIcon.Find(IconId).Geometry;
    [JsonIgnore] public string SystemLabel => System == "Inny Linux" ? L.T("inny_linux") : System;
    [JsonIgnore] public string StatusLabel => IsChecking ? L.T("sprawdzanie") : Availability switch { Reachability.Available => L.T("dostepny"), Reachability.Unconfirmed => L.T("niepotwierdzony"), _ => L.T("nieznany") };
    [JsonIgnore] public string StatusDetails => IsChecking ? L.T("sprawdzanie_statusu") : IsBusy ? Operation : !SshEnabled ? L.T("ssh_nieskonfigurowane") : SshAvailable switch { true => L.T("ssh_port_dostepny"), false => L.T("ssh_brak_odpowiedzi"), _ => L.T("ssh_jeszcze_nie_sprawdzono") };
    [JsonIgnore] public string ConnectionSummary => $"{StatusLabel} | {StatusDetails}";
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
