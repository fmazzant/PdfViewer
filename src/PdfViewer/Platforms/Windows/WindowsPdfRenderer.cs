using System.Runtime.InteropServices;
using Microsoft.Maui.Graphics.Platform;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
using Size = Microsoft.Maui.Graphics.Size;
using WinPdfDocument = Windows.Data.Pdf.PdfDocument;

namespace Mafesoft.Maui.PdfViewer.Platforms;

/// <summary>
/// Renderer built on <c>Windows.Data.Pdf</c>: native, no extra dependency.
/// </summary>
/// <remarks>
/// The document is read from a stream on the local file, so it also works in unpackaged apps, which have no
/// access to <c>StorageFile</c> brokering; passwords are supported. A page is rendered to a PNG in memory at the
/// requested width and decoded by Win2D, as Microsoft.Maui.Graphics draws on Windows. <c>Windows.Data.Pdf</c> does
/// not expose the text, so search on Windows needs an alternative renderer.
/// </remarks>
internal sealed class WindowsPdfRenderer : IPdfPageRenderer
{
    // HRESULT_FROM_WIN32(ERROR_WRONG_PASSWORD) and HRESULT_FROM_WIN32(ERROR_INVALID_PASSWORD)
    private const int WrongPassword = unchecked((int)0x8007052B);
    private const int InvalidPassword = unchecked((int)0x80070056);

    private FileStream? _file;
    private IRandomAccessStream? _stream;
    private WinPdfDocument? _document;
    private Size[] _pageSizes = [];

    public async ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localPath);
        cancellationToken.ThrowIfCancellationRequested();
        Close();

        try
        {
            _file = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new PdfLoadException(PdfLoadFailedReason.NotFound, $"The file '{localPath}' does not exist.", exception);
        }

        try
        {
            _stream = _file.AsRandomAccessStream();
            _document = password is null
                ? await WinPdfDocument.LoadFromStreamAsync(_stream).AsTask(cancellationToken).ConfigureAwait(false)
                : await WinPdfDocument.LoadFromStreamAsync(_stream, password).AsTask(cancellationToken).ConfigureAwait(false);

            var sizes = new Size[(int)_document.PageCount];
            for (var index = 0; index < sizes.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var page = _document.GetPage((uint)index);

                // In device-independent pixels at 96 dpi, the rotation applied: the viewer counts in points.
                sizes[index] = new Size(page.Size.Width * 72 / 96, page.Size.Height * 72 / 96);
            }

            _pageSizes = sizes;
            return new PdfDocumentInfo(sizes.Length);
        }
        catch (Exception exception) when (exception.HResult is WrongPassword or InvalidPassword)
        {
            Close();
            throw new PdfLoadException(
                PdfLoadFailedReason.WrongPassword,
                password is null ? "The document is protected by a password." : "The password is wrong.",
                exception);
        }
        catch (Exception exception) when (exception is COMException or ArgumentException or InvalidCastException)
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

    public async ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
    {
        var document = _document ?? throw new InvalidOperationException("No document is open: call OpenAsync first.");
        var size = GetPageSize(pageIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);
        cancellationToken.ThrowIfCancellationRequested();

        var heightPx = Math.Max(1, (int)Math.Round(widthPx * size.Height / size.Width));
        using var page = document.GetPage((uint)pageIndex);
        using var output = new InMemoryRandomAccessStream();
        var options = new PdfPageRenderOptions
        {
            DestinationWidth = (uint)widthPx,
            DestinationHeight = (uint)heightPx,
            BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255),
        };

        await page.RenderToStreamAsync(output, options).AsTask(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        output.Seek(0);
        using var png = output.AsStreamForRead();
        return new PdfPageImage(pageIndex, PlatformImage.FromStream(png));
    }

    public ValueTask DisposeAsync()
    {
        Close();
        return default;
    }

    private void Close()
    {
        // PdfDocument has no Close: it lets go of the stream when it is collected, and the stream is closed here.
        _document = null;
        _stream?.Dispose();
        _stream = null;
        _file?.Dispose();
        _file = null;
        _pageSizes = [];
    }
}
