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
| Function-based shading (type 1) | With a `/Matrix` only the unscaled domain square at the matrix origin is painted (a pixel or two at the shading origin), so the `/Matrix` (domain to user scale) is ignored. Files: `perf_shadings_function_based`, `function_based_shading_cmyk`. Without `/Matrix` (`tiling_shading_ctm`) the function is sampled into a fine aliased checkerboard instead of the 2 x 2 smooth periods of `sin` in degrees. | Keep the managed output; pinned by `ShadingPatternFidelityTests`. |
| Mesh shadings (types 6/7) with `/Function` | The parametric value is used as a red component (black to red) instead of the function's colours. Files: `coons-allflags-withfunction`, `tensor-allflags-withfunction`. | Keep the managed output (the function's green-to-blue); pinned. |
| Radial shadings, extend rules | Extension of cones (circle with r = 0 outside, tangent or contained circle with `/Extend [true ...]`) is not drawn as the spec describes. `radial_gradients` pages 2, 4, 5. | Keep the managed output (pdf.js and PDFium agree with it). |
| Axial/radial shading patterns | The extension is limited and cut along a slanted line (`perf_shadings_axial_radial`: a star 318 pt beyond the start of a `/Extend [true false]` axis is cut), not along the axis normals. | Keep the managed output; pinned. |
| Text filled with a pattern | Text with a shading or tiling pattern fill is painted black and is not clipped to the shading (`ShowText-ShadingPattern` lines 1 and 2, `perf_shadings_axial_radial` and `perf_patterns_tiling_colored` text rows). | Keep the managed output (text is filled with the pattern); pinned. |
| Tiling pattern cells | The cell is rendered at a coarse resolution and magnified (blocky stars, a 0.5 unit line comes out about 3 px wide at 150 dpi). `perf_patterns_tiling_colored`. | Keep the managed output (pdf.js cell at device resolution). Our own no-anti-aliasing path used to drop pixels of thin lines in rotated cells; fixed (see the shading-fix section). |
| Mesh patch colours | Patches are flat shaded in coarse quads, so the colour steps differ from the smooth gradient. `perf_shadings_mesh_patches`. | Keep the managed output (smooth). The outline difference is NOT a reference defect: it was ours (pdf.js's coarse patch split) and is fixed, see the shading-fix section. |
| Render: `bitmap-composite-and-xnor-halftone.pdf` | A JBIG2 page built with AND / XNOR region operators gets a stray vertical bar (about 8 source pixels wide, columns 136..143 of 399) that is not in the picture; the same page without the operators (`bitmap-halftone.pdf`) has none. | Keep our output (pixel equal to the plain halftone picture). The page stays at about 2 % of the pixels over tolerance (the bar only). Pinned by `ImageScalingTests.XnorHalftonePageMatchesTheReferenceExceptForItsStrayLine`. |
| Render: `recursiveCompositGlyf.pdf` | All codes map to a glyph that is a composite including itself; the text is a clip (`7 Tr`) and the page is then filled red. The reference ignores the clip and fills the whole page. FreeType 2.4.3 (and PDFium) fail that glyph (`Invalid_Composite`, error 21, see `TtReference`), so the clip is empty and PDFium draws a blank page; pdf.js has no expectation beyond "does not hang". | Keep our output (11 glyph boxes, the outline fallback at the recursion limit). Not equal to the reference by design; pinned by `GraphicsFidelityCorpusTests.RecursiveCompositeGlyf_ClipsTheRedFillToElevenGlyphBoxes`. |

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

## Text fidelity (Phase 3 exit pass), 2026-12-18

Run: `ReferenceCompare run` (same harness, real pipeline), `PdfToTextCorpusTests` (PdfViewerLibrary.Test, Managed engine, the page text
`PdfToText`/`PdfToTextUtility` return) and `TextPipelineCorpusTests` (engine tests, PDF -> `DocumentText`). What changed and the evidence:
`TEXT-LAYOUT.md` (sections "Input of the layout", "Right to left", "Pitch (second pass)", "Black-box findings").

| Check (ReferenceCompare, pass/fail) | Before | After |
|---|---|---|
| page text (all pages) | 87/37 | 98/26 |
| words | 85/36 (4 skipped) | 100/21 (4 skipped) |
| export text, reading order | 58/25 | 74/9 |
| export text, physical layout | 60/23 | 68/15 |

`TextPipelineCorpusTests`: page text exact 100 of 123 pages (59 of 82 non-empty), word list 99 of 123, physical export 67 of 78 documents, reading order 66 of 78.
`PdfToTextCorpusTests`: 98 of 124 pages equal the native text after the viewer's tab/diacritics conversion; `PdfToTextUtility` (the real viewer form, Managed engine) returns
the native text for `alphatrans`, `paragraph_and_link` and `rotation`. The three formerly skipped tests of `PdfViewerLibrary.Test` are the work of the adapter task.

Fixed: ligatures (`paragraph_and_link`), Type 3 / Type 0 glyphs without text mapping (`Type3WordSpacing`, `simpletype3font`, `ContentStreamNoCycleType3insideType3`,
`cff_bluescale_small_zones`, `complex_ttf_font`, `perf_text_cjk_nonembedded`), Symbol pieces (`issue2833`), merged runs (`radial_gradients/1,3,5`), `rotation` and `rotated` word lists
partially, embedded font box heights (`recursiveCompositGlyf`, `page_with_number_and_link`), right to left run order (`ArabicCIDTrueType`: all but one column).

Remaining failures and cause:
- Column pitch (points per column) is not derivable: `perf_text_cff`, `perf_text_truetype`, `perf_text_cid_truetype`, `perf_text_standard14`, `perf_text_type3_bitmap/vector`,
  `radial_gradients/2,4,5`, `shading_extend`, `standard_fonts/1..10` (also nonlinear column tables), `ArabicCIDTrueType` (one line one column off), `issue6231_1`, `issue2948`.
  The black-box probes show the pitch is a property of the text lines (not of a font table) and that a word beyond the end of the line above sits 3 columns after it;
  the exact rule is open (`TEXT-LAYOUT.md`).
- `rotated`: vertical stacks of single-character words laid out by an unexplained mapping.
- `bug900822`: faux bold (every glyph painted 4 times at sub-point offsets); the reference de-duplicates and reports one word per letter.
- `XiaoBiaoSong`, `SimFang-variant`: simple TrueType fonts with GBK font names; the reference reads WinAnsi codes, pdf.js builds a GBK composite font.
- `rotation` words: non-embedded `TimesNewRomanPSMT` word boxes are 10 pt high at 12 pt in the reference (descriptor says 13.3).
- Word font names: the reference reports the PDF BaseFont as written (subset tag and any `-WinCharSetFFFF` suffix are part of the BaseFont in the file, e.g. `IDJQBD+CourierNew,Bold-WinCharSetFFFF`),
  and `Helvetica`/`Times-Roman` for standard fonts. The managed word list now reports the BaseFont; `fontNameMismatches` fell from 702 to 26 words (the rest are in pages whose word lists differ for other reasons).
- Reading order now splits blocks into text columns (and splits a lone row at wide gaps); table-like blocks stay row by row.

## Managed engine through the full pipeline (`PageRenderer`, `PageText`), 2026-12-18

Run: `dotnet tools/ReferenceCompare.Runner/bin/Release/net8.0-windows/ReferenceCompare.dll run --out <_PortCorpus>/compare`
(92 corpus files, page 1 of each for images, all pages for text; thresholds as in "Image comparison").

### Conventions found by comparing with the reference renders

- **Bitmap size** is `floor(points x dpi / 72)`, not round: 150 dpi sizes disagreed on 150 checks before this fix.
- **Glyph position** (outline drawing only, see "Glyph hinting" for the default): the reference draws text about 0.375 px left of the
  exact outline position and puts the baseline of upright text on the pixel row above (floor); see "Glyph fidelity" below.
  `PageRenderOptions.TextOffsetX/Y` default to (-0.375, 0), `TextOffsetXNoAa` (-0.625), `TextSnapBaseline` true. They apply to glyphs
  drawn as outline paths (`GlyphHinting.Enabled = false`, glyphs above `MaxPpem`, glyphs the FreeType loaders reject); hinted glyph
  bitmaps are placed by `GlyphHintingOptions` instead.
- **Fonts that are not embedded** are drawn from the Foxit fonts bundled in `Fonts/Substitute` (PDFium's, BSD, see `NOTICE`):
  Courier -> FoxitFixed, Times -> FoxitSerif, Helvetica/other -> FoxitSans, Symbol, ZapfDingbats, with bold/italic variants.
- Reference glyphs are hinted and thinner than AGG outlines; that is why text pages stayed below the SSIM threshold until glyphs were
  hinted with the FreeType port ("Glyph hinting" below).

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
- `perf_transparency_blend_modes.pdf`, `blendmode.pdf`: the reference draws garbage for the non-separable blend modes Hue, Saturation,
  Color and Luminosity (blocky cyan/blue patches; `blendmode.pdf` Luminosity tile mean difference 38/255). Hand check of the page pixel
  (200,20): Saturation, shape (7,186,95) at 0.85 over the photo pixel (133,136,206): spec result (125,131,248), managed (127,131,245),
  reference (26,191,203). For the separable modes of `perf_transparency_blend_modes.pdf` (isolated single-shape pixels, spec formulas
  with alpha 0.85) the mean error is 0.5-1.3 for managed and 2.1-5.9 for the reference.
- `alphatrans.pdf`: the reference draws the `sh` gradient (ca 0.5) opaque and banded (stripes); managed applies the fill alpha as the
  spec, pdf.js and PDFium do (left edge (251,128,130), reference (248,63,68)). All of the 11 % over tolerance is that rectangle.
- `issue8565.pdf`: the reference ignores the luminosity soft mask (solid orange); managed fades to white in the centre.
- `perf_transparency_groups.pdf`: the reference ignores `/K true` (knockout groups) and accumulates the star alphas.
- `issue17679.pdf`, `issue17679_2.pdf` (0.74 %): one column (x = 55) where the reference's green edge covers 1/8 of the pixel
  (R 223 against 255); managed is exact. Rasteriser edge difference, not a transparency defect.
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

- (Fixed by the graphics fidelity task below: shading-pattern fills, tiling painter, single-tile path.)
- No hinting; no horizontal compression of substitute glyphs to the PDF widths.
### Graphics fidelity (task graphics-fidelity), 2026-12-18

Method: `ReferenceCompare render` of every listed file against the recorded reference, then the pdf.js behaviour and the PDF
specification decide who is right. The recorded reference (today's native engine) is wrong or unsupported for most of the worst
files, so their SSIM stays low on purpose; the managed result is the correct one and is pinned by tests instead.

Pass rates (image checks, same 92 files; before = run at the start of the task, after = this task):

| Check | Before (pass/fail) | After (pass/fail) |
|---|---|---|
| image 72 dpi AA | 49/76 | 49/76 |
| image 150 dpi AA | 53/72 | 54/71 |
| image 150 dpi no AA | 57/68 | 58/67 |
| all checks | 625/334 | 627/332 |

SSIM (72 dpi AA / 150 dpi AA), before -> after, of the files that changed:

| File | Before | After | Verdict |
|---|---|---|---|
| `jpx_subsampling.pdf` | 0.359 / 0.428 | 0.488 / 0.586 | fixed (see below); the rest is red edge pixels of the reference |
| `perf_patterns_tiling_colored.pdf` | 0.929 / 0.923 | 0.940 / 0.945 | better (single-tile path, painter) |
| `tiling-pattern-box.pdf` | 0.968 / 0.978 | 0.968 / 0.995 | better |
| `knockout_smask.pdf` | 0.882 / 0.894 | 0.809 / 0.829 | lower on purpose: the reference ignores the soft mask and the knockout |
| `perf_transparency_groups.pdf` | 0.980 / 0.987 | 0.975 / 0.983 | lower on purpose: knockout groups (`/K true`) now knock out; the reference accumulates alpha |

Fixes:

- **Knockout groups** (pdf.js `#beginKnockoutElement`/`#endKnockoutElement`/`#compositeKnockoutSurface`): each element of a knockout
  group is drawn on its own layer, its shape (layer alpha / element alpha) is cut out of the group layer and the element is
  composited into the hole. Nested ordinary groups, tiling cells and soft-mask groups reset the level. Left out: non-isolated
  knockout groups (drawn as isolated, as before for non-isolated blending groups).
- **JPX subsampling** (`Filters/JpxDecoder.cs`): components with XRsiz/YRsiz > 1 were interleaved at their own (smaller) size, so
  chroma was shifted and the gray image of `jpx_subsampling.pdf` came out 16 x 16. They are now replicated onto the tile's reference grid
  (what the OpenJPEG decoder of pdf.js HEAD returns; the engine's decoder is the JavaScript one of pdf.js 3.11). Expected checksums of
  `JpxCorpusTests`/`ImageCorpusTests` for the subsampled images were updated (image 3 now equals the two-component images of
  `jpx_numcomps.pdf`, which confirms the layout).
- **Wiring left out of the pipeline integration**: the canvas now paints tiling patterns with `Rendering/Paint/TilingPatternPainter`
  (its own copy of the cell/fold/sampling code was removed); shading-pattern fills call
  `IPatternShadingPainter.PaintShading(..., paintBackground: true)` (mesh /Background; `sh` does not); the pdf.js
  `canSkipPatternCanvas`/`drawPattern` path draws a fill that lies within one tile as exact vectors through the clip (only when
  `needsIsolation` is false, alpha is 1, blend mode normal and no soft mask; the isolated case uses the repeating tile bitmap).

Reference defects (not copied; pinned by tests or documented):

- `tiling_shading_ctm.pdf` (SSIM 0.01): the function is `{ 720 mul sin ... }`; PostScript `sin` takes degrees, so each 100 x 100 cell shows
  2 x 2 smooth periods, which is what the managed engine draws (same in the cell, the form with `/Matrix` and the CTM `sh`). The
  reference draws a fine checkerboard (the function evaluated at a coarse sample grid). Not a CTM or cell-size bug in the engine.
- `issue19326.pdf` (0.05): reference is solid black (the JPX image with an `/SMask` failed to decode); managed draws the "JPX" text.
- `perf_shadings_function_based.pdf`, `function_based_shading_cmyk.pdf`: the reference does not support type 1 shadings (blank page).
- `perf_transparency_soft_masks.pdf`: the reference ignores `/SMask` in the ExtGState (images drawn unmasked); managed applies them.
- `knockout_smask.pdf`: reference ignores soft mask and knockout. Managed overlap = blue at 50 % over the backdrop (spec), pinned by
  `GraphicsFidelityCorpusTests`.
- `recursiveCompositGlyf.pdf` (0.55): the glyph is a self-referencing composite; the reference fills the whole page red, managed draws a row of small
  rectangles and terminates (the pdf.js test only requires no hang/crash). No change to the outline code was needed.
- `jpx_numcomps.pdf` (0.78): the 2-component image without colour space, the 4-component DeviceN image and the gray image with
  `/SMaskInData` render differently in the reference (white, cropped, grid); the managed output is the plausible one for each.
- `issue16278.pdf`: confirmed reference oddity. The recorded `document.json` says rawWidth/rawHeight 609.6 x 1246.9 for a 172.8 x 353.46 pt
  page with /Rotate 90, and the render is Letter landscape (1650 x 1275 at 150 dpi): the native engine sizes neither as the page nor as
  the raw size. Not copied; the 3 size mismatches stay.

Not done (still below tolerance, no engine defect found):

- 1-bit and heavily downscaled images (`perf_codecs_ccitt`, `perf_codecs_jbig2`, `images_1bit_grayscale`, `perf_text_type3_bitmap`,
  `bitmap-composite-*`): the reference places and averages image edges with sub-pixel accuracy (grey fringe on both sides of a block),
  the managed stretch snaps the destination rectangle to whole pixels like PDFium; a constant shift does not help (tried -0.75..0 px).
  Needs a sub-pixel (transform) image path.
- Text drawn with shading patterns in `perf_shadings_axial_radial.pdf` (two rows missing): belongs to the glyph drawing task.
- `perf_transparency_blend_modes.pdf`, `blendmode.pdf`, `alphatrans.pdf`: not investigated.

## Glyph fidelity (unhinted glyph rendering), 2026-12-18

Task: get the managed glyph rendering as close to the reference as possible without a hinter. Measured with the runner (`run`,
`render`, `shiftscan`); the corpus runs are in `_PortCorpus/compare/glyph-fidelity/{base,after3}`. The runner filter now accepts
alternatives separated by `|` (a convenience for scanning parameters on a file set).

**What the reference does** (observed on the renders, not from source): stems are snapped to whole pixels (1 px, fully black, at
72 dpi it is heavier than ours: 31.7 vs 24.2 mean ink on `perf_text_cff`, at 150 dpi lighter: 19.2 vs 24.4), horizontal edges
(baseline, x-height) are crisp. That is hinting, not placement; it cannot be reproduced without a hinter. What can be reproduced:

| Experiment (set: 8 `perf_text_*` files plus 8 more text pages; mean SSIM / mean channel difference) | Result |
|---|---|
| Round glyph origin x and y to whole pixels (PDFium DrawNormalText) | clearly worse (SSIM 0.75 -> 0.65 at 72 dpi) |
| Quantise x to 1/2, 1/4, 1/8 px (floor or round), glyph bitmap buckets | worse than exact x in every variant (e.g. 150-aa 0.905 -> 0.877 at 1/4) |
| Quantise y to 1/2 or 1/4 px | worse than whole rows |
| **Truncate the baseline (y of upright text) to the row above, exact x** | **better in every variant: wide set 72-aa 0.886 -> 0.905, 150-aa 0.927 -> 0.946, 150-noaa 0.914 -> 0.937** |
| Bias before the truncation (+1/16 .. +1/4) | 0 is best |
| Coverage gamma 0.65 .. 1.6, S-curve contrast 0.5 .. 1.5 | inconsistent: helps 150 dpi (gamma 1.6: SSIM +0.012) and hurts 72 dpi (-0.06), or the reverse; not kept |
| Horizontal offset scan with the snap on | -0.375 for anti-aliased output (flat between -0.5 and -0.25); aliased output prefers -0.625 (the aliased rule samples pixel centres) |

Kept: `Rendering/Canvas/GlyphPlacement` (baseline truncation along the baseline normal for axis aligned text, 0/90/180/270 degrees;
the baseline direction decides, so sheared text with a horizontal baseline is snapped too; other angles are not; the floor has a 1e-7 tolerance against rounding error) and the offsets above (replacing the earlier (-0.375, -0.5) calibration, whose vertical half
the truncation explains: it was the mean of the missing floor). The truncation is a measured rule, not a port: the reference does
not round origins the way PDFium does, so PDFium's glyph placement was not adopted.

**Not done.** A glyph bitmap cache (PDFium CFX_GlyphCache) was not built: it only pays if the position is quantised in x, which
lowers fidelity (table), and a 1 672 word page renders in under a second including start-up. Gamma was not kept (table).
No hinting, no stem darkening.

**Corpus effect** (369 image comparisons): passes 72-aa 23 -> 23, 150-aa 27 -> 28, 150-noaa 30 -> 30 (of 83 comparable); SSIM
mean 72-aa 0.8915 -> 0.8945, 150-aa 0.9185 -> 0.9194, 150-noaa 0.9023 -> 0.9058; SSIM p10 0.810 -> 0.833, median 0.9833 -> 0.9842.
Regressions: `perf_text_type1.pdf` 150-aa 0.986 -> 0.969 (embedded Type 1: the reference seems to place these at exact y at 150 dpi;
72 dpi improves 0.922 -> 0.960), `bad-PageLabels.pdf` 72-aa -0.026, `many_inferred_links.pdf` 72-aa -0.013 (both substituted Foxit fonts).
Pages with text that improve most: `perf_text_truetype/cid_truetype/standard14` 150-noaa +0.07 to +0.08, `perf_text_type1` 72-aa +0.04,
`perf_text_cid_truetype` 72-aa +0.05, `issue15893_reduced` 72-aa +0.035.

Residual on the text-heavy files (SSIM before -> after, for 72-aa, 150-aa, 150-noaa; then % pixels over tolerance after). The after values
were re-measured at the final commit (run `_PortCorpus/compare/glyph-fidelity/head`), so they include the shear and 1e-7 changes:

| File | 72-aa | 150-aa | 150-noaa | over tolerance |
|---|---|---|---|---|
| `perf_text_cff.pdf` | 0.760 -> 0.785 | 0.848 -> 0.850 | 0.743 -> 0.748 | 23.0 % / 16.2 % / 5.8 % |
| `perf_text_cid_truetype.pdf` | 0.725 -> 0.771 | 0.880 -> 0.905 | 0.754 -> 0.827 | 26.9 % / 16.3 % / 4.8 % |
| `perf_text_standard14.pdf` | 0.646 -> 0.655 | 0.865 -> 0.891 | 0.740 -> 0.812 | 29.4 % / 15.7 % / 5.2 % |
| `perf_text_truetype.pdf` | 0.722 -> 0.768 | 0.887 -> 0.912 | 0.761 -> 0.835 | 27.0 % / 15.9 % / 4.6 % |
| `perf_text_type1.pdf` | 0.922 -> 0.964 | 0.986 -> 0.969 | 0.904 -> 0.898 | 9.4 % / 5.7 % / 1.7 % |
| `perf_text_type3_bitmap.pdf` | 0.576 | 0.774 | 0.709 | 35.5 % / 21.5 % / 15.3 % |
| `perf_text_cjk_nonembedded.pdf` | 0.9201 -> 0.9212 | 0.9582 -> 0.9587 | 0.9612 -> 0.9606 | 1.34 % / 0.98 % / 0.66 % |
| `perf_text_type3_vector.pdf` | 0.765 -> 0.765 | 0.862 -> 0.862 | 0.757 -> 0.757 | 16.1 % / 10.2 % / 6.8 % |
| `standard_fonts.pdf` (10 pages; worst page, page 3) | 0.846 -> 0.850 | 0.904 -> 0.906 | 0.940 -> 0.939 | up to 7.6 % / 4.4 % / 1.6 % (worst page; page 9 is lowest: 6.9 % / 3.7 % / 0.87 %) |

**Superseded.** This section measured what unhinted outlines can do: the dense text pages stayed at 4.6 to 29 % of the pixels over
tolerance, so per-file SSIM floors were proposed. The user rejected floors in favour of hinting glyphs with a port of FreeType 2.4.3; the
residual table and the floor proposal were removed, and the results of the hinted renderer are in "Glyph hinting" below. The
experiments above (origin quantisation, gamma, offsets) remain valid for the outline path.

**Known side effects of the baseline snap.** Vertical-writing CJK text floors each glyph's y on its own, so the gap between stacked
glyphs can vary by up to 1 px. Underlines drawn as paths are not snapped while the text above them moves up by up to 1 px.

## Glyph hinting (FreeType 2.4.3 port wired into glyph drawing), 2026-12-18

Glyphs are loaded with the FreeType port (TrueType bytecode, PostScript hinter or auto-hinter), rasterised with its scan converters at a
subpixel origin and cached as bitmaps (`Rendering/Canvas/CanvasGraphics.HintedText.cs`, `GlyphRasterizer`, `GlyphBitmapCache`,
`FreeType/FtFontFace`, settings in `PageRenderOptions.GlyphHinting`). Fill-only text is composited from the bitmaps; stroke, clip and
pattern-filled text use the hinted outline as a path. Type 3 glyphs are unchanged. Measured with the runner
(`ReferenceCompare.exe imgscan <filter> <pages> <variants> <spec>...` compares one or more `GlyphHintingOptions.Parse` specs against the reference
renders, `cmpcrop` shows our render above the reference; `render`/`shiftscan` as before); runs are in `_PortCorpus/compare/hinting/`.

### What the reference does (found by measurement, not from any source)

The reference reproduces to SSIM 0.995 to 1.000 (0.0 to 0.5 % of the pixels over tolerance) when the glyphs are:

1. hinted by the font's **native** hinter (TrueType bytecode, PostScript hinter) with the **normal** load target, not the auto-hinter and not the
   light/mono targets;
2. hinted at the size **floored to whole pixels and not scaled back** (8 pt at 150 dpi is 16.67 px: hinted and drawn at 16 px; the PDF
   widths still place the glyphs). Round, ceil, exact-with-scale-back are all clearly worse at 150 dpi;
3. placed at **quarter pixels horizontally, floored** (pen x rounded down to a multiple of 1/4 px) and at **whole rows vertically, floored**
   (anti-aliased output), at whole pixels horizontally for aliased output; from 30 px per em on (anti-aliased) also at whole pixels
   horizontally;
4. rendered by the **monochrome** scan converter from a **normal**-target hinted outline when anti-aliasing is off (not a thresholded gray
   rendering, not the mono load target, which hints differently).

### Decision table (SSIM, then % of pixels over tolerance, summed over the page-1 files shown; "5 files" = `perf_text_cff`, `_cid_truetype`, `_truetype`, `_type1`, `_standard14`)

| Question | Alternatives measured | Result |
|---|---|---|
| Hinter | none (FreeType unhinted) / native / auto-hinter / FreeType's own choice (`Default`) / AGG outline | native for TrueType, CFF, Type 1. Per file at 150-aa: cff 0.850 (AGG) 0.893 (none) **0.9997** (native) 0.831 (auto); cid_truetype 0.905 / 0.881 / **0.9985** / 0.925; truetype 0.912 / 0.887 / **0.9987** / 0.928 |
| Hinter, substitute fonts (Foxit, fonts without a program) | native / none / auto, normal / light target | **auto-hinter with the light target** (150-aa 0.8911 AGG, 0.8664 none, 0.8146 native, 0.9075 auto; light target adds 0.002 to 0.01). The reference draws these with fonts we do not have, see below |
| Load target (aa) | normal / light / mono | normal: 5 files 72-aa 0.9218 (normal), 0.9096 (light), 0.9035 (mono); 150-aa 0.9808 / 0.9733 / 0.9712 |
| Load target and rasterizer (no aa) | normal+mono raster / light / mono target / gray thresholded at 50 % | normal + monochrome rasterizer: 150-noaa 0.9702; light 0.9577, mono target 0.9556, thresholded gray 0.9553 |
| Size | exact / round / floor / ceil, scale back to the exact size or not (x and y separately) | floor, no scale back: 150-aa 0.9808 vs exact 0.9126, round and ceil 0.8952, floor with scale back 0.9209; 150-noaa 0.9702 vs 0.8616 / 0.8465 / 0.9029. Identical at 72 dpi (8 px) |
| Pen x (aa) | whole / 1/2 / 1/4 / 1/8 / 1/64 pixel; floor or round; extra offsets | **1/4 pixel floor, no offset**: 5 files 72-aa 0.9218 vs 0.8119 (whole), 0.9032 (1/2), 0.9160 (1/8), 0.9078 (1/64), 0.9001 (round); offsets of +-0.25 px 0.877 / 0.881. 150-aa 0.9808 vs 0.8991 / 0.9692 / 0.9758 / 0.9699 / 0.9642 |
| Pen x (no aa) | whole / 1/2 / 1/4 pixel; round | **whole pixels, floor**: 150-noaa 0.9702 vs 0.8897 (1/2), 0.8305 (1/4), 0.7705 (round) |
| Pen x for large glyphs (aa) | quarter pixel always / whole pixels from N px per em (N = 16 .. 45) / by glyph bounding box | whole pixels from **30 px per em**: `complex_ttf_font` 72-aa 0.9784 -> 0.9997, `cff_bluescale_small_zones` 0.9893 -> 1.0000, `ArabicCIDTrueType` 0.9951 -> 1.0000, `issue2833` 150-aa 0.9899 -> 1.0000; costs `mmtype1` 150-aa 1.0000 -> 0.9747 (one MMType1 file at 41 px). Corpus: 72-aa passes 54 -> 56, 150-aa 61 -> 63. The reference's real rule is not known (the glyph bounding box rule fits some files better and others worse) |
| Pen y | whole row floor / round / 1/2 / 1/4 pixel | **floor to the row**: round 0.7918, 1/2 pixel 0.8767, 1/4 pixel 0.8476 (72-aa); same at 150 |
| Advances | PDF widths (the engine's layout) | not varied: placing by PDF widths reproduces the reference to 1.000 on rotated and non-rotated pages, so the reference does not place glyphs by hinted advances; the hinted/linear advance question does not arise |
| Transform (rotated / skewed text) | hint at the size, then `FT_Outline_Transform` (= `FT_Set_Transform`) / unhinted outline / auto-hinter | hint at the size (x axis length, and the y axis component perpendicular to it, so a shear does not change it) then transform: `rotated`, `rotation`, `hello_world_rotated`, 72-aa 0.9983 vs 0.9972 (AGG) and 0.9978 (unhinted FreeType); `rotated.pdf` 150-aa 1.0000. A shear must not enlarge the size: `TrueType_without_cmap` (11.68 px, shear 3.61) hinted at 12 instead of 11 until fixed |
| Type 1 programs | converted CFF (pdf.js `Type1Font` output) / the original program through `PsFace.OpenType1` | original program: the conversion drops the hints. `perf_text_type1` 72-aa 0.9926 (1.67 %) -> 0.9947 (0.26 %), `issue2833` 150-aa 0.9899 -> 1.0000. Glyphs are matched by name, so the engine keeps `Font.Type1Raw` and `Font.Type1GlyphNames` (simple Type 1 fonts only; CID-keyed Type 1 uses the converted CFF) |
| OpenType-CFF | `CFF ` table through `PsFace.OpenCff` | used with the same settings as CFF; the auto-hinter gets `EngineAfFace.FromSfnt`. Not measured on its own (no text page of the corpus has one) |
| Origin of the bitmap cache | (not a quality question) | key: face, glyph id, size 26.6, 2x2 transform (16.16), subpixel origin (26.6), hint mode, target, raster; 32 MiB LRU shared by all renders |

### Results (SSIM; % of pixels over tolerance), AGG outlines before -> hinted after, page 1 unless stated

| File | 72-aa | 150-aa | 150-noaa |
|---|---|---|---|
| `perf_text_cff` | 0.7845 -> **0.9954** (22.9 -> 0.43 %) | 0.8496 -> **0.9997** (16.2 -> 0.11 %) | 0.7479 -> **0.9985** (5.8 -> 0.03 %) |
| `perf_text_cid_truetype` | 0.7711 -> **0.9953** (26.8 -> 0.40 %) | 0.9049 -> **0.9985** (16.3 -> 0.46 %) | 0.8265 -> **0.9962** (4.8 -> 0.09 %) |
| `perf_text_truetype` | 0.7676 -> **0.9952** (26.8 -> 0.31 %) | 0.9121 -> **0.9987** (15.9 -> 0.41 %) | 0.8348 -> **0.9965** (4.6 -> 0.08 %) |
| `perf_text_type1` | 0.9645 -> **0.9947** (9.5 -> 0.26 %) | 0.9690 -> **0.9999** (5.7 -> 0.05 %) | 0.8984 -> **0.9996** (1.7 -> 0.01 %) |
| `perf_text_standard14` (substitute) | 0.6546 -> 0.6305 (29.4 -> 28.9 %) | 0.8911 -> 0.9075 (15.7 -> 15.2 %) | 0.8122 -> 0.8602 (5.2 -> 3.9 %) |
| `perf_text_cjk_nonembedded` (substitute) | 0.9212 -> 0.9200 (1.34 -> 1.32 %) | 0.9587 -> 0.9616 (0.98 -> 0.86 %) | 0.9606 -> 0.9632 (0.66 -> 0.59 %) |
| `standard_fonts` (10 pages, mean) | 0.8795 -> 0.8802 (7.1 -> 7.0 %) | 0.9247 -> 0.9248 (4.0 -> 3.9 %) | 0.9561 -> 0.9572 (1.21 -> 1.18 %) |
| `perf_text_type3_vector` / `_bitmap` | unchanged (Type 3: operator lists) | unchanged | unchanged |
| `mmtype1` | 0.9498 -> 1.0000 | 0.9772 -> 0.9747 | 0.9466 -> 1.0000 |
| `cff_bluescale_small_zones` | 0.9788 -> 1.0000 | 0.9772 -> 1.0000 | 0.9748 -> 0.9998 |
| `complex_ttf_font` | 0.9889 -> 0.9997 (1.0 %) | 0.9940 -> 0.9997 (1.6 %) | 0.9867 -> 0.9997 (2.1 %) |
| `ArabicCIDTrueType` | 0.9928 -> 1.0000 | 0.9942 -> 1.0000 | 0.9923 -> 1.0000 |
| `rotated` / `rotation` / `hello_world_rotated` | 0.998 -> 1.000 / 0.9967 -> 0.9977 / 0.9973 -> 0.9981 | 0.9992 -> 1.0000 / 0.9982 -> 0.9991 / 0.9979 -> 0.9983 | 0.9988 -> 1.0000 / 0.9973 -> 0.9987 / 0.9974 -> 0.9981 |
| `xref_command_missing`, `bad-PageLabels` (substitute) | 0.9125 -> 0.9464, 0.8911 -> 0.9254 | 0.9527 -> 0.9778, 0.9508 -> 0.9759 | 0.9467 -> 0.9695, 0.9288 -> 0.9594 |

The five text files that use embedded fonts (cff, cid_truetype, truetype, type1 and the rotated pages) now meet the tolerance (<= 0.5 % over
tolerance, SSIM >= 0.98) in every variant: 72-aa, 150-aa and 150-noaa (`perf_text_cid_truetype` 150-aa 0.46 %, `perf_text_truetype` 150-aa 0.41 %).

**Corpus** (all 123 comparable pages, 10 pages per document at most; mean SSIM / mean % over tolerance / passes): 72-aa 0.9157 / 10.91 % / 50 ->
0.9234 / 10.03 % / **57**; 150-aa 0.9385 / 9.30 % / 56 -> 0.9426 / 8.77 % / **63**; 150-noaa 0.9319 / 8.42 % / 60 -> 0.9397 / 8.22 % / **68**.
The remaining failures are not glyph hinting (shadings, patterns, soft masks, JPX, Type 3, see "Worst files").

### Residual, with the cause per file

* `perf_text_standard14` (SSIM 0.63 / 0.91 / 0.86), `many_inferred_links`, `bad-PageLabels`, `xref_command_missing`, `standard_fonts`,
  `perf_text_cjk_nonembedded`: fonts without a program. The reference draws a different substitute face (visibly a lighter, narrower sans with
  its own hinting; for CJK the face is unknown) than the bundled Foxit fonts, so shapes differ whatever the hinting. The
  hinted Foxit glyphs are still closer than AGG outlines on 150 dpi and aliased output; at 72-aa `perf_text_standard14` is 0.024 worse
  than AGG (0.6305 vs 0.6546) and `many_inferred_links` 150-aa 0.9576 -> 0.9486. Not fixable without the reference's fonts.
* `perf_text_type3_*`: Type 3 glyphs (bitmap font scaling, vector operator lists) are not text rendering.
* `complex_ttf_font` (1.0 to 2.1 % over tolerance at SSIM 0.9997) and `TrueType_without_cmap` (0.9820 / 0.9854 / 0.9801, 1.25 / 0.98 / 0.47 %):
  an Arabic font and a sheared italic; remaining differences are single glyph rows. `TrueType_without_cmap` 72-aa was 0.9842 with AGG; with
  `size=round` it measures 0.9965, but round is 0.07 worse on the 150 dpi text pages, so it was not adopted.
* `mmtype1` 150-aa 0.9747 (2.3 %): the whole-pixel rule at 30 px per em is wrong for this Multiple Master CFF at 41 px (quarter pixels give 1.0000);
  the rule is a fit to six files (see the table) and the true criterion is unknown.
* `issue2833` 72-aa (0.9869, 0.65 %) and 150-aa now 1.0000.

### Defaults and API

`PageRenderOptions.GlyphHinting` (`GlyphHintingOptions`): `Enabled` true; `TrueType`, `Type1`, `Cff`, `OpenTypeCff` native, `Substitute` auto with
`SubstituteTarget` light; `TargetAa`/`TargetNoAa` normal; `XSteps` 4 (aa), `XStepsNoAa` 1, `YSteps` 1, floor; `WholePixelPpem` 30; `SizeMode` floor,
`ScaleToSize` false; `MaxPpem` 256 (larger glyphs are outline paths); `CacheBytes` 32 MiB; `OffsetX/Y` 0. `GlyphHintingOptions.Parse("key=value;...")` is the
measurement hook (`PDFENGINE_GLYPH` in the runner). `Enabled = false` restores the AGG outline path with the old text offsets.
The first use of a font opens it in the FreeType loaders (the TrueType bytecode `prep` runs again on each size change of a face). Speed (whole
`render` process including start-up, one run): `perf_text_truetype` 150 dpi 1.16 s with AGG outlines, 0.64 s hinted (the bitmap cache pays);
`perf_text_cff` 1.04 s vs 0.80 s.

## Hardening (fuzzing of the parsing layers), 2026-12-17

**Harness.** `tests/PdfViewerLibrary.Engine.Tests/Fuzz/` (shared with the console tool `tools/Fuzz`, net8.0-windows and net48).
Each case is one PDF (or a `.bcmap`) and is a pure function of (master seed, index), so every failure is replayed with
`Fuzz case INDEX --seed S`. Seeds: the 93 corpus PDFs raw, the same rewritten uncompressed, 353+356 per-object mini documents
(fonts, images, shadings, functions, CMaps, colour spaces, font files, forms, ICC), 6 synthetic documents (`/W`, functions, shadings,
colour spaces, images) and the 168 built-in binary CMaps. Mutations: bit flips, byte insert/delete, truncation, chunk duplication/swap,
numeric tokens replaced by extremes, dictionary-key deletion, name replacement, deep nesting. Every case drives `PdfFile.Open`,
Catalog/outline/links/info, all pages, every object (stream decoders, lexer/parser, images, CMaps, functions, shadings, fonts and font
programs, colour spaces). Each case has a 20 s deadline on a 1 MiB-stack worker; the tool runs 10 child processes, each with a 1.5 GB
heap limit, and counts a hang (exit 3), memory (exit 4) or any other process death (stack overflow `0xC00000FD`) as a bug.
Acceptable: `PdfException` subclasses and `FormatException` (the existing tests require the latter from CCITT and `PdfStringUtils`).
Everything else (IndexOutOfRange, NullReference, InvalidCast, Overflow, OutOfMemory, StackOverflow, hang) is a bug.
`Fuzz stack FILE` (net48 build) prints the stack of a hung case; `Fuzz min FILE` minimises an input (ddmin); `Fuzz baseline` runs every unmutated seed.
To keep memory-hungry cases finishing under the 1.5 GB limit, the harness (only) lowers `MaxDecodedStreamSize` to 24 MiB and `MaxCMapEntries` to 2^20 (`FuzzLimits.Apply()`); the engine defaults below are unchanged.

**Statistics.** About 1.6 M cases executed (about 1.47 M distinct (seed, index) pairs; the seed 20260101 rounds r3/r5 repeated indices of
r1/r2): 14 rounds, each of 3 000 to 70 000 cases per seed. The last full round (seeds 3001, 3002, 3003, 3 x 70 000 = 210 000 cases) found
0 bugs, 0 process deaths and 0 guarded internal errors. Roughly 25% of mutants stop at `InvalidPdfException` in `XRef.IndexObjects`
(too damaged to open), the rest reach the decoders. The 1 058 unmutated seeds run with 0 bugs (`baseline`).

**Bug classes found and fixed at the root** (each has a minimised or original input in `Fuzz/Regressions`, 33 files):

| Class | Root cause | Fix |
| --- | --- | --- |
| Overflow on valid corpus files (`issue6231_1`, `perf_shadings_mesh_triangles`) | mesh lattice with fewer than 2 rows gave a negative array size | `Math.Max(0, ...)` in `MeshShading.BuildMeshVertexData` |
| IndexOutOfRange (CMap) / ArgumentOutOfRange | bad codespace byte count; `bcmap` number too long | `FormatError` |
| OutOfMemory / near hang in CMap and sampled functions | `/BitsPerSample` 2^32 saturated, huge sample tables, 16 M map entries under a memory limit | `bps` 1..32, `lengthD * 8 <= MaxDecodedStreamSize` |
| IndexOutOfRange in tint transforms (`AlternateCS`) | function wrote more outputs than the destination holds | scratch buffer, typed-array semantics, in `PdfFunction.Invoke` |
| Stack overflow | arrays/dictionaries nested 100 000 deep; stitched functions that fetch each other (fresh dictionaries each time, so the ancestor check misses) | `Parser.GetObj` depth `MaxNesting`; stitched function depth |
| `/W` and `/W2` ranges | `[0 2147483647 500]` makes billions of dictionary entries (pdf.js has no cap) | ranges clipped to CID 0xFFFF, 1 M entries per font (`FontLoader.ExtractWidths`) |
| JBIG2 (about 12 classes) | segment-type table one too small; symbol, pattern and export counts of 2^32; export runs of 2^32; empty height classes looped forever; pattern index past the last pattern; halftone without patterns; bitmaps above 65 535 / 2^29; Huffman tables of 2^32 lines; symbol ids past the dictionary; garbage decoded after the data ended (hangs) | caps and checks listed below; pixels outside a bitmap read 0 |
| JPX (about 6 classes) | SIZ of 2^31 x 2^31; no tiles; label table index; missing tile or quantisation data; `width * height` overflow per resolution | SIZ and resolution checks, `JpxException` |
| JPEG OutOfMemory | 65 535 x 65 535 x 4 components | pixel limit in `PrepareComponents` |
| Image OutOfMemory/hang | dictionary `/Width` x `/Height` of billions | `PdfLimits.CheckedPixels` in `PdfImage` |
| Colour spaces | `Indexed` with a Pattern base or `hival` of 2^31, `DeviceN` over `/Pattern` (negative array length) | `FormatError` in `IndexedCS` / `AlternateCS` |
| Encryption hang | `/Length` of 2^30 bits drives a 50-round MD5 loop over the key length | key length 40..256 bits |

**Limits introduced** (`Core/PdfLimits.cs`, public mutable statics so a host can tighten or loosen them):

| Limit | Value | Precedent |
| --- | --- | --- |
| `MaxDecodedStreamSize` (`DecodeStream.EnsureBuffer`) | 512 MiB | PDFium Flate `kMaxTotalOutSize` 1 GiB |
| `MaxImageDimension` | 0x1FFFF per side; the decoded bytes of an image (`ceil(w * components * bpc / 8) * h`; JPEG/JPX: `w * h * components`; JBIG2: one byte per pixel) are bounded by `MaxDecodedStreamSize`. There is no pixel-count limit (an A0 scan at 600 dpi, JPEG panoramas and large JPX are valid) | PDFium `CPDF_DIB` `kMaxImageDimension` 0x01FFFF; pdf.js has no limit |
| `MaxJbig2ImageSize` | 65 535 per side (area also below 2^29 and `MaxDecodedStreamSize`) | PDFium `kJBig2MaxImageSize` |
| JBIG2 referred segments / symbols / patterns | segment types 64; 2^20 new or exported symbols; pattern index 65 535; instances <= 32 x data size | PDFium `kJBig2MaxReferredSegmentCount` 64, `kJBig2MaxExportSymbols`/`MaxNewSymbols` 2^20, `kJBig2MaxPatternIndex` 65 535 |
| `MaxNesting` (parser, stitched functions) | 64 | PDFium `kParserMaxRecursionDepth` 64 |
| `MaxCMapEntries` | 2^24 - 1 | pdf.js `MAX_MAP_RANGE` (unchanged; an existing test depends on it) |
| `MaxWidthsRange` / `MaxFontTableEntries` | 0xFFFF / 2^20 | defensive, no precedent (CIDs are 16-bit) |
| Encryption key length | 40..256 bits | PDFium rejects keys over 32 bytes |
| Arithmetic decoder past the data end | 64 K bytes, JBIG2 only (`ArithmeticDecoder.LimitOverrun`); JPX is not limited because truncated code-blocks are legitimate there | heuristic |
| Pixels decoded after the arithmetic data ended (JBIG2 context) | 4 M | heuristic |
| Empty JBIG2 height classes in a row | 4 096 | heuristic |
| Huffman table lines (JBIG2 tables segment) | 65 536 | heuristic |

The four marked "heuristic" have no precedent in the JBIG2 specification, PDFium or pdf.js: they are values chosen far above anything a valid stream needs,
to stop damaged data that would otherwise loop for minutes. `PdfLimits` is `internal` (no public API growth before the API review).

Behaviour changes to note: images with a side over 131 071, or whose decoded bytes exceed 512 MiB, are now a `FormatError` when the image is built
Decoded images between 512 MiB and 2 GiB, which the old `int.MaxValue` ceiling accepted, are now rejected (PDFium: 1 GiB); a JPX resolution level is bounded to 512 MiB of 4-byte coefficients (`CheckedSize`, no uncatchable OutOfMemory on net48). The old `int.MaxValue` row check in `PdfImage` was redundant and is removed. (the draw-size check in `CreateImageData` is unchanged and still tested by `ADrawSizeBeyondTheArrayLimit_IsAFormatError`).
`Jbig2Stream`, `JpxStream` and `JpegStream` run their decoders inside `CodecGuard` (`Core/CodecGuard.cs`), which turns an unexpected
internal exception (IndexOutOfRange, NullReference, InvalidCast, Overflow, ...) of these three large ported codecs into the public
`CodecError : FormatError` (with the original as `InnerException`). The tool reports such cases separately and the regression and smoke tests fail on them; the last round had none, but
the guard stays as the boundary for codec states the fuzzing did not reach. All other layers are not guarded and throw only engine exceptions.

**Not covered / residual.** Only the parsing layers were fuzzed, not rendering, the evaluator or text. Memory is bounded by the limits above,
not by a per-document budget (a 256 M pixel image still takes gigabytes; hosts that need less can lower `PdfLimits`). The JPX bit-model
case found in round 2 (220 KB input) and the CMap out-of-memory input (needs the harness heap limit) are not stored in `Regressions`, only
fixed. Run-time of the regression test: under 10 s. Reproduce: `dotnet run --project tools/Fuzz -c Release -f net8.0-windows -- run --cases 70000 --seed 3001 --jobs 10 --out DIR`.

**Rotated text is unmeasured.** The snap floors in device space for 90/180/270 degree text (the baseline moves toward -x or -y whatever the
text direction), so for 180 and 270 degrees it moves toward the descender side. The corpus has no rotated reference page, so this was
not measured and may be wrong for those directions; only upright text is backed by the measurements above.
## Managed adapter: render speed (Phase 4 budget)

`PdfViewerLibrary.Test/RenderBenchmark.cs` (skipped unless `PDFVIEWER_BENCHMARK=1`, category `Benchmark`): page 1 of 24
pdf.js corpus files rendered at 150 dpi through `IPdfWrapper.RenderPage(..., force)` on both engines, median of 5 renders
after a warm-up, net48 x64, Release. Each file is also exported once as JPEG per engine and its dark pixels counted, to
check that the page was really drawn; a file that is empty on one engine only is excluded from the statistics.
Result of the last run, on an idle machine (23 files compared, colorspace_cos excluded): median managed/native ratio 0.63,
geometric mean 0.49, worst 3.65 (simpletype3font, 14 ms native against 52 ms managed). Budget: 2x. Over 2x: simpletype3font
(3.65), gradientfill (2.43) and devicen (2.01, borderline); blendmode (1.97) and cmykjpeg (1.77) are just under. The absolute
differences are 20-35 ms for the small files; the adapter adds one lock and one bitmap conversion per render, the time is in
the engine (operator list evaluation, Type3 glyph, shading, CMYK/DeviceN conversion, blend-mode compositing), so it is left
to the engine tuning task. Pages whose ink differs (alphatrans, issue1002, extgstate) are an engine fidelity matter, not an
adapter one; colorspace_cos is empty on the native engine (a native defect).

| file | native ms | managed ms | ratio | dark pixels native/managed |
| --- | --- | --- | --- | --- |
| tracemonkey.pdf | 731.4 | 282.3 | 0.39 | 121220/118455 |
| TAMReview.pdf | 375.4 | 93.1 | 0.25 | 82805/84300 |
| alphatrans.pdf | 143.3 | 90.9 | 0.63 | 296875/227163 |
| rotation.pdf | 124.3 | 44.1 | 0.35 | 3148/2979 |
| helloworld-bad.pdf | 78.2 | 3.8 | 0.05 | 576/564 |
| simpletype3font.pdf | 14.2 | 51.9 | 3.65 | 1623/1634 |
| gradientfill.pdf | 18.4 | 44.7 | 2.43 | 186143/185918 |
| blendmode.pdf | 276.4 | 543.3 | 1.97 | 278382/277261 |
| smaskdim.pdf | 196.9 | 41.3 | 0.21 | 1217/1226 |
| clippath.pdf | 1.8 | 1.6 | 0.89 | 31500/31626 |
| cmykjpeg.pdf | 24.1 | 42.7 | 1.77 | 52042/48765 |
| devicen.pdf | 17.0 | 34.2 | 2.01 | 81182/80395 |
| extgstate.pdf | 63.4 | 42.7 | 0.67 | 2199/7911 |
| tiling-pattern-box.pdf | 4027.4 | 5439.8 | 1.35 | 3720/4607 |
| shading_extend.pdf | 176.1 | 127.1 | 0.72 | 735044/734889 |
| arial_unicode_en_cidfont.pdf | 114.5 | 52.9 | 0.46 | 18435/18281 |
| ZapfDingbats.pdf | 556.3 | 151.3 | 0.27 | 102604/108955 |
| glyph_accent.pdf | 30.9 | 2.1 | 0.07 | 1480/1415 |
| pdfjs_wikipedia.pdf | 450.8 | 130.7 | 0.29 | 157338/166250 |
| S2.pdf | 671.6 | 650.7 | 0.97 | 566975/570534 |
| issue1002.pdf | 272.2 | 64.9 | 0.24 | 28335/3136 |
| asciihexdecode.pdf | 63.9 | 55.2 | 0.86 | 3543/3442 |
| colorspace_cos.pdf | 54.3 | 55.8 | 1.03 | 0/42831 |
| TrueType_without_cmap.pdf | 39.7 | 0.8 | 0.02 | 359/296 |

Not measured: x86, net8, larger documents.

### Speed work (Phase 4 tuning), 2026-12-18

Every file of the benchmark is now far inside the 2x budget (adapter benchmark below: median ratio 0.32, worst S2 1.12).
Method: `PdfEngine/tools/RenderProfiler` (net48 x64; `time` prints evaluator and paint medians, a SHA-1 of the BGRA pixels and
the `RenderToBitmap` time of the adapter path; `sample FILE` is a stack sampler built on `Thread.Suspend`, .NET Framework only;
`ops FILE` counts the operators of page 1). The measured top costs were not the ones named in the first benchmark:

- **Bitmap clear** (`DibBitmap.Clear`) wrote 4 bytes per pixel through `FxDib.SetDib` and took 87 percent of the time of
  simpletype3font, 70 percent of devicen/cmykjpeg, i.e. 20-30 ms per A4 page at 150 dpi on every render and on every layer. It
  now fills one row and copies it to the others (`Buffer.BlockCopy`); the 8 bpp fills use doubling copies.
- **BGRA conversion** (`ToBgraBytes`/`ToBitmap`) went pixel by pixel through a `switch`; a BGRA bitmap is now copied row by
  row (and `ToBitmap` copies straight from the DIB buffer).
- **Layers**: elements drawn with a blend mode, soft mask or in a knockout group, and transparency groups, were drawn on a
  full-page layer that was cleared, cut out (knockout), multiplied (soft mask, alpha) and composited over the whole page. The
  driver (`AggDeviceDriver.DirtyBox`/`MarkDirty`) now records where a layer was drawn (rasterizer bounds, images, rectangles;
  the code that paints straight into the bitmap - patterns, shadings, group compositing - marks the clip box), the element
  layer's driver is clipped to the parent's clip box (`SetBaseClipBox`), and those steps plus `ReturnLayer` (which now clears
  the dirty area only, pooled layers are always clear) work on that area. `DibBitmap.MultiplyAlpha/MultiplyAlphaMask` and
  `ClearRegion` take a region.
- **`ScanlineCompositor.CompositeRowBgra2Bgra`** (blend modes over BGRA) is now an `unsafe` loop (bounds are checked once per
  row, no `RgbI` structs); the arithmetic is unchanged.
- Not changed because they are no longer top costs: Type3 glyph bitmap cache, gradient lookup tables (the gradient colour
  rounds per pixel and a table would change pixels), CMYK/DeviceN caching. Remaining largest costs in the corpus: soft mask
  group rendering (perf_transparency_soft_masks, 1.8 s), shading patterns used as text fill (ShowText-ShadingPattern, 1.7 s,
  per-pixel colour function), function-based and mesh shadings (0.5-1 s), scan-bad (evaluator, image filters, 0.6 s).

Output check: the SHA-1 of the rendered bitmaps (page 1, 150 dpi, anti-aliased) of all 93 corpus files and of the 24 benchmark
files is identical before and after (no bug was fixed, no pixel changed), except one theoretical difference: a knockout-group
element used to cut its shape out of the group outside the clip box; it now cuts inside the clip box only (no corpus file is
affected). `RenderSpeedRegressionTests` keeps the hashes of the 24 benchmark files (identical on net48 and net8.0) and tests
the new clear/region/dirty/compositor code.

Whole corpus (93 files of `_PortCorpus/pdfs`, page 1 at 150 dpi, sum of per-file medians, in-process, net48 x64): 77.6 s before,
13.0 s after (perf_transparency_blend_modes 43.2 s -> 0.7 s, perf_transparency_groups 18.1 s -> 0.5 s, perf_transparency_soft_masks
4.9 s -> 1.9 s). The machine was shared with other jobs, so single runs vary by up to 2x; the table below is the minimum of three
alternating runs (before/after builds), each the median of five renders, of `PageRenderer.RenderToBitmap` (the adapter path),
in-process, milliseconds:

| file | before ms | after ms | speed-up |
| --- | --- | --- | --- |
| tracemonkey.pdf | 153.6 | 116.4 | 1.3x |
| TAMReview.pdf | 66.3 | 48.5 | 1.4x |
| alphatrans.pdf | 88.8 | 49.8 | 1.8x |
| rotation.pdf | 34.2 | 6.2 | 5.5x |
| helloworld-bad.pdf | 3.7 | 0.6 | 6.2x |
| simpletype3font.pdf | 31.2 | 4.4 | 7.1x |
| gradientfill.pdf | 45.0 | 16.8 | 2.7x |
| blendmode.pdf | 472.4 | 59.7 | 7.9x |
| smaskdim.pdf | 32.0 | 5.8 | 5.5x |
| clippath.pdf | 2.8 | 0.4 | 7.0x |
| cmykjpeg.pdf | 51.6 | 15.9 | 3.2x |
| devicen.pdf | 31.1 | 4.9 | 6.3x |
| extgstate.pdf | 31.3 | 4.6 | 6.8x |
| tiling-pattern-box.pdf | 122.3 | 63.7 | 1.9x |
| shading_extend.pdf | 103.5 | 62.8 | 1.6x |
| arial_unicode_en_cidfont.pdf | 33.2 | 6.8 | 4.9x |
| ZapfDingbats.pdf | 104.6 | 53.6 | 2.0x |
| glyph_accent.pdf | 1.1 | 0.6 | 1.8x |
| pdfjs_wikipedia.pdf | 117.1 | 77.9 | 1.5x |
| S2.pdf | 430.3 | 414.8 | 1.0x |
| issue1002.pdf | 38.1 | 26.5 | 1.4x |
| asciihexdecode.pdf | 37.0 | 6.6 | 5.6x |
| colorspace_cos.pdf | 55.2 | 49.5 | 1.1x |
| TrueType_without_cmap.pdf | 0.7 | 0.2 | 3.5x |
| total | 2087 | 1097 | 1.9x |

Adapter benchmark after the work (`RenderBenchmark`, both engines, same method as above, native measured in the same run):
23 files compared, median ratio 0.32, geometric mean 0.25, worst 1.12 (S2); every previously slow file is below 1 (simpletype3font
0.39, gradientfill 0.86, devicen 0.49, blendmode 0.37, cmykjpeg 0.86).

| file | native ms | managed ms | ratio | dark pixels native/managed |
| --- | --- | --- | --- | --- |
| tracemonkey.pdf | 294.3 | 199.7 | 0.68 | 121220/118333 |
| TAMReview.pdf | 248.9 | 78.5 | 0.32 | 82805/83136 |
| alphatrans.pdf | 233.8 | 66.5 | 0.28 | 296875/227165 |
| rotation.pdf | 82.8 | 11.8 | 0.14 | 3148/2894 |
| helloworld-bad.pdf | 35.1 | 1.4 | 0.04 | 576/564 |
| simpletype3font.pdf | 18.8 | 7.4 | 0.39 | 1623/1634 |
| gradientfill.pdf | 27.8 | 24.0 | 0.86 | 186143/185918 |
| blendmode.pdf | 228.8 | 84.7 | 0.37 | 278382/277248 |
| smaskdim.pdf | 88.2 | 8.2 | 0.09 | 1217/1212 |
| clippath.pdf | 2.9 | 1.0 | 0.33 | 31500/31626 |
| cmykjpeg.pdf | 27.7 | 23.8 | 0.86 | 52042/48765 |
| devicen.pdf | 17.4 | 8.4 | 0.49 | 81182/80395 |
| extgstate.pdf | 33.7 | 8.1 | 0.24 | 2199/7916 |
| tiling-pattern-box.pdf | 4177.5 | 106.4 | 0.03 | 3720/4969 |
| shading_extend.pdf | 157.5 | 79.8 | 0.51 | 735044/734719 |
| arial_unicode_en_cidfont.pdf | 70.9 | 14.2 | 0.20 | 18435/18418 |
| ZapfDingbats.pdf | 276.8 | 81.4 | 0.29 | 102604/107609 |
| glyph_accent.pdf | 7.1 | 1.4 | 0.19 | 1480/1415 |
| pdfjs_wikipedia.pdf | 267.6 | 123.7 | 0.46 | 157338/165748 |
| S2.pdf | 1139.2 | 1271.6 | 1.12 | 566975/570551 |
| issue1002.pdf | 230.9 | 79.1 | 0.34 | 28335/3361 |
| asciihexdecode.pdf | 101.8 | 9.6 | 0.09 | 3543/3445 |
| colorspace_cos.pdf | 55.0 | 77.8 | 1.42 | 0/42831 (excluded) |
| TrueType_without_cmap.pdf | 22.6 | 0.6 | 0.03 | 359/296 |
## Text gaps pass, 2026-12-18

`TextPipelineCorpusTests` (engine, PDF to `DocumentText`): page text exact 104 of 123 pages (63 of 82 non-empty; was 100/59), word list 104 of 123 (was 99),
physical export 70 of 78 documents (was 67), reading order 71 of 78 (was 66). `TextCorpusTests` (rebuilt from recorded words): page text 84 of 106, word lists 88 of 106.
`PdfToTextCorpusTests`: 103 of 124 pages equal the native text (was 98). The gates were raised to these numbers.
The three formerly skipped tests have Managed-engine versions in `PdfWrapperPageTests` (`ManagedWordList_...`, `ManagedGetBitmap_...`,
`ManagedExtractText_...`); they pass. `PdfViewerLibrary.Test` x64: 468 passed, 4 skipped. The rules: `TEXT-LAYOUT.md` ("Text gaps pass").

Remaining failures (page text) and causes: `perf_text_cff/1`, `perf_text_standard14/1`, `shading_extend/1` (column pitch not derivable), `standard_fonts/1..10`
(nonlinear column tables), `ArabicCIDTrueType/1` (one RTL line one column off), `XiaoBiaoSong/1` and `SimFang-variant` (GBK TrueType fonts),
`bug900822/1` (faux-bold overprint copies), `issue2948/1`, `issue6231_1/1`, `rotated/1` (graph labels, rotated vertical stacks). `perf_text_type3_vector/1`
matches in the engine pipeline but differs in `PdfToText` (viewer conversion; not investigated). No reference file in this list shows garbage or missing
native text, so no new known defect was added.

### Tiny glyphs (minimum hinted size), 2026-12-18

Below about 8 ppem the hinted path drew almost no ink: the size is floored without scale back, so text of 1.0 to 1.99 ppem (a 100 x 130
thumbnail) was hinted at 1 ppem and came out as 1 to 2 pixel specks. `GlyphHintingOptions.MinPpem` (default 6, spec key `min`) draws glyphs
smaller than that on either axis with the outline path; a glyph the hinted path leaves empty also falls back to the outline path instead of being dropped.
The corpus cannot choose the value: `imgscan` passes are identical for `min` 1 to 8 (72-aa 57/123, 150-aa 63/123, 150-noaa 68/123, text is 8 ppem or larger)
and worse from 10 (72-aa 53/123). Full run (`compare/tiny-glyphs/before|after`): 712 checks pass, 247 fail both times.
## Shading and pattern fidelity (task shading-fix), 2026-12-18

Review round 1 changed this conclusion in two places (below): the faceted patch outline and the rotated-cell line dropouts were engine defects, now fixed.

Question: do `tiling_shading_ctm`, `perf_patterns_tiling_colored`, `perf_shadings_function_based`, `function_based_shading_cmyk`,
`coons-allflags-withfunction`, `tensor-allflags-withfunction`, `perf_shadings_mesh_patches`, `perf_shadings_axial_radial`,
`radial_gradients`, `ShowText-ShadingPattern`, `tiling-pattern-box`, `shading_extend` fail because of an engine bug? Method: each file
rendered through `PageRenderer` (the path of `ReferenceCompare run`/`render`; `ManagedEngine` calls it, so the earlier fixes are reached),
reference, our render and the diff looked at side by side, then the spec, pdf.js and PDFium decide. Result: **two engine defects found and fixed after review** (mesh patch tessellation, rotated tiling sampling without anti-aliasing); every other remaining failure is a defect of the reference (rows added to the known-defects table above) and our
output is pinned by exact-pixel tests (`Rendering/Paint/ShadingPatternFidelityTests`, 17 tests, synthetic one-page PDFs plus the corpus
files). Whole-corpus re-run after the review fixes (`ReferenceCompare run`, output `compare/shading-fix`): 150 dpi no AA 67 of 125 image checks pass (the harness counts 125 pages; `hinting/final.txt` reported 68/123 with its own page set and script, so the two totals are not directly comparable), 150 dpi AA 62/125, 72 dpi AA 56/125; documents 32 pass, 59 fail, 1 skip. The per-file values before (hinting) and after, at 150 dpi no AA, are in the table below. About 13 of the failing pages fail only because of the reference defects in this table (`tiling_shading_ctm` 1, `function_based_shading_cmyk` 2, `perf_shadings_function_based` 1, the two `*-allflags-withfunction` 2, `perf_patterns_tiling_colored` 1, `perf_shadings_axial_radial` 1, `perf_shadings_mesh_patches` 1, `radial_gradients` 3, `ShowText-ShadingPattern` 1). `KnownDefects.cs` models document-level API differences only and has no per-page image entries; the orchestrator must add image-level entries for these pages if the harness should stop counting them as failures.

The mesh patch split (`MeshShading`, deviation from pdf.js) measures the patch size in shading-space coordinate units (about 2 per chunk, clamped to 3..20), not in user or device units: a mesh with 0..1 coordinates enlarged by `cm` keeps pdf.js's behaviour (3 chunks per side), a mesh in large units reaches the cap of 20 (441 vertices per patch). `MeshShadingTests.Type6_PatchSizeIsMeasuredInShadingSpaceUnits` pins this.

Why the earlier gates did not "catch" them: the earlier gates (`GraphicsFidelityCorpusTests`, `ShadingPaintCorpusTests`) pin the managed
output (its own checksums), not the reference, so they stay green while the image comparison against the reference stays red. The
comparison cannot go green by fixing the engine because the reference is the wrong side.

SSIM / % pixels over tolerance at 150 dpi no AA (unchanged), with the cause:

| File | SSIM | Over | Cause (reference defect unless noted) |
|---|---|---|---|
| `tiling_shading_ctm` | 0.014 | 87.0 % | PostScript `sin` is in degrees: each 100 x 100 cell has 2 x 2 smooth periods (what we draw, in the cell, the form and the `sh`); the reference draws a fine checkerboard |
| `perf_shadings_function_based` | 0.795 | 99.9 % | the reference ignores the shading `/Matrix` (a pixel or two at the origin) |
| `function_based_shading_cmyk` | 0.913 | 67.5 % | same (2 pages) |
| `coons-allflags-withfunction`, `tensor-allflags-withfunction` | 0.929, 0.938 | 17.2 % | the reference ignores `/Function` (red ramp); we apply it (green to blue) |
| `perf_patterns_tiling_colored` | 0.711 -> 0.732 | 18.9 -> 20.7 % | reference paints the pattern text black and renders the cells at a coarse resolution; we fill the text with the pattern and draw the cell at device resolution |
| `perf_shadings_axial_radial` | 0.874 | 6.0 % | reference text black; extension cut along a slanted line, not the axis normals |
| `perf_shadings_mesh_patches` | 0.946 -> 0.954 | 3.5 -> 2.6 % | reference tessellates patches into coarse flat quads (colour steps). Outline: ours was faceted (3 straight segments per side), fixed |
| `radial_gradients` | 0.955 | 4.6 % | pages 2, 4, 5: reference does not draw the extended cones (pages 1 and 3 pass) |
| `ShowText-ShadingPattern` | 0.980 | 1.6 % | lines 1 and 2 are filled with an axial shading that ends at x = 470 pt without extend: the text is clipped to it (reference: black text, all of it) |
| `tiling-pattern-box`, `shading_extend` | 0.982, 0.993 | 0.41 %, 0.21 % | already pass at 150 dpi no AA; only the 72 dpi / AA rows are over tolerance (edges) |

A last look for engine defects: the Coons patch edge of `coons-allflags-withfunction` has single-pixel ticks one row below the bottom
edge (grid vertices at a pixel boundary; the reference covers that row). Less than 0.05 % of the page, not changed.

Tests: `ShadingPatternFidelityTests` pins no-extend and extend-start axial pattern fills, radial `sh` with and without extend, type 1
shadings (function and `/Matrix`), the function colours of Coons and tensor patches, the extended cone page of `radial_gradients`, pattern
filled text (shading and tiling), exact tiling cell repetition and `/Matrix` scaling, the 318 pt extension star of
`perf_shadings_axial_radial`, and that the two type 1 corpus files are not blank.

Engine fixes after review:

- **Mesh patch tessellation** (`Shading/MeshShading.cs`, `BuildFigureFromPatch`). pdf.js splits a patch by its share of the shading bounds,
  `ceil(size * 20 / bounds)` clamped to 3..20, so a 34 pt patch of a 612 pt shading got 3 chunks and its Bezier edges came out as 3 straight
  segments (the reference draws the true curves). Deviation from pdf.js: the split is now also at least `ceil(size / 2)` user units
  (still capped at 20). Shadings where patches already fill the bounds are unchanged. Re-recorded: `ShadingPaintCorpusTests` and
  `PatternCorpusTests` for `coons-allflags-withfunction`, `tensor-allflags-withfunction`, `perf_shadings_mesh_patches`, `issue18816`;
  `MeshShadingTests.Type6_PatchSizeFollowsTheShareOfTheMeshBounds` now expects the size rule. New test
  `CoonsPatch_BowedEdgeFollowsTheBezierCurve` (edge midpoint within 1 px of the curve at 150 dpi). `coons`/`tensor-allflags-withfunction`
  stay at 17.2 % (the red ramp of the reference).
- **Rotated tiling cells without anti-aliasing** (`Rendering/Paint/TilingPatternPainter.cs`). The unrotated cell bitmap was sampled
  nearest-neighbour, which drops pixels of a 1 px line under rotation (P1, P3, P5 of `perf_patterns_tiling_colored` have a 30 degree
  `/Matrix`). Without anti-aliasing and with a rotated or skewed matrix the cell is now sampled bilinearly and the alpha thresholded
  (>= 64 painted). Test `RotatedTilingCell_ThinDiagonalLineIsNotBrokenWithoutAntiAliasing` (898 painted pixels against 515 before). The
  reference's 3 px line stays a reference defect.
- `RenderSpeedRegressionTests` needed no re-recording.

## Transparency (task transparency-fix)

Every transparency file that fails at whole-corpus level was inspected against the reference PNG, the diff and a spec calculation.
No engine change was needed: the failures are defects of the native reference (listed under "Reference defects" above). Before and
after are identical (72-aa / 150-noaa: SSIM, % over tolerance, pages passing):

| File | Before = after (72-aa) | Before = after (150-noaa) | Cause |
|---|---|---|---|
| perf_transparency_soft_masks | 0.4525, 94.15 %, 0/1 | 0.6190, 92.59 %, 0/1 | reference ignores the ExtGState `/SMask` |
| knockout_smask | 0.8086, 25.72 %, 0/1 | 0.8240, 25.44 %, 0/1 | reference ignores soft mask and knockout |
| perf_transparency_blend_modes | 0.8417, 19.75 %, 0/1 | 0.7315, 26.92 %, 0/1 | reference: non-separable blend modes are garbage |
| blendmode | 0.9568, 9.56 %, 0/1 | 0.9494, 7.46 %, 0/1 | same, plus image resampling differences in every tile |
| alphatrans | 0.9352, 11.35 %, 0/1 | 0.9077, 5.95 %, 0/1 | reference ignores the fill alpha of `sh` |
| perf_transparency_groups | 0.9776, 7.28 %, 0/1 | 0.9757, 7.67 %, 0/1 | reference ignores knockout groups |
| issue8565 | 0.9765, 68.69 %, 0/1 | 0.9857, 68.68 %, 0/1 | reference ignores the luminosity soft mask |
| issue17679, issue17679_2 | 0.9972, 1.00 %, 0/1 | 0.9733, 0.74 %, 0/1 | one-column rasteriser edge difference |
| transparent, smaskdim | pass | pass | no change |

Corpus totals are unchanged (150-noaa pages passing 68/123). The earlier claims were checked: these files are rendered through
`PageRenderer` (the runner path) and the groups, soft masks and blend modes there are the ones the unit tests cover. The gates
that were missing are `TransparencyCorpusTests` (spec-derived pixels of the soft-mask, blend-mode, alpha-shading, luminosity-mask and
knockout files through `PageRenderer`). Not verified: the knockout result itself (ported from pdf.js; non-isolated knockout groups
are drawn as isolated, see `CanvasGraphics.Groups.cs`).
## Images and codecs pass (task images-fix), 2026-12-18

### What was wrong

- **Image scaling.** The recorded renders show the replaced engine's own image mapping, found by recording synthetic pages with it
  (an N x 1 gray image whose value encodes the source index, every combination of fractional and integer edges, up and downscale,
  `/Interpolate`; 72 dpi). For an upright image (no rotation or skew, flips allowed):
  - the destination rectangle is [ceil(left) - 1, floor(right) + 1) by [ceil(top) - 1, floor(bottom) + 1) in device pixels, so an edge
    that lies on an integer coordinate (a full-page image at the page origin, an image of whole points at 72 dpi) is extended by one
    pixel; edges next to an integer within float32 noise count as on it (`CfxFloatRect.GetReferenceRect`);
  - destination pixel d of W takes the unweighted average of the source pixels [floor(d * s), floor((d + 1) * s)), s = source / W, at
    least one pixel. Upscaling is therefore "floor, no half pixel offset" (nearest), downscaling a box filter with integer windows;
  - `/Interpolate true` and the pdf.js "smooth up to 4/3" rule have no effect (an upscale is always blocky).
  PDFium's stretch engine (centre sampled, area weighted) differs in the half pixel phase and by one pixel at the edges: that was
  the 6 to 18 % of `perf_codecs_*` (a 2550 x 3300 page image at 150 dpi: 1277 destination pixels over 2550 source pixels, so every
  second window is shifted by one source pixel), `ccitt_EndOfBlock_false` and `images_1bit_grayscale` (an integer scale of 4 with the
  half pixel phase). Implemented as `FxDibResampleOptions.ReferenceMapping`: `WeightTable.CalculateWeights` (equal weights per window)
  and `AggImageRenderer` (the rectangle), set by `CanvasGraphics.DrawDib`. Rotated and skewed images keep the PDFium path
  (bilinear transform). Synthetic 2-D check (images of 40 x 30 to 300 x 300 at fractional offsets and sizes, 72 and 150 dpi, AA and
  no AA): maximum channel difference 2 of 255 against the recorded native render, 0 pixels over tolerance.
- **JBIG2.** pdf.js 3.11 throws for the composition operators AND, XNOR and REPLACE, the halftone combination operator and the halftone
  skip bitmap (HSKIP); the reference decodes them, so the two `bitmap-composite-*` pages were blank. Added from PDFium
  (`jbig2_image.cpp ComposeTo`, `jbig2_htrd_proc.cpp`): all five operators for page composition, text regions and halftone
  patterns, HSKIP (6.6.5.1), and the page composition clips to the page width. 13 more files of the pdf.js corpus now decode to the
  reference picture (`Jbig2CorpusData.PdfiumExtensions`). Still rejected like pdf.js (and not needed by the corpus): generic
  refinement and intermediate regions, Huffman refinement, TPGRON prediction in refinement.
- **`recursiveCompositGlyf`.** Not a rendering bug: the reference is wrong (see the defect table); the glyph path was already checked
  (the hinted loader fails with error 21 like FreeType, the outline fallback draws the box). A pixel test now pins the 11 boxes.

### Results, page 1 (SSIM / % of pixels over tolerance), before (hinting/final.txt) -> after; "pass" = within the tolerance

| File | 72 dpi AA | 150 dpi AA | 150 dpi no AA |
|---|---|---|---|
| `bitmap-composite-and-xnor-halftone.pdf` | 0.859 / 8.89% -> 0.962 / 1.98% | 0.886 / 8.92% -> 0.971 / 2.03% | 0.886 / 8.92% -> 0.971 / 2.03% |
| `bitmap-composite-or-xor-replace-text.pdf` | 0.895 / 6.91% -> 1.000 / 0.00% pass | 0.915 / 6.90% -> 1.000 / 0.00% pass | 0.915 / 6.90% -> 1.000 / 0.00% pass |
| `perf_codecs_jbig2.pdf` | 0.896 / 18.08% -> 1.000 / 0.00% pass | 0.898 / 6.40% -> 1.000 / 0.00% pass | 0.898 / 6.40% -> 1.000 / 0.00% pass |
| `perf_codecs_ccitt.pdf` | 0.895 / 18.55% -> 1.000 / 0.00% pass | 0.897 / 6.56% -> 1.000 / 0.00% pass | 0.897 / 6.56% -> 1.000 / 0.00% pass |
| `ccitt_EndOfBlock_false.pdf` | 0.952 / 1.41% -> 0.999 / 0.16% pass | 0.977 / 0.61% -> 0.999 / 0.08% pass | 0.971 / 0.72% -> 0.993 / 0.19% pass |
| `images_1bit_grayscale.pdf` | 0.922 / 2.41% -> 1.000 / 0.00% pass | 0.972 / 0.88% -> 1.000 / 0.00% pass | 0.972 / 0.88% -> 1.000 / 0.00% pass |
| `recursiveCompositGlyf.pdf` | 0.543 / 99.16% -> 0.543 / 99.16% | 0.548 / 99.11% -> 0.548 / 99.11% | 0.548 / 99.07% -> 0.548 / 99.07% |
| `bug900822.pdf` | 0.985 / 1.96% -> 0.998 / 0.31% pass | 0.986 / 0.90% -> 0.998 / 0.19% pass | 0.988 / 0.71% -> 1.000 / 0.00% pass |
| `blendmode.pdf` | 0.956 / 9.53% -> 0.981 / 3.96% | 0.951 / 7.65% -> 0.986 / 3.68% | 0.950 / 7.44% -> 0.986 / 3.46% |
| `issue4379.pdf` | 0.964 / 1.73% -> 0.989 / 0.90% | 0.979 / 0.86% -> 0.984 / 0.38% pass | 0.979 / 0.86% -> 0.984 / 0.38% pass |
| `radial_gradients.pdf` | 0.888 / 9.93% -> 0.941 / 3.90% | 0.949 / 5.85% -> 0.985 / 1.48% | 0.956 / 4.50% -> 0.990 / 0.46% pass |
| `alphatrans.pdf` | 0.939 / 11.24% -> 0.943 / 11.01% | 0.907 / 6.28% -> 0.913 / 6.02% | 0.908 / 5.95% -> 0.914 / 5.69% |
| `function_based_shading_cmyk.pdf` | 0.871 / 67.50% -> 0.848 / 44.24% | 0.913 / 67.74% -> 0.911 / 44.57% | 0.914 / 67.52% -> 0.913 / 44.25% |

Whole corpus (`ReferenceCompare run`, all pages, image checks; before = `compare/hinting/final.txt`): files passing at 72 dpi AA 57/123 -> 62/125,
150 dpi AA 63/123 -> 69/125, 150 dpi no AA 68/123 -> 74/125 (125 = 2 more image checks than the earlier table). Mean SSIM 0.9143 / 0.9318 / 0.9287,
mean % over tolerance 9.42 / 8.39 / 7.83 (before 0.9234 / 0.9426 / 0.9397 and 10.03 / 8.77 / 8.22 on the 123). Also better as a side
effect: `bug900822`, `blendmode`, `issue4379`, `radial_gradients`, `function_based_shading_cmyk`. No file got worse by more than 0.3 % over
tolerance or 0.01 SSIM except `jpx_subsampling` (59 -> 61 % over tolerance at 150 dpi, SSIM 0.59 -> 0.58: a JPX component subsampling case that fails by 60 % either way, not
investigated here). `recursiveCompositGlyf` and the XNOR halftone page are known native defects (table above). Remaining on this list:
`alphatrans` (the reference draws the semi transparent gradient as stripes), `blendmode`, `perf_transparency_*` (blend and soft mask details),
`jpx_*`, `issue19326` (JPX), none of them an image scaling issue (checked: the image edges match).

Tests: `ImageScalingTests` (exact rows and columns recorded from the reference for upscale, downscale, integer and fractional edges, both axes;
`GetReferenceRect`; weight windows and mirroring; corpus gates at 0.5 % over tolerance for 13 page and dpi combinations; the XNOR page outside
its bar), `Jbig2Tests` (operator truth table through hand built segments, default operator, clipping, 13 corpus files pixel equal to the
reference picture), `GraphicsFidelityCorpusTests.RecursiveCompositeGlyf_...`. `CanvasImageTests` expectations moved to the new geometry (42 x 42
pixels for a 40 point image on integer edges; `/Interpolate` and 1.2x magnification are blocky). `RenderSpeedRegressionTests` re-recorded for the 8
files with images: S2, TAMReview, alphatrans, blendmode, cmykjpeg, colorspace_cos, pdfjs_wikipedia, smaskdim.
## Font substitution and Type 3 glyphs (task fonts-fix), 2026-12-18

### What the reference does (black-box findings)

- **Fonts that are not embedded are drawn with the installed Windows fonts, not with the Foxit fonts.** Helvetica/Arial -> Arial,
  Times -> Times New Roman, Courier -> Courier New (regular, bold, italic, bold italic). Candidate fonts were rendered through the
  FreeType port and compared with the reference on `perf_text_standard14` (page 1, 3 variants): Foxit + auto-hinter (the previous
  default) 0.63 / 0.86 / 0.63 SSIM; Arial / Times New Roman / Courier New unhinted 0.66 - 0.86; with the TrueType **bytecode**
  hinting (`FtHintMode.Native`, normal target) **0.989 - 0.998 SSIM, 0.25 - 0.58 % of pixels over tolerance**. Auto-hinting the
  system fonts is no better than unhinted. The light target equals the normal one for the bytecode interpreter.
- The pen is positioned at quarter pixels for these fonts at every size (the whole-pixel rule at >= 30 ppem that fits the embedded
  fonts is not applied: `GlyphHintingOptions.SystemWholePixelPpem = 0`).
- **Type 3 glyphs are drawn from a bitmap cache at a whole pixel origin.** Flooring the device origin of each glyph (floor of x and
  of y; offsets of +-0.25 / +0.5 all measured worse) took `perf_text_type3_vector` 72-aa from 0.76 to 0.95 and
  `perf_text_type3_bitmap` from 0.58 to 0.95 SSIM. The glyph image mask is scaled onto a whole pixel rectangle (rounded edges), which
  pdf.js defeats by compiling the mask into a path, so `EvaluatorOptions.CompileType3Masks` (default false here, pdf.js: true) keeps
  it an image mask; 72-aa then reaches 0.99 SSIM on `perf_text_type3_bitmap` (outer rectangle rounding measured worse: 0.81).
- An uncoloured (d1) Type 3 glyph is painted, strokes included, with the current **fill** colour (PDF 32000-1 9.6.5): the reference does
  this, pdf.js does not (`Type3WordSpacing`: the squares are stroked blue, not red).

### Implementation

`Fonts/SubstituteFont.ForSystem(font)` picks the installed TrueType file by family/weight/slant (the Foxit family choice of
`ResourceNameOf` is the mapping), reads its Unicode cmap through `EngineAfFace`, and `CanvasGraphics.PaintSubstitute` draws it
through the FreeType port (`TryPaintHinted`). Nothing is bundled; a missing file, Symbol and ZapfDingbats keep the Foxit path
(`GlyphHintingOptions.SystemFonts = false` forces it everywhere; measurement option `sys=0`). Code points the system font lacks fall back
to the Foxit outline, and CJK code points to an installed CJK font (`SubstituteFont.ForCjk`: SimSun, MS Gothic, Microsoft YaHei,
MingLiU, Malgun Gothic for Hangul; collections are read through `FirstFace`). The reference mapper of PDFium (CFX_FontMapper) was not
needed to find this: the reference (xpdf based) maps by name to the Windows font; the Foxit fonts remain the fallback as PDFium does.

### Results (SSIM; % of pixels over tolerance), before (this branch before the task) -> after

| File | 72-aa | 150-aa | 150-noaa |
|---|---|---|---|
| `perf_text_standard14` | 0.63; 28.9 -> **0.995; 0.45 pass** | 0.87; 15.2 -> 0.998; 0.58 | 0.86; 3.9 -> **0.989; 0.25 pass** |
| `standard_fonts` (10 pages) | 0/10 -> 0/10 (0.927; 4.3) | 0/10 -> 0/10 (0.947; 2.8) | 0/10 -> **10/10** (0.989; 0.33) |
| `bad-PageLabels` | 0.89; 7.9 -> **1.000 pass** | 0.93 -> **1.000 pass** | 0.96 -> **1.000 pass** |
| `xref_command_missing` | 0.91; 7.8 -> **1.000 pass** | 0.95 -> 0.977; 2.8 | 0.95 -> **1.000 pass** |
| `many_inferred_links` | 0.92; 8.5 -> **1.000 pass** | 0.95 -> **1.000 pass** | 0.94 -> **1.000 pass** |
| `helloworld-bad` | 0.99; 0.67 -> **1.000 pass** | pass | pass |
| `issue15893_reduced` | 0.94; 8.3 -> **1.000 pass** | - | 0.94 -> **1.000 pass** |
| `perf_text_type3_vector` | 0.76; 16.1 -> 0.944; 8.9 | 0.86; 10.2 -> 0.979; 5.9 | 0.76 -> 0.76 (see below) |
| `perf_text_type3_bitmap` | 0.58; 35.5 -> 0.964; 12.6 | 0.77; 21.5 -> 0.973; 11.7 | 0.71 -> 0.973; 11.7 |
| `Type3WordSpacing` | 0.995; 5.1 -> 0.992; 3.3 | 0.93; 3.7 -> 0.996; 1.6 | 0.90 -> 0.93; 1.4 |
| `shading_extend` | 0.987; 1.27 -> **0.995 pass** | 0.995 -> **0.997 pass** | pass |

Whole corpus (page 1 of 125 documents x variants, `ReferenceCompare run`, SubstituteFont off -> on, same build): pages passing
72-aa 56 -> **63**, 150-aa 62 -> **65**, 150-noaa 67 -> **82** (of 125). No page got worse by more than 0.1 % of pixels except the two CJK
files listed below.

### Residual (not solved)

- `standard_fonts` aa: the glyphs match; the 150-aa/72-aa failure is the page's table rules (hairline strokes are one crisp pixel in the
  reference, blurred over two pixels here), a graphics fidelity item, not a font one. `xref_command_missing` 150-aa (2.8 %) and
  `perf_text_standard14` 150-aa (0.58 %) are anti-aliasing positioning residuals of the quarter pixel rule (the xm/ox/oy/size sweeps
  were all worse).
- `perf_text_type3_*`: the remaining 6 - 12 % is the reference's anti-aliasing of the scaled mask and small vector blobs (4 px
  glyphs); noaa Type 3 vector glyphs in the reference are fatter (any covered pixel is set), ours are not.
- `complex_ttf_font` (1.0 / 1.6 / 2.1 %, SSIM 0.9997) and `TrueType_without_cmap` (1.25 %, 0.982): embedded font, sub-tolerance coverage
  differences on thin strokes at 20 px; none of the hinting/offset/step options changes them.

### Known native defects found (the reference is wrong; our output is kept)

| File | Reference behaviour | Why ours is right |
|---|---|---|
| `XiaoBiaoSong/1` (and the Chinese glyphs of `SimFang-variant`) | A non-embedded TrueType font named in GBK (`宋体`, `仿宋_GB2312`) is read as WinAnsi: the GBK bytes are drawn as Latin-1 characters ("¹ØÓÚº ...") in SimSun. | pdf.js builds a GBK composite font and the text is Chinese ("目 录", "关于红军作战的原则"); we draw it with the installed SimSun (test `NonEmbeddedGbkNamedFontDrawsTheChineseTextWithAnInstalledCjkFont`). SSIM stays 0.78 - 0.86 on purpose. |
| `perf_text_cjk_nonembedded/1` | Draws no glyph at all for non-embedded CID fonts with a Japanese or Chinese CMap (not even the Latin letters). | The page text is CJK; pdf.js and PDFium draw it with a system font; we draw it with SimSun (test `NonEmbeddedCjkCidFontsAreDrawnEvenThoughTheReferenceDrawsNothing`). SSIM 0.96 -> 0.22 against the reference on purpose. |
| `ContentStreamNoCycleType3insideType3/1` | The text inside the nested Type 3 glyph is drawn solid black: the colour glyph's pattern fill, blue stroke and 10 unit stroke are ignored (SSIM 0.99, the page is mostly white). | A d0 glyph keeps its own colours; pdf.js does the same as ours. |

### Tests

`Rendering/SubstituteFontTests.cs` (20 tests): option defaults, family mapping of the standard 14 fonts, Symbol/Dingbats keep Foxit,
TrueType collection reading, CJK ranges, exact-pixel Type 3 tests (origin floor of vector and mask glyphs, mask rounding, d1 stroke
colour, `CompileType3Masks` default), and corpus gates (`perf_text_standard14`, `helloworld-bad`, `bad-PageLabels`,
`xref_command_missing`, `many_inferred_links`, `perf_text_type3_*`, the two CJK pages). The gates return early when the Windows fonts
are not installed. `RenderSpeedRegressionTests` renders with `SystemFonts = false` so its pixel hashes do not depend on the machine's
fonts; only `simpletype3font.pdf` was re-recorded (Type 3 origin floor).

### Type 3 glyph masks and the image reference mapping (merge of images-fix and fonts-fix)

images-fix draws upright images onto an outer rectangle (`GetReferenceRect`, one extra pixel on integer edges). fonts-fix already
snaps Type 3 image-mask glyphs to whole pixels (`SnapMaskToPixels`), so after the merge the snapped integer edges grew by a pixel
(red box one pixel too large; corpus Type 3 page mean difference 36). `DrawDib` now leaves `ReferenceMapping` off for masks drawn
inside a Type 3 glyph (`_type3Depth > 0`); ordinary images and ordinary masks keep the reference mapping. No hash was re-recorded.
