using System.Collections.ObjectModel;
using System.Diagnostics;
using Mafesoft.Maui.PdfViewer.Layout;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Shows a PDF document. One line of XAML is enough:
/// <c>&lt;pdf:PdfViewer Source="contract.pdf" /&gt;</c>.
/// </summary>
/// <remarks>
/// Scrolling, zoom, gestures, thumbnails and navigation are shared MAUI code, so they behave the same on
/// every platform; only turning a page into an image is done by the platform's own PDF engine
/// (<see cref="IPdfPageRenderer"/>).
/// </remarks>
public class PdfViewer : ContentView
{
    /// <summary>Bindable property for <see cref="Source"/>.</summary>
    public static readonly BindableProperty SourceProperty = BindableProperty.Create(
        nameof(Source), typeof(PdfSource), typeof(PdfViewer),
        propertyChanged: static (b, _, _) => ((PdfViewer)b).OnSourceChanged());

    /// <summary>Bindable property for <see cref="CurrentPage"/>.</summary>
    public static readonly BindableProperty CurrentPageProperty = BindableProperty.Create(
        nameof(CurrentPage), typeof(int), typeof(PdfViewer), 1, BindingMode.TwoWay,
        propertyChanged: static (b, o, n) => ((PdfViewer)b).OnCurrentPageChanged((int)o, (int)n));

    private static readonly BindablePropertyKey PageCountPropertyKey = BindableProperty.CreateReadOnly(
        nameof(PageCount), typeof(int), typeof(PdfViewer), 0);

    /// <summary>Bindable property for <see cref="PageCount"/>.</summary>
    public static readonly BindableProperty PageCountProperty = PageCountPropertyKey.BindableProperty;

    /// <summary>Bindable property for <see cref="Zoom"/>.</summary>
    public static readonly BindableProperty ZoomProperty = BindableProperty.Create(
        nameof(Zoom), typeof(double), typeof(PdfViewer), 1d);

    /// <summary>Bindable property for <see cref="MinZoom"/>.</summary>
    public static readonly BindableProperty MinZoomProperty = BindableProperty.Create(
        nameof(MinZoom), typeof(double), typeof(PdfViewer), 1d);

    /// <summary>Bindable property for <see cref="MaxZoom"/>.</summary>
    public static readonly BindableProperty MaxZoomProperty = BindableProperty.Create(
        nameof(MaxZoom), typeof(double), typeof(PdfViewer), 5d);

