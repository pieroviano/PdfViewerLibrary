# Documentation

Index of the documentation of this repository. Start with the [repository README](https://github.com/pieroviano/PdfViewerLibrary/blob/main/README.md).

## Using the libraries

| Document | Contents |
|---|---|
| [PdfViewerLibrary/README.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfViewerLibrary/README.md) | The library: the PDF engine, the "Zoom area" toolbar button, AcroForm reading, filling and saving (from code and in the viewer) and its limits. |
| [PdfViewerLibrary.Gtk/README.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfViewerLibrary.Gtk/README.md) | The GTK package: supported operating systems, requirements (GTK 4, ICU), differences from the Windows package, release prerequisites, license. |
| [PdfEngine/README.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/README.md) | Engine requirements on Linux and macOS (ICU, substitute fonts). |
| [PdfViewerLibrary/Wrapping/Managed/DIFFERENCES.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfViewerLibrary/Wrapping/Managed/DIFFERENCES.md) | Behaviour of the managed engine adapter compared with the former native wrapper. |

## Engine internals

| Document | Contents |
|---|---|
| [PdfEngine/src/PdfViewerLibrary.Engine/FreeType/README.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/src/PdfViewerLibrary.Engine/FreeType/README.md) | The C# port of FreeType 2.4.3 used to draw hinted text. |
| [PdfEngine/src/PdfViewerLibrary.Engine/Export/EXPORTS.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/src/PdfViewerLibrary.Engine/Export/EXPORTS.md) | PostScript, HTML and image exports. |
| [PdfEngine/corpus/TEXT-LAYOUT.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/corpus/TEXT-LAYOUT.md) | Text layout rules and the evidence for them. |
| [PdfEngine/corpus/ANNOTATIONS-COMPARE.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/corpus/ANNOTATIONS-COMPARE.md) | Annotation drawing compared with the reference renders (generated). |
| [PdfEngine/tools/pdfjs-harness/README.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfEngine/tools/pdfjs-harness/README.md) | The Node harness that runs the pinned pdf.js as the reference for forms, and its oracle data. |

## Plans and development notes

| Document | Contents |
|---|---|
| [PdfViewerLibrary-CrossPlatform-Plan.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfViewerLibrary-CrossPlatform-Plan.md) | Plan of the GTK (net10.0) package and the results of each phase. |
| [PdfViewerLibrary-AcroForms-Plan.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/PdfViewerLibrary-AcroForms-Plan.md) | Plan of the AcroForm support. |
| [CLAUDE.md](https://github.com/pieroviano/PdfViewerLibrary/blob/main/CLAUDE.md) | Build, test and architecture notes for contributors. |
| [.github/workflows/build-and-test.yml](https://github.com/pieroviano/PdfViewerLibrary/blob/main/.github/workflows/build-and-test.yml) | The CI workflow (Windows, Linux, macOS). |

## API reference (Doxygen)

`PdfViewerLibrary/Doxyfile` in this folder generates the HTML (and HTML Help) API reference of `PdfViewerLibrary/` into
`docs/PdfViewerLibrary`. The generated files are not committed. From `docs/PdfViewerLibrary`:

```
doxygen Doxyfile
```

The Doxyfile writes to `$(SolutionDir)docs\PdfViewerLibrary`: set the `SolutionDir` environment variable to the repository
root (with a trailing separator) first.
