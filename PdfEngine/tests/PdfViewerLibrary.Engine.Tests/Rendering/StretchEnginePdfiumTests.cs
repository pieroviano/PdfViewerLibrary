// Ported from: core/fxge/dib/cstretchengine_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Skipped: OverflowInCtor (needs CPDF_DIB) and the Highway StretchHorzRun*Simd kernel tests.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class StretchEnginePdfiumTests
    {
        private const uint kTooBigSrcLen = 20;
        private const uint kTooBigDestLen = 32 * 1024 * 1024 + 1;

        // Captures the scanlines StretchVert() composes (ScanlineRecorder).
        private sealed class ScanlineRecorder : IScanlineComposer
        {
            private readonly Dictionary<int, byte[]> _rows = new Dictionary<int, byte[]>();

            public void ComposeScanline(int line, byte[] scanline, int offset)
            {
                byte[] copy = new byte[scanline.Length - offset];
                System.Array.Copy(scanline, offset, copy, 0, copy.Length);
                _rows[line] = copy;
            }

            public bool SetInfo(int width, int height, FxDibFormat srcFormat, uint[] srcPalette)
            {
                return true;
            }

            public bool HasRow(int line) { return _rows.ContainsKey(line); }

            public bool RowIsAllZero(int line)
            {
                foreach (byte b in _rows[line])
                {
                    if (b != 0) return false;
                }
                return true;
            }
        }

        private static uint PixelWeightSum(StretchEngine.PixelWeight weights)
        {
            uint sum = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                sum = unchecked(sum + weights.Weights[weights.WeightOffset + i]);
            }
            return sum;
        }

        private static void ExecuteOneStretchTest(int destWidth, int srcWidth, FxDibResampleOptions options)
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(destWidth, 0, destWidth, srcWidth, 0, srcWidth, options));
            for (int i = 0; i < destWidth; ++i)
            {
                Assert.True(StretchEngine.FixedPointOne == PixelWeightSum(table.GetPixelWeight(i)),
                            "for { " + srcWidth + ", " + destWidth + " } at " + i);
            }
        }

        private static void ExecuteOneReversedStretchTest(int destWidth, int srcWidth, FxDibResampleOptions options)
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(-destWidth, 0, destWidth, srcWidth, 0, srcWidth, options));
            for (int i = 0; i < destWidth; ++i)
            {
                Assert.True(StretchEngine.FixedPointOne == PixelWeightSum(table.GetPixelWeight(i)),
                            "for { " + srcWidth + ", " + destWidth + " } at " + i + " (reversed)");
            }
        }

        private static void ExecuteStretchTests(FxDibResampleOptions options)
        {
            int[] destWidths = { 1, 2, 337, 512, 808, 2550 };
            int[] srcWidths = { 1, 2, 187, 256, 809, 1110 };
            foreach (int srcWidth in srcWidths)
            {
                foreach (int destWidth in destWidths)
                {
                    ExecuteOneStretchTest(destWidth, srcWidth, options);
                    ExecuteOneReversedStretchTest(destWidth, srcWidth, options);
                }
            }
        }

        private static FxDibResampleOptions Options(bool noSmoothing, bool bilinear)
        {
            FxDibResampleOptions o = new FxDibResampleOptions();
            o.NoSmoothing = noSmoothing;
            o.InterpolateBilinear = bilinear;
            return o;
        }

        [Fact]
        public void WeightRounding() { ExecuteStretchTests(Options(false, false)); }

        [Fact]
        public void WeightRoundingNoSmoothing() { ExecuteStretchTests(Options(true, false)); }

        [Fact]
        public void WeightRoundingBilinear() { ExecuteStretchTests(Options(false, true)); }

        [Fact]
        public void WeightRoundingNoSmoothingBilinear() { ExecuteStretchTests(Options(true, true)); }

        private static void RunZeroLengthSrc(FxDibResampleOptions options)
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(100, 0, 100, 0, 0, 0, options));
        }

        [Fact]
        public void ZeroLengthSrc() { RunZeroLengthSrc(Options(false, false)); }

        [Fact]
        public void ZeroLengthSrcNoSmoothing() { RunZeroLengthSrc(Options(true, false)); }

        [Fact]
        public void ZeroLengthSrcBilinear() { RunZeroLengthSrc(Options(false, true)); }

        [Fact]
        public void ZeroLengthSrcNoSmoothingBilinear() { RunZeroLengthSrc(Options(true, true)); }

        [Fact]
        public void EmptySourceRangeDownscale()
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(1, 0, 1, 100, 0, 0, new FxDibResampleOptions()));
            Assert.Equal(0u, PixelWeightSum(table.GetPixelWeight(0)));
        }

        [Fact]
        public void MirroredDestinationEmptySourceClip()
        {
            DibBitmap source = new DibBitmap();
            Assert.True(source.Create(100, 50, FxDibFormat.Bgra));
            StretchEngine engine = new StretchEngine(null, FxDibFormat.Bgra, -100, 50, new FxRect(100, 0, 200, 50),
                                                     source, new FxDibResampleOptions());
            Assert.True(engine.StartStretchHorz());
        }

        [Fact]
        public void EmptySourceClipAtRightEdge()
        {
            DibBitmap source = new DibBitmap();
            Assert.True(source.Create(100, 50, FxDibFormat.Bgra));
            StretchEngine engine = new StretchEngine(null, FxDibFormat.Bgra, 100, 50, new FxRect(100, 0, 200, 50),
                                                     source, new FxDibResampleOptions());
            Assert.True(engine.StartStretchHorz());
            Assert.False(engine.ContinueStretchHorz());
        }

        [Fact]
        public void EmptySourceRangeInVerticalPass()
        {
            DibBitmap source = new DibBitmap();
            Assert.True(source.Create(100, 50, FxDibFormat.Bgr));
            source.Clear(0xffffffff);

            ScanlineRecorder recorder = new ScanlineRecorder();
            StretchEngine engine = new StretchEngine(recorder, FxDibFormat.Bgr, 100, -50, new FxRect(0, 25, 100, 75),
                                                     source, Options(true, false));
            Assert.True(engine.StartStretchHorz());
            Assert.False(engine.ContinueStretchHorz());
            engine.StretchVert();

            for (int line = 0; line < 25; ++line)
            {
                Assert.True(recorder.HasRow(line), "line " + line);
                Assert.False(recorder.RowIsAllZero(line), "line " + line);
            }
            for (int line = 25; line < 50; ++line)
            {
                Assert.True(recorder.HasRow(line), "line " + line);
                Assert.True(recorder.RowIsAllZero(line), "line " + line);
            }
        }

        [Fact]
        public void ZeroLengthDest()
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(0, 0, 0, 100, 0, 100, new FxDibResampleOptions()));
        }

        [Fact]
        public void TooManyWeights()
        {
            StretchEngine.WeightTable table = new StretchEngine.WeightTable();
            Assert.False(table.CalculateWeights((int)kTooBigDestLen, 0, (int)kTooBigDestLen, (int)kTooBigSrcLen, 0,
                                                (int)kTooBigSrcLen, new FxDibResampleOptions()));
        }
    }
}
