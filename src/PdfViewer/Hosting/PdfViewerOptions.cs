using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Optional settings of the viewer, used inside <c>UseMafesoftPdfViewer(o =&gt; ...)</c>.
/// Every setting has a default that suits most apps.
/// </summary>
public sealed class PdfViewerOptions
{
    private readonly IServiceCollection _services;

    internal PdfViewerOptions(IServiceCollection services) => _services = services;

    /// <summary>
    /// Upper bound of the memory used by rendered pages, in bytes.
    /// Default: <see langword="null"/>, computed from the memory available to the app.
    /// </summary>
    public long? CacheMemoryLimit { get; set; }

    /// <summary>
    /// Longest side, in pixels, of a rendered page image. Beyond it the page is not rendered again
    /// at a higher zoom. Default: 4096.
    /// </summary>
    public int MaxRenderSize { get; set; } = 4096;

    /// <summary>Replaces the platform renderer, e.g. with one built on a cross-platform engine.</summary>
    public PdfViewerOptions UseRenderer<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TRenderer>()
        where TRenderer : class, IPdfPageRenderer
    {
        _services.AddTransient<IPdfPageRenderer, TRenderer>();
        return this;
    }

    /// <summary>
    /// Adds a resolver for custom sources, such as authenticated downloads or encrypted files.
    /// Resolvers are tried in registration order, before the built-in ones.
    /// </summary>
    public PdfViewerOptions AddSourceResolver<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TResolver>()
        where TResolver : class, IPdfSourceResolver
    {
        _services.AddSingleton<IPdfSourceResolver, TResolver>();
        return this;
    }
}
