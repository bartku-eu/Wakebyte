using System;
using Avalonia;
using Avalonia.Controls;

namespace Wakebyte;

public sealed class DeviceGridPanel : Panel
{
    internal const double MinimumCardWidth = 400;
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
        RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*");
    }

}
