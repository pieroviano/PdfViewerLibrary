using System;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Rendering.Paint.PaintTestUtil;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    public class SoftMaskCompositorTests
    {
        private static readonly SoftMaskCompositor C = new SoftMaskCompositor();

        private static byte M(DibBitmap mask, int x, int y)
        {
            int o;
            return mask.GetScanline(y, out o)[o + x];
        }

        private static DibBitmap Group(params uint[] argb)
        {
            DibBitmap g = Bitmap(argb.Length, 1, FxDibFormat.Bgra, 0);
            for (int i = 0; i < argb.Length; i++) Set(g, i, 0, argb[i]);
            return g;
        }

        // ---- BuildMask

        [Fact]
        public void LuminosityUsesTheWeightedSumOverTheBackdrop()
        {
            DibBitmap g = Group(0xFFFFFFFF, 0xFF640000, 0xFF006400, 0xFF000064, 0x00000000, 0x80808080);
            DibBitmap m = C.BuildMask(g, true, 0xFF000000, null);
            Assert.Equal(FxDibFormat.Mask8bpp, m.Format);
            Assert.Equal(6, m.Width);
            Assert.Equal(255, M(m, 0, 0));
            Assert.Equal(30, M(m, 1, 0));   // 0.3 * 100
            Assert.Equal(59, M(m, 2, 0));   // 0.59 * 100
            Assert.Equal(11, M(m, 3, 0));   // 0.11 * 100
            Assert.Equal(0, M(m, 4, 0));    // transparent over black
            Assert.Equal(64, M(m, 5, 0));   // 50% grey over black: 128 * 128 / 255 = 64.25
        }

        [Fact]
        public void LuminosityBackdropColourShowsThroughTransparentPixels()
        {
            DibBitmap g = Group(0x00000000, 0x80000000, 0xFF000000);
            DibBitmap m = C.BuildMask(g, true, 0xFFFFFFFF, null);
            Assert.Equal(255, M(m, 0, 0));
            Assert.Equal(127, M(m, 1, 0));  // (1 - 128/255) * 255 = 127
            Assert.Equal(0, M(m, 2, 0));
            // a mid grey backdrop
            m = C.BuildMask(g, true, 0xFF808080, null);
            Assert.Equal(128, M(m, 0, 0));
        }

        [Fact]
        public void AlphaMaskUsesTheGroupAlphaAndIgnoresTheBackdrop()
        {
            DibBitmap g = Group(0x00FFFFFF, 0x40FF0000, 0x80000000, 0xFF00FF00);
            DibBitmap m = C.BuildMask(g, false, 0xFFFFFFFF, null);
            Assert.Equal(0, M(m, 0, 0));
            Assert.Equal(0x40, M(m, 1, 0));
            Assert.Equal(0x80, M(m, 2, 0));
            Assert.Equal(255, M(m, 3, 0));
        }

        [Fact]
        public void TransferFunctionIsAppliedToBothMaskTypes()
        {
            var invert = new byte[256];
            for (int i = 0; i < 256; i++) invert[i] = (byte)(255 - i);
            DibBitmap g = Group(0xFFFFFFFF, 0x00000000, 0x80000000);
            DibBitmap lum = C.BuildMask(g, true, 0xFF000000, invert);
            Assert.Equal(0, M(lum, 0, 0));
            Assert.Equal(255, M(lum, 1, 0));
            DibBitmap alpha = C.BuildMask(g, false, 0, invert);
            Assert.Equal(0, M(alpha, 0, 0));
            Assert.Equal(255, M(alpha, 1, 0));
            Assert.Equal(127, M(alpha, 2, 0));

            var threshold = new byte[256];
            for (int i = 128; i < 256; i++) threshold[i] = 255;
            DibBitmap t = C.BuildMask(Group(0xFF7F7F7F, 0xFF808080), true, 0xFF000000, threshold);
            Assert.Equal(0, M(t, 0, 0));
            Assert.Equal(255, M(t, 1, 0));
        }

        [Fact]
        public void OpaqueRgbGroupsGiveFullAlphaMask()
        {
            DibBitmap g = Bitmap(2, 1, FxDibFormat.Bgrx, 0xFF646464);
            Assert.Equal(255, M(C.BuildMask(g, false, 0, null), 1, 0));
            Assert.Equal(100, M(C.BuildMask(g, true, 0xFF000000, null), 1, 0));
            DibBitmap g24 = Bitmap(2, 1, FxDibFormat.Bgr, 0xFF646464);
            Assert.Equal(100, M(C.BuildMask(g24, true, 0xFF000000, null), 0, 0));
        }

        [Fact]
        public void BuildMaskRejectsBadInput()
        {
            Assert.Throws<ArgumentNullException>(() => C.BuildMask(null, true, 0, null));
            Assert.Throws<ArgumentException>(() => C.BuildMask(Group(0), true, 0, new byte[10]));
            Assert.Throws<ArgumentException>(() => C.BuildMask(Bitmap(2, 2, FxDibFormat.Mask8bpp, 0), true, 0, null));
        }

        // ---- CompositeGroup

        private static uint Composite(BlendMode mode, uint back, uint src, double alpha = 1, DibBitmap mask = null)
        {
            DibBitmap target = Bitmap(2, 2, FxDibFormat.Bgra, back);
            DibBitmap g = Bitmap(1, 1, FxDibFormat.Bgra, src);
            C.CompositeGroup(target, g, 1, 1, mask, mode, alpha, PaintTestUtil.Clip(target));
            Assert.Equal(back, Px(target, 0, 0));
            return Px(target, 1, 1);
        }

        private static double Blend(BlendMode mode, double cb, double cs)
        {
            switch (mode)
            {
                case BlendMode.Normal: return cs;
                case BlendMode.Multiply: return cb * cs;
                case BlendMode.Screen: return cb + cs - cb * cs;
                case BlendMode.Overlay: return Blend(BlendMode.HardLight, cs, cb);
                case BlendMode.Darken: return Math.Min(cb, cs);
                case BlendMode.Lighten: return Math.Max(cb, cs);
                case BlendMode.ColorDodge: return cb == 0 ? 0 : cs >= 1 ? 1 : Math.Min(1, cb / (1 - cs));
                case BlendMode.ColorBurn: return cb >= 1 ? 1 : cs <= 0 ? 0 : 1 - Math.Min(1, (1 - cb) / cs);
                case BlendMode.HardLight: return cs <= 0.5 ? cb * 2 * cs : cb + (2 * cs - 1) - cb * (2 * cs - 1);
                case BlendMode.SoftLight:
                    {
                        if (cs <= 0.5) return cb - (1 - 2 * cs) * cb * (1 - cb);
                        double d = cb <= 0.25 ? ((16 * cb - 12) * cb + 4) * cb : Math.Sqrt(cb);
                        return cb + (2 * cs - 1) * (d - cb);
                    }
                case BlendMode.Difference: return Math.Abs(cb - cs);
                case BlendMode.Exclusion: return cb + cs - 2 * cb * cs;
            }
            throw new ArgumentException(mode.ToString());
        }

        [Theory]
        [InlineData(BlendMode.Normal)]
        [InlineData(BlendMode.Multiply)]
        [InlineData(BlendMode.Screen)]
        [InlineData(BlendMode.Overlay)]
        [InlineData(BlendMode.Darken)]
        [InlineData(BlendMode.Lighten)]
        [InlineData(BlendMode.ColorDodge)]
        [InlineData(BlendMode.ColorBurn)]
        [InlineData(BlendMode.HardLight)]
        [InlineData(BlendMode.SoftLight)]
        [InlineData(BlendMode.Difference)]
        [InlineData(BlendMode.Exclusion)]
        public void SeparableBlendModesFollowThePdfFormulas(BlendMode mode)
        {
            const uint back = 0xFFC86432;   // (200, 100, 50)
            const uint src = 0xFF6496C8;    // (100, 150, 200)
            uint result = Composite(mode, back, src);
            double[] cb = { 200 / 255.0, 100 / 255.0, 50 / 255.0 };
            double[] cs = { 100 / 255.0, 150 / 255.0, 200 / 255.0 };
            for (int i = 0; i < 3; i++)
            {
                int shift = 16 - 8 * i;
                int expected = (int)Math.Round(Blend(mode, cb[i], cs[i]) * 255);
                int actual = (int)((result >> shift) & 0xff);
                Assert.True(Math.Abs(expected - actual) <= 1, mode + " channel " + i + ": expected " + expected + " got " + actual);
            }
            Assert.Equal(0xFFu, result >> 24);
        }

        private static double Lum(uint c)
        {
            return 0.3 * ((c >> 16) & 0xff) + 0.59 * ((c >> 8) & 0xff) + 0.11 * (c & 0xff);
        }

        [Theory]
        [InlineData(BlendMode.Hue, false)]
        [InlineData(BlendMode.Saturation, false)]
        [InlineData(BlendMode.Color, false)]
        [InlineData(BlendMode.Luminosity, true)]
        public void NonSeparableBlendModesKeepTheRightLuminosity(BlendMode mode, bool takesSourceLuminosity)
        {
            const uint back = 0xFFC86432;
            const uint src = 0xFF2080E0;
            uint result = Composite(mode, back, src);
            Assert.NotEqual(back, result);
            Assert.InRange(Math.Abs(Lum(result) - Lum(takesSourceLuminosity ? src : back)), 0, 3);
        }

        [Fact]
        public void LuminosityBlendTakesTheHueOfTheBackdrop()
        {
            // grey source over a red backdrop: result keeps the red hue, grey luminosity
            uint r = Composite(BlendMode.Luminosity, 0xFFFF0000, 0xFF808080);
            Assert.True(((r >> 16) & 0xff) > ((r >> 8) & 0xff));
            Assert.InRange(Math.Abs(Lum(r) - 128), 0, 3);
        }

        [Fact]
        public void ConstantAlphaAndGroupAlphaBlendWithTheBackdrop()
        {
            // opaque red at alpha 0.5 over white
            AssertPx(0xFFFF8080, Composite(BlendMode.Normal, White, 0xFFFF0000, 0.5), 1, "alpha .5");
            // group alpha 0x80 at constant alpha 1
            AssertPx(0xFFFF7F7F, Composite(BlendMode.Normal, White, 0x80FF0000), 2, "group alpha");
            // multiply with partial alpha: lerp(back, back*src, a)
            AssertPx(0xFFFF8080, Composite(BlendMode.Multiply, White, 0xFFFF0000, 0.5), 1, "multiply a .5");
            Assert.Equal(White, Composite(BlendMode.Normal, White, 0xFFFF0000, 0));
        }

        [Fact]
        public void SoftMaskMultipliesTheGroupAlpha()
        {
            DibBitmap target = Bitmap(4, 1, FxDibFormat.Bgra, White);
            DibBitmap g = Bitmap(4, 1, FxDibFormat.Bgra, 0xFFFF0000);
            DibBitmap mask = Bitmap(4, 1, FxDibFormat.Mask8bpp, 0);
            int o;
            byte[] row = mask.GetScanline(0, out o);
            row[o] = 0; row[o + 1] = 255; row[o + 2] = 128; row[o + 3] = 64;
            C.CompositeGroup(target, g, 0, 0, mask, BlendMode.Normal, 1, PaintTestUtil.Clip(target));
            Assert.Equal(White, Px(target, 0, 0));
            Assert.Equal(0xFFFF0000u, Px(target, 1, 0));
            AssertPx(0xFFFF7F7F, Px(target, 2, 0), 2, "mask 128");
            AssertPx(0xFFFFBFBF, Px(target, 3, 0), 2, "mask 64");
        }

        [Fact]
        public void SoftMaskAndConstantAlphaCombine()
        {
            DibBitmap mask = Bitmap(1, 1, FxDibFormat.Mask8bpp, 0x80000000);
            AssertPx(0xFFFFBFBF, Composite(BlendMode.Normal, White, 0xFFFF0000, 0.5, mask), 3, "mask 128 x alpha 0.5");
        }

        [Fact]
        public void OpaqueGroupWithoutAlphaChannelGetsTheMask()
        {
            DibBitmap target = Bitmap(2, 1, FxDibFormat.Bgra, White);
            DibBitmap g = Bitmap(2, 1, FxDibFormat.Bgrx, 0xFF0000FF);
            DibBitmap mask = Bitmap(2, 1, FxDibFormat.Mask8bpp, 0);
            int o;
            mask.GetScanline(0, out o)[o + 1] = 255;
            C.CompositeGroup(target, g, 0, 0, mask, BlendMode.Normal, 1, PaintTestUtil.Clip(target));
            Assert.Equal(White, Px(target, 0, 0));
            Assert.Equal(0xFF0000FFu, Px(target, 1, 0));
        }

        [Fact]
        public void GroupIsPlacedAtLeftTopAndClipped()
        {
            DibBitmap target = Bitmap(6, 4, FxDibFormat.Bgra, White);
            DibBitmap g = Bitmap(3, 2, FxDibFormat.Bgra, 0xFF00FF00);
            AggClipRgn clip = new AggClipRgn(6, 4);
            clip.IntersectRect(new FxRect(0, 0, 4, 4));
            C.CompositeGroup(target, g, 2, 1, null, BlendMode.Normal, 1, clip);
            Assert.Equal(White, Px(target, 1, 1));
            Assert.Equal(0xFF00FF00u, Px(target, 2, 1));
            Assert.Equal(0xFF00FF00u, Px(target, 3, 2));
            Assert.Equal(White, Px(target, 4, 1));   // clipped
            Assert.Equal(White, Px(target, 2, 3));
            // a group partly outside the target is cropped
            C.CompositeGroup(target, g, -1, -1, null, BlendMode.Normal, 1, PaintTestUtil.Clip(target));
            Assert.Equal(0xFF00FF00u, Px(target, 0, 0));
            Assert.Equal(0xFF00FF00u, Px(target, 1, 0));
            Assert.Equal(White, Px(target, 2, 0));
        }

        [Fact]
        public void ClipMaskWeightsTheGroup()
        {
            DibBitmap target = Bitmap(2, 1, FxDibFormat.Bgra, White);
            DibBitmap g = Bitmap(2, 1, FxDibFormat.Bgra, 0xFF000000);
            AggClipRgn clip = new AggClipRgn(2, 1);
            DibBitmap cm = Bitmap(2, 1, FxDibFormat.Mask8bpp, 0);
            int o;
            cm.GetScanline(0, out o)[o + 1] = 128;
            clip.IntersectMask(0, 0, cm);
            C.CompositeGroup(target, g, 0, 0, null, BlendMode.Normal, 1, clip);
            Assert.Equal(White, Px(target, 0, 0));
            AssertPx(0xFF7F7F7F, Px(target, 1, 0), 2, "clip mask");
        }

        [Fact]
        public void CompositeGroupOntoRgbTarget()
        {
            DibBitmap target = Bitmap(1, 1, FxDibFormat.Bgrx, 0xFFC86432);
            DibBitmap g = Bitmap(1, 1, FxDibFormat.Bgra, 0xFF808080);
            C.CompositeGroup(target, g, 0, 0, null, BlendMode.Multiply, 1, PaintTestUtil.Clip(target));
            // 200 * 128 / 255 = 100.4
            AssertPx(0xFF643219, Px(target, 0, 0), 1, "multiply");
        }

        [Fact]
        public void CompositeGroupRejectsBadInput()
        {
            DibBitmap t = Bitmap(1, 1, FxDibFormat.Bgra, White);
            Assert.Throws<ArgumentNullException>(() => C.CompositeGroup(t, null, 0, 0, null, BlendMode.Normal, 1, PaintTestUtil.Clip(t)));
            Assert.Throws<ArgumentException>(() =>
                C.CompositeGroup(t, Bitmap(1, 1, FxDibFormat.Bgra, 0), 0, 0, Bitmap(2, 2, FxDibFormat.Mask8bpp, 0), BlendMode.Normal, 1, PaintTestUtil.Clip(t)));
        }
    }
}
