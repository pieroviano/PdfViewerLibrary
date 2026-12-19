// Original tests for the Phase 4 render speed work (Apache-2.0): the faster clear, copy, compositing and layer code
// must not change a pixel. The expected hashes were recorded from the engine before the speed work (page 1 at 150 dpi,
// anti-aliased, SHA-1 of the BGRA bytes followed by the size). The 17 files with text were re-recorded after the
// FreeType glyph hinting merged (it changes text pixels by design); the other files kept their pre-speed-work hashes.
// The 8 files with images (S2, TAMReview, alphatrans, blendmode, cmykjpeg, colorspace_cos, pdfjs_wikipedia, smaskdim)
// were re-recorded after the image scaling of the replaced engine was matched (dest rectangle and source windows).
// ZapfDingbats.pdf was re-recorded after annotation appearances were drawn (its AcroForm widgets: header text and URL).
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class RenderSpeedRegressionTests
    {
        private static readonly Dictionary<string, string> Hashes = new Dictionary<string, string>
        {
            { "tracemonkey.pdf", "165ADAF6351EE70805348BE6CD00FAB2D959CB58:1275x1650" },
            { "TAMReview.pdf", "B5156C284034EC9C8FCB75DAEA82375931C65C5D:1239x1754" },
            { "alphatrans.pdf", "679E9375E6DB99F38BE9341EFB090FF01E431D87:1240x1753" },
            { "rotation.pdf", "D81C13ABA4FF9D7B2BABC814A9C36B1B64FB88CD:1275x1650" },
            { "helloworld-bad.pdf", "39907E83C26FCAA524F8457FA167F5266FAEA767:416x416" },
            { "simpletype3font.pdf", "4CCAADCCC60E4C34E94D91E7E8E05230020EF2C5:1275x1650" },
            { "gradientfill.pdf", "A0BF5AA6CEC1CE3F3E7C1C22989B125AD8188BA5:1240x1753" },
            { "blendmode.pdf", "22B4AA3D9AF0E1F0803CD18FED235A50C0BAF1FE:1240x1753" },
            { "smaskdim.pdf", "B2343B6150FE4761CF376089882AF91A66917A50:1275x1650" },
            { "clippath.pdf", "62A7FE9DE8E61725D70B37B43B2CF6D9B120FE7F:416x208" },
            { "cmykjpeg.pdf", "BDE81FD3DB6A0A4408912DE29683EE7D68E5028D:1275x1650" },
            { "devicen.pdf", "E98FFB53C2F7D1152B5E59C8AA4CA3053D51C3CD:1275x1650" },
            { "extgstate.pdf", "34DC186C0C790BDCC80F9A13A62300309F4AB719:1275x1650" },
            { "tiling-pattern-box.pdf", "57FAFF72C8FB86926E0C86842B8BBA865E0F14F2:1240x1753" },
            { "shading_extend.pdf", "204DDA7655E9121773E890BD464F5B0ABF57C0D2:1240x1753" },
            { "arial_unicode_en_cidfont.pdf", "07360CA9B39661BC452B61715830C64BC03BE214:1239x1754" },
            { "ZapfDingbats.pdf", "47343561312D82E2365184ECB4E95FAB5C26C5DD:1200x1650" },
            { "glyph_accent.pdf", "D99EA0C549F92F520285A7B36F0902D83F50DBF1:416x104" },
            { "pdfjs_wikipedia.pdf", "214F4571F04A214E905A04AB688B34E8C5472C23:1275x1650" },
            { "S2.pdf", "C0F2F07C1DD26698F9D766A267532EFB290215EE:1125x1500" },
            { "issue1002.pdf", "9C6BF0CBE985700C977ED05271E80232D4AF0E80:920x1381" },
            { "asciihexdecode.pdf", "86A8A08516F80BEA6AC7E6316FC73CEDBF48F8B9:1656x1754" },
            { "colorspace_cos.pdf", "96473BE3DFBA141C9EB7647343C4FECF702F7983:575x575" },
            { "TrueType_without_cmap.pdf", "FB58C074E47C71860ADE37B8D90B7DE69D58744B:416x104" }
        };

        public static IEnumerable<object[]> Files()
        {
            foreach (string name in Hashes.Keys) yield return new object[] { name };
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void RenderAt150Dpi_IsPixelIdenticalToTheRecordedRender(string name)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(name), null);
            DibBitmap bitmap = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 150, AntiAlias = true, GlyphHinting = new GlyphHintingOptions { SystemFonts = false } });
            string actual;
            using (SHA1 sha = SHA1.Create())
            {
                actual = BitConverter.ToString(sha.ComputeHash(bitmap.ToBgraBytes())).Replace("-", "") + ":" + bitmap.Width + "x" + bitmap.Height;
            }
            Assert.Equal(Hashes[name], actual);
        }

        [Fact]
        public void Clear_FillsEveryPixelOfAPaddedBgraBitmap()
        {
            DibBitmap b = new DibBitmap();
            Assert.True(b.Create(5, 3, FxDibFormat.Bgra, null, 32));
            b.Clear(0x80102030);
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 5; x++)
                    Assert.Equal(0x80102030u, Px.Get(b, x, y));
        }

        [Fact]
        public void Clear_FillsA8BitMaskWithTheAlpha()
        {
            DibBitmap b = new DibBitmap();
            Assert.True(b.Create(37, 4, FxDibFormat.Mask8bpp));
            b.Clear(0x7F000000);
            byte[] buf = b.GetBuffer();
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 37; x++)
                    Assert.Equal(0x7F, buf[y * (int)b.Pitch + x]);
        }

        [Fact]
        public void ClearRegion_ZeroesOnlyTheRegion()
        {
            DibBitmap b = Px.Bgra(6, 6, 0xFFFFFFFF);
            b.ClearRegion(new FxRect(1, 2, 4, 5));
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                    Assert.Equal(x >= 1 && x < 4 && y >= 2 && y < 5 ? 0u : 0xFFFFFFFFu, Px.Get(b, x, y));
        }

        [Fact]
        public void ClearRegion_ClipsTheRegionToTheBitmap()
        {
            DibBitmap b = Px.Bgra(3, 3, 0xFFFFFFFF);
            b.ClearRegion(new FxRect(-5, -5, 2, 100));
            Assert.Equal(0u, Px.Get(b, 1, 2));
            Assert.Equal(0xFFFFFFFFu, Px.Get(b, 2, 2));
        }

        [Fact]
        public void MultiplyAlpha_WithARegion_ChangesOnlyTheRegion()
        {
            DibBitmap b = Px.Bgra(4, 2, 0xFF204060);
            Assert.True(b.MultiplyAlpha(0.5f, new FxRect(1, 0, 3, 1)));
            byte expected = (byte)(255 * (byte)(0.5f * 255.0f) / 255);
            for (int x = 0; x < 4; x++)
            {
                Assert.Equal(x == 1 || x == 2 ? expected : (byte)255, (byte)(Px.Get(b, x, 0) >> 24));
                Assert.Equal((byte)255, (byte)(Px.Get(b, x, 1) >> 24));
            }
        }

        [Fact]
        public void MultiplyAlphaMask_WithARegion_ChangesOnlyTheRegion()
        {
            DibBitmap b = Px.Bgra(4, 1, 0xFFFFFFFF);
            DibBitmap mask = new DibBitmap();
            Assert.True(mask.Create(4, 1, FxDibFormat.Mask8bpp));
            mask.Clear(0x40000000);
            Assert.True(b.MultiplyAlphaMask(mask, new FxRect(2, 0, 4, 1)));
            Assert.Equal(255u, Px.Get(b, 1, 0) >> 24);
            Assert.Equal((uint)(255 * 0x40 / 255), Px.Get(b, 2, 0) >> 24);
            Assert.Equal((uint)(255 * 0x40 / 255), Px.Get(b, 3, 0) >> 24);
        }

        [Fact]
        public void ToBgraBytes_OfAPaddedBitmap_DropsThePadding()
        {
            DibBitmap b = new DibBitmap();
            Assert.True(b.Create(3, 2, FxDibFormat.Bgra, null, 16));
            b.Clear(0);
            Px.Set(b, 2, 1, 0x11223344);
            byte[] bytes = b.ToBgraBytes();
            Assert.Equal(3 * 2 * 4, bytes.Length);
            Assert.Equal(new byte[] { 0x44, 0x33, 0x22, 0x11 }, new[] { bytes[20], bytes[21], bytes[22], bytes[23] });
        }

        [Fact]
        public void DrawPath_MarksTheBoundsOfThePathAsDirty()
        {
            DibBitmap b = Px.Bgra(40, 40, 0);
            AggDeviceDriver d = new AggDeviceDriver(b);
            Assert.True(d.DirtyBox.IsEmpty);
            CfxFillRenderOptions o = new CfxFillRenderOptions { FillType = CfxFillType.Winding };
            d.DrawPath(Px.Rect(10, 12, 20, 25), null, null, 0xFF000000, 0, false, o);
            FxRect dirty = d.DirtyBox;
            Assert.True(dirty.Left <= 10 && dirty.Top <= 12 && dirty.Right >= 20 && dirty.Bottom >= 25);
            Assert.True(dirty.Left >= 8 && dirty.Top >= 10 && dirty.Right <= 22 && dirty.Bottom <= 27);
            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 40; x++)
                    if (Px.Get(b, x, y) != 0)
                        Assert.True(x >= dirty.Left && x < dirty.Right && y >= dirty.Top && y < dirty.Bottom);
        }

        [Fact]
        public void BaseClipBox_StopsDrawingOutsideTheBox()
        {
            DibBitmap b = Px.Bgra(20, 20, 0);
            AggDeviceDriver d = new AggDeviceDriver(b);
            d.SetBaseClipBox(new FxRect(5, 5, 10, 10));
            CfxFillRenderOptions o = new CfxFillRenderOptions { FillType = CfxFillType.Winding };
            d.DrawPath(Px.Rect(0, 0, 20, 20), null, null, 0xFF000000, 0, false, o);
            Assert.Equal(0xFF000000u, Px.Get(b, 7, 7));
            Assert.Equal(0u, Px.Get(b, 4, 7));
            Assert.Equal(0u, Px.Get(b, 10, 7));
            Assert.True(d.DirtyBox.Left >= 0);
        }

        [Fact]
        public void MarkDirty_UnionsAndClipsToTheDevice()
        {
            AggDeviceDriver d = new AggDeviceDriver(Px.Bgra(10, 10, 0));
            d.MarkDirty(new FxRect(2, 2, 4, 4));
            d.MarkDirty(new FxRect(6, 1, 50, 5));
            Assert.Equal(new FxRect(2, 1, 10, 5), d.DirtyBox);
        }

        [Fact]
        public void CompositeBgraRow_MultiplyOfOpaquePixels_IsTheProductOfTheChannels()
        {
            ScanlineCompositor c = new ScanlineCompositor();
            Assert.True(c.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Multiply, false));
            byte[] dest = { 128, 255, 0, 255 };
            byte[] src = { 128, 128, 255, 255 };
            c.CompositeRgbBitmapLine(dest, 0, src, 0, 1, null, 0);
            Assert.Equal(new byte[] { 64, 128, 0, 255 }, dest);
        }

        [Fact]
        public void CompositeBgraRow_IntoATransparentPixel_CopiesTheSourceWithTheClipAlpha()
        {
            ScanlineCompositor c = new ScanlineCompositor();
            Assert.True(c.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Normal, false));
            byte[] dest = new byte[8];
            byte[] src = { 10, 20, 30, 200, 40, 50, 60, 255 };
            byte[] clip = { 255, 128 };
            c.CompositeRgbBitmapLine(dest, 0, src, 0, 2, clip, 0);
            Assert.Equal(new byte[] { 10, 20, 30, 200, 40, 50, 60, 128 }, dest);
        }

        [Fact]
        public void CompositeBgraRow_HalfCoverageOverOpaque_Blends()
        {
            ScanlineCompositor c = new ScanlineCompositor();
            Assert.True(c.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Normal, false));
            byte[] dest = { 0, 0, 0, 255 };
            byte[] src = { 255, 255, 255, 255 };
            c.CompositeRgbBitmapLine(dest, 0, src, 0, 1, new byte[] { 128 }, 0);
            Assert.Equal(new byte[] { 128, 128, 128, 255 }, dest);
        }

        [Fact]
        public void CompositeBgraRow_PastTheEndOfTheBuffers_Throws()
        {
            ScanlineCompositor c = new ScanlineCompositor();
            Assert.True(c.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Normal, false));
            Assert.Throws<ArgumentException>(() => c.CompositeRgbBitmapLine(new byte[8], 0, new byte[8], 0, 3, null, 0));
            Assert.Throws<ArgumentException>(() => c.CompositeRgbBitmapLine(new byte[12], 0, new byte[12], 0, 3, new byte[2], 0));
        }
    }
}
