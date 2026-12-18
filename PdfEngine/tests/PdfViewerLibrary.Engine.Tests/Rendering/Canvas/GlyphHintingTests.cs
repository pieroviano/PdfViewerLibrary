// Original tests of the hinted glyph path: the FreeType front end against the ported components it composes, the
// option parser, the canvas integration on a synthetic font and corpus gates against the reference renders.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.PsHinter;
using PdfViewerLibrary.Engine.FreeType.Raster;
using PdfViewerLibrary.Engine.FreeType.TrueType;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Tests.FreeType;
using PdfViewerLibrary.Engine.Tests.Fonts;
using Xunit;
using Bitmap = System.Drawing.Bitmap;
using FtRenderMode = PdfViewerLibrary.Engine.FreeType.Raster.FtRenderMode;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;
using T = PdfViewerLibrary.Engine.Tests.Fonts.FontTestData;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class GlyphHintingTests
    {
        // ---- options ----

        [Fact]
        public void TheDefaultsAreTheMeasuredConfiguration()
        {
            var o = new GlyphHintingOptions();
            Assert.True(o.Enabled);
            Assert.Equal(FtHintMode.Native, o.TrueType);
            Assert.Equal(FtHintMode.Native, o.Cff);
            Assert.Equal(FtHintMode.Native, o.Type1);
            Assert.Equal(FtHintMode.Auto, o.Substitute);
            Assert.Equal(FtTarget.Light, o.SubstituteTarget);
            Assert.Equal(FtTarget.Normal, o.TargetAa);
            Assert.Equal(FtTarget.Normal, o.TargetNoAa);
            Assert.Equal(4, o.XSteps);
            Assert.Equal(1, o.XStepsNoAa);
            Assert.Equal(1, o.YSteps);
            Assert.Equal(GlyphSizeMode.Floor, o.SizeMode);
            Assert.False(o.ScaleToSize);
            Assert.NotNull(new PageRenderOptions().GlyphHinting);
        }

        [Fact]
        public void ParseAppliesKeysAndRejectsUnknownOnes()
        {
            GlyphHintingOptions o = GlyphHintingOptions.Parse("tt=auto;cff=none;noaa=mono;xs=8;ys=2;xm=round;size=exact;rs=1;ox=0.5;oy=-1", null);
            Assert.Equal(FtHintMode.Auto, o.TrueType);
            Assert.Equal(FtHintMode.None, o.Cff);
            Assert.Equal(FtTarget.Mono, o.TargetNoAa);
            Assert.Equal(8, o.XSteps);
            Assert.Equal(2, o.YSteps);
            Assert.Equal(GlyphOriginMode.Round, o.XMode);
            Assert.Equal(GlyphSizeMode.Exact, o.SizeMode);
            Assert.Equal(GlyphSizeMode.Exact, o.SizeModeY);
            Assert.True(o.ScaleToSize);
            Assert.Equal(0.5, o.OffsetX);
            Assert.Equal(-1.0, o.OffsetY);
            Assert.False(GlyphHintingOptions.Parse("off=1", null).Enabled);
            Assert.Throws<ArgumentException>(() => GlyphHintingOptions.Parse("bogus=1", null));
            Assert.Throws<ArgumentException>(() => GlyphHintingOptions.Parse("tt=sideways", null));
        }

        // ---- the front end is the composition of the ported FreeType components (which match the C library bit for bit) ----

        private static byte[] MaskBytes(GlyphBitmap g)
        {
            var r = new byte[g.Width * g.Height];
            byte[] buf = g.Mask.GetBuffer();
            for (int y = 0; y < g.Height; y++) Array.Copy(buf, y * (int)g.Mask.Pitch, r, y * g.Width, g.Width);
            return r;
        }

        private static byte[] ExpectedBytes(FtRenderedGlyph g, bool mono)
        {
            FtBitmap b = g.Bitmap;
            var r = new byte[b.Width * b.Rows];
            for (int y = 0; y < b.Rows; y++)
                for (int x = 0; x < b.Width; x++)
                    r[y * b.Width + x] = mono ? ((b.Buffer[y * b.Pitch + (x >> 3)] & (0x80 >> (x & 7))) != 0 ? (byte)255 : (byte)0) : b.Buffer[y * b.Pitch + x];
            return r;
        }

        private static FtRenderedGlyph Render(FtOutline o, FtMatrix? m, FtRenderMode mode, int ox, int oy)
        {
            FtOutline outline = o;
            if (m.HasValue && !(m.Value.Xx == 0x10000 && m.Value.Yy == 0x10000 && m.Value.Xy == 0 && m.Value.Yx == 0))
            {
                outline = o.Clone();
                FtMatrix mm = m.Value;
                FtOutlineOps.FT_Outline_Transform(outline, ref mm);
            }
            FtRenderedGlyph g;
            Assert.Equal(0, FtRenderer.Render(outline, mode, new FtVector(ox, oy), out g));
            return g;
        }

        private static readonly FtMatrix Identity = new FtMatrix(0x10000, 0, 0, 0x10000);
        private static readonly FtMatrix Shear = new FtMatrix(0x10000, 0x4000, 0, 0x10000);

        [Theory]
        [InlineData(8 * 64, 8 * 64, 0, 0, false, false)]
        [InlineData(11 * 64 + 32, 11 * 64 + 32, 16, -32, false, false)]
        [InlineData(16 * 64, 16 * 64, 48, 0, false, true)]
        [InlineData(12 * 64, 12 * 64, 0, -16, true, false)]
        public void TrueTypeGlyphsAreRenderedLikeLoadGlyphPlusRenderGlyph(int w, int h, int ox, int oy, bool shear, bool mono)
        {
            byte[] data = TtCorpusFonts.Get("recursiveCompositGlyf.pdf", "ef097807375d");
            FtFontFace face = FtFontFace.Open(data, FontDataFormat.TrueType, null);
            Assert.NotNull(face);
            TtFace tt;
            Assert.Equal(0, TtFace.Open(data, out tt));
            Assert.Equal(0, tt.RequestSize(new FtSizeRequest { Type = FtSizeRequestType.Nominal, Width = w, Height = h }));
            int checkedGlyphs = 0;
            for (int gid = 0; gid < Math.Min(tt.NumGlyphs, 400); gid++)
            {
                TtGlyph g;
                if (tt.LoadGlyph(gid, FtLoad.NoBitmap | FtLoad.NoAutohint, out g) != 0) continue;
                FtMatrix m = shear ? Shear : Identity;
                FtRenderedGlyph want = Render(g.Outline, m, mono ? FtRenderMode.Mono : FtRenderMode.Normal, ox, oy);
                GlyphBitmap got = GlyphRasterizer.GetBitmap(new GlyphBitmapCache(1 << 22), new GlyphRequest
                {
                    Face = face, GlyphId = gid, Width26 = w, Height26 = h, Matrix = m, Hint = FtHintMode.Native,
                    Target = FtTarget.Normal, MonoRaster = mono, OriginX = ox, OriginY = oy,
                });
                Assert.NotNull(got);
                if (want.Bitmap.Width == 0 || want.Bitmap.Rows == 0)
                {
                    Assert.Null(got.Mask);
                    continue;
                }
                Assert.Equal(want.Left, got.Left);
                Assert.Equal(want.Top, got.Top);
                Assert.Equal(want.Bitmap.Width, got.Width);
                Assert.Equal(want.Bitmap.Rows, got.Height);
                Assert.Equal(ExpectedBytes(want, mono), MaskBytes(got));
                checkedGlyphs++;
            }
            Assert.True(checkedGlyphs >= 1);
        }

        [Theory]
        [InlineData(8 * 64, 0, 0, false)]
        [InlineData(13 * 64, 32, -16, false)]
        [InlineData(24 * 64, 0, 0, true)]
        public void CffGlyphsAreRenderedLikeThePostScriptHinterPlusTheRasterizer(int size, int ox, int oy, bool mono)
        {
            byte[] data = PsHinterReferenceTests.LoadFont("cid_cff_15.cff");
            FtFontFace face = FtFontFace.Open(data, FontDataFormat.Cff, null);
            Assert.NotNull(face);
            int error;
            PsFace ps = PsFace.OpenCff(data, new PsHinterModule(), out error);
            Assert.Equal(0, ps.RequestSize(new FtSizeRequest { Type = FtSizeRequestType.Nominal, Width = size, Height = size }));
            int checkedGlyphs = 0;
            for (int gid = 0; gid < Math.Min(ps.NumGlyphs, 40); gid++)
            {
                PsGlyph g;
                if (ps.LoadGlyph(gid, PsLoadFlags.NoAutohint, out g) != 0) continue;
                FtRenderedGlyph want = Render(g.Outline, null, mono ? FtRenderMode.Mono : FtRenderMode.Normal, ox, oy);
                GlyphBitmap got = GlyphRasterizer.GetBitmap(new GlyphBitmapCache(1 << 22), new GlyphRequest
                {
                    Face = face, GlyphId = gid, Width26 = size, Height26 = size, Matrix = Identity, Hint = FtHintMode.Native,
                    Target = FtTarget.Normal, MonoRaster = mono, OriginX = ox, OriginY = oy,
                });
                Assert.NotNull(got);
                if (want.Bitmap.Width == 0 || want.Bitmap.Rows == 0) { Assert.Null(got.Mask); continue; }
                Assert.Equal(want.Left, got.Left);
                Assert.Equal(want.Top, got.Top);
                Assert.Equal(ExpectedBytes(want, mono), MaskBytes(got));
                checkedGlyphs++;
            }
            Assert.True(checkedGlyphs > 5);
        }

        [Fact]
        public void TheNoHintingModeGivesTheScaledOutlineAndDiffersFromTheHintedOne()
        {
            byte[] data = PsHinterReferenceTests.LoadFont("TAMReview_50.cff");
            FtFontFace face = FtFontFace.Open(data, FontDataFormat.Cff, null);
            var cache = new GlyphBitmapCache(1 << 22);
            int differing = 0;
            for (int gid = 1; gid < 30; gid++)
            {
                FtOutline hinted = GlyphRasterizer.GetOutline(cache, new GlyphRequest { Face = face, GlyphId = gid, Width26 = 9 * 64, Height26 = 9 * 64, Matrix = Identity, Hint = FtHintMode.Native });
                FtOutline plain = GlyphRasterizer.GetOutline(cache, new GlyphRequest { Face = face, GlyphId = gid, Width26 = 9 * 64, Height26 = 9 * 64, Matrix = Identity, Hint = FtHintMode.None });
                Assert.False(GlyphRasterizer.IsFailure(hinted));
                Assert.Equal(hinted.NPoints, plain.NPoints);
                for (int i = 0; i < plain.NPoints; i++)
                    if (hinted.Points[i].X != plain.Points[i].X || hinted.Points[i].Y != plain.Points[i].Y) { differing++; break; }
            }
            Assert.True(differing > 10, "hinting moved the points of " + differing + " glyphs");
        }

        [Fact]
        public void Type1ProgramsAreLoadedByGlyphNameThroughTheCallersGlyphIds()
        {
            byte[] data = PsHinterReferenceTests.LoadFont("TAMReview_10.pfa");
            int error;
            PsFace ps = PsFace.OpenType1(data, new PsHinterModule(), out error);
            Assert.Equal(0, error);
            string nameA = ps.GetGlyphName(7), nameB = ps.GetGlyphName(12);
            // The caller's ids 0 and 1 are the Type 1 glyphs 7 and 12; id 2 has no name, id 3 an unknown one.
            FtFontFace face = FtFontFace.OpenType1(data, new[] { nameA, nameB, null, "no-such-glyph" }, null);
            Assert.NotNull(face);
            Assert.Equal(0, ps.RequestSize(new FtSizeRequest { Type = FtSizeRequestType.Nominal, Width = 10 * 64, Height = 10 * 64 }));
            foreach (int[] pair in new[] { new[] { 0, 7 }, new[] { 1, 12 } })
            {
                PsGlyph want;
                Assert.Equal(0, ps.LoadGlyph(pair[1], PsLoadFlags.NoAutohint, out want));
                FtOutline got;
                Assert.True(face.Load(pair[0], 10 * 64, 10 * 64, FtHintMode.Native, FtTarget.Normal, true, out got));
                Assert.Equal(want.Outline.NPoints, got.NPoints);
                for (int i = 0; i < got.NPoints; i++)
                {
                    Assert.Equal(want.Outline.Points[i].X, got.Points[i].X);
                    Assert.Equal(want.Outline.Points[i].Y, got.Points[i].Y);
                }
            }
            FtOutline none;
            Assert.False(face.Load(2, 10 * 64, 10 * 64, FtHintMode.Native, FtTarget.Normal, true, out none));
            Assert.False(face.Load(3, 10 * 64, 10 * 64, FtHintMode.Native, FtTarget.Normal, true, out none));
            Assert.False(face.Load(99, 10 * 64, 10 * 64, FtHintMode.Native, FtTarget.Normal, true, out none));
            Assert.Null(FtFontFace.OpenType1(data, null, null));
        }

        [Fact]
        public void AMissingGlyphFailsAndAnEmptyOneRendersNothing()
        {
            byte[] data = PsHinterReferenceTests.LoadFont("cid_cff_15.cff");
            FtFontFace face = FtFontFace.Open(data, FontDataFormat.Cff, null);
            var cache = new GlyphBitmapCache(1 << 22);
            var bad = new GlyphRequest { Face = face, GlyphId = 999999, Width26 = 512, Height26 = 512, Matrix = Identity, Hint = FtHintMode.Native };
            Assert.Null(GlyphRasterizer.GetBitmap(cache, bad));
            Assert.True(GlyphRasterizer.IsFailure(GlyphRasterizer.GetOutline(cache, bad)));
            Assert.Null(FtFontFace.Open(new byte[] { 1, 2, 3 }, FontDataFormat.TrueType, null));
            Assert.Null(FtFontFace.Open(data, FontDataFormat.None, null));
        }

        [Fact]
        public void TheCacheReturnsTheSameBitmapForTheSameRequestAndABoundedAmountOfMemory()
        {
            byte[] data = PsHinterReferenceTests.LoadFont("cid_cff_15.cff");
            FtFontFace face = FtFontFace.Open(data, FontDataFormat.Cff, null);
            var cache = new GlyphBitmapCache(20000);
            var r = new GlyphRequest { Face = face, GlyphId = 5, Width26 = 20 * 64, Height26 = 20 * 64, Matrix = Identity, Hint = FtHintMode.Native };
            GlyphBitmap a = GlyphRasterizer.GetBitmap(cache, r);
            Assert.Same(a, GlyphRasterizer.GetBitmap(cache, r));
            r.OriginX = 16; // a different subpixel bucket is another entry
            Assert.NotSame(a, GlyphRasterizer.GetBitmap(cache, r));
            for (int gid = 1; gid < 120; gid++)
            {
                r.GlyphId = gid;
                GlyphRasterizer.GetBitmap(cache, r);
            }
            Assert.True(cache.Bytes <= 20000, cache.Bytes.ToString());
        }

        [Fact]
        public void AutoHintAllowedFollowsFreeTypesTransformRule()
        {
            Assert.True(GlyphRasterizer.AutoHintAllowed(Identity));
            Assert.True(GlyphRasterizer.AutoHintAllowed(Shear));
            Assert.True(GlyphRasterizer.AutoHintAllowed(new FtMatrix(0, -0x10000, 0x10000, 0))); // 90 degrees
            Assert.False(GlyphRasterizer.AutoHintAllowed(new FtMatrix(0xB505, -0xB505, 0xB505, 0xB505))); // 45 degrees
        }

        // ---- the canvas with a synthetic box font (500 x 700 units, so 10 x 14 pixels at 20 px) ----

        private static Font BoxFont()
        {
            byte[] glyph = T.SimpleGlyph(new[]
            {
                new[] { new GPoint(0, 0, true), new GPoint(500, 0, true), new GPoint(500, 700, true), new GPoint(0, 700, true) },
            }, false);
            if ((glyph.Length & 1) != 0) Array.Resize(ref glyph, glyph.Length + 1);
            byte[] file = TrueTypeBuilder.Build(2, TrueTypeBuilder.Format12(new[] { new[] { 0x41L, 0x41L, 1L } }), 3, 1,
                new[] { new byte[0], glyph });
            var p = new FontProperties
            {
                Type = "TrueType", Composite = false, LoadedName = "font", Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0], FirstChar = 0, LastChar = 0xffff, CapHeight = 800, Ascent = 800, Descent = 0,
                ToUnicode = new IdentityToUnicodeMap(0, 0xffff), Widths = new Dictionary<int, double>(), DefaultWidth = 0,
            };
            return new Font("TestFont", new PdfViewerLibrary.Engine.Core.Stream(file), p);
        }

        private static DibBitmap RenderBox(double size, double x, double y, GlyphHintingOptions hinting, int renderMode = 0,
            bool aa = true, double[] tm = null)
        {
            var store = new DictionaryObjectStore();
            store.Set("g_font", BoxFont());
            var services = new CanvasRenderServices { Objects = store, ThrowOnError = true, GlyphHinting = hinting };
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", size);
            if (renderMode != 0) b.Op(Ops.SetTextRenderingMode, renderMode);
            if (tm == null) tm = new double[] { 1, 0, 0, 1 };
            b.TextMatrix(tm[0], tm[1], tm[2], tm[3], x, y);
            b.Op(Ops.ShowText, new object[] { new object[] { new Glyph { GlyphId = 1, Width = 600, IsInFont = true } } });
            return K.Render(b, 100, 100, new PageRenderOptions { AntiAlias = aa }, services);
        }

        [Fact]
        public void TheBaselineFloorsToTheRowAndTheXPositionToAQuarterPixel()
        {
            // Pen at device (10.6, 49.4): x floors to 10.5, y to 49. The 10 x 14 box covers x 10.5..20.5 and rows 35..48.
            DibBitmap bmp = RenderBox(20, 10.6, 50.6, new GlyphHintingOptions());
            for (int r = 35; r <= 48; r++)
            {
                Assert.True(K.Near(K.Cell(bmp, 10, 99 - r), 0xFF808080, 3), K.Cell(bmp, 10, 99 - r).ToString("X"));
                Assert.Equal(K.Black, K.Cell(bmp, 11, 99 - r));
                Assert.Equal(K.Black, K.Cell(bmp, 19, 99 - r));
                Assert.True(K.Near(K.Cell(bmp, 20, 99 - r), 0xFF808080, 3));
            }
            Assert.Equal(K.White, K.Cell(bmp, 12, 99 - 49));
            Assert.Equal(K.White, K.Cell(bmp, 12, 99 - 34));
        }

        [Fact]
        public void PositionsInTheSameQuarterPixelGiveIdenticalBitmapsAndTheNextQuarterDiffers()
        {
            DibBitmap a = RenderBox(20, 10.51, 50, new GlyphHintingOptions());
            DibBitmap b = RenderBox(20, 10.74, 50, new GlyphHintingOptions());
            DibBitmap c = RenderBox(20, 10.76, 50, new GlyphHintingOptions());
            Assert.Equal(a.ToBgraBytes(), b.ToBgraBytes());
            Assert.NotEqual(a.ToBgraBytes(), c.ToBgraBytes());
        }

        [Fact]
        public void TheSizeIsFlooredToWholePixelsAndNotScaledBack()
        {
            // 20.9 px text hints at 20 px: the box is still 10 x 14 pixels (not 10.45 x 14.63).
            DibBitmap bmp = RenderBox(20.9, 10, 50, new GlyphHintingOptions());
            Assert.Equal(14 * 10, K.Histogram(bmp)[K.Black]);
            var exact = new GlyphHintingOptions { SizeMode = GlyphSizeMode.Exact, SizeModeY = GlyphSizeMode.Exact, ScaleToSize = true };
            DibBitmap big = RenderBox(20.9, 10, 50, exact);
            Assert.NotEqual(bmp.ToBgraBytes(), big.ToBgraBytes());
        }

        [Fact]
        public void WithoutAntiAliasingTheMonochromeRasterizerGivesOnlyBlackAndWhite()
        {
            var o = new GlyphHintingOptions();
            DibBitmap bmp = RenderBox(20, 10.6, 50.6, o, 0, false);
            Dictionary<uint, int> h = K.Histogram(bmp);
            Assert.Equal(2, h.Count);
            Assert.True(h[K.Black] > 100);
        }

        [Fact]
        public void DisablingHintingDrawsTheOutlinePathAgain()
        {
            DibBitmap off = RenderBox(20, 10.5, 50.6, new GlyphHintingOptions { Enabled = false });
            DibBitmap none = RenderBox(20, 10.5, 50.6, null);
            Assert.Equal(none.ToBgraBytes(), off.ToBgraBytes());
        }

        [Fact]
        public void StrokeAndClipTextUseTheHintedOutlineAsAPath()
        {
            DibBitmap stroke = RenderBox(20, 10, 50, new GlyphHintingOptions(), 1);
            int inked = 0;
            foreach (KeyValuePair<uint, int> kv in K.Histogram(stroke)) if (kv.Key != K.White) inked += kv.Value;
            Assert.InRange(inked, 40, 120); // an outline (about 2 x (10 + 14) pixels plus corners), not a filled box
            Assert.Equal(K.White, K.Cell(stroke, 15, 99 - 42)); // the inside of the box stays white
            DibBitmap filledAndStroked = RenderBox(20, 10, 50, new GlyphHintingOptions(), 2);
            Assert.True(K.Histogram(filledAndStroked)[K.Black] >= 14 * 10);
        }

        [Fact]
        public void RotatedTextIsDrawnThroughTheResidualTransform()
        {
            // 90 degrees counter clockwise: the 10 x 14 box becomes 14 wide and 10 high.
            DibBitmap bmp = RenderBox(20, 40, 40, new GlyphHintingOptions(), 0, true, new double[] { 0, 1, -1, 0 });
            int ink = 0, minX = 100, maxX = -1, minY = 100, maxY = -1;
            for (int y = 0; y < 100; y++)
                for (int x = 0; x < 100; x++)
                    if (K.Cell(bmp, x, y) != K.White) { ink++; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
            Assert.True(ink > 100);
            Assert.InRange(maxX - minX + 1, 14, 15);
            Assert.InRange(maxY - minY + 1, 10, 11);
        }

        [Fact]
        public void TinyTextKeepsItsInkBecauseGlyphsBelowTheMinimumSizeUseTheOutlinePath()
        {
            Assert.Equal(6, new GlyphHintingOptions().MinPpem);
            Assert.Equal(3, GlyphHintingOptions.Parse("min=3", null).MinPpem);
            var off = new GlyphHintingOptions { Enabled = false };
            foreach (double size in new[] { 1.0, 1.5, 1.99, 2.5, 5.99 })
            {
                DibBitmap tiny = RenderBox(size, 10.5, 50, new GlyphHintingOptions());
                Assert.Equal(RenderBox(size, 10.5, 50, off).ToBgraBytes(), tiny.ToBgraBytes());
                int inked = 0;
                foreach (KeyValuePair<uint, int> kv in K.Histogram(tiny)) if (kv.Key != K.White) inked += kv.Value;
                Assert.True(inked > 0, "no ink at " + size);
            }
            // From the minimum on the glyph is hinted (floored to whole pixels), so it differs from the outline.
            Assert.NotEqual(RenderBox(6.9, 10.5, 50, off).ToBgraBytes(), RenderBox(6.9, 10.5, 50, new GlyphHintingOptions()).ToBgraBytes());
            // The minimum is configurable; a lower one hints 2.9 px text again.
            Assert.NotEqual(RenderBox(2.9, 10.5, 50, off).ToBgraBytes(), RenderBox(2.9, 10.5, 50, new GlyphHintingOptions { MinPpem = 1 }).ToBgraBytes());
        }

        [Fact]
        public void GlyphsAboveTheSizeLimitFallBackToThePath()
        {
            var small = new GlyphHintingOptions { MaxPpem = 10 };
            DibBitmap viaPath = RenderBox(20, 10.5, 50, small);
            DibBitmap off = RenderBox(20, 10.5, 50, new GlyphHintingOptions { Enabled = false });
            Assert.Equal(off.ToBgraBytes(), viaPath.ToBgraBytes());
        }

        // ---- corpus gates: mean absolute channel difference of page 1 to the reference render ----

        private static double MeanDifference(string pdf, int dpi, string variant)
        {
            string refPng = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(pdf), "render-001-" + variant + ".png");
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = !variant.EndsWith("noaa", StringComparison.Ordinal) };
            DibBitmap bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf(pdf), null), 0, options, null);
            byte[] ours = bmp.ToBgraBytes();
            using (var reference = new Bitmap(refPng))
            {
                Assert.Equal(reference.Width, bmp.Width);
                Assert.Equal(reference.Height, bmp.Height);
                long sum = 0;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int i = (y * bmp.Width + x) * 4, a = ours[i + 3];
                        sum += Math.Abs((ours[i + 2] * a + 255 * (255 - a)) / 255 - c.R) + Math.Abs((ours[i + 1] * a + 255 * (255 - a)) / 255 - c.G)
                            + Math.Abs((ours[i] * a + 255 * (255 - a)) / 255 - c.B);
                    }
                return sum / (3.0 * bmp.Width * bmp.Height);
            }
        }

        [Theory]
        // Limits are the measured values plus a margin (before hinting, the same pages measured 22.4 to 4.7 at 72 dpi).
        [InlineData("perf_text_truetype.pdf", 72, "72-aa", 0.6)]
        [InlineData("perf_text_truetype.pdf", 150, "150-aa", 0.6)]
        [InlineData("perf_text_truetype.pdf", 150, "150-noaa", 0.6)]
        [InlineData("perf_text_cid_truetype.pdf", 72, "72-aa", 0.6)]
        [InlineData("perf_text_cid_truetype.pdf", 150, "150-noaa", 0.6)]
        [InlineData("perf_text_cff.pdf", 72, "72-aa", 0.6)]
        [InlineData("perf_text_cff.pdf", 150, "150-aa", 0.3)]
        [InlineData("perf_text_cff.pdf", 150, "150-noaa", 0.3)]
        [InlineData("perf_text_type1.pdf", 72, "72-aa", 0.8)]
        [InlineData("perf_text_type1.pdf", 150, "150-aa", 0.3)]
        [InlineData("perf_text_type1.pdf", 150, "150-noaa", 0.3)]
        [InlineData("mmtype1.pdf", 72, "72-aa", 0.3)]
        [InlineData("rotated.pdf", 150, "150-aa", 0.3)]
        public void HintedTextPagesMatchTheReference(string pdf, int dpi, string variant, double maxDifference)
        {
            double d = MeanDifference(pdf, dpi, variant);
            Assert.True(d <= maxDifference, pdf + " " + variant + " mean difference " + d);
        }
    }
}
