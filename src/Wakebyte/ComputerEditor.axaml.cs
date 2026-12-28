using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Wakebyte.Services;
namespace Wakebyte;

public sealed record RelayOption(Guid? Id, string Label)
{
    public override string ToString() => Label;
}
public partial class ComputerEditor : Window
{
    private static readonly string[] Systems = ["Windows", "Fedora", "Debian", "Inny Linux"];
    private readonly Computer? original;
    private readonly Func<Computer, Window, CancellationToken, Task>? tester;
    private readonly Func<Task>? forgetCredentials;
    private readonly string defaultRelayCommand;
    private CancellationTokenSource? testCancellation;
    internal ToastHost Toasts { get; }
    public ComputerEditor() : this(null, null, null, null, null) { }
    public ComputerEditor(Computer? computer, Func<Computer, Window, CancellationToken, Task>? testConnection = null, IReadOnlyList<Computer>? devices = null, Func<Task>? forgetCredentials = null, string? defaultRelayCommand = null)
    {
        InitializeComponent(); BorderlessFrame.Attach(this); Toasts = new ToastHost(ToastStack); original = computer; tester = testConnection; this.forgetCredentials = forgetCredentials;
        this.defaultRelayCommand = string.IsNullOrWhiteSpace(defaultRelayCommand) ? DeviceValidation.DefaultRelayCommand : defaultRelayCommand.Trim();
        QuietScrolling.Attach(EditorScroll); IconInput.ItemsSource = DeviceIcon.All; IconInput.SelectedItem = DeviceIcon.Find(computer?.IconId ?? "desktop");
        TestButton.IsEnabled = tester is not null;
        ForgetCredentialsButton.IsVisible = forgetCredentials is not null;
        var relayOptions = new List<RelayOption> { new(null, L.T("brak_wyslij_bezposrednio")) };
        if (devices is not null)
            foreach (var candidate in devices.Where(x => x.SshEnabled && x.Id != (computer?.Id ?? Guid.Empty)))
                relayOptions.Add(new(candidate.Id, $"{candidate.Name} · {candidate.SshAddressLabel}"));
        RelayInput.ItemsSource = relayOptions;
        if (computer is not null)
        {
            Heading.Text = L.T("edytuj_komputer"); NameInput.Text = computer.Name; HostInput.Text = computer.Host; FallbackHostInput.Text = computer.FallbackHost ?? ""; MacInput.Text = computer.Mac;
            RelayInput.SelectedItem = relayOptions.FirstOrDefault(x => x.Id is not null && x.Id == computer.RelayHostId) ?? relayOptions[0];
            RelayCommandInput.Text = string.IsNullOrWhiteSpace(computer.RelayCommand) ? this.defaultRelayCommand : computer.RelayCommand;
            SystemInput.SelectedIndex = Array.IndexOf(Systems, computer.System);
            BroadcastInput.Text = computer.Broadcast; WolPortInput.Text = computer.WolPort.ToString(); SshPortInput.Text = computer.SshPort.ToString();
            UserInput.Text = computer.User; RememberUserInput.IsChecked = computer.RememberUser; AuthInput.SelectedIndex = computer.Auth == "Klucz SSH" ? 1 : 0; KeyInput.Text = computer.KeyPath;
            SshEnabledInput.IsChecked = computer.SshEnabled; TimeoutInput.Text = computer.TimeoutSeconds.ToString();
            PowerOffCommandInput.Text = RemoteCommands.Build(computer, RemoteAction.PowerOff);
            RebootCommandInput.Text = RemoteCommands.Build(computer, RemoteAction.Reboot);
        }
        else
        {
            SystemInput.SelectedIndex = -1; RelayInput.SelectedIndex = 0; RelayCommandInput.Text = this.defaultRelayCommand;
            PowerOffCommandInput.Text = ""; RebootCommandInput.Text = "";
        }
        Closing += (_, _) => testCancellation?.Cancel();
        Closed += (_, _) => Toasts.Clear();
        Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => EditorScroll.Offset = default, Avalonia.Threading.DispatcherPriority.Loaded);
        UpdateSections();
    }
    private void UpdateSections()
    {
        if (KeyPanel is null || SshSettings is null || RelayCommandPanel is null) return;
        KeyPanel.IsVisible = AuthInput.SelectedIndex == 1;
        SshSettings.IsVisible = SshEnabledInput.IsChecked == true;
        RelayCommandPanel.IsVisible = RelayInput?.SelectedItem is RelayOption { Id: not null };
    }
    private void AuthChanged(object? sender, SelectionChangedEventArgs e) => UpdateSections();
    private void SystemChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (SystemInput.SelectedIndex >= 0 && PowerOffCommandInput is not null && RebootCommandInput is not null)
        {
            var system = Systems[SystemInput.SelectedIndex];
            if (string.IsNullOrWhiteSpace(PowerOffCommandInput.Text)) PowerOffCommandInput.Text = RemoteCommands.DefaultCommand(system, RemoteAction.PowerOff);
            if (string.IsNullOrWhiteSpace(RebootCommandInput.Text)) RebootCommandInput.Text = RemoteCommands.DefaultCommand(system, RemoteAction.Reboot);
        }
        UpdateSections();
    }
    private void SshEnabledChanged(object? sender, RoutedEventArgs e) => UpdateSections();
    private void RelayChanged(object? sender, SelectionChangedEventArgs e) => UpdateSections();
    private void CancelClick(object? sender, RoutedEventArgs e) => Close();
    private Computer? ReadInput()
    {
        if (SystemInput.SelectedIndex < 0) { ValidationText.Text = L.T("wybierz_system_zdalnego_komputera_to_on_okresla_domyslne_polecen"); return null; }
        if (!int.TryParse(SshPortInput.Text, out var ssh) || !int.TryParse(WolPortInput.Text, out var wol) || !int.TryParse(TimeoutInput.Text, out var timeout)) { ValidationText.Text = L.T("porty_i_limit_czasu_musza_byc_liczbami_calkowitymi"); return null; }
        var c = new Computer
        {
            Id = original?.Id ?? Guid.NewGuid(),
            Name = NameInput.Text?.Trim() ?? "",
            Host = HostInput.Text?.Trim() ?? "",
            FallbackHost = FallbackHostInput.Text?.Trim() ?? "",
            Mac = DeviceValidation.NormalizeMac(MacInput.Text ?? ""),
            System = Systems[SystemInput.SelectedIndex],
            SshPort = ssh,
            WolPort = wol,
            Broadcast = BroadcastInput.Text?.Trim() ?? "",
            User = RememberUserInput.IsChecked == true ? UserInput.Text?.Trim() ?? "" : "",
            RememberUser = RememberUserInput.IsChecked == true,
            RememberSecret = original?.RememberSecret ?? false,
            Auth = AuthInput.SelectedIndex == 1 ? "Klucz SSH" : "Hasło",
            KeyPath = KeyInput.Text?.Trim() ?? "",
            IconId = (IconInput.SelectedItem as DeviceIcon)?.Id ?? "desktop",
            SshEnabled = SshEnabledInput.IsChecked == true,
            SshHost = original?.SshHost ?? "",
            TimeoutSeconds = timeout,
            PowerOffCommand = PowerOffCommandInput.Text?.Trim() ?? "",
            RebootCommand = RebootCommandInput.Text?.Trim() ?? "",
            Elevation = original?.Elevation ?? "sudo-n",
            UseCustomCommands = false,
            CustomSudoPassword = false,
            RelayHostId = (RelayInput.SelectedItem as RelayOption)?.Id,
            RelayCommand = string.IsNullOrWhiteSpace(RelayCommandInput.Text) ? defaultRelayCommand : RelayCommandInput.Text.Trim()
        };
        try { DeviceValidation.Validate(c); ValidationText.Text = ""; return c; }
        catch (ArgumentException e) { ValidationText.Text = e.Message; return null; }
    }
    private void SaveClick(object? sender, RoutedEventArgs e) { if (ReadInput() is { } c) Close(c); }
    private async void ForgetClick(object? sender, RoutedEventArgs e)
    {
        if (forgetCredentials is null) return;
        ForgetCredentialsButton.IsEnabled = false;
        try
        {
            await forgetCredentials();
            RememberUserInput.IsChecked = false; UserInput.Text = ""; ValidationText.Text = "";
        }
        catch (Exception) { ValidationText.Text = L.T("nie_udalo_sie_usunac_wszystkich_zapisanych_danych_sprobuj_ponown"); }
        finally { ForgetCredentialsButton.IsEnabled = true; }
    }
    private async void TestClick(object? sender, RoutedEventArgs e)
    {
        if (ReadInput() is not { } c || tester is null) return;
        using var cancellation = new CancellationTokenSource(); testCancellation = cancellation;
        TestButton.IsEnabled = false; SaveButton.IsEnabled = false; CancelTestButton.IsVisible = true;
        try { await tester(c, this, cancellation.Token); }
        finally { testCancellation = null; TestButton.IsEnabled = true; SaveButton.IsEnabled = true; CancelTestButton.IsVisible = false; }
    }
    private void CancelTestClick(object? sender, RoutedEventArgs e) => testCancellation?.Cancel();
    private async void BrowseClick(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = L.T("wybierz_prywatny_klucz_ssh"), AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) KeyInput.Text = path;
    }
}
