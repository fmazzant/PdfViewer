# Getting started

## Install and register

Add the `Mafesoft.Maui.PdfViewer` package and register the viewer in `MauiProgram.cs`:

```csharp
builder
    .UseMauiApp<App>()
    .UsePdfViewer();
```

`UsePdfViewer()` registers the renderer of the current platform. Every option is optional:

```csharp
builder.UsePdfViewer(o =>
{
    o.CacheMemoryLimit = 64 * 1024 * 1024;   // default: computed from the memory available to the app
    o.MaxRenderSize = 4096;                  // longest side of a rendered page, in pixels
});
```

## Show a document

Declare the XAML namespace once per page; every public control lives in it.

```xml
<ContentPage xmlns:pdf="http://mafesoft.com/maui/pdfviewer">
    <pdf:PdfViewer Source="contract.pdf" />
</ContentPage>
```

From code:

```csharp
await Viewer.LoadAsync(PdfSource.FromUri("https://example.com/manual.pdf"));
await Viewer.GoToPageAsync(12);
Viewer.ZoomTo(2.0);
```

## Sources

`Source` is a `PdfSource`. A string converts implicitly, in XAML and in C#:

| String | Becomes |
|---|---|
| `https://...` or `http://...` | `PdfSource.FromUri(...)`: downloaded to the cache |
| A rooted path, e.g. `/data/.../file.pdf` | `PdfSource.FromFile(...)` |
| Anything else, e.g. `contract.pdf` | `PdfSource.FromAsset(...)`: a file in `Resources/Raw` |

The factory methods cover the other cases:

```csharp
PdfSource.FromFile(path);                       // absolute, or relative to FileSystem.AppDataDirectory
PdfSource.FromAsset("docs/contract.pdf");       // Resources/Raw/docs/contract.pdf
PdfSource.FromStream(() => File.OpenRead(p));   // a file stream is opened in place, any other is copied
PdfSource.FromStream(ct => api.DownloadAsync(id, ct));
PdfSource.FromUri(new Uri("https://example.com/manual.pdf"));
PdfSource.FromBytes(bytes);                     // a PDF generated on the fly
```

Every source ends up as a local, seekable file before the renderer opens it: the Android renderer requires one. Streams that are not on a file, downloads and bytes are stored in `{CacheDirectory}/PdfViewer/documents`, once per content. For authenticated downloads or encrypted files, see [custom sources](extending.md#custom-sources).

### Downloads

While a document loads, the viewer shows an indicator in its middle: a spinner while the size is unknown, then a progress bar with the percentage. To show your own instead, set `ShowLoadingIndicator="False"` and bind to `IsLoading` and `LoadingProgress`, which goes from 0 to 1. A download without a known length stays at 0 until it ends: show an indeterminate indicator with `IsLoading` then.

```xml
<ProgressBar Progress="{Binding Source={x:Reference Viewer}, Path=LoadingProgress}"
             IsVisible="{Binding Source={x:Reference Viewer}, Path=IsLoading}" />
```

To cancel, pass a token to `LoadAsync`; setting another `Source` cancels the load in progress too. A failed download raises `LoadFailed` with `Network`, or `NotFound` for a 404.

## Navigation and zoom

```xml
<pdf:PdfViewer x:Name="Viewer" CurrentPage="{Binding Page, Mode=TwoWay}" />
```

`CurrentPage` is the page that takes most of the window; it follows the scroll, and setting it scrolls to the page. `GoToPageAsync` does the same with an animation. A pinch zooms around the fingers and a double tap zooms in around the point, or back out; `Zoom` is two-way, between `MinZoom` and `MaxZoom`. In `ScrollMode="SinglePage"` the viewer settles on one page after every swipe, unless the page is zoomed in.

## Events

```csharp
Viewer.DocumentLoaded += (_, e) => Title = e.Document.Title ?? $"{e.Document.PageCount} pages";
Viewer.PageChanged    += (_, e) => Debug.WriteLine($"{e.OldPage} -> {e.NewPage}");
Viewer.LoadFailed     += (_, e) => ShowError(e.Reason);   // Corrupted, Network, WrongPassword, NotSupported, NotFound
```

### Password-protected documents

`PasswordRequested` is raised when the document is protected; `IsRetry` tells you the previous password was wrong. To ask the user, assign a task to `Deferral`: the viewer waits for it before reading `Password`.

```csharp
void OnPasswordRequested(object? sender, PdfPasswordRequestedEventArgs e)
{
    e.Deferral = AskAsync();

    async Task AskAsync()
        => e.Password = await DisplayPromptAsync("Protected document", e.IsRetry ? "Wrong password, try again" : "Password");
}
```

Leaving `Password` null gives up, and `LoadFailed` is raised with `WrongPassword`. Before Android 15 the system renderer cannot open protected documents: `LoadFailed` is raised with `NotSupported`.
