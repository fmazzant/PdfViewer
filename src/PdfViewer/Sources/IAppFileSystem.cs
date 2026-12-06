namespace Mafesoft.Maui.PdfViewer.Sources;

/// <summary>
/// The folders and the packaged files of the app, as the document loader needs them. A seam over
/// <see cref="Microsoft.Maui.Storage.FileSystem"/>, so the loader runs in the unit tests without a device.
/// </summary>
internal interface IAppFileSystem
{
    /// <summary>The folder of the app's own data: relative file paths are resolved against it.</summary>
    string AppDataDirectory { get; }

    /// <summary>The cache folder of the app: the local copies of the documents go in a folder of their own in it.</summary>
    string CacheDirectory { get; }

    /// <summary>Opens a file shipped with the app (<c>Resources/Raw</c>, build action <c>MauiAsset</c>).</summary>
    /// <exception cref="FileNotFoundException">The app has no such file.</exception>
    Task<Stream> OpenAppPackageFileAsync(string name);
}

/// <summary>The file system of the device, from .NET MAUI.</summary>
internal sealed class MauiAppFileSystem : IAppFileSystem
{
    public string AppDataDirectory => Microsoft.Maui.Storage.FileSystem.Current.AppDataDirectory;

    public string CacheDirectory => Microsoft.Maui.Storage.FileSystem.Current.CacheDirectory;

    public Task<Stream> OpenAppPackageFileAsync(string name)
        => Microsoft.Maui.Storage.FileSystem.Current.OpenAppPackageFileAsync(name);
}
