using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using Microsoft.Maui.Graphics.Platform;
using Size = Microsoft.Maui.Graphics.Size;

namespace Mafesoft.Maui.PdfViewer.Platforms;

/// <summary>
/// Renderer built on <c>android.graphics.pdf.PdfRenderer</c>: native, no extra dependency.
/// </summary>
/// <remarks>
/// The system renderer needs a seekable file, keeps one page open at a time and is not thread-safe: the viewer
/// serializes the calls on one worker per document. Before Android 15 it cannot open password-protected documents
/// (reported as <see cref="PdfLoadFailedReason.NotSupported"/>); from Android 15 the password goes in its
/// <c>LoadParams</c>.
/// </remarks>
internal sealed class AndroidPdfRenderer : IPdfPageRenderer
{
    private ParcelFileDescriptor? _file;
    private PdfRenderer? _renderer;
    private Size[] _pageSizes = [];

    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localPath);
        cancellationToken.ThrowIfCancellationRequested();
        Close();

        try
        {
            _file = ParcelFileDescriptor.Open(new Java.IO.File(localPath), ParcelFileMode.ReadOnly)
                ?? throw new PdfLoadException(PdfLoadFailedReason.NotFound, $"The file '{localPath}' cannot be opened.");
        }
        catch (Java.IO.FileNotFoundException exception)
        {
            throw new PdfLoadException(PdfLoadFailedReason.NotFound, $"The file '{localPath}' does not exist.", exception);
        }

        try
        {
            _renderer = CreateRenderer(_file, password);

            // Only the sizes are read here: the layout of the whole document, without rendering any page.
            var sizes = new Size[_renderer.PageCount];
            for (var index = 0; index < sizes.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var page = _renderer.OpenPage(index);
                sizes[index] = new Size(page.Width, page.Height);   // in points: PdfRenderer measures at 72 dpi
                page.Close();
            }

            _pageSizes = sizes;

            // PdfRenderer does not read the metadata of the document (title, author).
            return ValueTask.FromResult(new PdfDocumentInfo(sizes.Length));
        }
        catch (Java.Lang.SecurityException exception)
        {
            Close();
            throw OperatingSystem.IsAndroidVersionAtLeast(35)
                ? new PdfLoadException(
                    PdfLoadFailedReason.WrongPassword,
                    password is null ? "The document is protected by a password." : "The password is wrong.",
                    exception)
                : new PdfLoadException(
                    PdfLoadFailedReason.NotSupported,
                    "The document is protected by a password: Android opens protected documents from Android 15.",
                    exception);
        }
        catch (Java.IO.IOException exception)
        {
            Close();
            throw new PdfLoadException(PdfLoadFailedReason.Corrupted, "The file is not a valid PDF, or it is damaged.", exception);
        }
        catch
        {
            Close();
            throw;
        }
    }

    public Size GetPageSize(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, _pageSizes.Length);
        return _pageSizes[pageIndex];
    }

    public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
    {
        var renderer = _renderer ?? throw new InvalidOperationException("No document is open: call OpenAsync first.");
        var size = GetPageSize(pageIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);
        cancellationToken.ThrowIfCancellationRequested();

        var heightPx = Math.Max(1, (int)Math.Round(widthPx * size.Height / size.Width));
        var bitmap = Bitmap.CreateBitmap(widthPx, heightPx, Bitmap.Config.Argb8888!)
            ?? throw new OutOfMemoryException($"A bitmap of {widthPx}x{heightPx} pixels cannot be created.");
        try
        {
            // PdfRenderer draws only the content: the paper is transparent unless it is painted first.
            bitmap.EraseColor(Android.Graphics.Color.White);
            using (var page = renderer.OpenPage(pageIndex))
            {
                // No matrix: the page is scaled to fill the bitmap, which has its aspect ratio.
                page.Render(bitmap, null, null, PdfRenderMode.ForDisplay);
                page.Close();
            }

            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new PdfPageImage(pageIndex, new PlatformImage(bitmap)));
        }
        catch
        {
            bitmap.Recycle();
            bitmap.Dispose();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        Close();
        return default;
    }

    private static PdfRenderer CreateRenderer(ParcelFileDescriptor file, string? password)
    {
        if (password is not null && OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            var parameters = new LoadParams.Builder().SetPassword(password).Build();
            return new PdfRenderer(file, parameters);
        }

        return new PdfRenderer(file);
    }

    private void Close()
    {
        _pageSizes = [];
        _renderer?.Close();
        _renderer?.Dispose();
        _renderer = null;
        _file?.Close();
        _file?.Dispose();
        _file = null;
    }
}
