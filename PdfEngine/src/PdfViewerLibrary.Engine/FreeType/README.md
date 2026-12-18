# FreeType 2.4.3 port (PdfViewerLibrary.Engine.FreeType)

Sections are appended by the individual port tasks.

## Rasterizers (`FreeType/Raster`, namespace `PdfViewerLibrary.Engine.FreeType.Raster`)

Ported from FreeType 2.4.3 (commit a5a32c15): `src/smooth/ftgrays.c` + the render glue of `ftsmooth.c`,
`src/raster/ftraster.c` + the glue of `ftrend1.c`, the renderer dispatch of `FT_Render_Glyph_Internal` and
`FT_Outline_Get_Bitmap`. Output matches the C library bit for bit (see Tests).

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
