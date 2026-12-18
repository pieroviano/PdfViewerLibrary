# FreeType 2.4.3 port (PdfViewerLibrary.Engine.FreeType)

Sections are appended by the individual port tasks.

## Rasterizers (`FreeType/Raster`, namespace `PdfViewerLibrary.Engine.FreeType.Raster`)

Ported from FreeType 2.4.3 (commit a5a32c15): `src/smooth/ftgrays.c` + the render glue of `ftsmooth.c`,
`src/raster/ftraster.c` + the glue of `ftrend1.c`, the renderer dispatch of `FT_Render_Glyph_Internal` and
`FT_Outline_Get_Bitmap`. Output matches the C library bit for bit (see Tests).
# FreeType port

Ports of parts of FreeType 2.4.3 (commit a5a32c15, FreeType License). Each ported file carries the FreeType copyright header.

## PsHinter (`FreeType/PsHinter`, namespace `PdfViewerLibrary.Engine.FreeType.PsHinter`)

The PostScript hinter (`pshrec.c`, `pshglob.c`, `pshalgo.c`), the Type 1 and Type 2 charstring decoders
(`psaux/t1decode.c`, `cff/cffgload.c`) and the glyph-loading glue of `t1gload.c` / `cffgload.c` (scaling, hinting call,
advances, metrics), together with FreeType-faithful readers of the raw font programs (`PsType1Font`, `PsCffFont`, from
`t1parse/t1load/psobjs/psconv` and `cffparse/cffload/cffobjs`). The engine's `CFFParser` / `Type1Parser` are lossy
(doubles, converted charstrings, dropped Private values) and are not used.

Output is bit-exact with FreeType 2.4.3 using native hinting (`FT_LOAD_NO_AUTOHINT`) and with `FT_LOAD_NO_HINTING`
outlines. The page renderer does not use it yet.
# FreeType port

Ports of FreeType 2.4.3 (commit a5a32c15) used under the FreeType License (FTL). Every file names its sources in its header.
Shared base: `FtTypes`, `FtCalc`, `FtOutline`, `FtOutlineOps`, `FtSize`, `OutlineConversion`.

## Autofit (`FreeType/Autofit`, namespace `PdfViewerLibrary.Engine.FreeType.Autofit`)

The auto-hinter: afglobal, afhints, aflatin, afcjk, afindic, afdummy, afangles and afloader of FreeType 2.4.3. Hinted outlines,
advances and lsb/rsb deltas are bit-identical to FreeType's (`FT_LOAD_FORCE_AUTOHINT`) in the NORMAL, LIGHT, MONO, LCD and
LCD_V modes, Latin and CJK scripts, TrueType and CFF fonts, 8-48 ppem (see the differential tests below).

### API

```csharp
// Render an outline (26.6 pixel coordinates; hinted or not) like FT_Render_Glyph / FT_Glyph_To_Bitmap.
int FtRenderer.Render(FtOutline outline, FtRenderMode mode, out FtRenderedGlyph glyph);
int FtRenderer.Render(FtOutline outline, FtRenderMode mode, FtVector? origin, out FtRenderedGlyph glyph); // origin: 26.6 translation
int FtRenderer.FT_Outline_Get_Bitmap(FtOutline outline, FtBitmap target);          // into a caller bitmap (Gray or Mono)

enum FtRenderMode { Normal, Light, Mono, Lcd, LcdV }
class FtRenderedGlyph { FtBitmap Bitmap; int Left; int Top; }   // slot->bitmap, bitmap_left, bitmap_top

// the raw scan converters (FT_Raster_Funcs)
int FtGraysRaster.Render(FtOutline outline, FtBitmap target, int flags, FtSpanFunc spans, FtBBox clip); // FtRasterFlag.Aa [| Direct | Clip]
int FtBlackRaster.Render(FtOutline outline, FtBitmap target, int flags);
```

