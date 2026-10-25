using System;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
namespace Wakebyte;

internal static class QuietScrolling
{
    public static void Attach(ScrollViewer viewer)
    {
        viewer.AllowAutoHide = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
        viewer.ScrollChanged += (_, e) =>
        {
            if (e.OffsetDelta.X == 0 && e.OffsetDelta.Y == 0) return;
            viewer.Classes.Add("scrolling"); timer.Stop(); timer.Start();
        };
        timer.Tick += (_, _) => { timer.Stop(); viewer.Classes.Remove("scrolling"); };
        viewer.DetachedFromVisualTree += (_, _) => timer.Stop();
    }
}
