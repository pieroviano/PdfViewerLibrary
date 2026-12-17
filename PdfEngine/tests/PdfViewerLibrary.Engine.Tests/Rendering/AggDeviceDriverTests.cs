// New tests for the AGG device driver, blend modes, image stretch and transform.
// The expected values follow from the geometry and from the blend formulas of the PDF specification
// (the integer forms used by PDFium's blend.cpp).
using System;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    internal static class Px
    {
        public static DibBitmap Bgra(int w, int h, uint fill)
        {
            DibBitmap b = new DibBitmap();
            Assert.True(b.Create(w, h, FxDibFormat.Bgra));
            b.Clear(fill);
            return b;
        }

        public static uint Get(DibBase b, int x, int y)
        {
            int o;
            byte[] s = b.GetScanline(y, out o);
            int bpp = b.Bpp / 8;
            int p = o + x * bpp;
            uint a = bpp == 4 ? s[p + 3] : 255u;
            return (a << 24) | ((uint)s[p + 2] << 16) | ((uint)s[p + 1] << 8) | s[p];
        }

        public static void Set(DibBitmap b, int x, int y, uint argb)
        {
            int o;
            byte[] s = b.GetScanline(y, out o);
            FxDib.SetDib(s, o + x * 4, argb);
        }

        public static CfxPath Rect(float l, float t, float r, float b)
        {
            CfxPath p = new CfxPath();
            p.AppendRect(l, t, r, b);
            return p;
        }

        public static CfxPath Line(float x1, float y1, float x2, float y2)
        {
            CfxPath p = new CfxPath();
            p.AppendLine(new CfxPointF(x1, y1), new CfxPointF(x2, y2));
            return p;
        }
    }

    public class AggDrawPathTests
    {
        private const uint Red = 0xFFFF0000;
        private const uint Blue = 0xFF0000FF;

        [Fact]
        public void FilledRectCoversExactlyItsPixels()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            drv.DrawPath(Px.Rect(10, 10, 30, 30), null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 40; x++)
                {
                    bool inside = x >= 10 && x < 30 && y >= 10 && y < 30;
                    Assert.Equal(inside ? Red : 0u, Px.Get(bmp, x, y));
                }
            }
        }

        [Fact]
        public void FractionalEdgeGivesPartialCoverageWhenAntialiased()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            drv.DrawPath(Px.Rect(10.25f, 10, 30, 30), null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            // Pixel 10 is covered for 75 percent: AGG's 8-bit coverage is 192.
            Assert.Equal(0xC0FF0000u, Px.Get(bmp, 10, 20));
            Assert.Equal(Red, Px.Get(bmp, 11, 20));
            Assert.Equal(0u, Px.Get(bmp, 9, 20));
        }

        [Fact]
        public void AliasedPathThresholdsTheCoverage()
        {
            CfxFillRenderOptions aliased = CfxFillRenderOptions.WindingOptions();
            aliased.AliasedPath = true;
            // 75 percent coverage -> fully on; 25 percent coverage -> off.
            DibBitmap on = Px.Bgra(40, 40, 0);
            new AggDeviceDriver(on).DrawPath(Px.Rect(10.25f, 10, 30, 30), null, null, Red, 0, false, aliased);
            Assert.Equal(Red, Px.Get(on, 10, 20));
            DibBitmap off = Px.Bgra(40, 40, 0);
            new AggDeviceDriver(off).DrawPath(Px.Rect(10.75f, 10, 30, 30), null, null, Red, 0, false, aliased);
            Assert.Equal(0u, Px.Get(off, 10, 20));
            Assert.Equal(Red, Px.Get(off, 11, 20));
        }

        [Fact]
        public void AntialiasedEdgeIsPartialWhereAliasedIsOff()
        {
            DibBitmap aa = Px.Bgra(40, 40, 0);
            new AggDeviceDriver(aa).DrawPath(Px.Rect(10.75f, 10, 30, 30), null, null, Red, 0, false,
                                             CfxFillRenderOptions.WindingOptions());
            uint edge = Px.Get(aa, 10, 20);
            Assert.NotEqual(0u, edge);
            Assert.NotEqual(Red, edge);
            Assert.Equal(0x40u, edge >> 24); // 25 percent of 255
        }

        [Fact]
        public void EvenOddLeavesTheInnerRectangleEmpty()
        {
            CfxPath p = Px.Rect(5, 5, 35, 35);
            p.Append(Px.Rect(15, 15, 25, 25), null);
            DibBitmap eo = Px.Bgra(40, 40, 0);
            new AggDeviceDriver(eo).DrawPath(p, null, null, Red, 0, false, CfxFillRenderOptions.EvenOddOptions());
            Assert.Equal(Red, Px.Get(eo, 8, 8));
            Assert.Equal(0u, Px.Get(eo, 20, 20));
            DibBitmap nz = Px.Bgra(40, 40, 0);
            new AggDeviceDriver(nz).DrawPath(p, null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            // Both rectangles have the same orientation, so the winding rule fills the middle too.
            Assert.Equal(Red, Px.Get(nz, 20, 20));
        }

        [Fact]
        public void StrokedHorizontalLineWithButtCaps()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 4;
            drv.DrawPath(Px.Line(10, 20, 30, 20), null, gs, 0, Blue, false, CfxFillRenderOptions.WindingOptions());
            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 40; x++)
                {
                    bool inside = x >= 10 && x < 30 && y >= 18 && y < 22;
                    Assert.Equal(inside ? Blue : 0u, Px.Get(bmp, x, y));
                }
            }
        }

        [Fact]
        public void SquareCapsExtendTheLineByHalfTheWidth()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 4;
            gs.LineCap = CfxLineCap.Square;
            new AggDeviceDriver(bmp).DrawPath(Px.Line(10, 20, 30, 20), null, gs, 0, Blue, false,
                                              CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Blue, Px.Get(bmp, 8, 20));
            Assert.Equal(Blue, Px.Get(bmp, 31, 19));
            Assert.Equal(0u, Px.Get(bmp, 7, 20));
            Assert.Equal(0u, Px.Get(bmp, 32, 20));
        }

        [Fact]
        public void DashedLineAlternatesOnAndOff()
        {
            DibBitmap bmp = Px.Bgra(60, 20, 0);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 2;
            gs.DashArray = new[] { 10.0f, 10.0f };
            new AggDeviceDriver(bmp).DrawPath(Px.Line(0, 10, 60, 10), null, gs, 0, Blue, false,
                                              CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Blue, Px.Get(bmp, 5, 10));
            Assert.Equal(0u, Px.Get(bmp, 15, 10));
            Assert.Equal(Blue, Px.Get(bmp, 25, 10));
            Assert.Equal(0u, Px.Get(bmp, 35, 10));
            Assert.Equal(Blue, Px.Get(bmp, 45, 10));
        }

        [Fact]
        public void StrokeUsesTheObjectToDeviceMatrix()
        {
            DibBitmap bmp = Px.Bgra(60, 60, 0);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 1;
            // Scale 4: the 1 unit wide line becomes 4 device pixels wide.
            CfxMatrix m = new CfxMatrix(4, 0, 0, 4, 0, 0);
            new AggDeviceDriver(bmp).DrawPath(Px.Line(2, 5, 12, 5), m, gs, 0, Blue, false,
                                              CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Blue, Px.Get(bmp, 20, 18));
            Assert.Equal(Blue, Px.Get(bmp, 20, 21));
            Assert.Equal(0u, Px.Get(bmp, 20, 17));
            Assert.Equal(0u, Px.Get(bmp, 20, 22));
            Assert.Equal(0u, Px.Get(bmp, 7, 20));
        }

        [Fact]
        public void FillAndStrokeTogether()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 2;
            new AggDeviceDriver(bmp).DrawPath(Px.Rect(10, 10, 30, 30), null, gs, Red, Blue, false,
                                              CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Red, Px.Get(bmp, 20, 20));
            Assert.Equal(Blue, Px.Get(bmp, 20, 10));  // the stroke straddles the edge: rows 9 and 10
            Assert.Equal(Blue, Px.Get(bmp, 20, 9));
            Assert.Equal(0u, Px.Get(bmp, 20, 8));
        }

        [Fact]
        public void SemiTransparentFillBlendsOverAnOpaqueBackground()
        {
            DibBitmap bmp = Px.Bgra(10, 10, 0xFFFFFFFF);
            new AggDeviceDriver(bmp).DrawPath(Px.Rect(0, 0, 10, 10), null, null, 0x80000000, 0, false,
                                              CfxFillRenderOptions.WindingOptions());
            // dest_alpha = 255 + 128 - 255*128/255 = 255; ratio = 128*255/255 = 128;
            // AlphaMerge(255, 0, 128) = 255 * 127 / 255 = 127.
            Assert.Equal(0xFF7F7F7Fu, Px.Get(bmp, 5, 5));
        }

        [Fact]
        public void RectangularClipRestrictsTheFill()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            drv.SetClipPathFill(Px.Rect(10, 10, 20, 20), null, CfxFillRenderOptions.WindingOptions());
            Assert.Equal(new FxRect(10, 10, 20, 20), drv.GetClipBox());
            drv.DrawPath(Px.Rect(0, 0, 40, 40), null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 40; x++)
                {
                    bool inside = x >= 10 && x < 20 && y >= 10 && y < 20;
                    Assert.Equal(inside ? Red : 0u, Px.Get(bmp, x, y));
                }
            }
        }

        [Fact]
        public void TriangleClipMasksTheFill()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            CfxPath tri = new CfxPath();
            tri.AppendPoint(new CfxPointF(0, 0), CfxPointType.Move);
            tri.AppendPoint(new CfxPointF(40, 0), CfxPointType.Line);
            tri.AppendPointAndClose(new CfxPointF(0, 40), CfxPointType.Line);
            drv.SetClipPathFill(tri, null, CfxFillRenderOptions.WindingOptions());
            drv.DrawPath(Px.Rect(0, 0, 40, 40), null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Red, Px.Get(bmp, 5, 5));
            Assert.Equal(Red, Px.Get(bmp, 30, 3));
            Assert.Equal(Red, Px.Get(bmp, 10, 20));
            Assert.Equal(0u, Px.Get(bmp, 35, 35));
            Assert.Equal(0u, Px.Get(bmp, 30, 30));
            Assert.Equal(0u, Px.Get(bmp, 25, 25));
        }

        [Fact]
        public void StrokeClip()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = 6;
            drv.SetClipPathStroke(Px.Line(0, 20, 40, 20), null, gs);
            drv.DrawPath(Px.Rect(0, 0, 40, 40), null, null, Red, 0, false, CfxFillRenderOptions.WindingOptions());
            Assert.Equal(Red, Px.Get(bmp, 20, 17));
            Assert.Equal(Red, Px.Get(bmp, 20, 22));
            Assert.Equal(0u, Px.Get(bmp, 20, 16));
            Assert.Equal(0u, Px.Get(bmp, 20, 23));
        }

        [Fact]
        public void SaveAndRestoreStateRestoresTheClip()
        {
            DibBitmap bmp = Px.Bgra(40, 40, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            drv.SaveState();
            drv.SetClipPathFill(Px.Rect(0, 0, 10, 10), null, CfxFillRenderOptions.WindingOptions());
            Assert.Equal(new FxRect(0, 0, 10, 10), drv.GetClipBox());
            drv.RestoreState(false);
            Assert.Equal(new FxRect(0, 0, 40, 40), drv.GetClipBox());
        }

        [Fact]
        public void FillRectHonoursTheClipBox()
        {
            DibBitmap bmp = Px.Bgra(20, 20, 0);
            AggDeviceDriver drv = new AggDeviceDriver(bmp);
            drv.SetClipPathFill(Px.Rect(5, 5, 15, 15), null, CfxFillRenderOptions.WindingOptions());
            drv.FillRect(new FxRect(0, 0, 10, 10), Red);
            Assert.Equal(Red, Px.Get(bmp, 5, 5));
            Assert.Equal(Red, Px.Get(bmp, 9, 9));
            Assert.Equal(0u, Px.Get(bmp, 4, 4));
            Assert.Equal(0u, Px.Get(bmp, 10, 10));
        }

        [Fact]
        public void DrawsOnAMaskDevice()
        {
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(20, 20, FxDibFormat.Mask8bpp));
            new AggDeviceDriver(mask).DrawPath(Px.Rect(5, 5, 15, 15), null, null, 0xFF000000, 0, false,
                                               CfxFillRenderOptions.WindingOptions());
            int o;
            byte[] s = mask.GetScanline(10, out o);
            Assert.Equal(255, s[o + 10]);
            Assert.Equal(0, s[o + 4]);
            Assert.Equal(0, s[o + 15]);
        }

        [Fact]
        public void RgbByteOrderStoresRedFirst()
        {
            DibBitmap bmp = Px.Bgra(10, 10, 0);
            new AggDeviceDriver(bmp, true, null).DrawPath(Px.Rect(0, 0, 10, 10), null, null, 0xFF112233, 0, false,
                                                          CfxFillRenderOptions.WindingOptions());
            byte[] b = bmp.GetBuffer();
            Assert.Equal(new byte[] { 0x11, 0x22, 0x33, 0xFF }, new[] { b[0], b[1], b[2], b[3] });
        }

        [Fact]
        public void BgrDevice()
        {
            DibBitmap bmp = new DibBitmap();
            Assert.True(bmp.Create(10, 10, FxDibFormat.Bgr));
            new AggDeviceDriver(bmp).DrawPath(Px.Rect(2, 2, 8, 8), null, null, 0xFF112233, 0, false,
                                              CfxFillRenderOptions.WindingOptions());
            Assert.Equal(0xFF112233u, Px.Get(bmp, 4, 4));
            Assert.Equal(0xFF000000u, Px.Get(bmp, 0, 0));
        }
    }

    public class BlendModeCompositeTests
    {
        // The separable formulas of the PDF specification in PDFium's integer form.
        private static int Expected(BlendMode mode, int back, int src)
        {
            switch (mode)
            {
                case BlendMode.Normal: return src;
                case BlendMode.Multiply: return src * back / 255;
                case BlendMode.Screen: return src + back - src * back / 255;
                case BlendMode.Overlay: return Expected(BlendMode.HardLight, src, back);
                case BlendMode.Darken: return Math.Min(src, back);
                case BlendMode.Lighten: return Math.Max(src, back);
                case BlendMode.ColorDodge:
                    return src == 255 ? src : Math.Min(back * 255 / (255 - src), 255);
                case BlendMode.ColorBurn:
                    return src == 0 ? src : 255 - Math.Min((255 - back) * 255 / src, 255);
                case BlendMode.HardLight:
                    return src < 128 ? src * back * 2 / 255 : Expected(BlendMode.Screen, back, 2 * src - 255);
                case BlendMode.Difference: return Math.Abs(back - src);
                case BlendMode.Exclusion: return back + src - 2 * back * src / 255;
            }
            throw new ArgumentException();
        }

        private static readonly BlendMode[] Separable =
        {
            BlendMode.Normal, BlendMode.Multiply, BlendMode.Screen, BlendMode.Overlay, BlendMode.Darken,
            BlendMode.Lighten, BlendMode.ColorDodge, BlendMode.ColorBurn, BlendMode.HardLight, BlendMode.Difference,
            BlendMode.Exclusion,
        };

        private static readonly uint[][] Pairs =
        {
            new[] { 0xFF204080u, 0xFF80C020u },
            new[] { 0xFFFF0000u, 0xFF00FF00u },
            new[] { 0xFF101010u, 0xFFF0F0F0u },
            new[] { 0xFF7F7F7Fu, 0xFF808080u },
        };

        [Fact]
        public void SeparableModesMatchTheFormulasOnOpaqueColours()
        {
            foreach (BlendMode mode in Separable)
            {
                foreach (uint[] pair in Pairs)
                {
                    DibBitmap dest = Px.Bgra(2, 2, pair[0]);
                    DibBitmap src = Px.Bgra(2, 2, pair[1]);
                    AggDeviceDriver drv = new AggDeviceDriver(dest);
                    drv.SetDIBits(src, 0, new FxRect(0, 0, 2, 2), 0, 0, mode);
                    uint got = Px.Get(dest, 1, 1);
                    int r = Expected(mode, FxDib.ArgbR(pair[0]), FxDib.ArgbR(pair[1]));
                    int g = Expected(mode, FxDib.ArgbG(pair[0]), FxDib.ArgbG(pair[1]));
                    int b = Expected(mode, FxDib.ArgbB(pair[0]), FxDib.ArgbB(pair[1]));
                    uint want = 0xFF000000u | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
                    Assert.True(want == got, mode + " " + pair[0].ToString("X8") + " under " + pair[1].ToString("X8") +
                                " expected " + want.ToString("X8") + " got " + got.ToString("X8"));
                }
            }
        }

        [Fact]
        public void SoftLightMatchesTheFormula()
        {
            // src >= 128: back + (2*src - 255) * (sqrt(back) - back) / 255, sqrt on the 0..255 scale.
            int back = 64, src = 200;
            int sqrt = (int)Math.Round(Math.Sqrt(back / 255.0) * 255.0);
            int expected = back + (2 * src - 255) * (sqrt - back) / 255;
            Assert.Equal(expected, FxBlend.Blend(BlendMode.SoftLight, back, src));
            // src < 128: back - (255 - 2*src) * back * (255 - back) / 255 / 255.
            src = 50;
            expected = back - (255 - 2 * src) * back * (255 - back) / 255 / 255;
            Assert.Equal(expected, FxBlend.Blend(BlendMode.SoftLight, back, src));
        }

        [Fact]
        public void LuminosityOfAGrayBackdropIsTheSourceLuminance()
        {
            DibBitmap dest = Px.Bgra(1, 1, 0xFF646464);
            DibBitmap src = Px.Bgra(1, 1, 0xFFC86432); // (200, 100, 50)
            new AggDeviceDriver(dest).SetDIBits(src, 0, new FxRect(0, 0, 1, 1), 0, 0, BlendMode.Luminosity);
            int lum = (200 * 30 + 100 * 59 + 50 * 11) / 100; // 124
            Assert.Equal(0xFF000000u | (uint)(lum << 16) | (uint)(lum << 8) | (uint)lum, Px.Get(dest, 0, 0));
        }

        [Fact]
        public void ColorModeKeepsTheBackdropLuminance()
        {
            DibBitmap dest = Px.Bgra(1, 1, 0xFF646464); // gray 100
            DibBitmap src = Px.Bgra(1, 1, 0xFFC86432);  // (200, 100, 50), luminance 124
            new AggDeviceDriver(dest).SetDIBits(src, 0, new FxRect(0, 0, 1, 1), 0, 0, BlendMode.Color);
            // SetLum(src, 100): every channel moves by 100 - 124 = -24.
            Assert.Equal(0xFFB04C1Au, Px.Get(dest, 0, 0));
        }

        [Fact]
        public void HueAndSaturationOfAGrayBackdropLeaveItGray()
        {
            foreach (BlendMode mode in new[] { BlendMode.Hue, BlendMode.Saturation })
            {
                DibBitmap dest = Px.Bgra(1, 1, 0xFF646464);
                DibBitmap src = Px.Bgra(1, 1, 0xFFC86432);
                new AggDeviceDriver(dest).SetDIBits(src, 0, new FxRect(0, 0, 1, 1), 0, 0, mode);
                Assert.Equal(0xFF646464u, Px.Get(dest, 0, 0));
            }
        }

        [Fact]
        public void MultiplyByWhiteLeavesTheBackdropWhateverTheAlpha()
        {
            DibBitmap dest = Px.Bgra(1, 1, 0xFF808080);
            DibBitmap src = Px.Bgra(1, 1, 0x80FFFFFF);
            new AggDeviceDriver(dest).SetDIBits(src, 0, new FxRect(0, 0, 1, 1), 0, 0, BlendMode.Multiply);
            Assert.Equal(0xFF808080u, Px.Get(dest, 0, 0));
        }
    }

    public class ImageStretchAndTransformTests
    {
        private const uint A = 0xFFFF0000, B = 0xFF00FF00, C = 0xFF0000FF, D = 0xFFFFFF00;

        // Without NoSmoothing PDFium interpolates bilinearly when it enlarges a small image.
        private static FxDibResampleOptions NearestOptions
        {
            get { FxDibResampleOptions o = new FxDibResampleOptions(); o.NoSmoothing = true; return o; }
        }

        // The bilinear transform computes (c * (255 - r) + c2 * r) >> 8 per axis, so a flat colour loses
        // c / 256 per pass: c -> c * 255 >> 8 twice.
        private static uint TwoPasses(uint argb)
        {
            uint r = 0;
            for (int shift = 0; shift <= 24; shift += 8)
            {
                uint c = (argb >> shift) & 0xFF;
                c = (c * 255) >> 8;
                c = (c * 255) >> 8;
                r |= c << shift;
            }
            return r;
        }

        private static DibBitmap Source2x2()
        {
            DibBitmap s = Px.Bgra(2, 2, 0);
            Px.Set(s, 0, 0, A);
            Px.Set(s, 1, 0, B);
            Px.Set(s, 0, 1, C);
            Px.Set(s, 1, 1, D);
            return s;
        }

        [Fact]
        public void StretchDIBitsUpscalesWithoutSmoothingToBlocks()
        {
            DibBitmap dest = Px.Bgra(6, 6, 0);
            AggDeviceDriver drv = new AggDeviceDriver(dest);
            drv.StretchDIBits(Source2x2(), 0, 1, 1, 4, 4, new FxRect(0, 0, 6, 6), NearestOptions, BlendMode.Normal);
            uint[,] expected = { { A, A, B, B }, { A, A, B, B }, { C, C, D, D }, { C, C, D, D } };
            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    Assert.Equal(expected[y, x], Px.Get(dest, x + 1, y + 1));
                }
            }
            Assert.Equal(0u, Px.Get(dest, 0, 0));
            Assert.Equal(0u, Px.Get(dest, 5, 5));
        }

        [Fact]
        public void StretchDIBitsInterpolatesBilinearlyByDefault()
        {
            DibBitmap dest = Px.Bgra(4, 4, 0);
            new AggDeviceDriver(dest).StretchDIBits(Source2x2(), 0, 0, 0, 4, 4, new FxRect(0, 0, 4, 4),
                                                    new FxDibResampleOptions(), BlendMode.Normal);
            // Destination column 0 samples source column 0 only; column 1 samples at 0.75, i.e.
            // 0.75 * A + 0.25 * B = (191, 63, 0) after the fixed-point truncation; columns 2 and 3 mirror them.
            Assert.Equal(A, Px.Get(dest, 0, 0));
            Assert.Equal(0xFFBF3F00u, Px.Get(dest, 1, 0));
            Assert.Equal(0xFF3FBF00u, Px.Get(dest, 2, 0));
            Assert.Equal(B, Px.Get(dest, 3, 0));
        }

        [Fact]
        public void StretchDIBitsAtSourceSizeCopiesPixels()
        {
            DibBitmap dest = Px.Bgra(4, 4, 0);
            new AggDeviceDriver(dest).StretchDIBits(Source2x2(), 0, 1, 1, 2, 2, new FxRect(0, 0, 4, 4),
                                                    NearestOptions, BlendMode.Normal);
            Assert.Equal(A, Px.Get(dest, 1, 1));
            Assert.Equal(B, Px.Get(dest, 2, 1));
            Assert.Equal(C, Px.Get(dest, 1, 2));
            Assert.Equal(D, Px.Get(dest, 2, 2));
        }

        [Fact]
        public void StretchDIBitsHonoursTheClipRect()
        {
            DibBitmap dest = Px.Bgra(6, 6, 0);
            new AggDeviceDriver(dest).StretchDIBits(Source2x2(), 0, 1, 1, 4, 4, new FxRect(2, 2, 4, 4),
                                                    NearestOptions, BlendMode.Normal);
            Assert.Equal(A, Px.Get(dest, 2, 2));
            Assert.Equal(B, Px.Get(dest, 3, 2));
            Assert.Equal(0u, Px.Get(dest, 1, 1));
            Assert.Equal(0u, Px.Get(dest, 4, 4));
        }

        [Fact]
        public void ImageRendererWithAnUprightMatrix()
        {
            DibBitmap dest = Px.Bgra(6, 6, 0);
            AggDeviceDriver drv = new AggDeviceDriver(dest);
            // Unit square -> device rectangle (1,1)-(5,5), y flipped as image space is y-up.
            CfxMatrix m = new CfxMatrix(4, 0, 0, -4, 1, 5);
            AggImageRenderer r = drv.StartDIBits(Source2x2(), 1.0f, 0, m, NearestOptions, BlendMode.Normal);
            Assert.False(drv.ContinueDIBits(r));
            Assert.Equal(A, Px.Get(dest, 1, 1));
            Assert.Equal(A, Px.Get(dest, 2, 2));
            Assert.Equal(B, Px.Get(dest, 3, 1));
            Assert.Equal(C, Px.Get(dest, 1, 3));
            Assert.Equal(D, Px.Get(dest, 4, 4));
            Assert.Equal(0u, Px.Get(dest, 0, 0));
        }

        [Fact]
        public void ImageRendererAppliesTheAlpha()
        {
            DibBitmap dest = Px.Bgra(4, 4, 0xFFFFFFFF);
            DibBitmap src = Px.Bgra(1, 1, 0xFF000000);
            AggDeviceDriver drv = new AggDeviceDriver(dest);
            CfxMatrix m = new CfxMatrix(4, 0, 0, -4, 0, 4);
            drv.ContinueDIBits(drv.StartDIBits(src, 0.5f, 0, m, new FxDibResampleOptions(), BlendMode.Normal));
            uint px = Px.Get(dest, 2, 2);
            Assert.Equal(0xFFu, px >> 24);
            Assert.InRange((int)(px & 0xFF), 126, 128);
        }

        [Fact]
        public void ImageRendererRotatedByNinetyDegrees()
        {
            DibBitmap dest = Px.Bgra(6, 6, 0);
            AggDeviceDriver drv = new AggDeviceDriver(dest);
            // (u, v) -> (4 v + 1, 4 u + 1): the source's top-left pixel (u 0, v 1) lands at the top right.
            CfxMatrix m = new CfxMatrix(0, 4, 4, 0, 1, 1);
            drv.ContinueDIBits(drv.StartDIBits(Source2x2(), 1.0f, 0, m, new FxDibResampleOptions(), BlendMode.Normal));
            Assert.Equal(A, Px.Get(dest, 4, 1));
            Assert.Equal(B, Px.Get(dest, 4, 4));
            Assert.Equal(C, Px.Get(dest, 1, 1));
            Assert.Equal(D, Px.Get(dest, 1, 4));
        }

        [Fact]
        public void ImageTransformerNormalCaseKeepsThePixels()
        {
            ImageTransformer t = new ImageTransformer(Source2x2(), new CfxMatrix(2, 0, 0, -2, 0, 2),
                                                      new FxDibResampleOptions(), null);
            Assert.False(t.Continue());
            DibBitmap result = t.DetachBitmap();
            Assert.Equal(new FxRect(0, 0, 2, 2), t.Result);
            Assert.Equal(A, Px.Get(result, 0, 0));
            Assert.Equal(B, Px.Get(result, 1, 0));
            Assert.Equal(C, Px.Get(result, 0, 1));
            Assert.Equal(D, Px.Get(result, 1, 1));
        }

        [Fact]
        public void ImageTransformerRotatesByFortyFiveDegrees()
        {
            DibBitmap src = Px.Bgra(8, 8, 0xFF3366CC);
            float s = 20.0f * (float)Math.Cos(Math.PI / 4);
            CfxMatrix m = new CfxMatrix(s, s, -s, s, 30 + s, 30);
            ImageTransformer t = new ImageTransformer(src, m, new FxDibResampleOptions(), null);
            Assert.False(t.Continue());
            DibBitmap result = t.DetachBitmap();
            Assert.NotNull(result);
            Assert.Equal(FxDibFormat.Bgra, result.Format);
            int cx = (int)(30 + s) - t.Result.Left;
            int cy = (int)(30 + s) - t.Result.Top;
            Assert.Equal(0xFD3164CAu, Px.Get(result, cx, cy));
            Assert.Equal(TwoPasses(0xFF3366CC), Px.Get(result, cx, cy));
            Assert.Equal(0u, Px.Get(result, 0, 0) & 0xFF000000u);
            Assert.Equal(0u, Px.Get(result, result.Width - 1, result.Height - 1) & 0xFF000000u);
        }

        [Fact]
        public void ImageRendererSkewedMatrixPaintsInsideTheShapeOnly()
        {
            DibBitmap dest = Px.Bgra(60, 60, 0);
            DibBitmap src = Px.Bgra(8, 8, 0xFF3366CC);
            float s = 20.0f * (float)Math.Cos(Math.PI / 4);
            CfxMatrix m = new CfxMatrix(s, s, -s, s, 30 + s, 10);
            AggDeviceDriver drv = new AggDeviceDriver(dest);
            drv.ContinueDIBits(drv.StartDIBits(src, 1.0f, 0, m, new FxDibResampleOptions(), BlendMode.Normal));
            Assert.Equal(0xFD3164CAu, Px.Get(dest, (int)(30 + s), (int)(10 + s)));
            Assert.Equal(0u, Px.Get(dest, 2, 2));
            Assert.Equal(0u, Px.Get(dest, 58, 58));
        }

        [Fact]
        public void MaskImageIsTintedWithTheColour()
        {
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(2, 1, FxDibFormat.Mask8bpp));
            byte[] b = mask.GetBuffer();
            b[0] = 255;
            b[1] = 0;
            DibBitmap dest = Px.Bgra(2, 1, 0xFFFFFFFF);
            new AggDeviceDriver(dest).SetDIBits(mask, 0xFFFF0000, new FxRect(0, 0, 2, 1), 0, 0, BlendMode.Normal);
            Assert.Equal(0xFFFF0000u, Px.Get(dest, 0, 0));
            Assert.Equal(0xFFFFFFFFu, Px.Get(dest, 1, 0));
        }
    }

    public class DibBitmapTests
    {
        [Fact]
        public void CreateComputesPitchAndRejectsBadSizes()
        {
            DibBitmap bgr = new DibBitmap();
            Assert.True(bgr.Create(5, 3, FxDibFormat.Bgr));
            Assert.Equal(16u, bgr.Pitch); // 15 bytes rounded up to 4
            DibBitmap mask1 = new DibBitmap();
            Assert.True(mask1.Create(9, 2, FxDibFormat.Mask1bpp));
            Assert.Equal(4u, mask1.Pitch);
            DibBitmap bad = new DibBitmap();
            Assert.False(bad.Create(0, 5, FxDibFormat.Bgra));
            Assert.False(bad.Create(-1, 5, FxDibFormat.Bgra));
        }

        [Fact]
        public void CompositeRectBlendsAndFills()
        {
            DibBitmap bmp = Px.Bgra(4, 4, 0xFFFFFFFF);
            bmp.CompositeRect(1, 1, 2, 2, 0xFF000000);
            Assert.Equal(0xFF000000u, Px.Get(bmp, 1, 1));
            Assert.Equal(0xFFFFFFFFu, Px.Get(bmp, 0, 0));
            bmp.CompositeRect(0, 0, 4, 4, 0x80FF0000);
            Assert.Equal(0xFF800000u, Px.Get(bmp, 1, 1)); // AlphaMerge(0, 255, 128) = 128
            Assert.Equal(0xFFFF7F7Fu, Px.Get(bmp, 3, 3));
        }

        [Fact]
        public void ClipToCopiesTheRectangle()
        {
            DibBitmap bmp = Px.Bgra(4, 4, 0);
            Px.Set(bmp, 2, 1, 0xFF123456);
            DibBitmap clip = bmp.ClipTo(new FxRect(1, 1, 3, 3));
            Assert.Equal(2, clip.Width);
            Assert.Equal(0xFF123456u, Px.Get(clip, 1, 0));
            Assert.Null(bmp.ClipTo(new FxRect(10, 10, 12, 12)));
        }

        [Fact]
        public void ConvertFormatBgrToBgraIsOpaque()
        {
            DibBitmap bmp = new DibBitmap();
            Assert.True(bmp.Create(2, 1, FxDibFormat.Bgr));
            byte[] b = bmp.GetBuffer();
            b[0] = 3; b[1] = 2; b[2] = 1;
            Assert.True(bmp.ConvertFormat(FxDibFormat.Bgra));
            Assert.Equal(FxDibFormat.Bgra, bmp.Format);
            Assert.Equal(0xFF010203u, Px.Get(bmp, 0, 0));
        }

        [Fact]
        public void MultiplyAlphaScalesTheAlphaChannel()
        {
            DibBitmap bmp = Px.Bgra(1, 1, 0xFF102030);
            Assert.True(bmp.MultiplyAlpha(0.5f));
            Assert.Equal(0x7Fu, Px.Get(bmp, 0, 0) >> 24);
            Assert.Equal(0x102030u, Px.Get(bmp, 0, 0) & 0xFFFFFF);
        }

        [Fact]
        public void TransferBitmapConvertsFormats()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(2, 2, FxDibFormat.Bgr));
            byte[] s = src.GetBuffer();
            s[0] = 9; s[1] = 8; s[2] = 7;
            DibBitmap dest = Px.Bgra(2, 2, 0);
            Assert.True(dest.TransferBitmap(2, 2, src, 0, 0));
            Assert.Equal(0x00070809u, Px.Get(dest, 0, 0)); // the colour channels are converted; the alpha of the destination is untouched
        }

        [Fact]
        public void GetDIBitsReturnsTheDeviceContent()
        {
            DibBitmap dev = Px.Bgra(4, 4, 0);
            AggDeviceDriver drv = new AggDeviceDriver(dev);
            drv.FillRect(new FxRect(1, 1, 3, 3), 0xFF00FF00);
            DibBitmap got = Px.Bgra(2, 2, 0);
            Assert.True(drv.GetDIBits(got, 1, 1));
            Assert.Equal(0xFF00FF00u, Px.Get(got, 0, 0));
            Assert.Equal(0xFF00FF00u, Px.Get(got, 1, 1));
        }
    }

    public class CfxPathTests
    {
        [Fact]
        public void AppendRectMakesARectPath()
        {
            CfxPath p = Px.Rect(1, 2, 3, 4);
            Assert.Equal(5, p.Count);
            Assert.True(p.IsRect());
            CfxFloatRect? r = p.GetRect(null);
            Assert.True(r.HasValue);
            Assert.Equal(1.0f, r.Value.Left);
            Assert.Equal(3.0f, r.Value.Right);
        }

        [Fact]
        public void TriangleIsNotARect()
        {
            CfxPath p = new CfxPath();
            p.AppendPoint(new CfxPointF(0, 0), CfxPointType.Move);
            p.AppendPoint(new CfxPointF(5, 0), CfxPointType.Line);
            p.AppendPointAndClose(new CfxPointF(0, 5), CfxPointType.Line);
            Assert.False(p.IsRect());
            Assert.False(p.GetRect(null).HasValue);
            CfxFloatRect box = p.GetBoundingBox();
            Assert.Equal(5.0f, box.Right);
            Assert.Equal(5.0f, box.Top);
        }

        [Fact]
        public void RectUnderANinetyDegreeMatrixStaysARect()
        {
            CfxPath p = Px.Rect(0, 0, 2, 1);
            CfxFloatRect? r = p.GetRect(new CfxMatrix(0, 1, -1, 0, 0, 0));
            Assert.True(r.HasValue);
            Assert.Equal(-1.0f, r.Value.Left, 4);
            Assert.Equal(0.0f, r.Value.Right, 4);
        }
    }
}
