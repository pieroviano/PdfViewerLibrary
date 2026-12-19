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

## API reference (Doxygen)

`PdfViewerLibrary/Doxyfile` in this folder generates the HTML API reference of `PdfViewerLibrary/` (Doxygen 1.18). Its paths
are relative to that folder, so run it from there:

```
cd docs/PdfViewerLibrary
doxygen Doxyfile
```

The output goes to `docs/PdfViewerLibrary/html`: [API reference](https://github.com/pieroviano/PdfViewerLibrary/blob/main/docs/PdfViewerLibrary/html/index.html). The Doxyfile also writes the
HTML Help project (`html/index.hhp`): on Windows, `hhc html\index.hhp` (HTML Help Workshop) compiles it into a `.chm`.
