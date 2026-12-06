using System.Collections.Concurrent;
using Mafesoft.Maui.PdfViewer.Rendering;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace PdfViewer.Tests;

public class RenderSchedulerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static async Task<RenderScheduler> OpenAsync(FakeRenderer renderer, int maxRenderSize = 4096)
    {
        var scheduler = new RenderScheduler(renderer, maxRenderSize);
        await scheduler.OpenAsync("document.pdf", null, CancellationToken.None).WaitAsync(Timeout);
        return scheduler;
    }

    [Fact]
    public async Task Rendering_before_opening_is_refused()
    {
        await using var scheduler = new RenderScheduler(new FakeRenderer());

        Assert.Throws<InvalidOperationException>(() => { _ = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None); });
    }

    [Fact]
    public async Task Opening_reads_the_size_of_every_page()
    {
        var renderer = new FakeRenderer(new Size(595, 842), new Size(842, 595), new Size(420, 595));
        await using var scheduler = new RenderScheduler(renderer);

        var info = await scheduler.OpenAsync("document.pdf", null, CancellationToken.None).WaitAsync(Timeout);

        Assert.Equal(3, info.PageCount);
        Assert.Equal([new Size(595, 842), new Size(842, 595), new Size(420, 595)], scheduler.PageSizes);
    }

    [Fact]
    public async Task A_failed_open_can_be_retried_and_a_successful_one_cannot_be_repeated()
    {
        var renderer = new FakeRenderer { Password = "secret" };
        await using var scheduler = new RenderScheduler(renderer);

        var wrong = await Assert.ThrowsAsync<PdfLoadException>(
            () => scheduler.OpenAsync("document.pdf", null, CancellationToken.None).WaitAsync(Timeout));
        Assert.Equal(PdfLoadFailedReason.WrongPassword, wrong.Reason);
        Assert.Null(scheduler.PageSizes);

        await scheduler.OpenAsync("document.pdf", "secret", CancellationToken.None).WaitAsync(Timeout);

        Assert.NotNull(scheduler.PageSizes);
        Assert.Throws<InvalidOperationException>(() => { _ = scheduler.OpenAsync("other.pdf", null, CancellationToken.None); });
    }

    [Fact]
    public async Task Visible_pages_come_first_then_nearby_ones_then_thumbnails_each_in_arrival_order()
    {
        var renderer = new FakeRenderer(Enumerable.Repeat(new Size(600, 800), 10).ToArray());
        await using var scheduler = await OpenAsync(renderer);
        var gate = renderer.HoldNextRender();

        // Page 0 occupies the worker; the others wait in the queue.
        var running = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None);
        await renderer.Started.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        var waiting = new[]
        {
            scheduler.RenderAsync(1, 100, RenderPriority.Thumbnail, CancellationToken.None),
            scheduler.RenderAsync(2, 100, RenderPriority.Nearby, CancellationToken.None),
            scheduler.RenderAsync(3, 100, RenderPriority.Visible, CancellationToken.None),
            scheduler.RenderAsync(4, 100, RenderPriority.Thumbnail, CancellationToken.None),
            scheduler.RenderAsync(5, 100, RenderPriority.Visible, CancellationToken.None),
        };
        gate.SetResult();
        await Task.WhenAll([running, .. waiting]).WaitAsync(Timeout);

        Assert.Equal([0, 3, 5, 2, 1, 4], renderer.Rendered.Select(r => r.Page));
    }

    [Fact]
    public async Task The_renderer_never_receives_two_calls_at_once()
    {
        var renderer = new FakeRenderer(Enumerable.Repeat(new Size(600, 800), 50).ToArray()) { Delay = TimeSpan.FromMilliseconds(1) };
        await using var scheduler = await OpenAsync(renderer);

        var images = await Task.WhenAll(Enumerable.Range(0, 50).Select(page => Task.Run(
            () => scheduler.RenderAsync(page, 100, (RenderPriority)(page % 3), CancellationToken.None)))).WaitAsync(Timeout);
        foreach (var image in images)
        {
            image.Dispose();
        }

        Assert.Equal(50, renderer.Rendered.Count);
        Assert.Equal(1, renderer.MaxConcurrency);
    }

    [Fact]
    public async Task A_request_cancelled_while_it_waits_never_reaches_the_renderer()
    {
        var renderer = new FakeRenderer(Enumerable.Repeat(new Size(600, 800), 3).ToArray());
        await using var scheduler = await OpenAsync(renderer);
        var gate = renderer.HoldNextRender();
        var running = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None);
        await renderer.Started.Reader.ReadAsync().AsTask().WaitAsync(Timeout);

        using var scrolledAway = new CancellationTokenSource();
        var cancelled = scheduler.RenderAsync(1, 100, RenderPriority.Nearby, scrolledAway.Token);
        var kept = scheduler.RenderAsync(2, 100, RenderPriority.Nearby, CancellationToken.None);
        await scrolledAway.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(Timeout));
        gate.SetResult();
        await Task.WhenAll(running, kept).WaitAsync(Timeout);

        Assert.Equal([0, 2], renderer.Rendered.Select(r => r.Page));
    }

    [Fact]
    public async Task An_image_that_arrives_after_its_request_was_cancelled_is_disposed()
    {
        var renderer = new FakeRenderer(new Size(600, 800)) { IgnoreCancellation = true };
        await using var scheduler = await OpenAsync(renderer);
        var gate = renderer.HoldNextRender();
        using var scrolledAway = new CancellationTokenSource();

        var render = scheduler.RenderAsync(0, 100, RenderPriority.Visible, scrolledAway.Token);
        await renderer.Started.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        await scrolledAway.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => render.WaitAsync(Timeout));
        gate.SetResult();

        await renderer.WaitForImagesAsync(1).WaitAsync(Timeout);
        await WaitUntilAsync(() => renderer.Images.Single().IsDisposed);
    }

    [Fact]
    public async Task A_failed_render_fails_only_its_own_request()
    {
        var renderer = new FakeRenderer(new Size(600, 800), new Size(600, 800)) { FailingPage = 0 };
        await using var scheduler = await OpenAsync(renderer);

        var failed = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None);
        var next = scheduler.RenderAsync(1, 100, RenderPriority.Visible, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidDataException>(() => failed.WaitAsync(Timeout));
        Assert.Equal(1, (await next.WaitAsync(Timeout)).PageIndex);
    }

    [Theory]
    [InlineData(1000, 600, 800, 4096, 1000)]   // within the limit
    [InlineData(5000, 600, 800, 4096, 3072)]   // portrait: the height is the longest side, 3072 x 4096
    [InlineData(5000, 800, 600, 4096, 4096)]   // landscape: the width is the longest side
    [InlineData(5000, 600, 600, 4096, 4096)]   // square
    [InlineData(10, 1, 100000, 4096, 1)]       // a very tall strip still gets one pixel
    public void The_width_is_capped_by_the_longest_side(int width, double pageWidth, double pageHeight, int max, int expected)
        => Assert.Equal(expected, RenderScheduler.CapWidth(width, new Size(pageWidth, pageHeight), max));

    [Fact]
    public async Task The_renderer_receives_the_capped_width()
    {
        var renderer = new FakeRenderer(new Size(600, 800));
        await using var scheduler = await OpenAsync(renderer, maxRenderSize: 1000);

        using var image = await scheduler.RenderAsync(0, 2000, RenderPriority.Visible, CancellationToken.None).WaitAsync(Timeout);

        Assert.Equal(750, renderer.Rendered.Single().Width);
        Assert.Equal(1000, image.Height);
    }

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(2, 100)]
    [InlineData(0, 0)]
    public async Task Out_of_range_requests_are_refused_at_once(int page, int width)
    {
        await using var scheduler = await OpenAsync(new FakeRenderer(new Size(600, 800), new Size(600, 800)));

        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = scheduler.RenderAsync(page, width, RenderPriority.Visible, CancellationToken.None); });
    }

    [Fact]
    public async Task Disposing_abandons_the_waiting_requests_and_disposes_the_renderer()
    {
        var renderer = new FakeRenderer(new Size(600, 800), new Size(600, 800));
        var scheduler = await OpenAsync(renderer);
        var gate = renderer.HoldNextRender();
        var running = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None);
        await renderer.Started.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        var waiting = scheduler.RenderAsync(1, 100, RenderPriority.Visible, CancellationToken.None);

        var disposing = scheduler.DisposeAsync().AsTask();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => waiting.WaitAsync(Timeout));
        Assert.False(renderer.IsDisposed);   // the running render finishes first

        gate.SetResult();
        await disposing.WaitAsync(Timeout);
        using var image = await running.WaitAsync(Timeout);

        Assert.True(renderer.IsDisposed);
        Assert.Equal([0], renderer.Rendered.Select(r => r.Page));
        Assert.Throws<ObjectDisposedException>(() => { _ = scheduler.RenderAsync(0, 100, RenderPriority.Visible, CancellationToken.None); });
        await scheduler.DisposeAsync();   // twice is fine
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was not met in time.");
            await Task.Delay(10);
        }
    }

    private sealed class FakeRenderer(params Size[] pages) : IPdfPageRenderer
    {
        private readonly Size[] _pages = pages.Length == 0 ? [new Size(600, 800)] : pages;
        private TaskCompletionSource? _hold;
        private int _concurrency;

        public string? Password { get; init; }

        public TimeSpan Delay { get; init; }

        public bool IgnoreCancellation { get; init; }

        public int? FailingPage { get; init; }

        public ConcurrentQueue<(int Page, int Width)> RenderedQueue { get; } = new();

        public IReadOnlyList<(int Page, int Width)> Rendered => [.. RenderedQueue];

        public ConcurrentQueue<FakeImage> ImagesQueue { get; } = new();

        public IReadOnlyList<FakeImage> Images => [.. ImagesQueue];

        public System.Threading.Channels.Channel<int> Started { get; } = System.Threading.Channels.Channel.CreateUnbounded<int>();

        public int MaxConcurrency { get; private set; }

        public bool IsDisposed { get; private set; }

        /// <summary>The next render waits until the returned source is completed.</summary>
        public TaskCompletionSource HoldNextRender()
            => _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task WaitForImagesAsync(int count)
        {
            while (ImagesQueue.Count < count)
            {
                await Task.Delay(10);
            }
        }

        public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
            => Password is not null && password != Password
                ? throw new PdfLoadException(PdfLoadFailedReason.WrongPassword, "The document is protected by a password.")
                : ValueTask.FromResult(new PdfDocumentInfo(_pages.Length));

        public Size GetPageSize(int pageIndex) => _pages[pageIndex];

        public async ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
        {
            var now = Interlocked.Increment(ref _concurrency);
            MaxConcurrency = Math.Max(MaxConcurrency, now);
            try
            {
                Started.Writer.TryWrite(pageIndex);
                var hold = Interlocked.Exchange(ref _hold, null);
                if (hold is not null)
                {
                    await (IgnoreCancellation ? hold.Task : hold.Task.WaitAsync(cancellationToken));
                }

                if (Delay > TimeSpan.Zero)
                {
                    await Task.Delay(Delay, CancellationToken.None);
                }

                RenderedQueue.Enqueue((pageIndex, widthPx));
                if (pageIndex == FailingPage)
                {
                    throw new InvalidDataException("A damaged page.");
                }

                var size = _pages[pageIndex];
                var image = new FakeImage(widthPx, (float)Math.Round(widthPx * size.Height / size.Width));
                ImagesQueue.Enqueue(image);
                return new PdfPageImage(pageIndex, image);
            }
            finally
            {
                Interlocked.Decrement(ref _concurrency);
            }
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return default;
        }
    }

    private sealed class FakeImage(float width, float height) : IImage
    {
        public bool IsDisposed { get; private set; }

        public float Width { get; } = width;

        public float Height { get; } = height;

        public ImageFormat Format => ImageFormat.Png;

        public void Dispose() => IsDisposed = true;

        public IImage Downsize(float maxWidthOrHeight, bool disposeOriginal = false) => throw new NotSupportedException();

        public IImage Downsize(float maxWidth, float maxHeight, bool disposeOriginal = false) => throw new NotSupportedException();

        public IImage Resize(float width, float height, ResizeMode resizeMode = ResizeMode.Fit, bool disposeOriginal = false) => throw new NotSupportedException();

        public void Save(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

        public Task SaveAsync(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

        public IImage ToPlatformImage() => this;

        public void Draw(ICanvas canvas, RectF dirtyRect) => throw new NotSupportedException();
    }
}
