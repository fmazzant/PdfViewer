using Mafesoft.Maui.PdfViewer.Rendering;
using Mafesoft.Maui.PdfViewer.Sources;
using Microsoft.Extensions.DependencyInjection;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// One open document: its scheduler (and so its renderer), its metadata and the size of its pages.
/// <see cref="OpenAsync"/> goes from a <see cref="PdfSource"/> to an open document, asking for the password when it
/// is needed; the viewer keeps one session at a time and disposes it when it closes the document.
/// </summary>
internal sealed class DocumentSession : IAsyncDisposable
{
    private readonly RenderScheduler _scheduler;

    private DocumentSession(RenderScheduler scheduler, PdfDocumentInfo info)
    {
        _scheduler = scheduler;
        Info = info;
        PageSizes = scheduler.PageSizes ?? [];
    }

    public PdfDocumentInfo Info { get; }

    /// <summary>The size of every page, in PDF points.</summary>
    public IReadOnlyList<Size> PageSizes { get; }

    public RenderScheduler Scheduler => _scheduler;

    /// <summary>Resolves the source, opens it and reads the page sizes.</summary>
    /// <param name="services">The services of the app, with what <c>UsePdfViewer()</c> registers.</param>
    /// <param name="source">The document.</param>
    /// <param name="askPassword">
    /// Asks for a password; <see langword="null"/> gives up. The argument is true when a password was already given.
    /// </param>
    /// <param name="cancellationToken">Cancels the whole operation.</param>
    /// <exception cref="PdfLoadException">The document cannot be opened.</exception>
    public static async Task<DocumentSession> OpenAsync(
        IServiceProvider services,
        PdfSource source,
        Func<bool, Task<string?>> askPassword,
        CancellationToken cancellationToken)
    {
        var loader = services.GetService<DocumentLoader>()
            ?? throw new InvalidOperationException("The PDF viewer is not registered: call UsePdfViewer() in MauiProgram.CreateMauiApp.");
        var renderer = services.GetService<IPdfPageRenderer>()
            ?? throw new PdfLoadException(PdfLoadFailedReason.NotSupported, "There is no PDF renderer for this platform.");
        var maxRenderSize = services.GetService<PdfViewerOptions>()?.MaxRenderSize ?? 4096;

        var scheduler = new RenderScheduler(renderer, maxRenderSize);
        try
        {
            var path = await loader.ResolveAsync(source, progress: null, cancellationToken).ConfigureAwait(true);

            string? password = null;
            var isRetry = false;
            while (true)
            {
                try
                {
                    var info = await scheduler.OpenAsync(path, password, cancellationToken).ConfigureAwait(true);
                    return new DocumentSession(scheduler, info);
                }
                catch (PdfLoadException exception) when (exception.Reason == PdfLoadFailedReason.WrongPassword)
                {
                    password = await askPassword(isRetry).ConfigureAwait(true);
                    if (password is null)
                    {
                        throw;
                    }

                    isRetry = true;
                }
                catch (Exception exception) when (exception is not (PdfLoadException or OperationCanceledException))
                {
                    throw new PdfLoadException(PdfLoadFailedReason.Corrupted, $"The document cannot be opened: {exception.Message}", exception);
                }
            }
        }
        catch
        {
            await scheduler.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public ValueTask DisposeAsync() => _scheduler.DisposeAsync();
}
