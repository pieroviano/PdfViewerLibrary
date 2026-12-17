// Tests for the DCTDecode stream ported from pdf.js src/core/jpeg_stream.js (v3.11.174, commit ce871674), Apache-2.0.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    public class JpegStreamTests
    {
        private static int DcFor(int v) { return 8 * (v - 128); }

        private static byte[] Gray(int w = 16, int h = 8, int value = 60)
        {
            return new TestJpegBuilder { Width = w, Height = h, Dc = (c, r, col) => DcFor(col == 0 ? value : 200) }.Build();
        }

        private static byte[] Rgb(int? adobe = null)
        {
            return new TestJpegBuilder
            {
                Width = 8, Height = 8, Components = 3, AdobeTransform = adobe,
                Dc = (c, r, col) => DcFor(c == 0 ? 120 : c == 1 ? 90 : 200)
            }.Build();
        }

        private static JpegStream Stream(byte[] jpeg, Dict dict = null, Dict @params = null)
        {
            var s = new Core.Stream(jpeg, 0, jpeg.Length, dict ?? new Dict());
            return new JpegStream(s, jpeg.Length, @params);
        }

        private static List<object> List(params object[] items) { return new List<object>(items); }

        [Fact]
        public void RegisteredUnderDctDecodeAndItsAbbreviation()
        {
            Assert.True(FilterFactory.IsRegistered("DCTDecode"));
            Assert.True(FilterFactory.IsRegistered("DCT"));
            byte[] jpeg = Gray();
            foreach (string name in new[] { "DCTDecode", "DCT" })
            {
                BaseStream s = FilterFactory.Create(new Core.Stream(jpeg), name, jpeg.Length, null);
                Assert.IsType<JpegStream>(s);
                Assert.True(s.IsImageStream);
                byte[] data = s.GetBytes();
                Assert.Equal(16 * 8, data.Length);
                Assert.Equal(60, data[0]);
                Assert.Equal(200, data[8]);
            }
        }

        [Fact]
        public void KnownEmptyLength_YieldsNullStream()
        {
            BaseStream s = FilterFactory.Create(new Core.Stream(Gray()), "DCTDecode", 0, null);
            Assert.IsType<NullStream>(s);
        }

        [Fact]
        public void Reads_AreRepeatableAndByteWise()
        {
            JpegStream s = Stream(Gray());
            Assert.Equal(60, s.GetByte());
            Assert.Equal(60, s.GetByte());
            Assert.Equal(16 * 8, s.Length);
            Assert.True(s.Eof);
            s.Reset();
            byte[] all = s.GetBytes();
            Assert.Equal(128, all.Length);
            Assert.Equal(-1, s.GetByte());
            Assert.Same(s.Source, s.Source);
        }

        [Fact]
        public void JunkBeforeSoi_IsSkipped()
        {
            byte[] jpeg = Gray();
            var junk = new byte[jpeg.Length + 3];
            junk[0] = 0x41;
            junk[1] = 0x42;
            junk[2] = 0x20;
            Array.Copy(jpeg, 0, junk, 3, jpeg.Length);
            byte[] data = Stream(junk).GetBytes();
            Assert.Equal(128, data.Length);
            Assert.Equal(60, data[0]);
        }

        [Fact]
        public void ForceRgb_AndForceRgba_ChangeTheOutputLayout()
        {
            JpegStream rgb = Stream(Gray());
            rgb.ForceRGB = true;
            Assert.Equal(16 * 8 * 3, rgb.GetBytes().Length);
            JpegStream rgba = Stream(Gray());
            rgba.ForceRGBA = true;
            byte[] data = rgba.GetBytes();
            Assert.Equal(16 * 8 * 4, data.Length);
            Assert.Equal(new byte[] { 60, 60, 60, 255 }, new[] { data[0], data[1], data[2], data[3] });
        }

        [Fact]
        public void DecodeArray_IsOnlyUsedWhenRgbIsForced()
        {
            var dict = new Dict();
            dict.Set("Decode", List(1, 0));
            dict.Set("BitsPerComponent", 8);
            Assert.Equal(60, Stream(Gray(), dict).GetBytes()[0]);
            JpegStream forced = Stream(Gray(), dict);
            forced.ForceRGB = true;
            byte[] data = forced.GetBytes();
            Assert.Equal(255 - 60, data[0]);
            Assert.Equal(255 - 200, data[3 * 8]);
        }

        [Fact]
        public void IdentityDecodeArray_DoesNotChangeTheData()
        {
            var dict = new Dict();
            dict.Set("D", List(0, 1));
            JpegStream s = Stream(Gray(), dict);
            s.ForceRGB = true;
            Assert.Equal(60, s.GetBytes()[0]);
        }

        [Fact]
        public void DecodeArray_WithTooFewEntries_ZeroesTheMissingComponents()
        {
            // pdf.js reads undefined transform entries, which clamp to 0.
            var dict = new Dict();
            dict.Set("Decode", List(1, 0));
            JpegStream s = Stream(Rgb(0), dict);
            s.ForceRGB = true;
            byte[] data = s.GetBytes();
            Assert.Equal(255 - 120, data[0]);
            Assert.Equal(0, data[1]);
            Assert.Equal(0, data[2]);
        }

        [Fact]
        public void ColorTransformParameter_IsHonoured()
        {
            var p = new Dict();
            p.Set("ColorTransform", 0);
            byte[] raw = Stream(Rgb(), null, p).GetBytes();
            Assert.Equal(new byte[] { 120, 90, 200 }, new[] { raw[0], raw[1], raw[2] });
            byte[] conv = Stream(Rgb()).GetBytes();
            Assert.NotEqual(120, (int)conv[0]);
            // Non-integer values are ignored.
            var p2 = new Dict();
            p2.Set("ColorTransform", 0.5);
            Assert.Equal(conv, Stream(Rgb(), null, p2).GetBytes());
        }

        [Fact]
        public void DrawSize_ScalesTheOutput()
        {
            JpegStream s = Stream(Gray());
            s.DrawWidth = 32;
            s.DrawHeight = 16;
            byte[] data = s.GetBytes();
            Assert.Equal(32 * 16, data.Length);
            Assert.Equal(60, data[15]);
            Assert.Equal(200, data[16]);
        }

        [Fact]
        public void InvalidData_ThrowsWhenRead()
        {
            JpegStream s = Stream(new byte[] { 0xff, 0xd8, 0xff, 0xd9 });
            Assert.Throws<JpegError>(() => s.GetBytes());
        }

        [Fact]
        public void TruncatedStream_StillDecodesWithRightSize()
        {
            byte[] jpeg = new TestJpegBuilder
            {
                Width = 40, Height = 16, KeepScanBytes = 2, WriteEoi = false, Dc = (c, r, col) => DcFor(30 + 20 * col)
            }.Build();
            byte[] data = Stream(jpeg).GetBytes();
            Assert.Equal(40 * 16, data.Length);
            Assert.Equal(30, data[0]);
        }

        [Fact]
        public void ReadBlockAfterEof_DoesNothing()
        {
            JpegStream s = Stream(Gray());
            s.GetBytes();
            s.ReadBlock();
            Assert.Equal(128, s.Length);
        }
    }
}
