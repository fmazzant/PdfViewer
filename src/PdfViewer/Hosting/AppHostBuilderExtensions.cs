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
    ///     .UseMafesoftPdfViewer();
    /// </code>
    /// </example>
    public static MauiAppBuilder UseMafesoftPdfViewer(this MauiAppBuilder builder, Action<PdfViewerOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var options = new PdfViewerOptions(builder.Services);
        configure?.Invoke(options);
        builder.Services.TryAddSingleton(options);

#if ANDROID
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.Android.AndroidPdfRenderer>();
#elif IOS
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.iOS.PdfKitRenderer>();
#endif

        return builder;
    }
}
