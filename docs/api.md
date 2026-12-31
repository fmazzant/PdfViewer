# API reference

All public types are in the `Mafesoft.Maui.PdfViewer` namespace and in the XAML namespace `http://mafesoft.com/maui/pdfviewer`. `UsePdfViewer()` is in `Microsoft.Maui.Hosting`, next to `UseMauiApp`.

## PdfViewer

### Properties

All of them are bindable, except `Overlays`, a collection.

| Property | Type | Default | Description |
|---|---|---|---|
| `Source` | `PdfSource` | null | The document to show |
| `CurrentPage` | `int` | 1 | The current page, starting from 1: the one that takes most of the window. Two-way by default; setting it scrolls to the page |
| `PageCount` | `int` | 0 | Read-only. Number of pages of the open document |
| `Zoom` | `double` | 1 | Zoom factor; 1 is the page as `FitMode` sizes it. Two-way: pinching and double tapping change it. Kept between `MinZoom` and `MaxZoom` |
| `MinZoom` | `double` | 1 | Smallest zoom factor |
| `MaxZoom` | `double` | 5 | Largest zoom factor |
| `ScrollMode` | `PdfScrollMode` | `Vertical` | `Vertical`, `Horizontal`, `SinglePage` (one whole page per screen; the viewer settles on a page after every swipe, unless it is zoomed in) |
| `FitMode` | `PdfFitMode` | `Width` | `Width` (the page fills the width), `Page` (the whole page is visible) |
| `PageSpacing` | `double` | 8 | Space between pages |
| `BackgroundImageSource` | `ImageSource` | null | An image behind the pages, in place of the background color (`BackgroundColor`, a dark gray by default); also in night mode |
| `BackgroundImageAspect` | `Aspect` | `AspectFill` | How the background image fills the viewer |
| `NightMode` | `bool` | false | Inverted page colors and a dark background, for reading in the dark. Applied while drawing, without rendering again; overlays keep their colors |
| `ShowPageIndicator` | `bool` | true | Shows the current page and the page count at the top of the pages while they scroll; it fades out about a second after they rest |
| `PageIndicatorFormat` | `string` | `"{0} / {1}"` | Text of the page indicator: `{0}` is the current page, `{1}` the page count, e.g. `"Page {0} of {1}"` |
| `ShowThumbnailsButton` | `bool` | true | Shows the round button that opens and closes the thumbnails panel, once a document is open. Without it the app opens the panel, which then sits beside the pages on every device and stays open after a choice |
| `ThumbnailsPosition` | `PdfThumbnailsPosition` | `Bottom` | `Top`, `Left`, `Right`, `Bottom`: where the panel opens |
| `IsThumbnailsOpen` | `bool` | false | Whether the panel is open. Two-way, so the app can open and close it. On phones, with the button, the panel covers the pages and closes after a choice; elsewhere it sits beside them. `ShowThumbnailsButton="False"` with `IsThumbnailsOpen="True"` keeps the thumbnails always visible |
| `ThumbnailSize` | `double` | NaN | Width of the thumbnails; NaN means 96 on phones, 128 on tablets and desktops |
| `ShowLoadingIndicator` | `bool` | true | Shows a loading indicator in the middle of the viewer while a document loads: a spinner while the size is unknown, then a progress bar with the percentage. Turn it off to show one of the app's own |
| `IsLoading` | `bool` | false | Read-only. True while loading or downloading |
| `LoadingProgress` | `double` | 0 | Read-only. How much of the document is downloaded or copied, from 0 to 1; 0 while the length is unknown, 1 once the document is open |
| `Overlays` | `IList<IPdfPageOverlay>` | empty | Layers drawn on top of the pages, see [overlays](extending.md#overlays) |

The enums carry the `Pdf` prefix so they do not clash with `Microsoft.Maui.Controls.ScrollMode`; in XAML you write the plain value, e.g. `ScrollMode="Horizontal"`.

### Events

| Event | Arguments | Raised when |
|---|---|---|
| `DocumentLoaded` | `Document` (`PageCount`, `Title`, `Author`) | The document is open |
| `PageChanged` | `OldPage`, `NewPage` | `CurrentPage` changes |
| `PasswordRequested` | `IsRetry`, `Password`, `Deferral` | The document is protected |
| `LoadFailed` | `Reason`, `Exception` | The document cannot be opened |

`PdfLoadFailedReason`: `Corrupted`, `Network`, `WrongPassword`, `NotSupported`, `NotFound`.

### Methods

| Method | Description |
|---|---|
| `LoadAsync(PdfSource, CancellationToken)` | Opens a document. Same as setting `Source`, but awaitable: it ends when `DocumentLoaded` or `LoadFailed` is raised, and does not throw for a document that cannot be opened |
| `GoToPageAsync(int page, bool animate = true)` | Scrolls to a page, starting from 1; out-of-range values are clamped. Ends when the page is on screen. Setting `CurrentPage` scrolls too, without animation |
| `ZoomTo(double zoom)` | Sets the zoom, clamped between `MinZoom` and `MaxZoom`, around the center of the viewer |

## PdfThumbnails

The thumbnails of a viewer as a separate control, for layouts the built-in panel does not cover.

```xml
<pdf:PdfViewer x:Name="Viewer" Source="manual.pdf" ShowThumbnailsButton="False" />
<pdf:PdfThumbnails Viewer="{x:Reference Viewer}" Orientation="Vertical" />
```

| Property | Type | Default | Description |
|---|---|---|---|
| `Viewer` | `PdfViewer` | null | The viewer whose pages are shown |
| `Orientation` | `ScrollOrientation` | `Horizontal` | Scroll direction of the strip |

It highlights the current page, keeps it in view and goes to the page you tap. The width of the thumbnails and night mode are the viewer's (`ThumbnailSize`, `NightMode`).

## PdfSource

| Member | Description |
|---|---|
| `FromFile(string path)` | A file on the device |
| `FromAsset(string name)` | A file in `Resources/Raw` |
| `FromStream(Func<Stream>)`, `FromStream(Func<CancellationToken, Task<Stream>>)` | A stream opened on demand |
| `FromUri(Uri)`, `FromUri(string)` | A document to download |
| `FromBytes(byte[])` | A document in memory |
| `FromString(string)`, implicit conversion | Recognizes a URL, a path or an asset name |

The concrete types (`FilePdfSource`, `AssetPdfSource`, `StreamPdfSource`, `UriPdfSource`, `BytesPdfSource`) are public so that [custom resolvers](extending.md#custom-sources) can inspect them.

## PdfViewerOptions

| Member | Default | Description |
|---|---|---|
| `CacheMemoryLimit` | computed | Upper bound of the memory used by the images of the pages off screen, in bytes. Default: an eighth of the memory available to the app, between 32 and 256 MB |
| `MaxRenderSize` | 4096 | Longest side of a rendered page, in pixels |
| `UseRenderer<T>()` | platform renderer | Replaces the renderer |
| `AddSourceResolver<T>()` | none | Adds a resolver for custom sources |
