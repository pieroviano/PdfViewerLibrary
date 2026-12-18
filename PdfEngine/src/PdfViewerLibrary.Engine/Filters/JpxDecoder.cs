// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Tier-2 packet parsing, coefficient decoding and the inverse component transforms.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Filters
{
    internal sealed class JpxTransformedTile
    {
        public int Left, Top, Width, Height;
        public float[] Items;
    }

    internal static class JpxDecoder
    {
        // Table E.1
        private static int SubbandsGainLog2(string type)
        {
            switch (type)
            {
                case "LL": return 0;
                case "LH": return 1;
                case "HL": return 1;
                default: return 2; // HH
            }
        }

        // Bit reader of the packet headers (Section B.10.1) over the tile-part data.
        private sealed class PacketReader
        {
            private readonly byte[] _data;
            private readonly int _offset;
            private int _buffer;
            private int _bufferSize;
            private bool _skipNextBit;

            public PacketReader(byte[] data, int offset)
            {
                _data = data;
                _offset = offset;
            }

            public int Position;

            public int ReadBits(int count)
            {
                while (_bufferSize < count)
                {
                    long index = (long)_offset + Position;
                    if (index >= _data.Length)
                    {
                        // pdf.js would read undefined (zero) bits here, which can loop forever on a truncated tile.
                        throw new JpxException("Unexpected end of tile data");
                    }
                    int b = _data[index];
                    Position++;
                    if (_skipNextBit)
                    {
                        _buffer = (_buffer << 7) | b;
                        _bufferSize += 7;
                        _skipNextBit = false;
                    }
                    else
                    {
                        _buffer = (_buffer << 8) | b;
                        _bufferSize += 8;
                    }
                    if (b == 0xff)
                    {
                        _skipNextBit = true;
                    }
                }
                _bufferSize -= count;
                return (int)((uint)_buffer >> _bufferSize) & ((1 << count) - 1);
            }

            public bool SkipMarkerIfEqual(int value)
            {
                if (JpxImage.U8(_data, (long)_offset + Position - 1) == 0xff &&
                    JpxImage.U8(_data, (long)_offset + Position) == value)
                {
                    SkipBytes(1);
                    return true;
                }
                if (JpxImage.U8(_data, (long)_offset + Position) == 0xff &&
                    JpxImage.U8(_data, (long)_offset + Position + 1) == value)
                {
                    SkipBytes(2);
                    return true;
                }
                return false;
            }

            public void SkipBytes(int count)
            {
                Position += count;
            }

            public void AlignToByte()
            {
                _bufferSize = 0;
                if (_skipNextBit)
                {
                    Position++;
                    _skipNextBit = false;
                }
            }

            public int ReadCodingpasses()
            {
                if (ReadBits(1) == 0)
                {
                    return 1;
                }
                if (ReadBits(1) == 0)
                {
                    return 2;
                }
                int value = ReadBits(2);
                if (value < 3)
                {
                    return value + 3;
                }
                value = ReadBits(5);
                if (value < 31)
                {
                    return value + 6;
                }
                value = ReadBits(7);
                return value + 37;
            }
        }

        private sealed class QueueItem
        {
            public JpxCodeblock Codeblock;
            public int Codingpasses;
            public int DataLength;
        }

        public static int ParseTilePackets(JpxContext context, byte[] data, int offset, int dataLength)
        {
            var reader = new PacketReader(data, offset);
            int tileIndex = context.CurrentTile.Index;
            JpxTileInfo tile = context.Tiles[tileIndex];
            bool sopMarkerUsed = context.COD.SopMarkerUsed;
            bool ephMarkerUsed = context.COD.EphMarkerUsed;
            IJpxPacketIterator packetsIterator = tile.PacketsIterator;
            while (reader.Position < dataLength)
            {
                reader.AlignToByte();
                if (sopMarkerUsed && reader.SkipMarkerIfEqual(0x91))
                {
                    // Skip also marker segment length and packet sequence ID
                    reader.SkipBytes(4);
                }
                JpxPacket packet = packetsIterator.NextPacket();
                if (reader.ReadBits(1) == 0)
                {
                    continue;
                }
                int layerNumber = packet.LayerNumber;
                var queue = new List<QueueItem>();
                JpxCodeblock codeblock;
                for (int i = 0; i < packet.Codeblocks.Count; i++)
                {
                    codeblock = packet.Codeblocks[i];
                    JpxPrecinct precinct = codeblock.Precinct;
                    int codeblockColumn = codeblock.Cbx - precinct.CbxMin;
                    int codeblockRow = codeblock.Cby - precinct.CbyMin;
                    bool codeblockIncluded = false;
                    bool firstTimeInclusion = false;
                    bool valueReady;
                    JpxTagTree zeroBitPlanesTree;
                    if (codeblock.Included)
                    {
                        codeblockIncluded = reader.ReadBits(1) != 0;
                    }
                    else
                    {
                        // reading inclusion tree
                        precinct = codeblock.Precinct;
                        JpxInclusionTree inclusionTree;
                        if (precinct.InclusionTree != null)
                        {
                            inclusionTree = precinct.InclusionTree;
                        }
                        else
                        {
                            // building inclusion and zero bit-planes trees
                            int width = precinct.CbxMax - precinct.CbxMin + 1;
                            int height = precinct.CbyMax - precinct.CbyMin + 1;
                            inclusionTree = new JpxInclusionTree(width, height, layerNumber);
                            zeroBitPlanesTree = new JpxTagTree(width, height);
                            precinct.InclusionTree = inclusionTree;
                            precinct.ZeroBitPlanesTree = zeroBitPlanesTree;
                            for (int l = 0; l < layerNumber; l++)
                            {
                                if (reader.ReadBits(1) != 0)
                                {
                                    throw new JpxException("Invalid tag tree");
                                }
                            }
                        }

                        if (inclusionTree.Reset(codeblockColumn, codeblockRow, layerNumber))
                        {
                            while (true)
                            {
                                if (reader.ReadBits(1) != 0)
                                {
                                    valueReady = !inclusionTree.NextLevel();
                                    if (valueReady)
                                    {
                                        codeblock.Included = true;
                                        codeblockIncluded = firstTimeInclusion = true;
                                        break;
                                    }
                                }
                                else
                                {
                                    inclusionTree.IncrementValue(layerNumber);
                                    break;
                                }
                            }
                        }
                    }
                    if (!codeblockIncluded)
                    {
                        continue;
                    }
                    if (firstTimeInclusion)
                    {
                        zeroBitPlanesTree = precinct.ZeroBitPlanesTree;
                        zeroBitPlanesTree.Reset(codeblockColumn, codeblockRow);
                        while (true)
                        {
                            if (reader.ReadBits(1) != 0)
                            {
                                valueReady = !zeroBitPlanesTree.NextLevel();
                                if (valueReady)
                                {
                                    break;
                                }
                            }
                            else
                            {
                                zeroBitPlanesTree.IncrementValue();
                            }
                        }
                        codeblock.ZeroBitPlanes = zeroBitPlanesTree.Value;
                    }
                    int codingpasses = reader.ReadCodingpasses();
                    while (reader.ReadBits(1) != 0)
                    {
                        codeblock.Lblock++;
                    }
                    int codingpassesLog2 = JpxMath.Log2(codingpasses);
                    // rounding down log2
                    int bits = (codingpasses < 1 << codingpassesLog2 ? codingpassesLog2 - 1 : codingpassesLog2) + codeblock.Lblock;
                    int codedDataLength = reader.ReadBits(bits);
                    queue.Add(new QueueItem { Codeblock = codeblock, Codingpasses = codingpasses, DataLength = codedDataLength });
                }
                reader.AlignToByte();
                if (ephMarkerUsed)
                {
                    reader.SkipMarkerIfEqual(0x92);
                }
                for (int q = 0; q < queue.Count; q++)
                {
                    QueueItem packetItem = queue[q];
                    codeblock = packetItem.Codeblock;
                    if (codeblock.Data == null)
                    {
                        codeblock.Data = new List<JpxCodedData>();
                    }
                    long start = (long)offset + reader.Position;
                    long end = start + Math.Max(0, packetItem.DataLength);
                    codeblock.Data.Add(new JpxCodedData
                    {
                        Data = data,
                        Start = (int)Math.Min(start, int.MaxValue),
                        End = (int)Math.Min(end, int.MaxValue),
                        CodingPasses = packetItem.Codingpasses,
                    });
                    reader.Position = (int)Math.Min((long)reader.Position + Math.Max(0, packetItem.DataLength), int.MaxValue);
                }
            }
            return reader.Position;
        }

        private static void CopyCoefficients(float[] coefficients, int levelWidth, int levelHeight, JpxSubband subband,
            double delta, int mb, bool reversible, bool segmentationSymbolUsed, bool resetContextProbabilities)
        {
            int x0 = subband.Tbx0;
            int y0 = subband.Tby0;
            int width = subband.Tbx1 - subband.Tbx0;
            List<JpxCodeblock> codeblocks = subband.Codeblocks;
            int right = subband.Type[0] == 'H' ? 1 : 0;
            int bottom = subband.Type[1] == 'H' ? levelWidth : 0;

            for (int i = 0; i < codeblocks.Count; ++i)
            {
                JpxCodeblock codeblock = codeblocks[i];
                int blockWidth = codeblock.Tbx1_ - codeblock.Tbx0_;
                int blockHeight = codeblock.Tby1_ - codeblock.Tby0_;
                if (blockWidth == 0 || blockHeight == 0)
                {
                    continue;
                }
                if (codeblock.Data == null)
                {
                    continue;
                }

                var bitModel = new JpxBitModel(blockWidth, blockHeight, codeblock.SubbandType, codeblock.ZeroBitPlanes, mb);
                int currentCodingpassType = 2; // first bit plane starts from cleanup

                // collect data
                List<JpxCodedData> data = codeblock.Data;
                long totalLengthLong = 0;
                int codingpasses = 0;
                int j;
                for (j = 0; j < data.Count; j++)
                {
                    JpxCodedData dataItem = data[j];
                    totalLengthLong += (long)dataItem.End - dataItem.Start;
                    codingpasses += dataItem.CodingPasses;
                }
                if (totalLengthLong < 0 || totalLengthLong > (1 << 28))
                {
                    throw new JpxException("Invalid code-block length");
                }
                int totalLength = (int)totalLengthLong;
                var encodedData = new byte[totalLength];
                int position = 0;
                for (j = 0; j < data.Count; j++)
                {
                    JpxCodedData dataItem = data[j];
                    // subarray() clamps both ends to the array
                    int s = Math.Min(Math.Max(dataItem.Start, 0), dataItem.Data.Length);
                    int e = Math.Min(Math.Max(dataItem.End, 0), dataItem.Data.Length);
                    int n = Math.Min(Math.Max(e - s, 0), totalLength - position);
                    Buffer.BlockCopy(dataItem.Data, s, encodedData, position, n);
                    position += n;
                }
                // decoding the item
                var decoder = new ArithmeticDecoder(encodedData, 0, totalLength);
                bitModel.SetDecoder(decoder);

                for (j = 0; j < codingpasses; j++)
                {
                    switch (currentCodingpassType)
                    {
                        case 0:
                            bitModel.RunSignificancePropagationPass();
                            break;
                        case 1:
                            bitModel.RunMagnitudeRefinementPass();
                            break;
                        case 2:
                            bitModel.RunCleanupPass();
                            if (segmentationSymbolUsed)
                            {
                                bitModel.CheckSegmentationSymbol();
                            }
                            break;
                    }

                    if (resetContextProbabilities)
                    {
                        bitModel.Reset();
                    }

                    currentCodingpassType = (currentCodingpassType + 1) % 3;
                }

                int offset = codeblock.Tbx0_ - x0 + (codeblock.Tby0_ - y0) * width;
                byte[] sign = bitModel.CoefficentsSign;
                uint[] magnitude = bitModel.CoefficentsMagnitude;
                byte[] bitsDecoded = bitModel.BitsDecoded;
                double magnitudeCorrection = reversible ? 0 : 0.5;
                int k;
                position = 0;
                // Do the interleaving of Section F.3.3 here, so we do not need
                // to copy later. LL level is not interleaved, just copied.
                bool interleave = subband.Type != "LL";
                for (j = 0; j < blockHeight; j++)
                {
                    int row = offset / width; // row in the non-interleaved subband
                    int levelOffset = 2 * row * (levelWidth - width) + right + bottom;
                    for (k = 0; k < blockWidth; k++)
                    {
                        uint mag = magnitude[position];
                        if (mag != 0)
                        {
                            double n = (mag + magnitudeCorrection) * delta;
                            if (sign[position] != 0)
                            {
                                n = -n;
                            }
                            int nb = bitsDecoded[position];
                            int pos = interleave ? levelOffset + (offset << 1) : offset;
                            // Out-of-range writes are ignored, like on a typed array.
                            if (pos >= 0 && pos < coefficients.Length)
                            {
                                coefficients[pos] = (float)(reversible && nb >= mb ? n : n * (1 << (mb - nb)));
                            }
                        }
                        offset++;
                        position++;
                    }
                    offset += width - blockWidth;
                }
            }
        }

        private static JpxTransformedTile TransformTile(JpxContext context, JpxTileInfo tile, int c)
        {
            JpxTileComponent component = tile.Components[c];
            JpxCod codingStyleParameters = component.CodingStyleParameters;
            JpxQuantization quantizationParameters = component.QuantizationParameters;
            if (codingStyleParameters == null || quantizationParameters == null || component.Resolutions == null)
            {
                throw new JpxException("Tile data is missing");
            }
            int decompositionLevelsCount = codingStyleParameters.DecompositionLevelsCount;
            List<JpxSpqcd> spqcds = quantizationParameters.SPqcds;
            bool scalarExpounded = quantizationParameters.ScalarExpounded;
            int guardBits = quantizationParameters.GuardBits;
            bool segmentationSymbolUsed = codingStyleParameters.SegmentationSymbolUsed;
            bool resetContextProbabilities = codingStyleParameters.ResetContextProbabilities;
            int precision = context.Components[c].Precision;

            bool reversible = codingStyleParameters.ReversibleTransformation != 0;
            JpxTransform transform = reversible ? (JpxTransform)new JpxReversibleTransform() : new JpxIrreversibleTransform();

            if (decompositionLevelsCount < 0 || component.Resolutions.Count < decompositionLevelsCount + 1 || spqcds == null || spqcds.Count == 0)
            {
                throw new JpxException("Tile data is missing");
            }
            var subbandCoefficients = new JpxSubbandLevel[decompositionLevelsCount + 1];
            int b = 0;
            for (int i = 0; i <= decompositionLevelsCount; i++)
            {
                JpxResolution resolution = component.Resolutions[i];

                int width = resolution.Trx1 - resolution.Trx0;
                int height = resolution.Try1 - resolution.Try0;
                // Allocate space for the whole sublevel.
                if (width < 0 || height < 0) throw new JpxException("Invalid resolution size");
                // 4 bytes per coefficient; stays within the array limit of every target.
                PdfViewerLibrary.Engine.Core.PdfLimits.CheckedSize((long)width * height, 4, "a JPX resolution level");
                var coefficients = new float[width * height];

                for (int j = 0; j < resolution.Subbands.Count; j++)
                {
                    int mu, epsilon;
                    if (!scalarExpounded)
                    {
                        // formula E-5
                        mu = spqcds[0].Mu;
                        epsilon = spqcds[0].Epsilon + (i > 0 ? 1 - i : 0);
                    }
                    else
                    {
                        if (b >= spqcds.Count) throw new JpxException("Missing quantization parameters");
                        mu = spqcds[b].Mu;
                        epsilon = spqcds[b].Epsilon;
                        b++;
                    }

                    JpxSubband subband = resolution.Subbands[j];
                    int gainLog2 = SubbandsGainLog2(subband.Type);

                    // calculate quantization coefficient (Section E.1.1.1)
                    double delta = reversible ? 1 : Math.Pow(2, precision + gainLog2 - epsilon) * (1 + mu / 2048.0);
                    int mb = guardBits + epsilon - 1;

                    // In the first resolution level, copyCoefficients will fill the
                    // whole array with coefficients. In the succeeding passes,
                    // copyCoefficients will consecutively fill in the values that belong
                    // to the interleaved positions of the HL, LH, and HH coefficients.
                    // The LL coefficients will then be interleaved in Transform.iterate().
                    CopyCoefficients(coefficients, width, height, subband, delta, mb, reversible,
                        segmentationSymbolUsed, resetContextProbabilities);
                }
                subbandCoefficients[i] = new JpxSubbandLevel { Width = width, Height = height, Items = coefficients };
            }

            JpxSubbandLevel result = transform.Calculate(subbandCoefficients, component.Tcx0, component.Tcy0);
            return new JpxTransformedTile
            {
                Left = component.Tcx0,
                Top = component.Tcy0,
                Width = result.Width,
                Height = result.Height,
                Items = result.Items,
            };
        }

        private static byte Clamp(int value)
        {
            return value < 0 ? (byte)0 : value > 255 ? (byte)255 : (byte)value;
        }

        // Reading past the end of a typed array yields undefined, which is NaN in arithmetic.
        private static double At(float[] items, int index)
        {
            return index < items.Length ? items[index] : double.NaN;
        }

        private static void Put(byte[] output, int pos, int value)
        {
            // Out-of-range writes are ignored, like on a Uint8ClampedArray.
            if (pos >= 0 && pos < output.Length)
            {
                output[pos] = Clamp(value);
            }
        }

        // Components with XRsiz/YRsiz > 1 (or other sizes than component 0) are replicated onto the tile's reference
        // grid so that every component has the same size before the samples are interleaved. The JavaScript decoder of
        // pdf.js 3.11 does not do this; the OpenJPEG decoder of pdf.js HEAD returns every component at full size.
        private static void ResampleSubsampledComponents(JpxTileInfo tile, List<JpxComponent> components,
            JpxTransformedTile[] transformedTiles)
        {
            int gridWidth = tile.Tx1 - tile.Tx0, gridHeight = tile.Ty1 - tile.Ty0;
            bool needed = false;
            for (int c = 0; c < transformedTiles.Length && !needed; c++)
            {
                needed = components[c].XRsiz != 1 || components[c].YRsiz != 1 ||
                    transformedTiles[c].Width != transformedTiles[0].Width ||
                    transformedTiles[c].Height != transformedTiles[0].Height;
            }
            if (!needed || gridWidth <= 0 || gridHeight <= 0) return;
            PdfViewerLibrary.Engine.Core.PdfLimits.CheckedSize((long)gridWidth * gridHeight, 4, "a JPX component");
            for (int c = 0; c < transformedTiles.Length; c++)
            {
                JpxTransformedTile t = transformedTiles[c];
                int xr = components[c].XRsiz, yr = components[c].YRsiz;
                if (xr == 1 && yr == 1 && t.Width == gridWidth && t.Height == gridHeight) continue;
                var cols = new int[gridWidth];
                for (int x = 0; x < gridWidth; x++)
                {
                    cols[x] = Math.Max(0, Math.Min(t.Width - 1, (tile.Tx0 + x) / xr - t.Left));
                }
                var items = new float[gridWidth * gridHeight];
                for (int y = 0; y < gridHeight; y++)
                {
                    int srcRow = Math.Max(0, Math.Min(t.Height - 1, (tile.Ty0 + y) / yr - t.Top)) * t.Width;
                    int dst = y * gridWidth;
                    for (int x = 0; x < gridWidth; x++)
                    {
                        int si = srcRow + cols[x];
                        items[dst + x] = si < t.Items.Length ? t.Items[si] : 0;
                    }
                }
                transformedTiles[c] = new JpxTransformedTile
                {
                    Left = tile.Tx0, Top = tile.Ty0, Width = gridWidth, Height = gridHeight, Items = items,
                };
            }
        }

        public static List<JpxTile> TransformComponents(JpxContext context)
        {
            JpxSiz siz = context.SIZ;
            List<JpxComponent> components = context.Components;
            int componentsCount = siz.Csiz;
            var resultImages = new List<JpxTile>();
            for (int i = 0; i < context.Tiles.Count; i++)
            {
                JpxTileInfo tile = context.Tiles[i];
                var transformedTiles = new JpxTransformedTile[componentsCount];
                for (int c = 0; c < componentsCount; c++)
                {
                    transformedTiles[c] = TransformTile(context, tile, c);
                }
                ResampleSubsampledComponents(tile, components, transformedTiles);
                JpxTransformedTile tile0 = transformedTiles[0];
                long outLength = (long)tile0.Items.Length * componentsCount;
                if (outLength > int.MaxValue)
                {
                    throw new JpxException("Invalid image dimensions");
                }
                var output = new byte[outLength];
                var result = new JpxTile
                {
                    Left = tile0.Left,
                    Top = tile0.Top,
                    Width = tile0.Width,
                    Height = tile0.Height,
                    Items = output,
                };

                // Section G.2.2 Inverse multi component transform
                int shift;
                double offset;
                int pos = 0, j, jj;
                double y0, y1, y2;
                if (tile.CodingStyleDefaultParameters.MultipleComponentTransform != 0)
                {
                    if (componentsCount < 3)
                    {
                        throw new JpxException("Invalid multiple component transform");
                    }
                    bool fourComponents = componentsCount == 4;
                    float[] y0items = transformedTiles[0].Items;
                    float[] y1items = transformedTiles[1].Items;
                    float[] y2items = transformedTiles[2].Items;
                    float[] y3items = fourComponents ? transformedTiles[3].Items : null;

                    // HACK: The multiple component transform formulas below assume that
                    // all components have the same precision. With this in mind, we
                    // compute shift and offset only once.
                    shift = components[0].Precision - 8;
                    offset = (128 << shift) + 0.5;

                    JpxTileComponent component0 = tile.Components[0];
                    int alpha01 = componentsCount - 3;
                    jj = y0items.Length;
                    if (component0.CodingStyleParameters.ReversibleTransformation == 0)
                    {
                        // inverse irreversible multiple component transform
                        for (j = 0; j < jj; j++, pos += alpha01)
                        {
                            y0 = y0items[j] + offset;
                            y1 = At(y1items, j);
                            y2 = At(y2items, j);
                            Put(output, pos++, JpxTransform.ToInt32(y0 + 1.402 * y2) >> shift);
                            Put(output, pos++, JpxTransform.ToInt32(y0 - 0.34413 * y1 - 0.71414 * y2) >> shift);
                            Put(output, pos++, JpxTransform.ToInt32(y0 + 1.772 * y1) >> shift);
                        }
                    }
                    else
                    {
                        // inverse reversible multiple component transform
                        for (j = 0; j < jj; j++, pos += alpha01)
                        {
                            y0 = y0items[j] + offset;
                            y1 = At(y1items, j);
                            y2 = At(y2items, j);
                            double g = y0 - (JpxTransform.ToInt32(y2 + y1) >> 2);

                            Put(output, pos++, JpxTransform.ToInt32(g + y2) >> shift);
                            Put(output, pos++, JpxTransform.ToInt32(g) >> shift);
                            Put(output, pos++, JpxTransform.ToInt32(g + y1) >> shift);
                        }
                    }
                    if (fourComponents)
                    {
                        for (j = 0, pos = 3; j < jj; j++, pos += 4)
                        {
                            Put(output, pos, JpxTransform.ToInt32(At(y3items, j) + offset) >> shift);
                        }
                    }
                }
                else
                {
                    // no multi-component transform
                    for (int c = 0; c < componentsCount; c++)
                    {
                        float[] items = transformedTiles[c].Items;
                        shift = components[c].Precision - 8;
                        offset = (128 << shift) + 0.5;
                        for (pos = c, j = 0, jj = items.Length; j < jj; j++)
                        {
                            Put(output, pos, JpxTransform.ToInt32(items[j] + offset) >> shift);
                            pos += componentsCount;
                        }
                    }
                }
                resultImages.Add(result);
            }
            return resultImages;
        }

        public static void InitializeTile(JpxContext context, int tileIndex)
        {
            JpxSiz siz = context.SIZ;
            int componentsCount = siz.Csiz;
            JpxTileInfo tile = context.Tiles[tileIndex];
            for (int c = 0; c < componentsCount; c++)
            {
                JpxTileComponent component = tile.Components[c];
                JpxQuantization qcdOrQcc;
                if (!context.CurrentTile.QCC.TryGetValue(c, out qcdOrQcc))
                {
                    qcdOrQcc = context.CurrentTile.QCD;
                }
                component.QuantizationParameters = qcdOrQcc;
                JpxCod codOrCoc;
                if (!context.CurrentTile.COC.TryGetValue(c, out codOrCoc))
                {
                    codOrCoc = context.CurrentTile.COD;
                }
                component.CodingStyleParameters = codOrCoc;
            }
            tile.CodingStyleDefaultParameters = context.CurrentTile.COD;
        }
    }
}
