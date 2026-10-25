using System;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Wakebyte.Services;
namespace Wakebyte;

public partial class ComputerEditor : Window
{
    private readonly Computer? original;
    private readonly Func<Computer, Window, CancellationToken, Task>? tester;
    private CancellationTokenSource? testCancellation;
    public ComputerEditor() : this(null, null) { }
    public ComputerEditor(Computer? computer, Func<Computer, Window, CancellationToken, Task>? testConnection = null)
    {
        InitializeComponent(); BorderlessFrame.Attach(this); original = computer; tester = testConnection;
        QuietScrolling.Attach(EditorScroll); IconInput.ItemsSource = DeviceIcon.All; IconInput.SelectedItem = DeviceIcon.Find(computer?.IconId ?? "desktop");
        TestButton.IsEnabled = tester is not null;
        if (computer is not null)
        {
            CustomCommandsInput.IsChecked = computer.UseCustomCommands; PowerOffCommandInput.Text = computer.PowerOffCommand; RebootCommandInput.Text = computer.RebootCommand; CustomSudoPasswordInput.IsChecked = computer.CustomSudoPassword;
            Heading.Text = L.T("edytuj_komputer"); NameInput.Text = computer.Name; HostInput.Text = computer.Host; MacInput.Text = computer.Mac;
            SystemInput.SelectedIndex = Array.IndexOf(new[] { "Windows", "Fedora", "Debian", "Inny Linux" }, computer.System);
            BroadcastInput.Text = computer.Broadcast; WolPortInput.Text = computer.WolPort.ToString(); SshPortInput.Text = computer.SshPort.ToString();
            UserInput.Text = computer.User; RememberUserInput.IsChecked = computer.RememberUser; AuthInput.SelectedIndex = computer.Auth == "Klucz SSH" ? 1 : 0; KeyInput.Text = computer.KeyPath;
            SshEnabledInput.IsChecked = computer.SshEnabled; SshHostInput.Text = computer.SshHost; TimeoutInput.Text = computer.TimeoutSeconds.ToString();
            ElevationInput.SelectedIndex = Array.IndexOf(new[] { "sudo-n", "sudo-password", "direct" }, computer.Elevation);
        }
        Closing += (_, _) => testCancellation?.Cancel();
        Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => EditorScroll.Offset = default, Avalonia.Threading.DispatcherPriority.Loaded);
        UpdateSections();
    }
    private void UpdateSections()
    {
        if (KeyPanel is null || SshSettings is null || LinuxPanel is null || CustomCommandsPanel is null) return;
        KeyPanel.IsVisible = AuthInput.SelectedIndex == 1;
        SshSettings.IsVisible = SshEnabledInput.IsChecked == true;
        LinuxPanel.IsVisible = SystemInput.SelectedIndex > 0;
        var custom = CustomCommandsInput.IsChecked == true;
        CustomCommandsPanel.IsVisible = custom;
        LinuxPanel.IsVisible = LinuxPanel.IsVisible && !custom;
        CustomSudoPasswordInput.IsVisible = SystemInput.SelectedIndex > 0;
        CustomSudoHint.IsVisible = SystemInput.SelectedIndex > 0;
    }
    private void CustomCommandsChanged(object? sender, RoutedEventArgs e) => UpdateSections();
    private void AuthChanged(object? sender, SelectionChangedEventArgs e) => UpdateSections();
    private void SystemChanged(object? sender, SelectionChangedEventArgs e) => UpdateSections();
    private void SshEnabledChanged(object? sender, RoutedEventArgs e) => UpdateSections();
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
            Mac = DeviceValidation.NormalizeMac(MacInput.Text ?? ""),
            System = new[] { "Windows", "Fedora", "Debian", "Inny Linux" }[SystemInput.SelectedIndex],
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
            SshHost = SshHostInput.Text?.Trim() ?? "",
            TimeoutSeconds = timeout,
            UseCustomCommands = CustomCommandsInput.IsChecked == true,
            PowerOffCommand = PowerOffCommandInput.Text?.Trim() ?? "",
            RebootCommand = RebootCommandInput.Text?.Trim() ?? "",
            CustomSudoPassword = SystemInput.SelectedIndex > 0 && CustomSudoPasswordInput.IsChecked == true,
            Elevation = new[] { "sudo-n", "sudo-password", "direct" }[Math.Max(0, ElevationInput.SelectedIndex)]
        };
        try { DeviceValidation.Validate(c); ValidationText.Text = ""; return c; }
        catch (ArgumentException e) { ValidationText.Text = e.Message; return null; }
    }
    private void SaveClick(object? sender, RoutedEventArgs e) { if (ReadInput() is { } c) Close(c); }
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
