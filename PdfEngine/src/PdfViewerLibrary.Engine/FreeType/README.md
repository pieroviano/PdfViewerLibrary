# FreeType 2.4.3 port (`PdfViewerLibrary.Engine.FreeType`)

C# port of the parts of FreeType 2.4.3 (commit a5a32c15, FreeType License, FTL) that draw hinted text: the scan converters, the TrueType
bytecode interpreter, the PostScript hinter and the auto-hinter. Every file names its C sources in its header. The output is meant to be
bit-exact with FreeType built for Windows x64 (32-bit `FT_Long`); the differential tests below check that against the real library.

| Folder | Namespace suffix | Ported from |
|---|---|---|
| `.` (shared base) | `FreeType` | `ftcalc`, `fttrigon`, `ftoutln`, `ftobjs` (size requests, metrics), `ftimage.h`: `FtTypes`, `FtCalc`, `FtTrigon`, `FtOutline`, `FtOutlineOps`, `FtSize`, `OutlineConversion` |
| `Raster/` | `FreeType.Raster` | `smooth/ftgrays.c`, `smooth/ftsmooth.c`, `raster/ftraster.c`, `raster/ftrend1.c`, `FT_Render_Glyph_Internal`, `FT_Outline_Get_Bitmap` |
| `TrueType/` | `FreeType.TrueType` | sfnt table readers, `ttobjs.c`, `ttinterp.c` (the whole bytecode interpreter), `ttgload.c` |
| `PsHinter/` | `FreeType.PsHinter` | `pshrec.c`, `pshglob.c`, `pshalgo.c`, `t1decode.c`, `cffgload.c`, `t1gload.c`, the Type 1 / CFF readers |
| `Autofit/` | `FreeType.Autofit` | `afglobal`, `afhints`, `aflatin`, `afcjk`, `afindic`, `afdummy`, `afangles`, `afloader` |
| `FtFontFace.cs` | `FreeType` | Original glue (not a port): `FT_Set_Char_Size` + the driver choice of `FT_Load_Glyph`, see "Front end" |

Conventions: all errors are FreeType error codes (`FtErr`, `TtErr`; 0 is success) and nothing throws for bad font data; faces and their
sizes are not thread safe (one face, one thread at a time). Outline coordinates are 26.6 pixels, y up, unless `NO_SCALE` is requested.

## Configuration (default `ftoption.h` of 2.4.3)

* `FT_CONFIG_OPTION_SUBPIXEL_RENDERING` is NOT defined: both LCD renderers replicate the gray value three times, without filter.
  `FT_CONFIG_OPTION_PIC` off; `FT_RENDER_POOL_SIZE` 16384 (it fixes the cell pool, hence the band splitting, which is reproduced with the
  Win64 structure sizes: `sizeof(TWorker)` 1616 / 1136, `sizeof(TCell)` 24, profile record 13 longs).
* `FT_RASTER_OPTION_ANTI_ALIASING` of `ftraster.c` is off: the monochrome rasterizer has no gray mode.
* `TT_CONFIG_OPTION_BYTECODE_INTERPRETER` on, `TT_CONFIG_OPTION_UNPATENTED_HINTING` off (the full interpreter with `INTERPRETER_SWITCH`),
  `TT_CONFIG_OPTION_COMPONENT_OFFSET_SCALED` off, `TT_CONFIG_OPTION_GX_VAR_SUPPORT` off, no bytecode debugger,
  `FT_CONFIG_OPTION_OLD_INTERNALS` and `GRID_FIT_METRICS` on, `FT_CONFIG_OPTION_USE_MODULE_ERRORS` off. 2.4.3 has no
  `TT_CONFIG_OPTION_SUBPIXEL_HINTING`.
* PostScript: `T1_MAX_SUBRS_CALLS` 16, `T1_MAX_CHARSTRINGS_OPERANDS` 256, `CFF_MAX_OPERANDS` 48, `CFF_MAX_SUBRS_CALLS` 32, no Multiple
  Master / blend, no incremental interface, no `DEBUG_HINTER`.
* Auto-hinter: `AF_CONFIG_OPTION_CJK` and `AF_CONFIG_OPTION_INDIC` on; scripts `{dummy, latin, cjk, indic}`; as in 2.4.3 the default
  script of glyphs no script range covers is index 2, CJK (aflatin2 is not built); `AF_USE_WARPER` is off in the shipped
  `ftoption.h`, so afwarp is not ported.
* Integer widths: `FT_Long`, `FT_Pos`, `FT_Fixed` are 32-bit with unchecked wrap, `FT_Int64` is `long`.

## Rasterizers (`Raster/`)

