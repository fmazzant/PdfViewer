using Mafesoft.Maui.PdfViewer.Caching;
using Mafesoft.Maui.PdfViewer.Rendering;

namespace PdfViewer.Tests;

public sealed class PageCacheTests : IAsyncDisposable
{
    // 100 × 100 pixels: 40,000 bytes each.
    private const long ImageBytes = 40_000;

    private readonly List<RenderScheduler> _schedulers = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var scheduler in _schedulers)
        {
            await scheduler.DisposeAsync();
        }
    }

    private static PdfPageImage Image(int page, int width = 100) => new(page, new TestImage(width, width));

    private static bool IsDisposed(PdfPageImage image) => ((TestImage)image.Image).IsDisposed;

    [Fact]
    public void The_least_recently_used_images_go_when_the_ceiling_is_reached()
    {
        using var cache = new PageCache(3 * ImageBytes);
        var images = Enumerable.Range(0, 4).Select(page => Image(page)).ToArray();

        foreach (var image in images)
        {
            cache.Add(PageImageKind.Page, image, 100);
        }

        Assert.Equal(3, cache.Count);
        Assert.Equal(3 * ImageBytes, cache.ByteCount);
        Assert.True(IsDisposed(images[0]));
        Assert.False(cache.TryTake(PageImageKind.Page, 0, out _, out _));
        Assert.All(images[1..], image => Assert.False(IsDisposed(image)));
    }

    [Fact]
    public void Taking_an_image_hands_it_over_with_its_width()
    {
        using var cache = new PageCache(10 * ImageBytes);
        var image = Image(4);
        cache.Add(PageImageKind.Page, image, 800);

        Assert.True(cache.TryTake(PageImageKind.Page, 4, out var taken, out var width));

        Assert.Same(image, taken);
        Assert.Equal(800, width);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.ByteCount);
        Assert.False(IsDisposed(image));
    }

    [Fact]
    public void Pages_and_thumbnails_of_the_same_page_are_kept_apart()
    {
        using var cache = new PageCache(10 * ImageBytes);
        var page = Image(2);
        var thumbnail = Image(2, 50);

        cache.Add(PageImageKind.Page, page, 100);
        cache.Add(PageImageKind.Thumbnail, thumbnail, 50);

        Assert.True(cache.TryTake(PageImageKind.Thumbnail, 2, out var taken, out _));
        Assert.Same(thumbnail, taken);
        Assert.True(cache.TryTake(PageImageKind.Page, 2, out taken, out _));
        Assert.Same(page, taken);
    }

    [Fact]
    public void A_new_image_of_a_page_replaces_the_old_one()
    {
        using var cache = new PageCache(10 * ImageBytes);
        var old = Image(1);
        var sharper = Image(1);

        cache.Add(PageImageKind.Page, old, 100);
        cache.Add(PageImageKind.Page, sharper, 200);

        Assert.True(IsDisposed(old));
        Assert.Equal(1, cache.Count);
        Assert.Equal(ImageBytes, cache.ByteCount);
    }

    [Fact]
    public void An_image_larger_than_the_ceiling_is_not_kept()
    {
        using var cache = new PageCache(ImageBytes - 1);
        var image = Image(0);

        cache.Add(PageImageKind.Page, image, 100);

        Assert.True(IsDisposed(image));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Clearing_disposes_every_image_and_a_disposed_cache_keeps_nothing()
    {
        var cache = new PageCache(10 * ImageBytes);
        var first = Image(0);
        cache.Add(PageImageKind.Page, first, 100);

        cache.Clear();
        Assert.True(IsDisposed(first));
        Assert.Equal(0, cache.ByteCount);

        cache.Dispose();
        var late = Image(1);
        cache.Add(PageImageKind.Page, late, 100);
        Assert.True(IsDisposed(late));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void The_default_ceiling_is_between_32_and_256_megabytes()
        => Assert.InRange(PageCache.DefaultMemoryLimit(), 32L * 1024 * 1024, 256L * 1024 * 1024);

    [Fact]
    public async Task A_page_that_comes_back_takes_its_image_from_the_cache_without_rendering()
    {
        var renderer = new GatedRenderer { Gated = false };
        var scheduler = new RenderScheduler(renderer);
        _schedulers.Add(scheduler);
        await scheduler.OpenAsync("document.pdf", null, CancellationToken.None);
        using var cache = new PageCache(100L * 1024 * 1024);
        using var images = new PageImageSet(scheduler, action => action(), cache);

        images.Update([new PageRequest(0, 400, RenderPriority.Visible)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null);
        var first = images.Get(0)!;

        images.Update([new PageRequest(5, 400, RenderPriority.Visible)]);
        Assert.Equal(1, cache.Count);
        Assert.False(IsDisposed(first));

        images.Update([new PageRequest(0, 400, RenderPriority.Visible)]);
        Assert.Same(first, images.Get(0));
        Assert.Equal(0, images.PendingCount);
        await Eventually.StillAsync(() => renderer.Started.Count(started => started.Page == 0) == 1);
    }

    [Fact]
    public async Task A_cached_image_at_another_width_is_shown_while_the_page_renders_again()
    {
        var renderer = new GatedRenderer();
        var scheduler = new RenderScheduler(renderer);
        _schedulers.Add(scheduler);
        await scheduler.OpenAsync("document.pdf", null, CancellationToken.None);
        using var cache = new PageCache(100L * 1024 * 1024);
        using var images = new PageImageSet(scheduler, action => action(), cache);
        renderer.Release(0, 400);
        images.Update([new PageRequest(0, 400, RenderPriority.Visible)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null);
        var draft = images.Get(0)!;
        images.Update([]);

        images.Update([new PageRequest(0, 800, RenderPriority.Visible)]);

        Assert.Same(draft, images.Get(0));
        await Eventually.TrueAsync(() => renderer.Started.Contains((0, 800)));
        renderer.Release(0, 800);
        await Eventually.TrueAsync(() => images.Get(0)?.Width == 800);
        Assert.True(IsDisposed(draft));
    }
}
