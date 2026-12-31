# Mafesoft.Maui.PdfViewer

[![NuGet](https://img.shields.io/nuget/v/Mafesoft.Maui.PdfViewer?style=flat-square&label=nuget)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer)
[![Downloads](https://img.shields.io/nuget/dt/Mafesoft.Maui.PdfViewer?style=flat-square&label=downloads)](https://www.nuget.org/packages/Mafesoft.Maui.PdfViewer)
[![Build](https://img.shields.io/github/actions/workflow/status/fmazzant/PdfViewer/ci.yml?branch=main&style=flat-square&label=build)](https://github.com/fmazzant/PdfViewer/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](https://github.com/fmazzant/PdfViewer/blob/main/LICENSE)

A cross-platform PDF viewer control for .NET MAUI: one rendering engine, the same scrolling, zoom and gestures on
Android, iOS, macOS and Windows. The PDF engines of the operating system draw the pages (`PdfRenderer`, PDFKit,
`Windows.Data.Pdf`), so no native library is added to the app. Virtualized pages and a memory-capped cache for huge
documents, pinch and double-tap zoom, night mode, password-protected documents, and a page thumbnails panel that
opens at the top, left, right or bottom of the viewer.

Target frameworks: .NET 10 for Android (API 21+), iOS 15+, Mac Catalyst 15+ and Windows 10 1809+.

Status: 1.0.0 is covered by unit tests but not verified on devices yet: Android ([#1](https://github.com/fmazzant/PdfViewer/issues/1)), iOS and Mac Catalyst
([#2](https://github.com/fmazzant/PdfViewer/issues/2)), Windows ([#3](https://github.com/fmazzant/PdfViewer/issues/3)).

## Quick start

```
dotnet add package Mafesoft.Maui.PdfViewer
```

```c#
builder
    .UseMauiApp<App>()
    .UsePdfViewer();
```

```xml
<ContentPage xmlns:pdf="http://mafesoft.com/maui/pdfviewer">
    <pdf:PdfViewer Source="contract.pdf" />
</ContentPage>
```

`Source` accepts a file in `Resources/Raw` (`MauiAsset`), a file path or a URL; from code, `PdfSource.FromFile`,
`FromStream`, `FromUri` and `FromBytes`. `CurrentPage` and `Zoom` are two-way, for binding.

## Links

- [Documentation](https://github.com/fmazzant/PdfViewer#readme)
- [Getting started](https://github.com/fmazzant/PdfViewer/blob/main/docs/getting-started.md) and
  [API reference](https://github.com/fmazzant/PdfViewer/blob/main/docs/api.md)
- [Platforms](https://github.com/fmazzant/PdfViewer/blob/main/docs/platforms.md): what each native renderer can do
- [Changelog](https://github.com/fmazzant/PdfViewer/blob/main/CHANGELOG.md)
- [Issues](https://github.com/fmazzant/PdfViewer/issues)

Licensed under the [MIT License](https://github.com/fmazzant/PdfViewer/blob/main/LICENSE).
