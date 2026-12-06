using System.Diagnostics;

namespace Mafesoft.Maui.PdfViewer.Rendering;

/// <summary>A page the viewer wants an image of, at a width in pixels.</summary>
internal readonly record struct PageRequest(int PageIndex, int WidthPx, RenderPriority Priority);

/// <summary>
/// The images of the pages around the visible window: the visible pages and their neighbors. Each call to
/// <see cref="Update"/> says which pages are wanted and at which width; pages that are no longer wanted are
/// cancelled and their images disposed, pages whose width changed are rendered again while the old image stays
/// on screen, scaled, until the new one arrives.
/// </summary>
/// <remarks>
/// Images arrive on the render worker and are handed over through <c>post</c>, which the viewer points at its
/// dispatcher: an image is replaced or disposed only on the UI thread, never while a frame is being drawn.
/// A page that fails to render is not asked for again at the same width; it stays a placeholder.
/// </remarks>
internal sealed class PageImageSet : IDisposable
{
    private readonly RenderScheduler _scheduler;
    private readonly Action<Action> _post;
    private readonly Dictionary<int, Entry> _entries = [];
    private readonly Lock _lock = new();
    private bool _disposed;

    /// <param name="scheduler">The render queue of the open document.</param>
    /// <param name="post">Runs an action on the UI thread.</param>
    public PageImageSet(RenderScheduler scheduler, Action<Action> post)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(post);
        _scheduler = scheduler;
        _post = post;
    }

    /// <summary>Raised through <c>post</c> when the image of a page arrives: the viewer draws again.</summary>
    public event EventHandler? ImageArrived;

    /// <summary>The requests not answered yet.</summary>
    internal int PendingCount
    {
        get
        {
            lock (_lock)
            {
                return _entries.Values.Count(entry => entry.Pending is not null);
            }
        }
    }

    /// <summary>The pages that have an entry, with or without an image.</summary>
    internal IReadOnlyCollection<int> Pages
    {
        get
        {
            lock (_lock)
            {
                return [.. _entries.Keys];
            }
        }
    }

    /// <summary>The best image of a page so far, possibly at another width; <see langword="null"/> if none arrived.</summary>
    public PdfPageImage? Get(int pageIndex)
    {
        lock (_lock)
        {
            return _entries.TryGetValue(pageIndex, out var entry) ? entry.Image : null;
        }
    }

    /// <summary>Asks for the wanted pages and lets go of the others.</summary>
    public void Update(IReadOnlyList<PageRequest> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        List<PdfPageImage> dropped = [];

        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            var keep = wanted.Select(request => request.PageIndex).ToHashSet();
            foreach (var (pageIndex, entry) in _entries.ToArray())
            {
                if (!keep.Contains(pageIndex))
                {
                    entry.Cancel();
                    if (entry.Image is { } image)
                    {
                        dropped.Add(image);
                    }

                    _entries.Remove(pageIndex);
                }
            }

            foreach (var request in wanted)
            {
                if (!_entries.TryGetValue(request.PageIndex, out var entry))
                {
                    entry = new Entry();
                    _entries.Add(request.PageIndex, entry);
                }

                if (entry.ImageWidth == request.WidthPx || entry.FailedWidth == request.WidthPx)
                {
                    // Already there, or known to fail: a request for another width is no longer needed.
                    entry.Cancel();
                    continue;
                }

                if (entry.Pending is not null && entry.PendingWidth == request.WidthPx && entry.PendingPriority <= request.Priority)
                {
                    continue;
                }

                // A new width, or a neighbor that became visible and goes up the queue.
                entry.Cancel();
                Start(request, entry);
            }
        }

        foreach (var image in dropped)
        {
            image.Dispose();
        }
    }

    /// <summary>Cancels every request and disposes every image.</summary>
    public void Dispose()
    {
        List<PdfPageImage> images = [];
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var entry in _entries.Values)
            {
                entry.Cancel();
                if (entry.Image is { } image)
                {
                    images.Add(image);
                }
            }

            _entries.Clear();
        }

        foreach (var image in images)
        {
            image.Dispose();
        }
    }

    // Called under the lock.
    private void Start(PageRequest request, Entry entry)
    {
        var cancellation = new CancellationTokenSource();
        Task<PdfPageImage> task;
        try
        {
            task = _scheduler.RenderAsync(request.PageIndex, request.WidthPx, request.Priority, cancellation.Token);
        }
        catch (ObjectDisposedException)
        {
            // The document is closing: the viewer disposes this set next.
            cancellation.Dispose();
            return;
        }

        entry.Pending = cancellation;
        entry.PendingWidth = request.WidthPx;
        entry.PendingPriority = request.Priority;
        _ = CompleteAsync(request, entry, cancellation, task);
    }

    private async Task CompleteAsync(PageRequest request, Entry entry, CancellationTokenSource cancellation, Task<PdfPageImage> task)
    {
        PdfPageImage? image = null;
        Exception? error = null;
        try
        {
            image = await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Scrolled away, or asked again at another width.
        }
        catch (ObjectDisposedException)
        {
            // The document was closed.
        }
        catch (Exception exception)
        {
            error = exception;
        }

        try
        {
            _post(() => Accept(request, entry, cancellation, image, error));
        }
        catch (Exception exception)
        {
            // No dispatcher any more: the app is going away.
            Trace.TraceWarning($"PdfViewer: an image of page {request.PageIndex + 1} arrived after the viewer closed: {exception.Message}");
            image?.Dispose();
        }
    }

    private void Accept(PageRequest request, Entry entry, CancellationTokenSource cancellation, PdfPageImage? image, Exception? error)
    {
        var discard = image;
        var arrived = false;

        lock (_lock)
        {
            var current = !_disposed
                && ReferenceEquals(entry.Pending, cancellation)
                && _entries.TryGetValue(request.PageIndex, out var owner)
                && ReferenceEquals(owner, entry);

            if (current)
            {
                entry.Pending = null;
                if (image is not null)
                {
                    discard = entry.Image;
                    entry.Image = image;
                    entry.ImageWidth = request.WidthPx;
                    arrived = true;
                }
                else if (error is not null)
                {
                    entry.FailedWidth = request.WidthPx;
                    Trace.TraceError($"PdfViewer: page {request.PageIndex + 1} cannot be rendered: {error}");
                }
            }
        }

        // Nobody else holds it: it was taken out of the entry, here or when it was cancelled.
        cancellation.Dispose();
        discard?.Dispose();

        if (arrived)
        {
            ImageArrived?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class Entry
    {
        public PdfPageImage? Image { get; set; }

        public int ImageWidth { get; set; }

        public int FailedWidth { get; set; }

        public CancellationTokenSource? Pending { get; set; }

        public int PendingWidth { get; set; }

        public RenderPriority PendingPriority { get; set; }

        // Called under the lock; Accept disposes the source.
        public void Cancel()
        {
            if (Pending is { } pending)
            {
                Pending = null;
                pending.Cancel();
            }
        }
    }
}
