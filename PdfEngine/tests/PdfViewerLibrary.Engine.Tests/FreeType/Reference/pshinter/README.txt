Regenerates ../../PsHinterReference.Generated.cs: the expected outlines of the PostScript hinter port.
The harness (psh.c) links the real FreeType 2.4.3 (the PdfEngine/external/freetype submodule (FreeType 2.4.3), MSVC x64,
default ftoption.h) with only the type1, cff, psaux, psnames, pshinter and sfnt modules (ftmodule.h) and
hashes the glyphs it loads. Not part of any build.

Steps (scratch folder C:\CommonLibrary\_PortScratch\ft-pshinter, outside the repository)
1. Extract the embedded Type 1 (FontFile -> .pfa) and bare CFF (FontFile3 Type1C / CIDFontType0C -> .cff)
   font programs of the corpus PDFs (pdf.js test/pdfs) into <scratch>\allfonts, named <pdf>_<objnum>.<pfa|cff>.
   extract.cs.txt is the extractor (console app referencing PdfViewerLibrary.Engine):
     extract.exe <outdir> <pdf names...>
   The tests find the font again from the file name (PDF name + object number).
2. Write <scratch>\listall.txt, one "<file> <t1|cff>" line per font (.pfa -> t1, .cff -> cff).
3. cmd /c build.bat            (builds <scratch>\build\psh.exe)
4. psh.exe <scratch>\outall.cs <scratch>\allfonts <scratch>\listall.txt [glyphs.txt]
   copy outall.cs to ../../PsHinterReference.Generated.cs.
   glyphs.txt (optional) gets one "font|ppem|mode|gid|err|hash" line per glyph, to locate a mismatch.

What it records (per font, a fresh FT_Library per font, so the shared hinter state replays identically)
 - ppem 8, 11, 16, 24, 40, 72, modes normal, light, mono (FT_LOAD_TARGET_*, FT_LOAD_NO_AUTOHINT), nohint
   (FT_LOAD_NO_HINTING) and, at ppem 8 only, noscale (FT_LOAD_NO_SCALE), first 100 glyphs, loop order
   ppem, mode, glyph.
 - Per glyph an FNV-1a 64 hash of int32 values: error, outline flags, n_points, n_contours, points, tags,
   contours, the 8 metrics, advance x/y, linearHoriAdvance, linearVertAdvance. Per configuration the hash
   aggregate (agg ^= glyphHash; agg *= prime; agg ^= gid; agg *= prime).
 - Faces: face info per font. Dumps: complete point lists for glyphs 1-3 at 16 ppem (normal and mono).
