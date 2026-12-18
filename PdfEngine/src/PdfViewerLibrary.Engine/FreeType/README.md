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

### API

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