    /// <summary>Bindable property for <see cref="ScrollMode"/>.</summary>
    public static readonly BindableProperty ScrollModeProperty = BindableProperty.Create(
        nameof(ScrollMode), typeof(PdfScrollMode), typeof(PdfViewer), PdfScrollMode.Vertical,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="FitMode"/>.</summary>
    public static readonly BindableProperty FitModeProperty = BindableProperty.Create(
        nameof(FitMode), typeof(PdfFitMode), typeof(PdfViewer), PdfFitMode.Width,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="PageSpacing"/>.</summary>
    public static readonly BindableProperty PageSpacingProperty = BindableProperty.Create(
        nameof(PageSpacing), typeof(double), typeof(PdfViewer), 8d,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="NightMode"/>.</summary>
    public static readonly BindableProperty NightModeProperty = BindableProperty.Create(
        nameof(NightMode), typeof(bool), typeof(PdfViewer), false);

    /// <summary>Bindable property for <see cref="ShowThumbnailsButton"/>.</summary>
    public static readonly BindableProperty ShowThumbnailsButtonProperty = BindableProperty.Create(
        nameof(ShowThumbnailsButton), typeof(bool), typeof(PdfViewer), true);

    /// <summary>Bindable property for <see cref="ThumbnailsPosition"/>.</summary>
    public static readonly BindableProperty ThumbnailsPositionProperty = BindableProperty.Create(
        nameof(ThumbnailsPosition), typeof(PdfThumbnailsPosition), typeof(PdfViewer), PdfThumbnailsPosition.Bottom);

    /// <summary>Bindable property for <see cref="IsThumbnailsOpen"/>.</summary>
    public static readonly BindableProperty IsThumbnailsOpenProperty = BindableProperty.Create(
        nameof(IsThumbnailsOpen), typeof(bool), typeof(PdfViewer), false, BindingMode.TwoWay);

    /// <summary>Bindable property for <see cref="ThumbnailSize"/>.</summary>
    public static readonly BindableProperty ThumbnailSizeProperty = BindableProperty.Create(
        nameof(ThumbnailSize), typeof(double), typeof(PdfViewer), double.NaN);

    private static readonly BindablePropertyKey IsLoadingPropertyKey = BindableProperty.CreateReadOnly(
        nameof(IsLoading), typeof(bool), typeof(PdfViewer), false);

    /// <summary>Bindable property for <see cref="IsLoading"/>.</summary>
    public static readonly BindableProperty IsLoadingProperty = IsLoadingPropertyKey.BindableProperty;

    private DocumentSession? _session;
    private CancellationTokenSource? _loadCancellation;
    private Task _closing = Task.CompletedTask;
    private bool _settingSourceFromCode;

    /// <summary>The document to show. Accepts a string: a path, the name of an app asset or a URL.</summary>
    public PdfSource? Source
    {
        get => (PdfSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>The current page, starting from 1. Two-way by default.</summary>
    public int CurrentPage
    {
        get => (int)GetValue(CurrentPageProperty);
        set => SetValue(CurrentPageProperty, value);
    }

    /// <summary>The number of pages of the open document; 0 when none is open.</summary>
    public int PageCount
    {
        get => (int)GetValue(PageCountProperty);
        private set => SetValue(PageCountPropertyKey, value);
    }

    /// <summary>The zoom factor. Default: 1.</summary>
    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    /// <summary>The smallest zoom factor. Default: 1.</summary>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>The largest zoom factor. Default: 5.</summary>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>How pages are laid out and scrolled. Default: <see cref="PdfScrollMode.Vertical"/>.</summary>
    public PdfScrollMode ScrollMode
    {
        get => (PdfScrollMode)GetValue(ScrollModeProperty);
        set => SetValue(ScrollModeProperty, value);
    }

    /// <summary>How a page is sized at zoom 1. Default: <see cref="PdfFitMode.Width"/>.</summary>
    public PdfFitMode FitMode
    {
        get => (PdfFitMode)GetValue(FitModeProperty);
        set => SetValue(FitModeProperty, value);
    }

    /// <summary>Space between pages, in device-independent units. Default: 8.</summary>
    public double PageSpacing
    {
        get => (double)GetValue(PageSpacingProperty);
        set => SetValue(PageSpacingProperty, value);
    }

    /// <summary>Inverts the colors for reading in the dark. Applied while drawing, without rendering again.</summary>
    public bool NightMode
    {
        get => (bool)GetValue(NightModeProperty);
        set => SetValue(NightModeProperty, value);
    }

    /// <summary>Shows the button that opens the thumbnails panel. Default: true.</summary>
    public bool ShowThumbnailsButton
    {
        get => (bool)GetValue(ShowThumbnailsButtonProperty);
        set => SetValue(ShowThumbnailsButtonProperty, value);
    }

    /// <summary>The side where the thumbnails panel opens. Default: <see cref="PdfThumbnailsPosition.Bottom"/>.</summary>
    public PdfThumbnailsPosition ThumbnailsPosition
    {
        get => (PdfThumbnailsPosition)GetValue(ThumbnailsPositionProperty);
        set => SetValue(ThumbnailsPositionProperty, value);
    }

    /// <summary>Whether the thumbnails panel is open. Two-way, so the app can open and close it from code.</summary>
    public bool IsThumbnailsOpen
    {
        get => (bool)GetValue(IsThumbnailsOpenProperty);
        set => SetValue(IsThumbnailsOpenProperty, value);
    }

    /// <summary>
    /// Width of the thumbnails. Default: <see cref="double.NaN"/>, which means 96 on phones and 128 on tablets and desktops.
    /// </summary>
    public double ThumbnailSize
    {
        get => (double)GetValue(ThumbnailSizeProperty);
        set => SetValue(ThumbnailSizeProperty, value);
    }

    /// <summary>True while the document is being loaded or downloaded.</summary>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        private set => SetValue(IsLoadingPropertyKey, value);
    }

    /// <summary>
    /// Layers drawn on top of the pages: watermarks, search highlights and, later, annotations.
    /// </summary>
    public IList<IPdfPageOverlay> Overlays { get; } = new ObservableCollection<IPdfPageOverlay>();

    /// <summary>Raised when a document is open; carries the page count and the metadata.</summary>
    public event EventHandler<PdfDocumentLoadedEventArgs>? DocumentLoaded;

    /// <summary>Raised when <see cref="CurrentPage"/> changes.</summary>
    public event EventHandler<PdfPageChangedEventArgs>? PageChanged;

    /// <summary>Raised when the document is password-protected: the app supplies the password.</summary>
    public event EventHandler<PdfPasswordRequestedEventArgs>? PasswordRequested;

    /// <summary>Raised when the document cannot be opened, with a typed reason.</summary>
    public event EventHandler<PdfLoadFailedEventArgs>? LoadFailed;

    /// <summary>
    /// Opens a document from code. Same as setting <see cref="Source"/>, but awaitable: the task ends when the document
    /// is open (<see cref="DocumentLoaded"/>) or cannot be opened (<see cref="LoadFailed"/>); it does not throw for a
    /// document that cannot be opened. Opening another document, or setting <see cref="Source"/>, ends it too.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <exception cref="InvalidOperationException">The viewer is not registered: <c>UsePdfViewer()</c> was not called.</exception>
    public Task LoadAsync(PdfSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        _settingSourceFromCode = true;
        try
        {
            Source = source;
        }
        finally
        {
            _settingSourceFromCode = false;
        }

        var services = Services ?? throw new InvalidOperationException(
            "The viewer has no services yet: add it to a page of a running app, with UsePdfViewer() in MauiProgram.CreateMauiApp.");
        return OpenAsync(services, source, cancellationToken);
    }

    /// <summary>Scrolls to a page, starting from 1. Out-of-range values are clamped to the document.</summary>
    public Task GoToPageAsync(int page, bool animate = true)
    {
        if (PageCount > 0)
        {
            CurrentPage = Math.Clamp(page, 1, PageCount);
        }

        // Scrolling the viewport to the page arrives with the engine in 1.0.0.
        return Task.CompletedTask;
    }

    /// <summary>Sets the zoom factor, clamped between <see cref="MinZoom"/> and <see cref="MaxZoom"/>.</summary>
    public void ZoomTo(double zoom) => Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);

    private void OnCurrentPageChanged(int oldPage, int newPage)
        => PageChanged?.Invoke(this, new PdfPageChangedEventArgs(oldPage, newPage));

    /// <summary>
    /// The services of the app. Tests set it; otherwise those of the handler, or of the running app.
    /// </summary>
    internal IServiceProvider? Services
    {
        get => _services ?? Handler?.MauiContext?.Services ?? IPlatformApplication.Current?.Services;
        set => _services = value;
    }

    private IServiceProvider? _services;

    /// <summary>The open document; <see langword="null"/> when none is open.</summary>
    internal DocumentSession? Session => _session;

    /// <summary>The position of the pages for the current size; <see langword="null"/> before both are known.</summary>
    internal Viewport? PageLayout { get; private set; }

    /// <summary>Ends when the last closed document has released its renderer.</summary>
    internal Task Closing => _closing;

    /// <inheritdoc />
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateLayout();
    }

    /// <inheritdoc />
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();

        if (Handler is null)
        {
            // Off screen for good: release the renderer. Source is kept, and a new handler opens it again.
            CloseDocument();
        }
        else if (Source is not null && _session is null && _loadCancellation is null)
        {
            // A Source set in XAML before the viewer had its services.
            OnSourceChanged();
        }
    }

    private void OnSourceChanged()
    {
        if (_settingSourceFromCode)
        {
            return;
        }

        var source = Source;
        if (source is null)
        {
            CloseDocument();
            return;
        }

        var services = Services;
        if (services is null)
        {
            // Not attached yet: OnHandlerChanged opens it.
            CloseDocument();
            return;
        }

        _ = OpenFromSourceAsync(services, source);
    }

    private async Task OpenFromSourceAsync(IServiceProvider services, PdfSource source)
    {
        try
        {
            await OpenAsync(services, source, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // Nobody awaits a load started by Source: a missing UsePdfViewer() still reaches the app.
            Trace.TraceError($"PdfViewer: {exception}");
            RaiseLoadFailed(PdfLoadFailedReason.NotSupported, exception);
        }
    }

    private async Task OpenAsync(IServiceProvider services, PdfSource source, CancellationToken cancellationToken)
    {
        CloseDocument();

        var loading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loadCancellation = loading;
        IsLoading = true;

        try
        {
            var session = await DocumentSession.OpenAsync(services, source, AskPasswordAsync, loading.Token);
            if (!ReferenceEquals(_loadCancellation, loading))
            {
                // Another document was asked for in the meantime.
                await session.DisposeAsync();
                return;
            }

            _session = session;
            _loadCancellation = null;
            UpdateLayout();
            if (CurrentPage != 1)
            {
                CurrentPage = 1;
            }

            RaiseDocumentLoaded(session.Info);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
            if (ReferenceEquals(_loadCancellation, loading))
            {
                _loadCancellation = null;
                IsLoading = false;
            }

            // Cancelled by the caller: they asked for it. Superseded by another document: nothing to report.
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (PdfLoadException exception)
        {
            if (ReferenceEquals(_loadCancellation, loading))
            {
                _loadCancellation = null;
                RaiseLoadFailed(exception.Reason, exception);
            }
        }
        catch when (ReferenceEquals(_loadCancellation, loading))
        {
            _loadCancellation = null;
            IsLoading = false;
            throw;
        }
        finally
        {
            loading.Dispose();
        }
    }

    private async Task<string?> AskPasswordAsync(bool isRetry)
    {
        var args = new PdfPasswordRequestedEventArgs(isRetry);
        RaisePasswordRequested(args);
        if (args.Deferral is not null)
        {
            await args.Deferral;
        }

        return args.Password;
    }

    /// <summary>Stops a load in progress and closes the open document, releasing its renderer in the background.</summary>
    private void CloseDocument()
    {
        if (_loadCancellation is { } loading)
        {
            _loadCancellation = null;
            loading.Cancel();
        }

        IsLoading = false;
        PageLayout = null;

        if (_session is { } session)
        {
            _session = null;
            PageCount = 0;
            var previous = _closing;
            _closing = CloseAsync(previous, session);
        }
    }

    private static async Task CloseAsync(Task previous, DocumentSession session)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceError($"PdfViewer: closing the document failed: {exception}");
        }
    }

    /// <summary>Lays the pages out again: after opening, and when the size, the spacing or the modes change.</summary>
    private void UpdateLayout()
    {
        PageLayout = _session is { } session && Width > 0 && Height > 0
            ? Viewport.Create(session.PageSizes, new Size(Width, Height), PageSpacing, ScrollMode, FitMode)
            : null;
    }

    // Raisers for the loading pipeline; kept here so the events are part of the public surface from the start.
    internal void RaiseDocumentLoaded(PdfDocumentInfo document)
    {
        PageCount = document.PageCount;
        IsLoading = false;
        DocumentLoaded?.Invoke(this, new PdfDocumentLoadedEventArgs(document));
    }

    internal void RaisePasswordRequested(PdfPasswordRequestedEventArgs args) => PasswordRequested?.Invoke(this, args);

    internal void RaiseLoadFailed(PdfLoadFailedReason reason, Exception? exception)
    {
        IsLoading = false;
        LoadFailed?.Invoke(this, new PdfLoadFailedEventArgs(reason, exception));
    }
}
