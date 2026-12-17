// Ported from pdf.js src/core/jpx.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Data structures that jpx.js keeps in untyped object literals.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>A JPEG 2000 decoding error (pdf.js <c>JpxError</c>).</summary>
    public class JpxException : PdfException
    {
        public JpxException(string message) : base("JPX error: " + message) { }
    }

    /// <summary>A decoded tile (or the whole image when it has a single tile): interleaved 8-bit samples.</summary>
    public sealed class JpxTile
    {
        public int Left { get; internal set; }
        public int Top { get; internal set; }
        public int Width { get; internal set; }
        public int Height { get; internal set; }
        public byte[] Items { get; internal set; }
    }

    internal sealed class JpxSiz
    {
        public long Xsiz, Ysiz, XOsiz, YOsiz, XTsiz, YTsiz, XTOsiz, YTOsiz;
        public int Csiz;
    }

    internal sealed class JpxComponent
    {
        public int Precision;
        public bool IsSigned;
        public int XRsiz, YRsiz;
        public int X0, X1, Y0, Y1, Width, Height;
    }

    internal sealed class JpxPrecinctSize
    {
        public int PPx, PPy;
    }

    // Coding style default (COD) or component (COC) parameters.
    internal sealed class JpxCod
    {
        public bool EntropyCoderWithCustomPrecincts;
        public bool SopMarkerUsed;
        public bool EphMarkerUsed;
        public int ProgressionOrder;
        public int LayersCount;
        public int MultipleComponentTransform;
        public int DecompositionLevelsCount;
        public int Xcb, Ycb;
        public bool SelectiveArithmeticCodingBypass;
        public bool ResetContextProbabilities;
        public bool TerminationOnEachCodingPass;
        public bool VerticallyStripe;
        public bool PredictableTermination;
        public bool SegmentationSymbolUsed;
        public int ReversibleTransformation;
        public List<JpxPrecinctSize> PrecinctsSizes;
    }

    internal sealed class JpxSpqcd
    {
        public int Epsilon, Mu;
    }

    // Quantization default (QCD) or component (QCC) parameters.
    internal sealed class JpxQuantization
    {
        public bool NoQuantization;
        public bool ScalarExpounded;
        public int GuardBits;
        public List<JpxSpqcd> SPqcds;
    }

    internal sealed class JpxPrecinctParameters
    {
        public int PrecinctWidth, PrecinctHeight, NumPrecinctsWide, NumPrecinctsHigh, NumPrecincts;
        public int PrecinctWidthInSubband, PrecinctHeightInSubband;
    }

    internal sealed class JpxPrecinct
    {
        public int CbxMin, CbyMin, CbxMax, CbyMax;
        public JpxInclusionTree InclusionTree;
        public JpxTagTree ZeroBitPlanesTree;
    }

    internal sealed class JpxCodedData
    {
        public byte[] Data;
        public int Start, End, CodingPasses;
    }

    internal sealed class JpxCodeblock
    {
        public int Cbx, Cby, Tbx0, Tby0, Tbx1, Tby1;
        public int Tbx0_, Tby0_, Tbx1_, Tby1_;
        public int PrecinctNumber;
        public string SubbandType;
        public int Lblock;
        public JpxPrecinct Precinct;
        public bool Included;
        public int ZeroBitPlanes;
        public List<JpxCodedData> Data;
    }

    internal sealed class JpxSubband
    {
        public string Type;
        public int Tbx0, Tby0, Tbx1, Tby1;
        public JpxResolution Resolution;
        public List<JpxCodeblock> Codeblocks;
    }

    internal sealed class JpxResolution
    {
        public int Trx0, Try0, Trx1, Try1;
        public int ResLevel;
        public JpxPrecinctParameters PrecinctParameters;
        public List<JpxSubband> Subbands;
    }

    internal sealed class JpxTileComponent
    {
        public int Tcx0, Tcy0, Tcx1, Tcy1, Width, Height;
        public JpxQuantization QuantizationParameters;
        public JpxCod CodingStyleParameters;
        public List<JpxResolution> Resolutions;
        public List<JpxSubband> Subbands;
    }

    internal sealed class JpxTileInfo
    {
        public int Tx0, Ty0, Tx1, Ty1, Width, Height;
        public List<JpxTileComponent> Components = new List<JpxTileComponent>();
        public JpxCod CodingStyleDefaultParameters;
        public IJpxPacketIterator PacketsIterator;
    }

    // State of the tile-part being parsed (the `tile` object created at SOT).
    internal sealed class JpxCurrentTile
    {
        public int Index;
        public long Length;
        public long DataEnd;
        public int PartIndex, PartsCount;
        public JpxCod COD;
        public Dictionary<int, JpxCod> COC;
        public JpxQuantization QCD;
        public Dictionary<int, JpxQuantization> QCC;
    }

    internal sealed class JpxContext
    {
        public bool MainHeader;
        public JpxSiz SIZ;
        public List<JpxComponent> Components;
        public List<JpxTileInfo> Tiles;
        public JpxCod COD;
        public Dictionary<int, JpxCod> COC;
        public JpxQuantization QCD;
        public Dictionary<int, JpxQuantization> QCC;
        public JpxCurrentTile CurrentTile;
    }

    internal sealed class JpxPacket
    {
        public int LayerNumber;
        public List<JpxCodeblock> Codeblocks;
    }

    internal interface IJpxPacketIterator
    {
        JpxPacket NextPacket();
    }
}
