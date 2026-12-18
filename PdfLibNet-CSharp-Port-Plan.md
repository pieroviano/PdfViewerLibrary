# Plan: replacing PdfLibNet with a pure C# engine

## Goal

Today `PdfViewerLibrary` embeds four native C++/CLI builds of `PdfLibNet` (x86/x64 × .NET Framework/.NET Core) as
resources. At run time it extracts them to `%USERPROFILE%\PdfViewerLibrary\` and loads the one that matches the
process bitness. This plan replaces that native layer with a managed C# engine, released under Apache-2.0. Once that
is done, `AssemblyLoader`, the `Wrapping.x86`/`Wrapping.x64` adapters and the four-way native build are no longer
needed.

## Decisions

| # | Question | Decision | Consequence |
|---|---|---|---|
| 1 | Pure C#, or a P/Invoke layer over the native code? | **Pure C#.** | No native code, no C++ toolchain, AnyCPU (x86, x64 and ARM64), and malformed PDFs raise managed exceptions instead of crashing the process. |
| 2 | License of the new engine | **Apache-2.0.** | **No xpdf code may be translated.** xpdf 3.02, including Splash and pdf2html, is GPL, and a translation is a derived work. The engine is built from permissively licensed sources instead: see *Sources*. |
| 3 | Target frameworks | **Keep net40 and net45**, along with net6.0/net8.0/net10.0-windows. | The engine is written once against the `Span<T>`/`Memory<T>` API. On net40/net45 those types come from **`Net4x.BaseExtensions`** (Apache-2.0, on nuget.org), and the `Net4x.BaseTypes` shims cover other missing statics. On net6.0+ the BCL types are used. `async`/`await` is still unavailable on net40, so the engine's background work uses threads and events, as `PdfViewerControl` does today. |
| 4 | Rendering quality | **Match Splash's output.** | Splash's look (anti-aliasing, stroke adjustment, blend modes, soft masks) is a **behavioural target**, checked against reference images rendered by today's engine. Splash's **code** cannot be used (decision 2). The rasterizer is ported from PDFium's permissive AGG-based renderer instead. |

### Licensing rules for the work

- **Clean room.** Nobody writes engine code while reading xpdf, Splash or pdf2html source. The functional tests
  and the reference images describe the required behaviour; the code comes only from the permissive sources below.
  The people who worked on `PdfLibNet/` (including the defect fixes made in 2026) should review results, not write
  engine code from memory of xpdf.
- **Attribution.** Keep the license headers of ported files and add a `NOTICE` file for pdf.js (Apache-2.0),
  PDFium (BSD-3-Clause), AGG and FreeType (FTL credit).
- **Legal review.** Have the clean-room process and the `NOTICE` file reviewed before the first public release.

## Sources

| Area | Port from | License |
|---|---|---|
| Parser, cross-reference table, object streams, encryption | pdf.js `src/core` (`parser.js`, `xref.js`, `crypto.js`) | Apache-2.0 |
| Stream decoders: Flate, LZW, ASCII85/Hex, RunLength, CCITT, DCT, JBIG2, JPX | pdf.js (`flate_stream.js`, `ccitt.js`, `jpg.js`, `jbig2.js`, `jpx.js`, ...). Flate can also use `System.IO.Compression.DeflateStream`, which exists on net40. | Apache-2.0 |
| Fonts: TrueType, CFF, Type 1, CMaps, encodings, glyph outlines | pdf.js (`fonts.js`, `cff_parser.js`, `type1_parser.js`, `cmap.js`, `glyphlist.js`) | Apache-2.0 |
| Content-stream interpreter, graphics state, colour spaces, functions, shadings, images | pdf.js (`evaluator.js`, `colorspace.js`, `function.js`, `pattern.js`, `image.js`) | Apache-2.0 |
| Rasterizer: anti-aliased paths, clipping, stroke adjustment, blend modes, soft masks | PDFium `core/fxge` with its bundled AGG 2.3 | BSD-3-Clause / AGG license |
| Glyph hinting and glyph rasterization (autohinter, TrueType bytecode interpreter, PostScript hinter, smooth and mono glyph rasterizers) | FreeType 2.4.3 (`src/autofit`, `src/truetype`, `src/pshinter`, `src/smooth`, `src/raster`), the release today's engine bundles, taken from upstream (tag `VER-2-4-3`, commit `a5a32c15c594d57b9a512e3b50721caedb5697bc`), never from the copy under `PdfLibNet/` | FTL (FreeType is dual-licensed FTL/GPLv2; the FTL option is used, which requires a credit in the documentation) |
| Text extraction, word list, search | pdf.js `text_layer` grouping, adapted to match today's word, line and page-break output | Apache-2.0 |
| PostScript output (`PrintToFile`) | PDFium's PostScript renderer (`core/fxge/win32/cfx_psrenderer`) | BSD-3-Clause |
| HTML export | Written new on top of the text and image extraction. No permissive equivalent exists. | Apache-2.0 |
| JPEG/PNG output | `System.Drawing` encoders | BCL |

**Check before relying on a source:** the current license of each file actually ported (pdf.js and PDFium
occasionally vendor third-party code), and that AGG 2.3 as bundled by PDFium is permissive.

PdfPig (Apache-2.0) is a useful cross-check for parsing and fonts. It cannot be referenced as a package, because it
does not target net40, but its code can be ported under the same attribution rules.

## Scope

What the engine must provide is fixed by the existing `IPdfWrapper`, `IPdfPage`, `IOutlineItem`, `IPageLink*`,
`ILinkDest`, `IPdfSearchResult`, `IPdfTextWord`, `IPdfParam` and `IExportHtmlParams` interfaces, and by the
functional tests in `PdfViewerLibrary.Test`. Capabilities, as `PdfLibNet` exposes them today:

- loading from a file or stream, passwords, metadata, page sizes, rotation and ISO page names;
- outline, links, named destinations;
- text per page, words with font, size, colour and bounds, search (case, whole word, direction, whole document);
- rendering to a window's device context (HDC), to bitmaps and thumbnails, with zoom, DPI and coordinate
  conversion, plus asynchronous rendering with completion events;
- export to text, HTML, JPEG (synchronous and asynchronous with progress and cancel) and PostScript;
- image extraction;
- the anti-aliasing and error settings.

## Phases

Each phase ends with the engine-neutral functional tests passing on the new engine.

### 0. Groundwork (about 2 weeks)

- **Reference results.**
  - Make the functional tests in `PdfViewerLibrary.Test` (`PdfWrapper*Tests`, `PdfConversionUtilityTests`, the UI
    tests) run against any engine implementing `IPdfWrapper`.
  - Build a corpus of real-world PDFs: fonts of every kind, encryption, JBIG2/JPX/CCITT images, shadings,
    transparency and damaged files.
  - Record today's engine's page images (at several DPIs, with and without anti-aliasing) and its text output as
    the expected results.
- **Acceptance rules.**
  - Images: a per-pixel tolerance plus a perceptual difference threshold.
  - Text: exact match, except where today's output is a known defect (the `WordList` enumeration, `ExtractText`).
- **Project skeleton.** A new `PdfViewerLibrary.Engine` project targeting the same frameworks, strong-named with
  `PdfViewerLibrary.snk`, with the `NOTICE` file.
- **Compatibility layer.** Reference `Net4x.BaseExtensions` for `Span<T>`, `ReadOnlySpan<T>`, `Memory<T>` and
  `ReadOnlyMemory<T>` on net40/net45, with its version managed in `Directory.NuGet.props` like the other `Net4x.*`
  packages. Before porting starts, check:
  - which `Span<T>` members and extension methods the ported code needs (`Slice`, `CopyTo`, `IndexOf`,
    `SequenceEqual`, `MemoryMarshal`-style casts, `BinaryPrimitives`-style reads) and add what is missing to
    `Net4x.BaseExtensions` rather than to the engine;
  - that `stackalloc` into a span and the emulated `ref` returns behave as expected on net40/net45;
  - the speed of the emulated span against arrays on net48, since it is not a `ref struct` and the JIT does not
    treat it as an intrinsic. Hot loops in the decoders and the rasterizer may need array or pointer paths
    behind `#if`.

  **Finding (2026-12-17):** a net45-compiled assembly that uses the emulated `Span<T>` fails with
  `TypeLoadException` in a .NET Framework 4.7.2+ process. There NuGet resolves `Net4x.BaseExtensions` to its net472
  asset, which has no `ReadOnlySpan<T>` (it relies on System.Memory but does not type-forward to it). Until that
  asset forwards the span types to System.Memory, the engine uses arrays and `ArraySegment<byte>` only, and no span
  type appears in its code or API.

  Anything else that is missing on net40/net45 (`ValueTuple`, read-only collection interfaces) is covered by
  `Net4x.BaseTypes`.

