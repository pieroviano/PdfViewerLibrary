# PdfViewerLibrary

[![Build and test](https://github.com/pieroviano/PdfViewerLibrary/actions/workflows/build-and-test.yml/badge.svg?branch=main)](https://github.com/pieroviano/PdfViewerLibrary/actions/workflows/build-and-test.yml)

A PDF viewer library for .NET: viewer controls, a viewer form, AcroForm filling and saving, and text and image export.
Documents are parsed and rendered by a managed C# engine, so no native PDF code is needed.

| Package | Target frameworks | UI | Documentation |
|---|---|---|---|
| `Net4x.PdfViewerLibrary.Base` (`PdfViewerLibrary/`) | `net40`, `net45`, `net6.0-windows`, `net8.0-windows`, `net10.0-windows` | WinForms, Windows only | [PdfViewerLibrary/README.md](PdfViewerLibrary/README.md) |
| `Net4x.PdfViewerLibrary.Gtk` (`PdfViewerLibrary.Gtk/`) | `net10.0` | GTK 4 through the [Gtk4.Windows.Forms](https://github.com/gtksharp4/Gtk4.Windows.Forms) WinForms emulation: Windows, Linux, macOS | [PdfViewerLibrary.Gtk/README.md](PdfViewerLibrary.Gtk/README.md) |

Both packages compile the same sources (`PdfViewerLibrary/`), with the same namespaces and public types
(`PdfViewerControl`, `PdfViewer`, `IPdfWrapper`, `IPdfFormDocument`, `PdfToTextUtility`, `PdfToImageHelper`, ...). The
differences of the GTK package are listed in its README.

## Repository layout

| Folder | Contents |
|---|---|
| `PdfViewerLibrary/` | The library: controls, forms, utilities, and the adapter (`Wrapping/Managed`) between the engine and the public interfaces. |
| `PdfViewerLibrary.Gtk/` | The GTK project: compiles `PdfViewerLibrary/` against the WinForms emulation, plus the GTK-specific files in `Platform/Gtk`. |
| `PdfEngine/` | The managed PDF engine (`src/PdfViewerLibrary.Engine`, a port of pdf.js and FreeType 2.4.3), its tests, its test corpus and the pdf.js reference harness (`tools/pdfjs-harness`). |
| `PdfViewerLibrary.Test/`, `PdfViewerLibrary.Gtk.Tests/` | xUnit tests of the Windows and of the GTK library (unit, functional and UI tests; per-OS screenshot baselines for GTK). |
| `PdfViewer/`, `PdfViewer.Gtk/`, `LoadStream/` | Sample applications. |
| `docs/` | Doxygen configuration, the GitHub Pages site and the [documentation index](docs/README.md). |

## Building

Clone with the pdf.js submodule, which the engine tests and the forms harness read:

```
git clone https://github.com/pieroviano/PdfViewerLibrary.git
cd PdfViewerLibrary
git submodule update --init PdfEngine/external/pdf.js
```

- **Windows package**: MSBuild with the .NET Framework targeting packs:
  `MSBuild.exe PdfViewerLibrary.sln -t:restore` then `MSBuild.exe PdfViewerLibrary.sln -m -p:Configuration=Release`.
- **GTK package** (Windows, Linux, macOS): the .NET 10 SDK and the GTK 4 runtime (see the
  [requirements](PdfViewerLibrary.Gtk/README.md#requirements)), then `dotnet build PdfViewerLibrary.Gtk.Tests/PdfViewerLibrary.Gtk.Tests.csproj`.
  Run the sample with `dotnet run --project PdfViewer.Gtk/PdfViewer.Gtk.Reference.csproj -- file.pdf`.

`NuGet.config` restores from nuget.org and from the `Packages/` folder of the checkout (feed `Local`). Some dependencies
are not on nuget.org at the builds the GTK package needs, notably the `Gtk.*` packages of Gtk4.Windows.Forms: build them
from that repository into `Packages/`, as the CI workflow does (step "Build the Gtk4.Windows.Forms packages" of
[build-and-test.yml](.github/workflows/build-and-test.yml)).

## Testing

```
dotnet test PdfEngine/tests/PdfViewerLibrary.Engine.Tests/PdfViewerLibrary.Engine.Tests.csproj -f net10.0
dotnet test PdfViewerLibrary.Gtk.Tests/PdfViewerLibrary.Gtk.Tests.csproj
dotnet test PdfViewerLibrary.Test/PdfViewerLibrary.Tests.csproj -f net10.0-windows    # Windows only
```

- The UI tests need a desktop session. On Windows they fail while the workstation is locked; on Linux run them under
  `xvfb-run` with `GDK_BACKEND=x11`.
- The engine needs ICU on Linux and macOS (no invariant globalization mode).
- The pdf.js comparison tests need a Node.js that has `module.registerHooks`, `Promise.try` and
  `Uint8Array.prototype.toHex` (Node 26 is used); they are skipped when Node is missing or too old. See
  [the harness README](PdfEngine/tools/pdfjs-harness/README.md).

## Continuous integration

[`.github/workflows/build-and-test.yml`](.github/workflows/build-and-test.yml) runs on every push and pull request to
`main`, on Windows, Linux and macOS: it builds the Gtk4.Windows.Forms packages from source, builds the GTK package, its
tests and the sample, runs the engine tests everywhere, the GTK UI tests on Linux (under `xvfb`) and Windows, and the
Windows library tests on Windows, and packs `Net4x.PdfViewerLibrary.Gtk`. The GTK UI tests do not run on macOS yet.

## Licenses

- `Net4x.PdfViewerLibrary.Gtk`: LGPL-3.0, the license of the Gtk4.Windows.Forms layer it is built on
  ([LICENSE.txt](PdfViewerLibrary.Gtk/LICENSE.txt)).
- The PDF engine (`PdfEngine/`): Apache-2.0 ([LICENSE](PdfEngine/LICENSE)), as pdf.js, which it is ported from. The
  FreeType port keeps the FreeType License (see [its README](PdfEngine/src/PdfViewerLibrary.Engine/FreeType/README.md)).
- The rest: Copyright (c) Piero Viano. All rights reserved.