* Returns `FtErr.Ok` or the FreeType error code (`1` is the generic FAILURE of both raster loops when decomposition fails,
  `Invalid_Outline` for an inconsistent contour table, `Raster_Overflow` for glyphs wider/higher than 0x7FFF px).
* The input outline is never modified. Its `Flags` are honoured as in C: `EvenOddFill` (smooth), `HighPrecision`,
  `IgnoreDropouts`, `SmartDropouts`, `IncludeStubs`, `SinglePass` (mono drop-out control). A later integration step must set
  these exactly as the FreeType driver for the font format would (e.g. TrueType: none by default; the bytecode interpreter sets
  scan-mode bits in the tags).
* `Normal`/`Light` -> 8-bit coverage bitmap (`FtPixelMode.Gray`, 256 grays, `Pitch == Width`); `Mono` -> 1 bit per pixel,
  MSB first, `Pitch = ((Width + 15) >> 4) << 1`; `Lcd`/`LcdV` -> the unfiltered 3x replicated coverage (pitch of `Lcd`: width
  padded to 4). Row 0 of `Buffer` is the TOP row; `Left`/`Top` are the pixel position of the bitmap's left edge and top edge
  relative to the origin (y up), `Top - Rows` is the bottom.
* A glyph's pen position inside the pixel (subpixel positioning) is passed as `origin` (26.6) or by translating the outline.

### Configuration choices (FreeType 2.4.3 default `ftoption.h`)

* `FT_CONFIG_OPTION_SUBPIXEL_RENDERING` is NOT defined: the LCD renderers replicate the gray value three times (no filter, no
  `lcd_extra` padding); both LCD modes are ported.
* `FT_CONFIG_OPTION_PIC` off; `FT_RENDER_POOL_SIZE` 16384 (it fixes the cell pool, hence band splitting, which is reproduced
  with the Win64 structure sizes: `sizeof(TWorker)` 1616 / 1136, `sizeof(TCell)` 24, profile record 13 longs).
* `FT_RASTER_OPTION_ANTI_ALIASING` of `ftraster.c` is off in 2.4.3: the monochrome rasterizer has no gray mode.
* For the later hinting tasks (checked in `ftoption.h` / sources, not used here): `TT_CONFIG_OPTION_BYTECODE_INTERPRETER` is
  defined; `TT_CONFIG_OPTION_UNPATENTED_HINTING` is commented out; there is no `TT_CONFIG_OPTION_SUBPIXEL_HINTING` in 2.4.3;
  the auto-fitter's warper is controlled by `AF_USE_WARPER` in `src/autofit` (not an ftoption.h option).

### Left out

Glyph slot / face bookkeeping, the renderer registry and module classes (FT_Add_Module/FT_Renderer_Class), `FT_Glyph_*` wrapper
types, the `_STANDALONE_` branches, trace macros, `FT_Outline_Render` list handling (the mode picks the renderer directly, like
the fallback loop would), `ft_raster5` (the mono-renderer with `FT_RASTER_OPTION_ANTI_ALIASING`), LCD filtering.
Memory exhaustion is answered with `Out_Of_Memory` above 256 MiB per bitmap.

### Tests

`PdfEngine/tests/PdfViewerLibrary.Engine.Tests/FreeType/Raster`: `FtRasterTests` compares 6425 renders with hashes recorded from the
real C renderers (`FtRasterReference.Generated.cs`) plus full bitmaps of 27 named shapes and hand-computed coverage/bearings;
`FtRasterReferenceTests` (set `FT_RASTER_REF_DIR`) writes the case file for `Reference/Raster/ref.c` and compares every full
bitmap against `ref.exe`'s output. Regeneration: `Reference/Raster/README.txt`.
# FreeType port

C# port of parts of FreeType 2.4.3 (commit a5a32c15), used under the FreeType License (FTL). The output is meant to be bit-exact with
FreeType (32-bit `FT_Long`, Windows x64). The shared base (`FtTypes`, `FtCalc`, `FtTrigon`, `FtOutline`, `FtOutlineOps`, `FtSize`,
`OutlineConversion`) lives in this folder.

