using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Avalonia.Media;
namespace Wakebyte;

public enum Reachability { Unknown, Available, Unconfirmed }
public sealed class Computer : INotifyPropertyChanged
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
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
    private Reachability availability;
    private bool? sshAvailable;
    private bool busy;
    private string operation = "";
    [JsonIgnore] public Reachability Availability { get => availability; set { availability = value; Changed(); Changed(nameof(Online)); Changed(nameof(StatusLabel)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool? SshAvailable { get => sshAvailable; set { sshAvailable = value; Changed(); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool IsBusy { get => busy; set { busy = value; Changed(); Changed(nameof(ActionsEnabled)); Changed(nameof(SshActionsEnabled)); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public string Operation { get => operation; set { operation = value; Changed(); Changed(nameof(StatusDetails)); Changed(nameof(ConnectionSummary)); } }
    [JsonIgnore] public bool Online => Availability == Reachability.Available;
    [JsonIgnore] public bool ActionsEnabled => !IsBusy;
    [JsonIgnore] public bool SshActionsEnabled => !IsBusy && SshEnabled;
    [JsonIgnore] public string EffectiveSshHost => string.IsNullOrWhiteSpace(SshHost) ? Host : SshHost;
    [JsonIgnore] public Geometry IconGeometry => DeviceIcon.Find(IconId).Geometry;
    [JsonIgnore] public string SystemLabel => System == "Inny Linux" ? L.T("inny_linux") : System;
    [JsonIgnore] public string StatusLabel => Availability switch { Reachability.Available => L.T("dostepny"), Reachability.Unconfirmed => L.T("niepotwierdzony"), _ => L.T("nieznany") };
    [JsonIgnore] public string StatusDetails => IsBusy ? Operation : !SshEnabled ? L.T("ssh_nieskonfigurowane") : SshAvailable switch { true => L.T("ssh_port_dostepny"), false => L.T("ssh_brak_odpowiedzi"), _ => L.T("ssh_jeszcze_nie_sprawdzono") };
    [JsonIgnore] public string ConnectionSummary => $"{StatusLabel} | {StatusDetails}";
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
