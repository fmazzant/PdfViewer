using Mafesoft.Maui.PdfViewer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Maui.Hosting;

/// <summary>
/// Adds the PDF viewer to <see cref="MauiAppBuilder"/>.
/// </summary>
public static class AppHostBuilderExtensions
{
    /// <summary>
    /// Registers the PDF viewer and the renderer of the current platform.
    /// </summary>
    /// <example>
    /// <code>
    /// builder
    ///     .UseMauiApp&lt;App&gt;()
    ///     .UsePdfViewer();
    /// </code>
    /// </example>
    public static MauiAppBuilder UsePdfViewer(this MauiAppBuilder builder, Action<PdfViewerOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = new PdfViewerOptions(builder.Services);
        configure?.Invoke(options);
        builder.Services.TryAddSingleton(options);
        builder.Services.TryAddSingleton<Mafesoft.Maui.PdfViewer.Sources.IAppFileSystem, Mafesoft.Maui.PdfViewer.Sources.MauiAppFileSystem>();
        builder.Services.TryAddSingleton<Mafesoft.Maui.PdfViewer.Sources.DocumentLoader>();

#if ANDROID
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.AndroidPdfRenderer>();
#elif IOS || MACCATALYST
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.PdfKitRenderer>();
#elif WINDOWS
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.WindowsPdfRenderer>();
#endif

        return builder;
    }
}