## TrueType (`TrueType/`)

Port of the sfnt table readers, `ttobjs.c`, `ttinterp.c` (the complete bytecode interpreter) and `ttgload.c` (simple and composite
glyphs, phantom points, `USE_MY_METRICS`, `ROUND_XY_TO_GRID`, advances, the `NO_HINTING` path).

```csharp
TtFace face;
int err = TtFace.Open(bytes, out face);      // FT_New_Memory_Face, face 0
err = face.SetPixelSizes(16, 16);            // or SetCharSize / RequestSize
TtGlyph glyph;
err = face.LoadGlyph(index, FtLoad.Default | FtLoad.NoBitmap, out glyph);
```

All errors are FreeType error codes (`FtErr`, `TtErr`); nothing throws for bad font data. A `TtFace` and its size are not thread safe.

### ftoption.h choices

* `TT_CONFIG_OPTION_BYTECODE_INTERPRETER` on, `TT_CONFIG_OPTION_UNPATENTED_HINTING` off: the full interpreter, with `INTERPRETER_SWITCH`.
* `TT_CONFIG_OPTION_COMPONENT_OFFSET_SCALED` off: the `SCALED_COMPONENT_OFFSET` flag of a glyph is honoured.
* `TT_CONFIG_OPTION_GX_VAR_SUPPORT` off; debugger support (`TT_CONFIG_OPTION_BYTECODE_DEBUG`) not ported.
* `FT_CONFIG_OPTION_OLD_INTERNALS`, `GRID_FIT_METRICS` on; `FT_CONFIG_OPTION_USE_MODULE_ERRORS` off.
* No autohinter: `FT_LOAD_DEFAULT` hints through the bytecode only. The reference build contains only the truetype and sfnt modules.

### Differences from the C code

* The execution context is per face (`TtFace.Exec`), where C shares one per library.
* Embedded bitmaps are not loaded (`LoadGlyph` behaves as `FT_LOAD_NO_BITMAP`). The `EBLC`/`bloc` table is still validated, because
  FreeType fails to open a face with a malformed one, and its strikes still matter: a nominal size request that matches a strike
  selects the strike's integer ppem and scale (`FT_Match_Size`/`FT_Select_Metrics`), which differs from the scalable path for
  fractional `FT_Set_Char_Size` requests.
* The errors FreeType returns from `FT_Open_Face` after its Mac-font fallbacks (invalid stream operation, unknown format and a missing
  table) are all reported as `Unknown_File_Format`. The fallback loaders themselves are not ported.
* Tricky fonts (`tt_check_trickyness`, including fonts without a family name) are hinted even when `NO_HINTING` is requested unless `NO_AUTOHINT` is also given, as in the C driver.
* Not ported: cmap, kern, gasp, PCLT contents, `bhed`, bitmap glyph data (EBDT), GX variations, the bytecode debugger.
* Hinted glyphs are not used by the page renderer.

### Tests

