using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Wakebyte.Localization;
namespace Wakebyte;

public partial class AboutPanel : UserControl
{
    private static readonly Uri WebsiteUri = new("https://bartku.eu");
    private static readonly Uri GithubUri = new("https://github.bartku.eu");
    private string runtimeText = "";
    public AboutPanel()
    {
        InitializeComponent();
        VersionValue.Text = BuildInfo.VersionDisplay;
        BuildValue.Text = BuildInfo.BuildId;
        CopyrightText.Text = $"© {DateTime.Now.Year} BARTKU.EU";
        SizeChanged += (_, _) => ApplyLayout();
        AttachedToVisualTree += (_, _) => Localizer.Current.LanguageChanged += LanguageChanged;
        DetachedFromVisualTree += (_, _) => Localizer.Current.LanguageChanged -= LanguageChanged;
        ApplyLayout();
    }
    public void SetTechnicalInfo(string runtime, string? languageNotice)
    {
        runtimeText = runtime;
        RuntimeInfo.Text = L.F("runtime_info", runtimeText);
        LanguageNotice.Text = languageNotice ?? "";
        LanguageNotice.IsVisible = !string.IsNullOrEmpty(languageNotice);
    }
    private void LanguageChanged(object? sender, EventArgs e)
    {
        if (runtimeText.Length > 0) RuntimeInfo.Text = L.F("runtime_info", runtimeText);
    }
    private void ApplyLayout()
    {
        if (PanelGrid is null || ApplicationPane is null || CreatorPane is null || Separator is null) return;
        var compact = Bounds.Width > 0 && Bounds.Width < 560;
        if (compact)
        {
            PanelGrid.ColumnDefinitions = new ColumnDefinitions("*");
            PanelGrid.RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
            Grid.SetColumn(ApplicationPane, 0); Grid.SetRow(ApplicationPane, 0);
            Grid.SetColumn(Separator, 0); Grid.SetRow(Separator, 1);
            Separator.Width = double.NaN; Separator.Height = 1;
            Separator.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            Separator.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            Grid.SetColumn(CreatorPane, 0); Grid.SetRow(CreatorPane, 2);
        }
        else
        {
            PanelGrid.ColumnDefinitions = new ColumnDefinitions("3*,Auto,2*");
            PanelGrid.RowDefinitions = new RowDefinitions("Auto");
            Grid.SetColumn(ApplicationPane, 0); Grid.SetRow(ApplicationPane, 0);
            Grid.SetColumn(Separator, 1); Grid.SetRow(Separator, 0);
            Separator.Width = 1; Separator.Height = double.NaN;
            Separator.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            Separator.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
            Grid.SetColumn(CreatorPane, 2); Grid.SetRow(CreatorPane, 0);
        }
        var padding = compact ? new Thickness(16) : new Thickness(24, 20, 24, 20);
        ApplicationPane.Margin = padding;
        CreatorPane.Margin = padding;
        LogoImage.Width = LogoImage.Height = compact ? 48 : 56;
        AppNameText.FontSize = compact ? 24 : 26;
    }
    private async void WebsiteClick(object? sender, RoutedEventArgs e) => await OpenAsync(WebsiteUri);
    private async void GithubClick(object? sender, RoutedEventArgs e) => await OpenAsync(GithubUri);
    private async System.Threading.Tasks.Task OpenAsync(Uri uri)
    {
        try { if (TopLevel.GetTopLevel(this)?.Launcher is { } launcher) await launcher.LaunchUriAsync(uri); }
        catch { /* external browser failures must not crash the app */ }
    }
}
