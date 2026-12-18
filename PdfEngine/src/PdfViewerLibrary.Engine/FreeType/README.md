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
