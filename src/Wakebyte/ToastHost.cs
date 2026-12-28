using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
namespace Wakebyte;

internal sealed class ToastHost(StackPanel stack)
{
    private readonly List<ToastItem> items = [];
    internal sealed class ToastItem
    {
        public Border Root = null!;
        public TextBlock Message = null!;
        public DispatcherTimer? Timer;
        public string BaseMessage = "";
        public DateTime StartedUtc;
        public Action? DismissAction;
        public void Dismiss() => DismissAction?.Invoke();
    }
    public ToastItem? Show(string message, bool error = false, double seconds = 4)
    {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(() => Show(message, error, seconds)); return null; }
        var item = Add(message, error, null);
        if (item is not null && seconds is > 0)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (_, _) => { timer.Stop(); item.Dismiss(); };
            item.Timer = timer;
            timer.Start();
        }
        return item;
    }
    public ToastItem? ShowBusy(string message, Action cancel)
    {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(() => ShowBusy(message, cancel)); return null; }
        var item = Add(message, false, cancel);
        if (item is null) return null;
        item.StartedUtc = DateTime.UtcNow;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => { var elapsed = DateTime.UtcNow - item.StartedUtc; item.Message.Text = $"{item.BaseMessage} · {(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}"; };
        item.Timer = timer;
        timer.Start();
        return item;
    }
    private ToastItem? Add(string message, bool error, Action? cancelAction)
    {
        if (items.Count >= 4) items[0].Dismiss();
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        if (error) text.Classes.Add("danger");
        var close = new Button { Content = "×", Width = 30, Height = 30, MinWidth = 30, MinHeight = 30, Padding = new Avalonia.Thickness(0), Margin = new Avalonia.Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, FontSize = 16 };
        ToolTip.SetTip(close, L.T("zamknij"));
        AutomationProperties.SetName(close, L.T("zamknij"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(text); Grid.SetColumn(close, 1); grid.Children.Add(close);
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(grid);
        if (cancelAction is not null)
        {
            var cancel = new Button { Content = L.T("anuluj_oczekiwanie"), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Avalonia.Thickness(10, 6), MinHeight = 32, FontSize = 11 };
            cancel.Click += (_, _) => cancelAction();
            content.Children.Add(cancel);
        }
        var border = new Border { Classes = { "panel" }, Padding = new Avalonia.Thickness(12, 10), MaxWidth = 360, Child = content };
        var item = new ToastItem { Root = border, Message = text, BaseMessage = message };
        item.DismissAction = () => Dismiss(item);
        close.Click += (_, _) => item.Dismiss();
        stack.Children.Add(border);
        items.Add(item);
        return item;
    }
    public void Dismiss(ToastItem item)
    {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(() => Dismiss(item)); return; }
        item.Timer?.Stop(); item.Timer = null;
        stack.Children.Remove(item.Root);
        items.Remove(item);
    }
    public void Clear()
    {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(Clear); return; }
        foreach (var item in items.ToArray()) Dismiss(item);
    }
}
