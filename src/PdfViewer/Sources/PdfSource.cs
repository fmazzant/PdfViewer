using System.ComponentModel;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Where a document comes from: a file, an app asset, a stream, a URL or a byte array.
/// </summary>
/// <remarks>
/// A string converts implicitly, in code and in XAML: absolute <c>http</c>/<c>https</c> URLs become
/// <see cref="FromUri(Uri)"/>, rooted paths become <see cref="FromFile"/>, anything else is the name of
/// an app asset in <c>Resources/Raw</c>.
/// </remarks>
[TypeConverter(typeof(PdfSourceTypeConverter))]
public abstract class PdfSource
{
    private protected PdfSource()
    {
    }

    /// <summary>A file on the device. Relative paths are resolved against <c>FileSystem.AppDataDirectory</c>.</summary>
    public static PdfSource FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new FilePdfSource(path);
    }

    /// <summary>A file shipped with the app in <c>Resources/Raw</c> (build action <c>MauiAsset</c>).</summary>
    public static PdfSource FromAsset(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new AssetPdfSource(name);
    }

    /// <summary>A stream, opened when the document is loaded. Copied to the cache if it is not seekable.</summary>
    public static PdfSource FromStream(Func<CancellationToken, Task<Stream>> openStream)
    {
        ArgumentNullException.ThrowIfNull(openStream);
        return new StreamPdfSource(openStream);
    }

    /// <summary>A stream, opened when the document is loaded. Copied to the cache if it is not seekable.</summary>
    public static PdfSource FromStream(Func<Stream> openStream)
    {
        ArgumentNullException.ThrowIfNull(openStream);
        return new StreamPdfSource(_ => Task.FromResult(openStream()));
    }

    /// <summary>A document to download. It is saved to the cache, with progress and cancellation.</summary>
    public static PdfSource FromUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
        {
            throw new ArgumentException("The URI must be absolute.", nameof(uri));
        }

        return new UriPdfSource(uri);
    }

    /// <summary>A document to download. It is saved to the cache, with progress and cancellation.</summary>
    public static PdfSource FromUri(string uri) => FromUri(new Uri(uri, UriKind.Absolute));

    /// <summary>A document in memory, e.g. a PDF generated on the fly.</summary>
    public static PdfSource FromBytes(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return new BytesPdfSource(bytes);
    }

    /// <summary>Recognizes a URL, a path or an asset name.</summary>
    public static PdfSource FromString(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return new UriPdfSource(uri);
        }

        return Path.IsPathRooted(value) ? new FilePdfSource(value) : new AssetPdfSource(value);
    }

    /// <summary>Converts a string with <see cref="FromString"/>.</summary>
    public static implicit operator PdfSource(string value) => FromString(value);
}

/// <summary>A file on the device.</summary>
public sealed class FilePdfSource : PdfSource
{
    internal FilePdfSource(string path) => Path = path;

    /// <summary>The path of the file.</summary>
    public string Path { get; }
}

/// <summary>A file shipped with the app in <c>Resources/Raw</c>.</summary>
public sealed class AssetPdfSource : PdfSource
{
    internal AssetPdfSource(string name) => Name = name;

    /// <summary>The logical name of the asset.</summary>
    public string Name { get; }
}

/// <summary>A stream opened on demand.</summary>
public sealed class StreamPdfSource : PdfSource
{
    internal StreamPdfSource(Func<CancellationToken, Task<Stream>> openStream) => OpenStream = openStream;

    /// <summary>Opens the stream; the viewer disposes it.</summary>
    public Func<CancellationToken, Task<Stream>> OpenStream { get; }
}

/// <summary>A document to download.</summary>
public sealed class UriPdfSource : PdfSource
{
    internal UriPdfSource(Uri uri) => Uri = uri;

    /// <summary>The address of the document.</summary>
    public Uri Uri { get; }
}

/// <summary>A document in memory.</summary>
public sealed class BytesPdfSource : PdfSource
{
    internal BytesPdfSource(byte[] bytes) => Bytes = bytes;

    /// <summary>The content of the document.</summary>
    public byte[] Bytes { get; }
}
