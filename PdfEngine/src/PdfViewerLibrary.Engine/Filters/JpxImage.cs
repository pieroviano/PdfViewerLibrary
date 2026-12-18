// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// JP2 box and codestream parsing (JpxImage). Reads past the end of the data return 0, like the undefined values
// of a JavaScript typed array. Not ported: nothing browser-specific (jpx.js has no async or worker code).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>JPEG 2000 decoder (JP2 file or raw codestream) producing 8-bit interleaved samples per tile.</summary>
    public sealed class JpxImage
    {
        public JpxImage()
        {
            FailOnCorruptedImage = false;
            Tiles = new List<JpxTile>();
        }

        public bool FailOnCorruptedImage { get; set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int ComponentsCount { get; private set; }
        public int BitsPerComponent { get; private set; }
        public List<JpxTile> Tiles { get; private set; }

        internal static int U8(byte[] data, long index)
        {
            return index >= 0 && index < data.Length ? data[index] : 0;
        }

        // core_utils.js readUint16
        internal static int ReadUint16(byte[] data, long offset)
        {
            return (U8(data, offset) << 8) | U8(data, offset + 1);
        }

        // core_utils.js readUint32 (unsigned)
        internal static uint ReadUint32(byte[] data, long offset)
        {
            return unchecked((uint)((U8(data, offset) << 24) | (U8(data, offset + 1) << 16) |
                (U8(data, offset + 2) << 8) | U8(data, offset + 3)));
        }

        internal static int ToInt(double value)
        {
            if (double.IsNaN(value) || value < int.MinValue || value > int.MaxValue)
            {
                throw new JpxException("Invalid image dimensions");
            }
            return (int)value;
        }

        public void Parse(byte[] data)
        {
            int head = ReadUint16(data, 0);
            // No box header, immediate start of codestream (SOC)
            if (head == 0xff4f)
            {
                ParseCodestream(data, 0, data.Length);
                return;
            }

            long length = data.Length;
            long position = 0;
            while (position < length)
            {
                int headerSize = 8;
                long lbox = ReadUint32(data, position);
                uint tbox = ReadUint32(data, position + 4);
                position += headerSize;
                if (lbox == 1)
                {
                    // XLBox: read UInt64 according to spec.
                    lbox = (long)ReadUint32(data, position) * 4294967296L + ReadUint32(data, position + 4);
                    position += 8;
                    headerSize += 8;
                }
                if (lbox == 0)
                {
                    lbox = length - position + headerSize;
                }
                if (lbox < headerSize)
                {
                    throw new JpxException("Invalid box field size");
                }
                long dataLength = lbox - headerSize;
                bool jumpDataLength = true;
                switch (tbox)
                {
                    case 0x6a703268: // 'jp2h'
                        jumpDataLength = false; // parsing child boxes
                        break;
                    case 0x636f6c72: // 'colr'
                        {
                            // Colorspaces are not used, the CS from the PDF is used.
                            int method = U8(data, position);
                            if (method == 1)
                            {
                                // enumerated colorspace
                                uint colorspace = ReadUint32(data, position + 3);
                                switch (colorspace)
                                {
                                    case 16: // this indicates a sRGB colorspace
                                    case 17: // this indicates a grayscale colorspace
                                    case 18: // this indicates a YUV colorspace
                                        break;
                                    default:
                                        PdfLog.Warn("Unknown colorspace " + colorspace.ToString(CultureInfo.InvariantCulture));
                                        break;
                                }
                            }
                            else if (method == 2)
                            {
                                PdfLog.Information("ICC profile not supported");
                            }
                        }
                        break;
                    case 0x6a703263: // 'jp2c'
                        ParseCodestream(data, (int)position, (int)Math.Min(position + dataLength, int.MaxValue));
                        break;
                    case 0x6a502020: // 'jP\024\024'
                        if (ReadUint32(data, position) != 0x0d0a870a)
                        {
                            PdfLog.Warn("Invalid JP2 signature");
                        }
                        break;
                    // The following header types are valid but currently not used:
                    case 0x6a501a1a: // 'jP\032\032'
                    case 0x66747970: // 'ftyp'
                    case 0x72726571: // 'rreq'
                    case 0x72657320: // 'res '
                    case 0x69686472: // 'ihdr'
                        break;
                    default:
                        {
                            var headerType = new StringBuilder();
                            headerType.Append((char)((tbox >> 24) & 0xff)).Append((char)((tbox >> 16) & 0xff))
                                .Append((char)((tbox >> 8) & 0xff)).Append((char)(tbox & 0xff));
                            PdfLog.Warn("Unsupported header type " + tbox.ToString(CultureInfo.InvariantCulture) +
                                " (" + headerType + ").");
                        }
                        break;
                }
                if (jumpDataLength)
                {
                    position += dataLength;
                }
            }
        }

        /// <summary>Reads width, height and component count from the SIZ marker of the stream, without decoding.</summary>
        public void ParseImageProperties(BaseStream stream)
        {
            int newByte = stream.GetByte();
            while (newByte >= 0)
            {
                int oldByte = newByte;
                newByte = stream.GetByte();
                int code = (oldByte << 8) | newByte;
                // Image and tile size (SIZ)
                if (code == 0xff51)
                {
                    stream.Skip(4);
                    long xsiz = unchecked((uint)stream.GetInt32()); // Byte 4
                    long ysiz = unchecked((uint)stream.GetInt32()); // Byte 8
                    long xosiz = unchecked((uint)stream.GetInt32()); // Byte 12
                    long yosiz = unchecked((uint)stream.GetInt32()); // Byte 16
                    stream.Skip(16);
                    int csiz = stream.GetUint16(); // Byte 36
                    Width = ToInt(xsiz - xosiz);
                    Height = ToInt(ysiz - yosiz);
                    ComponentsCount = csiz;
                    // Results are always returned as clamped 8-bit values.
                    BitsPerComponent = 8;
                    return;
                }
            }
            throw new JpxException("No size marker found in JPX stream");
        }

        private static JpxQuantization ParseQuantization(byte[] data, ref int j, int position, int length, int sqcd)
        {
            int spqcdSize;
            bool scalarExpounded;
            switch (sqcd & 0x1f)
            {
                case 0:
                    spqcdSize = 8;
                    scalarExpounded = true;
                    break;
                case 1:
                    spqcdSize = 16;
                    scalarExpounded = false;
                    break;
                case 2:
                    spqcdSize = 16;
                    scalarExpounded = true;
                    break;
                default:
                    throw new JpxException("Invalid SQcd value " + sqcd.ToString(CultureInfo.InvariantCulture));
            }
            var q = new JpxQuantization();
            q.NoQuantization = spqcdSize == 8;
            q.ScalarExpounded = scalarExpounded;
            q.GuardBits = sqcd >> 5;
            var spqcds = new List<JpxSpqcd>();
            while (j < length + position)
            {
                var spqcd = new JpxSpqcd();
                if (spqcdSize == 8)
                {
                    spqcd.Epsilon = U8(data, j++) >> 3;
                    spqcd.Mu = 0;
                }
                else
                {
                    spqcd.Epsilon = U8(data, j) >> 3;
                    spqcd.Mu = ((U8(data, j) & 0x7) << 8) | U8(data, j + 1);
                    j += 2;
                }
                spqcds.Add(spqcd);
            }
            q.SPqcds = spqcds;
            return q;
        }

        private void ParseCodestream(byte[] data, int start, int end)
        {
            var context = new JpxContext();
            bool doNotRecover = false;
            try
            {
                int position = start;
                while (position + 1 < end)
                {
                    int code = ReadUint16(data, position);
                    position += 2;

                    int length = 0;
                    int j;
                    switch (code)
                    {
                        case 0xff4f: // Start of codestream (SOC)
                            context.MainHeader = true;
                            break;
                        case 0xffd9: // End of codestream (EOC)
                            break;
                        case 0xff51: // Image and tile size (SIZ)
                            {
                                length = ReadUint16(data, position);
                                var siz = new JpxSiz();
                                siz.Xsiz = ReadUint32(data, position + 4);
                                siz.Ysiz = ReadUint32(data, position + 8);
                                siz.XOsiz = ReadUint32(data, position + 12);
                                siz.YOsiz = ReadUint32(data, position + 16);
                                siz.XTsiz = ReadUint32(data, position + 20);
                                siz.YTsiz = ReadUint32(data, position + 24);
                                siz.XTOsiz = ReadUint32(data, position + 28);
                                siz.YTOsiz = ReadUint32(data, position + 32);
                                int componentsCount = ReadUint16(data, position + 36);
                                siz.Csiz = componentsCount;
                                var components = new List<JpxComponent>();
                                j = position + 38;
                                for (int i = 0; i < componentsCount; i++)
                                {
                                    var component = new JpxComponent
                                    {
                                        Precision = (U8(data, j) & 0x7f) + 1,
                                        IsSigned = (U8(data, j) & 0x80) != 0,
                                        XRsiz = U8(data, j + 1),
                                        YRsiz = U8(data, j + 2),
                                    };
                                    j += 3;
                                    JpxTiles.CalculateComponentDimensions(component, siz);
                                    components.Add(component);
                                }
                                if (componentsCount < 1) throw new JpxException("Invalid component count");
                                long imageWidth = siz.Xsiz - siz.XOsiz, imageHeight = siz.Ysiz - siz.YOsiz;
                                if (imageWidth <= 0 || imageHeight <= 0 || imageWidth > PdfLimits.MaxImageDimension
                                    || imageHeight > PdfLimits.MaxImageDimension
                                    || imageWidth * imageHeight * Math.Max(1, componentsCount) > PdfLimits.MaxDecodedStreamSize)
                                {
                                    throw new JpxException("Invalid image size");
                                }
                                context.SIZ = siz;
                                context.Components = components;
                                JpxTiles.CalculateTileGrids(context, components);
                                context.QCC = new Dictionary<int, JpxQuantization>();
                                context.COC = new Dictionary<int, JpxCod>();
                            }
                            break;
                        case 0xff5c: // Quantization default (QCD)
                            {
                                length = ReadUint16(data, position);
                                j = position + 2;
                                int sqcd = U8(data, j++);
                                JpxQuantization qcd = ParseQuantization(data, ref j, position, length, sqcd);
                                if (context.MainHeader)
                                {
                                    context.QCD = qcd;
                                }
                                else
                                {
                                    context.CurrentTile.QCD = qcd;
                                    context.CurrentTile.QCC = new Dictionary<int, JpxQuantization>();
                                }
                            }
                            break;
                        case 0xff5d: // Quantization component (QCC)
                            {
                                length = ReadUint16(data, position);
                                j = position + 2;
                                int cqcc;
                                if (context.SIZ.Csiz < 257)
                                {
                                    cqcc = U8(data, j++);
                                }
                                else
                                {
                                    cqcc = ReadUint16(data, j);
                                    j += 2;
                                }
                                int sqcd = U8(data, j++);
                                JpxQuantization qcc = ParseQuantization(data, ref j, position, length, sqcd);
                                if (context.MainHeader)
                                {
                                    context.QCC[cqcc] = qcc;
                                }
                                else
                                {
                                    context.CurrentTile.QCC[cqcc] = qcc;
                                }
                            }
                            break;
                        case 0xff52: // Coding style default (COD)
                            {
                                length = ReadUint16(data, position);
                                var cod = new JpxCod();
                                j = position + 2;
                                int scod = U8(data, j++);
                                cod.EntropyCoderWithCustomPrecincts = (scod & 1) != 0;
                                cod.SopMarkerUsed = (scod & 2) != 0;
                                cod.EphMarkerUsed = (scod & 4) != 0;
                                cod.ProgressionOrder = U8(data, j++);
                                cod.LayersCount = ReadUint16(data, j);
                                j += 2;
                                cod.MultipleComponentTransform = U8(data, j++);

                                cod.DecompositionLevelsCount = U8(data, j++);
                                cod.Xcb = (U8(data, j++) & 0xf) + 2;
                                cod.Ycb = (U8(data, j++) & 0xf) + 2;
                                int blockStyle = U8(data, j++);
                                cod.SelectiveArithmeticCodingBypass = (blockStyle & 1) != 0;
                                cod.ResetContextProbabilities = (blockStyle & 2) != 0;
                                cod.TerminationOnEachCodingPass = (blockStyle & 4) != 0;
                                cod.VerticallyStripe = (blockStyle & 8) != 0;
                                cod.PredictableTermination = (blockStyle & 16) != 0;
                                cod.SegmentationSymbolUsed = (blockStyle & 32) != 0;
                                cod.ReversibleTransformation = U8(data, j++);
                                if (cod.EntropyCoderWithCustomPrecincts)
                                {
                                    var precinctsSizes = new List<JpxPrecinctSize>();
                                    while (j < length + position)
                                    {
                                        int precinctsSize = U8(data, j++);
                                        precinctsSizes.Add(new JpxPrecinctSize { PPx = precinctsSize & 0xf, PPy = precinctsSize >> 4 });
                                    }
                                    cod.PrecinctsSizes = precinctsSizes;
                                }
                                var unsupported = new List<string>();
                                if (cod.SelectiveArithmeticCodingBypass)
                                {
                                    unsupported.Add("selectiveArithmeticCodingBypass");
                                }
                                if (cod.TerminationOnEachCodingPass)
                                {
                                    unsupported.Add("terminationOnEachCodingPass");
                                }
                                if (cod.VerticallyStripe)
                                {
                                    unsupported.Add("verticallyStripe");
                                }
                                if (cod.PredictableTermination)
                                {
                                    unsupported.Add("predictableTermination");
                                }
                                if (unsupported.Count > 0)
                                {
                                    doNotRecover = true;
                                    PdfLog.Warn("JPX: Unsupported COD options (" + string.Join(", ", unsupported.ToArray()) + ").");
                                }
                                if (context.MainHeader)
                                {
                                    context.COD = cod;
                                }
                                else
                                {
                                    context.CurrentTile.COD = cod;
                                    context.CurrentTile.COC = new Dictionary<int, JpxCod>();
                                }
                            }
                            break;
                        case 0xff90: // Start of tile-part (SOT)
                            {
                                length = ReadUint16(data, position);
                                var tile = new JpxCurrentTile();
                                tile.Index = ReadUint16(data, position + 2);
                                tile.Length = ReadUint32(data, position + 4);
                                tile.DataEnd = tile.Length + position - 2;
                                tile.PartIndex = U8(data, position + 8);
                                tile.PartsCount = U8(data, position + 9);

                                context.MainHeader = false;
                                if (tile.PartIndex == 0)
                                {
                                    // reset component specific settings
                                    tile.COD = context.COD;
                                    tile.COC = new Dictionary<int, JpxCod>(context.COC); // clone of the global COC
                                    tile.QCD = context.QCD;
                                    tile.QCC = new Dictionary<int, JpxQuantization>(context.QCC); // clone of the global QCC
                                }
                                context.CurrentTile = tile;
                            }
                            break;
                        case 0xff93: // Start of data (SOD)
                            {
                                JpxCurrentTile tile = context.CurrentTile;
                                if (tile.PartIndex == 0)
                                {
                                    JpxDecoder.InitializeTile(context, tile.Index);
                                    JpxTiles.BuildPackets(context);
                                }

                                // A tile-part length of 0 (Psot) means "up to the EOC marker"; pdf.js would loop
                                // forever on it, so the end is taken from the codestream.
                                if (tile.Length == 0)
                                {
                                    tile.DataEnd = end >= 2 && U8(data, end - 2) == 0xff && U8(data, end - 1) == 0xd9 ? end - 2 : end;
                                }
                                // moving to the end of the data
                                long dataLength = tile.DataEnd - position;
                                if (dataLength < 0 || dataLength > int.MaxValue)
                                {
                                    throw new JpxException("Invalid tile-part length");
                                }
                                length = (int)dataLength;
                                JpxDecoder.ParseTilePackets(context, data, position, length);
                            }
                            break;
                        case 0xff53: // Coding style component (COC)
                            PdfLog.Warn("JPX: Codestream code 0xFF53 (COC) is not implemented.");
                            length = ReadUint16(data, position);
                            // skipping content
                            break;
                        case 0xff55: // Tile-part lengths, main header (TLM)
                        case 0xff57: // Packet length, main header (PLM)
                        case 0xff58: // Packet length, tile-part header (PLT)
                        case 0xff64: // Comment (COM)
                            length = ReadUint16(data, position);
                            // skipping content
                            break;
                        default:
                            throw new JpxException("Unknown codestream code: " + code.ToString("x", CultureInfo.InvariantCulture));
                    }
                    position += length;
                }
            }
            catch (Exception e)
            {
                if (doNotRecover || FailOnCorruptedImage)
                {
                    throw new JpxException(e.Message);
                }
                PdfLog.Warn("JPX: Trying to recover from: \"" + e.Message + "\".");
            }
            if (context.SIZ == null)
            {
                throw new JpxException("No SIZ marker found in the codestream");
            }
            if (context.Tiles == null || context.Tiles.Count == 0)
            {
                throw new JpxException("No tiles found in the codestream");
            }
            Tiles = JpxDecoder.TransformComponents(context);
            Width = ToInt(context.SIZ.Xsiz - context.SIZ.XOsiz);
            Height = ToInt(context.SIZ.Ysiz - context.SIZ.YOsiz);
            ComponentsCount = context.SIZ.Csiz;
        }
    }
}
