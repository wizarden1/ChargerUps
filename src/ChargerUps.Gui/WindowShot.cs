using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ChargerUps.Gui;

/// <summary>A picture of a window as it is on screen.</summary>
internal static class WindowShot
{
    private static readonly TimeSpan LayoutDelay = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(3);

    /// <summary>True when the window went idle; false means something keeps the dispatcher busy (a layout loop, say).</summary>
    public static async Task<bool> SettleAsync(FrameworkElement element)
    {
        element.UpdateLayout();
        await Task.Delay(LayoutDelay);
        var idle = element.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;
        return await Task.WhenAny(idle, Task.Delay(IdleTimeout)) == idle;
    }

    public static void Save(FrameworkElement element, string path)
    {
        var dpi = VisualTreeHelper.GetDpi(element);
        var (width, height) = (
            (int)Math.Ceiling(element.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(element.ActualHeight * dpi.DpiScaleY)
        );
        var bitmap = new RenderTargetBitmap(
            width,
            height,
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32
        );
        bitmap.Render(Background(element));
        bitmap.Render(element);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        png.Save(file);
    }

    // The window background is not part of its content: painted first, the picture is not transparent
    private static DrawingVisual Background(FrameworkElement element)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(
                SystemColors.ControlBrush,
                null,
                new Rect(0, 0, element.ActualWidth, element.ActualHeight)
            );
        }
        return visual;
    }
}
