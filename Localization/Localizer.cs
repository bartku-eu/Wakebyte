using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
namespace Wakebyte.Localization;

public sealed record LanguageInfo(string Code, string Culture, string Name, string FilePath);
public sealed class LanguageFile
{
    public string Code { get; set; } = "";
    public string Culture { get; set; } = "";
    public string Name { get; set; } = "";
    public Dictionary<string, string> Strings { get; set; } = [];
}
public sealed class Localizer
{
    public static Localizer Current { get; } = new();
    private Dictionary<string, string> fallback = [];
    private Dictionary<string, string> translations = [];
    private readonly Dictionary<string, LocalizedText> bindings = [];
    private LogTranslationCatalog logCatalog = new();
    public LogTranslation? CaptureLog(string text) => logCatalog.Capture(text);
    internal LocalizedText Bind(string key)
    {
        if (!bindings.TryGetValue(key, out var value)) bindings[key] = value = new LocalizedText(this, key);
        return value;
    }
    private static string DefaultDirectory => Directory.Exists(Path.Combine(AppContext.BaseDirectory, "Lang"))
        ? Path.Combine(AppContext.BaseDirectory, "Lang") : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Lang"));
    public IReadOnlyList<LanguageInfo> Languages { get; private set; } = [];
    public List<string> LoadErrors { get; } = [];
    public string LanguageCode { get; private set; } = "PL";
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("pl-PL");
    public string this[string key] => translations.GetValueOrDefault(key) ?? fallback.GetValueOrDefault(key) ?? key;
    private Localizer() { Reload(); Select("System"); }
    public string Fallback(string key) => fallback.GetValueOrDefault(key) ?? key;
    public event EventHandler? LanguageChanged;
    public void Reload(string? languageDirectory = null)
    {
        var directory = languageDirectory ?? DefaultDirectory;
        LoadErrors.Clear();
        var found = new List<LanguageInfo>();
        var catalog = new LogTranslationCatalog();
        if (Directory.Exists(directory)) foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var data = Read(file);
                if (found.Any(x => x.Code.Equals(data.Code, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("Duplicate language code.");
                found.Add(new(data.Code, data.Culture, data.Name, file));
                catalog.Add(data.Strings);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or ArgumentException or UnauthorizedAccessException) { LoadErrors.Add(Path.GetFileName(file)); }
        }
        Languages = found;
        logCatalog = catalog;
        fallback = found.FirstOrDefault(x => x.Code.Equals("EN_US", StringComparison.OrdinalIgnoreCase)) is {} english ? Read(english.FilePath).Strings : [];
    }
    private static LanguageFile Read(string file)
    {
        var data = JsonSerializer.Deserialize<LanguageFile>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Empty language file.");
        if (string.IsNullOrWhiteSpace(data.Code) || string.IsNullOrWhiteSpace(data.Name) || string.IsNullOrWhiteSpace(data.Culture) || data.Strings is null || data.Strings.Values.Any(x => x is null)) throw new InvalidDataException("Invalid language metadata.");
        _ = CultureInfo.GetCultureInfo(data.Culture);
        return data;
    }
    public string Detect(CultureInfo systemCulture)
    {
        return Languages.FirstOrDefault(x => x.Culture.Equals(systemCulture.Name, StringComparison.OrdinalIgnoreCase))?.Code
            ?? Languages.FirstOrDefault(x => CultureInfo.GetCultureInfo(x.Culture).TwoLetterISOLanguageName == systemCulture.TwoLetterISOLanguageName)?.Code
            ?? Languages.FirstOrDefault(x => x.Code.Equals("EN_US", StringComparison.OrdinalIgnoreCase))?.Code ?? "PL";
    }
    public void Select(string preference, CultureInfo? systemCulture = null)
    {
        if (Languages.Count == 0) Reload();
        var code = preference == "System" ? Detect(systemCulture ?? CultureInfo.InstalledUICulture) : preference;
        var language = Languages.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault(x => x.Code.Equals("EN_US", StringComparison.OrdinalIgnoreCase)) ?? Languages.FirstOrDefault();
        if (language is null) return;
        try { translations = Read(language.FilePath).Strings; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or ArgumentException or UnauthorizedAccessException)
        {
            if (!LoadErrors.Contains(Path.GetFileName(language.FilePath))) LoadErrors.Add(Path.GetFileName(language.FilePath));
            language = Languages.FirstOrDefault(x => x.Code.Equals("EN_US", StringComparison.OrdinalIgnoreCase));
            translations = fallback;
        }
        LanguageCode = language?.Code ?? "EN_US"; Culture = CultureInfo.GetCultureInfo(language?.Culture ?? "en-US");
        CultureInfo.CurrentUICulture = Culture; CultureInfo.CurrentCulture = Culture;
        foreach (var binding in bindings.Values.ToArray()) binding.Refresh();
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}
public sealed class LocalizedText(Localizer localizer, string key) : INotifyPropertyChanged
{
    public string Value => localizer[key];
    public event PropertyChangedEventHandler? PropertyChanged;
    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
}
public static class L
{
    public static string T(string key) => Localizer.Current[key];
    public static string F(string key, params object?[] arguments)
    {
        try { return string.Format(Localizer.Current.Culture, T(key), arguments); }
        catch (FormatException) { try { return string.Format(Localizer.Current.Culture, Localizer.Current.Fallback(key), arguments); } catch (FormatException) { return Localizer.Current.Fallback(key); } }
    }
}
public sealed class TrExtension : MarkupExtension
{
    public string Key { get; set; } = "";
    public override object ProvideValue(IServiceProvider serviceProvider) => new Binding(nameof(LocalizedText.Value)) { Source = Localizer.Current.Bind(Key), Mode = BindingMode.OneWay };
}
