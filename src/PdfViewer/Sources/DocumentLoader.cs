using System.Security.Cryptography;

namespace Mafesoft.Maui.PdfViewer.Sources;

/// <summary>
/// Normalizes any <see cref="PdfSource"/> into a local seekable file (the Android renderer requires one).
/// The custom resolvers come first, in registration order; then the built-in sources: files and app assets.
/// Streams, URLs and bytes arrive in 1.1.0.
/// </summary>
/// <remarks>
/// An app asset is not a file on every platform (on Android it is packed, often compressed, in the APK), so it is
/// copied to <c>{CacheDirectory}/PdfViewer/documents</c>, named by the SHA-256 of its content: the same document is
/// copied once and reused, a changed one gets a new file, and a file already open by another viewer is never
/// overwritten.
/// </remarks>
internal sealed class DocumentLoader(IEnumerable<IPdfSourceResolver> resolvers, IAppFileSystem fileSystem)
{
    private const int BufferSize = 81920;

    private readonly IPdfSourceResolver[] _resolvers = resolvers.ToArray();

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
            _ => throw new PdfLoadException(
                PdfLoadFailedReason.NotSupported,
                $"{source.GetType().Name} arrives in 1.1.0: register an IPdfSourceResolver to open it now."),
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

    /// <summary>Copies a stream to a file named by the hash of its content, unless that file is already there.</summary>
    internal async ValueTask<string> CopyToCacheAsync(Stream content, CancellationToken cancellationToken)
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
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    sha.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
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
