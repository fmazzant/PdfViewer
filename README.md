# PdfViewer

**PdfViewer is a cross-platform PDF viewer control for .NET MAUI.** A single rendering engine gives the same experience on Android, iOS, macOS and Windows, and one line of XAML is enough to use it. It includes a scrollable page thumbnails panel that you can place at the top, left, right or bottom of the viewer.

> [!NOTE]
> PdfViewer is under active development and not yet published. Version 1.0.0 is the first release (`Mafesoft.Maui.PdfViewer`, all four platforms); the other features arrive in the next minor versions, see the [roadmap](#roadmap). Versions follow [semantic versioning](https://semver.org): major.minor.patch.

## Why PdfViewer

Showing a PDF in a MAUI app today means choosing between two uncomfortable options: complete but expensive commercial components, or home-made solutions that behave differently on each platform (on Android, for example, `WebView` does not display PDFs at all). PdfViewer aims to be the reference open source viewer for MAUI: free, light and the same everywhere.

### Design principles

- **One line to start.** `<pdf:PdfViewer Source="contract.pdf" />` is enough.
- **One engine.** Native code only turns a page into an image. Scrolling, zoom, gestures, thumbnails and navigation are written once in MAUI, so they behave the same everywhere.
- **No external dependencies.** The PDF engines already in the operating system do the rendering: no native libraries to ship, no growth in app size.
- **Smooth with huge documents.** Page virtualization, a memory-capped cache and progressive rendering (a draft first, then full quality).
- **Every platform from the start.** Android, iOS, macOS and Windows are supported from 1.0.0; Android and iOS are the reference platforms for quality and testing, and desktop input (mouse, wheel, keyboard) is refined in 1.2.0.

Version 1.x is a **viewer**: opening, scrolling, zooming, navigating, thumbnails, password-protected documents. Annotations, signatures and form filling are out of scope, but an overlay layer is already part of the design so they can be built on it later.

## Getting started

Register the viewer in `MauiProgram.cs`:

```csharp
builder
    .UseMauiApp<App>()
    .UsePdfViewer();
```

### Level 1: one line

```xml
<ContentPage xmlns:pdf="http://mafesoft.com/maui/pdfviewer">
    <pdf:PdfViewer Source="contract.pdf" />
</ContentPage>
```

`Source` accepts a string: an absolute `http`/`https` URL, a rooted file path, or the name of a file in `Resources/Raw` (build action `MauiAsset`).

### Level 2: binding and options

```xml
<pdf:PdfViewer x:Name="Viewer"
               Source="{Binding Document}"
               CurrentPage="{Binding Page, Mode=TwoWay}"
               ScrollMode="Vertical"
               PageSpacing="8"
               MaxZoom="5"
               NightMode="{Binding NightMode}"
               ShowThumbnailsButton="True"
               ThumbnailsPosition="Left"
               PasswordRequested="OnPasswordRequested"
               DocumentLoaded="OnDocumentLoaded" />
```

### Level 3: from code

```csharp
await Viewer.LoadAsync(PdfSource.FromUri("https://example.com/manual.pdf"));
await Viewer.GoToPageAsync(12);
Viewer.ZoomTo(2.0);
```

### Sources

| Source | Example | Notes |
|---|---|---|
| App asset | `"contract.pdf"` | File in `Resources/Raw` (`MauiAsset`) |
| Local file | `PdfSource.FromFile(path)` | Absolute, or relative to `FileSystem.AppDataDirectory` |
| Stream | `PdfSource.FromStream(() => stream)` | Copied to the cache if it is not seekable |
| URL | `PdfSource.FromUri(uri)` | Downloaded to the cache, with progress and cancellation |
| Bytes | `PdfSource.FromBytes(bytes)` | For PDFs generated on the fly |

## Thumbnails panel

The viewer includes a button that opens a panel with a thumbnail of every page. The panel scrolls through the whole document, highlights the current page and goes to the page you tap. You decide whether to show the button and on which side the panel opens.

| Position | Layout | Suits |
|---|---|---|
| `Top`, `Bottom` (default) | Horizontal strip | Phones held upright |
| `Left`, `Right` | Vertical column | Tablets and desktops |

On phones the panel covers the page and closes after a choice; on tablets and desktops it sits beside the page and stays open. Thumbnails share the viewer's render queue at a lower priority than the visible pages, so even with 1,000 pages the panel opens immediately and fills in as you scroll.

```xml
<!-- Built-in button, panel on the left -->
<pdf:PdfViewer Source="manual.pdf" ThumbnailsPosition="Left" />

<!-- No button: the app opens the panel -->
<pdf:PdfViewer Source="manual.pdf"
               ShowThumbnailsButton="False"
               IsThumbnailsOpen="{Binding ShowThumbnails}" />
```

For fully custom layouts there is also a separate control: `<pdf:PdfThumbnails Viewer="{x:Reference Viewer}" />`.

## Platforms

| Feature | Android | iOS | macOS | Windows |
|---|---|---|---|---|
| Renderer | `PdfRenderer` | PDFKit | PDFKit (Mac Catalyst) | `Windows.Data.Pdf` |
| Minimum version | Android 5.0 (API 21) | iOS 15 | macOS via Mac Catalyst 15 | Windows 10 1809 |
| Page rendering | yes | yes | yes | yes |
| Password | Android 15+ | yes | yes | yes |
| Text and search | Android 15+ | yes | yes | alternative renderer |
| Test priority | high | high | medium | medium |
| Available from | 1.0.0 | 1.0.0 | 1.0.0 | 1.0.0 |

All renderers are part of the operating system: none adds a dependency. See [docs/platforms.md](docs/platforms.md) for the details.

## Documentation

- [Getting started](docs/getting-started.md): registration, sources, events
- [API reference](docs/api.md): properties, events, methods, thumbnails
- [Architecture](docs/architecture.md): components and rendering strategy
- [Platforms](docs/platforms.md): what each native renderer can and cannot do
- [Extending PdfViewer](docs/extending.md): custom renderers, sources and overlays

## Repository layout

The project uses the short name `PdfViewer`; the assembly, root namespace and NuGet package it produces are named `Mafesoft.Maui.PdfViewer`.

```
PdfViewer/
├── PdfViewer.slnx
├── src/
│   └── PdfViewer/                 # the library (net10.0, Android, iOS, Mac Catalyst, Windows)
│       ├── Controls/              # PdfViewer, PdfThumbnails, enums, event args
│       ├── Layout/                # Viewport: page positions from page sizes
│       ├── Rendering/             # IPdfPageRenderer, RenderScheduler, PDFKit renderer (iOS + Mac Catalyst)
│       ├── Caching/               # PageCache (LRU, memory limit)
│       ├── Sources/               # PdfSource, DocumentLoader, IPdfSourceResolver
│       ├── Gestures/              # pinch, pan, double tap, inertia
│       ├── Overlays/              # IPdfPageOverlay
│       ├── Hosting/               # UsePdfViewer(), PdfViewerOptions
│       └── Platforms/             # Android and Windows renderers
├── tests/
│   └── PdfViewer.Tests/           # layout, sources, control (unit tests)
├── samples/
│   └── PdfViewer.Sample/          # .NET MAUI app (Android, iOS, macOS, Windows)
├── assets/test-pdfs/              # test documents
└── docs/
```

The `net10.0` target holds the platform-independent engine and is what the unit tests run against. Device tests on emulators (`tests/PdfViewer.DeviceTests`) come with the renderers.

## Building

Requires the .NET 10 SDK (pinned in `global.json`) and the .NET MAUI workload.

```bash
dotnet workload restore
dotnet build PdfViewer.slnx
dotnet test  PdfViewer.slnx
```

The Windows target builds only on Windows; iOS and Mac Catalyst build on Windows and macOS, and need a Mac to run.

## Roadmap

| Version | Scope |
|---|---|
| 1.0.0 | Android, iOS, macOS and Windows renderers: open from file and asset, virtualized vertical scrolling, pinch zoom, double tap |
| 1.1.0 | Every source (stream, URL, bytes), memory-capped cache, progressive rendering, `CurrentPage` binding |
| 1.2.0 | Desktop input on macOS and Windows: mouse wheel, trackpad zoom, Ctrl+wheel, keyboard shortcuts |
| 1.3.0 | Thumbnails button and panel (Top/Left/Right/Bottom), `PdfThumbnails`, night mode, passwords, horizontal and single-page scroll modes |
| 1.4.0 | Overlays; text search on iOS, macOS and Android 15+ |
| Later | Tiled rendering for very high zoom, alternative cross-platform renderer, annotations, form filling |

The whole public API is declared from 1.0.0, so later versions fill it in without breaking changes.

## License

[MIT](LICENSE) © Federico Mazzanti
