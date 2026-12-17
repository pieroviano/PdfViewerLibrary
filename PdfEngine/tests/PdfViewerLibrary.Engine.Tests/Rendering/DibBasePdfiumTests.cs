// Ported from: core/fxge/dib/cfx_dibbase_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
using System;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    internal static class DibTestHelpers
    {
        public static byte GetByte(DibBase b, int row, int i)
        {
            int off;
            byte[] buf = b.GetScanline(row, out off);
            return buf[off + i];
        }

        public static void SetByte(DibBitmap b, int row, int i, byte v)
        {
            int off;
            byte[] buf = b.GetScanline(row, out off);
            buf[off + i] = v;
        }

        public static uint GetU32(DibBase b, int row, int i)
        {
            int off;
            byte[] buf = b.GetScanline(row, out off);
            return BitConverter.ToUInt32(buf, off + i * 4);
        }

        public static void SetU32(DibBitmap b, int row, int i, uint v)
        {
            int off;
            byte[] buf = b.GetScanline(row, out off);
            byte[] bytes = BitConverter.GetBytes(v);
            Buffer.BlockCopy(bytes, 0, buf, off + i * 4, 4);
        }

        public static uint[] Row32(DibBase b, int row, int count)
        {
            uint[] r = new uint[count];
            for (int i = 0; i < count; i++) r[i] = GetU32(b, row, i);
            return r;
        }

        public static byte[] Row8(DibBase b, int row, int count)
        {
            byte[] r = new byte[count];
            for (int i = 0; i < count; i++) r[i] = GetByte(b, row, i);
            return r;
        }
    }

    public class DibBasePdfiumTests
    {
        private struct Input
        {
            public CfxPoint SrcTopLeft;
            public CfxSize SrcSize;
            public CfxPoint DestTopLeft;
            public CfxSize OverlapSize;

            public Input(int sx, int sy, int sw, int sh, int dx, int dy, int ow, int oh)
            {
                SrcTopLeft = new CfxPoint(sx, sy);
                SrcSize = new CfxSize(sw, sh);
                DestTopLeft = new CfxPoint(dx, dy);
                OverlapSize = new CfxSize(ow, oh);
            }
        }

        private static void RunOverlapRectTest(DibBitmap bitmap, Input input, bool expectSuccess, int esx, int esy,
                                               int edx, int edy, int eow, int eoh)
        {
            int srcLeft = input.SrcTopLeft.X;
            int srcTop = input.SrcTopLeft.Y;
            int destLeft = input.DestTopLeft.X;
            int destTop = input.DestTopLeft.Y;
            int overlapWidth = input.OverlapSize.Width;
            int overlapHeight = input.OverlapSize.Height;

            bool success = bitmap.GetOverlapRect(ref destLeft, ref destTop, ref overlapWidth, ref overlapHeight,
                                                 input.SrcSize.Width, input.SrcSize.Height, ref srcLeft, ref srcTop, null);
            Assert.Equal(expectSuccess, success);
            if (expectSuccess)
            {
                Assert.Equal(esx, srcLeft);
                Assert.Equal(esy, srcTop);
                Assert.Equal(edx, destLeft);
                Assert.Equal(edy, destTop);
                Assert.Equal(eow, overlapWidth);
                Assert.Equal(eoh, overlapHeight);
            }
        }

        private static DibBitmap New1bpp()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(400, 300, FxDibFormat.Rgb1bpp));
            return bitmap;
        }

        [Fact]
        public void GetOverlapRectTrivialOverlap()
        {
            RunOverlapRectTest(New1bpp(), new Input(0, 0, 400, 300, 0, 0, 400, 300), true, 0, 0, 0, 0, 400, 300);
        }

        [Fact]
        public void GetOverlapRectOverlapNoLimit()
        {
            RunOverlapRectTest(New1bpp(), new Input(35, 41, 400, 300, 123, 137, 200, 100), true, 35, 41, 123, 137, 200, 100);
        }

        [Fact]
        public void GetOverlapRectOverlapLimitedBySource()
        {
            RunOverlapRectTest(New1bpp(), new Input(141, 154, 400, 300, 35, 41, 270, 160), true, 141, 154, 35, 41, 259, 146);
        }

        [Fact]
        public void GetOverlapRectOverlapLimitedByDestination()
        {
            RunOverlapRectTest(New1bpp(), new Input(35, 41, 400, 300, 123, 137, 280, 170), true, 35, 41, 123, 137, 277, 163);
        }

        [Fact]
        public void GetOverlapRectBadInputs()
        {
            DibBitmap bitmap = New1bpp();
            Input[] emptyInputs =
            {
                new Input(0, 0, 0, 0, 0, 0, 400, 300),      // Empty source rect.
                new Input(0, 0, 400, 300, 0, 0, 0, 0),      // Empty overlap size.
                new Input(-400, 0, 400, 300, 0, 0, 400, 300), // Source out of bounds on x-axis.
            };
            foreach (Input input in emptyInputs)
            {
                RunOverlapRectTest(bitmap, input, false, 0, 0, 0, 0, 0, 0);
            }

            Input[] outOfBoundInputs =
            {
                new Input(400, 0, 400, 300, 0, 0, 400, 300),
                new Input(0, 300, 400, 300, 0, 0, 400, 300),
                new Input(0, -300, 400, 300, 0, 0, 400, 300),
                new Input(0, 0, 400, 300, -400, 0, 400, 300),
                new Input(0, 0, 400, 300, 400, 0, 400, 300),
                new Input(0, 0, 400, 300, 0, -300, 400, 300),
                new Input(0, 0, 400, 300, 0, 300, 400, 300),
            };
            foreach (Input input in outOfBoundInputs)
            {
                RunOverlapRectTest(bitmap, input, false, 0, 0, 0, 0, 0, 0);
            }
        }

        [Fact]
        public void SwapXY8Bpp()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(3, 2, FxDibFormat.Mask8bpp));
            byte[] vals = { 10, 20, 30, 40, 50, 60 };
            for (int i = 0; i < 6; i++) DibTestHelpers.SetByte(src, i / 3, i % 3, vals[i]);

            // Expected (x, y) -> value for each of ff, tf, ft, tt: rows of the 2x3 result.
            byte[][] expected =
            {
                new byte[] { 10, 40, 20, 50, 30, 60 },  // ff
                new byte[] { 40, 10, 50, 20, 60, 30 },  // tf
                new byte[] { 30, 60, 20, 50, 10, 40 },  // ft
                new byte[] { 60, 30, 50, 20, 40, 10 },  // tt
            };
            bool[][] flips = { new[] { false, false }, new[] { true, false }, new[] { false, true }, new[] { true, true } };
            for (int k = 0; k < 4; k++)
            {
                DibBitmap r = src.SwapXY(flips[k][0], flips[k][1]);
                Assert.NotNull(r);
                Assert.Equal(2, r.Width);
                Assert.Equal(3, r.Height);
                for (int row = 0; row < 3; row++)
                {
                    Assert.Equal(expected[k][row * 2], DibTestHelpers.GetByte(r, row, 0));
                    Assert.Equal(expected[k][row * 2 + 1], DibTestHelpers.GetByte(r, row, 1));
                }
            }
        }

        [Fact]
        public void SwapXY32Bpp()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(3, 2, FxDibFormat.Bgra));
            DibTestHelpers.SetU32(src, 0, 0, 0x11223301u);
            DibTestHelpers.SetU32(src, 0, 1, 0x11223302u);
            DibTestHelpers.SetU32(src, 0, 2, 0x11223303u);
            DibTestHelpers.SetU32(src, 1, 0, 0x44556604u);
            DibTestHelpers.SetU32(src, 1, 1, 0x44556605u);
            DibTestHelpers.SetU32(src, 1, 2, 0x44556606u);

            uint[][] expected =
            {
                new uint[] { 0x11223301u, 0x44556604u, 0x11223302u, 0x44556605u, 0x11223303u, 0x44556606u },
                new uint[] { 0x44556604u, 0x11223301u, 0x44556605u, 0x11223302u, 0x44556606u, 0x11223303u },
                new uint[] { 0x11223303u, 0x44556606u, 0x11223302u, 0x44556605u, 0x11223301u, 0x44556604u },
                new uint[] { 0x44556606u, 0x11223303u, 0x44556605u, 0x11223302u, 0x44556604u, 0x11223301u },
            };
            bool[][] flips = { new[] { false, false }, new[] { true, false }, new[] { false, true }, new[] { true, true } };
            for (int k = 0; k < 4; k++)
            {
                DibBitmap r = src.SwapXY(flips[k][0], flips[k][1]);
                Assert.NotNull(r);
                Assert.Equal(2, r.Width);
                Assert.Equal(3, r.Height);
                for (int row = 0; row < 3; row++)
                {
                    Assert.Equal(expected[k][row * 2], DibTestHelpers.GetU32(r, row, 0));
                    Assert.Equal(expected[k][row * 2 + 1], DibTestHelpers.GetU32(r, row, 1));
                }
            }
        }

        [Fact]
        public void CloneAlphaMask()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(2, 1, FxDibFormat.Bgra));
            byte[] px = { 1, 2, 3, 0xaa, 4, 5, 6, 0x55 };
            for (int i = 0; i < 8; i++) DibTestHelpers.SetByte(src, 0, i, px[i]);

            DibBitmap mask = src.CloneAlphaMask();
            Assert.NotNull(mask);
            Assert.Equal(2, mask.Width);
            Assert.Equal(1, mask.Height);
            Assert.Equal(FxDibFormat.Mask8bpp, mask.Format);
            Assert.Equal(0xaa, DibTestHelpers.GetByte(mask, 0, 0));
            Assert.Equal(0x55, DibTestHelpers.GetByte(mask, 0, 1));
        }

        [Fact]
        public void ConvertToBgrFromBgra()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(2, 1, FxDibFormat.Bgra));
            byte[] px = { 10, 20, 30, 0x80, 40, 50, 60, 0xff };
            for (int i = 0; i < 8; i++) DibTestHelpers.SetByte(src, 0, i, px[i]);

            DibBitmap bgr = src.ConvertTo(FxDibFormat.Bgr);
            Assert.NotNull(bgr);
            Assert.Equal(2, bgr.Width);
            Assert.Equal(1, bgr.Height);
            Assert.Equal(FxDibFormat.Bgr, bgr.Format);
            Assert.Equal(new byte[] { 10, 20, 30, 40, 50, 60 }, DibTestHelpers.Row8(bgr, 0, 6));
        }

        [Fact]
        public void StretchToEmpty()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 3, FxDibFormat.Bgra));

            Assert.Null(bitmap.StretchTo(0, 3, new FxDibResampleOptions(), null));
            Assert.Null(bitmap.StretchTo(2, 0, new FxDibResampleOptions(), null));
            Assert.Null(bitmap.StretchTo(4, 6, new FxDibResampleOptions(), new FxRect(10, 10, 20, 20)));
        }

        [Fact]
        public void StretchToMaskFlipAndClip()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 2, FxDibFormat.Mask8bpp));
            DibTestHelpers.SetByte(bitmap, 0, 0, 0x10);
            DibTestHelpers.SetByte(bitmap, 0, 1, 0x20);
            DibTestHelpers.SetByte(bitmap, 1, 0, 0x30);
            DibTestHelpers.SetByte(bitmap, 1, 1, 0x40);

            DibBitmap result = bitmap.StretchTo(-4, 2, new FxDibResampleOptions(), new FxRect(1, 0, 3, 2));
            Assert.NotNull(result);
            Assert.Equal(2, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(FxDibFormat.Mask8bpp, result.Format);
            Assert.Equal(new byte[] { 0x1c, 0x14 }, DibTestHelpers.Row8(result, 0, 2));
            Assert.Equal(new byte[] { 0x3c, 0x34 }, DibTestHelpers.Row8(result, 1, 2));
        }

        [Fact]
        public void StretchToGrayscale()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 2, FxDibFormat.Rgb8bpp));
            DibTestHelpers.SetByte(bitmap, 0, 0, 0x10);
            DibTestHelpers.SetByte(bitmap, 0, 1, 0x20);
            DibTestHelpers.SetByte(bitmap, 1, 0, 0x30);
            DibTestHelpers.SetByte(bitmap, 1, 1, 0x40);

            DibBitmap result = bitmap.StretchTo(4, -2, new FxDibResampleOptions(), null);
            Assert.NotNull(result);
            Assert.Equal(4, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(FxDibFormat.Rgb8bpp, result.Format);
            Assert.False(result.HasPalette);
            Assert.Equal(new byte[] { 0x30, 0x34, 0x3c, 0x40 }, DibTestHelpers.Row8(result, 0, 4));
            Assert.Equal(new byte[] { 0x10, 0x14, 0x1c, 0x20 }, DibTestHelpers.Row8(result, 1, 4));
        }

        [Fact]
        public void StretchToBgra()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 1, FxDibFormat.Bgra));
            DibTestHelpers.SetU32(bitmap, 0, 0, 0xff112233);
            DibTestHelpers.SetU32(bitmap, 0, 1, 0xff445566);

            DibBitmap result = bitmap.StretchTo(4, 2, new FxDibResampleOptions(), null);
            Assert.NotNull(result);
            Assert.Equal(4, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(FxDibFormat.Bgra, result.Format);
            uint[] expected = { 0xff112233, 0xff112233, 0xff445566, 0xff445566 };
            Assert.Equal(expected, DibTestHelpers.Row32(result, 0, 4));
            Assert.Equal(expected, DibTestHelpers.Row32(result, 1, 4));
        }

        [Fact]
        public void TransformToEmpty()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 3, FxDibFormat.Bgra));

            int left, top;
            DibBitmap result = bitmap.TransformTo(new CfxMatrix(0, 0, 0, 0, 10, 20), out left, out top);
            Assert.Null(result);
            Assert.Equal(0, left);
            Assert.Equal(0, top);
        }

        [Fact]
        public void TransformToMaskRotate90()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 3, FxDibFormat.Mask8bpp));
            byte[] vals = { 0x10, 0x20, 0x30, 0x40, 0x50, 0x60 };
            for (int i = 0; i < 6; i++) DibTestHelpers.SetByte(bitmap, i / 2, i % 2, vals[i]);

            int left, top;
            DibBitmap result = bitmap.TransformTo(new CfxMatrix(0, 2, 3, 0, -5, 7), out left, out top);
            Assert.NotNull(result);
            Assert.Equal(-5, left);
            Assert.Equal(7, top);
            Assert.Equal(3, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(FxDibFormat.Mask8bpp, result.Format);
            Assert.Equal(new byte[] { 0x50, 0x30, 0x10 }, DibTestHelpers.Row8(result, 0, 3));
            Assert.Equal(new byte[] { 0x60, 0x40, 0x20 }, DibTestHelpers.Row8(result, 1, 3));
        }

        [Fact]
        public void TransformToBgraScaleAndTranslate()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 1, FxDibFormat.Bgra));
            DibTestHelpers.SetU32(bitmap, 0, 0, 0xff112233);
            DibTestHelpers.SetU32(bitmap, 0, 1, 0xff445566);

            int left, top;
            DibBitmap result = bitmap.TransformTo(new CfxMatrix(4, 0, 0, -2, 10, 22), out left, out top);
            Assert.NotNull(result);
            Assert.Equal(10, left);
            Assert.Equal(20, top);
            Assert.Equal(4, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(FxDibFormat.Bgra, result.Format);
            uint[] expected = { 0xff112233, 0xff112233, 0xff445566, 0xff445566 };
            Assert.Equal(expected, DibTestHelpers.Row32(result, 0, 4));
            Assert.Equal(expected, DibTestHelpers.Row32(result, 1, 4));
        }

        [Fact]
        public void TransformToNearlySingularMatrix()
        {
            FxDibFormat[] formats = { FxDibFormat.Mask8bpp, FxDibFormat.Bgra };
            foreach (FxDibFormat format in formats)
            {
                DibBitmap bitmap = new DibBitmap();
                Assert.True(bitmap.Create(2, 2, format));
                bitmap.Clear(0xff112233);

                int left, top;
                DibBitmap result = bitmap.TransformTo(new CfxMatrix(10.0f, 10.0f, 10.00001f, 10.0f, 0.0f, 0.0f),
                                                      out left, out top);
                Assert.NotNull(result);
                Assert.Equal(0, left);
                Assert.Equal(0, top);
                Assert.Equal(21, result.Width);
                Assert.Equal(20, result.Height);
                Assert.Equal(format, result.Format);
            }
        }

        [Fact]
        public void OverflowingDimensions()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 2, FxDibFormat.Bgra));
            bitmap.Clear(0xff112233);

            FxRect clip = new FxRect(0, 0, 10, 10);
            CfxMatrix[] matrices =
            {
                new CfxMatrix(10.0f, 0.0f, 0.0f, -2147483648.0f, 0.0f, 1000000000.0f),
                new CfxMatrix(10.0f, 0.0f, 0.0f, 2147483648.0f, 0.0f, -1000000000.0f),
                new CfxMatrix(2147483648.0f, 0.0f, 0.0f, 10.0f, -1000000000.0f, 0.0f),
                new CfxMatrix(-2147483648.0f, 0.0f, 0.0f, 10.0f, 1000000000.0f, 0.0f),
                new CfxMatrix(1.6e9f, 1.6e9f, 0.0f, 10.0f, 0.0f, 0.0f),
                new CfxMatrix(10.0f, 0.0f, 1.6e9f, 1.6e9f, 0.0f, 0.0f),
            };
            foreach (CfxMatrix matrix in matrices)
            {
                ImageTransformer transformer = new ImageTransformer(bitmap, matrix, new FxDibResampleOptions(), clip);
                Assert.False(transformer.Continue());
                Assert.Null(transformer.DetachBitmap());
            }
        }

        // Pins the bit-by-bit 1 bpp ClipTo at a non byte-aligned left edge (documented deviation from PDFium's
        // native-endian 32-bit word shifts, which scramble the bit order on little-endian hosts).
        [Fact]
        public void ClipTo1BppAtNonByteAlignedLeft()
        {
            DibBitmap src = new DibBitmap();
            Assert.True(src.Create(16, 1, FxDibFormat.Rgb1bpp));
            DibTestHelpers.SetByte(src, 0, 0, 0xB3);  // 10110011
            DibTestHelpers.SetByte(src, 0, 1, 0x5C);  // 01011100

            DibBitmap clipped = src.ClipTo(new FxRect(3, 0, 11, 1));
            Assert.NotNull(clipped);
            Assert.Equal(8, clipped.Width);
            Assert.Equal(1, clipped.Height);
            Assert.Equal(0x9A, DibTestHelpers.GetByte(clipped, 0, 0));  // bits 3..10 = 10011010

            clipped = src.ClipTo(new FxRect(5, 0, 14, 1));
            Assert.NotNull(clipped);
            Assert.Equal(9, clipped.Width);
            // bits 5..13 = 0 1 1 | 0 1 0 1 1 1 -> 011 010111 -> 01101011 1(0000000)
            Assert.Equal(0x6B, DibTestHelpers.GetByte(clipped, 0, 0));
            Assert.Equal(0x80, DibTestHelpers.GetByte(clipped, 0, 1));
        }
    }
}
