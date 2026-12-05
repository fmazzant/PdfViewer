namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Turns a source into a local, seekable file the renderer can open. Implement it for authenticated downloads,
/// files encrypted on the device or documents served by a company API, and register it with
/// <see cref="PdfViewerOptions.AddSourceResolver{TResolver}"/>.
/// </summary>
public interface IPdfSourceResolver
{
    /// <summary>Whether this resolver handles <paramref name="source"/>.</summary>
    bool CanResolve(PdfSource source);

    /// <summary>Returns the path of a local file with the document's content.</summary>
    /// <param name="source">The source to resolve.</param>
    /// <param name="progress">Download progress, from 0 to 1, when it is known.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    ValueTask<string> ResolveToLocalFileAsync(PdfSource source, IProgress<double>? progress, CancellationToken cancellationToken);
}
