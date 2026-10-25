using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
namespace Wakebyte;
public partial class WindowBar : UserControl
{
    private Window? owner;
    public WindowBar()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => {
            owner = TopLevel.GetTopLevel(this) as Window;
            if (owner is null) return;
            MaximizeButton.IsEnabled = owner.CanResize; UpdateMaximizeGlyph();
            owner.PropertyChanged += OwnerPropertyChanged;
        };
        DetachedFromVisualTree += (_, _) => { if (owner is not null) owner.PropertyChanged -= OwnerPropertyChanged; owner = null; };
    }
    private void OwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e) { if (e.Property == Window.WindowStateProperty) UpdateMaximizeGlyph(); }
    private void UpdateMaximizeGlyph() => MaximizeGlyph.Data = Avalonia.Media.Geometry.Parse(owner?.WindowState == WindowState.Maximized ? "M2,4 H10 V12 H2 Z M4,4 V2 H12 V10 H10" : "M2,2 H12 V12 H2 Z");
    internal static void Decorate(Window window)
    {
        var content = window.Content; window.Content = null;
        var layout = new Grid { RowDefinitions = new RowDefinitions("48,*") };
        layout.Children.Add(new WindowBar());
        var presenter = new ContentControl { Content = content, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Stretch };
        Grid.SetRow(presenter, 1); layout.Children.Add(presenter);
        window.Content = layout; BorderlessFrame.Attach(window);
    }
    private Window? Owner => TopLevel.GetTopLevel(this) as Window;
    private static bool IsButton(object? source) => source is Avalonia.Visual v && (v is Button || v.FindAncestorOfType<Button>() is not null);
    private void DragPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsButton(e.Source) && e.ClickCount <= 1 && Owner is {} window) BorderlessFrame.BeginMove(window, e);
    }
    private void BarDoubleTapped(object? sender, TappedEventArgs e) { if (!IsButton(e.Source)) ToggleMaximize(); }
    private void ToggleMaximize() { if (Owner is { CanResize: true } w) w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
    private void MinimizeClick(object? sender, RoutedEventArgs e) { if (Owner is {} w) w.WindowState = WindowState.Minimized; }
    private void MaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximize();
    private void CloseClick(object? sender, RoutedEventArgs e) => Owner?.Close();
}
