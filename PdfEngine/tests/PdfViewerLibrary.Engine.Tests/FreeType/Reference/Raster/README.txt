Regenerates ../../FtRasterReference.Generated.cs (hashes + dumps of the rasterizer differential test).
1. set FT_RASTER_REF_DIR=C:\CommonLibrary\_PortScratch\ft-raster\run and run the test FtRasterReferenceTests (it writes cases.bin: the exact
   outlines the C# tests use: corpus TrueType/CFF/Type 1 glyphs scaled with FtSize at 6..100 ppem, subpixel origins, flag variants,
   synthetic outlines, invalid outlines).
2. build.bat <dir>: compiles the real FreeType 2.4.3 base + smooth + raster modules with MSVC x64 (ref.c adds the four renderers to a
   FT_Library and calls their render functions on a glyph slot holding the outline) and writes <dir>\out.bin and
   <dir>\FtRasterReference.Generated.cs (copy it over the committed file).
3. run the test again with the variable set: it compares the full bitmaps of out.bin bit for bit and writes compared.txt.
Not part of any build.
