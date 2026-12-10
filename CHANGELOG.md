# Changelog

All notable changes to the `Mafesoft.Maui.PdfViewer` package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `BackgroundImageSource` and `BackgroundImageAspect`: an image behind the pages, in place of the background color.
- A page indicator at the top of the pages, shown while they scroll: `ShowPageIndicator`, with its text set by
  `PageIndicatorFormat`.
- A loading indicator in the middle of the viewer while a document loads: a spinner while its size is unknown, then a
  progress bar with the percentage. `ShowLoadingIndicator` turns it off.

### Changed

- A darker gray around the pages and behind the thumbnails, so that the white pages stand out.
- The thumbnails panel looks raised: it casts a shadow on the pages, and each thumbnail casts a soft shadow on the
  strip.

### Fixed

- The thumbnails panel, reopened, shows its thumbnails at once instead of after the first scroll.
- iOS and Mac Catalyst: pages are rendered with CoreGraphics, as UIKit refused to draw on the render thread.

## [1.0.0] - 2026-12-06

First release.

### Added

- `PdfViewer`, a cross-platform PDF viewer control for .NET MAUI, registered with `UsePdfViewer()`.
- Renderers built on the PDF engines of the operating system: `PdfRenderer` on Android, PDFKit on iOS and
  Mac Catalyst, `Windows.Data.Pdf` on Windows.
- Documents from a file on the device, an app asset in `Resources/Raw`, a stream, a URL or a byte array. Downloads
  report `LoadingProgress` and can be cancelled; everything that is not a file is stored once in the cache, named by
  the hash of its content.
- `LoadAsync`, `DocumentLoaded`, `LoadFailed` with a typed reason, and `PasswordRequested` with `Deferral`, asked
  again while the password is wrong.
- Virtualized scrolling: the layout comes from the page sizes alone, and only the pages on screen and their
  neighbors are rendered, at the resolution of the screen, visible pages first. Vertical, horizontal and single-page
  scrolling, `FitMode` `Width` and `Page`.
- `CurrentPage`, two-way, and `PageChanged`; `GoToPageAsync`.
- Zoom: pinch, double tap, `Zoom` (two-way), `ZoomTo`, `MinZoom` and `MaxZoom`. The page is scaled during the
  gesture and rendered again on release.
- A cache of the pages off screen, under `CacheMemoryLimit`, emptied when the system reports low memory.
- `NightMode`, applied while drawing.
- The thumbnails panel, opened by a button or by `IsThumbnailsOpen`, on any side, and the `PdfThumbnails` control.
- `Overlays`, drawn on top of the pages in PDF points.
- Extension points: `IPdfPageRenderer`, `IPdfSourceResolver`, `IPdfPageOverlay`.
