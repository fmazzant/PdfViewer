using System.Collections.Concurrent;
using Mafesoft.Maui.PdfViewer.Sources;
using Microsoft.Extensions.DependencyInjection;
using Viewer = Mafesoft.Maui.PdfViewer.PdfViewer;

namespace PdfViewer.Tests;

public sealed class PdfViewerLoadingTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "PdfViewer.Tests", Guid.NewGuid().ToString("N"));
    private readonly ConcurrentQueue<FakeRenderer> _renderers = new();

    public PdfViewerLoadingTests() => Directory.CreateDirectory(_root);

    /// <summary>Configures every renderer the services create.</summary>
    private Action<FakeRenderer> ConfigureRenderer { get; set; } = _ => { };

    private IReadOnlyList<FakeRenderer> Renderers => [.. _renderers];

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private IServiceProvider Services(bool registerViewer = true)
    {
        var services = new ServiceCollection();
        if (registerViewer)
        {
            services.AddSingleton<IAppFileSystem>(new FolderFileSystem(_root));
            services.AddSingleton<DocumentLoader>();
            services.AddTransient<IPdfPageRenderer>(_ =>
            {
                var renderer = new FakeRenderer();
                ConfigureRenderer(renderer);
                _renderers.Enqueue(renderer);
                return renderer;
            });
        }

        return services.BuildServiceProvider();
    }

    private Viewer NewViewer(out EventLog events, bool registerViewer = true)
    {
        var viewer = new Viewer { Services = Services(registerViewer) };
        events = new EventLog(viewer);
        return viewer;
    }

    private string File(string name)
    {
        var path = Path.Combine(_root, name);
        System.IO.File.WriteAllText(path, "%PDF-1.7");
        return path;
    }

    [Fact]
    public async Task LoadAsync_opens_the_document_and_raises_DocumentLoaded()
    {
        var viewer = NewViewer(out var events);
        viewer.CurrentPage = 3;
        var path = File("contract.pdf");

        await viewer.LoadAsync(PdfSource.FromFile(path)).WaitAsync(Timeout);

        var loaded = Assert.Single(events.Loaded);
        Assert.Equal(3, loaded.Document.PageCount);
        Assert.Equal(3, viewer.PageCount);
        Assert.Equal(1, viewer.CurrentPage);
        Assert.False(viewer.IsLoading);
        Assert.Empty(events.Failed);
        Assert.Equal(path, Assert.Single(Renderers).Opened.Single().Path);
        Assert.IsType<FilePdfSource>(viewer.Source);
        Assert.Equal(3, viewer.Session!.PageSizes.Count);
    }

    [Fact]
    public async Task Setting_Source_opens_the_document()
    {
        var viewer = NewViewer(out var events);

        viewer.Source = File("contract.pdf");

        await events.WaitAsync(() => events.Loaded.Count == 1);
        Assert.Equal(3, viewer.PageCount);
    }

    [Fact]
    public async Task A_source_that_cannot_be_found_raises_LoadFailed_with_NotFound()
    {
        var viewer = NewViewer(out var events);

        await viewer.LoadAsync(PdfSource.FromFile(Path.Combine(_root, "missing.pdf"))).WaitAsync(Timeout);

        Assert.Equal(PdfLoadFailedReason.NotFound, Assert.Single(events.Failed).Reason);
        Assert.Empty(events.Loaded);
        Assert.False(viewer.IsLoading);
        Assert.Equal(0, viewer.PageCount);
        Assert.Empty(Renderers.SelectMany(r => r.Opened));
    }

    [Theory]
    [InlineData(PdfLoadFailedReason.NotSupported)]
    [InlineData(PdfLoadFailedReason.Corrupted)]
    public async Task The_reason_of_the_renderer_reaches_LoadFailed(PdfLoadFailedReason reason)
    {
        ConfigureRenderer = r => r.OpenError = new PdfLoadException(reason, "no");
        var viewer = NewViewer(out var events);

        await viewer.LoadAsync(File("contract.pdf")).WaitAsync(Timeout);

        Assert.Equal(reason, Assert.Single(events.Failed).Reason);
        Assert.True(Assert.Single(Renderers).IsDisposed);
    }

    [Fact]
    public async Task Any_other_error_of_the_renderer_is_reported_as_corrupted()
    {
        ConfigureRenderer = r => r.OpenError = new InvalidDataException("bad xref");
        var viewer = NewViewer(out var events);

        await viewer.LoadAsync(File("contract.pdf")).WaitAsync(Timeout);

        var failed = Assert.Single(events.Failed);
        Assert.Equal(PdfLoadFailedReason.Corrupted, failed.Reason);
        Assert.IsType<InvalidDataException>(failed.Exception!.InnerException);
    }

    [Fact]
    public async Task A_protected_document_without_a_password_handler_fails_with_WrongPassword()
    {
        ConfigureRenderer = r => r.Password = "secret";
        var viewer = NewViewer(out var events);

        await viewer.LoadAsync(File("protected.pdf")).WaitAsync(Timeout);

        Assert.Equal(PdfLoadFailedReason.WrongPassword, Assert.Single(events.Failed).Reason);
        Assert.Single(events.PasswordRequests);
    }

    [Fact]
    public async Task The_password_is_asked_again_until_it_is_right()
    {
        ConfigureRenderer = r => r.Password = "secret";
        var viewer = NewViewer(out var events);
        var answers = new Queue<string>(["wrong", "secret"]);
        viewer.PasswordRequested += (_, e) => e.Deferral = AnswerLaterAsync(e);

        async Task AnswerLaterAsync(PdfPasswordRequestedEventArgs e)
        {
            await Task.Yield();   // as a dialog would
            e.Password = answers.Dequeue();
        }

        await viewer.LoadAsync(File("protected.pdf")).WaitAsync(Timeout);

        Assert.Equal([false, true], events.PasswordRequests.Select(e => e.IsRetry));
        Assert.Single(events.Loaded);
        Assert.Empty(events.Failed);
        Assert.Equal([null, "wrong", "secret"], Assert.Single(Renderers).Opened.Select(o => o.Password));
    }

    [Fact]
    public async Task Giving_up_the_password_fails_with_WrongPassword()
    {
        ConfigureRenderer = r => r.Password = "secret";
        var viewer = NewViewer(out var events);
        viewer.PasswordRequested += (_, e) => e.Password = e.IsRetry ? null : "wrong";

        await viewer.LoadAsync(File("protected.pdf")).WaitAsync(Timeout);

        Assert.Equal(2, events.PasswordRequests.Count);
        Assert.Equal(PdfLoadFailedReason.WrongPassword, Assert.Single(events.Failed).Reason);
    }

    [Fact]
    public async Task Opening_another_document_closes_the_first_one()
    {
        var viewer = NewViewer(out var events);
        await viewer.LoadAsync(File("first.pdf")).WaitAsync(Timeout);

        await viewer.LoadAsync(File("second.pdf")).WaitAsync(Timeout);
        await viewer.Closing.WaitAsync(Timeout);

        Assert.Equal(2, events.Loaded.Count);
        Assert.True(Renderers[0].IsDisposed);
        Assert.False(Renderers[1].IsDisposed);
    }

    [Fact]
    public async Task A_load_overtaken_by_another_one_ends_quietly()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ConfigureRenderer = r => r.OpenGate = _renderers.IsEmpty ? gate.Task : null;
        var viewer = NewViewer(out var events);

        var first = viewer.LoadAsync(File("slow.pdf"));
        await events.WaitAsync(() => Renderers.Count > 0 && Renderers[0].Opened.Count == 1);
        var second = viewer.LoadAsync(File("fast.pdf"));
        await second.WaitAsync(Timeout);
        gate.SetResult();
        await first.WaitAsync(Timeout);
        await viewer.Closing.WaitAsync(Timeout);

        Assert.Single(events.Loaded);
        Assert.Empty(events.Failed);
        Assert.EndsWith("fast.pdf", viewer.Session!.Info.Title);
        await events.WaitAsync(() => Renderers[0].IsDisposed);
    }

    [Fact]
    public async Task The_loading_indicator_shows_while_a_document_loads_unless_turned_off()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ConfigureRenderer = r => r.OpenGate = gate.Task;
        var viewer = NewViewer(out var events);
        Assert.False(viewer.IsLoadingIndicatorVisible);

        var load = viewer.LoadAsync(File("slow.pdf"));
        await events.WaitAsync(() => Renderers.Count > 0 && Renderers[0].Opened.Count == 1);
        Assert.True(viewer.IsLoading);
        Assert.True(viewer.IsLoadingIndicatorVisible);

        viewer.ShowLoadingIndicator = false;
        Assert.False(viewer.IsLoadingIndicatorVisible);
        viewer.ShowLoadingIndicator = true;
        Assert.True(viewer.IsLoadingIndicatorVisible);

        gate.SetResult();
        await load.WaitAsync(Timeout);
        Assert.False(viewer.IsLoadingIndicatorVisible);
    }

    [Fact]
    public async Task Cancelling_LoadAsync_throws_and_raises_nothing()
    {
        var viewer = NewViewer(out var events);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => viewer.LoadAsync(File("contract.pdf"), cancelled.Token).WaitAsync(Timeout));

        Assert.Empty(events.Loaded);
        Assert.Empty(events.Failed);
        Assert.False(viewer.IsLoading);
    }

    [Fact]
    public async Task Setting_Source_to_null_closes_the_document()
    {
        var viewer = NewViewer(out _);
        await viewer.LoadAsync(File("contract.pdf")).WaitAsync(Timeout);

        viewer.Source = null;
        await viewer.Closing.WaitAsync(Timeout);

        Assert.Equal(0, viewer.PageCount);
        Assert.Null(viewer.Session);
        Assert.True(Assert.Single(Renderers).IsDisposed);
    }

    [Fact]
    public async Task The_pages_are_laid_out_once_the_document_and_the_size_are_known()
    {
        var viewer = NewViewer(out _);
        await viewer.LoadAsync(File("contract.pdf")).WaitAsync(Timeout);
        Assert.Null(viewer.PageLayout);   // no size yet

        ((IView)viewer).Arrange(new Rect(0, 0, 400, 800));

        var layout = Assert.IsType<Mafesoft.Maui.PdfViewer.Layout.Viewport>(viewer.PageLayout);
        Assert.Equal(3, layout.Pages.Count);
        Assert.Equal(400 - 2 * 8, layout.Pages[0].Width, 3);   // fit to width, 8 of spacing on each side

        viewer.PageSpacing = 0;
        Assert.Equal(400, viewer.PageLayout!.Pages[0].Width, 3);

        viewer.Source = null;
        Assert.Null(viewer.PageLayout);
    }

    [Fact]
    public async Task Without_UsePdfViewer_LoadAsync_says_what_to_call()
    {
        var viewer = NewViewer(out _, registerViewer: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => viewer.LoadAsync(File("contract.pdf")));

        Assert.Contains("UsePdfViewer()", exception.Message);
        Assert.False(viewer.IsLoading);
    }

    [Fact]
    public async Task Without_UsePdfViewer_a_Source_raises_LoadFailed_with_the_reason()
    {
        var viewer = NewViewer(out var events, registerViewer: false);

        viewer.Source = File("contract.pdf");

        await events.WaitAsync(() => events.Failed.Count == 1);
        Assert.Contains("UsePdfViewer()", events.Failed[0].Exception!.Message);
    }

    [Fact]
    public void A_Source_set_before_the_viewer_has_services_waits_for_them()
    {
        var viewer = new Viewer();
        var events = new EventLog(viewer);

        viewer.Source = File("contract.pdf");

        Assert.Empty(events.Loaded);
        Assert.Empty(events.Failed);
        Assert.False(viewer.IsLoading);
    }

    private sealed class EventLog
    {
        public EventLog(Viewer viewer)
        {
            viewer.DocumentLoaded += (_, e) => Loaded.Add(e);
            viewer.LoadFailed += (_, e) => Failed.Add(e);
            viewer.PasswordRequested += (_, e) => PasswordRequests.Add(e);
        }

        public List<PdfDocumentLoadedEventArgs> Loaded { get; } = [];

        public List<PdfLoadFailedEventArgs> Failed { get; } = [];

        public List<PdfPasswordRequestedEventArgs> PasswordRequests { get; } = [];

        public async Task WaitAsync(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow + Timeout;
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < deadline, "The condition was not met in time.");
                await Task.Delay(10);
            }
        }
    }

    private sealed class FolderFileSystem(string root) : IAppFileSystem
    {
        public string AppDataDirectory => root;

        public string CacheDirectory => Path.Combine(root, "cache");

        public Task<Stream> OpenAppPackageFileAsync(string name)
            => Task.FromException<Stream>(new FileNotFoundException(name));
    }

    private sealed class FakeRenderer : IPdfPageRenderer
    {
        public string? Password { get; set; }

        public Exception? OpenError { get; set; }

        public Task? OpenGate { get; set; }

        public ConcurrentQueue<(string Path, string? Password)> OpenedQueue { get; } = new();

        public IReadOnlyList<(string Path, string? Password)> Opened => [.. OpenedQueue];

        public bool IsDisposed { get; private set; }

        public async ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
        {
            OpenedQueue.Enqueue((localPath, password));
            if (OpenGate is not null)
            {
                await OpenGate;
            }

            if (OpenError is not null)
            {
                throw OpenError;
            }

            if (Password is not null && password != Password)
            {
                throw new PdfLoadException(PdfLoadFailedReason.WrongPassword, "The document is protected by a password.");
            }

            // The title carries the path, so a test can tell the documents apart.
            return new PdfDocumentInfo(3, Title: localPath);
        }

        public Size GetPageSize(int pageIndex) => new(595, 842);

        public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return default;
        }
    }
}
