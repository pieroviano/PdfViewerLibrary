// Ported from pdf.js src/core/jbig2.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Beyond pdf.js: the composition operators AND, XNOR and REPLACE, the halftone combination operator and HSKIP follow PDFium
// (core/fxcodec/jbig2/jbig2_image.cpp ComposeTo, jbig2_htrd_proc.cpp), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2, BSD-3-Clause,
// Copyright The PDFium Authors.
// Segment parsing and page composition. Left out: parseJbig2 / Jbig2Image.parse (standalone .jb2 files with a file
// header and random-access organisation; they are only built for the image-decoder bundle of pdf.js).
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>A byte range of JBIG2 data (the globals stream or the image stream).</summary>
    internal struct Jbig2Chunk
    {
        public byte[] Data;
        public int Start;
        public int End;
    }

    internal sealed class RegionInfo
    {
        public long Width;
        public long Height;
        public long X;
        public long Y;
        public int CombinationOperator;
    }

    internal sealed class SymbolDictionaryInfo
    {
        public bool Huffman;
        public bool Refinement;
        public int HuffmanDHSelector;
        public int HuffmanDWSelector;
        public int BitmapSizeSelector;
        public int AggregationInstancesSelector;
        public bool BitmapCodingContextUsed;
        public bool BitmapCodingContextRetained;
        public int Template;
        public int RefinementTemplate;
        public List<Jbig2Point> At;
        public List<Jbig2Point> RefinementAt;
        public long NumberOfExportedSymbols;
        public long NumberOfNewSymbols;
    }

    internal sealed class TextRegionInfo
    {
        public RegionInfo Info;
        public bool Huffman;
        public bool Refinement;
        public int LogStripSize;
        public int StripSize;
        public int ReferenceCorner;
        public bool Transposed;
        public int CombinationOperator;
        public int DefaultPixelValue;
        public int DsOffset;
        public int RefinementTemplate;
        public int HuffmanFS;
        public int HuffmanDS;
        public int HuffmanDT;
        public int HuffmanRefinementDW;
        public int HuffmanRefinementDH;
        public int HuffmanRefinementDX;
        public int HuffmanRefinementDY;
        public bool HuffmanRefinementSizeSelector;
        public List<Jbig2Point> RefinementAt;
        public long NumberOfSymbolInstances;
    }

    internal sealed class PatternDictionaryInfo
    {
        public bool Mmr;
        public int Template;
        public int PatternWidth;
        public int PatternHeight;
        public long MaxPatternIndex;
    }

    internal sealed class HalftoneRegionInfo
    {
        public RegionInfo Info;
        public bool Mmr;
        public int Template;
        public bool EnableSkip;
        public int CombinationOperator;
        public int DefaultPixelValue;
        public long GridWidth;
        public long GridHeight;
        public int GridOffsetX;
        public int GridOffsetY;
        public int GridVectorX;
        public int GridVectorY;
    }

    internal sealed class GenericRegionInfo
    {
        public RegionInfo Info;
        public bool Mmr;
        public int Template;
        public bool Prediction;
        public List<Jbig2Point> At;
    }

    internal sealed class PageInfo
    {
        public long Width;
        public long? Height;
        public long ResolutionX;
        public long ResolutionY;
        public bool Lossless;
        public bool Refinement;
        public int DefaultPixelValue;
        public int CombinationOperator;
        public bool RequiresBuffer;
        public bool CombinationOperatorOverride;
    }

    internal sealed class SegmentHeader
    {
        public long Number;
        public int Type;
        public string TypeName;
        public bool DeferredNonRetain;
        public List<int> RetainBits;
        public List<long> ReferredTo;
        public long PageAssociation;
        public long Length;
        public long HeaderEnd;
    }

    internal sealed class Segment
    {
        public SegmentHeader Header;
        public byte[] Data;
        public long Start;
        public long End;
    }

    /// <summary>Decodes the segments of embedded JBIG2 data (PDF organisation) into a packed 1-bit page.</summary>
    internal sealed class Jbig2Image
    {
        private const int RegionSegmentInformationFieldLength = 17;
        private const long UnknownLength = 0xffffffffL;
        private const long MaxPageBytes = 1L << 30;

        // 7.3 Segment types
        private static readonly string[] SegmentTypes = BuildSegmentTypes();

        private static string[] BuildSegmentTypes()
        {
            var types = new string[64];
            types[0] = "SymbolDictionary";
            types[4] = "IntermediateTextRegion";
            types[6] = "ImmediateTextRegion";
            types[7] = "ImmediateLosslessTextRegion";
            types[16] = "PatternDictionary";
            types[20] = "IntermediateHalftoneRegion";
            types[22] = "ImmediateHalftoneRegion";
            types[23] = "ImmediateLosslessHalftoneRegion";
            types[36] = "IntermediateGenericRegion";
            types[38] = "ImmediateGenericRegion";
            types[39] = "ImmediateLosslessGenericRegion";
            types[40] = "IntermediateGenericRefinementRegion";
            types[42] = "ImmediateGenericRefinementRegion";
            types[43] = "ImmediateLosslessGenericRefinementRegion";
            types[48] = "PageInformation";
            types[49] = "EndOfPage";
            types[50] = "EndOfStripe";
            types[51] = "EndOfFile";
            types[52] = "Profiles";
            types[53] = "Tables";
            types[62] = "Extension";
            return types;
        }

        // Visitor state
        private PageInfo _currentPageInfo;
        private byte[] _buffer;
        private Dictionary<long, List<Jbig2Bitmap>> _symbols;
        private Dictionary<long, List<Jbig2Bitmap>> _patterns;
        private Dictionary<long, HuffmanTable> _customTables;

        /// <summary>Parses the chunks in order (globals first) and returns the page, 1 bit per pixel, 1 = black.</summary>
        public byte[] ParseChunks(IList<Jbig2Chunk> chunks)
        {
            for (int i = 0, ii = chunks.Count; i < ii; i++)
            {
                Jbig2Chunk chunk = chunks[i];
                List<Segment> segments = ReadSegments(chunk.Data, chunk.Start, chunk.End);
                for (int s = 0; s < segments.Count; s++)
                {
                    ProcessSegment(segments[s]);
                }
            }
            if (_buffer == null)
            {
                throw new Jbig2Error("no page information");
            }
            return _buffer;
        }

        private static List<Jbig2Point> ReadAt(byte[] data, ref long position, int count)
        {
            var at = new List<Jbig2Point>();
            for (int i = 0; i < count; i++)
            {
                at.Add(new Jbig2Point(Jbig2Util.ReadInt8(data, position), Jbig2Util.ReadInt8(data, position + 1)));
                position += 2;
            }
            return at;
        }

        // 7.4.1 Region segment information field
        private static RegionInfo ReadRegionSegmentInformation(byte[] data, long start)
        {
            return new RegionInfo
            {
                Width = Jbig2Util.ReadUint32(data, start),
                Height = Jbig2Util.ReadUint32(data, start + 4),
                X = Jbig2Util.ReadUint32(data, start + 8),
                Y = Jbig2Util.ReadUint32(data, start + 12),
                CombinationOperator = Jbig2Util.At(data, start + 16) & 7,
            };
        }

        private static SegmentHeader ReadSegmentHeader(byte[] data, long start)
        {
            var segmentHeader = new SegmentHeader();
            segmentHeader.Number = Jbig2Util.ReadUint32(data, start);
            int flags = Jbig2Util.At(data, start + 4);
            int segmentType = flags & 0x3f;
            if (SegmentTypes[segmentType] == null)
            {
                throw new Jbig2Error("invalid segment type: " + segmentType);
            }
            segmentHeader.Type = segmentType;
            segmentHeader.TypeName = SegmentTypes[segmentType];
            segmentHeader.DeferredNonRetain = (flags & 0x80) != 0;

            bool pageAssociationFieldSize = (flags & 0x40) != 0;
            int referredFlags = Jbig2Util.At(data, start + 5);
            long referredToCount = (referredFlags >> 5) & 7;
            var retainBits = new List<int> { referredFlags & 31 };
            long position = start + 6;
            // Deviation from pdf.js 3.11, which compares the whole byte (referredFlags == 7) and so never takes the
            // long form for real files: 7.2.4 puts the count field in the top 3 bits, and the retain bits take
            // ceil((count + 1) / 8) bytes.
            int countField = (referredFlags >> 5) & 7;
            if (countField == 7)
            {
                referredToCount = Jbig2Util.ReadUint32(data, position - 1) & 0x1fffffff;
                position += 3;
                long bytes = (referredToCount + 8) >> 3;
                retainBits[0] = Jbig2Util.At(data, position++);
                while (--bytes > 0)
                {
                    retainBits.Add(Jbig2Util.At(data, position++));
                }
            }
            else if (countField == 5 || countField == 6)
            {
                throw new Jbig2Error("invalid referred-to flags");
            }

            segmentHeader.RetainBits = retainBits;

            int referredToSegmentNumberSize = 4;
            if (segmentHeader.Number <= 256)
            {
                referredToSegmentNumberSize = 1;
            }
            else if (segmentHeader.Number <= 65536)
            {
                referredToSegmentNumberSize = 2;
            }
            // Each referred-to number takes at least one byte, so a larger count can only come from damaged data.
            if (referredToCount > data.Length)
            {
                throw new Jbig2Error("invalid referred-to segment count");
            }
            var referredTo = new List<long>();
            for (long i = 0; i < referredToCount; i++)
            {
                long number;
                if (referredToSegmentNumberSize == 1)
                {
                    number = Jbig2Util.At(data, position);
                }
                else if (referredToSegmentNumberSize == 2)
                {
                    number = Jbig2Util.ReadUint16(data, position);
                }
                else
                {
                    number = Jbig2Util.ReadUint32(data, position);
                }
                referredTo.Add(number);
                position += referredToSegmentNumberSize;
            }
            segmentHeader.ReferredTo = referredTo;
            if (!pageAssociationFieldSize)
            {
                segmentHeader.PageAssociation = Jbig2Util.At(data, position++);
            }
            else
            {
                segmentHeader.PageAssociation = Jbig2Util.ReadUint32(data, position);
                position += 4;
            }
            segmentHeader.Length = Jbig2Util.ReadUint32(data, position);
            position += 4;

            if (segmentHeader.Length == UnknownLength)
            {
                // 7.2.7 Segment data length, unknown segment length
                if (segmentType == 38)
                {
                    // ImmediateGenericRegion
                    RegionInfo genericRegionInfo = ReadRegionSegmentInformation(data, position);
                    int genericRegionSegmentFlags =
                        Jbig2Util.At(data, position + RegionSegmentInformationFieldLength);
                    bool genericRegionMmr = (genericRegionSegmentFlags & 1) != 0;
                    // searching for the segment end
                    const int searchPatternLength = 6;
                    var searchPattern = new int[searchPatternLength];
                    if (!genericRegionMmr)
                    {
                        searchPattern[0] = 0xff;
                        searchPattern[1] = 0xac;
                    }
                    long height = genericRegionInfo.Height;
                    searchPattern[2] = (int)((height >> 24) & 0xff);
                    searchPattern[3] = (int)((height >> 16) & 0xff);
                    searchPattern[4] = (int)((height >> 8) & 0xff);
                    searchPattern[5] = (int)(height & 0xff);
                    for (long i = position, ii = data.Length; i < ii; i++)
                    {
                        int j = 0;
                        while (j < searchPatternLength && i + j < data.Length && searchPattern[j] == data[i + j])
                        {
                            j++;
                        }
                        if (j == searchPatternLength)
                        {
                            // As in pdf.js, this is the absolute index of the end, not a length relative to the
                            // segment data.
                            segmentHeader.Length = i + searchPatternLength;
                            break;
                        }
                    }
                    if (segmentHeader.Length == UnknownLength)
                    {
                        throw new Jbig2Error("segment end was not found");
                    }
                }
                else
                {
                    throw new Jbig2Error("invalid unknown segment length");
                }
            }
            segmentHeader.HeaderEnd = position;
            return segmentHeader;
        }

        private static List<Segment> ReadSegments(byte[] data, int start, int end)
        {
            var segments = new List<Segment>();
            long position = start;
            while (position < end)
            {
                SegmentHeader segmentHeader = ReadSegmentHeader(data, position);
                position = segmentHeader.HeaderEnd;
                var segment = new Segment { Header = segmentHeader, Data = data };
                segment.Start = position;
                position += segmentHeader.Length;
                segment.End = position;
                segments.Add(segment);
                if (segmentHeader.Type == 51)
                {
                    break; // end of file is found
                }
            }
            return segments;
        }

        private void ProcessSegment(Segment segment)
        {
            SegmentHeader header = segment.Header;

            byte[] data = segment.Data;
            long position = segment.Start;
            int end = Jbig2Util.Clamp(segment.End);
            switch (header.Type)
            {
                case 0: // SymbolDictionary
                {
                    // 7.4.2 Symbol dictionary segment syntax
                    var dictionary = new SymbolDictionaryInfo();
                    int dictionaryFlags = Jbig2Util.ReadUint16(data, position); // 7.4.2.1.1
                    dictionary.Huffman = (dictionaryFlags & 1) != 0;
                    dictionary.Refinement = (dictionaryFlags & 2) != 0;
                    dictionary.HuffmanDHSelector = (dictionaryFlags >> 2) & 3;
                    dictionary.HuffmanDWSelector = (dictionaryFlags >> 4) & 3;
                    dictionary.BitmapSizeSelector = (dictionaryFlags >> 6) & 1;
                    dictionary.AggregationInstancesSelector = (dictionaryFlags >> 7) & 1;
                    dictionary.BitmapCodingContextUsed = (dictionaryFlags & 256) != 0;
                    dictionary.BitmapCodingContextRetained = (dictionaryFlags & 512) != 0;
                    dictionary.Template = (dictionaryFlags >> 10) & 3;
                    dictionary.RefinementTemplate = (dictionaryFlags >> 12) & 1;
                    position += 2;
                    if (!dictionary.Huffman)
                    {
                        dictionary.At = ReadAt(data, ref position, dictionary.Template == 0 ? 4 : 1);
                    }
                    if (dictionary.Refinement && dictionary.RefinementTemplate == 0)
                    {
                        dictionary.RefinementAt = ReadAt(data, ref position, 2);
                    }
                    dictionary.NumberOfExportedSymbols = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    dictionary.NumberOfNewSymbols = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    // PDFium: kJBig2MaxExportSymbols / kJBig2MaxNewSymbols.
                    if (dictionary.NumberOfExportedSymbols > Jbig2Util.MaxSymbols || dictionary.NumberOfNewSymbols > Jbig2Util.MaxSymbols)
                    {
                        throw new Jbig2Error("too many symbols in the dictionary");
                    }
                    OnSymbolDictionary(dictionary, header.Number, header.ReferredTo, data,
                        Jbig2Util.Clamp(position), end);
                    break;
                }
                case 6: // ImmediateTextRegion
                case 7: // ImmediateLosslessTextRegion
                {
                    var textRegion = new TextRegionInfo();
                    textRegion.Info = ReadRegionSegmentInformation(data, position);
                    position += RegionSegmentInformationFieldLength;
                    int textRegionSegmentFlags = Jbig2Util.ReadUint16(data, position);
                    position += 2;
                    textRegion.Huffman = (textRegionSegmentFlags & 1) != 0;
                    textRegion.Refinement = (textRegionSegmentFlags & 2) != 0;
                    textRegion.LogStripSize = (textRegionSegmentFlags >> 2) & 3;
                    textRegion.StripSize = 1 << textRegion.LogStripSize;
                    textRegion.ReferenceCorner = (textRegionSegmentFlags >> 4) & 3;
                    textRegion.Transposed = (textRegionSegmentFlags & 64) != 0;
                    textRegion.CombinationOperator = (textRegionSegmentFlags >> 7) & 3;
                    textRegion.DefaultPixelValue = (textRegionSegmentFlags >> 9) & 1;
                    textRegion.DsOffset = (textRegionSegmentFlags << 17) >> 27;
                    textRegion.RefinementTemplate = (textRegionSegmentFlags >> 15) & 1;
                    if (textRegion.Huffman)
                    {
                        int textRegionHuffmanFlags = Jbig2Util.ReadUint16(data, position);
                        position += 2;
                        textRegion.HuffmanFS = textRegionHuffmanFlags & 3;
                        textRegion.HuffmanDS = (textRegionHuffmanFlags >> 2) & 3;
                        textRegion.HuffmanDT = (textRegionHuffmanFlags >> 4) & 3;
                        textRegion.HuffmanRefinementDW = (textRegionHuffmanFlags >> 6) & 3;
                        textRegion.HuffmanRefinementDH = (textRegionHuffmanFlags >> 8) & 3;
                        textRegion.HuffmanRefinementDX = (textRegionHuffmanFlags >> 10) & 3;
                        textRegion.HuffmanRefinementDY = (textRegionHuffmanFlags >> 12) & 3;
                        textRegion.HuffmanRefinementSizeSelector = (textRegionHuffmanFlags & 0x4000) != 0;
                    }
                    if (textRegion.Refinement && textRegion.RefinementTemplate == 0)
                    {
                        textRegion.RefinementAt = ReadAt(data, ref position, 2);
                    }
                    textRegion.NumberOfSymbolInstances = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    // PDFium: an instance takes at least 1/4 bit, so the stream holds at most 32 instances per byte.
                    if (textRegion.NumberOfSymbolInstances > (long)data.Length * 32)
                    {
                        throw new Jbig2Error("invalid number of symbol instances");
                    }
                    OnImmediateTextRegion(textRegion, header.ReferredTo, data, Jbig2Util.Clamp(position), end);
                    break;
                }
                case 16: // PatternDictionary
                {
                    // 7.4.4. Pattern dictionary segment syntax
                    var patternDictionary = new PatternDictionaryInfo();
                    int patternDictionaryFlags = Jbig2Util.At(data, position++);
                    patternDictionary.Mmr = (patternDictionaryFlags & 1) != 0;
                    patternDictionary.Template = (patternDictionaryFlags >> 1) & 3;
                    patternDictionary.PatternWidth = Jbig2Util.At(data, position++);
                    patternDictionary.PatternHeight = Jbig2Util.At(data, position++);
                    patternDictionary.MaxPatternIndex = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    OnPatternDictionary(patternDictionary, header.Number, data, Jbig2Util.Clamp(position), end);
                    break;
                }
                case 22: // ImmediateHalftoneRegion
                case 23: // ImmediateLosslessHalftoneRegion
                {
                    // 7.4.5 Halftone region segment syntax
                    var halftoneRegion = new HalftoneRegionInfo();
                    halftoneRegion.Info = ReadRegionSegmentInformation(data, position);
                    position += RegionSegmentInformationFieldLength;
                    int halftoneRegionFlags = Jbig2Util.At(data, position++);
                    halftoneRegion.Mmr = (halftoneRegionFlags & 1) != 0;
                    halftoneRegion.Template = (halftoneRegionFlags >> 1) & 3;
                    halftoneRegion.EnableSkip = (halftoneRegionFlags & 8) != 0;
                    halftoneRegion.CombinationOperator = (halftoneRegionFlags >> 4) & 7;
                    halftoneRegion.DefaultPixelValue = (halftoneRegionFlags >> 7) & 1;
                    halftoneRegion.GridWidth = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    halftoneRegion.GridHeight = Jbig2Util.ReadUint32(data, position);
                    position += 4;
                    halftoneRegion.GridOffsetX = unchecked((int)Jbig2Util.ReadUint32(data, position));
                    position += 4;
                    halftoneRegion.GridOffsetY = unchecked((int)Jbig2Util.ReadUint32(data, position));
                    position += 4;
                    halftoneRegion.GridVectorX = Jbig2Util.ReadUint16(data, position);
                    position += 2;
                    halftoneRegion.GridVectorY = Jbig2Util.ReadUint16(data, position);
                    position += 2;
                    OnImmediateHalftoneRegion(halftoneRegion, header.ReferredTo, data, Jbig2Util.Clamp(position),
                        end);
                    break;
                }
                case 38: // ImmediateGenericRegion
                case 39: // ImmediateLosslessGenericRegion
                {
                    var genericRegion = new GenericRegionInfo();
                    genericRegion.Info = ReadRegionSegmentInformation(data, position);
                    position += RegionSegmentInformationFieldLength;
                    int genericRegionSegmentFlags = Jbig2Util.At(data, position++);
                    genericRegion.Mmr = (genericRegionSegmentFlags & 1) != 0;
                    genericRegion.Template = (genericRegionSegmentFlags >> 1) & 3;
                    genericRegion.Prediction = (genericRegionSegmentFlags & 8) != 0;
                    if (!genericRegion.Mmr)
                    {
                        genericRegion.At = ReadAt(data, ref position, genericRegion.Template == 0 ? 4 : 1);
                    }
                    OnImmediateGenericRegion(genericRegion, data, Jbig2Util.Clamp(position), end);
                    break;
                }
                case 48: // PageInformation
                {
                    var pageInfo = new PageInfo
                    {
                        Width = Jbig2Util.ReadUint32(data, position),
                        Height = Jbig2Util.ReadUint32(data, position + 4),
                        ResolutionX = Jbig2Util.ReadUint32(data, position + 8),
                        ResolutionY = Jbig2Util.ReadUint32(data, position + 12),
                    };
                    if (pageInfo.Height == UnknownLength)
                    {
                        pageInfo.Height = null;
                    }
                    int pageSegmentFlags = Jbig2Util.At(data, position + 16);
                    // pageStripingInformation (position + 17) is read but not used by pdf.js.
                    pageInfo.Lossless = (pageSegmentFlags & 1) != 0;
                    pageInfo.Refinement = (pageSegmentFlags & 2) != 0;
                    pageInfo.DefaultPixelValue = (pageSegmentFlags >> 2) & 1;
                    pageInfo.CombinationOperator = (pageSegmentFlags >> 3) & 3;
                    pageInfo.RequiresBuffer = (pageSegmentFlags & 32) != 0;
                    pageInfo.CombinationOperatorOverride = (pageSegmentFlags & 64) != 0;
                    OnPageInformation(pageInfo);
                    break;
                }
                case 49: // EndOfPage
                    break;
                case 50: // EndOfStripe
                    // Extension to pdf.js: the end row of a stripe sizes a page of unknown height.
                    EnsureRows(Jbig2Util.ReadUint32(data, position) + 1);
                    break;
                case 51: // EndOfFile
                    break;
                case 53: // Tables
                    OnTables(header.Number, data, Jbig2Util.Clamp(position), end);
                    break;
                case 62: // 7.4.15 defines 2 extension types which
                    // are comments and can be ignored.
                    break;
                default:
                    throw new Jbig2Error("segment type " + header.TypeName + "(" + header.Type +
                                         ") is not implemented");
            }
        }

        private void OnPageInformation(PageInfo info)
        {
            _currentPageInfo = info;
            long rowSize = (info.Width + 7) >> 3;
            // An unknown height gives an empty buffer in pdf.js (NaN length), so no region is drawn. Here the buffer
            // grows with the regions and the end-of-stripe rows instead (EnsureRows).
            long size = info.Height.HasValue ? rowSize * info.Height.Value : 0;
            if (size > MaxPageBytes)
            {
                throw new Jbig2Error("invalid page size");
            }
            var buffer = new byte[size];
            // The contents of new arrays are initialized to 0.
            // Fill the buffer with 0xFF only if info.defaultPixelValue is set
            if (info.DefaultPixelValue != 0)
            {
                for (int i = 0; i < buffer.Length; i++) buffer[i] = 0xff;
            }
            _buffer = buffer;
        }

        // Grows the buffer of a page with unknown height to hold the given number of rows.
        private void EnsureRows(long rows)
        {
            PageInfo pageInfo = _currentPageInfo;
            if (pageInfo == null || pageInfo.Height.HasValue || _buffer == null)
            {
                return;
            }
            long rowSize = (pageInfo.Width + 7) >> 3;
            long size = rowSize * rows;
            if (size > MaxPageBytes)
            {
                throw new Jbig2Error("invalid page size");
            }
            if (size <= _buffer.Length)
            {
                return;
            }
            var grown = new byte[size];
            Buffer.BlockCopy(_buffer, 0, grown, 0, _buffer.Length);
            if (pageInfo.DefaultPixelValue != 0)
            {
                for (long i = _buffer.Length; i < size; i++) grown[i] = 0xff;
            }
            _buffer = grown;
        }

        private void DrawBitmap(RegionInfo regionInfo, Jbig2Bitmap bitmap)
        {
            PageInfo pageInfo = _currentPageInfo;
            if (pageInfo == null)
            {
                throw new Jbig2Error("region without page information");
            }
            long width = regionInfo.Width;
            long height = regionInfo.Height;
            long rowSize = (pageInfo.Width + 7) >> 3;
            int combinationOperator = pageInfo.CombinationOperatorOverride
                ? regionInfo.CombinationOperator
                : pageInfo.CombinationOperator;
            EnsureRows(regionInfo.Y + regionInfo.Height);
            byte[] buffer = _buffer;
            int x = unchecked((int)regionInfo.X);
            int mask0 = 128 >> (x & 7);
            long offset0 = regionInfo.Y * rowSize + (x >> 3);
            for (long i = 0; i < height; i++)
            {
                int mask = mask0;
                long offset = offset0;
                byte[] row = i < bitmap.Count ? bitmap[(int)i] : null;
                for (long j = 0; j < width; j++)
                {
                    // Writes outside the buffer or the page width are ignored (PDFium clips the composition).
                    if (offset >= 0 && offset < buffer.Length && x + j >= 0 && x + j < pageInfo.Width)
                    {
                        byte src = row != null && j < row.Length ? row[j] : (byte)0;
                        // OR and XOR with a 0 source pixel leave the destination unchanged.
                        if (src != 0 || (combinationOperator != 0 && combinationOperator != 2))
                        {
                            byte dst = (byte)((buffer[offset] & mask) != 0 ? 1 : 0);
                            if (Jbig2Util.Combine(dst, src, combinationOperator) != 0) buffer[offset] |= (byte)mask;
                            else buffer[offset] &= (byte)~mask;
                        }
                    }
                    mask >>= 1;
                    if (mask == 0)
                    {
                        mask = 128;
                        offset++;
                    }
                }
                offset0 += rowSize;
            }
        }

        private void OnImmediateGenericRegion(GenericRegionInfo region, byte[] data, int start, int end)
        {
            RegionInfo regionInfo = region.Info;
            var decodingContext = new DecodingContext(data, start, end);
            Jbig2Bitmap bitmap = Jbig2Decoder.DecodeBitmap(
                region.Mmr,
                Jbig2Util.Dim(regionInfo.Width),
                Jbig2Util.Dim(regionInfo.Height),
                region.Template,
                region.Prediction,
                null,
                region.At,
                decodingContext);
            DrawBitmap(regionInfo, bitmap);
        }

        private void OnSymbolDictionary(SymbolDictionaryInfo dictionary, long currentSegment,
            List<long> referredSegments, byte[] data, int start, int end)
        {
            HuffmanTables huffmanTables = null;
            Reader huffmanInput = null;
            if (dictionary.Huffman)
            {
                huffmanTables = JbigHuffman.GetSymbolDictionaryHuffmanTables(dictionary, referredSegments,
                    _customTables);
                huffmanInput = new Reader(data, start, end);
            }

            // Combines exported symbols from all referred segments
            if (_symbols == null)
            {
                _symbols = new Dictionary<long, List<Jbig2Bitmap>>();
            }

            var inputSymbols = new List<Jbig2Bitmap>();
            foreach (long referredSegment in referredSegments)
            {
                List<Jbig2Bitmap> referredSymbols;
                // referredSymbols is missing when we have a reference to a Tables
                // segment instead of a SymbolDictionary.
                if (_symbols.TryGetValue(referredSegment, out referredSymbols))
                {
                    inputSymbols.AddRange(referredSymbols);
                }
            }

            var decodingContext = new DecodingContext(data, start, end);
            _symbols[currentSegment] = Jbig2Decoder.DecodeSymbolDictionary(
                dictionary.Huffman,
                dictionary.Refinement,
                inputSymbols,
                dictionary.NumberOfNewSymbols,
                dictionary.NumberOfExportedSymbols,
                huffmanTables,
                dictionary.Template,
                dictionary.At,
                dictionary.RefinementTemplate,
                dictionary.RefinementAt,
                decodingContext,
                huffmanInput);
        }

        private void OnImmediateTextRegion(TextRegionInfo region, List<long> referredSegments, byte[] data,
            int start, int end)
        {
            RegionInfo regionInfo = region.Info;
            HuffmanTables huffmanTables = null;
            Reader huffmanInput = null;

            // Combines exported symbols from all referred segments
            var inputSymbols = new List<Jbig2Bitmap>();
            foreach (long referredSegment in referredSegments)
            {
                List<Jbig2Bitmap> referredSymbols;
                if (_symbols != null && _symbols.TryGetValue(referredSegment, out referredSymbols))
                {
                    inputSymbols.AddRange(referredSymbols);
                }
            }
            int symbolCodeLength = Jbig2Util.Log2(inputSymbols.Count);
            if (region.Huffman)
            {
                huffmanInput = new Reader(data, start, end);
                huffmanTables = JbigHuffman.GetTextRegionHuffmanTables(region, referredSegments, _customTables,
                    inputSymbols.Count, huffmanInput);
            }

            var decodingContext = new DecodingContext(data, start, end);
            Jbig2Bitmap bitmap = Jbig2Decoder.DecodeTextRegion(
                region.Huffman,
                region.Refinement,
                Jbig2Util.Dim(regionInfo.Width),
                Jbig2Util.Dim(regionInfo.Height),
                region.DefaultPixelValue,
                region.NumberOfSymbolInstances,
                region.StripSize,
                inputSymbols,
                symbolCodeLength,
                region.Transposed,
                region.DsOffset,
                region.ReferenceCorner,
                region.CombinationOperator,
                huffmanTables,
                region.RefinementTemplate,
                region.RefinementAt,
                decodingContext,
                region.LogStripSize,
                huffmanInput);
            DrawBitmap(regionInfo, bitmap);
        }

        private void OnPatternDictionary(PatternDictionaryInfo dictionary, long currentSegment, byte[] data,
            int start, int end)
        {
            if (_patterns == null)
            {
                _patterns = new Dictionary<long, List<Jbig2Bitmap>>();
            }
            var decodingContext = new DecodingContext(data, start, end);
            _patterns[currentSegment] = Jbig2Decoder.DecodePatternDictionary(
                dictionary.Mmr,
                dictionary.PatternWidth,
                dictionary.PatternHeight,
                dictionary.MaxPatternIndex,
                dictionary.Template,
                decodingContext);
        }

        private void OnImmediateHalftoneRegion(HalftoneRegionInfo region, List<long> referredSegments, byte[] data,
            int start, int end)
        {
            // HalftoneRegion refers to exactly one PatternDictionary.
            List<Jbig2Bitmap> patterns;
            if (_patterns == null || referredSegments.Count == 0 ||
                !_patterns.TryGetValue(referredSegments[0], out patterns))
            {
                throw new Jbig2Error("halftone region without pattern dictionary");
            }
            RegionInfo regionInfo = region.Info;
            var decodingContext = new DecodingContext(data, start, end);
            Jbig2Bitmap bitmap = Jbig2Decoder.DecodeHalftoneRegion(
                region.Mmr,
                patterns,
                region.Template,
                Jbig2Util.Dim(regionInfo.Width),
                Jbig2Util.Dim(regionInfo.Height),
                region.DefaultPixelValue,
                region.EnableSkip,
                region.CombinationOperator,
                region.GridWidth,
                region.GridHeight,
                region.GridOffsetX,
                region.GridOffsetY,
                region.GridVectorX,
                region.GridVectorY,
                decodingContext);
            DrawBitmap(regionInfo, bitmap);
        }

        private void OnTables(long currentSegment, byte[] data, int start, int end)
        {
            if (_customTables == null)
            {
                _customTables = new Dictionary<long, HuffmanTable>();
            }
            _customTables[currentSegment] = JbigHuffman.DecodeTablesSegment(data, start, end);
        }
    }
}
