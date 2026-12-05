namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Turns a page into an image. The only contract implemented per platform: everything else in the viewer is
/// shared MAUI code. Replace the built-in renderer with <see cref="PdfViewerOptions.UseRenderer{TRenderer}"/>.
/// </summary>
/// <remarks>
/// The viewer serializes the calls for one document on a single worker, so implementations do not need to be
/// thread-safe (the Android renderer, for example, keeps one page open at a time).
/// </remarks>
public interface IPdfPageRenderer : IAsyncDisposable
{
    /// <summary>Opens a local file.</summary>
    /// <param name="localPath">A local, seekable file, as produced by the source resolvers.</param>
    /// <param name="password">The password, or <see langword="null"/> for unprotected documents.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken);

    /// <summary>The size of a page, in PDF points (1/72 inch).</summary>
    /// <param name="pageIndex">The page, starting from 0.</param>
    Size GetPageSize(int pageIndex);

    /// <summary>Renders a page at the given width in pixels, keeping its aspect ratio.</summary>
    /// <param name="pageIndex">The page, starting from 0.</param>
    /// <param name="widthPx">The width of the image, in pixels.</param>
    /// <param name="cancellationToken">Cancels the rendering, e.g. when the page scrolls out of view.</param>
    ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken);
}