```csharp
// Render an outline (26.6 pixel coordinates; hinted or not) like FT_Render_Glyph / FT_Glyph_To_Bitmap.
int FtRenderer.Render(FtOutline outline, FtRenderMode mode, out FtRenderedGlyph glyph);
int FtRenderer.Render(FtOutline outline, FtRenderMode mode, FtVector? origin, out FtRenderedGlyph glyph); // origin: 26.6 translation
int FtRenderer.FT_Outline_Get_Bitmap(FtOutline outline, FtBitmap target);          // into a caller bitmap (Gray or Mono)

enum FtRenderMode { Normal, Light, Mono, Lcd, LcdV }
class FtRenderedGlyph { FtBitmap Bitmap; int Left; int Top; }   // slot->bitmap, bitmap_left, bitmap_top

int FtGraysRaster.Render(FtOutline outline, FtBitmap target, int flags, FtSpanFunc spans, FtBBox clip); // the raw scan converters
int FtBlackRaster.Render(FtOutline outline, FtBitmap target, int flags);
```

* The input outline is never modified. Its `Flags` are honoured as in C: `EvenOddFill` (smooth), `HighPrecision`, `IgnoreDropouts`,
  `SmartDropouts`, `IncludeStubs`, `SinglePass` (drop-out control of the monochrome converter). The loaders set them exactly as the
  FreeType drivers do (TrueType: scan-mode bits from the bytecode and `HighPrecision` below 24 ppem; Type 1 / CFF: `HighPrecision` below
  24 ppem and `ReverseFill`).
* `Normal`/`Light` give an 8-bit coverage bitmap (`FtPixelMode.Gray`, `Pitch == Width`); `Mono` one bit per pixel, MSB first,
  `Pitch = ((Width + 15) >> 4) << 1`; `Lcd`/`LcdV` the unfiltered 3x replicated coverage. Row 0 of `Buffer` is the TOP row;
  `Left`/`Top` are the pixel position of the bitmap's left and top edge relative to the origin (y up); `Top - Rows` is the bottom.
* The pen position inside a pixel (subpixel positioning) is passed as `origin` (26.6).
* Errors: `1` is the generic FAILURE of both raster loops when decomposition fails, `Invalid_Outline` for an inconsistent contour
  table, `Raster_Overflow` for glyphs wider or higher than 0x7FFF px, `Out_Of_Memory` above 256 MiB per bitmap.

Left out: glyph slot / face bookkeeping, the renderer registry and module classes, `FT_Glyph_*` wrapper types, the `_STANDALONE_`
branches, trace macros, `FT_Outline_Render` list handling (the mode picks the renderer directly), `ft_raster5`, LCD filtering.

## TrueType (`TrueType/`)

Port of the sfnt table readers, `ttobjs.c`, `ttinterp.c` and `ttgload.c` (simple and composite glyphs, phantom points,
`USE_MY_METRICS`, `ROUND_XY_TO_GRID`, advances, the `NO_HINTING` path).

```csharp
TtFace face;
int err = TtFace.Open(bytes, out face);      // FT_New_Memory_Face, face 0
err = face.SetPixelSizes(16, 16);            // or SetCharSize / RequestSize
TtGlyph glyph;
err = face.LoadGlyph(index, FtLoad.Default | FtLoad.NoBitmap, out glyph);   // glyph.Outline, Metrics, Advance...
```

* The execution context is per face (`TtFace.Exec`), where C shares one per library.
* Embedded bitmaps are not loaded (`LoadGlyph` behaves as `FT_LOAD_NO_BITMAP`). The `EBLC`/`bloc` table is still validated, because
  FreeType fails to open a face with a malformed one, and its strikes still matter: a nominal size request that matches a strike selects
  the strike's integer ppem and scale (`FT_Match_Size`/`FT_Select_Metrics`).
* The errors FreeType returns from `FT_Open_Face` after its Mac-font fallbacks are all reported as `Unknown_File_Format` (the fallback
  loaders are not ported). Tricky fonts (`tt_check_trickyness`) are hinted even when `NO_HINTING` is requested unless `NO_AUTOHINT` is also
  given, as in the C driver.
* Not ported: cmap, kern, gasp, PCLT contents, `bhed`, bitmap glyph data (EBDT), GX variations, the bytecode debugger.

## PostScript hinter (`PsHinter/`)

The PostScript hinter, the Type 1 and Type 2 charstring decoders, the glyph loading glue of `t1gload.c` / `cffgload.c` (scaling, hinting,
advances, metrics) and FreeType-faithful readers of the raw font programs (`PsType1Font`, `PsCffFont`, from `t1parse/t1load/psobjs/psconv`
and `cffparse/cffload/cffobjs`). The engine's `CFFParser` / `Type1Parser` are lossy (doubles, converted charstrings, dropped Private
values and hints) and are not used.

