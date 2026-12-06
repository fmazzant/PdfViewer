namespace Mafesoft.Maui.PdfViewer.Caching;

/// <summary>What an image in the cache is for: a page of the viewer or a thumbnail.</summary>
internal enum PageImageKind
{
    /// <summary>A page, at the width of the viewer.</summary>
    Page,

    /// <summary>A thumbnail.</summary>
    Thumbnail,
}

/// <summary>
/// The images of one document that left the window, kept so that scrolling back shows them at once. Least recently
/// used first out, under a ceiling of memory; emptied when the system reports low memory.
/// </summary>
/// <remarks>
/// <para>
/// The images on screen are not in the cache: the viewer owns them. When a page leaves the window its image is
/// <see cref="Add">added</see>; when it comes back the image is <see cref="TryTake">taken</see> out again. An image
/// evicted, replaced or cleared is disposed, so the memory of off-screen pages never goes past
/// <see cref="MemoryLimit"/>.
/// </para>
/// <para>Thread-safe: images that arrive late are added from the render worker.</para>
/// </remarks>
internal sealed class PageCache : IDisposable
{
    private readonly Dictionary<(PageImageKind Kind, int PageIndex), LinkedListNode<Entry>> _entries = [];
    private readonly LinkedList<Entry> _order = new();   // least recently used first
    private readonly Lock _lock = new();
    private long _byteCount;
    private bool _disposed;

    /// <param name="memoryLimit">The most bytes the cached images may take, counting 4 bytes per pixel.</param>
    public PageCache(long memoryLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(memoryLimit);
        MemoryLimit = memoryLimit;
    }

    /// <summary>The most bytes the cached images may take.</summary>
    public long MemoryLimit { get; }

    /// <summary>The bytes the cached images take now.</summary>
    public long ByteCount
    {
        get
        {
            lock (_lock)
            {
                return _byteCount;
            }
        }
    }

    /// <summary>The number of cached images.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>
    /// The default ceiling: an eighth of the memory available to the app, between 32 and 256 MB. A page as wide as
    /// a phone screen takes about 7 MB.
    /// </summary>
    public static long DefaultMemoryLimit()
    {
        const long megabyte = 1024 * 1024;
        var available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        return available > 0 ? Math.Clamp(available / 8, 32 * megabyte, 256 * megabyte) : 64 * megabyte;
    }

    /// <summary>
    /// Keeps the image of a page that left the window; the cache owns it from now on. It replaces an image of the
    /// same page, and the least recently used images go until the rest fits. An image larger than the whole
    /// ceiling is disposed at once.
    /// </summary>
    public void Add(PageImageKind kind, PdfPageImage image, int widthPx)
    {
        ArgumentNullException.ThrowIfNull(image);
        List<PdfPageImage> evicted = [];

        lock (_lock)
        {
            if (_disposed || image.ByteCount > MemoryLimit)
            {
                evicted.Add(image);
            }
            else
            {
                var key = (kind, image.PageIndex);
                if (_entries.Remove(key, out var previous))
                {
                    Remove(previous);
                    evicted.Add(previous.Value.Image);
                }

                _entries[key] = _order.AddLast(new Entry(kind, image, widthPx));
                _byteCount += image.ByteCount;

                while (_byteCount > MemoryLimit && _order.First is { } oldest)
                {
                    _entries.Remove((oldest.Value.Kind, oldest.Value.Image.PageIndex));
                    Remove(oldest);
                    evicted.Add(oldest.Value.Image);
                }
            }
        }

        foreach (var old in evicted)
        {
            old.Dispose();
        }
    }

    /// <summary>Takes the image of a page out of the cache, with the width it was rendered at; the caller owns it.</summary>
    public bool TryTake(PageImageKind kind, int pageIndex, out PdfPageImage? image, out int widthPx)
    {
        lock (_lock)
        {
            if (_entries.Remove((kind, pageIndex), out var node))
            {
                Remove(node);
                (image, widthPx) = (node.Value.Image, node.Value.WidthPx);
                return true;
            }
        }

        (image, widthPx) = (null, 0);
        return false;
    }

    /// <summary>Disposes every cached image: the system is short of memory. The pages on screen are not here.</summary>
    public void Clear()
    {
        List<PdfPageImage> images;
        lock (_lock)
        {
            images = [.. _order.Select(entry => entry.Image)];
            _entries.Clear();
            _order.Clear();
            _byteCount = 0;
        }

        foreach (var image in images)
        {
            image.Dispose();
        }
    }

    /// <summary>Clears the cache for good: the document is closed, and images added later are disposed at once.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
        }

        Clear();
    }

    // Under the lock.
    private void Remove(LinkedListNode<Entry> node)
    {
        _order.Remove(node);
        _byteCount -= node.Value.Image.ByteCount;
    }

    private sealed record Entry(PageImageKind Kind, PdfPageImage Image, int WidthPx);
}
