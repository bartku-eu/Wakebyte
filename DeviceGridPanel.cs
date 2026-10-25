using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Wakebyte;

public sealed class DeviceGridPanel : Panel
{
    internal const double MinimumCardWidth = 340;
    internal const double Gap = 12;
    internal static int Columns(double width) => Math.Max(1, (int)Math.Floor((width + Gap) / (MinimumCardWidth + Gap)));

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : MinimumCardWidth;
        var columns = Columns(width);
        var cardWidth = Math.Max(0, (width - Gap * (columns - 1)) / columns);
        double height = 0, rowHeight = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Measure(new Size(cardWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, Children[i].DesiredSize.Height);
            if (i % columns == columns - 1 || i == Children.Count - 1)
            {
                height += rowHeight + (i == Children.Count - 1 ? 0 : Gap);
                rowHeight = 0;
            }
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Columns(finalSize.Width);
        var cardWidth = Math.Max(0, (finalSize.Width - Gap * (columns - 1)) / columns);
        double y = 0;
        for (var row = 0; row < Children.Count; row += columns)
        {
            double height = 0;
            for (var i = row; i < Math.Min(row + columns, Children.Count); i++) height = Math.Max(height, Children[i].DesiredSize.Height);
            for (var i = row; i < Math.Min(row + columns, Children.Count); i++) Children[i].Arrange(new Rect((i - row) * (cardWidth + Gap), y, cardWidth, height));
            y += height + Gap;
        }
        return finalSize;
    }
}

public sealed class DeviceCardLayout : Grid
{
    public DeviceCardLayout()
    {
        ColumnDefinitions = new ColumnDefinitions("*,Auto");
        RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count >= 3 && Children[1] is WrapPanel status)
        {
            var compact = availableSize.Width < 300;
            Classes.Set("compact", compact);
            SetColumnSpan(Children[0], compact ? 2 : 1);
            SetColumn(status, compact ? 0 : 1); SetRow(status, compact ? 1 : 0); SetColumnSpan(status, compact ? 2 : 1);
            status.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
            status.HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            status.MaxWidth = compact ? double.PositiveInfinity : 155;
            status.Margin = compact ? new Thickness(0, 12, 0, 0) : new Thickness(12, 0, 0, 0);
            if (status.Children.Count > 0) status.Children[0].HorizontalAlignment = compact ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        }
        return base.MeasureOverride(availableSize);
    }
}