```csharp
var module = new PsHinterModule();                       // one shared hinter state, as in pshmod.c
int error;
PsFace face = PsFace.OpenType1(fontFileBytes, module, out error);   // PFA / PFB (FontFile)
PsFace face = PsFace.OpenCff(fontFile3Bytes, module, out error);    // bare CFF (Type1C, CIDFontType0C)
face.SetPixelSizes(16, 16);                              // also SetCharSize(...), RequestSize(FtSizeRequest)
PsGlyph glyph;
error = face.LoadGlyph(glyphIndex, PsLoadFlags.NoAutohint | PsLoadFlags.TargetLight, out glyph);
// glyph.Outline (26.6 FtOutline), glyph.Metrics, glyph.Advance, glyph.LinearHoriAdvance, glyph.LinearVertAdvance
```

Other members: `IsCff`, `IsCidKeyed`, `NumGlyphs`, `Info`, `SizeMetrics`, `GetGlyphName`, `GetGlyphIndex` (Type 1 only). For CID-keyed CFF the
glyph index is a CID. Load flags (`PsLoadFlags`): `NoScale`, `NoHinting`, `VerticalLayout`, `LinearDesign`, `NoAutohint`,
`TargetNormal/Light/Mono/Lcd/LcdV`. `PsFace.LoadGlyph` always uses the native PostScript hinter, so it reproduces FreeType loads made with
`FT_LOAD_NO_AUTOHINT` or in non-light modes (FreeType 2.4.3 uses the auto-hinter for `FT_LOAD_TARGET_LIGHT` otherwise). The loader enforces
the outline limit of 32767 points/contours. Use one `PsHinterModule` per thread; its hint recorder is reused for every glyph, as FreeType
does, and its mask buffers are deliberately not cleared (this is observable and reproduced).

Upstream quirks reproduced on purpose: the `goto Skip` into the second loop of `psh_glyph_compute_extrema`, the `num_masks == 1` pass of
`psh_glyph_find_strong_points` that also runs after the multi-mask loop, the scale restore inside the dimension loop of `ps_hints_apply`,
32-bit wrap in `psh_blues_scale_zones`, the no-op `clear_bit` of `ps_mask_table_merge`, `t2_hints_stems` not advancing its coordinate pointer
after 16 stems, the CFF `eq` operator taking one operand, `blend/store/load/not` returning `Unimplemented_Feature`, more than 32 CFF font
dicts leaving subfonts unloaded with no error, `FT_Outline_Check` plus metrics grid-fitting only when not `NO_HINTING`, and the Type 1
`random` seed fixed at 0x7384.

Left out: `FT_LOAD_NO_RECURSE`, `FT_LOAD_RENDER`, advance-only loads, Multiple Master and blend, CFF encodings, glyph names of CFF and
OTTO-wrapped CFF (a bare CFF is needed; `FtFontFace` extracts the `CFF ` table of an OpenType font), the incremental interface, the face
transform. A read past the end of a charstring is a syntax error; an operand read below the stack bottom reads 0.

`PsCffTables.cs` holds the ISOAdobe, Expert and ExpertSubset charsets and the Standard encoding generated from `cffload.c` (FTL).

## Auto-hinter (`Autofit/`)

```csharp
IAfFace face = EngineAfFace.FromSfnt(sfntBytes);                           // TrueType / OpenType, raw glyf outlines
IAfFace face = EngineAfFace.FromCff(compiledFont, cff);                    // or (compiledFont, glyphNames, advance, fixedWidth, italic)

var hinter = new AfAutoHinter(face);
// xScale / yScale: FT size metrics (16.16), from the driver's size (TtFace.SizeMetrics / PsFace.SizeMetrics)
int error = hinter.LoadGlyph(glyphIndex, xScale, yScale,
                             AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | AfConst.LoadTargetLight,   // or Normal, Mono, Lcd
                             out AfHintedGlyph glyph);   // Outline (26.6 pixels), Metrics, Advance, LinearHoriAdvance, LsbDelta, RsbDelta
```

Hinted outlines, advances and lsb/rsb deltas are bit-identical to FreeType's (`FT_LOAD_FORCE_AUTOHINT`) in the NORMAL, LIGHT, MONO, LCD
and LCD_V modes, Latin and CJK scripts, TrueType and CFF fonts, 8-48 ppem. `LoadGlyph` is `af_autofitter_load_glyph` plus the tail of
`FT_Load_Glyph` (advance, linear advance); whether to call the auto-hinter instead of a native hinter is the caller's decision
(`FtFontFace` does it like `FT_Load_Glyph`). `IAfFace` is the only face access the port uses.

* The auto-fitter always sees flattened composites (`FT_LOAD_NO_RECURSE` is not set), so the composite branch of `af_loader_load_g` is not
  ported. `af_cjk_hints_compute_segments` computes its loop limit before the Latin pass runs (a 2.4.3 quirk): kept.
