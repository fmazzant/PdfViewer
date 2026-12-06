using System.Net;
using System.Security.Cryptography;

namespace Mafesoft.Maui.PdfViewer.Sources;

/// <summary>
/// Normalizes any <see cref="PdfSource"/> into a local seekable file (the Android renderer requires one).
/// The custom resolvers come first, in registration order; then the built-in sources: files, app assets, streams,
/// URLs and bytes.
/// </summary>
/// <remarks>
/// Everything that is not already a file on the device (an app asset, packed in the APK on Android; a stream; a
/// download; bytes) is copied to <c>{CacheDirectory}/PdfViewer/documents</c>, named by the SHA-256 of its content:
/// the same document is stored once and reused, a changed one gets a new file, and a file already open by another
/// viewer is never overwritten. A stream on a file is opened in place.
/// </remarks>
internal sealed class DocumentLoader(IEnumerable<IPdfSourceResolver> resolvers, IAppFileSystem fileSystem)
{
    private const int BufferSize = 81920;

    // One client for the whole app, as HttpClient is meant to be used; its own, so that the headers and the base
    // address of an HttpClient the app registers never reach the address of a document.
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromMinutes(5) };

    private readonly IPdfSourceResolver[] _resolvers = resolvers.ToArray();

    /// <summary>Downloads the URL sources. Tests replace it.</summary>
    internal HttpClient Http { get; init; } = SharedHttp;

    /// <summary>Custom resolvers first, in registration order; built-in sources afterwards.</summary>
    public IReadOnlyList<IPdfSourceResolver> Resolvers => _resolvers;

    /// <summary>The folder of the local copies.</summary>
    public string DocumentsDirectory => Path.Combine(fileSystem.CacheDirectory, "PdfViewer", "documents");

    /// <summary>Returns the path of a local file with the content of <paramref name="source"/>.</summary>
    /// <exception cref="PdfLoadException">The source cannot be found, or it is not supported yet.</exception>
    public async ValueTask<string> ResolveAsync(PdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var resolver in _resolvers)
        {
            if (resolver.CanResolve(source))
            {
                return await ResolveWithAsync(resolver, source, progress, cancellationToken).ConfigureAwait(false);
            }
        }

        return source switch
        {
            FilePdfSource file => ResolveFile(file),
            AssetPdfSource asset => await ResolveAssetAsync(asset, progress, cancellationToken).ConfigureAwait(false),
            BytesPdfSource bytes => await ResolveBytesAsync(bytes, progress, cancellationToken).ConfigureAwait(false),
            StreamPdfSource stream => await ResolveStreamAsync(stream, progress, cancellationToken).ConfigureAwait(false),
            UriPdfSource uri => await DownloadAsync(uri, progress, cancellationToken).ConfigureAwait(false),
            _ => throw new PdfLoadException(
                PdfLoadFailedReason.NotSupported,
                $"{source.GetType().Name} is not a source the viewer knows: register an IPdfSourceResolver for it."),
        };
    }

    private static async ValueTask<string> ResolveWithAsync(
        IPdfSourceResolver resolver, PdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        string path;
        try
        {
            path = await resolver.ResolveToLocalFileAsync(source, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not (PdfLoadException or OperationCanceledException))
        {
            var reason = exception is HttpRequestException ? PdfLoadFailedReason.Network : PdfLoadFailedReason.NotFound;
            throw new PdfLoadException(reason, $"{resolver.GetType().Name} could not resolve the document: {exception.Message}", exception);
        }

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            throw new PdfLoadException(
                PdfLoadFailedReason.NotFound,
                $"{resolver.GetType().Name} returned '{path}', which is not an existing file.");
        }

        return path;
    }

    private string ResolveFile(FilePdfSource source)
    {
        var path = Path.IsPathRooted(source.Path)
            ? source.Path
            : Path.Combine(fileSystem.AppDataDirectory, source.Path);

        if (!File.Exists(path))
        {
            throw new PdfLoadException(PdfLoadFailedReason.NotFound, $"The file '{path}' does not exist.");
        }

        return Path.GetFullPath(path);
    }

    private async ValueTask<string> ResolveAssetAsync(AssetPdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Stream stream;
        try
        {
            // The MAUI asset names use forward slashes on every platform.
            stream = await fileSystem.OpenAppPackageFileAsync(source.Name.Replace('\\', '/')).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new PdfLoadException(
                PdfLoadFailedReason.NotFound,
                $"The app has no asset '{source.Name}': add it to Resources/Raw with the build action MauiAsset.",
                exception);
        }

        await using (stream.ConfigureAwait(false))
        {
            var path = await CopyToCacheAsync(stream, cancellationToken).ConfigureAwait(false);
            progress?.Report(1);
            return path;
        }
    }

    private async ValueTask<string> ResolveBytesAsync(BytesPdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(source.Bytes, writable: false);
        var path = await CopyToCacheAsync(content, cancellationToken).ConfigureAwait(false);
        progress?.Report(1);
        return path;
    }

    private async ValueTask<string> ResolveStreamAsync(StreamPdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Stream stream;
        try
        {
            stream = await source.OpenStream(cancellationToken).ConfigureAwait(false)
                ?? throw new PdfLoadException(PdfLoadFailedReason.NotFound, "The stream of the document is null.");
        }
        catch (Exception exception) when (exception is not (PdfLoadException or OperationCanceledException))
        {
            var reason = exception is HttpRequestException ? PdfLoadFailedReason.Network : PdfLoadFailedReason.NotFound;
            throw new PdfLoadException(reason, $"The stream of the document cannot be opened: {exception.Message}", exception);
        }

        await using (stream.ConfigureAwait(false))
        {
            // A stream on a file of the device: the renderer opens the file itself, no copy needed.
            if (stream is FileStream { CanSeek: true } file && File.Exists(file.Name))
            {
                progress?.Report(1);
                return Path.GetFullPath(file.Name);
            }

            var length = stream.CanSeek ? stream.Length - stream.Position : (long?)null;
            var path = await CopyToCacheAsync(stream, cancellationToken, length, progress).ConfigureAwait(false);
            progress?.Report(1);
            return path;
        }
    }

    private async ValueTask<string> DownloadAsync(UriPdfSource source, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            // Headers first: the body is streamed to the cache, so a large document never sits in memory.
            response = await Http.GetAsync(source.Uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception)
        {
            throw new PdfLoadException(PdfLoadFailedReason.Network, $"{source.Uri} cannot be downloaded: {exception.Message}", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PdfLoadException(PdfLoadFailedReason.Network, $"{source.Uri} did not answer in time.", exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var reason = response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone
                    ? PdfLoadFailedReason.NotFound
                    : PdfLoadFailedReason.Network;
                throw new PdfLoadException(reason, $"{source.Uri} answered {(int)response.StatusCode} {response.ReasonPhrase}.");
            }

            try
            {
                var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using (body.ConfigureAwait(false))
                {
                    var path = await CopyToCacheAsync(body, cancellationToken, response.Content.Headers.ContentLength, progress).ConfigureAwait(false);
                    progress?.Report(1);
                    return path;
                }
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException && !cancellationToken.IsCancellationRequested)
            {
                throw new PdfLoadException(PdfLoadFailedReason.Network, $"The download of {source.Uri} broke off: {exception.Message}", exception);
            }
            catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new PdfLoadException(PdfLoadFailedReason.Network, $"The download of {source.Uri} stopped answering.", exception);
            }
        }
    }

    /// <summary>Copies a stream to a file named by the hash of its content, unless that file is already there.</summary>
    /// <param name="content">The content of the document.</param>
    /// <param name="cancellationToken">Stops the copy; the partial file is deleted.</param>
    /// <param name="length">The length of the content, when it is known: progress is reported against it.</param>
    /// <param name="progress">Receives the share copied so far, from 0 to 1.</param>
    internal async ValueTask<string> CopyToCacheAsync(
        Stream content, CancellationToken cancellationToken, long? length = null, IProgress<double>? progress = null)
    {
        var directory = DocumentsDirectory;
        Directory.CreateDirectory(directory);

        // A unique temporary name: two viewers copying at the same time never write the same file.
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            string hash;
            var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
            await using (file.ConfigureAwait(false))
            {
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[BufferSize];
                long copied = 0;
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    sha.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    copied += read;
                    if (length is > 0)
                    {
                        progress?.Report(Math.Min(1, (double)copied / length.Value));
                    }
                }

                hash = Convert.ToHexStringLower(sha.GetHashAndReset());
            }

            var path = Path.Combine(directory, hash + ".pdf");
            if (!File.Exists(path))
            {
                try
                {
                    File.Move(temporary, path);
                }
                catch (IOException) when (File.Exists(path))
                {
                    // Another viewer copied the same document a moment earlier: the content is the same.
                }
            }

            return path;
        }
        finally
        {
            // Gone after the move; otherwise the copy was not needed, or it failed.
            File.Delete(temporary);
        }
    }
}
