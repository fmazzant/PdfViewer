using Mafesoft.Maui.PdfViewer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.LifecycleEvents;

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

        // Low memory empties the caches of the pages off screen.
        builder.ConfigureLifecycleEvents(events => events.AddAndroid(android => android
            .OnApplicationTrimMemory((_, level) =>
            {
                if (level >= global::Android.Content.TrimMemory.RunningLow)
                {
                    Mafesoft.Maui.PdfViewer.Caching.MemoryPressure.RaiseLow();
                }
            })
            .OnApplicationLowMemory(_ => Mafesoft.Maui.PdfViewer.Caching.MemoryPressure.RaiseLow())));
#elif IOS || MACCATALYST
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.PdfKitRenderer>();
#elif WINDOWS
        builder.Services.TryAddTransient<IPdfPageRenderer, Mafesoft.Maui.PdfViewer.Platforms.WindowsPdfRenderer>();
#endif

        return builder;
    }
}
