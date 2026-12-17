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

A new engine is compared at the same pixel size: round(page points x dpi / 72), swapped for rotation 90/270.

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
| `IPdfWrapper.GetLinks` | No URI link is returned for `alphatrans`, `blendmode`, `shading_extend` and `standard_fonts` (the links are tcpdf links with a rect of about 16x1 pt; the cause was not investigated). The functional-test PDF is the only document where native returns URI links; its URI links are compared by the functional tests. Pending approval by the orchestrator. | Compare the non-URI links only for these files; the new engine lists the URI links too. |
| `IPdfWrapper.GetLinks` (single page) | Observed: a one-page document built by `TestPdfBuilder.BuildActions` returned no links at all; the same document with a second page returned them. Cause not investigated. | The functional action tests use a two-page document. |
| `IOutlineItem` without an action | Kind -1 (not a `LinkActionKind`) and destination page 1. | The managed adapter returns `ActionUnknown` and page 0. |

Anything else that differs is a candidate regression. Record each accepted difference here with the file, the
cause and who approved it.

## Reference run of 2026-12-17

93 documents (92 corpus PDFs and `_testpdfbuilder.pdf`): ok 75, failed 7 (all AES documents that the engine cannot open),
crashed 7 (native heap corruption in the metadata getters, outputs recovered with `metadata.*` skipped),
partial 3 (`WordList` access violation on Type 3 and CJK pages), timeout 1 (`perf_shadings_mesh_triangles.pdf`, 60 s).
`reference\summary.json` has the per-file detail.
