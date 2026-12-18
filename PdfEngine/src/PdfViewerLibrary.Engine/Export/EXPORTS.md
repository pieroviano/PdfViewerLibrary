# Exports: PostScript, HTML, images

Behaviour of the replaced engine was observed as a black box (outputs of its public API only). No third-party source was read for the HTML export, the image extraction or the document structure of the PostScript export.

## PostScript (`PsDocumentWriter`, `PsRenderer`)

`PsRenderer` is a port of PDFium `cfx_psrenderer.cpp` (BSD-3-Clause, commit f9f6f95). `PsOperatorListWalker` drives it from the evaluator's operator lists; the document structure is original.

Observed in the replaced engine's `PrintToFile(file, first, last)`: DSC 3.0 header (`%%Creator`, `%%Title`, `%%LanguageLevel`, `%%DocumentMedia`, `%%BoundingBox`, `%%Pages`, `%%EndComments`), one `showpage` per page, `%%Trailer`, `%%EOF`; the range is clamped to the document and `%%Pages` is the clamped count; the return value is 0.

Differences, on purpose:

* The paper is the page's own size (via a guarded `setpagedevice`), not always Letter. Rotation and UserUnit are applied. `%%Page:` and `%%PageBoundingBox` are written.
* Text is drawn as Type 3 glyph procedures (PDFium's `DrawTextAsType3Font` path). Type 42 generation is ported and tested but is not used for real fonts.
* A page that PostScript cannot express (transparency, blend modes, soft masks, shadings, pattern colours) is written as a 150 dpi image of the managed rendering (`PsExportResult.RasterPages`).
* 1 bit images are written uncompressed (no CCITT encoder). Colour images use ASCII85 (level 2) or Flate (level 3), with run length for masks.
* Stroked text is painted filled.

Validated by a syntax checker (`PsSyntaxChecker` in the tests); Ghostscript was not available.

## HTML (`HtmlExporter`)

`Export(file, fileName, first, last, HtmlExportOptions)` for `out.html` writes (range clamped to the document):

* Complex mode with frames (default of the replaced engine):
  * `out.html`: HTML 4.01 frameset, title = document title (the output path without extension when there is none), a charset meta, author, ISO date and subject metas when present, `<frameset cols="100,*">` with `out_ind.html` and `out-FIRST.html`.
  * `out_ind.html`: one `<a href="out-N.html" target="contents" >Page N</a><br>` per page, preceded by an `Outline` link when the document has an outline.
  * `out-N.html`: title `Page N`; a `<div style="position:relative;width:W;height:H;">` with W,H = page points x Zoom truncated; style classes `.ftK` (numbered by first use) with `vertical-align:top;font-size;font-family;color;[font-weight:bold;]letter-spacing`; the background `<img ... src="outNNN.png" alt="background image">`; then one `<div style="position:absolute;top:T;left:L"><nobr><span class="ftK">...</span></nobr></div>` per text line.
  * `outNNN.png`: the page rendered at Zoom without its text, always PNG, written also with `IgnoreImages` (then not referenced).
* `NoFrames`: only `out.html` (Transitional doctype, `<!-- Page N -->`, `<a name="N"></a>`, the page divs).
* Simple mode (`ComplexMode = false`): `out.html` (frameset on `outs.html`), `out_ind.html` (`outs.html#N`) and `outs.html` with the lines of each page in reading order, each ended by `<br>`, `<hr>` after each page. Images are extracted as `out-<page>_<n>.<ext>` at native size and referenced with `<a name=N></a><img src=...><br>`; not with `IgnoreImages`. A document outline is written as `<A name="outline">` ... `<ul><li><a>` at the end.
* Text lines are built from the managed text layout (`PageText.Words`): words on one baseline close together form a line; neighbouring words of equal style share a span. Font families are guessed from the font name (Helvetica, Times, Courier); `letter-spacing` is derived from the word width against typical advances. Text below 2 pt is hidden text, written only with `OutputHiddenText`.
* `ImageExtension` (`jpg` or `png`) and `JpegQuality` apply to extracted images. The unknown-encoding case throws `ArgumentException` (the adapter returns -1; the replaced engine wrote nothing and returned 0).

Differences from the replaced engine, on purpose:

* The title is decoded text (the replaced engine wrote the UTF-16 bytes of non-ASCII titles raw); the generator meta names this library; `vertical-align` is spelled correctly (the replaced engine wrote `virtical-align`).
* `out-outline.html` is written when the Outline link is (the replaced engine linked to a file it never wrote).
* With `HtmlLinks` the words under a URI link annotation are wrapped in an anchor (the replaced engine wrote none). Not done for rotated pages.
* Characters the output encoding cannot hold are written as numeric entities.

## Images (`PageImageList`)

`Count` and the indexes follow the replaced engine's `ImagesCount` and `GetImage`: one entry per image drawing, in drawing order, repeats and form XObject images included; an index past the end gives null. Bitmaps are native size, 24 bit RGB (alpha and soft masks not applied), or 8 bit gray for 1 bit gray images and stencil masks. The replaced engine failed on stencil masks. Images painted inside tiling patterns are not listed (the replaced engine counted them).