### 1. Plug-in point (days)

Add a managed implementation of `IPdfWrapper` and choose the engine in `PdfWrapperCreator` with a switch (an app
setting or a static property), so both engines run side by side in tests and in the sample apps.

### 2. Parsing (4–5 weeks)

- Objects, the tokenizer and parser, the cross-reference table and streams, object streams, and repair of broken
  cross-reference tables.
- The stream decoders listed under *Sources*.
- Encryption: RC4 and AES-128/256, using .NET's AES and hashing classes.
- The document catalog, page tree, outline, links, named destinations and metadata.
- Done when: the document, outline and link tests pass, and the whole corpus parses without exceptions.

### 3. Text (4–5 weeks)

- Fonts, CMaps, encodings and Unicode mapping.
- The content-stream interpreter, emitting positioned glyphs.
- Grouping glyphs into words and lines, tuned to reproduce today's output (`\r\n` line ends, a form feed at the
  end of each page, physical-layout mode for `ExportText`).
- Search, the word list and `ExportText`.
- Done when:
  - the page and search tests pass;
  - `PdfToTextUtility` matches the corpus text;
  - the three tests skipped for native defects (`WordList`, `GetBitmap`, `ExtractText`) are re-enabled against
    the new engine.

### 4. Rendering (12–16 weeks, the main risk)

