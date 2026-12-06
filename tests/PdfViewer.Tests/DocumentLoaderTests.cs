using System.Text;
using Mafesoft.Maui.PdfViewer.Sources;

namespace PdfViewer.Tests;

public sealed class DocumentLoaderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PdfViewer.Tests", Guid.NewGuid().ToString("N"));
    private readonly FakeFileSystem _fileSystem;

    public DocumentLoaderTests()
    {
        _fileSystem = new FakeFileSystem(Path.Combine(_root, "data"), Path.Combine(_root, "cache"));
        Directory.CreateDirectory(_fileSystem.AppDataDirectory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private DocumentLoader Loader(params IPdfSourceResolver[] resolvers) => new(resolvers, _fileSystem);

    private DocumentLoader Loader(FakeHttp http) => new([], _fileSystem) { Http = new HttpClient(http) };

    private static byte[] Pdf(string text) => Encoding.ASCII.GetBytes("%PDF-1.7\n" + text);

    [Fact]
    public async Task A_rooted_file_is_used_where_it_is()
    {
        var path = Path.Combine(_root, "contract.pdf");
        await File.WriteAllBytesAsync(path, Pdf("contract"));

        var resolved = await Loader().ResolveAsync(PdfSource.FromFile(path), null, CancellationToken.None);

        Assert.Equal(Path.GetFullPath(path), resolved);
        Assert.False(Directory.Exists(Loader().DocumentsDirectory));
    }

    [Fact]
    public async Task A_relative_file_is_resolved_against_the_app_data_folder()
    {
        Directory.CreateDirectory(Path.Combine(_fileSystem.AppDataDirectory, "docs"));
        var path = Path.Combine(_fileSystem.AppDataDirectory, "docs", "manual.pdf");
        await File.WriteAllBytesAsync(path, Pdf("manual"));

        var resolved = await Loader().ResolveAsync(PdfSource.FromFile("docs/manual.pdf"), null, CancellationToken.None);

        Assert.Equal(Path.GetFullPath(path), resolved);
    }

    [Fact]
    public async Task A_missing_file_is_not_found()
    {
        var exception = await Assert.ThrowsAsync<PdfLoadException>(
            () => Loader().ResolveAsync(PdfSource.FromFile("missing.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.NotFound, exception.Reason);
        Assert.Contains("missing.pdf", exception.Message);
    }

    [Fact]
    public async Task An_asset_is_copied_to_the_cache_with_its_content()
    {
        _fileSystem.Assets["contract.pdf"] = Pdf("contract");
        var progress = new List<double>();

        var resolved = await Loader().ResolveAsync(PdfSource.FromAsset("contract.pdf"), new SyncProgress(progress), CancellationToken.None);

        Assert.StartsWith(Loader().DocumentsDirectory, resolved);
        Assert.EndsWith(".pdf", resolved);
        Assert.Equal(Pdf("contract"), await File.ReadAllBytesAsync(resolved));
        Assert.Equal([1d], progress);
    }

    [Fact]
    public async Task The_same_asset_is_copied_once_and_a_different_one_gets_its_own_file()
    {
        _fileSystem.Assets["a.pdf"] = Pdf("same");
        _fileSystem.Assets["b.pdf"] = Pdf("same");
        _fileSystem.Assets["c.pdf"] = Pdf("other");
        var loader = Loader();

        var first = await loader.ResolveAsync(PdfSource.FromAsset("a.pdf"), null, CancellationToken.None);
        var again = await loader.ResolveAsync(PdfSource.FromAsset("a.pdf"), null, CancellationToken.None);
        var sameContent = await loader.ResolveAsync(PdfSource.FromAsset("b.pdf"), null, CancellationToken.None);
        var other = await loader.ResolveAsync(PdfSource.FromAsset("c.pdf"), null, CancellationToken.None);

        Assert.Equal(first, again);
        Assert.Equal(first, sameContent);
        Assert.NotEqual(first, other);
        Assert.Equal(2, Directory.GetFiles(loader.DocumentsDirectory).Length);
    }

    [Fact]
    public async Task An_open_copy_is_never_overwritten()
    {
        _fileSystem.Assets["contract.pdf"] = Pdf("contract");
        var loader = Loader();
        var path = await loader.ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None);

        // A renderer keeps the file open, as on the device, while another viewer opens the same asset.
        await using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var again = await loader.ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None);
            Assert.Equal(path, again);
        }

        Assert.Single(Directory.GetFiles(loader.DocumentsDirectory));
    }

    [Fact]
    public async Task Concurrent_copies_of_the_same_asset_end_in_one_file()
    {
        _fileSystem.Assets["big.pdf"] = Pdf(new string('x', 1_000_000));
        var loader = Loader();

        var paths = await Task.WhenAll(Enumerable.Range(0, 8).Select(
            _ => Task.Run(() => loader.ResolveAsync(PdfSource.FromAsset("big.pdf"), null, CancellationToken.None).AsTask())));

        Assert.Single(paths.Distinct());
        Assert.Single(Directory.GetFiles(loader.DocumentsDirectory));
    }

    [Fact]
    public async Task Asset_names_use_forward_slashes()
    {
        _fileSystem.Assets["docs/manual.pdf"] = Pdf("manual");

        var resolved = await Loader().ResolveAsync(PdfSource.FromAsset(@"docs\manual.pdf"), null, CancellationToken.None);

        Assert.Equal(Pdf("manual"), await File.ReadAllBytesAsync(resolved));
    }

    [Fact]
    public async Task A_missing_asset_is_not_found_and_says_where_assets_go()
    {
        var exception = await Assert.ThrowsAsync<PdfLoadException>(
            () => Loader().ResolveAsync(PdfSource.FromAsset("missing.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.NotFound, exception.Reason);
        Assert.Contains("Resources/Raw", exception.Message);
    }

    [Fact]
    public async Task A_cancelled_copy_leaves_no_file()
    {
        _fileSystem.Assets["contract.pdf"] = Pdf("contract");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Loader().ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, cancelled.Token).AsTask());

        Assert.False(Directory.Exists(Loader().DocumentsDirectory) && Directory.EnumerateFiles(Loader().DocumentsDirectory).Any());
    }

    [Fact]
    public async Task A_failed_copy_leaves_no_temporary_file()
    {
        var loader = Loader();

        await Assert.ThrowsAsync<IOException>(
            () => loader.CopyToCacheAsync(new FailingStream(), CancellationToken.None).AsTask());

        Assert.Empty(Directory.GetFiles(loader.DocumentsDirectory));
    }

    [Fact]
    public async Task Bytes_are_stored_once_in_the_cache()
    {
        var bytes = Pdf("generated");

        var first = await Loader().ResolveAsync(PdfSource.FromBytes(bytes), null, CancellationToken.None);
        var second = await Loader().ResolveAsync(PdfSource.FromBytes([.. bytes]), null, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.StartsWith(Loader().DocumentsDirectory, first);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(first));
    }

    [Fact]
    public async Task A_stream_is_copied_with_progress()
    {
        var bytes = new byte[200_000];
        Pdf("streamed").CopyTo(bytes, 0);
        var reports = new List<double>();
        var disposed = new DisposalStream(bytes);

        var path = await Loader().ResolveAsync(PdfSource.FromStream(() => disposed), new SyncProgress(reports), CancellationToken.None);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.True(disposed.IsDisposed);
        Assert.True(reports.Count > 2, "The copy reported no progress along the way.");
        Assert.Equal(reports.Order(), reports);
        Assert.Equal(1, reports[^1]);
    }

    [Fact]
    public async Task A_stream_of_unknown_length_reports_only_the_end()
    {
        var reports = new List<double>();

        var path = await Loader().ResolveAsync(
            PdfSource.FromStream(_ => Task.FromResult<Stream>(new ForwardOnlyStream(Pdf("forward")))),
            new SyncProgress(reports),
            CancellationToken.None);

        Assert.Equal(Pdf("forward"), await File.ReadAllBytesAsync(path));
        Assert.Equal([1d], reports);
    }

    [Fact]
    public async Task A_stream_on_a_file_opens_the_file_in_place()
    {
        var path = Path.Combine(_root, "local.pdf");
        await File.WriteAllBytesAsync(path, Pdf("local"));

        var resolved = await Loader().ResolveAsync(PdfSource.FromStream(() => File.OpenRead(path)), null, CancellationToken.None);

        Assert.Equal(Path.GetFullPath(path), resolved);
        Assert.False(Directory.Exists(Loader().DocumentsDirectory));
    }

    [Fact]
    public async Task A_stream_that_cannot_be_opened_is_not_found()
    {
        var failing = await Assert.ThrowsAsync<PdfLoadException>(() => Loader()
            .ResolveAsync(PdfSource.FromStream(() => throw new UnauthorizedAccessException("denied")), null, CancellationToken.None).AsTask());
        var missing = await Assert.ThrowsAsync<PdfLoadException>(() => Loader()
            .ResolveAsync(PdfSource.FromStream(_ => Task.FromResult<Stream>(null!)), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.NotFound, failing.Reason);
        Assert.Contains("denied", failing.Message);
        Assert.Equal(PdfLoadFailedReason.NotFound, missing.Reason);
    }

    [Fact]
    public async Task A_url_is_downloaded_to_the_cache_with_progress()
    {
        var bytes = new byte[300_000];
        Pdf("downloaded").CopyTo(bytes, 0);
        var http = new FakeHttp(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        var reports = new List<double>();

        var path = await Loader(http).ResolveAsync(PdfSource.FromUri("https://example.com/manual.pdf"), new SyncProgress(reports), CancellationToken.None);

        Assert.Equal(new Uri("https://example.com/manual.pdf"), Assert.Single(http.Requests));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.StartsWith(Loader().DocumentsDirectory, path);
        Assert.True(reports.Count > 2, "The download reported no progress along the way.");
        Assert.Equal(1, reports[^1]);
    }

    [Theory]
    [InlineData(404, PdfLoadFailedReason.NotFound)]
    [InlineData(410, PdfLoadFailedReason.NotFound)]
    [InlineData(500, PdfLoadFailedReason.Network)]
    [InlineData(403, PdfLoadFailedReason.Network)]
    public async Task An_error_status_tells_why_the_download_failed(int status, PdfLoadFailedReason reason)
    {
        var http = new FakeHttp(_ => new HttpResponseMessage((System.Net.HttpStatusCode)status));

        var exception = await Assert.ThrowsAsync<PdfLoadException>(() => Loader(http)
            .ResolveAsync(PdfSource.FromUri("https://example.com/manual.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(reason, exception.Reason);
        Assert.Contains(status.ToString(System.Globalization.CultureInfo.InvariantCulture), exception.Message);
    }

    [Fact]
    public async Task No_connection_is_a_network_failure()
    {
        var http = new FakeHttp(_ => throw new HttpRequestException("No such host is known."));

        var exception = await Assert.ThrowsAsync<PdfLoadException>(() => Loader(http)
            .ResolveAsync(PdfSource.FromUri("https://example.com/manual.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.Network, exception.Reason);
        Assert.IsType<HttpRequestException>(exception.InnerException);
    }

    [Fact]
    public async Task A_download_cancelled_halfway_leaves_nothing_behind()
    {
        using var cancellation = new CancellationTokenSource();
        var body = new StallingStream(Pdf("partial"), cancellation);
        var http = new FakeHttp(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StreamContent(body) });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Loader(http)
            .ResolveAsync(PdfSource.FromUri("https://example.com/manual.pdf"), null, cancellation.Token).AsTask());

        Assert.Empty(Directory.EnumerateFiles(Loader().DocumentsDirectory));
    }

    [Fact]
    public async Task Custom_resolvers_come_first_in_registration_order()
    {
        var path = Path.Combine(_root, "custom.pdf");
        await File.WriteAllBytesAsync(path, Pdf("custom"));
        var first = new Resolver(_ => path);
        var second = new Resolver(_ => throw new InvalidOperationException("not reached"));

        var resolved = await Loader(first, second).ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None);

        Assert.Equal(path, resolved);
        Assert.Equal(1, first.Calls);
        Assert.Equal(0, second.Calls);
    }

    [Fact]
    public async Task A_resolver_that_declines_leaves_the_source_to_the_built_in_ones()
    {
        _fileSystem.Assets["contract.pdf"] = Pdf("contract");
        var declining = new Resolver(_ => throw new InvalidOperationException("not reached"), canResolve: false);

        var resolved = await Loader(declining).ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None);

        Assert.Equal(Pdf("contract"), await File.ReadAllBytesAsync(resolved));
        Assert.Equal(0, declining.Calls);
    }

    [Fact]
    public async Task A_resolver_can_open_the_sources_of_later_versions()
    {
        var path = Path.Combine(_root, "downloaded.pdf");
        await File.WriteAllBytesAsync(path, Pdf("downloaded"));

        var resolved = await Loader(new Resolver(_ => path)).ResolveAsync(
            PdfSource.FromUri("https://example.com/manual.pdf"), null, CancellationToken.None);

        Assert.Equal(path, resolved);
    }

    [Fact]
    public async Task A_resolver_that_returns_no_file_reports_not_found()
    {
        var exception = await Assert.ThrowsAsync<PdfLoadException>(
            () => Loader(new Resolver(_ => Path.Combine(_root, "nothing.pdf")))
                .ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.NotFound, exception.Reason);
    }

    [Fact]
    public async Task A_resolver_that_fails_on_the_network_reports_network()
    {
        var exception = await Assert.ThrowsAsync<PdfLoadException>(
            () => Loader(new Resolver(_ => throw new HttpRequestException("offline")))
                .ResolveAsync(PdfSource.FromUri("https://example.com/manual.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.Network, exception.Reason);
        Assert.IsType<HttpRequestException>(exception.InnerException);
    }

    [Fact]
    public async Task The_reason_given_by_a_resolver_is_kept()
    {
        var exception = await Assert.ThrowsAsync<PdfLoadException>(
            () => Loader(new Resolver(_ => throw new PdfLoadException(PdfLoadFailedReason.Corrupted, "bad")))
                .ResolveAsync(PdfSource.FromAsset("contract.pdf"), null, CancellationToken.None).AsTask());

        Assert.Equal(PdfLoadFailedReason.Corrupted, exception.Reason);
        Assert.Equal("bad", exception.Message);
    }

    private sealed class FakeFileSystem(string appData, string cache) : IAppFileSystem
    {
        public Dictionary<string, byte[]> Assets { get; } = [];

        public string AppDataDirectory { get; } = appData;

        public string CacheDirectory { get; } = cache;

        public Task<Stream> OpenAppPackageFileAsync(string name)
            => Assets.TryGetValue(name, out var bytes)
                ? Task.FromResult<Stream>(new MemoryStream(bytes, writable: false))
                : Task.FromException<Stream>(new FileNotFoundException($"No asset {name}", name));
    }

    private sealed class Resolver(Func<PdfSource, string> resolve, bool canResolve = true) : IPdfSourceResolver
    {
        public int Calls { get; private set; }

        public bool CanResolve(PdfSource source) => canResolve;

        public ValueTask<string> ResolveToLocalFileAsync(PdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
        {
            Calls++;
            return ValueTask.FromResult(resolve(source));
        }
    }

    /// <summary>Records the reports on the calling thread, unlike <see cref="Progress{T}"/>.</summary>
    private sealed class SyncProgress(List<double> reports) : IProgress<double>
    {
        public void Report(double value) => reports.Add(value);
    }

    private sealed class FailingStream : MemoryStream
    {
        public FailingStream()
            : base(new byte[100])
        {
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => Position == 0 ? base.ReadAsync(buffer[..10], cancellationToken) : throw new IOException("The disk is full.");
    }

    /// <summary>Answers every request with the response the test gives, and remembers the addresses.</summary>
    private sealed class FakeHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class DisposalStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>A stream that cannot seek, so its length is unknown, as for a network stream.</summary>
    private sealed class ForwardOnlyStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();
    }

    /// <summary>Gives a first chunk, then cancels the download and waits as a stalled connection would.</summary>
    private sealed class StallingStream(byte[] first, CancellationTokenSource cancellation) : Stream
    {
        private bool _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent)
            {
                _sent = true;
                first.CopyTo(buffer);
                return first.Length;
            }

            await cancellation.CancelAsync();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
