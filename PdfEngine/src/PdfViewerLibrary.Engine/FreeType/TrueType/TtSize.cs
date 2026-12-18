// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttobjs.c (tt_size_init, tt_size_done, tt_size_reset,
// tt_size_run_fpgm, tt_size_run_prep, tt_size_init_bytecode, tt_size_done_bytecode, tt_size_ready_bytecode),
// src/truetype/ttdriver.c (tt_size_request), src/base/ftobjs.c (FT_Set_Char_Size, FT_Set_Pixel_Sizes, FT_Request_Size).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    /// <summary>TT_SizeRec: the per-size bytecode state (cvt, storage, twilight zone, function definitions, graphics state).</summary>
    internal sealed class TtSize
    {
        public readonly TtFace Face;

        /// <summary>FT_SizeRec::metrics (the requested metrics).</summary>
        public FtSizeMetrics RootMetrics;
        /// <summary>TT_SizeRec::metrics (copy made by tt_size_reset).</summary>
        public FtSizeMetrics Metrics;
        public TtSizeMetrics TtMetrics;

        public bool BytecodeReady, CvtReady;

        public int CvtSize;
        public int[] Cvt;
        public int StorageSize;
        public int[] Storage;
        public TtZone Twilight;
        public TtGraphicsState GS;

        public int MaxFunctionDefs, NumFunctionDefs;
        public TtDefRecord[] FunctionDefs;
        public int MaxInstructionDefs, NumInstructionDefs;
        public TtDefRecord[] InstructionDefs;
        public uint MaxFunc, MaxIns;

        public TtCodeRange[] CodeRangeTable = new TtCodeRange[3];

        public TtSize(TtFace face)
        {
            Face = face;
            // tt_size_init
            BytecodeReady = false;
            CvtReady = false;
            TtMetrics.Valid = false;
        }

        /// <summary>tt_size_reset.</summary>
        public int Reset()
        {
            TtMetrics.Valid = false;

            Metrics = RootMetrics;

            if (Metrics.XPpem < 1 || Metrics.YPpem < 1) return FtErr.Invalid_PPem;

            if ((Face.HeaderFlags & 8) != 0)
            {
                Metrics.XScale = FtCalc.FT_DivFix(Metrics.XPpem << 6, Face.Root.UnitsPerEM);
                Metrics.YScale = FtCalc.FT_DivFix(Metrics.YPpem << 6, Face.Root.UnitsPerEM);

                Metrics.Ascender = FtConst.PixRound(FtCalc.FT_MulFix(Face.Root.Ascender, Metrics.YScale));
                Metrics.Descender = FtConst.PixRound(FtCalc.FT_MulFix(Face.Root.Descender, Metrics.YScale));
                Metrics.Height = FtConst.PixRound(FtCalc.FT_MulFix(Face.Root.Height, Metrics.YScale));
                Metrics.MaxAdvance = FtConst.PixRound(FtCalc.FT_MulFix(Face.Root.MaxAdvanceWidth, Metrics.XScale));
            }

            if (Metrics.XPpem >= Metrics.YPpem)
            {
                TtMetrics.Scale = Metrics.XScale;
                TtMetrics.Ppem = Metrics.XPpem;
                TtMetrics.XRatio = 0x10000;
                TtMetrics.YRatio = FtCalc.FT_MulDiv(Metrics.YPpem, 0x10000, Metrics.XPpem);
            }
            else
            {
                TtMetrics.Scale = Metrics.YScale;
                TtMetrics.Ppem = Metrics.YPpem;
                TtMetrics.XRatio = FtCalc.FT_MulDiv(Metrics.XPpem, 0x10000, Metrics.YPpem);
                TtMetrics.YRatio = 0x10000;
            }

            CvtReady = false;
            TtMetrics.Valid = true;
            return FtErr.Ok;
        }

        /// <summary>tt_size_run_fpgm.</summary>
        private int RunFpgm()
        {
            TtFace face = Face;
            TtExecContext exec = face.Exec;
            int error;

            exec.LoadContext(face, this);

            exec.CallTop = 0;
            exec.Top = 0;

            exec.Period = 64;
            exec.Phase = 0;
            exec.Threshold = 0;

            exec.InstructionTrap = false;
            exec.FDotP = 0x10000;

            exec.Metrics.XPpem = 0;
            exec.Metrics.YPpem = 0;
            exec.Metrics.XScale = 0;
            exec.Metrics.YScale = 0;

            exec.TtMetrics.Ppem = 0;
            exec.TtMetrics.Scale = 0;
            exec.TtMetrics.Ratio = 0x10000;

            exec.SetCodeRange(TtExecContext.CodeRangeFont, face.FontProgram, face.FontProgram == null ? 0 : face.FontProgram.Length);
            exec.ClearCodeRange(TtExecContext.CodeRangeCvt);
            exec.ClearCodeRange(TtExecContext.CodeRangeGlyph);

            if (face.FontProgram != null && face.FontProgram.Length > 0)
            {
                error = exec.GotoCodeRange(TtExecContext.CodeRangeFont, 0);
                if (error == FtErr.Ok) error = exec.RunIns();
            }
            else error = FtErr.Ok;

            if (error == FtErr.Ok) exec.SaveContext(this);

            return error;
        }

        /// <summary>tt_size_run_prep.</summary>
        internal int RunPrep()
        {
            TtFace face = Face;
            TtExecContext exec = face.Exec;
            int error;

            exec.LoadContext(face, this);

            exec.CallTop = 0;
            exec.Top = 0;

            exec.InstructionTrap = false;

            exec.SetCodeRange(TtExecContext.CodeRangeCvt, face.CvtProgram, face.CvtProgram == null ? 0 : face.CvtProgram.Length);
            exec.ClearCodeRange(TtExecContext.CodeRangeGlyph);

            if (face.CvtProgram != null && face.CvtProgram.Length > 0)
            {
                error = exec.GotoCodeRange(TtExecContext.CodeRangeCvt, 0);
                if (error == FtErr.Ok) error = exec.RunIns();
            }
            else error = FtErr.Ok;

            GS = exec.GS;
            exec.SaveContext(this);

            return error;
        }

        private void DoneBytecode()
        {
            Cvt = null;
            CvtSize = 0;
            Storage = null;
            StorageSize = 0;
            Twilight = null;
            FunctionDefs = null;
            InstructionDefs = null;
            NumFunctionDefs = 0;
            MaxFunctionDefs = 0;
            NumInstructionDefs = 0;
            MaxInstructionDefs = 0;
            MaxFunc = 0;
            MaxIns = 0;
            BytecodeReady = false;
            CvtReady = false;
        }

        private int InitBytecode()
        {
            TtMaxProfile maxp = Face.MaxProfile;

            BytecodeReady = true;
            CvtReady = false;

            MaxFunctionDefs = maxp.MaxFunctionDefs;
            MaxInstructionDefs = maxp.MaxInstructionDefs;

            NumFunctionDefs = 0;
            NumInstructionDefs = 0;

            MaxFunc = 0;
            MaxIns = 0;

            CvtSize = Face.Cvt == null ? 0 : Face.Cvt.Length;
            StorageSize = maxp.MaxStorage;

            TtMetrics.Rotated = false;
            TtMetrics.Stretched = false;

            FunctionDefs = new TtDefRecord[MaxFunctionDefs];
            InstructionDefs = new TtDefRecord[MaxInstructionDefs];
            Cvt = new int[CvtSize];
            Storage = new int[StorageSize];

            int nTwilight = maxp.MaxTwilightPoints + 4;
            Twilight = TtZone.New(nTwilight, 0);
            Twilight.NPoints = nTwilight;

            GS = TtGraphicsState.Default();

            int error = RunFpgm();
            if (error != FtErr.Ok) DoneBytecode();
            return error;
        }

        /// <summary>tt_size_ready_bytecode.</summary>
        public int ReadyBytecode()
        {
            int error = FtErr.Ok;

            if (!BytecodeReady)
            {
                error = InitBytecode();
                if (error != FtErr.Ok) return error;
            }

            if (!CvtReady)
            {
                for (int i = 0; i < CvtSize; i++) Cvt[i] = FtCalc.FT_MulFix(Face.Cvt[i], TtMetrics.Scale);

                for (int i = 0; i < Twilight.NPoints; i++)
                {
                    Twilight.Org[i] = new FtVector(0, 0);
                    Twilight.Cur[i] = new FtVector(0, 0);
                }

                for (int i = 0; i < StorageSize; i++) Storage[i] = 0;

                GS = TtGraphicsState.Default();

                error = RunPrep();
                if (error == FtErr.Ok) CvtReady = true;
            }

            return error;
        }
    }

    public sealed partial class TtFace
    {
        /// <summary>FT_Request_Size for the truetype driver (tt_size_request).</summary>
        public int RequestSize(FtSizeRequest request)
        {
            return RequestSizeCore(request);
        }

        /// <summary>FT_Set_Char_Size (sizes in 26.6 points, resolutions in dpi).</summary>
        public int SetCharSize(int charWidth, int charHeight, uint horzResolution, uint vertResolution)
        {
            if (charWidth == 0) charWidth = charHeight;
            else if (charHeight == 0) charHeight = charWidth;

            if (horzResolution == 0) horzResolution = vertResolution;
            else if (vertResolution == 0) vertResolution = horzResolution;

            if (charWidth < 1 * 64) charWidth = 1 * 64;
            if (charHeight < 1 * 64) charHeight = 1 * 64;

            if (horzResolution == 0) horzResolution = vertResolution = 72;

            var req = new FtSizeRequest
            {
                Type = FtSizeRequestType.Nominal,
                Width = charWidth,
                Height = charHeight,
                HoriResolution = horzResolution,
                VertResolution = vertResolution,
            };
            return RequestSizeCore(req);
        }

        /// <summary>FT_Set_Pixel_Sizes.</summary>
        public int SetPixelSizes(int pixelWidth, int pixelHeight)
        {
            uint w = (uint)pixelWidth, h = (uint)pixelHeight;
            if (w == 0) w = h;
            else if (h == 0) h = w;

            if (w < 1) w = 1;
            if (h < 1) h = 1;
            if (w >= 0xFFFFu) w = 0xFFFFu;
            if (h >= 0xFFFFu) h = 0xFFFFu;

            var req = new FtSizeRequest
            {
                Type = FtSizeRequestType.Nominal,
                Width = (int)(w << 6),
                Height = (int)(h << 6),
            };
            return RequestSizeCore(req);
        }

        /// <summary>The metrics of the active size as requested (FT_Size::metrics).</summary>
        public FtSizeMetrics SizeMetrics { get { return Size.RootMetrics; } }
    }
}