- Port PDFium's AGG-based rasterizer: anti-aliased fills and strokes, dashes, line joins and caps, clipping, and
  stroke adjustment.
- Colour spaces, shadings (types 1–7), images with masks and soft masks, blend modes, transparency groups.
- Glyph rendering from outlines (TrueType, CFF, Type 1; Type 3 through the interpreter), hinted like today's
  output: a port of FreeType 2.4.3's hinters and glyph rasterizers. Decided on 2026-12-18 after unhinted
  rendering measured well below the tolerance on dense text (for example SSIM 0.785 at 72 DPI on `perf_text_cff`).
  Which hinting mode matches the reference per font type is found by measurement against the reference renders.
- Output to a window's device context (HDC) and to bitmaps, thumbnails, zoom/DPI, coordinate conversion, and
  JPEG export through `System.Drawing`.
- Asynchronous rendering on a worker thread, with the same `RenderFinished`/`RenderNotifyFinished` events and
  thread affinity as today, so `PdfViewerControl` keeps working.
- Done when: the corpus matches the Splash reference images within tolerance, and rendering meets the speed
  budget set in phase 0 (for example, an A4 page at 150 DPI within 2× of the native engine on net48 x64).

### 5. Exports (4–6 weeks)

- PostScript output (`PrintToFile`) from PDFium's renderer.
- A new HTML export reproducing today's file layout (an index file, one file per page, PNG or JPEG images) and the
  `IExportHtmlParams` options.
- Image extraction.

### 6. Switch over (2 weeks)

- Make the managed engine the default; keep the native one selectable for one release as a fallback.
- Delete `AssemblyLoader`, the embedded resources, the `X64Detector` branching, `Wrapping/x86`, `Wrapping/x64`,
  `PdfWrapperCreator`'s reflection and the `Net4x.PdfLibNetLibrary` dependency.
- Retire `PdfLibNet/` (it stays in git history) and change the package license to Apache-2.0.
- Release a new major version: the `Wrapping.*` types are public, so removing them breaks the API. Optionally
  keep `[Obsolete]` stubs for one release first.

### 7. Hardening (ongoing)

Feed malformed PDFs to the parser (fuzzing), profile and tune the rasterizer, and keep extending the corpus.

## Estimate and risks

**Rough total:** 8–11 months for one experienced engineer. This is longer than a translation of xpdf would take,
because pdf.js is JavaScript, its renderer targets a canvas, and the rasterizer comes from a different codebase.
AI-assisted porting speeds up the writing, but checking results against the reference corpus takes most of the
time. Treat these numbers as estimates, not commitments.

**Main risks:**

- **Matching Splash without its code.** Anti-aliasing, stroke adjustment and font rasterization will differ in
  small ways. Agree the image tolerance early and review differences visually.
- **Text grouping.** pdf.js groups text differently from xpdf's `TextOutputDev`. Consumers that parse the text
  (for example, `PdfToTextUtility` users) may depend on today's exact output.
- **Speed on net40/net45,** which have none of the modern vectorization APIs, and where `Span<T>` is the
  `Net4x.BaseExtensions` emulation rather than a JIT intrinsic.
- **Threading.** Background rendering, asynchronous JPEG export and thumbnail queues must keep today's events and
  thread affinity.
- **Licensing.** Any accidental copying from xpdf would make the engine GPL; the clean-room rules above exist to
  prevent that.
