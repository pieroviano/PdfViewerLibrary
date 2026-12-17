# Plan: porting PdfLibNet to pure C#

## Goal

Today `PdfViewerLibrary` embeds four native C++/CLI builds of `PdfLibNet` (x86/x64 × .NET Framework/.NET Core) as
resources. At run time it extracts them to `%USERPROFILE%\PdfViewerLibrary\` and loads the one that matches the
process bitness. This plan replaces that native layer with managed C#. Once that is done, `AssemblyLoader`, the
`Wrapping.x86`/`Wrapping.x64` adapters and the four-way native build are no longer needed.

## What the native code is

| Component | Lines | What a port needs |
|---|---|---|
| FreeType | ~156k | **Not needed.** It only draws font glyphs for the Splash renderer. About 3–4k lines of C# that read TrueType/CFF/Type 1 glyph outlines replace it. |
| xpdf 3.02 core (`XPdfWin/xpdf`) | ~80k | **The real port.** About 60k lines matter; the X11 viewer files (`XPDFViewer`, `XPDFCore`, `XPDFApp`, `XPDFTree`) are dead code on Windows. |
| LibJpeg | ~35k | **Not needed.** It only writes JPEG exports (`AfPdfLib/jpeg.cpp`, `pdf2html/jpeg.c`), which System.Drawing's encoder can do. xpdf decodes JPEG itself (`DCTStream`). |
| OpenJpeg | ~15k | **Not needed.** Nothing calls it; xpdf has its own JPEG 2000 decoder (`JPXStream`). |
| ZLib | ~11k | **Not needed.** It is only used to write PNG files in the HTML export; xpdf has its own Flate decoder. |
| Splash rasterizer | ~9k | Port it. |
| AfPdfLib + C++/CLI wrapper | ~11k | Rewrite directly behind the existing `IPdfWrapper` interfaces. |
| pdf2html | ~5k | Port it, or drop HTML export. |

The work is about **75k lines of C++ to translate**, not 430k. The largest pieces:

- `PSOutputDev.cc` (PostScript output): 6.2k
- `Stream.cc`: 4.7k
- `TextOutputDev.cc`: 4.4k
- `Gfx.cc`: 4.2k
- `GfxState.cc`: 4.1k
- `JBIG2Stream.cc`: 3.6k
- `Splash.cc`: 3.3k
- `JPXStream.cc`: 3.1k

## Decide this first

1. **Is pure C# really the goal?** The stated problem is the embedded, bitness-specific loading. A much cheaper fix
   exists:
   - replace the C++/CLI layer with a plain C API called through P/Invoke;
   - ship the native DLLs under `runtimes/win-x86/native` and `runtimes/win-x64/native`.

   That removes `Wrapping.*`, `AssemblyLoader` and the four-way build in a few weeks, but keeps native code.
   The full port is only worth it if you also want what only it gives:
   - AnyCPU and ARM64 support;
   - malformed PDFs raising managed exceptions instead of crashing the process;
   - no C++ toolchain in the build.
2. **License.** xpdf 3.02 is GPL. A C# translation is a derived work and stays GPL. The package already ships GPL
   xpdf today, so nothing changes, but a permissive license would need a different base. For example, PdfPig
   (Apache-2.0) handles parsing and text but has no renderer; check its current state before relying on it.
3. **net40.** A port must compile without `Span<T>` or `System.Memory`, so it would use `unsafe` code for speed.
   Dropping net40, or net40 and net45, simplifies the work a lot.
4. **Rendering quality.** Porting Splash gives the same output as today. Drawing through GDI+ is less code but
   gives up blend modes, soft masks and pixel-for-pixel results. Recommended: port Splash.

## Phases

Each phase ends with the engine-neutral functional tests passing on the new engine.

### 0. Reference results (about 1 week)

- Make the functional tests in `PdfViewerLibrary.Test` (`PdfWrapper*Tests`, `PdfConversionUtilityTests`, the UI
  tests) run against any engine implementing `IPdfWrapper`.
- Render a set of real-world PDFs with today's native engine and save the page images and extracted text as
  expected results.
- The new engine is accepted when it matches those results within an image tolerance and exactly for text.

### 1. Plug-in point (days)

Add a new managed implementation of `IPdfWrapper` and choose the engine in `PdfWrapperCreator` with a switch, so
both engines run side by side.

### 2. Parsing (3–4 weeks)

- Objects, the tokenizer and parser, the cross-reference table and object streams.
- The stream decoders: Flate with predictors, LZW, ASCII85/Hex, RunLength, CCITT, DCT (JPEG), JBIG2 and JPX
  (JPEG 2000).
- Decryption with RC4 and AES-128; the AES and MD5 parts can use .NET's cryptography classes.
- The document catalog, pages, outline, links, named destinations and metadata.
- Done when: the document, outline and link tests pass.

### 3. Text (3–4 weeks)

- Fonts, character maps and encoding tables.
- The content-stream interpreter (`Gfx`) and `TextOutputDev`.
- Text extraction, the word list, search and `ExportText`.
- Done when: the page and search tests pass, `PdfToTextUtility` works, and the three tests skipped for native
  defects (`WordList`, `GetBitmap`, `ExtractText`) are re-enabled.

### 4. Rendering (8–12 weeks, the main risk)

- Colour spaces, shadings, functions and images.
- The Splash port.
- Glyph outlines for TrueType, CFF and Type 1 fonts (Type 3 fonts go through `Gfx`).
- Output: draw to a window's device context (HDC), bitmaps, thumbnails, and JPEG export through System.Drawing.
- Done when: the reference images match and rendering meets a speed target.

### 5. Exports (3–4 weeks)

PostScript output (`PrintToFile`), the HTML export and image extraction.

### 6. Switch over (1–2 weeks)

- Make the managed engine the default.
- Delete `AssemblyLoader`, the embedded resources, the `X64Detector` branching, `Wrapping/x86`, `Wrapping/x64`,
  `PdfWrapperCreator`'s reflection and the `Net4x.PdfLibNetLibrary` dependency.
- Retire `PdfLibNet/`; it stays in git history.
- Release a new major version: the `Wrapping.*` types are public, so removing them breaks the API. Optionally
  keep `[Obsolete]` stubs for one release first.

### 7. Hardening (ongoing)

Feed malformed PDFs to the parser (fuzzing) and tune performance.

## Estimate and risks

**Rough total:** 5–7 months for one experienced engineer. AI-assisted translation speeds up the writing, but
checking the results against the reference set takes most of the time. Treat these numbers as estimates, not
commitments.

**Main risks:**

- Rendering speed and exact output.
- Font edge cases, since glyphs would be drawn without hinting.
- Background rendering, asynchronous JPEG export and thumbnail queues need a careful threading port.
