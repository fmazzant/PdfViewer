using Mafesoft.Maui.PdfViewer.Rendering;

namespace PdfViewer.Tests;

public sealed class PageImageSetTests : IAsyncDisposable
{
    private readonly List<RenderScheduler> _schedulers = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var scheduler in _schedulers)
        {
            await scheduler.DisposeAsync();
        }
    }

    private async Task<PageImageSet> NewSetAsync(GatedRenderer renderer)
    {
        var scheduler = new RenderScheduler(renderer);
        _schedulers.Add(scheduler);
        await scheduler.OpenAsync("document.pdf", null, CancellationToken.None);
        return new PageImageSet(scheduler, action => action());
    }

    private static PageRequest Visible(int page, int width = 400) => new(page, width, RenderPriority.Visible);

    private static PageRequest Nearby(int page, int width = 400) => new(page, width, RenderPriority.Nearby);

    [Fact]
    public async Task An_image_that_arrives_is_kept_and_announced()
    {
        var renderer = new GatedRenderer { Gated = false };
        var images = await NewSetAsync(renderer);
        var arrived = 0;
        images.ImageArrived += (_, _) => Interlocked.Increment(ref arrived);

        images.Update([Visible(0), Nearby(1)]);

        await Eventually.TrueAsync(() => images.Get(0) is not null && images.Get(1) is not null);
        Assert.Equal(400, images.Get(0)!.Width);
        Assert.Equal(2, Volatile.Read(ref arrived));
        Assert.Equal(0, images.PendingCount);
        Assert.Null(images.Get(2));
    }

    [Fact]
    public async Task The_same_request_is_not_rendered_twice()
    {
        var renderer = new GatedRenderer { Gated = false };
        var images = await NewSetAsync(renderer);

        images.Update([Visible(0)]);
        images.Update([Visible(0)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null);
        images.Update([Visible(0)]);

        await Eventually.StillAsync(() => renderer.Started.Count == 1);
    }

    [Fact]
    public async Task Pages_no_longer_wanted_are_cancelled_and_their_images_disposed()
    {
        var renderer = new GatedRenderer();
        var images = await NewSetAsync(renderer);
        renderer.Release(0, 400);
        images.Update([Visible(0), Nearby(1)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null && renderer.Started.Count == 2);
        var first = images.Get(0)!;

        images.Update([Visible(5)]);

        Assert.True(((TestImage)first.Image).IsDisposed);
        Assert.Null(images.Get(0));
        Assert.Equal([5], images.Pages);
        await Eventually.TrueAsync(() => renderer.Started.Any(started => started.Page == 5), "Page 5 never started.");
        Assert.DoesNotContain(renderer.Images, image => image.Image.PageIndex == 1);
    }

    [Fact]
    public async Task A_new_width_keeps_the_old_image_until_the_sharper_one_arrives()
    {
        var renderer = new GatedRenderer();
        var images = await NewSetAsync(renderer);
        renderer.Release(0, 400);
        images.Update([Visible(0, 400)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null);
        var draft = images.Get(0)!;

        images.Update([Visible(0, 800)]);
        await Eventually.TrueAsync(() => renderer.Started.Contains((0, 800)));

        Assert.Same(draft, images.Get(0));
        Assert.False(((TestImage)draft.Image).IsDisposed);

        renderer.Release(0, 800);
        await Eventually.TrueAsync(() => images.Get(0)?.Width == 800);
        Assert.True(((TestImage)draft.Image).IsDisposed);
    }

    [Fact]
    public async Task A_page_that_fails_is_not_asked_again_at_the_same_width()
    {
        var renderer = new GatedRenderer { Gated = false, FailingPage = 0 };
        var images = await NewSetAsync(renderer);

        images.Update([Visible(0)]);
        await Eventually.TrueAsync(() => images.PendingCount == 0 && renderer.Started.Count == 1);
        images.Update([Visible(0)]);
        await Eventually.StillAsync(() => renderer.Started.Count == 1);

        images.Update([Visible(0, 800)]);
        await Eventually.TrueAsync(() => renderer.Started.Count == 2);
        Assert.Null(images.Get(0));
    }

    [Fact]
    public async Task An_image_that_arrives_after_its_page_was_dropped_is_disposed()
    {
        var renderer = new GatedRenderer { IgnoreCancellation = true };
        var images = await NewSetAsync(renderer);
        images.Update([Visible(0)]);
        await Eventually.TrueAsync(() => renderer.Started.Count == 1);

        images.Update([]);
        renderer.Release(0, 400);

        await Eventually.TrueAsync(() => renderer.Images.Count == 1);
        var (late, _) = Assert.Single(renderer.Images);
        await Eventually.TrueAsync(() => ((TestImage)late.Image).IsDisposed, "The late image was not disposed.");
        Assert.Null(images.Get(0));
    }

    [Fact]
    public async Task A_neighbor_that_becomes_visible_goes_up_the_queue()
    {
        var renderer = new GatedRenderer();
        var images = await NewSetAsync(renderer);

        // Page 0 holds the worker, so pages 1 and 2 wait in the queue.
        images.Update([Visible(0), Nearby(1), Nearby(2)]);
        await Eventually.TrueAsync(() => renderer.Started.Count == 1);
        images.Update([Visible(0), Nearby(1), Visible(2)]);
        renderer.Release(0, 400);
        renderer.Release(1, 400);
        renderer.Release(2, 400);

        await Eventually.TrueAsync(() => renderer.Started.Count == 3);
        Assert.Equal([0, 2, 1], renderer.Started.Select(started => started.Page));
    }

    [Fact]
    public async Task Dispose_releases_every_image_and_ignores_later_updates()
    {
        var renderer = new GatedRenderer { Gated = false };
        var images = await NewSetAsync(renderer);
        images.Update([Visible(0), Visible(1)]);
        await Eventually.TrueAsync(() => images.Get(0) is not null && images.Get(1) is not null);

        images.Dispose();
        images.Update([Visible(2)]);

        Assert.All(renderer.Images, image => Assert.True(((TestImage)image.Image.Image).IsDisposed));
        Assert.Empty(images.Pages);
        await Eventually.StillAsync(() => renderer.Started.Count == 2);
    }
}
