# Acceptance rules for the C# engine against the reference results

The reference results are what today's native engine (xpdf-based `PdfLibNet`) produces for the corpus in
`manifest.json`. The new engine is checked against them. They describe behaviour only; nothing in them is engine code.

## Where things live

| What | Where |
|---|---|
| Corpus PDFs (outside git) | `C:\CommonLibrary\_PortCorpus\pdfs\` |
| Corpus manifest (in git) | `PdfEngine/corpus/manifest.json`: per file the sha256, size, pdf.js source path, password, feature tags. pdf.js commit `79cabe3657648676ceaeb76d3677fd1abff73e77`. |
| Reference outputs (outside git) | `C:\CommonLibrary\_PortCorpus\reference\<pdf name>\` and `reference\summary.json` |
| Recorder | `PdfEngine/tools/ReferenceRecorder` (net48, x64, uses the built `PdfViewerLibrary.dll` as a black box) |
| Functional-test PDF | `TestPdfBuilder.Build()` in `PdfViewerLibrary.Test`, written by `TestFiles` as `test.pdf`. The recorder records it as `_testpdfbuilder.pdf`. |

Per document folder:

- `document.json`: load result, page count, metadata, per-page size (raw 1/10 mm, points), rotation, ISO name,
  image count, links (bounds, kind, URL or destination), outline tree (title, kind, destination).
- `page-NNN.txt`: `IPdfPage.Text`. `words-NNN.json`: `IPdfPage.WordList` (text, bounds, font, size, colour, length).
- `export-text.txt`, `export-text-physlayout.txt`: `IPdfWrapper.ExportText` for the whole document
  (`physLayout` false and true).
- `render-NNN-72-aa.png`, `render-NNN-150-aa.png`, `render-NNN-150-noaa.png`: pages 1 to 10 (at most).
- `status.json`, `progress.txt`, `child.log`, `skip.txt` (only after a native crash): run diagnostics.

`summary.json` has one entry per document: `status`, exit code, seconds, last step, errors, crashed steps.
Status values: `ok`; `partial` (the document loaded but some API threw); `failed` (the document did not load);
`crashed` (the child process died natively, or had to be rerun with a step skipped); `timeout` (60 s).

## How to run the recorder

```
dotnet build PdfEngine/tools/ReferenceRecorder -c Release
PdfEngine\tools\ReferenceRecorder\bin\Release\ReferenceRecorder.exe all
```

Options: `--pdfs DIR`, `--out DIR`, `--manifest FILE`, `--timeout SEC` (default 60), `--jobs N` (default 4),
`--filter TEXT` (file name substring). `-p:PdfViewerLibraryBin=<folder>` points the build at another folder with the
built library and its `Net4x.*` dependencies (default: `PdfViewerLibrary\bin\Release\net45` of the main checkout).
Each document runs in a child process (`ReferenceRecorder one <pdf> <outDir> [password]`). A native crash
(heap corruption cannot be caught) makes the parent rerun the document with the crashing step, and the other steps of
its group (`metadata.*`), skipped.

Do not run the repository's `Build.bat`: it commits and pushes.

## How the renders are made

`IPdfPage.GetBitmap` (every overload) throws `AccessViolationException` and `LoadThumbnail` returns a blank bitmap,
so the renders use the wrapper's HDC path, the one `PdfViewerControl` uses:

1. `AntiAlias` and `VectorAntiAlias` of `IPdfParam` (process-wide) are set to the requested value.
2. `RenderDpi = Zoom = dpi` (the engine treats the zoom as DPI: zoom 150 gives 1275 x 1650 for a Letter page),
   `CurrentPage = n`, `ClientBounds = (0, 0, w, h)`.
3. `w = PageWidth`, `h = PageHeight`; swapped for pages with `/Rotate` 90 or 270, because those properties ignore the
   rotation while the engine draws the rotated page.
4. A white 32 bpp `Bitmap` of that size; `RenderPage(hdc, true, false)` and then `DrawPageHdc(hdc)` on its HDC. Both
   calls are needed: either one alone draws nothing.

A new engine is compared at the same pixel size: floor(page points x dpi / 72) (measured on the reference renders; see the pipeline section below), swapped for rotation 90/270.

## Image comparison

Compare a new render with the reference PNG of the same name, after checking that the sizes are equal
(a size difference is a failure). Both are composited on white.

1. Per-pixel tolerance: a pixel is "over tolerance" if any of R, G, B differs by more than **16/255**.
2. Perceptual threshold: at most **0.5 %** of the pixels over tolerance, **and** SSIM >= **0.98**
   (grayscale, 8 x 8 window, standard constants).

A page passes when both hold. Fonts, anti-aliasing and stroke adjustment make small edge differences normal; the
thresholds are proposals to be tuned once the first renders exist, and a tuning has to be recorded here with the reason.
Compare the `noaa` renders with the same rules; there they also show whether the new engine can switch anti-aliasing
off.

Pages the reference could not render (see the summary: `crashed`, `timeout`, `failed`) have no reference image. They are
checked only for "no crash and a plausible page", not for pixels.

## Text comparison

Exact match, UTF-8, line endings normalised to `\n`, for `page-NNN.txt`, `export-text*.txt`, the outline titles and the
link kinds/URLs. Metadata strings must match exactly; dates to the second. Page sizes within 0.5 pt.

Word list: exact match of the word texts in order, plus bounds within 2 px and font size within 0.1; font names are
compared after stripping the subset prefix (`ABCDEF+`).

### Known defects of the reference (do not require the new engine to copy them)

| Area | Reference behaviour | Rule |
|---|---|---|
| `IPdfPage.WordList` | The first word of the page is missing and an empty word is appended (skipped test `WordList_ContainsExactlyTheWordsOfThePage`). On some Type 3 pages it throws `AccessViolationException`. | Compare the words that the reference returns, ignoring the empty trailing word; the new engine should return the missing first word, and that is not a failure. |
| `IPdfPage.ExtractText(Rectangle)` | Returns an empty string for any rectangle (skipped test `ExtractText_ReturnsTheTextInsideTheRectangle`). | No reference. The new engine is tested against `Page.Text` of the same area. |
| `IPdfPage.GetBitmap`, any overload | `AccessViolationException` (skipped test `GetBitmap_RendersThePageAtTheRequestedResolution`). | No reference. Test the new `GetBitmap(dpi)` against the HDC reference images. |
| `LoadThumbnail` | Blank bitmap of the requested size. | No reference. |
| Metadata getters | Heap corruption (process dies) on some documents. | Recorded as `crashedSteps`; no reference for those fields. |
| Encryption | The engine opens RC4 documents only. AES-128 (V4/R4) fails with `Unsupported version/revision (4/4) of Standard security handler`, AES-256 (R5/R6) with `Incorrect password`, and `LoadPdf` then throws `SecurityException`. | The new engine must open them with the password in the manifest; a load failure in the reference is not a failure of the new engine. |
| `PageWidth`/`PageHeight` | Ignore `/Rotate`. | See the render rules above. |
| Metadata strings | UTF-16 strings keep their byte order mark (U+FEFF) in front of the text. | Compare after stripping a leading U+FEFF; the new engine must not return it. |
| `IPdfWrapper.CreationDate`/`LastModifiedDate` | The time zone offset of the PDF date is ignored (the date and time fields are returned as written). | The managed adapter does the same (`PdfDates`), so the reference still applies. |
| `IPdfWrapper.GetLinks` | `GetLinks(PageCount)` returns no links for the last page of any document, including the only page of a one-page document; `GetLinks(0)` crashes native. Measured: `alphatrans`, `blendmode`, `shading_extend`, `smaskdim` (1 page each) and `standard_fonts` (page 14) lose their links; `TestPdfBuilder.BuildActions` returns 3 links on page 1 when the link page is first and 0 on page 2 when only the `/Kids` order is swapped. | Do not compare links on the last page; the new engine returns them. |
| `IOutlineItem` without an action | Kind -1 (not a `LinkActionKind`) and destination page 1. | The managed adapter returns `ActionUnknown` and page 0. |

Anything else that differs is a candidate regression. Record each accepted difference here with the file, the
cause and who approved it.

## Reference run of 2026-12-17

93 documents (92 corpus PDFs and `_testpdfbuilder.pdf`): ok 75, failed 7 (all AES documents that the engine cannot open),
crashed 7 (native heap corruption in the metadata getters, outputs recovered with `metadata.*` skipped),
partial 3 (`WordList` access violation on Type 3 and CJK pages), timeout 1 (`perf_shadings_mesh_triangles.pdf`, 60 s).
`reference\summary.json` has the per-file detail.

## Comparison tool (`PdfEngine/tools/ReferenceCompare`)

`ReferenceCompare` (library: PNG comparison, SSIM, text diff, `document.json` comparison, the known-defect table as data,
report writer), `ReferenceCompare.Runner` (`ReferenceCompare.exe`, net48 and net8.0-windows) and
`ReferenceCompare.Tests`. The runner takes an `IEngineUnderTest`; today only the managed engine's document data is
implemented (page count, page sizes, rotation, metadata, link count/kind, outline), rendering and text report "not
supported yet" and are skipped.

```
dotnet build PdfEngine/tools/ReferenceCompare.Runner -c Release
ReferenceCompare.exe run [--filter TEXT] [--out DIR]       report.html + report.json (default C:\CommonLibrary\_PortCorpus\compare)
ReferenceCompare.exe validate [--filter TEXT]              metrics on the reference set itself, writes validate.csv
```

Thresholds are options (`--pixel-tolerance`, `--max-over-percent`, `--min-ssim`, `--ssim-window uniform8|gaussian11`,
`--page-size-tolerance`, `--normalize-text`, `--no-known-defect ID`). The run prints the distribution (min, p10, p50, p90,
p99, max) of the over-tolerance percentage, SSIM and channel differences so the thresholds can be tuned. SSIM is computed
by us on luminance (Rec. 601), valid window positions only, C1 = (0.01*255)^2, C2 = (0.03*255)^2; default window 8 x 8
uniform, 11 x 11 Gaussian (sigma 1.5) available. Not compared yet: link bounds (coordinate space of the reference bounds),
word lists, `export-text*.txt`. A document that neither engine opens and that has no password in the manifest
(`encrypted-attachment.pdf`) is skipped.

### Metric validation on the reference set (2026-12-17, thresholds as above, 8 x 8 uniform SSIM)

`ReferenceCompare.exe validate` over every page that has both the 150 dpi `aa` and `noaa` renders (126 pages of 91 documents,
all the same size):

- A render against itself: 126 of 126 pass; SSIM 1, 0 pixels over tolerance.
- `render-NNN-150-aa` against `render-NNN-150-noaa` of the same page: 95 of 126 pages differ at all (the rest have no
  text or vector edges the switch changes); of those 95, 60 pass the rules and 35 fail the 0.5 % pixel rule. 18 of the 35 also fail
  SSIM >= 0.98. Over the 126 pages: pixels over tolerance p50 0.10 %, p90 2.27 %, p99 12.7 %, max 21.2 %
  (`perf_patterns_tiling_colored`); SSIM min 0.819, p10 0.964, p50 0.999. Over the 95 differing pages: median 0.27 % over tolerance,
  median SSIM 0.997.
- So the per-pixel rule alone does not separate aa from noaa on most pages (only the text-heavy `perf_text_*` and
  pattern pages fail it clearly, with 9 to 21 % of the pixels over tolerance and SSIM 0.82 to 0.85); SSIM is high for most
  pages. Example: `alphatrans` page 1, 0.183 % over tolerance, SSIM 0.9983, max channel difference 255.
- Consequence for tuning: the aa/noaa pair shows that a renderer that ignores the anti-aliasing switch would still pass on 91 of the 126 pages (72 %),
  so the `noaa` check needs a page set with text or thin lines (or a tighter SSIM bound) to detect it; revisit
  when the first renders exist.

## Text pipeline (`PdfViewerLibrary.Engine.Text`), 2026-12-17

Measured by `TextCorpusTests` (net8.0-windows and net48) against the recorded `page-NNN.txt`, `words-NNN.json` and
`export-text*.txt` of 91 documents. The characters are rebuilt from the recorded words (their boxes are truncated to integers,
the first word of each page is missing and is put back from the page text, glyph advances are not known), so these rates are a
lower bound of what exact input gives, and assume the font metric lookup (`TextFontMetrics`, set by `TextContentToChars` from the base
font name) for the column pitch. Word boundaries are given by the recorded words, so the word list rate measures ordering and bounds,
not word breaking; the word break gap thresholds are unverified. The tests also require 25 of the 48 non-empty pages to match exactly. Details of the rules and the evidence: `TEXT-LAYOUT.md`.

| Measure | Match | Of |
| --- | --- | --- |
| Page text (physical layout, `IPdfPage.Text`), exact | 83 | 106 pages (58 of them empty pages, `"\f"`) |
| Word list (same words in order, x, y, width, height within 1 unit) | 82 | 106 pages |
| `ExportText` physical layout, exact | 61 | 72 documents with a complete export file |
| `ExportText` reading order, exact | 58 | 72 documents |

Documents compared for the export: those with both export files, whose page count equals the `\f` count and with no page left
out (`standard_fonts`, `page_with_number_and_link`, `bug900822`, `issue17215` are not compared).

Pages that do not match (page text), and why:

- `ArabicCIDTrueType/1` (right to left), `XiaoBiaoSong/1` (CJK): the reference word and column rules for these scripts are not modelled.
- `rotated/1`, `issue2948/1`, `issue6231_1/1`: mixed text directions or graph labels laid out by an unexplained column mapping.
- `perf_text_cff/1`: words of different fonts overlap in x and land on different rows in the reference; `perf_text_cid_truetype/1`,
  `perf_text_type1/1`, `perf_text_standard14/1`: columns are right but the points-per-column pitch is not derivable (std14 fits 3.62, not 4.34).
- `radial_gradients/2`, `/4`, `shading_extend/1`: pitch not derivable (fits 5.45, 4.63, about 5.7 against 6.77 from the font table).
- `standard_fonts/1` to `/10`: the tables use a nonlinear x-to-column mapping and column-major blocks.
- `bug900822/1`: recorded words cover only part of the page text.

The word list also fails on `alphatrans/1`, `blendmode/1`, `perf_text_truetype/1` and `radial_gradients/5` (order of words
in the invisible 1 pt line and of tied rows), and on the pages above.
Reading order export fails on the documents whose page text fails, plus `nested_outline` (reason: see the debug output of `TEXT_DEBUG=nested_outline`; not yet analysed), `blendmode` and `perf_text_truetype` (block ordering of the invisible line and of three text columns).
Behaviour change for the orchestrator to decide: the new engine returns the first word of each page, which the recorded word lists lack, and does not emit the trailing empty word; the comparison skips the first word. Dehyphenation is off by default (no native evidence).

## Managed engine through the full pipeline (`PageRenderer`, `PageText`), 2026-12-18

Run: `dotnet tools/ReferenceCompare.Runner/bin/Release/net8.0-windows/ReferenceCompare.dll run --out <_PortCorpus>/compare`
(92 corpus files, page 1 of each for images, all pages for text; thresholds as in "Image comparison").

### Conventions found by comparing with the reference renders

- **Bitmap size** is `floor(points x dpi / 72)`, not round: 150 dpi sizes disagreed on 150 checks before this fix.
- **Glyph position**: the reference draws text about 0.375 px left and 0.5 px up of the exact outline position
  (vector content is exact). `PageRenderOptions.TextOffsetX/Y` default to (-0.375, -0.5); measured with the `shiftscan`
  debug command of the runner (type1 mean abs diff 9.4 -> 5.8 at 72 dpi, 5.5 -> 2.0 at 150 dpi). Set both to 0 for exact placement.
- **Fonts that are not embedded** are drawn from the Foxit fonts bundled in `Fonts/Substitute` (PDFium's, BSD, see `NOTICE`):
  Courier -> FoxitFixed, Times -> FoxitSerif, Helvetica/other -> FoxitSans, Symbol, ZapfDingbats, with bold/italic variants.
- Reference glyphs are hinted and thinner than ours (AGG without hinting), which keeps many text pages below the SSIM
  threshold even when every glyph is in the right place.

### Pass rates (before = first full run, with round sizes and no offset / substitute fonts; after = this run)

| Check | Before (pass/fail) | After (pass/fail) |
|---|---|---|
| open | 91/0 | 91/0 |
| document data | 85/0 (6 skipped) | 85/0 (6 skipped) |
| page text (all pages) | 87/37 | 87/37 |
| words (new check) | - | 85/36 (4 skipped) |
| export text, reading order (new) | - | 58/25 |
| export text, physical layout (new) | - | 60/23 |
| image 72 dpi AA | 37/87 | 49/75 |
| image 150 dpi AA | 35/89 | 53/71 |
| image 150 dpi no AA | 35/89 | 57/67 |

Image SSIM over all 369 comparisons: median 0.983, p10 0.81, p90 0.999 (before: median 0.989 on the same-size subset,
p10 0.668). 61 of 92 files have at least one failing image variant; most failures are glyph-hinting differences
(SSIM 0.88-0.98), not missing content.

### Worst files and causes

- `tiling_shading_ctm.pdf` (SSIM 0.01): reference shows a fine checkerboard, ours large smooth blobs: the cell/shading
  scale of a tiling pattern whose cell paints a shading under a non-trivial CTM. Not investigated.
- `issue19326.pdf` (0.05): not investigated.
- `jpx_subsampling.pdf` (0.43), `jpx_numcomps.pdf` (0.78): JPX component subsampling / component count colour handling.
- `recursiveCompositGlyf.pdf` (0.55): composite glyph recursion draws differently.
- `perf_transparency_soft_masks.pdf` (0.62), `knockout_smask.pdf`, `perf_transparency_blend_modes.pdf` (0.86): soft-mask and blend details.
- `perf_text_type3_bitmap.pdf` (0.77): Type 3 bitmap glyph placement.
- `perf_shadings_function_based.pdf` (0.80), `function_based_shading_cmyk.pdf`: function-based shading sampling.
- `issue16278.pdf`: the reference render is Letter landscape (1650 x 1275) for a 172.8 x 353.46 pt page with /Rotate 90, a
  reference oddity; size mismatch is expected. (3 size mismatches in total, all single files.)
- Text/words/export failures are the lists of "Text pipeline" (RTL/CJK order, standard-14 pitch, tables of `standard_fonts`),
  plus `paragraph_and_link.pdf`, `rotated.pdf`, `rotation.pdf`, `bug900822.pdf`, `Type3WordSpacing.pdf`, `simpletype3font.pdf`.
- Word font names differ from the reference for most words (the reference reports the PDF base font name); only counted
  in the metric `fontNameMismatches`, not as a failure.

### Not done / known gaps

- Shading-pattern fills do not call `IPatternShadingPainter.PaintShading(paintBackground)` and the canvas has its own tiling
  painter (not `Rendering/Paint/TilingPatternPainter`); `needsIsolation` fallbacks are not wired.
- No hinting; no horizontal compression of substitute glyphs to the PDF widths.