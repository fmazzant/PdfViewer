using System.Collections.Concurrent;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace PdfViewer.Tests;

/// <summary>An image that only knows its size and whether it was disposed.</summary>
internal sealed class TestImage(float width, float height) : IImage
{
    public bool IsDisposed { get; private set; }

    public float Width { get; } = width;

    public float Height { get; } = height;

    public ImageFormat Format => ImageFormat.Png;

    public void Dispose() => IsDisposed = true;

    public IImage Downsize(float maxWidthOrHeight, bool disposeOriginal = false) => throw new NotSupportedException();

    public IImage Downsize(float maxWidth, float maxHeight, bool disposeOriginal = false) => throw new NotSupportedException();

    public IImage Resize(float width, float height, ResizeMode resizeMode = ResizeMode.Fit, bool disposeOriginal = false) => throw new NotSupportedException();

    public void Save(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

    public Task SaveAsync(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

    public IImage ToPlatformImage() => this;

    public void Draw(ICanvas canvas, RectF dirtyRect) => throw new NotSupportedException();
}

/// <summary>
/// A renderer of A4 pages whose renders wait until the test releases them, so a test decides when each image arrives.
/// </summary>
internal sealed class GatedRenderer(int pageCount = 10) : IPdfPageRenderer
{
    private static readonly Size A4 = new(595, 842);

    private readonly ConcurrentDictionary<(int Page, int Width), TaskCompletionSource> _gates = new();

    /// <summary>When false, every render completes at once.</summary>
    public bool Gated { get; init; } = true;

    public int? FailingPage { get; init; }

    /// <summary>When true, a gated render waits for its release even if it was cancelled, as a slow engine would.</summary>
    public bool IgnoreCancellation { get; init; }

    /// <summary>The renders started, in order.</summary>
    public ConcurrentQueue<(int Page, int Width)> Started { get; } = new();

    public ConcurrentQueue<(PdfPageImage Image, int Width)> Images { get; } = new();

    public bool IsDisposed { get; private set; }

    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
        => ValueTask.FromResult(new PdfDocumentInfo(pageCount));

    public Size GetPageSize(int pageIndex) => A4;

    public async ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
    {
        Started.Enqueue((pageIndex, widthPx));
        if (Gated)
        {
            var gate = Gate(pageIndex, widthPx).Task;
            await (IgnoreCancellation ? gate : gate.WaitAsync(cancellationToken));
        }

        if (pageIndex == FailingPage)
        {
            throw new InvalidDataException("A damaged page.");
        }

        var image = new PdfPageImage(pageIndex, new TestImage(widthPx, (float)Math.Round(widthPx * A4.Height / A4.Width)));
        Images.Enqueue((image, widthPx));
        return image;
    }

    /// <summary>Lets the render of a page at a width complete, now or when it starts.</summary>
    public void Release(int pageIndex, int widthPx) => Gate(pageIndex, widthPx).TrySetResult();

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return default;
    }

    private TaskCompletionSource Gate(int pageIndex, int widthPx)
        => _gates.GetOrAdd((pageIndex, widthPx), _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}

internal static class Eventually
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static async Task TrueAsync(Func<bool> condition, string because = "The condition was not met in time.")
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, because);
            await Task.Delay(5);
        }
    }

    /// <summary>Waits a little and checks that the condition still holds, for things that must not happen.</summary>
    public static async Task StillAsync(Func<bool> condition)
    {
        await Task.Delay(50);
        Assert.True(condition());
    }
}
