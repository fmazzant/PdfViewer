namespace Mafesoft.Maui.PdfViewer.Rendering;

/// <summary>Priority of a render request: lower values run first.</summary>
internal enum RenderPriority
{
    /// <summary>A page on screen.</summary>
    Visible = 0,

    /// <summary>A page next to the visible ones, rendered ahead of scrolling.</summary>
    Nearby = 1,

    /// <summary>A thumbnail.</summary>
    Thumbnail = 2,
}

/// <summary>
/// Priority queue in front of the renderer of one document: visible pages first, then their neighbors, then
/// thumbnails; requests of the same priority in the order they arrive. One worker runs the calls one at a time, so
/// the renderer never sees two at once (the Android renderer is not thread-safe).
/// </summary>
/// <remarks>
/// <para>
/// One scheduler per document: <see cref="OpenAsync"/> once, then <see cref="RenderAsync"/> as many times as needed,
/// then <see cref="DisposeAsync"/>, which also disposes the renderer.
/// </para>
/// <para>
/// A request whose token is cancelled while it waits, as for a page that scrolled away, is dropped without calling
/// the renderer; one cancelled while it runs gets the token in the renderer, and an image that arrives too late is
/// disposed. The width of an image is capped so that its longest side is at most <c>maxRenderSize</c> pixels.
/// </para>
/// </remarks>
internal sealed class RenderScheduler : IAsyncDisposable
{
    // Opening comes before every render.
    private const int OpenPriority = -1;

    private readonly IPdfPageRenderer _renderer;
    private readonly int _maxRenderSize;
    private readonly PriorityQueue<Request, (int Priority, long Sequence)> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly Lock _lock = new();
    private readonly Task _worker;
    private long _sequence;
    private bool _disposed;
    private volatile Size[]? _pageSizes;

