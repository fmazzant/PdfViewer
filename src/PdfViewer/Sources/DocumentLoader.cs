namespace Mafesoft.Maui.PdfViewer.Sources;

/// <summary>
/// Normalizes any <see cref="PdfSource"/> into a local seekable file (the Android renderer requires one),
/// handles downloads and asks for the password when the document is protected.
/// </summary>
internal sealed class DocumentLoader(IEnumerable<IPdfSourceResolver> resolvers)
{
    private readonly IPdfSourceResolver[] _resolvers = resolvers.ToArray();

    /// <summary>Custom resolvers first, in registration order; built-in sources afterwards.</summary>
    public IReadOnlyList<IPdfSourceResolver> Resolvers => _resolvers;

    public ValueTask<string> ResolveAsync(PdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0 (files and assets) and 1.1.0 (streams, URLs, bytes).");
}
