using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Wakebyte.Services;
namespace Wakebyte;
public sealed record SettingChoice(string Code, string Label)
{
    public override string ToString() => Label;
}
public partial class SettingsWindow : Window
{
    private readonly SettingsService service;
    public SettingsWindow() : this(new SettingsService()) { }
    internal SettingsWindow(SettingsService service)
    {
        this.service = service; InitializeComponent(); BorderlessFrame.Attach(this); QuietScrolling.Attach(SettingsScroll);
        Dialogs.CloseOnEscape(this, () => SaveSettingsButton.IsEnabled);
        Localizer.Current.Reload();
        var themes = new[] { new SettingChoice("System", L.T("system_automatycznie")), new SettingChoice("Dark", L.T("ciemny")), new SettingChoice("Light", L.T("jasny")) };
        ThemeInput.ItemsSource = themes; ThemeInput.SelectedItem = themes.First(x => x.Code == service.Settings.Theme);
        var languages = new[] { new SettingChoice("System", L.T("system_automatycznie")) }.Concat(Localizer.Current.Languages.Select(x => new SettingChoice(x.Code, x.Name))).ToArray();
        LanguageInput.ItemsSource = languages; LanguageInput.SelectedItem = languages.FirstOrDefault(x => x.Code == service.Settings.Language) ?? languages[0];
        VersionInfo.Text = BuildInfo.Display + L.T("build") + BuildInfo.Build;
        RuntimeInfo.Text = BuildInfo.Runtime;
        LanguageNotice.Text = Localizer.Current.LoadErrors.Count == 0 ? "" : L.T("nie_udalo_sie_odczytac_czesci_plikow_jezykowych_sprawdz_ich_form");
    }
    private void CancelClick(object? sender, RoutedEventArgs e) => Close(false);
    private async void SaveClick(object? sender, RoutedEventArgs e)
    {
        if (ThemeInput.SelectedItem is not SettingChoice theme || LanguageInput.SelectedItem is not SettingChoice language) return;
        SaveSettingsButton.IsEnabled = false;
        try { await service.SaveAsync(theme.Code, language.Code); Close(true); }
        catch (Exception) { SettingsError.Text = L.T("nie_udalo_sie_zapisac_ustawien_sprawdz_dostep_do_katalogu_danych"); SaveSettingsButton.IsEnabled = true; }
    }
}
