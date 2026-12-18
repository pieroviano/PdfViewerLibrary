// Tests of the FreeType 2.4.3 rasterizer port (smooth, monochrome, render glue): bit-exact agreement with the real C
// renderers on thousands of recorded results (hashes), full bitmaps of selected cases, hand-computed coverage values,
// bearings, error codes and the API contract. See FtRasterReferenceTests for the full-bitmap comparison against ref.exe.
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Raster;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType.Raster
{
    public class FtRasterTests
    {
        private static FtOutline Poly(int[][] pts, string tags, params int[] ends)
        {
            FtOutline o;
            FtOutline.FT_Outline_New(pts.Length, ends.Length, out o);
            for (int i = 0; i < pts.Length; i++)
            {
                o.Points[i] = new FtVector(pts[i][0], pts[i][1]);
                o.Tags[i] = (byte)(tags[i] == 'o' ? FtConst.CurveTagOn : tags[i] == 'c' ? FtConst.CurveTagConic : FtConst.CurveTagCubic);
            }
            for (int i = 0; i < ends.Length; i++) o.Contours[i] = (short)ends[i];
            return o;
        }

        private static FtOutline Rect(int x0, int y0, int x1, int y1)
        {
            return Poly(new[] { new[] { x0, y0 }, new[] { x0, y1 }, new[] { x1, y1 }, new[] { x1, y0 } }, "oooo", 3);
        }

        private static FtRenderedGlyph Render(FtOutline o, FtRenderMode mode)
        {
            FtRenderedGlyph g;
            Assert.Equal(0, FtRenderer.Render(o, mode, out g));
            return g;
        }

        // Row 0 of a bitmap is the top row (largest y).
        private static int Gray(FtBitmap b, int x, int row) { return b.Buffer[row * b.Pitch + x]; }
        private static int Bit(FtBitmap b, int x, int row) { return (b.Buffer[row * b.Pitch + (x >> 3)] >> (7 - (x & 7))) & 1; }

        // ---- committed reference data ----

        private static uint[] ReferenceHashes()
        {
            byte[] d = Convert.FromBase64String(FtRasterReference.Hashes);
            var h = new uint[d.Length / 4];
            for (int i = 0; i < h.Length; i++) h[i] = (uint)(d[4 * i] | (d[4 * i + 1] << 8) | (d[4 * i + 2] << 16) | (d[4 * i + 3] << 24));
            return h;
        }

        [Fact]
        public void EveryRecordedCaseMatchesTheRealFreeTypeRenderersBitForBit()
        {
            List<RasterCase> cases = RasterCases.All();
            uint[] expected = ReferenceHashes();
            Assert.Equal(FtRasterReference.CaseCount, cases.Count);
            Assert.Equal(cases.Count, expected.Length);

            int[] byMode = new int[5];
            int errors = 0, nonBlank = 0;
            var bad = new List<string>();
            for (int i = 0; i < cases.Count; i++)
            {
                FtRenderedGlyph g;
                int err = RasterCases.Render(cases[i], out g);
                byMode[(int)cases[i].Mode]++;
                if (err != 0) errors++;
                else if (Array.Exists(g.Bitmap.Buffer, v => v != 0)) nonBlank++;
                if (RasterCases.Hash(err, g) != expected[i] && bad.Count < 10) bad.Add(i + ":" + cases[i].Name);
            }
            Assert.True(bad.Count == 0, "differing cases: " + string.Join(", ", bad));

            // The case set must keep its breadth (corpus glyphs at many sizes in each mode).
            Assert.True(byMode[(int)FtRenderMode.Normal] > 2500, "gray cases " + byMode[0]);
            Assert.True(byMode[(int)FtRenderMode.Mono] > 2500, "mono cases " + byMode[2]);
            Assert.True(byMode[(int)FtRenderMode.Lcd] > 100 && byMode[(int)FtRenderMode.LcdV] > 100);
            Assert.True(nonBlank > 5900, "non-blank bitmaps " + nonBlank);
            Assert.True(errors > 100 && errors < 200, "error results " + errors);
        }

        [Fact]
        public void TheCaseSetCoversTrueTypeCffAndType1Glyphs()
        {
            List<string> names = RasterCases.CorpusFontSummary();
            Assert.True(names.FindAll(n => n.StartsWith("tt:")).Count >= 40);
            Assert.True(names.FindAll(n => n.StartsWith("cff:issue2833")).Count >= 5); // Type 1
            Assert.True(names.FindAll(n => n.StartsWith("cff:issue5070")).Count >= 10); // CFF
            Assert.True(names.Count >= 100);
        }

        private static void ParseDump(string s, out int[] head, out byte[] data)
        {
            string[] parts = s.Split(';');
            string[] h = parts[0].Split(',');
            head = new int[h.Length];
            for (int i = 0; i < h.Length; i++) head[i] = int.Parse(h[i]);
            data = new byte[parts[1].Length / 2];
            for (int i = 0; i < data.Length; i++) data[i] = Convert.ToByte(parts[1].Substring(2 * i, 2), 16);
        }

        [Fact]
        public void DumpedCasesProduceTheExactBitmapsOfTheRealRenderers()
        {
            int n = 0;
            foreach (RasterCase c in RasterCases.All())
            {
                if (!c.Dump) continue;
                int[] head;
                byte[] data;
                ParseDump(FtRasterReference.Dumps[c.Name.Substring(5)], out head, out data);
                FtRenderedGlyph g;
                int err = RasterCases.Render(c, out g);
                Assert.Equal(head[0], err);
                Assert.Equal(0, err);
                Assert.Equal(new[] { head[1], head[2], head[3], head[4], head[5], head[6] },
                    new[] { g.Left, g.Top, g.Bitmap.Width, g.Bitmap.Rows, g.Bitmap.Pitch, (int)g.Bitmap.PixelMode });
                Assert.Equal(data, g.Bitmap.Buffer);
                n++;
            }
            Assert.Equal(FtRasterReference.Dumps.Count, n);
            Assert.True(n >= 15);
        }

        [Fact]
        public void DropoutVariantsOfTheThinBarAreDistinctAsInTheRealRenderer()
        {
            // A 10/64 pixel high bar lies between scan line centres: only drop-out control makes it visible (horizontal pass).
            string def = FtRasterReference.Dumps["bar-mono-default"], smart = FtRasterReference.Dumps["bar-mono-smart"];
            string ignore = FtRasterReference.Dumps["bar-mono-ignore"], single = FtRasterReference.Dumps["bar-mono-single"];
            var seen = new HashSet<string> { def, smart, ignore, single, FtRasterReference.Dumps["bar-mono-stubs"], FtRasterReference.Dumps["bar-mono-smart-stubs"] };
            Assert.True(seen.Count >= 2, "the recorded drop-out variants are all identical");
            // Ignoring drop-outs (flag) or skipping the second pass leaves the bar out: an all-zero bitmap.
            int[] head;
            byte[] data;
            ParseDump(ignore, out head, out data);
            Assert.All(data, b => Assert.Equal(0, b));
            ParseDump(single, out head, out data);
            Assert.All(data, b => Assert.Equal(0, b));
            // Default drop-out control excludes stubs, so the bar disappears; smart drop-outs bring it back (rule 4 / stubs).
            ParseDump(def, out head, out data);
            Assert.All(data, b => Assert.Equal(0, b));
            ParseDump(smart, out head, out data);
            Assert.Equal(new byte[] { 0x7F, 0x80 }, data);
            ParseDump(FtRasterReference.Dumps["bar-mono-smart-stubs"], out head, out data);
            Assert.Equal(new byte[] { 0xFF, 0xC0 }, data);
        }

        // ---- hand-computed values ----

        [Fact]
        public void FullPixelSquareIsFullyCoveredInBothModes()
        {
            FtOutline sq = Rect(0, 0, 128, 128); // 2x2 pixels
            FtRenderedGlyph g = Render(sq, FtRenderMode.Normal);
            Assert.Equal(2, g.Bitmap.Width);
            Assert.Equal(2, g.Bitmap.Rows);
            Assert.Equal(2, g.Bitmap.Pitch); // the smooth renderer's pitch is the width (padded to 4 only for LCD)
            Assert.Equal(FtPixelMode.Gray, g.Bitmap.PixelMode);
            Assert.Equal(256, g.Bitmap.NumGrays);
            Assert.Equal(new byte[] { 255, 255, 255, 255 }, g.Bitmap.Buffer);
            Assert.Equal(0, g.Left);
            Assert.Equal(2, g.Top);

            FtRenderedGlyph m = Render(sq, FtRenderMode.Mono);
            Assert.Equal(FtPixelMode.Mono, m.Bitmap.PixelMode);
            Assert.Equal(2, m.Bitmap.Pitch); // ((width + 15) >> 4) << 1
            Assert.Equal(new byte[] { 0xC0, 0, 0xC0, 0 }, m.Bitmap.Buffer);
        }

        [Fact]
        public void PartialCoverageIsTheExactAreaInOneTwoHundredFiftySixths()
        {
            // A 16 x 64 (a quarter pixel wide) column: coverage 64; a 32 x 64 column: 128; a 48 x 64 one: 192.
            Assert.Equal(64, Gray(Render(Rect(0, 0, 16, 64), FtRenderMode.Normal).Bitmap, 0, 0));
            Assert.Equal(128, Gray(Render(Rect(0, 0, 32, 64), FtRenderMode.Normal).Bitmap, 0, 0));
            Assert.Equal(192, Gray(Render(Rect(0, 0, 48, 64), FtRenderMode.Normal).Bitmap, 0, 0));
            // Half a pixel in both directions: a quarter.
            Assert.Equal(64, Gray(Render(Rect(0, 0, 32, 32), FtRenderMode.Normal).Bitmap, 0, 0));
            // A right triangle (0,0)-(64,0)-(0,64) covers half of its pixel.
            FtOutline tri = Poly(new[] { new[] { 0, 0 }, new[] { 0, 64 }, new[] { 64, 0 } }, "ooo", 2);
            Assert.Equal(128, Gray(Render(tri, FtRenderMode.Normal).Bitmap, 0, 0));
        }

        [Fact]
        public void BearingsAndSizeComeFromThePixelAlignedControlBox()
        {
            // x 70..130 -> pixels 1..3 (floor 64, ceil 192); y -10..50 -> pixels -1..1.
            FtRenderedGlyph g = Render(Rect(70, -10, 130, 50), FtRenderMode.Normal);
            Assert.Equal(2, g.Bitmap.Width);
            Assert.Equal(2, g.Bitmap.Rows);
            Assert.Equal(1, g.Left);
            Assert.Equal(1, g.Top);

            // Negative x and a translation by the origin (26.6): the same shape moved by (+30, +70) -> x 100..160, y 60..120.
            FtRenderedGlyph o;
            Assert.Equal(0, FtRenderer.Render(Rect(70, -10, 130, 50), FtRenderMode.Normal, new FtVector(30, 70), out o));
            Assert.Equal(1, o.Left);
            Assert.Equal(2, o.Top);
            Assert.Equal(2, o.Bitmap.Width);
            Assert.Equal(2, o.Bitmap.Rows);

            FtRenderedGlyph neg = Render(Rect(-100, -200, -10, -70), FtRenderMode.Mono);
            Assert.Equal(-2, neg.Left);
            Assert.Equal(-1, neg.Top);
            Assert.Equal(2, neg.Bitmap.Width);
            Assert.Equal(3, neg.Bitmap.Rows);
        }

        [Fact]
        public void EmptyOutlineGivesAnEmptyBitmap()
        {
            FtOutline empty = new FtOutline();
            foreach (FtRenderMode m in new[] { FtRenderMode.Normal, FtRenderMode.Mono, FtRenderMode.Lcd, FtRenderMode.LcdV })
            {
                FtRenderedGlyph g = Render(empty, m);
                Assert.Equal(0, g.Bitmap.Width);
                Assert.Equal(0, g.Bitmap.Rows);
                Assert.Empty(g.Bitmap.Buffer);
                Assert.Equal(0, g.Left);
                Assert.Equal(0, g.Top);
            }
        }

        [Fact]
        public void LightModeIsNormalAndLcdModesReplicateWithoutFiltering()
        {
            FtOutline o = Poly(new[] { new[] { 5, 3 }, new[] { 330, 700 }, new[] { 701, 51 } }, "ooo", 2);
            FtRenderedGlyph normal = Render(o, FtRenderMode.Normal);
            FtRenderedGlyph light = Render(o, FtRenderMode.Light);
            Assert.Equal(normal.Bitmap.Buffer, light.Bitmap.Buffer);
            Assert.Equal(FtPixelMode.Gray, light.Bitmap.PixelMode);

            FtRenderedGlyph lcd = Render(o, FtRenderMode.Lcd);
            Assert.Equal(FtPixelMode.Lcd, lcd.Bitmap.PixelMode);
            Assert.Equal(normal.Bitmap.Width * 3, lcd.Bitmap.Width);
            Assert.Equal(normal.Bitmap.Rows, lcd.Bitmap.Rows);
            Assert.Equal((lcd.Bitmap.Width + 3) & ~3, lcd.Bitmap.Pitch);
            Assert.Equal(normal.Left, lcd.Left);
            for (int r = 0; r < normal.Bitmap.Rows; r++)
                for (int x = 0; x < normal.Bitmap.Width; x++)
                    for (int k = 0; k < 3; k++) Assert.Equal(Gray(normal.Bitmap, x, r), Gray(lcd.Bitmap, 3 * x + k, r));

            FtRenderedGlyph lcdv = Render(o, FtRenderMode.LcdV);
            Assert.Equal(FtPixelMode.LcdV, lcdv.Bitmap.PixelMode);
            Assert.Equal(normal.Bitmap.Rows * 3, lcdv.Bitmap.Rows);
            Assert.Equal(normal.Bitmap.Width, lcdv.Bitmap.Width);
            Assert.Equal(normal.Top, lcdv.Top);
            for (int r = 0; r < normal.Bitmap.Rows; r++)
                for (int x = 0; x < normal.Bitmap.Width; x++)
                    for (int k = 0; k < 3; k++) Assert.Equal(Gray(normal.Bitmap, x, r), Gray(lcdv.Bitmap, x, 3 * r + k));
        }

        [Fact]
        public void EvenOddFillRemovesTheOverlap()
        {
            // Two overlapping 2 x 2 pixel squares with the same orientation: non-zero fill covers the overlap, even-odd does not.
            FtOutline o = Poly(new[] { new[] { 0, 0 }, new[] { 0, 128 }, new[] { 128, 128 }, new[] { 128, 0 }, new[] { 64, 64 }, new[] { 64, 192 }, new[] { 192, 192 }, new[] { 192, 64 } }, "oooooooo", 3, 7);
            FtRenderedGlyph nz = Render(o, FtRenderMode.Normal);
            FtOutline eo = o.Clone();
            eo.Flags |= FtConst.OutlineEvenOddFill;
            FtRenderedGlyph even = Render(eo, FtRenderMode.Normal);
            Assert.Equal(3, nz.Bitmap.Width);
            // Pixel (1,1) of the bottom-up grid is the full overlap: row 1 from the top of 3 rows.
            Assert.Equal(255, Gray(nz.Bitmap, 1, 1));
            Assert.Equal(0, Gray(even.Bitmap, 1, 1));
            Assert.Equal(255, Gray(even.Bitmap, 0, 2)); // the non-overlapping lower left pixel stays
        }

        [Fact]
        public void OutlineIsNotModifiedByRendering()
        {
            FtOutline o = Poly(new[] { new[] { 5, 3 }, new[] { 330, 700 }, new[] { 701, 51 } }, "ooo", 2);
            FtOutline before = o.Clone();
            foreach (FtRenderMode m in new[] { FtRenderMode.Normal, FtRenderMode.Mono, FtRenderMode.Lcd, FtRenderMode.LcdV })
            {
                FtRenderedGlyph g;
                FtRenderer.Render(o, m, new FtVector(17, -9), out g);
                Assert.Equal(before.Points, o.Points);
                Assert.Equal(before.Tags, o.Tags);
            }
        }

        [Fact]
        public void InvalidOutlinesReturnTheErrorCodesOfTheC()
        {
            // The real renderers answer 1 (the generic FAILURE of the raster loops) when decomposition fails.
            FtOutline cubicStart = Poly(new[] { new[] { 0, 0 }, new[] { 64, 64 }, new[] { 128, 0 } }, "doo", 2);
            FtRenderedGlyph g;
            Assert.Equal(1, FtRenderer.Render(cubicStart, FtRenderMode.Normal, out g));
            Assert.Null(g);
            Assert.Equal(1, FtRenderer.Render(cubicStart, FtRenderMode.Mono, out g));
            Assert.Equal(FtErr.Invalid_Argument, FtRenderer.Render(null, FtRenderMode.Normal, out g));
            Assert.Equal(FtErr.Unimplemented_Feature, FtRenderer.Render(Rect(0, 0, 64, 64), (FtRenderMode)9, out g));

            // A contour table that does not end at the last point is rejected by both rasterizers.
            FtOutline broken = Rect(0, 0, 64, 64);
            broken.Contours[0] = 2;
            Assert.Equal(FtErr.Invalid_Outline, FtRenderer.Render(broken, FtRenderMode.Normal, out g));
            Assert.Equal(FtErr.Invalid_Outline, FtRenderer.Render(broken, FtRenderMode.Mono, out g));
        }

        [Fact]
        public void GlyphsTooLargeForTheSmoothRasterAreRejected()
        {
            // Width or height above 0x7FFF pixels is refused with Raster_Overflow like ft_smooth_render_generic.
            FtRenderedGlyph g;
            Assert.Equal(FtErr.Raster_Overflow, FtRenderer.Render(Rect(0, 0, 64 * 40000, 64), FtRenderMode.Normal, out g));
            Assert.Equal(FtErr.Raster_Overflow, FtRenderer.Render(Rect(0, 0, 64, 64 * 40000), FtRenderMode.Normal, out g));
            Assert.Equal(FtErr.Raster_Overflow, FtRenderer.Render(Rect(0, 0, 64 * 11000, 64), FtRenderMode.Lcd, out g)); // 3 x 11000 > 0x7FFF
        }

        // ---- lower level API ----

        [Fact]
        public void DirectSpansEqualTheBitmapOfTheTargetMode()
        {
            FtOutline o = Poly(new[] { new[] { 5, 3 }, new[] { 330, 700 }, new[] { 701, 51 } }, "ooo", 2);
            FtRenderedGlyph g = Render(o, FtRenderMode.Normal);
            // The outline must be pixel-aligned for a direct comparison: translate like the glue does.
            FtBBox cbox;
            FtOutlineOps.FT_Outline_Get_CBox(o, out cbox);
            FtOutline t = o.Clone();
            FtOutlineOps.FT_Outline_Translate(t, -FtConst.PixFloor(cbox.XMin), -FtConst.PixFloor(cbox.YMin));
            var rows = new Dictionary<int, byte[]>();
            int w = g.Bitmap.Width, h = g.Bitmap.Rows;
            for (int y = 0; y < h; y++) rows[y] = new byte[w];
            int err = FtGraysRaster.Render(t, null, FtRasterFlag.Aa | FtRasterFlag.Direct | FtRasterFlag.Clip,
                (y, count, spans) =>
                {
                    for (int i = 0; i < count; i++)
                        for (int x = 0; x < spans[i].Len; x++) rows[y][spans[i].X + x] = spans[i].Coverage;
                }, new FtBBox { XMin = 0, YMin = 0, XMax = w, YMax = h });
            Assert.Equal(0, err);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    Assert.Equal(Gray(g.Bitmap, x, h - 1 - y), rows[y][x]);
        }

        [Fact]
        public void GetBitmapRendersIntoACallerBitmapLikeFtOutlineGetBitmap()
        {
            FtOutline o = Rect(0, 0, 192, 64);
            var gray = new FtBitmap { Width = 3, Rows = 1, Pitch = 4, PixelMode = FtPixelMode.Gray, NumGrays = 256, Buffer = new byte[4] };
            Assert.Equal(0, FtRenderer.FT_Outline_Get_Bitmap(o, gray));
            Assert.Equal(new byte[] { 255, 255, 255, 0 }, gray.Buffer);

            var mono = new FtBitmap { Width = 3, Rows = 1, Pitch = 2, PixelMode = FtPixelMode.Mono, Buffer = new byte[2] };
            Assert.Equal(0, FtRenderer.FT_Outline_Get_Bitmap(o, mono));
            Assert.Equal(new byte[] { 0xE0, 0 }, mono.Buffer);

            // The mono rasterizer refuses anti-aliasing and direct mode; the smooth one needs the AA flag.
            Assert.Equal(FtErr.Cannot_Render_Glyph, FtBlackRaster.Render(o, mono, FtRasterFlag.Aa));
            Assert.Equal(FtErr.Cannot_Render_Glyph, FtBlackRaster.Render(o, mono, FtRasterFlag.Direct));
            Assert.Equal(FtErr.Cannot_Render_Glyph, FtGraysRaster.Render(o, gray, FtRasterFlag.Default, null, default(FtBBox)));
            Assert.Equal(FtErr.Invalid_Argument, FtGraysRaster.Render(o, null, FtRasterFlag.Aa, null, default(FtBBox)));
        }

        [Fact]
        public void LargeOutlinesThatOverflowTheCellPoolStillRenderCompletely()
        {
            // 300 x 300 pixel ring with many segments: needs band splitting; the area must stay exactly computed.
            var pts = new List<int[]>();
            var tags = new StringBuilder();
            const int n = 400;
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                double r = 64 * 140 * (1 + 0.1 * Math.Sin(7 * a));
                pts.Add(new[] { (int)(64 * 150 + r * Math.Cos(a)), (int)(64 * 150 + r * Math.Sin(a)) });
                tags.Append('o');
            }
            FtOutline o = Poly(pts.ToArray(), tags.ToString(), n - 1);
            FtRenderedGlyph g = Render(o, FtRenderMode.Normal);
            Assert.True(g.Bitmap.Rows > 250);
            long sum = 0;
            foreach (byte b in g.Bitmap.Buffer) sum += b;
            // Area of the polygon in pixels, +-1% against the coverage sum / 255.
            double area = 0;
            for (int i = 0; i < n; i++)
            {
                int[] p = pts[i], q = pts[(i + 1) % n];
                area += (double)p[0] * q[1] - (double)q[0] * p[1];
            }
            area = Math.Abs(area) / 2 / 4096.0;
            Assert.InRange(sum / 255.0, area * 0.99, area * 1.01);
        }
    }
}
