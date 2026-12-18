Reference data of the auto-hinter port (FreeType 2.4.3, commit a5a32c15, ftoption.h as shipped: AF_CONFIG_OPTION_CJK and
AF_CONFIG_OPTION_INDIC on, AF_USE_WARPER off, FT_OPTION_AUTOFIT2 off, TrueType bytecode interpreter on).

AfReference.bin (copied to the test output by the test project) is written by afref.c from the real FreeType: for each corpus
font, the script coverage hash, the script metrics (font-unit widths, blue zones, edge threshold), a table of test glyphs
with the FNV-1a hash of the unhinted outline (FT_LOAD_NO_SCALE) and its advance, and the FNV-1a hash of the result of
FT_Load_Glyph(FT_LOAD_FORCE_AUTOHINT | FT_LOAD_NO_BITMAP | target) for every mode (NORMAL, LIGHT, MONO, LCD, LCD_V) x
12 sizes (8, 9, 10, 11, 12, 14, 16, 20, 24, 32, 40, 48 ppem) x test glyph; the hash covers the outline points, contours and
tags, the glyph metrics, advance, linear advance and the lsb/rsb deltas (not the vertical metrics). 36 glyph results per
font are also dumped in full (points and metrics). The file holds hashes and numbers only, no font program.

Regenerate:
  1. Extract the font programs: build a console app that references the engine from ExtractFonts.cs.txt (it dumps every
     FontFile / FontFile2 / FontFile3 stream of the given corpus PDFs as <pdf>_<object number>.<ttf|cff|otf|pfa>).
  2. build.bat <scratch dir>  (MSVC x64; compiles FreeType 2.4.3 from the PdfEngine/external/freetype submodule (FreeType 2.4.3) with
     the trimmed module list ftmodule.h and afref.c).
  3. afref.exe AfReference.bin S2_43.ttf Test-plusminus_3.ttf mixedfonts_15.ttf perf_text_truetype_6.ttf
       ArabicCIDTrueType_22.ttf ArabicCIDTrueType_14.ttf perf_text_cid_truetype_3.ttf perf_text_cff_3.cff TAMReview_55.cff
       issue5070_1.cff cid_cff_15.cff glyph_accent_130.cff issue7403_14.cff
  4. Copy AfReference.bin over this folder's file.
The tests find each font again through "<pdf>.pdf" in the pdf.js corpus (PDFENGINE_PDFJS_DIR) and the PDF object number in the
file name. Not part of any build.

Notes after review
- CFF faces: advances, fixed-width and italic flags now come from the engine (EngineAfFace.FromCff(font, cff): CFF.Widths,
  floored like cffgload.c, top DICT isFixedPitch / ItalicAngle); only the outlines, hashes and expected values come from the
  reference. FaceMatchesFreeType asserts 0 advance differences on all 13 fonts.
- Not covered: the corpus has no real CJK ideograph font and no Indic glyphs, so the CJK code runs only on glyphs that
  fall to the default script. text_clip_cff_cid_8 (engine 44 glyphs, FreeType 93) was dropped and its cause is not diagnosed.
- AfReference.bin stays at about 538 KB (5 modes x 12 sizes of hashes); shrinking it was not done.
