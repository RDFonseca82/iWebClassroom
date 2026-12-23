using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using IWebClassroom.Agent.Localization;

namespace IWebClassroom.Agent.Services;

public sealed class ScreenCaptureService : IAsyncDisposable
{
    private CancellationTokenSource? _captureCancellation;
    private Task? _captureTask;

    public bool IsRunning => _captureTask is { IsCompleted: false };

    public void Start(int displayIndex, Func<byte[], CancellationToken, Task> publishFrame,
        int maxWidth = 1920, int maxHeight = 1080, int quality = 90, int intervalMilliseconds = 170)
    {
        if (IsRunning)
        {
            return;
        }

        _captureCancellation = new CancellationTokenSource();
        _captureTask = CaptureLoopAsync(displayIndex, publishFrame, _captureCancellation.Token,
            maxWidth, maxHeight, quality, intervalMilliseconds);
    }

    public async Task StopAsync()
    {
        if (_captureCancellation is null || _captureTask is null)
        {
            return;
        }

        await _captureCancellation.CancelAsync();
        try
        {
            await _captureTask;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            // The connection or sharing authorization may end before the local capture.
            // Clear the state so a later command can start capture again.
        }
        finally
        {
            _captureCancellation.Dispose();
            _captureCancellation = null;
            _captureTask = null;
        }
    }

    private static async Task CaptureLoopAsync(int displayIndex, Func<byte[], CancellationToken, Task> publishFrame,
        CancellationToken cancellationToken, int maxWidth, int maxHeight, int quality, int intervalMilliseconds)
    {
        byte[]? previousFrame = null;
        var lastPublishedUtc = DateTimeOffset.MinValue;
        Task? pendingPublish = null;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(Math.Max(50, intervalMilliseconds)));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (pendingPublish is { IsCompleted: false })
            {
                continue;
            }
            if (pendingPublish is not null)
            {
                await pendingPublish;
                pendingPublish = null;
            }
            var frame = CaptureJpeg(displayIndex, maxWidth, maxHeight, quality);
            var unchanged = previousFrame is not null && previousFrame.AsSpan().SequenceEqual(frame);
            if (unchanged && DateTimeOffset.UtcNow - lastPublishedUtc < TimeSpan.FromSeconds(5))
            {
                continue;
            }
            previousFrame = frame;
            pendingPublish = publishFrame(frame, cancellationToken);
            lastPublishedUtc = DateTimeOffset.UtcNow;
        }
        if (pendingPublish is not null)
        {
            await pendingPublish;
        }
    }

    private static byte[] CaptureJpeg(int displayIndex, int maxWidth, int maxHeight, int quality)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var selected = screens[Math.Clamp(displayIndex, 0, Math.Max(0, screens.Length - 1))];
        var left = selected.Bounds.Left;
        var top = selected.Bounds.Top;
        var width = selected.Bounds.Width;
        var height = selected.Bounds.Height;
        var screenDc = GetDC(IntPtr.Zero);
        var memoryDc = CreateCompatibleDC(screenDc);
        var bitmap = CreateCompatibleBitmap(screenDc, width, height);
        var previous = SelectObject(memoryDc, bitmap);

        try
        {
            if (!BitBlt(memoryDc, 0, 0, width, height, screenDc, left, top, 0x00CC0020 | 0x40000000))
            {
                throw new InvalidOperationException(AgentStrings.ScreenCaptureFailed);
            }

            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            BitmapSource output = source;
            if (source.PixelWidth > maxWidth || source.PixelHeight > maxHeight)
            {
                var scale = Math.Min((double)maxWidth / source.PixelWidth, (double)maxHeight / source.PixelHeight);
                var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
                transformed.Freeze();
                output = transformed;
            }

            // Reserve room for Base64 and SignalR metadata in the 2 MB envelope.
            for (var level = Math.Clamp(quality, 20, 95); ; level = Math.Max(20, level - 10))
            {
                var encoder = new JpegBitmapEncoder { QualityLevel = level };
                encoder.Frames.Add(BitmapFrame.Create(output));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                if (stream.Length <= 1_350_000 || level == 20)
                {
                    return stream.ToArray();
                }
            }
        }
        finally
        {
            SelectObject(memoryDc, previous);
            DeleteObject(bitmap);
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr deviceContext, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr deviceContext, IntPtr graphicsObject);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr graphicsObject);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr destination, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, int operation);

}
