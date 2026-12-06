using Mafesoft.Maui.PdfViewer.Caching;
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

    private DocumentSession(RenderScheduler scheduler, PdfDocumentInfo info, long cacheMemoryLimit)
    {
        _scheduler = scheduler;
        Info = info;
        PageSizes = scheduler.PageSizes ?? [];
        Cache = new PageCache(cacheMemoryLimit);
        MemoryPressure.Low += OnLowMemory;
    }

    public PdfDocumentInfo Info { get; }

    /// <summary>The size of every page, in PDF points.</summary>
    public IReadOnlyList<Size> PageSizes { get; }

    public RenderScheduler Scheduler => _scheduler;

    /// <summary>The images of this document's pages and thumbnails that left the window.</summary>
    public PageCache Cache { get; }

    /// <summary>Resolves the source, opens it and reads the page sizes.</summary>
    /// <param name="services">The services of the app, with what <c>UsePdfViewer()</c> registers.</param>
    /// <param name="source">The document.</param>
    /// <param name="askPassword">
    /// Asks for a password; <see langword="null"/> gives up. The argument is true when a password was already given.
    /// </param>
    /// <param name="progress">The share of the document downloaded or copied so far, from 0 to 1.</param>
    /// <param name="cancellationToken">Cancels the whole operation.</param>
    /// <exception cref="PdfLoadException">The document cannot be opened.</exception>
    public static async Task<DocumentSession> OpenAsync(
        IServiceProvider services,
        PdfSource source,
        Func<bool, Task<string?>> askPassword,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        var loader = services.GetService<DocumentLoader>()
            ?? throw new InvalidOperationException("The PDF viewer is not registered: call UsePdfViewer() in MauiProgram.CreateMauiApp.");
        var renderer = services.GetService<IPdfPageRenderer>()
            ?? throw new PdfLoadException(PdfLoadFailedReason.NotSupported, "There is no PDF renderer for this platform.");
        var options = services.GetService<PdfViewerOptions>();
        var maxRenderSize = options?.MaxRenderSize ?? 4096;
        var cacheMemoryLimit = options?.CacheMemoryLimit ?? PageCache.DefaultMemoryLimit();

        var scheduler = new RenderScheduler(renderer, maxRenderSize);
        try
        {
            var path = await loader.ResolveAsync(source, progress, cancellationToken).ConfigureAwait(true);

            string? password = null;
            var isRetry = false;
            while (true)
            {
                try
                {
                    var info = await scheduler.OpenAsync(path, password, cancellationToken).ConfigureAwait(true);
                    return new DocumentSession(scheduler, info, cacheMemoryLimit);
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

    public async ValueTask DisposeAsync()
    {
        MemoryPressure.Low -= OnLowMemory;
        await _scheduler.DisposeAsync().ConfigureAwait(false);
        Cache.Dispose();
    }

    private void OnLowMemory(object? sender, EventArgs e) => Cache.Clear();
}
