# PdfViewer

[![NuGet](https://img.shields.io/nuget/v/Mafesoft.Maui.PdfViewer?style=flat-square&label=nuget)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer)
[![Downloads](https://img.shields.io/nuget/dt/Mafesoft.Maui.PdfViewer?style=flat-square&label=downloads)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer)
[![Build](https://img.shields.io/github/actions/workflow/status/fmazzant/PdfViewer/ci.yml?branch=main&style=flat-square&label=build)](https://github.com/fmazzant/PdfViewer/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](LICENSE)
[![CodeQL](https://img.shields.io/github/actions/workflow/status/fmazzant/PdfViewer/codeql.yml?branch=main&style=flat-square&label=codeql)](https://github.com/fmazzant/PdfViewer/actions/workflows/codeql.yml)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square)](#packages)
[![Platforms](https://img.shields.io/badge/platforms-Android%20%7C%20iOS%20%7C%20macOS%20%7C%20Windows-lightgrey?style=flat-square)](#platforms)

**PdfViewer** is a cross-platform PDF viewer control for .NET MAUI. A single rendering engine gives the same
experience on Android, iOS, macOS and Windows, and one line of XAML is enough to use it:
`<pdf:PdfViewer Source="contract.pdf" />`. The PDF engines already in the operating system draw the pages, so the
viewer adds no native library to the app. It includes a scrollable page thumbnails panel that you can place at the
top, left, right or bottom of the viewer.

> **Status:** 1.0.0 builds for every platform and its engine is covered by unit tests, but it has not been verified
> on devices yet: Android ([#1](https://github.com/fmazzant/PdfViewer/issues/1)), iOS and Mac Catalyst ([#2](https://github.com/fmazzant/PdfViewer/issues/2)) and Windows
> ([#3](https://github.com/fmazzant/PdfViewer/issues/3), where only the renderer was smoke-tested). Reports from real devices are welcome.

The changes of every release are listed in the [CHANGELOG](CHANGELOG.md). To report a security problem, read the
[security policy](SECURITY.md).

If PdfViewer is useful to you, consider [supporting the project](#support). ☕

## Table of contents

- [Why PdfViewer](#why-pdfviewer)
- [Comparison with the alternatives](#comparison-with-the-alternatives)
- [Features](#features)
- [Packages](#packages)
- [Installation](#installation)
- [Quick start](#quick-start)
- [Sources](#sources)
- [Thumbnails panel](#thumbnails-panel)
- [Platforms](#platforms)
- [How it works](#how-it-works)
- [Extending PdfViewer](#extending-pdfviewer)
- [Documentation](#documentation)
- [Build and test](#build-and-test)
- [Support](#support)
- [License](#license)

## Why PdfViewer

Showing a PDF in a MAUI app today means choosing between complete but expensive commercial components, or home-made
solutions that behave differently on each platform (on Android, for example, `WebView` does not display PDFs at all).
PdfViewer aims to be the reference open source viewer for MAUI: free, light and the same everywhere.

- **One line to start.** `<pdf:PdfViewer Source="contract.pdf" />` is enough.
- **One engine.** Native code only turns a page into an image. Scrolling, zoom, gestures, thumbnails and navigation
  are written once in MAUI, so they behave the same everywhere.
- **No external dependencies.** The PDF engines of the operating system do the rendering: no native libraries to ship,
  no growth in app size.
- **Smooth with huge documents.** Page virtualization, a memory-capped cache of the pages off screen, and the
  current image kept on screen, scaled, while a sharper one renders.
- **Every platform from the start.** Android, iOS, macOS and Windows from 1.0.0; Android and iOS are the reference
  platforms for quality and testing, and their verification on devices is in progress.

PdfViewer is a **viewer**: opening, scrolling, zooming, navigating, thumbnails, password-protected documents.
Annotations, signatures and form filling are out of scope, but an overlay layer draws on top of the pages so they can
be built on it.

## Comparison with the alternatives

| | Commercial components | `WebView` or the system app | PdfViewer |
|---|---|---|---|
| Cost | License per developer | Free | Free, MIT |
| Same behavior on every platform | Yes | No: each platform its own viewer, none in Android's `WebView` | Yes: one engine in MAUI code |
| Inside the app's page | Yes | `WebView` yes, the system app no | Yes |
| Native libraries in the app | Often | None | None |
| Thumbnails, page navigation, binding | Yes | No | Yes |

## Features

| Feature | Description | Version |
|---|---|---|
| Rendering on every platform | Android `PdfRenderer`, PDFKit on iOS and macOS, `Windows.Data.Pdf` | 1.0.0 |
| Every source | Files, `MauiAsset` files in `Resources/Raw`, streams, URLs with progress and cancellation, bytes | 1.0.0 |
| Virtualized scrolling | The layout from the page sizes alone; vertical, horizontal and single-page scrolling | 1.0.0 |
| Gestures | Pinch zoom, double tap, pan with inertia | 1.0.0 |
| Memory-capped cache | The pages off screen kept under a memory ceiling, emptied when the system is short of memory | 1.0.0 |
| `CurrentPage` binding | Two-way, with `PageChanged`; setting it scrolls to the page | 1.0.0 |
| Passwords | `PasswordRequested`, asked again while the password is wrong | 1.0.0 |
| Night mode | Inverted page colors and a dark background, applied while drawing | 1.0.0 |
| Thumbnails | The built-in button and panel on any side, and the `PdfThumbnails` control | 1.0.0 |
| Overlays | Layers drawn on top of the pages, in PDF points: watermarks, highlights | 1.0.0 |
| Indicators | A loading indicator with the percentage of the download, a page indicator while the pages scroll | 1.0.0 |
| Background | A gray around the pages, or an image (`BackgroundImageSource`) | 1.0.0 |

## Packages

| Package | Description | NuGet | Downloads |
|---|---|---|---|
| `Mafesoft.Maui.PdfViewer` | The `PdfViewer` and `PdfThumbnails` controls and the native renderers | [![NuGet](https://img.shields.io/nuget/v/Mafesoft.Maui.PdfViewer?style=flat-square&label=nuget)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer) | [![Downloads](https://img.shields.io/nuget/dt/Mafesoft.Maui.PdfViewer?style=flat-square&label=downloads)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer) |

Target frameworks: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, `net10.0-windows10.0.19041.0`, and
`net10.0` for the platform-independent engine.

## Installation

```shell
dotnet add package Mafesoft.Maui.PdfViewer
```

## Quick start

Register the viewer in `MauiProgram.cs`:

```csharp
builder
    .UseMauiApp<App>()
    .UsePdfViewer();
```

One line of XAML:

```xml
<ContentPage xmlns:pdf="http://mafesoft.com/maui/pdfviewer">
    <pdf:PdfViewer Source="contract.pdf" />
</ContentPage>
```

`Source` accepts a string: an absolute `http`/`https` URL, a rooted file path, or the name of a file in
`Resources/Raw` (build action `MauiAsset`).

With binding and options:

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

From code:

```csharp
await Viewer.LoadAsync(PdfSource.FromUri("https://example.com/manual.pdf"));
await Viewer.GoToPageAsync(12);
Viewer.ZoomTo(2.0);
```

While a document downloads, `IsLoading` is true and `LoadingProgress` goes from 0 to 1, ready for a `ProgressBar`.

See [Getting started](docs/getting-started.md) and the [API reference](docs/api.md).

## Sources

| Source | Example | Notes |
|---|---|---|
| App asset | `"contract.pdf"` | File in `Resources/Raw` (`MauiAsset`) |
| Local file | `PdfSource.FromFile(path)` | Absolute, or relative to `FileSystem.AppDataDirectory` |
| Stream | `PdfSource.FromStream(() => stream)` | A stream on a file is opened in place; any other is copied to the cache |
| URL | `PdfSource.FromUri(uri)` | Downloaded to the cache, with progress and cancellation |
| Bytes | `PdfSource.FromBytes(bytes)` | For PDFs generated on the fly |

## Thumbnails panel

The viewer includes a button that opens a panel with a thumbnail of every page. The panel scrolls through the whole
document, highlights the current page and goes to the page you tap. You decide whether to show the button and on
which side the panel opens.

| Position | Layout | Suits |
|---|---|---|
| `Top`, `Bottom` (default) | Horizontal strip | Phones held upright |
| `Left`, `Right` | Vertical column | Tablets and desktops |

The panel is closed until the button, or the app through `IsThumbnailsOpen`, opens it. On phones it covers the page
and closes after a choice; on tablets and desktops it sits beside the page and stays open. Without the button the
app is in charge: the panel sits beside the page on every device and stays open, which is how you keep the
thumbnails always visible. Thumbnails share the viewer's render queue at a lower priority than the visible pages, so even with
1,000 pages the panel opens immediately and fills in as you scroll.

```xml
<!-- Built-in button, panel on the left -->
<pdf:PdfViewer Source="manual.pdf" ThumbnailsPosition="Left" />

<!-- No button: the app opens the panel -->
<pdf:PdfViewer Source="manual.pdf"
               ShowThumbnailsButton="False"
               IsThumbnailsOpen="{Binding ShowThumbnails}" />

<!-- Always visible -->
<pdf:PdfViewer Source="manual.pdf"
               ShowThumbnailsButton="False"
               IsThumbnailsOpen="True"
               ThumbnailsPosition="Left" />
```

For fully custom layouts there is also a separate control: `<pdf:PdfThumbnails Viewer="{x:Reference Viewer}" />`.

## Platforms

| Feature | Android | iOS | macOS | Windows |
|---|---|---|---|---|
| Renderer | `PdfRenderer` | PDFKit | PDFKit (Mac Catalyst) | `Windows.Data.Pdf` |
| Minimum version | Android 5.0 (API 21) | iOS 15 | Mac Catalyst 15 | Windows 10 1809 |
| Page rendering | yes | yes | yes | yes |
| Password | Android 15+ | yes | yes | yes |
| Night mode | Android 10+ | yes | yes | yes |

All renderers are part of the operating system: none adds a dependency. See [Platforms](docs/platforms.md) for what
each one can and cannot do. The table describes what each renderer is built to support: none of them has been verified
on a device yet ([#1](https://github.com/fmazzant/PdfViewer/issues/1), [#2](https://github.com/fmazzant/PdfViewer/issues/2), [#3](https://github.com/fmazzant/PdfViewer/issues/3)).

## How it works

```
PdfViewer  ──►  Viewport  ──►  RenderScheduler  ──►  PageCache
gestures,       visible        priority queue,       LRU with a
zoom, scroll    pages          cancellation          memory cap
                                     │
PdfSource  ──►  DocumentLoader  ──►  IPdfPageRenderer  ──►  PdfRenderer · PDFKit · Windows.Data.Pdf
```

The only platform-specific code is the renderer: it receives a page number and a width and returns an image.
Opening a document reads only the size of every page, so the scroll extent is right from the first frame even with
thousands of pages. Visible pages are rendered first, then their neighbors, then the thumbnails; renders that a fast
scroll made useless are cancelled. Pages that leave the screen go to a cache with a memory ceiling, so scrolling back
shows them at once. During a zoom gesture the existing image is scaled, and on release the page is rendered again at
the new resolution. See the [design document](docs/DESIGN.md).

## Extending PdfViewer

Three extension points, all optional: a **renderer** of your own (`IPdfPageRenderer`, for example built on another
engine), **sources** of your own (`IPdfSourceResolver`), and **overlays** drawn on top of the pages
(`IPdfPageOverlay`), the base for highlights and annotations.

```csharp
builder.UsePdfViewer(o => o.UseRenderer<MyRenderer>());
```

See [Extending PdfViewer](docs/extending.md).

## Documentation

| Document | What it is |
|---|---|
| [Getting started](docs/getting-started.md) | Registration, the three levels of use, sources, events |
| [API reference](docs/api.md) | Every property, event and method of `PdfViewer`, `PdfThumbnails`, `PdfSource` and the options |
| [Design document](docs/DESIGN.md) | The components of the engine, the rendering strategy, the test documents |
| [Platforms](docs/platforms.md) | The native renderers: what each one can and cannot do |
| [Extending PdfViewer](docs/extending.md) | Custom renderers, custom sources, overlays |

## Build and test

Requires the .NET 10 SDK (pinned in `global.json`) and the .NET MAUI workload.

```shell
dotnet workload restore
dotnet build PdfViewer.slnx
dotnet test tests/PdfViewer.Tests
```

The Windows target builds only on Windows; iOS and Mac Catalyst build on Windows and macOS, and need a Mac to run.

| Folder | Content |
|---|---|
| `src/PdfViewer` | The library: `Controls`, `Layout` (the `Viewport`), `Rendering`, `Caching`, `Sources`, `Overlays`, `Hosting` (`UsePdfViewer()`), and the native renderers in `Platforms` and `Rendering/Apple` |
| `tests/PdfViewer.Tests` | Unit tests of the platform-independent engine, on `net10.0`: layout, sources, scheduling, cache, the controls |
| `samples/PdfViewer.Sample` | A .NET MAUI app for Android, iOS, macOS and Windows |
| `assets/test-pdfs` | The test documents for checking the native renderers on devices, and the script that generates them |
| `docs` | The design document and the reference pages |

The project uses the short name `PdfViewer`; the assembly, root namespace and NuGet package are named
`Mafesoft.Maui.PdfViewer`.

To release, set `<Version>` in `Directory.Build.props` and push a matching tag (`v1.0.0`): the
[NuGet workflow](.github/workflows/nuget.yml) checks the version, runs the tests, publishes the package with NuGet
Trusted Publishing and creates the GitHub Release with the notes of the [CHANGELOG](CHANGELOG.md).

## Support

If PdfViewer saves you time, you can say thanks with a small donation. It is never required, but it helps me keep the project maintained and up to date.

[![Donate](https://img.shields.io/badge/donate-PayPal-00457C?style=flat-square&logo=paypal&logoColor=white)](https://paypal.me/fmazzant)

A star on GitHub, a bug report in the [issues](https://github.com/fmazzant/PdfViewer/issues) or a pull request help too. Thank you!

## License

Licensed under the [MIT License](LICENSE). Copyright (c) 2026 Federico Mazzanti.