* `EngineAfFace` for sfnt reads the raw `glyf`/`loca` outlines (simple and composite glyphs as `ttgload.c` flattens them with
  `FT_LOAD_NO_SCALE`), the header bounding box, `hmtx`, cmap formats 0, 4, 6 and 12, FreeType's Unicode charmap choice and the style flags of
  `OS/2`, `head`, `post`. The engine's own glyph compiler is not used for TrueType because it drops the implied on-curve points.
* For CFF it uses the engine's `CompiledFont` outlines (`OutlineConversion`), advances from the caller and a Unicode charmap built from the
  glyph names (psnames: `uniXXXX`, `uXXXX`, the glyph list, variants after a dot). CID-keyed fonts have no charmap, as in FreeType.
* Known limits: cmap formats 2, 8, 10, 13 and 14; `vmtx` (vertical metrics use the OS/2 or hhea fall-back); seac glyphs of CFF (the engine
  compiler leaves them empty, FreeType composes them); contours of fewer than three points, which `OutlineConversion` drops.

## Front end (`FtFontFace.cs`, `Rendering/Canvas/GlyphRasterizer.cs`)

What `FT_Set_Char_Size` + `FT_Set_Transform` + `FT_Load_Glyph` + `FT_Render_Glyph` do for the page renderer, in two layers.

* `FtFontFace.Open(bytes, FontDataFormat, afFactory)` / `OpenType1(bytes, glyphNames, afFactory)` open a TrueType, bare CFF, OpenType-CFF
  or original Type 1 program with the matching loader. `Load(glyphId, w26, h26, FtHintMode, FtTarget, transformOk, out outline)` sets the
  size (26.6 pixels, nominal request) and loads the outline. `FtHintMode`: `None` = `NO_HINTING`, `Native` = `NO_AUTOHINT` (TrueType
  bytecode or PsHinter), `Auto` = `FORCE_AUTOHINT`, `Default` = `FT_Load_Glyph`'s own rule (auto-hinter only for the light target, not for
  tricky fonts, only when the transform is a slant or a multiple of 90 degrees). The outline flags are the ones the drivers leave in the
  slot (an auto-hinted outline keeps the flags of the driver's inner `NO_SCALE` load: PostScript fonts `HighPrecision` below 24 ppem and
  `ReverseFill`, TrueType none).
* `GlyphRasterizer` applies the face transform (`FT_Outline_Transform`), renders at a 26.6 pen origin (`FtRenderer`, gray or monochrome)
  and caches the result: `GlyphBitmapCache` is a thread safe LRU bounded by bytes (default 32 MiB, `GlyphHintingOptions.CacheBytes`), keyed by
  (face, glyph id, size, transform, subpixel origin, hint mode, target, raster). Hinted outlines are cached too (stroke and clip text use
  them as paths).
* The page renderer (`Rendering/Canvas/CanvasGraphics.HintedText.cs`, options in `Rendering/GlyphHintingOptions.cs`) chooses the face per
  font (embedded program by `Font.DataFormat`, original Type 1 bytes when kept, bundled Foxit substitute fonts for fonts without a
  program; Type 3 stays operator lists) and the settings from measurement. The decision table and its evidence are in
  `corpus/ACCEPTANCE.md`, section "Glyph hinting".

## Tests

`tests/PdfViewerLibrary.Engine.Tests/FreeType/` compares each component with a reference build of the real FreeType 2.4.3
(`Reference/<area>/README.txt` explains how each reference is built and regenerated):

* Rasterizers: `FtRasterTests` compares 6425 renders with hashes recorded from the real C renderers plus full bitmaps of 27 shapes;
  `FtRasterReferenceTests` (set `FT_RASTER_REF_DIR`) compares every full bitmap with `ref.exe`.
* TrueType: `TrueTypeReferenceTests`, `TrueTypeLoaderTests`; see `Reference/truetype/README.txt` for the full-corpus comparison.
* PsHinter: `PsHinterReferenceTests` compares, bit for bit, 390 corpus font programs (107 Type 1, 283 CFF including CID-keyed) at 8, 11, 16, 24,
  40 and 72 ppem in normal, light and mono modes, unhinted and unscaled outlines, first 100 glyphs each, plus full point dumps
  (`Reference/pshinter/README.txt`).
* Auto-hinter: `AutofitReferenceTests` against `Reference/af/AfReference.bin` (`Reference/af/README.txt`), `AutofitUnitTests`.
* Front end and cache: `Rendering/Canvas/GlyphHintingTests` (the front end equals the composition of the verified components, pixel for
  pixel, on corpus TrueType / CFF / Type 1 fonts; canvas behaviour on a synthetic box font; corpus gates against the reference renders) and
  `GlyphBitmapCacheTests` (hits, LRU order, byte bound, threads).
