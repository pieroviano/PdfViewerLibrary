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
