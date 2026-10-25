using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
namespace Wakebyte.Services;

public sealed class UserSettings
{
    public string Theme { get; set; } = "System";
    public string Language { get; set; } = "System";
}
public sealed class SettingsService
{
    private readonly DataStore store;
    public UserSettings Settings { get; private set; } = new();
    public string? LoadWarning { get; private set; }
    public SettingsService(string? directory = null) => store = new DataStore(directory);
    public async Task LoadAsync()
    {
        try { Settings = await store.ReadAsync("settings.json", () => new UserSettings()); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { LoadWarning = "nie_udalo_sie_odczytac_ustawien_zastosowano_wartosci_domyslne"; }
        if (Settings.Theme is not ("System" or "Dark" or "Light")) Settings.Theme = "System";
        Apply();
    }
    public async Task SaveAsync(string theme, string language)
    {
        if (theme is not ("System" or "Dark" or "Light")) throw new ArgumentException(nameof(theme));
        if (language != "System" && !System.Linq.Enumerable.Any(Localizer.Current.Languages, x => x.Code == language)) throw new ArgumentException(nameof(language));
        var next = new UserSettings { Theme = theme, Language = language };
        await store.WriteAsync("settings.json", next); Settings = next; Apply();
    }
    public void Apply()
    {
        if (Application.Current is {} app) app.RequestedThemeVariant = Settings.Theme switch { "Dark" => ThemeVariant.Dark, "Light" => ThemeVariant.Light, _ => ThemeVariant.Default };
        Localization.Localizer.Current.Select(Settings.Language);
    }
}
