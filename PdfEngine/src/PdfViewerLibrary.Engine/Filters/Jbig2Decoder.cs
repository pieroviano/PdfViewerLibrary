// Ported from pdf.js src/core/jbig2.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Beyond pdf.js: the composition operators AND, XNOR and REPLACE, the halftone combination operator and HSKIP follow PDFium
// (core/fxcodec/jbig2/jbig2_image.cpp ComposeTo, jbig2_htrd_proc.cpp), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2, BSD-3-Clause,
// Copyright The PDFium Authors.
// The bitmap decoding procedures: generic, refinement, symbol dictionary, text, pattern dictionary, halftone.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    internal sealed class ContextCache
    {
        private readonly Dictionary<string, byte[]> _contexts = new Dictionary<string, byte[]>();

        public byte[] GetContexts(string id)
        {
            byte[] contexts;
            if (!_contexts.TryGetValue(id, out contexts))
            {
                contexts = _contexts[id] = new byte[1 << 16];
            }
            return contexts;
        }
    }

    internal sealed class DecodingContext
    {
        public readonly byte[] Data;
        public readonly int Start;
        public readonly int End;
        private ArithmeticDecoder _decoder;
        private ContextCache _contextCache;

        public DecodingContext(byte[] data, int start, int end)
        {
            Data = data;
            Start = start;
            End = end;
        }

        public ArithmeticDecoder Decoder
        {
            get { return _decoder ?? (_decoder = new ArithmeticDecoder(Data, Start, End) { LimitOverrun = true }); }
        }

        // Pixels decoded after the arithmetic data ran out; they are all garbage, so only so many are tolerated.
        private long _pixelsAfterEnd;

        public void CheckRowBudget(int width)
        {
            if (_decoder == null || !_decoder.IsExhausted) return;
            _pixelsAfterEnd += width + 1;
            if (_pixelsAfterEnd > (1L << 22)) throw new Jbig2Error("the arithmetic-coded data ended unexpectedly");
        }

        public ContextCache ContextCache
        {
            get { return _contextCache ?? (_contextCache = new ContextCache()); }
        }
    }

    internal static class Jbig2Decoder
    {
        private const long MaxInt32 = int.MaxValue;
        private const long MinInt32 = int.MinValue;

        // 6.2.5.3 / 6.3.5.3 coding templates.
        private static readonly Jbig2Point[][] CodingTemplates =
        {
            new[]
            {
                new Jbig2Point(-1, -2), new Jbig2Point(0, -2), new Jbig2Point(1, -2), new Jbig2Point(-2, -1),
                new Jbig2Point(-1, -1), new Jbig2Point(0, -1), new Jbig2Point(1, -1), new Jbig2Point(2, -1),
                new Jbig2Point(-4, 0), new Jbig2Point(-3, 0), new Jbig2Point(-2, 0), new Jbig2Point(-1, 0),
            },
            new[]
            {
                new Jbig2Point(-1, -2), new Jbig2Point(0, -2), new Jbig2Point(1, -2), new Jbig2Point(2, -2),
                new Jbig2Point(-2, -1), new Jbig2Point(-1, -1), new Jbig2Point(0, -1), new Jbig2Point(1, -1),
                new Jbig2Point(2, -1), new Jbig2Point(-3, 0), new Jbig2Point(-2, 0), new Jbig2Point(-1, 0),
            },
            new[]
            {
                new Jbig2Point(-1, -2), new Jbig2Point(0, -2), new Jbig2Point(1, -2), new Jbig2Point(-2, -1),
                new Jbig2Point(-1, -1), new Jbig2Point(0, -1), new Jbig2Point(1, -1), new Jbig2Point(-2, 0),
                new Jbig2Point(-1, 0),
            },
            new[]
            {
                new Jbig2Point(-3, -1), new Jbig2Point(-2, -1), new Jbig2Point(-1, -1), new Jbig2Point(0, -1),
                new Jbig2Point(1, -1), new Jbig2Point(-4, 0), new Jbig2Point(-3, 0), new Jbig2Point(-2, 0),
                new Jbig2Point(-1, 0),
            },
        };

        private static readonly Jbig2Point[][] RefinementCoding =
        {
            new[] { new Jbig2Point(0, -1), new Jbig2Point(1, -1), new Jbig2Point(-1, 0) },
            new[] { new Jbig2Point(-1, -1), new Jbig2Point(0, -1), new Jbig2Point(1, -1), new Jbig2Point(-1, 0) },
        };

        private static readonly Jbig2Point[][] RefinementReference =
        {
            new[]
            {
                new Jbig2Point(0, -1), new Jbig2Point(1, -1), new Jbig2Point(-1, 0), new Jbig2Point(0, 0),
                new Jbig2Point(1, 0), new Jbig2Point(-1, 1), new Jbig2Point(0, 1), new Jbig2Point(1, 1),
            },
            new[]
            {
                new Jbig2Point(0, -1), new Jbig2Point(-1, 0), new Jbig2Point(0, 0), new Jbig2Point(1, 0),
                new Jbig2Point(0, 1), new Jbig2Point(1, 1),
            },
        };

        // See 6.2.5.7 Decoding the bitmap.
        private static readonly int[] ReusedContexts =
        {
            0x9b25, // 10011 0110010 0101
            0x0795, // 0011 110010 101
            0x00e5, // 001 11001 01
            0x0195, // 011001 0101
        };

        private static readonly int[] RefinementReusedContexts =
        {
            0x0020, // '000' + '0' (coding) + '00010000' + '0' (reference)
            0x0008, // '0000' + '001000'
        };

        // Annex A. Arithmetic Integer Decoding Procedure
        // A.2 Procedure for decoding values. Returns null for the out-of-band value.
        public static long? DecodeInteger(ContextCache contextCache, string procedure, ArithmeticDecoder decoder)
        {
            byte[] contexts = contextCache.GetContexts(procedure);
            int prev = 1;

            Func<int, long> readBits = length =>
            {
                uint v = 0;
                for (int i = 0; i < length; i++)
                {
                    int bit = decoder.ReadBit(contexts, prev);
                    prev = prev < 256 ? (prev << 1) | bit : (((prev << 1) | bit) & 511) | 256;
                    v = (v << 1) | (uint)bit;
                }
                return v;
            };

            long sign = readBits(1);
            long value;
            if (readBits(1) != 0)
            {
                if (readBits(1) != 0)
                {
                    if (readBits(1) != 0)
                    {
                        if (readBits(1) != 0)
                        {
                            if (readBits(1) != 0)
                            {
                                value = readBits(32) + 4436;
                            }
                            else
                            {
                                value = readBits(12) + 340;
                            }
                        }
                        else
                        {
                            value = readBits(8) + 84;
                        }
                    }
                    else
                    {
                        value = readBits(6) + 20;
                    }
                }
                else
                {
                    value = readBits(4) + 4;
                }
            }
            else
            {
                value = readBits(2);
            }
            long signedValue;
            if (sign == 0)
            {
                signedValue = value;
            }
            else if (value > 0)
            {
                signedValue = -value;
            }
            else
            {
                return null;
            }
            // Ensure that the integer value doesn't underflow or overflow.
            if (signedValue >= MinInt32 && signedValue <= MaxInt32)
            {
                return signedValue;
            }
            return null;
        }

        // A.3 The IAID decoding procedure
        public static int DecodeIAID(ContextCache contextCache, ArithmeticDecoder decoder, int codeLength)
        {
            byte[] contexts = contextCache.GetContexts("IAID");

            int prev = 1;
            unchecked
            {
                for (int i = 0; i < codeLength; i++)
                {
                    int bit = decoder.ReadBit(contexts, prev);
                    prev = (prev << 1) | bit;
                }
            }
            if (codeLength < 31)
            {
                return prev & ((1 << codeLength) - 1);
            }
            return prev & 0x7fffffff;
        }

        private static int Px(byte[] row, int index)
        {
            return (uint)index < (uint)row.Length ? row[index] : 0;
        }

        private static Jbig2Bitmap DecodeBitmapTemplate0(int width, int height, DecodingContext decodingContext)
        {
            ArithmeticDecoder decoder = decodingContext.Decoder;
            byte[] contexts = decodingContext.ContextCache.GetContexts("GB");
            var bitmap = new Jbig2Bitmap();

            // ...ooooo....
            // ..ooooooo... Context template for current pixel (X)
            // .ooooX...... (concatenate values of 'o'-pixels to get contextLabel)
            const int OldPixelMask = 0x7bf7; // 01111 0111111 0111

            for (int i = 0; i < height; i++)
            {
                decodingContext.CheckRowBudget(width);
                byte[] row = new byte[width];
                bitmap.Add(row);
                byte[] row1 = i < 1 ? row : bitmap[i - 1];
                byte[] row2 = i < 2 ? row : bitmap[i - 2];

                // At the beginning of each row:
                // Fill contextLabel with pixels that are above/right of (X)
                int contextLabel =
                    (Px(row2, 0) << 13) |
                    (Px(row2, 1) << 12) |
                    (Px(row2, 2) << 11) |
                    (Px(row1, 0) << 7) |
                    (Px(row1, 1) << 6) |
                    (Px(row1, 2) << 5) |
                    (Px(row1, 3) << 4);

                for (int j = 0; j < width; j++)
                {
                    int pixel = decoder.ReadBit(contexts, contextLabel);
                    row[j] = (byte)pixel;

                    // At each pixel: Clear contextLabel pixels that are shifted
                    // out of the context, then add new ones.
                    contextLabel =
                        ((contextLabel & OldPixelMask) << 1) |
                        (j + 3 < width ? row2[j + 3] << 11 : 0) |
                        (j + 4 < width ? row1[j + 4] << 4 : 0) |
                        pixel;
                }
            }

            return bitmap;
        }

        /// <summary>6.2 Generic Region Decoding Procedure.</summary>
        public static Jbig2Bitmap DecodeBitmap(bool mmr, int width, int height, int templateIndex, bool prediction,
            byte[][] skip, List<Jbig2Point> at, DecodingContext decodingContext)
        {
            Jbig2Util.CheckBitmapSize(width, height);
            if (mmr)
            {
                var input = new Reader(decodingContext.Data, decodingContext.Start, decodingContext.End);
                return DecodeMmrBitmap(input, width, height, false);
            }

            // Use optimized version for the most common case
            if (templateIndex == 0 && skip == null && !prediction && at.Count == 4 &&
                at[0].X == 3 && at[0].Y == -1 &&
                at[1].X == -3 && at[1].Y == -1 &&
                at[2].X == 2 && at[2].Y == -2 &&
                at[3].X == -2 && at[3].Y == -2)
            {
                return DecodeBitmapTemplate0(width, height, decodingContext);
            }

            bool useskip = skip != null;
            var template = new List<Jbig2Point>(CodingTemplates[templateIndex]);
            template.AddRange(at);

            // Sorting is non-standard, and it is not required. But sorting increases
            // the number of template bits that can be reused from the previous
            // contextLabel in the main loop.
            template.Sort(delegate(Jbig2Point a, Jbig2Point b)
            {
                int dy = a.Y - b.Y;
                return dy != 0 ? dy : a.X - b.X;
            });

            int templateLength = template.Count;
            var templateX = new int[templateLength];
            var templateY = new int[templateLength];
            var changingTemplateEntries = new List<int>();
            int reuseMask = 0, minX = 0, maxX = 0, minY = 0;

            for (int k = 0; k < templateLength; k++)
            {
                templateX[k] = template[k].X;
                templateY[k] = template[k].Y;
                minX = Math.Min(minX, template[k].X);
                maxX = Math.Max(maxX, template[k].X);
                minY = Math.Min(minY, template[k].Y);
                // Check if the template pixel appears in two consecutive context labels,
                // so it can be reused. Otherwise, we add it to the list of changing
                // template entries.
                if (k < templateLength - 1 &&
                    template[k].Y == template[k + 1].Y &&
                    template[k].X == template[k + 1].X - 1)
                {
                    reuseMask |= 1 << (templateLength - 1 - k);
                }
                else
                {
                    changingTemplateEntries.Add(k);
                }
            }
            int changingEntriesLength = changingTemplateEntries.Count;

            var changingTemplateX = new int[changingEntriesLength];
            var changingTemplateY = new int[changingEntriesLength];
            var changingTemplateBit = new int[changingEntriesLength];
            for (int c = 0; c < changingEntriesLength; c++)
            {
                int k = changingTemplateEntries[c];
                changingTemplateX[c] = template[k].X;
                changingTemplateY[c] = template[k].Y;
                changingTemplateBit[c] = 1 << (templateLength - 1 - k);
            }

            // Get the safe bounding box edges from the width, height, minX, maxX, minY
            int sbbLeft = -minX;
            int sbbTop = -minY;
            int sbbRight = width - maxX;

            int pseudoPixelContext = ReusedContexts[templateIndex];
            byte[] row = new byte[width];
            var bitmap = new Jbig2Bitmap();

            ArithmeticDecoder decoder = decodingContext.Decoder;
            byte[] contexts = decodingContext.ContextCache.GetContexts("GB");

            int ltp = 0;
            int contextLabel = 0;
            for (int i = 0; i < height; i++)
            {
                decodingContext.CheckRowBudget(width);
                if (prediction)
                {
                    int sltp = decoder.ReadBit(contexts, pseudoPixelContext);
                    ltp ^= sltp;
                    if (ltp != 0)
                    {
                        bitmap.Add(row); // duplicate previous row
                        continue;
                    }
                }
                row = (byte[])row.Clone();
                bitmap.Add(row);
                for (int j = 0; j < width; j++)
                {
                    if (useskip && skip[i][j] != 0)
                    {
                        row[j] = 0;
                        continue;
                    }
                    // Are we in the middle of a scanline, so we can reuse contextLabel
                    // bits?
                    if (j >= sbbLeft && j < sbbRight && i >= sbbTop)
                    {
                        // If yes, we can just shift the bits that are reusable and only
                        // fetch the remaining ones.
                        contextLabel = (contextLabel << 1) & reuseMask;
                        for (int k = 0; k < changingEntriesLength; k++)
                        {
                            int i0 = i + changingTemplateY[k];
                            int j0 = j + changingTemplateX[k];
                            // A template pixel below the current row is not decoded yet: it reads as 0.
                            if (i0 < bitmap.Count && bitmap[i0][j0] != 0)
                            {
                                contextLabel |= changingTemplateBit[k];
                            }
                        }
                    }
                    else
                    {
                        // compute the contextLabel from scratch
                        contextLabel = 0;
                        int shift = templateLength - 1;
                        for (int k = 0; k < templateLength; k++, shift--)
                        {
                            int j0 = j + templateX[k];
                            if (j0 >= 0 && j0 < width)
                            {
                                int i0 = i + templateY[k];
                                // Rows not decoded yet read as 0 (PDFium: pixels outside the bitmap are 0).
                                if (i0 >= 0 && i0 < bitmap.Count)
                                {
                                    if (bitmap[i0][j0] != 0)
                                    {
                                        contextLabel |= 1 << shift;
                                    }
                                }
                            }
                        }
                    }
                    int pixel = decoder.ReadBit(contexts, contextLabel);
                    row[j] = (byte)pixel;
                }
            }
            return bitmap;
        }

        /// <summary>6.3.2 Generic Refinement Region Decoding Procedure.</summary>
        public static Jbig2Bitmap DecodeRefinement(int width, int height, int templateIndex, Jbig2Bitmap referenceBitmap,
            long offsetX, long offsetY, bool prediction, List<Jbig2Point> at, DecodingContext decodingContext)
        {
            Jbig2Util.CheckBitmapSize(width, height);
            var codingTemplate = new List<Jbig2Point>(RefinementCoding[templateIndex]);
            if (templateIndex == 0)
            {
                codingTemplate.Add(at[0]);
            }
            int codingTemplateLength = codingTemplate.Count;

            var referenceTemplate = new List<Jbig2Point>(RefinementReference[templateIndex]);
            if (templateIndex == 0)
            {
                referenceTemplate.Add(at[1]);
            }
            int referenceTemplateLength = referenceTemplate.Count;
            int referenceWidth = referenceBitmap[0].Length;
            int referenceHeight = referenceBitmap.Count;

            int pseudoPixelContext = RefinementReusedContexts[templateIndex];
            var bitmap = new Jbig2Bitmap();

            ArithmeticDecoder decoder = decodingContext.Decoder;
            byte[] contexts = decodingContext.ContextCache.GetContexts("GR");

            int ltp = 0;
            for (int i = 0; i < height; i++)
            {
                decodingContext.CheckRowBudget(width);
                if (prediction)
                {
                    int sltp = decoder.ReadBit(contexts, pseudoPixelContext);
                    ltp ^= sltp;
                    if (ltp != 0)
                    {
                        throw new Jbig2Error("prediction is not supported");
                    }
                }
                var row = new byte[width];
                bitmap.Add(row);
                for (int j = 0; j < width; j++)
                {
                    int contextLabel = 0;
                    for (int k = 0; k < codingTemplateLength; k++)
                    {
                        int i0 = i + codingTemplate[k].Y;
                        int j0 = j + codingTemplate[k].X;
                        if (i0 < 0 || j0 < 0 || j0 >= width)
                        {
                            contextLabel <<= 1; // out of bound pixel
                        }
                        else
                        {
                            contextLabel = (contextLabel << 1) | bitmap[i0][j0];
                        }
                    }
                    for (int k = 0; k < referenceTemplateLength; k++)
                    {
                        long i0 = i + referenceTemplate[k].Y - offsetY;
                        long j0 = j + referenceTemplate[k].X - offsetX;
                        if (i0 < 0 || i0 >= referenceHeight || j0 < 0 || j0 >= referenceWidth)
                        {
                            contextLabel <<= 1; // out of bound pixel
                        }
                        else
                        {
                            contextLabel = (contextLabel << 1) | referenceBitmap[(int)i0][(int)j0];
                        }
                    }
                    int pixel = decoder.ReadBit(contexts, contextLabel);
                    row[j] = (byte)pixel;
                }
            }

            return bitmap;
        }

        private static byte[] Subarray(byte[] row, int begin, int end)
        {
            if (begin > row.Length) begin = row.Length;
            if (end > row.Length) end = row.Length;
            if (end < begin) end = begin;
            var copy = new byte[end - begin];
            Buffer.BlockCopy(row, begin, copy, 0, copy.Length);
            return copy;
        }

        private static List<Jbig2Bitmap> Concat(List<Jbig2Bitmap> a, List<Jbig2Bitmap> b)
        {
            var result = new List<Jbig2Bitmap>(a.Count + b.Count);
            result.AddRange(a);
            result.AddRange(b);
            return result;
        }

        /// <summary>6.5.5 Decoding the symbol dictionary.</summary>
        public static List<Jbig2Bitmap> DecodeSymbolDictionary(bool huffman, bool refinement, List<Jbig2Bitmap> symbols,
            long numberOfNewSymbols, long numberOfExportedSymbols, HuffmanTables huffmanTables, int templateIndex,
            List<Jbig2Point> at, int refinementTemplateIndex, List<Jbig2Point> refinementAt,
            DecodingContext decodingContext, Reader huffmanInput)
        {
            if (huffman && refinement)
            {
                throw new Jbig2Error("symbol refinement with Huffman is not supported");
            }

            var newSymbols = new List<Jbig2Bitmap>();
            long currentHeight = 0;
            int symbolCodeLength = Jbig2Util.Log2(symbols.Count + numberOfNewSymbols);

            ArithmeticDecoder decoder = decodingContext.Decoder;
            ContextCache contextCache = decodingContext.ContextCache;
            HuffmanTable tableB1 = null;
            List<long> symbolWidths = null;
            if (huffman)
            {
                tableB1 = JbigHuffman.GetStandardTable(1); // standard table B.1
                symbolWidths = new List<long>();
                symbolCodeLength = Math.Max(symbolCodeLength, 1); // 6.5.8.2.3
            }

            int emptyClasses = 0, countAtClassStart = -1;
            while (newSymbols.Count < numberOfNewSymbols)
            {
                // Height classes without a symbol make no progress; damaged data would repeat them forever.
                int countNow = newSymbols.Count + (huffman ? symbolWidths.Count : 0);
                emptyClasses = countNow == countAtClassStart ? emptyClasses + 1 : 0;
                countAtClassStart = countNow;
                if (emptyClasses > 4096) throw new Jbig2Error("too many empty height classes");
                long? deltaHeight = huffman
                    ? huffmanTables.TableDeltaHeight.Decode(huffmanInput)
                    : DecodeInteger(contextCache, "IADH", decoder); // 6.5.6
                currentHeight += deltaHeight.GetValueOrDefault();
                long currentWidth = 0, totalWidth = 0;
                int firstSymbol = huffman ? symbolWidths.Count : 0;
                while (true)
                {
                    long? deltaWidth = huffman
                        ? huffmanTables.TableDeltaWidth.Decode(huffmanInput)
                        : DecodeInteger(contextCache, "IADW", decoder); // 6.5.7
                    if (deltaWidth == null)
                    {
                        break; // OOB
                    }
                    // The symbols of a dictionary never exceed its declared count; stops endless damaged data.
                    if ((huffman ? symbolWidths.Count : newSymbols.Count) >= numberOfNewSymbols)
                    {
                        throw new Jbig2Error("too many symbols in the symbol dictionary");
                    }
                    currentWidth += deltaWidth.Value;
                    totalWidth += currentWidth;
                    Jbig2Bitmap bitmap;
                    if (refinement)
                    {
                        // 6.5.8.2 Refinement/aggregate-coded symbol bitmap
                        long? numberOfInstances = DecodeInteger(contextCache, "IAAI", decoder);
                        if (numberOfInstances > 1)
                        {
                            bitmap = DecodeTextRegion(
                                huffman,
                                refinement,
                                Jbig2Util.Dim(currentWidth),
                                Jbig2Util.Dim(currentHeight),
                                0,
                                numberOfInstances.Value,
                                1, // strip size
                                Concat(symbols, newSymbols),
                                symbolCodeLength,
                                false, // transposed
                                0, // ds offset
                                1, // top left 7.4.3.1.1
                                0, // OR operator
                                huffmanTables,
                                refinementTemplateIndex,
                                refinementAt,
                                decodingContext,
                                0,
                                huffmanInput);
                        }
                        else
                        {
                            int symbolId = DecodeIAID(contextCache, decoder, symbolCodeLength);
                            long rdx = DecodeInteger(contextCache, "IARDX", decoder).GetValueOrDefault(); // 6.4.11.3
                            long rdy = DecodeInteger(contextCache, "IARDY", decoder).GetValueOrDefault(); // 6.4.11.4
                            if (symbolId < 0 || symbolId - symbols.Count >= newSymbols.Count)
                            {
                                throw new Jbig2Error("invalid symbol id");
                            }
                            Jbig2Bitmap symbol = symbolId < symbols.Count
                                ? symbols[symbolId]
                                : newSymbols[symbolId - symbols.Count];
                            bitmap = DecodeRefinement(
                                Jbig2Util.Dim(currentWidth),
                                Jbig2Util.Dim(currentHeight),
                                refinementTemplateIndex,
                                symbol,
                                rdx,
                                rdy,
                                false,
                                refinementAt,
                                decodingContext);
                        }
                        newSymbols.Add(bitmap);
                    }
                    else if (huffman)
                    {
                        // Store only symbol width and decode a collective bitmap when the
                        // height class is done.
                        symbolWidths.Add(currentWidth);
                    }
                    else
                    {
                        // 6.5.8.1 Direct-coded symbol bitmap
                        bitmap = DecodeBitmap(
                            false,
                            Jbig2Util.Dim(currentWidth),
                            Jbig2Util.Dim(currentHeight),
                            templateIndex,
                            false,
                            null,
                            at,
                            decodingContext);
                        newSymbols.Add(bitmap);
                    }
                }
                if (huffman && !refinement)
                {
                    // 6.5.9 Height class collective bitmap
                    long? bitmapSize = huffmanTables.TableBitmapSize.Decode(huffmanInput);
                    huffmanInput.ByteAlign();
                    Jbig2Bitmap collectiveBitmap;
                    if (bitmapSize == 0)
                    {
                        // Uncompressed collective bitmap
                        collectiveBitmap = ReadUncompressedBitmap(
                            huffmanInput,
                            Jbig2Util.Dim(totalWidth),
                            Jbig2Util.Dim(currentHeight));
                    }
                    else
                    {
                        // MMR collective bitmap
                        int originalEnd = huffmanInput.End;
                        int bitmapEnd = Jbig2Util.Clamp(huffmanInput.Position + bitmapSize.GetValueOrDefault());
                        huffmanInput.End = bitmapEnd;
                        collectiveBitmap = DecodeMmrBitmap(
                            huffmanInput,
                            Jbig2Util.Dim(totalWidth),
                            Jbig2Util.Dim(currentHeight),
                            false);
                        huffmanInput.End = originalEnd;
                        huffmanInput.Position = bitmapEnd;
                    }
                    int numberOfSymbolsDecoded = symbolWidths.Count;
                    if (firstSymbol == numberOfSymbolsDecoded - 1)
                    {
                        // collectiveBitmap is a single symbol.
                        newSymbols.Add(collectiveBitmap);
                    }
                    else
                    {
                        // Divide collectiveBitmap into symbols.
                        long xMin = 0;
                        for (int i = firstSymbol; i < numberOfSymbolsDecoded; i++)
                        {
                            long bitmapWidth = symbolWidths[i];
                            long xMax = xMin + bitmapWidth;
                            var symbolBitmap = new Jbig2Bitmap();
                            for (int y = 0; y < currentHeight; y++)
                            {
                                symbolBitmap.Add(Subarray(collectiveBitmap[y], Jbig2Util.Clamp(xMin),
                                    Jbig2Util.Clamp(xMax)));
                            }
                            newSymbols.Add(symbolBitmap);
                            xMin = xMax;
                        }
                    }
                }
            }

            // 6.5.10 Exported symbols
            var exportedSymbols = new List<Jbig2Bitmap>();
            var flags = new List<bool>();
            bool currentFlag = false;
            long totalSymbolsLength = symbols.Count + numberOfNewSymbols;
            int emptyRuns = 0;
            while (flags.Count < totalSymbolsLength)
            {
                long? runLength = huffman
                    ? tableB1.Decode(huffmanInput)
                    : DecodeInteger(contextCache, "IAEX", decoder);
                long run = runLength.GetValueOrDefault();
                if (run < 0)
                {
                    throw new Jbig2Error("invalid export run length");
                }
                // Runs alternate between the two flags, so a long series of empty runs never ends (damaged data).
                emptyRuns = run == 0 ? emptyRuns + 1 : 0;
                if (emptyRuns > 1000)
                {
                    throw new Jbig2Error("invalid export flags");
                }
                // Flags past the symbol count are never used; do not allocate them.
                run = Math.Min(run, totalSymbolsLength - flags.Count);
                while (run-- > 0)
                {
                    flags.Add(currentFlag);
                }
                currentFlag = !currentFlag;
            }
            int n;
            for (n = 0; n < symbols.Count; n++)
            {
                if (n < flags.Count && flags[n])
                {
                    exportedSymbols.Add(symbols[n]);
                }
            }
            for (int j = 0; j < numberOfNewSymbols; n++, j++)
            {
                if (n < flags.Count && flags[n])
                {
                    exportedSymbols.Add(j < newSymbols.Count ? newSymbols[j] : null);
                }
            }
            return exportedSymbols;
        }

        /// <summary>6.4 Text Region Decoding Procedure.</summary>
        public static Jbig2Bitmap DecodeTextRegion(bool huffman, bool refinement, int width, int height,
            int defaultPixelValue, long numberOfSymbolInstances, int stripSize, List<Jbig2Bitmap> inputSymbols,
            int symbolCodeLength, bool transposed, int dsOffset, int referenceCorner, int combinationOperator,
            HuffmanTables huffmanTables, int refinementTemplateIndex, List<Jbig2Point> refinementAt,
            DecodingContext decodingContext, int logStripSize, Reader huffmanInput)
        {
            Jbig2Util.CheckBitmapSize(width, height);
            if (huffman && refinement)
            {
                throw new Jbig2Error("refinement with Huffman is not supported");
            }

            // Prepare bitmap
            var bitmap = new Jbig2Bitmap();
            for (int n = 0; n < height; n++)
            {
                byte[] r = new byte[width];
                if (defaultPixelValue != 0)
                {
                    for (int j = 0; j < width; j++)
                    {
                        r[j] = (byte)defaultPixelValue;
                    }
                }
                bitmap.Add(r);
            }

            ArithmeticDecoder decoder = decodingContext.Decoder;
            ContextCache contextCache = decodingContext.ContextCache;

            long stripT = huffman
                ? -huffmanTables.TableDeltaT.Decode(huffmanInput).GetValueOrDefault()
                : -DecodeInteger(contextCache, "IADT", decoder).GetValueOrDefault(); // 6.4.6
            long firstS = 0;
            long i = 0;
            while (i < numberOfSymbolInstances)
            {
                long deltaT = huffman
                    ? huffmanTables.TableDeltaT.Decode(huffmanInput).GetValueOrDefault()
                    : DecodeInteger(contextCache, "IADT", decoder).GetValueOrDefault(); // 6.4.6
                stripT += deltaT;

                long deltaFirstS = huffman
                    ? huffmanTables.TableFirstS.Decode(huffmanInput).GetValueOrDefault()
                    : DecodeInteger(contextCache, "IAFS", decoder).GetValueOrDefault(); // 6.4.7
                firstS += deltaFirstS;
                long currentS = firstS;
                do
                {
                    long currentT = 0; // 6.4.9
                    if (stripSize > 1)
                    {
                        currentT = huffman
                            ? huffmanInput.ReadBits(logStripSize)
                            : DecodeInteger(contextCache, "IAIT", decoder).GetValueOrDefault();
                    }
                    long t = stripSize * stripT + currentT;
                    long symbolId = huffman
                        ? huffmanTables.SymbolIDTable.Decode(huffmanInput).GetValueOrDefault()
                        : DecodeIAID(contextCache, decoder, symbolCodeLength);
                    bool applyRefinement = refinement &&
                        (huffman
                            ? huffmanInput.ReadBit() != 0
                            : DecodeInteger(contextCache, "IARI", decoder).GetValueOrDefault() != 0);
                    if (symbolId < 0 || symbolId >= inputSymbols.Count)
                    {
                        throw new Jbig2Error("invalid symbol id " + symbolId);
                    }
                    Jbig2Bitmap symbolBitmap = inputSymbols[(int)symbolId];
                    long symbolWidth = symbolBitmap[0].Length;
                    long symbolHeight = symbolBitmap.Count;
                    if (applyRefinement)
                    {
                        long rdw = DecodeInteger(contextCache, "IARDW", decoder).GetValueOrDefault(); // 6.4.11.1
                        long rdh = DecodeInteger(contextCache, "IARDH", decoder).GetValueOrDefault(); // 6.4.11.2
                        long rdx = DecodeInteger(contextCache, "IARDX", decoder).GetValueOrDefault(); // 6.4.11.3
                        long rdy = DecodeInteger(contextCache, "IARDY", decoder).GetValueOrDefault(); // 6.4.11.4
                        symbolWidth += rdw;
                        symbolHeight += rdh;
                        symbolBitmap = DecodeRefinement(
                            Jbig2Util.Dim(symbolWidth),
                            Jbig2Util.Dim(symbolHeight),
                            refinementTemplateIndex,
                            symbolBitmap,
                            ((int)rdw >> 1) + rdx,
                            ((int)rdh >> 1) + rdy,
                            false,
                            refinementAt,
                            decodingContext);
                    }
                    long offsetT = t - ((referenceCorner & 1) != 0 ? 0 : symbolHeight - 1);
                    long offsetS = currentS - ((referenceCorner & 2) != 0 ? symbolWidth - 1 : 0);
                    if (transposed)
                    {
                        // Place Symbol Jbig2Bitmap from T1,S1
                        for (long s2 = 0; s2 < symbolHeight; s2++)
                        {
                            long rowIndex = offsetS + s2;
                            if (rowIndex < 0 || rowIndex >= bitmap.Count)
                            {
                                continue;
                            }
                            byte[] row = bitmap[(int)rowIndex];
                            byte[] symbolRow = symbolBitmap[(int)s2];
                            // To ignore Parts of Symbol bitmap which goes
                            // outside bitmap region
                            long maxWidth = Math.Min(width - offsetT, symbolWidth);
                            CombineRow(row, symbolRow, offsetT, 0, maxWidth, combinationOperator);
                        }
                        currentS += symbolHeight - 1;
                    }
                    else
                    {
                        for (long t2 = 0; t2 < symbolHeight; t2++)
                        {
                            long rowIndex = offsetT + t2;
                            if (rowIndex < 0 || rowIndex >= bitmap.Count)
                            {
                                continue;
                            }
                            byte[] row = bitmap[(int)rowIndex];
                            byte[] symbolRow = symbolBitmap[(int)t2];
                            CombineRow(row, symbolRow, offsetS, 0, symbolWidth, combinationOperator);
                        }
                        currentS += symbolWidth - 1;
                    }
                    i++;
                    // A strip holds at most the declared number of instances; stops endless damaged data.
                    if (i > numberOfSymbolInstances)
                    {
                        throw new Jbig2Error("too many symbol instances in the text region");
                    }
                    long? deltaS = huffman
                        ? huffmanTables.TableDeltaS.Decode(huffmanInput)
                        : DecodeInteger(contextCache, "IADS", decoder); // 6.4.8
                    if (deltaS == null)
                    {
                        break; // OOB
                    }
                    currentS += deltaS.Value + dsOffset;
                }
                while (true);
            }
            return bitmap;
        }

        // row[offset + s] op= symbolRow[s] for s in [from, to); positions outside either array are skipped, like
        // writes and reads outside a typed array.
        private static void CombineRow(byte[] row, byte[] symbolRow, long offset, long from, long to,
            int combinationOperator)
        {
            long lo = Math.Max(from, -offset);
            long hi = Math.Min(Math.Min(to, row.Length - offset), symbolRow.Length);
            for (long s = lo; s < hi; s++)
            {
                row[offset + s] = Jbig2Util.Combine(row[offset + s], symbolRow[s], combinationOperator);
            }
        }

        /// <summary>6.7 Pattern Dictionary Decoding Procedure.</summary>
        public static List<Jbig2Bitmap> DecodePatternDictionary(bool mmr, int patternWidth, int patternHeight,
            long maxPatternIndex, int template, DecodingContext decodingContext)
        {
            // PDFium: kJBig2MaxPatternIndex = 65535.
            if (maxPatternIndex < 0 || maxPatternIndex > 65535) throw new Jbig2Error("too many patterns: " + maxPatternIndex);
            var at = new List<Jbig2Point>();
            if (!mmr)
            {
                at.Add(new Jbig2Point(-patternWidth, 0));
                if (template == 0)
                {
                    at.Add(new Jbig2Point(-3, -1));
                    at.Add(new Jbig2Point(2, -2));
                    at.Add(new Jbig2Point(-2, -2));
                }
            }
            long collectiveWidth = (maxPatternIndex + 1) * patternWidth;
            Jbig2Util.CheckBitmapSize(collectiveWidth, patternHeight);
            Jbig2Bitmap collectiveBitmap = DecodeBitmap(
                mmr,
                Jbig2Util.Dim(collectiveWidth),
                patternHeight,
                template,
                false,
                null,
                at,
                decodingContext);
            // Divide collective bitmap into patterns.
            var patterns = new List<Jbig2Bitmap>();
            for (long i = 0; i <= maxPatternIndex; i++)
            {
                var patternBitmap = new Jbig2Bitmap();
                int xMin = Jbig2Util.Clamp(patternWidth * i);
                int xMax = Jbig2Util.Clamp(xMin + (long)patternWidth);
                for (int y = 0; y < patternHeight; y++)
                {
                    patternBitmap.Add(Subarray(collectiveBitmap[y], xMin, xMax));
                }
                patterns.Add(patternBitmap);
            }
            return patterns;
        }

        /// <summary>6.6 Halftone Region Decoding Procedure.</summary>
        public static Jbig2Bitmap DecodeHalftoneRegion(bool mmr, List<Jbig2Bitmap> patterns, int template, int regionWidth,
            int regionHeight, int defaultPixelValue, bool enableSkip, int combinationOperator, long gridWidth,
            long gridHeight, int gridOffsetX, int gridOffsetY, int gridVectorX, int gridVectorY,
            DecodingContext decodingContext)
        {
            Jbig2Util.CheckBitmapSize(regionWidth, regionHeight);
            Jbig2Util.CheckBitmapSize(gridWidth, gridHeight);

            // Prepare bitmap.
            var regionBitmap = new Jbig2Bitmap();
            for (int i = 0; i < regionHeight; i++)
            {
                byte[] r = new byte[regionWidth];
                if (defaultPixelValue != 0)
                {
                    for (int j = 0; j < regionWidth; j++)
                    {
                        r[j] = (byte)defaultPixelValue;
                    }
                }
                regionBitmap.Add(r);
            }

            int numberOfPatterns = patterns.Count;
            if (numberOfPatterns == 0 || patterns[0].Count == 0 || patterns[0][0].Length == 0)
            {
                throw new Jbig2Error("the halftone region has no patterns");
            }
            Jbig2Bitmap pattern0 = patterns[0];
            int patternWidth = pattern0[0].Length, patternHeight = pattern0.Count;
            int bitsPerValue = Jbig2Util.Log2(numberOfPatterns);
            var at = new List<Jbig2Point>();
            if (!mmr)
            {
                at.Add(new Jbig2Point(template <= 1 ? 3 : 2, -1));
                if (template == 0)
                {
                    at.Add(new Jbig2Point(-3, -1));
                    at.Add(new Jbig2Point(2, -2));
                    at.Add(new Jbig2Point(-2, -2));
                }
            }
            int gridW = Jbig2Util.Dim(gridWidth);
            int gridH = Jbig2Util.Dim(gridHeight);
            // 6.6.5.1 Computing HSKIP (PDFium CJBig2_HTRDProc::DecodeArith): grid cells whose pattern lies outside the region.
            byte[][] skip = null;
            if (enableSkip && !mmr)
            {
                skip = new byte[gridH][];
                for (int mg = 0; mg < gridH; mg++)
                {
                    skip[mg] = new byte[gridW];
                    long rowX = (long)gridOffsetX + (long)mg * gridVectorY;
                    long rowY = (long)gridOffsetY + (long)mg * gridVectorX;
                    for (int ng = 0; ng < gridW; ng++)
                    {
                        long sx = (rowX + (long)ng * gridVectorX) >> 8;
                        long sy = (rowY - (long)ng * gridVectorY) >> 8;
                        if (sx + patternWidth <= 0 || sx >= regionWidth || sy + patternHeight <= 0 || sy >= regionHeight)
                        {
                            skip[mg][ng] = 1;
                        }
                    }
                }
            }
            // Annex C. Gray-scale Image Decoding Procedure.
            var grayScaleBitPlanes = new Jbig2Bitmap[bitsPerValue];
            Reader mmrInput = null;
            if (mmr)
            {
                // MMR bit planes are in one continuous stream. Only EOFB codes indicate
                // the end of each bitmap, so EOFBs must be decoded.
                mmrInput = new Reader(decodingContext.Data, decodingContext.Start, decodingContext.End);
            }
            for (int i = bitsPerValue - 1; i >= 0; i--)
            {
                Jbig2Bitmap bitmap;
                if (mmr)
                {
                    bitmap = DecodeMmrBitmap(mmrInput, gridW, gridH, true);
                }
                else
                {
                    bitmap = DecodeBitmap(false, gridW, gridH, template, false, skip, at, decodingContext);
                }
                grayScaleBitPlanes[i] = bitmap;
            }
            // 6.6.5.2 Rendering the patterns.
            for (int mg = 0; mg < gridH; mg++)
            {
                for (int ng = 0; ng < gridW; ng++)
                {
                    int bit = 0;
                    int patternIndex = 0;
                    for (int j = bitsPerValue - 1; j >= 0; j--)
                    {
                        bit ^= grayScaleBitPlanes[j][mg][ng]; // Gray decoding
                        patternIndex |= bit << j;
                    }
                    // PDFium: a gray value past the last pattern selects the last pattern.
                    Jbig2Bitmap patternBitmap = patterns[Math.Min(patternIndex, numberOfPatterns - 1)];
                    int x = unchecked((int)((long)gridOffsetX + (long)mg * gridVectorY + (long)ng * gridVectorX)) >> 8;
                    int y = unchecked((int)((long)gridOffsetY + (long)mg * gridVectorX - (long)ng * gridVectorY)) >> 8;
                    // Draw patternBitmap at (x, y).
                    if (x >= 0 && (long)x + patternWidth <= regionWidth &&
                        y >= 0 && (long)y + patternHeight <= regionHeight)
                    {
                        for (int i = 0; i < patternHeight; i++)
                        {
                            byte[] regionRow = regionBitmap[y + i];
                            byte[] patternRow = patternBitmap[i];
                            for (int j = 0; j < patternWidth; j++)
                            {
                                regionRow[x + j] = Jbig2Util.Combine(regionRow[x + j], patternRow[j], combinationOperator);
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0; i < patternHeight; i++)
                        {
                            long regionY = (long)y + i;
                            if (regionY < 0 || regionY >= regionHeight)
                            {
                                continue;
                            }
                            byte[] regionRow = regionBitmap[(int)regionY];
                            byte[] patternRow = patternBitmap[i];
                            for (int j = 0; j < patternWidth; j++)
                            {
                                long regionX = (long)x + j;
                                if (regionX >= 0 && regionX < regionWidth)
                                {
                                    regionRow[(int)regionX] = Jbig2Util.Combine(regionRow[(int)regionX], patternRow[j], combinationOperator);
                                }
                            }
                        }
                    }
                }
            }
            return regionBitmap;
        }

        public static Jbig2Bitmap ReadUncompressedBitmap(Reader reader, int width, int height)
        {
            Jbig2Util.CheckBitmapSize(width, height);
            var bitmap = new Jbig2Bitmap();
            for (int y = 0; y < height; y++)
            {
                var row = new byte[width];
                bitmap.Add(row);
                for (int x = 0; x < width; x++)
                {
                    row[x] = (byte)reader.ReadBit();
                }
                reader.ByteAlign();
            }
            return bitmap;
        }

        public static Jbig2Bitmap DecodeMmrBitmap(Reader input, int width, int height, bool endOfBlock)
        {
            Jbig2Util.CheckBitmapSize(width, height);
            // MMR is the same compression algorithm as the PDF filter
            // CCITTFaxDecode with /K -1.
            Func<ICcittSource, int, int, bool, Func<int>> create = Jbig2Mmr.CreateReader;
            if (create == null)
            {
                throw new PdfException("JBIG2 MMR needs the CCITT decoder");
            }
            Func<int> readNextChar = create(input, width, height, endOfBlock);
            var bitmap = new Jbig2Bitmap();
            int currentByte = 0;
            bool eof = false;

            for (int y = 0; y < height; y++)
            {
                var row = new byte[width];
                bitmap.Add(row);
                int shift = -1;
                for (int x = 0; x < width; x++)
                {
                    if (shift < 0)
                    {
                        currentByte = readNextChar();
                        if (currentByte == -1)
                        {
                            // Set the rest of the bits to zero.
                            currentByte = 0;
                            eof = true;
                        }
                        shift = 7;
                    }
                    row[x] = (byte)((currentByte >> shift) & 1);
                    shift--;
                }
            }

            if (endOfBlock && !eof)
            {
                // Read until EOFB has been consumed.
                const int LookForEofLimit = 5;
                for (int i = 0; i < LookForEofLimit; i++)
                {
                    if (readNextChar() == -1)
                    {
                        break;
                    }
                }
            }

            return bitmap;
        }
    }
}
