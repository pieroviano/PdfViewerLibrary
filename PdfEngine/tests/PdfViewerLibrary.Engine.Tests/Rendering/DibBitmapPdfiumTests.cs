// Ported from: core/fxge/dib/cfx_dibitmap_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Skipped: the PDF_USE_SKIA premultiply tests and the *Simd* tests (Highway kernels are not ported).
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class DibBitmapPdfiumTests
    {
        private const int kApiWidth = 67;
        private const int kApiHeight = 2;

        private static bool Calc(int width, int height, FxDibFormat format, uint pitch, out uint outPitch, out long size)
        {
            return DibBitmap.CalculatePitchAndSize(width, height, format, pitch, out outPitch, out size);
        }

        private static bool CalcFails(int width, int height, FxDibFormat format, uint pitch)
        {
            uint p;
            long s;
            return !Calc(width, height, format, pitch, out p, out s);
        }

        // MakeApiPixel: B, G, R, A.
        private static byte[] MakeApiPixel(int row, int i)
        {
            return new byte[]
            {
                unchecked((byte)(10 + i + row)), unchecked((byte)(40 + i + row)),
                unchecked((byte)(70 + i + row)), unchecked((byte)(255 - 15 * i - 5 * row))
            };
        }

        private static byte MakeApiMask(int row, int i) { return unchecked((byte)(17 * i + 3 * row)); }

        [Fact]
        public void Create()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.False(bitmap.Create(400, 300, FxDibFormat.Invalid));

            bitmap = new DibBitmap();
            Assert.True(bitmap.Create(400, 300, FxDibFormat.Rgb1bpp));
        }

        [Fact]
        public void CalculatePitchAndSizeGood()
        {
            uint pitch;
            long size;
            Assert.True(Calc(100, 200, FxDibFormat.Bgra, 0, out pitch, out size));
            Assert.Equal(400u, pitch);
            Assert.Equal(80000L, size);

            Assert.True(Calc(100, 200, FxDibFormat.Rgb8bpp, 0, out pitch, out size));
            Assert.Equal(100u, pitch);
            Assert.Equal(20000L, size);

            Assert.True(Calc(100, 200, FxDibFormat.Bgra, 400, out pitch, out size));
            Assert.Equal(400u, pitch);
            Assert.Equal(80000L, size);

            Assert.True(Calc(100, 200, FxDibFormat.Bgra, 455, out pitch, out size));
            Assert.Equal(455u, pitch);
            Assert.Equal(91000L, size);
        }

        [Fact]
        public void CalculatePitchAndSizeBad()
        {
            int[][] badDimensions =
            {
                new[] { 0, 0 }, new[] { -1, -1 }, new[] { -1, 0 }, new[] { 0, -1 },
                new[] { 0, 200 }, new[] { 100, 0 }, new[] { -1, 200 }, new[] { 100, -1 },
            };
            foreach (int[] d in badDimensions)
            {
                Assert.True(CalcFails(d[0], d[1], FxDibFormat.Bgra, 0));
                Assert.True(CalcFails(d[0], d[1], FxDibFormat.Bgra, 1));
            }

            Assert.True(CalcFails(100, 200, FxDibFormat.Invalid, 0));
            Assert.True(CalcFails(100, 200, FxDibFormat.Invalid, 800));

            // Width too wide for claimed pitch.
            Assert.True(CalcFails(101, 200, FxDibFormat.Bgra, 400));

            // Overflow cases with calculated pitch.
            Assert.True(CalcFails(1073747000, 1, FxDibFormat.Bgra, 0));
            Assert.True(CalcFails(1048576, 1024, FxDibFormat.Bgra, 0));
            Assert.True(CalcFails(4194304, 1024, FxDibFormat.Rgb8bpp, 0));

            // Overflow cases with provided pitch (2147484000u does not fit an int width, as in PDFium's int parameter).
            Assert.True(CalcFails(unchecked((int)2147484000u), 1, FxDibFormat.Bgra, 2147484000u));
            Assert.True(CalcFails(1048576, 1024, FxDibFormat.Bgra, 4194304));
            Assert.True(CalcFails(4194304, 1024, FxDibFormat.Rgb8bpp, 4194304));
        }

        [Fact]
        public void CalculatePitchAndSizeBoundary()
        {
            uint pitch;
            long size;
            Assert.True(Calc(536870911, 4, FxDibFormat.Rgb8bpp, 0, out pitch, out size));
            Assert.Equal(536870912u, pitch);
            Assert.Equal(2147483648L, size);
            Assert.True(CalcFails(536870912, 4, FxDibFormat.Rgb8bpp, 0));

            Assert.True(Calc(68174084, 63, FxDibFormat.Rgb8bpp, 0, out pitch, out size));
            Assert.Equal(68174084u, pitch);
            Assert.Equal(4294967292L, size);
            Assert.True(CalcFails(68174085, 63, FxDibFormat.Rgb8bpp, 0));
        }

        [Fact]
        public void GetScanlineAsWith24Bpp()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(3, 3, FxDibFormat.Bgr));
            Assert.Equal(3, bitmap.Width);
            Assert.Equal(12u, bitmap.Pitch);
            // The buffer holds Height * Pitch bytes in use (36); scanlines start at line * pitch.
            Assert.True(bitmap.GetBuffer().Length >= 36);
            int off;
            bitmap.GetScanline(0, out off);
            Assert.Equal(0, off);
            bitmap.GetScanline(2, out off);
            Assert.Equal(24, off);
        }

        [Fact]
        public void ConvertFormatBgrToBgra()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 1, FxDibFormat.Bgr));
            byte[] bgr = { 11, 22, 33, 44, 55, 66 };
            for (int i = 0; i < 6; i++) DibTestHelpers.SetByte(bitmap, 0, i, bgr[i]);

            Assert.True(bitmap.ConvertFormat(FxDibFormat.Bgra));
            Assert.Equal(2, bitmap.Width);
            Assert.Equal(1, bitmap.Height);
            Assert.Equal(FxDibFormat.Bgra, bitmap.Format);
            Assert.Equal(new byte[] { 11, 22, 33, 255, 44, 55, 66, 255 }, DibTestHelpers.Row8(bitmap, 0, 8));
        }

        [Fact]
        public void MultiplyAlphaMaskFromBgrx()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(2, 1, FxDibFormat.Bgrx));
            byte[] px = { 10, 20, 30, 0, 40, 50, 60, 0 };
            for (int i = 0; i < 8; i++) DibTestHelpers.SetByte(bitmap, 0, i, px[i]);

            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(2, 1, FxDibFormat.Mask8bpp));
            DibTestHelpers.SetByte(mask, 0, 0, 0x12);
            DibTestHelpers.SetByte(mask, 0, 1, 0x34);

            Assert.True(bitmap.MultiplyAlphaMask(mask));
            Assert.Equal(2, bitmap.Width);
            Assert.Equal(1, bitmap.Height);
            Assert.Equal(FxDibFormat.Bgra, bitmap.Format);
            Assert.Equal(new byte[] { 10, 20, 30, 0x12, 40, 50, 60, 0x34 }, DibTestHelpers.Row8(bitmap, 0, 8));
        }

        [Fact]
        public void MultiplyAlphaOnBgra()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(kApiWidth, kApiHeight, FxDibFormat.Bgra));
            for (int row = 0; row < kApiHeight; ++row)
            {
                for (int i = 0; i < kApiWidth; ++i)
                {
                    byte[] px = MakeApiPixel(row, i);
                    for (int c = 0; c < 4; c++) DibTestHelpers.SetByte(bitmap, row, i * 4 + c, px[c]);
                }
            }

            const int kBitmapAlpha = 127;  // uint8_t(0.5f * 255.0f)
            Assert.True(bitmap.MultiplyAlpha(0.5f));

            Assert.Equal(FxDibFormat.Bgra, bitmap.Format);
            for (int row = 0; row < kApiHeight; ++row)
            {
                for (int i = 0; i < kApiWidth; ++i)
                {
                    byte[] expected = MakeApiPixel(row, i);
                    expected[3] = (byte)(expected[3] * kBitmapAlpha / 255);
                    for (int c = 0; c < 4; c++)
                    {
                        Assert.True(expected[c] == DibTestHelpers.GetByte(bitmap, row, i * 4 + c),
                                    "row " + row + " pixel " + i + " channel " + c);
                    }
                }
            }
        }

        [Fact]
        public void MultiplyAlphaMaskOnBgra()
        {
            DibBitmap bitmap = new DibBitmap();
            Assert.True(bitmap.Create(kApiWidth, kApiHeight, FxDibFormat.Bgra));
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(kApiWidth, kApiHeight, FxDibFormat.Mask8bpp));
            for (int row = 0; row < kApiHeight; ++row)
            {
                for (int i = 0; i < kApiWidth; ++i)
                {
                    byte[] px = MakeApiPixel(row, i);
                    for (int c = 0; c < 4; c++) DibTestHelpers.SetByte(bitmap, row, i * 4 + c, px[c]);
                    DibTestHelpers.SetByte(mask, row, i, MakeApiMask(row, i));
                }
            }

            Assert.True(bitmap.MultiplyAlphaMask(mask));

            Assert.Equal(FxDibFormat.Bgra, bitmap.Format);
            for (int row = 0; row < kApiHeight; ++row)
            {
                for (int i = 0; i < kApiWidth; ++i)
                {
                    byte[] expected = MakeApiPixel(row, i);
                    expected[3] = (byte)(expected[3] * MakeApiMask(row, i) / 255);
                    for (int c = 0; c < 4; c++)
                    {
                        Assert.True(expected[c] == DibTestHelpers.GetByte(bitmap, row, i * 4 + c),
                                    "row " + row + " pixel " + i + " channel " + c);
                    }
                }
            }
        }
    }
}
