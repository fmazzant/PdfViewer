namespace Mafesoft.Maui.PdfViewer.Caching;

/// <summary>
/// LRU cache of rendered pages with a memory ceiling. It is emptied, except for the visible pages,
/// when the operating system reports low memory.
/// </summary>
internal sealed class PageCache(long memoryLimit)
{
    public long MemoryLimit { get; } = memoryLimit;

    public bool TryGet(int pageIndex, int widthPx, out PdfPageImage? image)
        => throw new NotImplementedException("Arrives in 1.1.0.");

    public void Add(PdfPageImage image)
        => throw new NotImplementedException("Arrives in 1.1.0.");

    public void Trim(IReadOnlyCollection<int> pagesToKeep)
        => throw new NotImplementedException("Arrives in 1.1.0.");
}
