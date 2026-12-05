using IImage = Microsoft.Maui.Graphics.IImage;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>The image of a rendered page. The viewer disposes it when it leaves the cache.</summary>
/// <param name="PageIndex">The page, starting from 0.</param>
/// <param name="Image">The image, ready to draw on a canvas.</param>
public sealed record PdfPageImage(int PageIndex, IImage Image) : IDisposable
{
    /// <summary>The width of the image, in pixels.</summary>
    public int Width => (int)Image.Width;

    /// <summary>The height of the image, in pixels.</summary>
    public int Height => (int)Image.Height;

    /// <summary>Memory used by the image, assuming 4 bytes per pixel; used by the cache's memory limit.</summary>
    public long ByteCount => 4L * Width * Height;

    /// <inheritdoc />
    public void Dispose() => Image.Dispose();
}
