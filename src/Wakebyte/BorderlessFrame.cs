using System;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
namespace Wakebyte;

internal static class BorderlessFrame
{
    private static readonly ConditionalWeakTable<Window, Interaction> Interactions = new();
    public static void Attach(Window window)
    {
        if (Interactions.TryGetValue(window, out _)) return;
        window.WindowDecorations = WindowDecorations.None;
        Interactions.Add(window, new Interaction(window));
    }
    public static void BeginMove(Window window, PointerPressedEventArgs e, IInputElement? captureTarget = null)
    {
        Attach(window); Interactions.GetValue(window, w => new Interaction(w)).BeginMove(e, captureTarget);
    }
    internal static void ToggleMaximize(Window window)
    {
        if (!window.CanResize) return;
        Attach(window); Interactions.GetValue(window, w => new Interaction(w)).ToggleMaximize();
    }
    internal static WindowEdge? HitTest(Size size, Point point, PointerType type)
    {
        var grip = type == PointerType.Touch ? 18 : type == PointerType.Pen ? 14 : 5;
        if (point.X < 0 || point.Y < 0 || point.X > size.Width || point.Y > size.Height) return null;
        if (type != PointerType.Mouse && point.X >= size.Width - 32 && point.Y >= size.Height - 32) return WindowEdge.SouthEast;
        bool left = point.X < grip, right = point.X >= size.Width - grip;
        bool top = point.Y < grip, bottom = point.Y >= size.Height - grip;
        if (top) return left ? WindowEdge.NorthWest : right ? WindowEdge.NorthEast : WindowEdge.North;
        if (bottom) return left ? WindowEdge.SouthWest : right ? WindowEdge.SouthEast : WindowEdge.South;
        return left ? WindowEdge.West : right ? WindowEdge.East : null;
    }
    internal static bool AllowsPointer(PointerType type, bool left, bool right, bool eraser, bool primary) => type switch
    {
        PointerType.Mouse => left,
        PointerType.Pen => !right && !eraser,
        PointerType.Touch => primary,
        _ => false
    };
    internal static bool SupportsHoverCursor(PointerType type) => type is PointerType.Mouse or PointerType.Pen;
    internal static StandardCursorType? CursorKindFor(WindowEdge? edge) => edge switch
    {
        WindowEdge.North or WindowEdge.South => StandardCursorType.SizeNorthSouth,
        WindowEdge.East or WindowEdge.West => StandardCursorType.SizeWestEast,
        WindowEdge.NorthWest => StandardCursorType.TopLeftCorner,
        WindowEdge.NorthEast => StandardCursorType.TopRightCorner,
        WindowEdge.SouthWest => StandardCursorType.BottomLeftCorner,
        WindowEdge.SouthEast => StandardCursorType.BottomRightCorner,
        _ => null
    };
    internal static Rect Resize(Rect start, Vector delta, WindowEdge edge, Size minimum, Size maximum)
    {
        var left = edge is WindowEdge.West or WindowEdge.NorthWest or WindowEdge.SouthWest;
        var top = edge is WindowEdge.North or WindowEdge.NorthWest or WindowEdge.NorthEast;
        var horizontal = left || edge is WindowEdge.East or WindowEdge.NorthEast or WindowEdge.SouthEast;
        var vertical = top || edge is WindowEdge.South or WindowEdge.SouthWest or WindowEdge.SouthEast;
        var width = horizontal ? Math.Clamp(start.Width + (left ? -delta.X : delta.X), minimum.Width, maximum.Width) : start.Width;
        var height = vertical ? Math.Clamp(start.Height + (top ? -delta.Y : delta.Y), minimum.Height, maximum.Height) : start.Height;
        return new Rect(left ? start.Right - width : start.X, top ? start.Bottom - height : start.Y, width, height);
    }
    internal static void FitToWorkArea(Window window, Size? requestedMinimum = null, Size? requestedMaximum = null)
    {
        try
        {
            var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
            if (screen is null) return;
            var scaling = window.RenderScaling;
            var area = screen.WorkingArea;
            var availableWidth = Math.Max(1, area.Width / scaling - 16);
            var availableHeight = Math.Max(1, area.Height / scaling - 16);
            var minimum = requestedMinimum ?? new Size(window.MinWidth, window.MinHeight);
            var maximum = requestedMaximum ?? new Size(window.MaxWidth, window.MaxHeight);
            window.MinWidth = Math.Min(minimum.Width, availableWidth);
            window.MinHeight = Math.Min(minimum.Height, availableHeight);
            if (window.WindowState != WindowState.Normal) { window.MaxWidth = maximum.Width; window.MaxHeight = maximum.Height; return; }
            window.MaxHeight = Math.Min(maximum.Height, availableHeight);
            window.MaxWidth = Math.Min(maximum.Width, availableWidth);
            if (double.IsFinite(window.Width)) window.Width = Math.Min(window.Width, availableWidth);
            if (double.IsFinite(window.Height)) window.Height = Math.Min(window.Height, availableHeight);
            var width = double.IsFinite(window.Width) ? window.Width : window.Bounds.Width;
            var height = double.IsFinite(window.Height) ? window.Height : window.Bounds.Height;
            var x = Math.Clamp(window.Position.X, area.X, Math.Max(area.X, area.Right - (int)(width * scaling)));
            var y = Math.Clamp(window.Position.Y, area.Y, Math.Max(area.Y, area.Bottom - (int)(height * scaling)));
            window.Position = new PixelPoint(x, y);
        }
        catch (ObjectDisposedException) { }
    }
    private sealed class Interaction
    {
        private readonly Window window;
        private IPointer? pointer;
        private IInputElement? captureTarget;
        private PixelPoint origin;
        private Rect start;
        private WindowEdge? edge;
        private readonly Size minimum;
        private readonly Size maximum;
        private Size? restoreSize;
        private PixelPoint restorePosition;
        private bool restoring;
        private static readonly Cursor VerticalCursor = new(StandardCursorType.SizeNorthSouth);
        private static readonly Cursor HorizontalCursor = new(StandardCursorType.SizeWestEast);
        private static readonly Cursor NorthWestCursor = new(StandardCursorType.TopLeftCorner);
        private static readonly Cursor NorthEastCursor = new(StandardCursorType.TopRightCorner);
        private static readonly Cursor SouthWestCursor = new(StandardCursorType.BottomLeftCorner);
        private static readonly Cursor SouthEastCursor = new(StandardCursorType.BottomRightCorner);
        public Interaction(Window window)
        {
            this.window = window;
            minimum = new Size(window.MinWidth, window.MinHeight);
            maximum = new Size(window.MaxWidth, window.MaxHeight);
            window.AddHandler(InputElement.PointerPressedEvent, Pressed, RoutingStrategies.Tunnel, true);
            window.AddHandler(InputElement.PointerMovedEvent, Moved, RoutingStrategies.Tunnel, true);
            window.AddHandler(InputElement.PointerReleasedEvent, Released, RoutingStrategies.Tunnel, true);
            window.AddHandler(InputElement.PointerCaptureLostEvent, new EventHandler<PointerCaptureLostEventArgs>((_, _) => { pointer = null; captureTarget = null; }), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
            window.Opened += (_, _) => { Fit(); AddWindowChrome(); window.Screens.Changed += ScreensChanged; };
            window.Closed += (_, _) => window.Screens.Changed -= ScreensChanged;
            window.ScalingChanged += (_, _) => Fit();
        }
        internal void ToggleMaximize()
        {
            if (restoring) return;
            if (window.WindowState != WindowState.Maximized)
            {
                restoreSize = window.Bounds.Size; restorePosition = window.Position;
                window.MaxWidth = maximum.Width; window.MaxHeight = maximum.Height;
                window.WindowState = WindowState.Maximized;
                return;
            }
            var size = restoreSize;
            restoring = true;
            window.WindowState = WindowState.Normal;
            void Restore()
            {
                if (window.WindowState != WindowState.Normal || size is null) return;
                window.Width = size.Value.Width; window.Height = size.Value.Height; window.Position = restorePosition;
            }
            Restore();
            Dispatcher.UIThread.Post(() => { Restore(); Fit(); restoring = false; }, DispatcherPriority.Loaded);
        }
        private void Fit() => FitToWorkArea(window, minimum, maximum);
        private void ScreensChanged(object? sender, EventArgs e) => Fit();
        private void AddWindowChrome()
        {
            if (window.Content is not Control content) return;
            window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
            window.Background = Brushes.Transparent;
            window.Content = null;
            var layout = new Grid(); layout.Children.Add(content);
            var grip = new Border { Width = 28, Height = 28, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom, Background = Brushes.Transparent, IsHitTestVisible = false,
                Child = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M10,22 L22,10 M16,22 L22,16"), Stroke = Brush.Parse("#73958E"), StrokeThickness = 1.4 } };
            if (window.CanResize) layout.Children.Add(grip);
            var frame = new Border { Name = "WindowFrame", BorderThickness = new Thickness(1), Child = layout };
            frame.Bind(Border.BackgroundProperty, frame.GetResourceObservable("WindowBrush"));
            frame.Bind(Border.BorderBrushProperty, frame.GetResourceObservable("AccentBrush"));
            void UpdateCorners()
            {
                var radius = 0;
                frame.CornerRadius = new CornerRadius(radius);
                layout.Clip = new RectangleGeometry { Rect = new Rect(layout.Bounds.Size), RadiusX = radius, RadiusY = radius };
                grip.IsVisible = window.WindowState == WindowState.Normal;
            }
            layout.SizeChanged += (_, _) => UpdateCorners();
            window.PropertyChanged += (_, e) => { if (e.Property == Window.WindowStateProperty) UpdateCorners(); };
            window.Content = frame; UpdateCorners();
        }
        private bool Allowed(PointerPressedEventArgs e)
        {
            var properties = e.GetCurrentPoint(window).Properties;
            return BorderlessFrame.AllowsPointer(e.Pointer.Type, properties.IsLeftButtonPressed, properties.IsRightButtonPressed, properties.IsEraser, e.Pointer.IsPrimary);
        }
        public void BeginMove(PointerPressedEventArgs e, IInputElement? capture = null)
        {
            if (!Allowed(e)) return;
            if (e.Pointer.Type == PointerType.Mouse) { window.BeginMoveDrag(e); return; }
            if (window.WindowState == WindowState.Maximized) return;
            Start(e, null, capture);
        }
        private void Pressed(object? sender, PointerPressedEventArgs e)
        {
            if (!Allowed(e) || !window.CanResize || window.WindowState != WindowState.Normal) return;
            var hit = HitTest(window.Bounds.Size, e.GetPosition(window), e.Pointer.Type);
            if (hit is null) return;
            if (e.Pointer.Type == PointerType.Mouse) window.BeginResizeDrag(hit.Value, e);
            else Start(e, hit, window.Content as IInputElement ?? window);
            e.Handled = true;
        }
        private void Start(PointerPressedEventArgs e, WindowEdge? resizeEdge, IInputElement? capture = null)
        {
            pointer = e.Pointer; origin = window.PointToScreen(e.GetPosition(window));
            start = new Rect(window.Position.X / window.RenderScaling, window.Position.Y / window.RenderScaling, window.Bounds.Width, window.Bounds.Height);
            edge = resizeEdge; captureTarget = capture ?? window; e.Pointer.Capture(captureTarget); e.Handled = true;
        }
        private void Moved(object? sender, PointerEventArgs e)
        {
            if (pointer is not null && e.Pointer == pointer)
            {
                var current = window.PointToScreen(e.GetPosition(window));
                var delta = new Vector((current.X - origin.X) / window.RenderScaling, (current.Y - origin.Y) / window.RenderScaling);
                var result = edge is {} resizeEdge ? Resize(start, delta, resizeEdge, new Size(window.MinWidth, window.MinHeight), new Size(window.MaxWidth, window.MaxHeight)) : start.Translate(delta);
                window.Position = new PixelPoint((int)Math.Round(result.X * window.RenderScaling), (int)Math.Round(result.Y * window.RenderScaling));
                if (edge is not null) { window.Width = result.Width; window.Height = result.Height; window.Cursor = CursorFor(edge); }
                e.Handled = true; return;
            }
            UpdateHoverCursor(e.Pointer.Type, e.GetPosition(window));
        }
        private void Released(object? sender, PointerReleasedEventArgs e)
        {
            if (pointer != e.Pointer) return;
            var type = e.Pointer.Type; var position = e.GetPosition(window);
            pointer = null; captureTarget = null; e.Pointer.Capture(null); e.Handled = true;
            UpdateHoverCursor(type, position);
        }
        private void UpdateHoverCursor(PointerType type, Point position)
        {
            if (!SupportsHoverCursor(type)) return;
            window.Cursor = window.CanResize && window.WindowState == WindowState.Normal
                ? CursorFor(HitTest(window.Bounds.Size, position, type)) : null;
        }
        private static Cursor? CursorFor(WindowEdge? edge) => CursorKindFor(edge) switch
        {
            StandardCursorType.SizeNorthSouth => VerticalCursor,
            StandardCursorType.SizeWestEast => HorizontalCursor,
            StandardCursorType.TopLeftCorner => NorthWestCursor,
            StandardCursorType.TopRightCorner => NorthEastCursor,
            StandardCursorType.BottomLeftCorner => SouthWestCursor,
            StandardCursorType.BottomRightCorner => SouthEastCursor,
            _ => null
        };
    }
}
