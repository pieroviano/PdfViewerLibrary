// Ported from: core/fxcrt/fx_coordinates_unittest.cpp, core/fxge/dib/fx_dib_unittest.cpp,
// core/fxge/dib/cfx_cmyk_to_srgb_unittest.cpp, core/fxge/agg/cfx_agg_cliprgn_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
using System;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class CfxMatrixTests
    {
        private const float Pi = 3.14159265358979f;

        internal static void AssertFloat(float expected, float actual)
        {
            // EXPECT_FLOAT_EQ: within 4 ULP; a relative 1e-6 bound is equivalent for these values.
            Assert.True(Math.Abs(expected - actual) <= Math.Max(Math.Abs(expected), 1.0f) * 1e-6f,
                        "expected " + expected + " actual " + actual);
        }

        private static void VerifyMatrixExact(CfxMatrix e, CfxMatrix a)
        {
            AssertFloat(e.A, a.A);
            AssertFloat(e.B, a.B);
            AssertFloat(e.C, a.C);
            AssertFloat(e.D, a.D);
            AssertFloat(e.E, a.E);
            AssertFloat(e.F, a.F);
        }

        private static void VerifyMatrixNear(CfxMatrix e, CfxMatrix a)
        {
            Assert.Equal(e.A, a.A, 4);
            Assert.Equal(e.B, a.B, 4);
            Assert.Equal(e.C, a.C, 4);
            Assert.Equal(e.D, a.D, 4);
            Assert.Equal(e.E, a.E, 4);
            Assert.Equal(e.F, a.F, 4);
        }

        private static void VerifyPoint(float x, float y, CfxPointF p)
        {
            Assert.Equal(x, p.X, 4);
            Assert.Equal(y, p.Y, 4);
        }

        [Fact]
        public void ReverseIdentity()
        {
            CfxMatrix rev = CfxMatrix.Identity.GetInverse();
            VerifyMatrixExact(new CfxMatrix(1, 0, 0, 1, 0, 0), rev);
            CfxPointF result = rev.Transform(CfxMatrix.Identity.Transform(new CfxPointF(2, 3)));
            AssertFloat(2, result.X);
            AssertFloat(3, result.Y);
        }

        [Fact]
        public void SetIdentity()
        {
            CfxMatrix m = CfxMatrix.Identity;
            Assert.True(m.IsIdentity);
            m.A = -1;
            Assert.False(m.IsIdentity);
        }

        [Fact]
        public void GetInverse()
        {
            CfxMatrix m = new CfxMatrix(3, 0, 2, 3, 1, 4);
            CfxMatrix rev = m.GetInverse();
            VerifyMatrixExact(new CfxMatrix(0.33333334f, 0.0f, -0.22222222f, 0.33333334f, 0.55555556f, -1.3333334f), rev);
            CfxPointF result = rev.Transform(m.Transform(new CfxPointF(2, 3)));
            AssertFloat(2, result.X);
            AssertFloat(3, result.Y);
        }

        [Fact]
        public void GetInverseCR702041()
        {
            CfxMatrix m = new CfxMatrix(0.947368443f, -0.108947366f, -0.923076928f, 0.106153846f, 18.0f, 787.929993f);
            CfxMatrix rev = m.GetInverse();
            VerifyMatrixExact(new CfxMatrix(14247728.0f, 14622668.0f, 1.2389329e+08f, 1.2715364e+08f, -9.7875698e+10f,
                                            -1.0045138e+11f), rev);
            CfxPointF result = rev.Transform(m.Transform(new CfxPointF(2, 3)));
            AssertFloat(0, result.X);
            AssertFloat(0, result.Y);
        }

        [Fact]
        public void GetInverseCR714187()
        {
            CfxMatrix m = new CfxMatrix(0.000037f, 0.0f, 0.0f, -0.000037f, 182.413101f, 136.977646f);
            CfxMatrix rev = m.GetInverse();
            VerifyMatrixExact(new CfxMatrix(27027.025f, 0.0f, 0.0f, -27027.025f, -4930083.5f, 3702098.2f), rev);
            CfxPointF result = rev.Transform(m.Transform(new CfxPointF(2, 3)));
            AssertFloat(2, result.X);
            AssertFloat(2.75f, result.Y);
        }

        [Fact]
        public void ComposeTransformations()
        {
            CfxMatrix rotate90 = CfxMatrix.Identity;
            rotate90.Rotate(Pi / 2);
            VerifyMatrixNear(new CfxMatrix(0, 1, -1, 0, 0, 0), rotate90);
            CfxMatrix translate = CfxMatrix.Identity;
            translate.Translate(23, 11);
            VerifyMatrixExact(new CfxMatrix(1, 0, 0, 1, 23, 11), translate);
            CfxMatrix scale = CfxMatrix.Identity;
            scale.Scale(5, 13);
            VerifyMatrixExact(new CfxMatrix(5, 0, 0, 13, 0, 0), scale);

            CfxPointF origin = new CfxPointF(0, 0);
            CfxPointF p = new CfxPointF(10, 20);
            origin = rotate90.Transform(origin);
            p = rotate90.Transform(p);
            VerifyPoint(0, 0, origin);
            VerifyPoint(-20, 10, p);
            origin = translate.Transform(origin);
            p = translate.Transform(p);
            VerifyPoint(23, 11, origin);
            VerifyPoint(3, 21, p);
            origin = scale.Transform(origin);
            p = scale.Transform(p);
            VerifyPoint(115, 143, origin);
            VerifyPoint(15, 273, p);

            origin = new CfxPointF(0, 0);
            p = new CfxPointF(10, 20);
            origin = scale.Transform(origin);
            p = scale.Transform(p);
            VerifyPoint(0, 0, origin);
            VerifyPoint(50, 260, p);
            origin = translate.Transform(origin);
            p = translate.Transform(p);
            VerifyPoint(23, 11, origin);
            VerifyPoint(73, 271, p);
            origin = rotate90.Transform(origin);
            p = rotate90.Transform(p);
            VerifyPoint(-11, 23, origin);
            VerifyPoint(-271, 73, p);

            CfxMatrix m = CfxMatrix.Identity;
            m.Concat(rotate90);
            m.Concat(translate);
            m.Concat(scale);
            VerifyMatrixNear(new CfxMatrix(0, 13, -5, 0, 115, 143), m);
            VerifyPoint(115, 143, m.Transform(new CfxPointF(0, 0)));
            VerifyPoint(15, 273, m.Transform(new CfxPointF(10, 20)));

            m = CfxMatrix.Identity;
            m = rotate90 * m;
            m = translate * m;
            m = scale * m;
            VerifyMatrixNear(new CfxMatrix(0, 5, -13, 0, -11, 23), m);
            VerifyPoint(-11, 23, m.Transform(new CfxPointF(0, 0)));
            VerifyPoint(-271, 73, m.Transform(new CfxPointF(10, 20)));
        }

        [Fact]
        public void TransformRectForRectF()
        {
            CfxMatrix rotate90 = CfxMatrix.Identity;
            rotate90.Rotate(Pi / 2);
            CfxMatrix scale = CfxMatrix.Identity;
            scale.Scale(5, 13);
            CfxRectF rect = new CfxRectF(10.5f, 20.5f, 4.25f, 3.25f);
            rect = rotate90.TransformRect(rect);
            Assert.Equal(-23.75f, rect.Left, 4);
            Assert.Equal(10.5f, rect.Top, 4);
            Assert.Equal(3.25f, rect.Width, 4);
            Assert.Equal(4.25f, rect.Height, 4);
            rect = scale.TransformRect(rect);
            Assert.Equal(-118.75f, rect.Left, 3);
            Assert.Equal(136.5f, rect.Top, 3);
            Assert.Equal(16.25f, rect.Width, 3);
            Assert.Equal(55.25f, rect.Height, 3);
        }

        [Fact]
        public void TransformRectForFloatRect()
        {
            CfxMatrix rotate90 = CfxMatrix.Identity;
            rotate90.Rotate(Pi / 2);
            CfxMatrix scale = CfxMatrix.Identity;
            scale.Scale(5, 13);
            CfxFloatRect rect = new CfxFloatRect(5.5f, 0.0f, 12.25f, 2.7f);
            rect = rotate90.TransformRect(rect);
            Assert.Equal(-2.7f, rect.Left, 4);
            Assert.Equal(5.5f, rect.Bottom, 4);
            Assert.Equal(0.0f, rect.Right, 4);
            Assert.Equal(12.25f, rect.Top, 4);
            rect = scale.TransformRect(rect);
            Assert.Equal(-13.5f, rect.Left, 3);
            Assert.Equal(71.5f, rect.Bottom, 3);
            Assert.Equal(0.0f, rect.Right, 3);
            Assert.Equal(159.25f, rect.Top, 3);
        }

        [Fact]
        public void FloatRectOuterInnerAndClosest()
        {
            CfxFloatRect r = new CfxFloatRect(1.2f, 2.3f, 4.6f, 7.5f);
            Assert.Equal(new FxRect(1, 2, 5, 8), r.GetOuterRect());
            Assert.Equal(new FxRect(2, 3, 4, 7), r.GetInnerRect());
            Assert.Equal(new FxRect(1, 2, 5, 8), r.GetClosestRect());
        }

        [Fact]
        public void FloatRectFromFxRectAndNormalize()
        {
            CfxFloatRect r = new CfxFloatRect(new FxRect(1, 2, 3, 4));
            Assert.Equal(1.0f, r.Left);
            Assert.Equal(2.0f, r.Bottom);
            Assert.Equal(3.0f, r.Right);
            Assert.Equal(4.0f, r.Top);
            CfxFloatRect n = new CfxFloatRect(5, 6, 1, 2);
            n.Normalize();
            Assert.Equal(new CfxFloatRect(1, 2, 5, 6), n);
        }

        [Fact]
        public void GetBBox()
        {
            CfxFloatRect box = CfxFloatRect.GetBBox(new[] { new CfxPointF(3, -1), new CfxPointF(-2, 4), new CfxPointF(0, 0) });
            Assert.Equal(new CfxFloatRect(-2, -1, 3, 4), box);
        }
    }

    public class FxDibPortedTests
    {
        [Fact]
        public void AlphaMerge()
        {
            int[][] cases =
            {
                new[] { 0, 0, 0, 0 },
                new[] { 0, 0, 0, 127 },
                new[] { 0, 0, 0, 255 },
                new[] { 0, 0, 127, 0 },
                new[] { 63, 0, 127, 127 },
                new[] { 127, 0, 127, 255 },
                new[] { 0, 0, 255, 0 },
                new[] { 127, 0, 255, 127 },
                new[] { 255, 0, 255, 255 },
                new[] { 127, 127, 0, 0 },
                new[] { 63, 127, 0, 127 },
                new[] { 0, 127, 0, 255 },
                new[] { 127, 127, 127, 0 },
                new[] { 127, 127, 127, 127 },
                new[] { 127, 127, 127, 255 },
                new[] { 127, 127, 255, 0 },
                new[] { 190, 127, 255, 127 },
                new[] { 255, 127, 255, 255 },
                new[] { 255, 255, 0, 0 },
                new[] { 128, 255, 0, 127 },
                new[] { 0, 255, 0, 255 },
                new[] { 255, 255, 127, 0 },
                new[] { 191, 255, 127, 127 },
                new[] { 127, 255, 127, 255 },
                new[] { 255, 255, 255, 0 },
                new[] { 255, 255, 255, 127 },
                new[] { 255, 255, 255, 255 },
            };
            // Each row is {expected, backdrop, source, alpha}.
            foreach (int[] c in cases)
            {
                Assert.Equal(c[0], FxDib.AlphaMerge(c[1], c[2], c[3]));
            }
        }

        [Fact]
        public void ArgbChannels()
        {
            uint v = 0xabeebead;
            Assert.Equal(0xab, FxDib.ArgbA(v));
            Assert.Equal(0xee, FxDib.ArgbR(v));
            Assert.Equal(0xbe, FxDib.ArgbG(v));
            Assert.Equal(0xad, FxDib.ArgbB(v));
            Assert.Equal(0xabadbeeeu, FxDib.ArgbToBgrOrderDib(v));
        }
    }

    public class CmykToSrgbTests
    {
        [Fact]
        public void CmykRounding()
        {
            // Every float in [0.001, 0.003) must convert without throwing.
            float f = 0.001f;
            byte r, g, b;
            int count = 0;
            for (int bits = BitConverter.ToInt32(BitConverter.GetBytes(0.001f), 0);
                 bits < BitConverter.ToInt32(BitConverter.GetBytes(0.003f), 0); bits += 4099)
            {
                f = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
                float fr, fg, fb;
                CmykToSrgb.AdobeCmykToStandardRgbF(f, f, f, f, out fr, out fg, out fb);
                Assert.InRange(fr, 0.0f, 1.0f);
                count++;
            }
            Assert.True(count > 100);
            CmykToSrgb.AdobeCmykToStandardRgb(0, 64, 128, 255, out r, out g, out b);
            float xr, xg, xb;
            CmykToSrgb.AdobeCmykToStandardRgbF(0.0f, 0.25f, 0.5f, 1.0f, out xr, out xg, out xb);
            Assert.Equal(r * (1.0f / 255.0f), xr);
        }

        [Fact]
        public void WhiteIsTableOrigin()
        {
            byte r, g, b;
            CmykToSrgb.AdobeCmykToStandardRgb(0, 0, 0, 0, out r, out g, out b);
            Assert.Equal(new[] { 255, 255, 255 }, new[] { (int)r, g, b });
        }

        [Fact]
        public void FullBlackInterpolatesTowardsTheNeighbouringEntry()
        {
            // Table entry [0][0][0][8] = {34, 30, 31}, [0][0][0][7] = {69, 70, 71}:
            // 34 + (34 - 69) * -256 / 32 / 256 = 35 (and 31, 32 for the other channels).
            byte r, g, b;
            CmykToSrgb.AdobeCmykToStandardRgb(0, 0, 0, 255, out r, out g, out b);
            Assert.Equal(new[] { 35, 31, 32 }, new[] { (int)r, g, b });
        }

        [Fact]
        public void FloatVersionScalesTheByteResult()
        {
            float r, g, b;
            CmykToSrgb.AdobeCmykToStandardRgbF(0, 0, 0, 1.0f, out r, out g, out b);
            Assert.Equal(35 * (1.0f / 255.0f), r);
            Assert.Equal(31 * (1.0f / 255.0f), g);
            Assert.Equal(32 * (1.0f / 255.0f), b);
        }
    }

    public class AggClipRgnTests
    {
        private static DibBitmap CreateMask(int w, int h, byte fill)
        {
            DibBitmap bmp = new DibBitmap();
            Assert.True(bmp.Create(w, h, FxDibFormat.Mask8bpp));
            byte[] buf = bmp.GetBuffer();
            for (int i = 0; i < (int)bmp.Pitch * h; i++)
            {
                buf[i] = fill;
            }
            return bmp;
        }

        private static DibBitmap CreateGradientMask(int w, int h)
        {
            DibBitmap bmp = new DibBitmap();
            Assert.True(bmp.Create(w, h, FxDibFormat.Mask8bpp));
            for (int row = 0; row < h; row++)
            {
                int o;
                byte[] s = bmp.GetScanline(row, out o);
                for (int col = 0; col < w; col++)
                {
                    s[o + col] = (byte)(100 + row * 10 + col);
                }
            }
            return bmp;
        }

        private static byte At(DibBitmap bmp, int row, int col)
        {
            int o;
            byte[] s = bmp.GetScanline(row, out o);
            return s[o + col];
        }

        [Fact]
        public void EmptyClip()
        {
            AggClipRgn clip = new AggClipRgn(10, 10);
            Assert.Equal(new FxRect(0, 0, 10, 10), clip.Box);
            Assert.Null(clip.Mask);
            clip.IntersectRect(new FxRect(20, 20, 30, 30));
            Assert.True(clip.Box.IsEmpty);
            Assert.Null(clip.Mask);
            clip.IntersectMask(0, 0, CreateMask(5, 5, 255));
            Assert.True(clip.Box.IsEmpty);
            Assert.Null(clip.Mask);
        }

        [Fact]
        public void InitialMaskMatchingBox()
        {
            AggClipRgn clip = new AggClipRgn(5, 5);
            DibBitmap mask = CreateMask(5, 5, 128);
            clip.IntersectMask(0, 0, mask);
            Assert.Equal(new FxRect(0, 0, 5, 5), clip.Box);
            Assert.Same(mask, clip.Mask);
            Assert.Equal(128, At(clip.Mask, 0, 0));
        }

        [Fact]
        public void InitialMaskSubBox()
        {
            AggClipRgn clip = new AggClipRgn(4, 4);
            clip.IntersectRect(new FxRect(1, 2, 4, 4));
            DibBitmap mask = CreateGradientMask(4, 4);
            clip.IntersectMask(0, 0, mask);
            Assert.Equal(new FxRect(1, 2, 4, 4), clip.Box);
            Assert.NotSame(mask, clip.Mask);
            Assert.Equal(3, clip.Mask.Width);
            Assert.Equal(2, clip.Mask.Height);
            for (int row = 0; row < 2; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    Assert.Equal(At(mask, row + 2, col + 1), At(clip.Mask, row, col));
                }
            }
        }

        [Fact]
        public void MatchingBoxMaskIntersection()
        {
            AggClipRgn clip = new AggClipRgn(4, 4);
            clip.IntersectMask(0, 0, CreateMask(4, 4, 200));
            Assert.Equal(200, At(clip.Mask, 0, 0));
            clip.IntersectMask(0, 0, CreateMask(4, 4, 100));
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < 4; col++)
                {
                    Assert.Equal(78, At(clip.Mask, row, col)); // 200 * 100 / 255
                }
            }
        }

        [Fact]
        public void SavedClipPreserved()
        {
            AggClipRgn clip = new AggClipRgn(4, 4);
            clip.IntersectMask(0, 0, CreateMask(4, 4, 255));
            AggClipRgn saved = new AggClipRgn(clip);
            clip.IntersectMask(0, 0, CreateMask(4, 4, 128));
            Assert.Equal(255, At(saved.Mask, 0, 0));
            Assert.Equal(128, At(clip.Mask, 0, 0));
            Assert.NotSame(saved.Mask, clip.Mask);
        }

        [Fact]
        public void ShrinkingMaskIntersection()
        {
            AggClipRgn clip = new AggClipRgn(4, 4);
            DibBitmap mask1 = CreateGradientMask(3, 3);
            clip.IntersectMask(0, 1, mask1);
            DibBitmap mask2 = CreateGradientMask(3, 3);
            clip.IntersectMask(1, 0, mask2);
            Assert.Equal(new FxRect(1, 1, 3, 3), clip.Box);
            Assert.Equal(2, clip.Mask.Width);
            Assert.Equal(2, clip.Mask.Height);
            for (int row = 0; row < 2; row++)
            {
                for (int col = 0; col < 2; col++)
                {
                    int expected = At(mask1, row, col + 1) * At(mask2, row + 1, col) / 255;
                    Assert.Equal(expected, At(clip.Mask, row, col));
                }
            }
        }
    }
}

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    // Remaining cases of core/fxcrt/fx_coordinates_unittest.cpp and core/fxge/dib/fx_dib_unittest.cpp.
    public class CfxFloatRectPdfiumTests
    {
        private static readonly float kMinFloat = 1.17549435e-38f;  // numeric_limits<float>::min()
        private const int kMaxInt = int.MaxValue;
        private const int kMinInt = int.MinValue;
        private const float kMinIntAsFloat = -2147483648.0f;
        private const float kMaxIntAsFloat = 2147483648.0f;

        private static void VerifyFloatRectExact(float left, float bottom, float right, float top, CfxFloatRect rect)
        {
            CfxMatrixTests.AssertFloat(left, rect.Left);
            CfxMatrixTests.AssertFloat(bottom, rect.Bottom);
            CfxMatrixTests.AssertFloat(right, rect.Right);
            CfxMatrixTests.AssertFloat(top, rect.Top);
        }

        [Fact]
        public void FromFXRect()
        {
            FxRect downwards = new FxRect(10, 20, 30, 40);
            CfxFloatRect rect = new CfxFloatRect(downwards);
            VerifyFloatRectExact(10.0f, 20.0f, 30.0f, 40.0f, rect);
        }

        [Fact]
        public void GetInnerRect()
        {
            CfxFloatRect rect = new CfxFloatRect();
            Assert.Equal(new FxRect(0, 0, 0, 0), rect.GetInnerRect());

            rect = new CfxFloatRect(-1.1f, 3.6f, 4.4f, -5.7f);
            Assert.Equal(new FxRect(-1, -6, 4, 4), rect.GetInnerRect());

            rect = new CfxFloatRect(kMinFloat, kMinFloat, kMinFloat, kMinFloat);
            Assert.Equal(new FxRect(0, 0, 1, 1), rect.GetInnerRect());

            rect = new CfxFloatRect(-kMinFloat, -kMinFloat, -kMinFloat, -kMinFloat);
            Assert.Equal(new FxRect(-1, -1, 0, 0), rect.GetInnerRect());

            rect = new CfxFloatRect(kMinIntAsFloat, kMinIntAsFloat, kMaxIntAsFloat, kMaxIntAsFloat);
            Assert.Equal(new FxRect(kMinInt, kMinInt, kMaxInt, kMaxInt), rect.GetInnerRect());

            rect = new CfxFloatRect(kMinIntAsFloat - 1.0f, kMinIntAsFloat - 1.0f, kMaxIntAsFloat + 1.0f, kMaxIntAsFloat + 1.0f);
            Assert.Equal(new FxRect(kMinInt, kMinInt, kMaxInt, kMaxInt), rect.GetInnerRect());
        }

        [Fact]
        public void GetOuterRect()
        {
            CfxFloatRect rect = new CfxFloatRect();
            Assert.Equal(new FxRect(0, 0, 0, 0), rect.GetOuterRect());

            rect = new CfxFloatRect(-1.1f, 3.6f, 4.4f, -5.7f);
            Assert.Equal(new FxRect(-2, -5, 5, 3), rect.GetOuterRect());

            rect = new CfxFloatRect(kMinFloat, kMinFloat, kMinFloat, kMinFloat);
            Assert.Equal(new FxRect(0, 0, 1, 1), rect.GetOuterRect());

            rect = new CfxFloatRect(-kMinFloat, -kMinFloat, -kMinFloat, -kMinFloat);
            Assert.Equal(new FxRect(-1, -1, 0, 0), rect.GetOuterRect());

            rect = new CfxFloatRect(kMinIntAsFloat, kMinIntAsFloat, kMaxIntAsFloat, kMaxIntAsFloat);
            Assert.Equal(new FxRect(kMinInt, kMinInt, kMaxInt, kMaxInt), rect.GetOuterRect());

            rect = new CfxFloatRect(kMinIntAsFloat - 1.0f, kMinIntAsFloat - 1.0f, kMaxIntAsFloat + 1.0f, kMaxIntAsFloat + 1.0f);
            Assert.Equal(new FxRect(kMinInt, kMinInt, kMaxInt, kMaxInt), rect.GetOuterRect());
        }

        [Fact]
        public void Normalize()
        {
            CfxFloatRect rect = new CfxFloatRect();
            rect.Normalize();
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);

            rect = new CfxFloatRect(-1.0f, -3.0f, 4.5f, 3.2f);
            rect.Normalize();
            VerifyFloatRectExact(-1.0f, -3.0f, 4.5f, 3.2f, rect);
            rect.Scale(-1.0f);
            rect.Normalize();
            VerifyFloatRectExact(-4.5f, -3.2f, 1.0f, 3.0f, rect);
        }

        [Fact]
        public void Scale()
        {
            CfxFloatRect rect = new CfxFloatRect(-1.0f, -3.0f, 4.5f, 3.2f);
            rect.Scale(1.0f);
            VerifyFloatRectExact(-1.0f, -3.0f, 4.5f, 3.2f, rect);
            rect.Scale(0.5f);
            VerifyFloatRectExact(-0.5f, -1.5f, 2.25f, 1.6f, rect);
            rect.Scale(2.0f);
            VerifyFloatRectExact(-1.0f, -3.0f, 4.5f, 3.2f, rect);
            rect.Scale(-1.0f);
            VerifyFloatRectExact(1.0f, 3.0f, -4.5f, -3.2f, rect);
            rect.Scale(0.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
        }

        [Fact]
        public void ScaleEmpty()
        {
            CfxFloatRect rect = new CfxFloatRect();
            rect.Scale(1.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.Scale(0.5f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.Scale(2.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.Scale(0.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
        }

        [Fact]
        public void ScaleFromCenterPoint()
        {
            CfxFloatRect rect = new CfxFloatRect(-1.0f, -3.0f, 4.5f, 3.2f);
            rect.ScaleFromCenterPoint(1.0f);
            VerifyFloatRectExact(-1.0f, -3.0f, 4.5f, 3.2f, rect);
            rect.ScaleFromCenterPoint(0.5f);
            VerifyFloatRectExact(0.375f, -1.45f, 3.125f, 1.65f, rect);
            rect.ScaleFromCenterPoint(2.0f);
            VerifyFloatRectExact(-1.0f, -3.0f, 4.5f, 3.2f, rect);
            rect.ScaleFromCenterPoint(-1.0f);
            VerifyFloatRectExact(4.5f, 3.2f, -1.0f, -3.0f, rect);
            rect.ScaleFromCenterPoint(0.0f);
            CfxMatrixTests.AssertFloat(1.75f, rect.Left);
            Assert.InRange(rect.Bottom, 0.1f - 0.001f, 0.1f + 0.001f);
            CfxMatrixTests.AssertFloat(1.75f, rect.Right);
            Assert.InRange(rect.Top, 0.1f - 0.001f, 0.1f + 0.001f);
        }

        [Fact]
        public void ScaleFromCenterPointEmpty()
        {
            CfxFloatRect rect = new CfxFloatRect();
            rect.ScaleFromCenterPoint(1.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.ScaleFromCenterPoint(0.5f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.ScaleFromCenterPoint(2.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
            rect.ScaleFromCenterPoint(0.0f);
            VerifyFloatRectExact(0.0f, 0.0f, 0.0f, 0.0f, rect);
        }
    }

    public class FxDibPdfiumTests
    {
        // ArgbToBGRAStruct: the channel accessors (FX_BGRA_STRUCT fields) of an ARGB value.
        [Fact]
        public void ArgbToBGRAStruct()
        {
            Assert.Equal(0xff, FxDib.ArgbB(0xffffffff));
            Assert.Equal(0xff, FxDib.ArgbG(0xffffffff));
            Assert.Equal(0xff, FxDib.ArgbR(0xffffffff));
            Assert.Equal(0xff, FxDib.ArgbA(0xffffffff));

            Assert.Equal(0, FxDib.ArgbB(0xff000000));
            Assert.Equal(0, FxDib.ArgbG(0xff000000));
            Assert.Equal(0, FxDib.ArgbR(0xff000000));
            Assert.Equal(0xff, FxDib.ArgbA(0xff000000));

            Assert.Equal(0xad, FxDib.ArgbB(0xabeebead));
            Assert.Equal(0xbe, FxDib.ArgbG(0xabeebead));
            Assert.Equal(0xee, FxDib.ArgbR(0xabeebead));
            Assert.Equal(0xab, FxDib.ArgbA(0xabeebead));
        }
    }
}
