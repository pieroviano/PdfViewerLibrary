# FreeType port

Ports of FreeType 2.4.3 (commit a5a32c15) used under the FreeType License (FTL). Every file names its sources in its header.
Shared base: `FtTypes`, `FtCalc`, `FtOutline`, `FtOutlineOps`, `FtSize`, `OutlineConversion`.

## Autofit (`FreeType/Autofit`, namespace `PdfViewerLibrary.Engine.FreeType.Autofit`)

The auto-hinter: afglobal, afhints, aflatin, afcjk, afindic, afdummy, afangles and afloader of FreeType 2.4.3. Hinted outlines,
advances and lsb/rsb deltas are bit-identical to FreeType's (`FT_LOAD_FORCE_AUTOHINT`) in the NORMAL, LIGHT, MONO, LCD and
LCD_V modes, Latin and CJK scripts, TrueType and CFF fonts, 8-48 ppem (see the differential tests below).

### API

```csharp
// a face: the glyph outlines (font units), metrics and charmaps the auto-fitter reads
IAfFace face = EngineAfFace.FromSfnt(sfntBytes);                           // TrueType / OpenType, raw glyf outlines
IAfFace face = EngineAfFace.FromCff(compiledFont, glyphNames, advance, fixedWidth, italic);

var hinter = new AfAutoHinter(face);
// xScale / yScale: FT size metrics (16.16), e.g. from FtSize.FT_Set_Pixel_Sizes
int error = hinter.LoadGlyph(glyphIndex, xScale, yScale,
                             AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | AfConst.LoadTargetLight,   // or Normal, Mono, Lcd
                             out AfHintedGlyph glyph);   // Outline (26.6 pixels), Metrics, Advance, LinearHoriAdvance, LsbDelta, RsbDelta
```

`LoadGlyph` is `af_autofitter_load_glyph` followed by the tail of `FT_Load_Glyph` (advance, linear advance). Whether to call
the auto-hinter instead of a native hinter is the caller's decision, as in `FT_Load_Glyph`. `IAfFace` is the only face access
the port uses; implement it to feed the auto-hinter from another font source.

### Configuration of the port (default `ftoption.h`)

* `AF_CONFIG_OPTION_CJK` and `AF_CONFIG_OPTION_INDIC` on; scripts `{dummy, latin, cjk, indic}`. As in 2.4.3 the default
  script for glyphs no script range covers is index 2, which is CJK (`AF_SCRIPT_LIST_DEFAULT`, since aflatin2 is not built).
  Indic reuses the CJK routines.
* `AF_USE_WARPER` is off in the shipped `ftoption.h` (`xxAF_USE_WARPER`): afwarp is not ported. aflatin2
  (`FT_OPTION_AUTOFIT2`) is not ported.
* The auto-fitter always sees flattened composites (`FT_LOAD_NO_RECURSE` is not set), so the composite branch of
  `af_loader_load_g` is unreachable and not ported.
* `af_cjk_hints_compute_segments` computes its loop limit before the Latin pass runs (a 2.4.3 quirk): kept, so the
  "round segment" pass of CJK is a no-op and the Latin round flag is what counts.

### Engine face (`EngineAfFace`)

* TrueType/sfnt: raw `glyf`/`loca` outlines (simple and composite glyphs as `ttgload.c` flattens them with `FT_LOAD_NO_SCALE`),
  header bounding box for the bearings, `hmtx` advances, cmap formats 0, 4, 6 and 12, FreeType's Unicode charmap choice,
  style/fixed-width flags from `OS/2`, `head` and `post`. The engine's own glyph compiler is not used for TrueType because it
  drops the implied on-curve points, so its outlines cannot match FreeType's point for point.
* CFF: the engine's `CompiledFont` outlines (`OutlineConversion`), advances supplied by the caller (the CFF compiler does
  not keep charstring widths), a Unicode charmap from the glyph names (psnames: `uniXXXX`, `uXXXX`, the glyph list, variants
  after a dot). CID-keyed fonts have no charmap, as in FreeType.
* Known limits: cmap formats 2, 8, 10, 13 and 14, `vmtx` (vertical metrics use the OS/2 or hhea fall-back and are not
  compared), seac glyphs of CFF (the engine compiler leaves them empty; FreeType composes them) and the contours of
  fewer than three points that `OutlineConversion` drops.

### Tests

`tests/PdfViewerLibrary.Engine.Tests/FreeType`: `AutofitReferenceTests` (needs the pdf.js corpus) compares the port with
`Reference/af/AfReference.bin`, written by the real FreeType 2.4.3 (`Reference/af/README.txt` explains how to
regenerate it); `AutofitUnitTests` holds hand-derived cases on a synthetic font.
