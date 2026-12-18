// Tests over the JPX images of the pdf.js corpus. The expected checksums (FNV-1a of the decoded 8-bit samples,
// per tile and for the whole image) were recorded by running the pdf.js v3.11.174 decoder (src/core/jpx.js,
// commit ce871674, Apache-2.0, Copyright Mozilla Foundation) on the same streams.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Jpx
{
    public class JpxCorpusTests
    {
        // pdf, stream index, width, height, components, tile count, "left,top,width,height,checksum;...", whole-image checksum
        public static IEnumerable<object[]> Images = new List<object[]>
        {
            new object[] { "S2.pdf", 0, 341, 392, 3, 4, "0,0,256,256,3846572610;256,0,85,256,2850049394;0,256,256,136,1830547939;256,256,85,136,3871812197", 3932875221u },
            new object[] { "S2.pdf", 1, 345, 417, 3, 4, "0,0,256,256,400945386;256,0,89,256,3046621377;0,256,256,161,3533120020;256,256,89,161,3183885927", 2097590937u },
            new object[] { "S2.pdf", 10, 337, 392, 1, 4, "0,0,256,256,795498182;256,0,81,256,2282749605;0,256,256,136,4021216425;256,256,81,136,1512194365", 1553377948u },
            new object[] { "S2.pdf", 11, 345, 417, 1, 4, "0,0,256,256,1367170179;256,0,89,256,3291778882;0,256,256,161,3026559739;256,256,89,161,3718344749", 1507286240u },
            new object[] { "S2.pdf", 12, 341, 392, 1, 4, "0,0,256,256,3798549620;256,0,85,256,494072127;0,256,256,136,2858921646;256,256,85,136,3962455595", 3581589715u },
            new object[] { "S2.pdf", 2, 337, 392, 3, 4, "0,0,256,256,2096847732;256,0,81,256,1314475539;0,256,256,136,2716089822;256,256,81,136,3823854226", 1486633168u },
            new object[] { "S2.pdf", 3, 344, 413, 3, 4, "0,0,256,256,1625712662;256,0,88,256,477116844;0,256,256,157,3257926722;256,256,88,157,859764223", 1198695810u },
            new object[] { "S2.pdf", 4, 340, 403, 3, 4, "0,0,256,256,802504695;256,0,84,256,4012336520;0,256,256,147,1627165051;256,256,84,147,4054200689", 3585685836u },
            new object[] { "S2.pdf", 5, 349, 396, 3, 4, "0,0,256,256,3701498201;256,0,93,256,4085956542;0,256,256,140,1580486188;256,256,93,140,3276620386", 2309320710u },
            new object[] { "S2.pdf", 6, 18, 166, 1, 1, "0,0,18,166,422846633", 422846633u },
            new object[] { "S2.pdf", 7, 349, 396, 1, 4, "0,0,256,256,2282265446;256,0,93,256,2471925939;0,256,256,140,2433126599;256,256,93,140,486462709", 3497621024u },
            new object[] { "S2.pdf", 8, 340, 403, 1, 4, "0,0,256,256,559365374;256,0,84,256,2836054996;0,256,256,147,3831775578;256,256,84,147,2547318369", 2598716024u },
            new object[] { "S2.pdf", 9, 344, 413, 1, 4, "0,0,256,256,730905576;256,0,88,256,2905776706;0,256,256,157,2550843003;256,256,88,157,1778769419", 1683872599u },
            new object[] { "bug_jpx.pdf", 0, 128, 64, 1, 2, "0,0,64,64,1995431365;64,0,64,64,1995431365", 3166903749u },
            new object[] { "issue12213.pdf", 0, 684, 74, 1, 3, "0,0,256,74,2997724613;256,0,256,74,2997724613;512,0,172,74,1470044453", 335489317u },
            new object[] { "issue19326.pdf", 0, 551, 337, 2, 1, "0,0,551,337,1282493453", 1282493453u },
            new object[] { "issue19326.pdf", 1, 1, 1, 2, 1, "0,0,1,1,3503126467", 3503126467u },
            new object[] { "issue19517.pdf", 1, 1, 1, 4, 1, "0,0,1,1,73921643", 73921643u },
            new object[] { "issue5475.pdf", 0, 512, 512, 1, 1, "0,0,512,512,1390154809", 1390154809u },
            new object[] { "issue5481.pdf", 0, 1090, 725, 3, 6, "0,0,512,512,1437042738;512,0,512,512,356247002;1024,0,66,512,237363267;0,512,512,213,1503517304;512,512,512,213,3246367188;1024,512,66,213,3752591322", 4191858648u },
            new object[] { "issue5481.pdf", 1, 1090, 725, 3, 6, "0,0,512,512,1437042738;512,0,512,512,356247002;1024,0,66,512,237363267;0,512,512,213,1503517304;512,512,512,213,3246367188;1024,512,66,213,3752591322", 4191858648u },
            new object[] { "issue5549.pdf", 0, 1090, 725, 3, 6, "0,0,512,512,2135480670;512,0,512,512,1764518575;1024,0,66,512,896604710;0,512,512,213,3522238552;512,512,512,213,4108718111;1024,512,66,213,4212365514", 1904870627u },
            new object[] { "issue5567.pdf", 0, 1500, 1125, 3, 1, "0,0,1500,1125,1718057411", 1718057411u },
            new object[] { "jp2k-resetprob.pdf", 0, 40, 27, 3, 1, "0,0,40,27,1050729947", 1050729947u },
            new object[] { "jpx_numcomps.pdf", 0, 32, 32, 2, 1, "0,0,32,32,1087860721", 1087860721u },
            new object[] { "jpx_numcomps.pdf", 1, 32, 32, 2, 1, "0,0,32,32,1087860721", 1087860721u },
            new object[] { "jpx_numcomps.pdf", 2, 32, 32, 2, 1, "0,0,32,32,1087860721", 1087860721u },
            new object[] { "jpx_numcomps.pdf", 3, 32, 32, 5, 1, "0,0,32,32,3451855612", 3451855612u },
            new object[] { "jpx_numcomps.pdf", 4, 32, 32, 3, 1, "0,0,32,32,3442750269", 3442750269u },
            new object[] { "jpx_numcomps.pdf", 5, 32, 32, 2, 1, "0,0,32,32,1087860721", 1087860721u },
            new object[] { "jpx_smaskindata.pdf", 0, 2, 1, 4, 1, "0,0,2,1,1548630421", 1548630421u },
            new object[] { "jpx_smaskindata.pdf", 1, 2, 1, 4, 1, "0,0,2,1,4012006032", 4012006032u },
            new object[] { "jpx_smaskindata.pdf", 2, 2, 1, 4, 1, "0,0,2,1,624523381", 624523381u },
            new object[] { "jpx_smaskindata.pdf", 3, 2, 1, 4, 1, "0,0,2,1,1200661682", 1200661682u },
            // Subsampled components (XRsiz/YRsiz > 1) are replicated to the full tile size (the OpenJPEG behaviour of
            // pdf.js HEAD); the JavaScript decoder of pdf.js 3.11 leaves them at their own size. Image 3 (two
            // subsampled components) therefore equals the two-component images of jpx_numcomps.pdf.
            new object[] { "jpx_subsampling.pdf", 0, 32, 32, 3, 1, "0,0,32,32,1928794725", 1928794725u },
            new object[] { "jpx_subsampling.pdf", 1, 32, 32, 3, 1, "1,1,32,32,2893345081", 2893345081u },
            new object[] { "jpx_subsampling.pdf", 2, 32, 32, 1, 1, "0,0,32,32,757914053", 757914053u },
            new object[] { "jpx_subsampling.pdf", 3, 32, 32, 2, 1, "0,0,32,32,1087860721", 1087860721u },
            new object[] { "perf_codecs_jpx.pdf", 0, 1800, 2330, 3, 1, "0,0,1800,2330,2662981627", 2662981627u },
            new object[] { "red_stamp.pdf", 0, 100, 100, 3, 1, "0,0,100,100,2180256693", 2180256693u },
        };

        // The arithmetic decoder of JPX is not limited when it reads past the end of the data: truncated code-blocks
        // (a cut-off codestream) still decode, as in pdf.js.
        [Fact]
        public void ATruncatedCodestream_StillDecodes()
        {
            byte[] data = JpxCorpus.ExtractJpx("issue5567.pdf", 0);
            int decoded = 0;
            foreach (int percent in new[] { 95, 85, 75, 60, 40 })
            {
                var cut = new byte[data.Length * percent / 100];
                Array.Copy(data, cut, cut.Length);
                try
                {
                    var image = new JpxImage();
                    image.Parse(cut);
                    Assert.Equal(1500, image.Width);
                    decoded++;
                }
                catch (JpxException)
                {
                }
            }
            Assert.True(decoded > 0, "no truncated codestream decoded");
        }
        [Theory]
        [MemberData(nameof(Images))]
        public void DecodesLikePdfJs(string pdf, int index, int width, int height, int components, int tileCount,
            string tiles, uint wholeChecksum)
        {
            byte[] data = JpxCorpus.ExtractJpx(pdf, index);

            // The header says what the decoder has to produce.
            long sizWidth, sizHeight;
            int sizComponents;
            JpxCorpus.ReadSiz(data, out sizWidth, out sizHeight, out sizComponents);
            Assert.Equal(sizWidth, width);
            Assert.Equal(sizHeight, height);
            Assert.Equal(sizComponents, components);

            var image = new JpxImage();
            image.Parse(data);
            Assert.Equal(width, image.Width);
            Assert.Equal(height, image.Height);
            Assert.Equal(components, image.ComponentsCount);
            Assert.Equal(tileCount, image.Tiles.Count);

            var actual = new List<string>();
            foreach (JpxTile t in image.Tiles)
            {
                Assert.Equal(t.Width * t.Height * components, t.Items.Length);
                actual.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4}",
                    t.Left, t.Top, t.Width, t.Height, JpxCorpus.Fnv(t.Items)));
            }
            Assert.Equal(tiles, string.Join(";", actual.ToArray()));

            // The stream layout: interleaved samples, tiles placed in the image.
            var stream = new JpxStream(new Stream(data), 0, null);
            byte[] decoded = stream.GetBytes();
            // A single tile is returned as is.
            Assert.Equal(tileCount == 1 ? image.Tiles[0].Items.Length : width * height * components, decoded.Length);
            Assert.Equal(wholeChecksum, JpxCorpus.Fnv(decoded));
        }

        [Fact]
        public void ParseImagePropertiesReadsTheSizMarker()
        {
            byte[] data = JpxCorpus.ExtractJpx("S2.pdf", 0);
            var image = new JpxImage();
            image.ParseImageProperties(new Stream(data));
            Assert.Equal(341, image.Width);
            Assert.Equal(392, image.Height);
            Assert.Equal(3, image.ComponentsCount);
            Assert.Equal(8, image.BitsPerComponent);
        }

        [Fact]
        public void ParseImagePropertiesFailsWithoutSizMarker()
        {
            var image = new JpxImage();
            Assert.Throws<JpxException>(() => image.ParseImageProperties(new Stream(new byte[] { 1, 2, 3, 4, 5 })));
        }

        [Fact]
        public void ParseFailsWithoutCodestream()
        {
            var image = new JpxImage();
            Assert.Throws<JpxException>(() => image.Parse(new byte[] { 0, 0, 0, 1, 2, 3 }));
        }

        [Fact]
        public void BoxWithInvalidLengthIsRejected()
        {
            // LBox = 4 is smaller than the 8 byte header.
            var image = new JpxImage();
            Assert.Throws<JpxException>(() => image.Parse(new byte[] { 0, 0, 0, 4, 0x6a, 0x70, 0x32, 0x68, 0, 0, 0, 0 }));
        }

        [Fact]
        public void CodestreamWithoutTilesFailsInsteadOfReturningGarbage()
        {
            byte[] data = JpxCorpus.ExtractJpx("bug_jpx.pdf", 0);
            // Keep only SOC and SIZ (the tile data is gone): tiles were never initialized.
            int length = 4 + ((data[4] << 8) | data[5]);
            var cut = new byte[length];
            Buffer.BlockCopy(data, 0, cut, 0, length);
            var image = new JpxImage();
            Assert.Throws<JpxException>(() => image.Parse(cut));
        }

        [Theory]
        [InlineData("bug_jpx.pdf", 0)]
        [InlineData("issue5475.pdf", 0)]
        [InlineData("jp2k-resetprob.pdf", 0)]
        [InlineData("S2.pdf", 0)]
        public void TruncatedStreamsAreRecoveredOrRejectedWithoutHanging(string pdf, int index)
        {
            byte[] full = JpxCorpus.ExtractJpx(pdf, index);
            var cut = new byte[full.Length * 6 / 10];
            Buffer.BlockCopy(full, 0, cut, 0, cut.Length);
            var image = new JpxImage();
            try
            {
                image.Parse(cut);
                Assert.True(image.Tiles.Count > 0);
                Assert.True(image.Width * image.Height * image.ComponentsCount > 0);
            }
            catch (JpxException)
            {
                // pdf.js fails as well when no tile was initialized
            }
        }

        [Fact]
        public void FilterIsRegisteredAndDecodes()
        {
            Assert.True(FilterFactory.IsRegistered("JPXDecode"));
            Assert.True(FilterFactory.IsRegistered("JPX"));
            byte[] data = JpxCorpus.ExtractJpx("jpx_numcomps.pdf", 3);
            BaseStream filtered = FilterFactory.Create(new Stream(data), "JPXDecode", data.Length, null);
            Assert.IsType<JpxStream>(filtered);
            Assert.Equal(32 * 32 * 5, filtered.GetBytes().Length);
        }

        [Fact]
        public void StreamReadsByteByByteAndReportsItsSource()
        {
            byte[] data = JpxCorpus.ExtractJpx("red_stamp.pdf", 0);
            var source = new Stream(data);
            var stream = new JpxStream(source, 0, null);
            Assert.Same(source, stream.Source);
            int first = stream.GetByte();
            Assert.True(first >= 0);
            Assert.Equal(100 * 100 * 3, stream.Length);
            stream.Reset();
            Assert.Equal(first, stream.GetByte());
        }
    }
}