    public RenderScheduler(IPdfPageRenderer renderer, int maxRenderSize = 4096)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxRenderSize);
        _renderer = renderer;
        _maxRenderSize = maxRenderSize;
        _worker = Task.Run(RunWorkerAsync);
    }

    public IPdfPageRenderer Renderer => _renderer;

    /// <summary>The size of every page, in PDF points, once the document is open; <see langword="null"/> before.</summary>
    public IReadOnlyList<Size>? PageSizes => _pageSizes;

    /// <summary>The requests waiting for the worker, cancelled ones included until the worker drops them.</summary>
    internal int QueuedCount
    {
        get
        {
            lock (_lock)
            {
                return _queue.Count;
            }
        }
    }

    /// <summary>
    /// Opens the document and reads the size of every page. After a failure, such as a wrong password, it can be
    /// called again; once it succeeded, the scheduler serves that document only.
    /// </summary>
    public Task<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localPath);
        if (_pageSizes is not null)
        {
            throw new InvalidOperationException("The document is already open: a scheduler serves one document.");
        }

        return Enqueue(new OpenRequest(this, localPath, password, cancellationToken), OpenPriority);
    }

    /// <summary>Renders a page at the given width, capped by the maximum render size.</summary>
    public Task<PdfPageImage> RenderAsync(int pageIndex, int widthPx, RenderPriority priority, CancellationToken cancellationToken)
    {
        var sizes = _pageSizes ?? throw new InvalidOperationException("The document is not open yet: await OpenAsync first.");
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, sizes.Length);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);

        var width = CapWidth(widthPx, sizes[pageIndex], _maxRenderSize);
        return Enqueue(new RenderRequest(pageIndex, width, cancellationToken), (int)priority);
    }

    /// <summary>The width of an image of the page whose longest side is at most <paramref name="maxRenderSize"/>.</summary>
    internal static int CapWidth(int widthPx, Size pageSize, int maxRenderSize)
    {
        if (pageSize.Width <= 0 || pageSize.Height <= 0)
        {
            return Math.Min(widthPx, maxRenderSize);
        }

        var aspect = pageSize.Height / pageSize.Width;
        var maxWidth = aspect > 1 ? maxRenderSize / aspect : maxRenderSize;
        return Math.Max(1, Math.Min(widthPx, (int)Math.Floor(maxWidth)));
    }

    /// <summary>Cancels the requests still waiting, lets the running one finish, then disposes the renderer.</summary>
    public async ValueTask DisposeAsync()
    {
        Request[] pending;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            pending = [.. _queue.UnorderedItems.Select(item => item.Element)];
            _queue.Clear();
        }

        foreach (var request in pending)
        {
            request.Abandon();
        }

        _signal.Release();
        await _worker.ConfigureAwait(false);
        await _renderer.DisposeAsync().ConfigureAwait(false);
        _signal.Dispose();
    }

    private Task<T> Enqueue<T>(Request<T> request, int priority)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _queue.Enqueue(request, (priority, _sequence++));
        }

        _signal.Release();
        return request.Task;
    }

    private async Task RunWorkerAsync()
    {
        while (true)
        {
            await _signal.WaitAsync().ConfigureAwait(false);

            Request? request;
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                if (!_queue.TryDequeue(out request, out _))
                {
                    continue;
                }
            }

            // Cancelled while it waited: the renderer is not called.
            if (!request.IsCompleted)
            {
                await request.RunAsync(_renderer).ConfigureAwait(false);
            }
        }
    }

    private abstract class Request
    {
        public abstract bool IsCompleted { get; }

        public abstract Task RunAsync(IPdfPageRenderer renderer);

        public abstract void Abandon();
    }

    private abstract class Request<T> : Request
    {
        private readonly TaskCompletionSource<T> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenRegistration _registration;

        protected Request(CancellationToken cancellationToken)
        {
            CancellationToken = cancellationToken;
            _registration = cancellationToken.Register(() => _completion.TrySetCanceled(cancellationToken));
        }

        public Task<T> Task => _completion.Task;

        public override bool IsCompleted => _completion.Task.IsCompleted;

        protected CancellationToken CancellationToken { get; }

        public override async Task RunAsync(IPdfPageRenderer renderer)
        {
            try
            {
                var result = await ExecuteAsync(renderer).ConfigureAwait(false);
                if (!_completion.TrySetResult(result))
                {
                    // Cancelled while it ran: nobody takes the result.
                    Discard(result);
                }
            }
            catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
            {
                _completion.TrySetCanceled(CancellationToken);
            }
            catch (Exception exception)
            {
                _completion.TrySetException(exception);
            }
            finally
            {
                await _registration.DisposeAsync().ConfigureAwait(false);
            }
        }

        public override void Abandon()
        {
            _completion.TrySetException(new ObjectDisposedException(nameof(RenderScheduler), "The document was closed."));
            _registration.Dispose();
        }

        protected abstract Task<T> ExecuteAsync(IPdfPageRenderer renderer);

        protected virtual void Discard(T result)
        {
        }
    }

    private sealed class OpenRequest(RenderScheduler owner, string localPath, string? password, CancellationToken cancellationToken)
        : Request<PdfDocumentInfo>(cancellationToken)
    {
        protected override async Task<PdfDocumentInfo> ExecuteAsync(IPdfPageRenderer renderer)
        {
            var info = await renderer.OpenAsync(localPath, password, CancellationToken).ConfigureAwait(false);

            // Read once, on the worker: the layout needs them all, and the renderer is never called from elsewhere.
            var sizes = new Size[info.PageCount];
            for (var index = 0; index < sizes.Length; index++)
            {
                sizes[index] = renderer.GetPageSize(index);
            }

            owner._pageSizes = sizes;
            return info;
        }
    }

    private sealed class RenderRequest(int pageIndex, int widthPx, CancellationToken cancellationToken)
        : Request<PdfPageImage>(cancellationToken)
    {
        protected override async Task<PdfPageImage> ExecuteAsync(IPdfPageRenderer renderer)
        {
            CancellationToken.ThrowIfCancellationRequested();
            return await renderer.RenderPageAsync(pageIndex, widthPx, CancellationToken).ConfigureAwait(false);
        }

        protected override void Discard(PdfPageImage result) => result.Dispose();
    }
}
