// Ported from PDFium core/fxge/win32/cfx_psrenderer_unittest.cpp (commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2,
// Copyright The PDFium Authors, BSD-3-Clause) and extended with tests of the other renderer commands and of the encoders.
using System;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Export;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    public class PsRendererTests
    {
        private const string InitText =
            "\nsave\n/im/initmatrix load def\n"
            + "/n/newpath load def/m/moveto load def/l/lineto load def/c/curveto load def/h/closepath load def\n"
            + "/f/fill load def/F/eofill load def/s/stroke load def/W/clip load def/W*/eoclip load def\n"
            + "/rg/setrgbcolor load def/k/setcmykcolor load def\n"
            + "/J/setlinecap load def/j/setlinejoin load def/w/setlinewidth load def/M/setmiterlimit load def/d/setdash load def\n"
            + "/q/gsave load def/Q/grestore load def/iM/imagemask load def\n"
            + "/Tj/show load def/Ff/findfont load def/Fs/scalefont load def/Sf/setfont load def\n"
            + "/cm/concat load def/Cm/currentmatrix load def/mx/matrix load def/sm/setmatrix load def\n";

        private static byte[] FakeA85(byte[] src)
        {
            return Encoding.ASCII.GetBytes("dummya85");
        }

        private static PsEncoderInterface FakeEncoders()
        {
            return new PsEncoderInterface { A85Encode = FakeA85 };
        }

        private static string Text(MemoryStream stream)
        {
            return Encoding.ASCII.GetString(stream.ToArray());
        }

        [Fact]
        public void GenerateType42SfntData()
        {
            Assert.Null(PsRenderer.GenerateType42SfntDataForTesting("empty", new byte[0]));

            Assert.Equal("/odd_sfnts [\n<\n002037\n>\n] def\n",
                PsRenderer.GenerateType42SfntDataForTesting("odd", new byte[] { 0, 32, 55 }));

            // Requires padding.
            Assert.Equal("/even_sfnts [\n<\n0020424D00\n>\n] def\n",
                PsRenderer.GenerateType42SfntDataForTesting("even", new byte[] { 0, 32, 66, 77 }));
        }

        [Fact]
        public void GenerateType42SfntData_BreaksLinesAt32BytesAndRefusesMoreThan64KiB()
        {
            string text = PsRenderer.GenerateType42SfntDataForTesting("big", new byte[70]);
            string[] lines = text.Split('\n');
            Assert.Equal("/big_sfnts [", lines[0]);
            Assert.Equal("<", lines[1]);
            Assert.Equal(64, lines[2].Length);
            Assert.Equal(64, lines[3].Length);
            Assert.Equal(12 + 2, lines[4].Length); // 6 bytes and the NUL pad of an even length.
            Assert.Null(PsRenderer.GenerateType42SfntDataForTesting("huge", new byte[65536]));
            Assert.NotNull(PsRenderer.GenerateType42SfntDataForTesting("max", new byte[65535]));
        }

        [Fact]
        public void GenerateType42FontDictionary_OneDescendant()
        {
            const string expected = @"8 dict begin
/FontType 42 def
/FontMatrix [1 0 0 1 0 0] def
/FontName /1descendant_0 def
/Encoding 3 array
dup 0 /c00 put
dup 1 /c01 put
dup 2 /c02 put
readonly def
/FontBBox [1 2 3 4] def
/PaintType 0 def
/CharStrings 4 dict dup begin
/.notdef 0 def
/c00 0 def
/c01 1 def
/c02 2 def
end readonly def
/sfnts 1descendant_sfnts def
FontName currentdict end definefont pop
6 dict begin
/FontName /1descendant def
/FontType 0 def
/FontMatrix [1 0 0 1 0 0] def
/FMapType 2 def
/Encoding [
0
] def
/FDepVector [
/1descendant_0 findfont
] def
FontName currentdict end definefont pop
%%EndResource
";
            Assert.Equal(expected.Replace("\r\n", "\n"),
                PsRenderer.GenerateType42FontDictionaryForTesting("1descendant", new FxRect(1, 2, 3, 4), 3, 3));
        }

        [Fact]
        public void GenerateType42FontDictionary_TwoDescendants()
        {
            const string expected = @"8 dict begin
/FontType 42 def
/FontMatrix [1 0 0 1 0 0] def
/FontName /2descendant_0 def
/Encoding 3 array
dup 0 /c00 put
dup 1 /c01 put
dup 2 /c02 put
readonly def
/FontBBox [12 -5 34 199] def
/PaintType 0 def
/CharStrings 4 dict dup begin
/.notdef 0 def
/c00 0 def
/c01 1 def
/c02 2 def
end readonly def
/sfnts 2descendant_sfnts def
FontName currentdict end definefont pop
8 dict begin
/FontType 42 def
/FontMatrix [1 0 0 1 0 0] def
/FontName /2descendant_1 def
/Encoding 3 array
dup 0 /c00 put
dup 1 /c01 put
readonly def
/FontBBox [12 -5 34 199] def
/PaintType 0 def
/CharStrings 4 dict dup begin
/.notdef 0 def
/c00 3 def
/c01 4 def
end readonly def
/sfnts 2descendant_sfnts def
FontName currentdict end definefont pop
6 dict begin
/FontName /2descendant def
/FontType 0 def
/FontMatrix [1 0 0 1 0 0] def
/FMapType 2 def
/Encoding [
0
1
] def
/FDepVector [
/2descendant_0 findfont
/2descendant_1 findfont
] def
FontName currentdict end definefont pop
%%EndResource
";
            Assert.Equal(expected.Replace("\r\n", "\n"),
                PsRenderer.GenerateType42FontDictionaryForTesting("2descendant", new FxRect(12, -5, 34, 199), 5, 3));
        }

        [Fact]
        public void GenerateType42FontDictionary_RejectsAnInvalidGroupSize()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PsRenderer.GenerateType42FontDictionaryForTesting("x", new FxRect(0, 0, 1, 1), 3, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PsRenderer.GenerateType42FontDictionaryForTesting("x", new FxRect(0, 0, 1, 1), 3, 257));
        }

        [Fact]
        public void DrawDIBits()
        {
            const string expected = InitText + "q\n[1 0 0 1 0 0]cm 10 2 1[10 0 0 -2 0 2]currentfile/ASCII85Decode filter false 1 colorimage\n"
                + "dummya85\nQ\n\nrestore\n";
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), FakeEncoders());
            renderer.Init(stream, PsRenderingLevel.Level2, 10, 2);
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(10, 2, FxDibFormat.Rgb1bpp));
            Assert.True(renderer.DrawDIBits(bitmap, 0, CfxMatrix.Identity, new FxDibResampleOptions()));
            renderer.EndRendering();
            Assert.Equal(expected, Text(stream));
        }

        [Fact]
        public void SetClipPathFill()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 500, 500);

            CfxPath path = new CfxPath();
            path.AppendRect(20.2f, 40.4f, 100.6f, 200.8f);
            renderer.SetClipPathFill(path, null, CfxFillRenderOptions.WindingOptions());
            // The C++ test records the clip box as the quirky (left, left + right, top + bottom, bottom) values.
            Assert.Equal(new FxRect(20, 241, 120, 40), renderer.GetClipBox());

            CfxPath path2 = new CfxPath();
            path2.AppendRect(50.1f, 80.3f, 150.7f, 250.9f);
            renderer.SetClipPathFill(path2, null, CfxFillRenderOptions.WindingOptions());
            Assert.Equal(new FxRect(50, 331, 200, 80), renderer.GetClipBox());
        }

        [Fact]
        public void SetClipPathFill_WritesTheClipOperator()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 100, 100);
            CfxPath path = new CfxPath();
            path.AppendRect(1, 2, 3, 4);
            renderer.SetClipPathFill(path, null, CfxFillRenderOptions.WindingOptions());
            renderer.SetClipPathFill(path, null, CfxFillRenderOptions.EvenOddOptions());
            renderer.EndRendering();
            string text = Text(stream);
            Assert.Contains("1 2 m 1 4 l 3 4 l 3 2 l 1 2 l h W n\n", text);
            Assert.Contains("W* n\n", text);
        }

        [Fact]
        public void DrawPath_FillsWithTheColorAndTheDeviceMatrix()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 100, 100);
            CfxPath path = new CfxPath();
            path.AppendPoint(new CfxPointF(0, 0), CfxPointType.Move);
            path.AppendPoint(new CfxPointF(10, 0), CfxPointType.Line);
            path.AppendPointAndClose(new CfxPointF(10, 5), CfxPointType.Line);

            Assert.True(renderer.DrawPath(path, new CfxMatrix(2, 0, 0, 2, 1, 1), null, 0xFFFF8000, 0, CfxFillRenderOptions.WindingOptions()));
            // The same colour again is not set a second time; even odd fill.
            Assert.True(renderer.DrawPath(path, null, null, 0xFFFF8000, 0, CfxFillRenderOptions.EvenOddOptions()));
            renderer.EndRendering();

            string text = Text(stream);
            Assert.Contains("1 1 m 21 1 l 21 11 l h 1 0.501961 0 rg\nf\n", text);
            Assert.Contains("0 0 m 10 0 l 10 5 l h F\n", text);
            Assert.Equal(1, Count(text, "0.501961 0 rg\n"));
        }

        [Fact]
        public void DrawPath_StrokesWithTheGraphStateAndRestoresTheMatrix()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 100, 100);
            CfxPath path = new CfxPath();
            path.AppendLine(new CfxPointF(0, 0), new CfxPointF(4, 0));
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 2.5f;
            gs.LineCap = CfxLineCap.Round;
            gs.DashArray = new[] { 3f, 1f };
            gs.DashPhase = 0.5f;

            Assert.True(renderer.DrawPath(path, new CfxMatrix(1, 0, 0, -1, 0, 100), gs, 0, 0xFF0000FF,
                new CfxFillRenderOptions(CfxFillType.NoFill)));
            // The same state is not written twice.
            Assert.True(renderer.DrawPath(path, new CfxMatrix(1, 0, 0, -1, 0, 100), gs, 0, 0xFF0000FF,
                new CfxFillRenderOptions(CfxFillType.NoFill)));
            renderer.EndRendering();

            string text = Text(stream);
            Assert.Contains("1 J\n[3 1 ]0.5 d\n0 j\n2.5 w\n10 M\n", text);
            Assert.Equal(1, Count(text, " J\n[3 1 ]"));
            Assert.Equal(2, Count(text, "mx Cm [1 0 0 -1 0 100]cm 0 0 m 4 0 l "));
            Assert.Equal(1, Count(text, "0 0 1 rg\n"));
            Assert.Contains("cm 0 0 m 4 0 l 0 0 1 rg\ns sm\n", text);
        }

        [Fact]
        public void DrawPath_TranslucentOrInvisibleColoursAreRefused()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 100, 100);
            CfxPath path = new CfxPath();
            path.AppendRect(0, 0, 1, 1);
            Assert.False(renderer.DrawPath(path, null, null, 0x80FF0000, 0, CfxFillRenderOptions.WindingOptions()));
            Assert.False(renderer.DrawPath(path, null, new CfxGraphStateData(), 0, 0x80FF0000, CfxFillRenderOptions.WindingOptions()));
            Assert.False(renderer.DrawPath(path, null, null, 0, 0, CfxFillRenderOptions.WindingOptions()));
            renderer.EndRendering();
            Assert.DoesNotContain(" f\n", Text(stream));
        }

        [Fact]
        public void SaveAndRestoreState_RestoreTheClipBoxAndForgetTheColor()
        {
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 300, 400);
            CfxPath path = new CfxPath();
            path.AppendRect(0, 0, 1, 1);
            renderer.DrawPath(path, null, null, 0xFF000000, 0, CfxFillRenderOptions.WindingOptions());
            renderer.SaveState();
            renderer.SetClipPathFill(path, null, CfxFillRenderOptions.WindingOptions());
            Assert.NotEqual(new FxRect(0, 0, 300, 400), renderer.GetClipBox());
            renderer.RestoreState(false);
            Assert.Equal(new FxRect(0, 0, 300, 400), renderer.GetClipBox());
            renderer.DrawPath(path, null, null, 0xFF000000, 0, CfxFillRenderOptions.WindingOptions());
            renderer.EndRendering();
            // The colour is set again after the restore.
            Assert.Equal(2, Count(Text(stream), "0 0 0 rg\n"));
        }

        [Fact]
        public void DrawDIBits_RejectsAlphaBitmapsAndTranslucentMasks()
        {
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), FakeEncoders());
            renderer.Init(new MemoryStream(), PsRenderingLevel.Level3, 10, 10);
            DibBitmap argb = new DibBitmap();
            Assert.True(argb.Create(2, 2, FxDibFormat.Bgra));
            Assert.False(renderer.DrawDIBits(argb, 0xFF000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(2, 2, FxDibFormat.Mask1bpp));
            Assert.False(renderer.DrawDIBits(mask, 0x80000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            DibBitmap mask8 = new DibBitmap();
            Assert.True(mask8.Create(2, 2, FxDibFormat.Mask8bpp));
            Assert.False(renderer.DrawDIBits(mask8, 0xFF000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            // A degenerate matrix draws nothing and is a success.
            DibBitmap rgb = new DibBitmap();
            Assert.True(rgb.Create(2, 2, FxDibFormat.Bgr));
            Assert.True(renderer.DrawDIBits(rgb, 0xFF000000, new CfxMatrix(0, 0, 1, 1, 0, 0), new FxDibResampleOptions()));
        }

        [Fact]
        public void DrawDIBits_WritesAMaskWithItsColorAndPackedRows()
        {
            MemoryStream stream = new MemoryStream();
            PsEncoderInterface encoders = new PsEncoderInterface { A85Encode = src => Encoding.ASCII.GetBytes(BitConverter.ToString(src)) };
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), encoders);
            renderer.Init(stream, PsRenderingLevel.Level2, 10, 10);
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(10, 2, FxDibFormat.Mask1bpp));
            byte[] buffer = mask.GetBuffer();
            buffer[0] = 0xAA;
            buffer[1] = 0xC0;
            buffer[(int)mask.Pitch] = 0x55;
            buffer[(int)mask.Pitch + 1] = 0x40;
            Assert.True(renderer.DrawDIBits(mask, 0xFF336699, new CfxMatrix(10, 0, 0, 2, 5, 6), new FxDibResampleOptions()));
            renderer.EndRendering();
            string text = Text(stream);
            Assert.Contains("0.2 0.4 0.6 rg\n", text);
            Assert.Contains("[10 0 0 2 5 6]cm 10 2 true[10 0 0 -2 0 2]currentfile/ASCII85Decode filter iM\n", text);
            // Two packed rows of two bytes, not rows of the 4 byte pitch.
            Assert.Contains("AA-C0-55-40\nQ\n", text);
        }

        [Fact]
        public void DrawDIBits_ColorImagesUseRunLengthAtLevel2AndFlateAtLevel3()
        {
            DibBitmap image = new DibBitmap();
            Assert.True(image.Create(40, 30, FxDibFormat.Bgr)); // 3600 zero bytes: compresses well.
            PsEncoderInterface encoders = new PsEncoderInterface
            {
                A85Encode = src => Encoding.ASCII.GetBytes("a85"),
                RunLengthEncode = PsEncoders.RunLengthEncode,
                FlateEncode = PsEncoders.ZlibEncode,
            };

            MemoryStream level2 = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), encoders);
            renderer.Init(level2, PsRenderingLevel.Level2, 100, 100);
            Assert.True(renderer.DrawDIBits(image, 0xFF000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            renderer.EndRendering();
            Assert.Contains("40 30 8[40 0 0 -30 0 30]currentfile/ASCII85Decode filter /RunLengthDecode filter false 3 colorimage\na85\n", Text(level2));

            MemoryStream level3 = new MemoryStream();
            renderer = new PsRenderer(new PsFontTracker(), encoders);
            renderer.Init(level3, PsRenderingLevel.Level3, 100, 100);
            Assert.True(renderer.DrawDIBits(image, 0xFF000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            renderer.EndRendering();
            Assert.Contains("filter /FlateDecode filter false 3 colorimage\n", Text(level3));
        }

        [Fact]
        public void DrawDIBits_SmallImagesAreNotCompressed()
        {
            DibBitmap image = new DibBitmap();
            Assert.True(image.Create(4, 4, FxDibFormat.Bgr));
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), PsEncoderInterface.CreateDefault());
            renderer.Init(stream, PsRenderingLevel.Level3, 10, 10);
            Assert.True(renderer.DrawDIBits(image, 0xFF000000, CfxMatrix.Identity, new FxDibResampleOptions()));
            renderer.EndRendering();
            string text = Text(stream);
            Assert.Contains("filter false 3 colorimage\n", text);
            Assert.DoesNotContain("FlateDecode", text);
        }

        [Fact]
        public void DrawText_BuildsAType3FontOncePerGlyphAndShowsTheGlyphs()
        {
            TestFont font = new TestFont();
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level3, 100, 100);
            PsTextCharPos[] chars =
            {
                new PsTextCharPos { OriginX = 0, OriginY = 0, GlyphIndex = 7 },
                new PsTextCharPos { OriginX = 5, OriginY = 0, GlyphIndex = 9 },
                new PsTextCharPos { OriginX = 10, OriginY = 0, GlyphIndex = 7 },
            };
            Assert.True(renderer.DrawText(chars, font, new CfxMatrix(1, 0, 0, 1, 20, 30), 12, 0xFF000000));
            renderer.EndRendering();

            string text = Text(stream);
            Assert.Equal(1, Count(text, "/FontType 3 def"));
            Assert.Contains("q[1 0 0 1 20 30]cm\n", text);
            Assert.Contains("/X0 Ff 12 Fs Sf 0 0 m<00>Tj\n5 0 m<01>Tj\n10 0 m<00>Tj\nQ\n", text);
            // Glyph 7 became procedure 0: a triangle.
            Assert.Contains("/X0 Ff/CharProcs get begin/0{n 0 0 m\n1 0 l\n1 1 l\nf}bind def end\n/X0 Ff/Encoding get 0/0 put\n", text);
            Assert.Equal(1, font.Loaded[7]);
        }

        [Fact]
        public void DrawText_RefusesTranslucentColorsAndIgnoresTinyOrDegenerateRuns()
        {
            TestFont font = new TestFont();
            MemoryStream stream = new MemoryStream();
            PsRenderer renderer = new PsRenderer(new PsFontTracker(), null);
            renderer.Init(stream, PsRenderingLevel.Level2, 100, 100);
            PsTextCharPos[] chars = { new PsTextCharPos { GlyphIndex = 1 } };
            Assert.False(renderer.DrawText(chars, font, CfxMatrix.Identity, 12, 0x7F000000));
            Assert.True(renderer.DrawText(chars, font, CfxMatrix.Identity, 0.001f, 0xFF000000));
            Assert.True(renderer.DrawText(chars, font, new CfxMatrix(0, 0, 0, 0, 0, 0), 12, 0xFF000000));
            renderer.EndRendering();
            Assert.DoesNotContain("Tj", Text(stream).Substring(InitText.Length - 1).Replace("/Tj/show", string.Empty));
        }

        [Fact]
        public void DrawText_Level3Type42WritesTheFontResourceOnceInThePreamble()
        {
            TestFont font = new TestFont { Embed = true };
            MemoryStream stream = new MemoryStream();
            PsFontTracker tracker = new PsFontTracker();
            PsRenderer renderer = new PsRenderer(tracker, null);
            renderer.Init(stream, PsRenderingLevel.Level3Type42, 100, 100);
            PsTextCharPos[] chars = { new PsTextCharPos { OriginX = 1, OriginY = 2, GlyphIndex = 0x1234 } };
            Assert.True(renderer.DrawText(chars, font, CfxMatrix.Identity, 10, 0xFF000000));
            Assert.True(renderer.DrawText(chars, font, CfxMatrix.Identity, 10, 0xFF000000));
            renderer.EndRendering();

            string text = Text(stream);
            Assert.StartsWith("%%BeginResource: font TestFont\n/TestFont_sfnts [\n<\n0102030400\n>\n] def\n", text, StringComparison.Ordinal);
            Assert.Equal(1, Count(text, "%%BeginResource: font TestFont"));
            Assert.Equal(2, Count(text, "/TestFont 10 selectfont\n1 2 m<1234>Tj\n"));
            Assert.True(tracker.SeenFontObject(font));
        }

        [Fact]
        public void FontTracker_TracksByTagOrByObject()
        {
            PsFontTracker tracker = new PsFontTracker();
            TestFont tagged = new TestFont { Tag = 5 };
            TestFont sameTag = new TestFont { Tag = 5 };
            TestFont untagged = new TestFont();
            TestFont other = new TestFont();
            Assert.False(tracker.SeenFontObject(tagged));
            tracker.AddFontObject(tagged);
            tracker.AddFontObject(untagged);
            Assert.True(tracker.SeenFontObject(tagged));
            Assert.True(tracker.SeenFontObject(sameTag));
            Assert.True(tracker.SeenFontObject(untagged));
            Assert.False(tracker.SeenFontObject(other));
        }

        [Fact]
        public void Ascii85Encode_MatchesTheSpecificationExamples()
        {
            Assert.Equal("87cURDZ~>", Encoding.ASCII.GetString(PsEncoders.Ascii85Encode(Encoding.ASCII.GetBytes("Hello"))));
            Assert.Equal("z~>", Encoding.ASCII.GetString(PsEncoders.Ascii85Encode(new byte[4])));
            Assert.Equal("!!~>", Encoding.ASCII.GetString(PsEncoders.Ascii85Encode(new byte[1])));
            Assert.Equal("s8W-!~>", Encoding.ASCII.GetString(PsEncoders.Ascii85Encode(new byte[] { 255, 255, 255, 255 })));
            Assert.Empty(PsEncoders.Ascii85Encode(new byte[0]));
        }

        [Fact]
        public void Ascii85Encode_RoundTripsAndKeepsLinesShort()
        {
            byte[] data = new byte[1000];
            new Random(5).NextBytes(data);
            data[10] = data[11] = data[12] = data[13] = 0;
            string encoded = Encoding.ASCII.GetString(PsEncoders.Ascii85Encode(data));
            foreach (string line in encoded.Split('\n')) Assert.True(line.Length <= 77);
            Assert.EndsWith("~>", encoded, StringComparison.Ordinal);
            Assert.Equal(data, Decode85(encoded));
        }

        [Fact]
        public void RunLengthEncode_RoundTrips()
        {
            byte[][] samples =
            {
                new byte[] { 1 },
                new byte[] { 1, 1 },
                new byte[] { 1, 2, 3, 4 },
                new byte[] { 1, 2, 2, 2, 3, 4, 4, 5 },
                new byte[300],
                new byte[] { 7, 7, 7, 7, 1, 2, 3 },
            };
            foreach (byte[] sample in samples) Assert.Equal(sample, DecodeRunLength(PsEncoders.RunLengthEncode(sample)));
            byte[] random = new byte[5000];
            new Random(3).NextBytes(random);
            for (int i = 100; i < 400; i++) random[i] = 9;
            Assert.Equal(random, DecodeRunLength(PsEncoders.RunLengthEncode(random)));
            Assert.Equal(new byte[] { 255, 0, 128 }, PsEncoders.RunLengthEncode(new byte[] { 0, 0 }));
            Assert.Empty(PsEncoders.RunLengthEncode(new byte[0]));
        }

        [Fact]
        public void ZlibEncode_ProducesAValidZlibStream()
        {
            byte[] data = new byte[20000];
            new Random(9).NextBytes(data);
            for (int i = 0; i < 10000; i++) data[i] = (byte)(i % 7);
            byte[] zlib = PsEncoders.ZlibEncode(data);
            Assert.Equal(0x78, zlib[0]);
            Assert.Equal(0x9C, zlib[1]);
            using (MemoryStream compressed = new MemoryStream(zlib, 2, zlib.Length - 6))
            using (System.IO.Compression.DeflateStream inflate = new System.IO.Compression.DeflateStream(compressed, System.IO.Compression.CompressionMode.Decompress))
            using (MemoryStream result = new MemoryStream())
            {
                byte[] buffer = new byte[4096];
                int read;
                while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0) result.Write(buffer, 0, read);
                Assert.Equal(data, result.ToArray());
            }
            uint adler = PsEncoders.Adler32(data);
            Assert.Equal((byte)(adler >> 24), zlib[zlib.Length - 4]);
            Assert.Equal((byte)adler, zlib[zlib.Length - 1]);
            // The well known checksum of "Wikipedia".
            Assert.Equal(0x11E60398u, PsEncoders.Adler32(Encoding.ASCII.GetBytes("Wikipedia")));
        }

        [Fact]
        public void Number_FormatsLikeACppStream()
        {
            Assert.Equal("0", PsRenderer.Num(0f));
            Assert.Equal("10", PsRenderer.Num(10f));
            Assert.Equal("0.5", PsRenderer.Num(0.5f));
            Assert.Equal("-2.25", PsRenderer.Num(-2.25f));
            Assert.Equal("123457", PsRenderer.Num(123456.7f));
            Assert.Equal("1.23457e+06", PsRenderer.Num(1234567f));
            Assert.Equal("1e-05", PsRenderer.Num(0.00001f));
            Assert.Equal("0.333333", PsRenderer.Num(1f / 3f));
        }

        private static int Count(string text, string part)
        {
            int count = 0, index = 0;
            while ((index = text.IndexOf(part, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += part.Length;
            }
            return count;
        }

        private static byte[] Decode85(string encoded)
        {
            MemoryStream output = new MemoryStream();
            uint value = 0;
            int count = 0;
            foreach (char c in encoded.Replace("\n", string.Empty))
            {
                if (c == '~') break;
                if (c == 'z')
                {
                    output.Write(new byte[4], 0, 4);
                    continue;
                }
                value = value * 85 + (uint)(c - '!');
                if (++count == 5)
                {
                    output.WriteByte((byte)(value >> 24));
                    output.WriteByte((byte)(value >> 16));
                    output.WriteByte((byte)(value >> 8));
                    output.WriteByte((byte)value);
                    value = 0;
                    count = 0;
                }
            }
            if (count > 1)
            {
                for (int i = count; i < 5; i++) value = value * 85 + 84;
                for (int i = 0; i < count - 1; i++) output.WriteByte((byte)(value >> (24 - 8 * i)));
            }
            return output.ToArray();
        }

        private static byte[] DecodeRunLength(byte[] data)
        {
            MemoryStream output = new MemoryStream();
            int i = 0;
            while (i < data.Length && data[i] != 128)
            {
                int length = data[i++];
                if (length < 128)
                {
                    output.Write(data, i, length + 1);
                    i += length + 1;
                }
                else
                {
                    for (int k = 0; k < 257 - length; k++) output.WriteByte(data[i]);
                    i++;
                }
            }
            Assert.Equal(128, data[data.Length - 1]);
            return output.ToArray();
        }

        private sealed class TestFont : IPsFont
        {
            public readonly System.Collections.Generic.Dictionary<int, int> Loaded = new System.Collections.Generic.Dictionary<int, int>();

            public ulong Tag { get; set; }

            public bool Embed { get; set; }

            public ulong ObjectTag { get { return Tag; } }

            public string PsName { get { return "TestFont"; } }

            public bool CanEmbedAsType42 { get { return Embed; } }

            public byte[] FontData { get { return new byte[] { 1, 2, 3, 4 }; } }

            public int GlyphCount { get { return 3; } }

            public FxRect RawBBox { get { return new FxRect(0, 0, 1, 1); } }

            public CfxPath LoadGlyphPath(int glyphIndex, int fontCharWidth)
            {
                int n;
                Loaded.TryGetValue(glyphIndex, out n);
                Loaded[glyphIndex] = n + 1;
                CfxPath path = new CfxPath();
                path.AppendPoint(new CfxPointF(0, 0), CfxPointType.Move);
                path.AppendPoint(new CfxPointF(1, 0), CfxPointType.Line);
                path.AppendPoint(new CfxPointF(1, 1), CfxPointType.Line);
                return path;
            }
        }
    }
}
