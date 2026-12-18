TrueType loader / bytecode interpreter reference (FreeType 2.4.3, commit a5a32c15)

tt_ref.c is compiled against the real FreeType 2.4.3 sources (the PdfEngine/external/freetype submodule (FreeType 2.4.3)) with only the
truetype and sfnt modules (include/freetype/config/ftmodule.h), so FT_LOAD_DEFAULT means bytecode hinting without autohinter.
build.bat (MSVC x64 through vcvars64) writes C:\CommonLibrary\_PortScratch\ft-truetype\build\tt_ref.exe. Not part of any build.
Run it from PowerShell: cmd /c ".\build.bat".

Commands
  tt_ref hash <fonts...>                         "R font set ppem OK glyphs errors hash" per ppem, "T font set hash" per flag set
  tt_ref dump <font> <set> <ppem> <first> <count>  one line per glyph with the full outline / subglyph / metric values
  tt_ref metrics <font> <set> <ppem>             size metrics after the size request

Hash: FNV-1a 64 over little-endian int32 values. Per glyph: glyph index, error; without error: format, then either
(nsubglyphs, per subglyph idx flags arg1 arg2 xx xy yx yy) or (npoints ncontours, per point x y tag, per contour end),
then width height hbx hby hadvance vbx vby vadvance advance.x advance.y linearHoriAdvance linearVertAdvance. Every glyph is
loaded, except that fonts with more than 3000 glyphs use a stride of ceil(n/3000). The T hash chains the per-ppem hashes.

Flag sets: 0 DEFAULT|NO_BITMAP (ppem 8..72), 1 NO_HINTING|NO_BITMAP (8..72), 2 NO_HINTING|NO_AUTOHINT|NO_BITMAP (8..72),
3 TARGET_MONO, 4 VERTICAL_LAYOUT, 5 NO_SCALE (16), 6 NO_RECURSE (16), 7 PEDANTIC, 8 IGNORE_GLOBAL_ADVANCE_WIDTH,
9 pixel sizes (ppem-2, ppem), 10 FT_Set_Char_Size(0, ppem*64+23, 100, 100); sets 3,4,7,8,9,10 use ppem 8,10,12,14,16,20,24,32,48,72.
Each (font, flag set) uses a fresh FT_Library and FT_New_Memory_Face.

The managed twin is ../../TtRefDump.cs (same output). TtReference.Generated.cs holds the small committed expectation: the T lines
and a few R lines of ~33 corpus fonts (fonts are read from the pdf.js corpus by pdf name and SHA-1 prefix of the FontFile2 stream) and two
full dumps. To regenerate: extract the fonts into a folder, run "tt_ref hash" over them, and keep the lines for the fonts listed in
TtReference.Generated.cs.

Full-corpus result when this was written: 511 distinct FontFile2 fonts of the pdf.js corpus x 11 flag sets (129359 hashed sizes,
about 115.8 million glyph loads): identical output (0 differing lines). 800 additional fuzzed fonts (random byte edits in
glyf/fpgm/prep/cvt/loca/maxp/head/hhea/hmtx/post/OS/2/hdmx/EBLC/vhea/vmtx or truncation): identical output too.