`PdfEngine/tests/PdfViewerLibrary.Engine.Tests/FreeType/` compares against a reference build of the real FreeType; see
`Reference/truetype/README.txt` for how it is built and regenerated, and for the full-corpus comparison result.
var module = new PsHinterModule();                       // one shared hinter state, as in pshmod.c
int error;
PsFace face = PsFace.OpenType1(fontFileBytes, module, out error);   // PFA / PFB (FontFile)
PsFace face = PsFace.OpenCff(fontFile3Bytes, module, out error);    // bare CFF (Type1C, CIDFontType0C)
face.SetPixelSizes(16, 16);                              // also SetCharSize(...), RequestSize(FtSizeRequest)
PsGlyph glyph;
error = face.LoadGlyph(glyphIndex, PsLoadFlags.NoAutohint | PsLoadFlags.TargetLight, out glyph);
// glyph.Outline (26.6 FtOutline), glyph.Metrics, glyph.Advance, glyph.LinearHoriAdvance, glyph.LinearVertAdvance
```

Other members: `IsCff`, `IsCidKeyed`, `NumGlyphs`, `Info`, `SizeMetrics`, `GetGlyphName`, `GetGlyphIndex`.
For CID-keyed CFF the glyph index is a CID. Load flags (`PsLoadFlags`): `NoScale`, `NoHinting`, `VerticalLayout`,
`LinearDesign`, `NoAutohint`, `TargetNormal/Light/Mono/Lcd/LcdV`. Errors are FreeType error codes (0 = success).

FreeType 2.4.3 `FT_Load_Glyph` uses the auto-hinter for `FT_LOAD_TARGET_LIGHT` unless `FT_LOAD_NO_AUTOHINT` is set (and always with `FT_LOAD_FORCE_AUTOHINT`). `PsFace.LoadGlyph` always uses the native PostScript hinter, so it only reproduces loads made with `FT_LOAD_NO_AUTOHINT` or in non-light modes. The glyph loader enforces the FreeType outline limit of 32767 points/contours (`FT_Err_Array_Too_Large`).
Use one `PsHinterModule` per thread; its hint recorder is reused for every glyph, as FreeType does, and its mask
buffers are deliberately not cleared (this is observable and reproduced).

### Configuration

FreeType 2.4.3 default `ftoption.h`: `T1_MAX_SUBRS_CALLS` 16, `T1_MAX_CHARSTRINGS_OPERANDS` 256, `CFF_MAX_OPERANDS` 48,
`CFF_MAX_SUBRS_CALLS` 32, no Multiple Master / blend, no incremental interface, no `DEBUG_HINTER`. Win64 (LLP64)
integer widths: `FT_Long`, `FT_Pos`, `FT_Fixed` are 32-bit with unchecked wrap, `FT_Int64` is `long`.
The Type 1 `seed` of the `random` operator is fixed at 0x7384 (the C value is address based).

Upstream quirks that are reproduced on purpose: the `goto Skip` into the second loop of `psh_glyph_compute_extrema`,
the `num_masks == 1` pass of `psh_glyph_find_strong_points` that also runs after the multi-mask loop, the scale
restore inside the dimension loop of `ps_hints_apply`, 32-bit wrap in `psh_blues_scale_zones`, the no-op
`clear_bit` of `ps_mask_table_merge`, `t2_hints_stems` not advancing its coordinate pointer after 16 stems, the CFF
`eq` operator taking one operand, `blend/store/load/not` returning `Unimplemented_Feature`, more than 32 CFF
font dicts leaving subfonts unloaded with no error, and `FT_Outline_Check` plus metrics grid-fitting only when not
`NO_HINTING`.

### Left out

`FT_LOAD_NO_RECURSE` (returns `Unimplemented_Feature`), `FT_LOAD_RENDER` and advance-only loads, Multiple Master and
blend, CFF encodings, glyph name tables of CFF and OTTO-wrapped CFF, the incremental interface, `DEBUG_HINTER`, the
face transform, TrueType and the autofitter. A read past the end of a charstring is reported as a syntax error and an
operand read below the stack bottom reads 0.

### Third-party data

`PsCffTables.cs` holds the ISOAdobe, Expert and ExpertSubset charsets and the Standard encoding generated from
`cffload.c` (FreeType License).

### Tests and regeneration

`PdfEngine/tests/PdfViewerLibrary.Engine.Tests/FreeType/PsHinterReferenceTests.cs` compares, bit for bit against
real FreeType 2.4.3 (hashes in `PsHinterReference.Generated.cs`), 390 corpus font programs (107 Type 1, 283 CFF
including CID-keyed) at 8, 11, 16, 24, 40 and 72 ppem in normal, light and mono target modes, unhinted
(`NO_HINTING`) and unscaled (`NO_SCALE`, 8 ppem) outlines, first 100 glyphs each, plus full point dumps. The C
harness and regeneration steps are in `tests/.../FreeType/Reference/pshinter/README.txt`.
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
