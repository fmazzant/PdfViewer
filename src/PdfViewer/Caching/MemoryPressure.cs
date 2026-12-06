namespace Mafesoft.Maui.PdfViewer.Caching;

/// <summary>
/// The operating system's warning that the app is short of memory: every open document empties its
/// <see cref="PageCache"/>, keeping only the pages on screen.
/// </summary>
/// <remarks>
/// Android reports it through the application's <c>OnTrimMemory</c> and <c>OnLowMemory</c>, which
/// <c>UsePdfViewer()</c> listens to; iOS and Mac Catalyst through <c>UIApplication.DidReceiveMemoryWarning</c>,
/// observed from the first time a document opens. Windows has no such warning for desktop apps: the cache ceiling
/// is the only bound there.
/// </remarks>
internal static class MemoryPressure
{
    private static EventHandler? _low;
#if IOS || MACCATALYST
    private static Foundation.NSObject? _observer;
#endif

    /// <summary>Raised, on any thread, when the system asks the app to release memory.</summary>
    public static event EventHandler? Low
    {
        add
        {
            StartListening();
            _low += value;
        }

        remove => _low -= value;
    }

    /// <summary>Tells every open document that memory is low.</summary>
    public static void RaiseLow() => _low?.Invoke(null, EventArgs.Empty);

    private static void StartListening()
    {
#if IOS || MACCATALYST
        _observer ??= UIKit.UIApplication.Notifications.ObserveDidReceiveMemoryWarning((_, _) => RaiseLow());
#endif
    }
}
