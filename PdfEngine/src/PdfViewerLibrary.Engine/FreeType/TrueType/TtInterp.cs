// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttinterp.c (the TrueType bytecode interpreter, switch variant
// TT_CONFIG_OPTION_INTERPRETER_SWITCH) and src/truetype/ttinterp.h (TT_ExecContextRec).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// 32-bit FT_Long/FT_ULong/FT_Pos/FT_F26Dot6 as in the shared base; all arithmetic wraps. Zones are TtZone objects, so the
// C struct copies `zp0 = twilight' are reference assignments and the pointer comparison `zp.cur != zp2.cur' compares arrays.
// A stack/zone index that would be a memory error in C (only reachable with corrupt fonts) is turned into an
// Invalid_Reference error by the catch in RunIns.
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    /// <summary>TT_ExecContextRec with the context management and the helper routines of ttinterp.c.</summary>
    internal sealed partial class TtExecContext
    {
        private const int MaxRunnableOpcodes = 1000000;

        // rounding modes (ttinterp.h)
        private const int RoundOff = 5, RoundToHalfGrid = 0, RoundToGrid = 1, RoundToDoubleGrid = 2, RoundUpToGrid = 4,
            RoundDownToGrid = 3, RoundSuper = 6, RoundSuper45 = 7;

        public TtFace Face;
        public TtSize Size;

        public int Error;
        public int Top;
        public int StackSize;
        public int[] Stack = new int[0];
        public int Args;
        public int NewTop;

        public TtZone Zp0, Zp1, Zp2, Pts, Twilight;

        public FtSizeMetrics Metrics;
        public TtSizeMetrics TtMetrics;
        public TtGraphicsState GS;

        public int CurRange;
        public byte[] Code;
        public int IP;
        public int CodeSize;
        public byte Opcode;
        public int Length;
        public bool StepIns;

        public int CvtSize;
        public int[] Cvt;
        public int GlyphSize;
        public byte[] GlyphIns = new byte[0];

        public int NumFDefs, MaxFDefs;
        public TtDefRecord[] FDefs;
        public int NumIDefs, MaxIDefs;
        public TtDefRecord[] IDefs;
        public uint MaxFunc, MaxIns;

        public int CallTop;
        public int CallSize = 32;
        public TtCallRec[] CallStack = new TtCallRec[32];

        public TtCodeRange[] CodeRangeTable = new TtCodeRange[3];

        public int StoreSize;
        public int[] Storage;

        public int Period, Phase, Threshold;
        public bool InstructionTrap;
        public bool IsComposite;
        public bool PedanticHinting;
        public int FDotP;
        public bool Grayscale;

        // function selectors (func_round, func_project, func_dualproj, func_move/func_move_orig, cvt access)
        private int _roundKind, _projKind, _dualKind, _moveKind;
        private bool _stretchedCvt;

        public const int CodeRangeNone = 0, CodeRangeFont = 1, CodeRangeCvt = 2, CodeRangeGlyph = 3;

        // ---- context management (TT_Load_Context, TT_Save_Context, TT_Run_Context, code ranges)

        public int GotoCodeRange(int range, int ip)
        {
            TtCodeRange cr = CodeRangeTable[range - 1];
            Code = cr.Base;
            CodeSize = cr.Size;
            IP = ip;
            CurRange = range;
            return FtErr.Ok;
        }

        public void SetCodeRange(int range, byte[] baseArray, int length)
        {
            CodeRangeTable[range - 1].Base = baseArray;
            CodeRangeTable[range - 1].Size = length;
        }

        public void ClearCodeRange(int range)
        {
            CodeRangeTable[range - 1].Base = null;
            CodeRangeTable[range - 1].Size = 0;
        }

        /// <summary>TT_Load_Context.</summary>
        public int LoadContext(TtFace face, TtSize size)
        {
            Face = face;
            TtMaxProfile maxp = face.MaxProfile;
            Size = size;

            if (size != null)
            {
                NumFDefs = size.NumFunctionDefs;
                MaxFDefs = size.MaxFunctionDefs;
                NumIDefs = size.NumInstructionDefs;
                MaxIDefs = size.MaxInstructionDefs;
                FDefs = size.FunctionDefs;
                IDefs = size.InstructionDefs;
                TtMetrics = size.TtMetrics;
                Metrics = size.Metrics;
                MaxFunc = size.MaxFunc;
                MaxIns = size.MaxIns;
                for (int i = 0; i < 3; i++) CodeRangeTable[i] = size.CodeRangeTable[i];
                GS = size.GS;
                CvtSize = size.CvtSize;
                Cvt = size.Cvt;
                StoreSize = size.StorageSize;
                Storage = size.Storage;
                Twilight = size.Twilight;
            }

            // Update_Max: grow-only buffers
            int newStack = maxp.MaxStackElements + 32;
            if (StackSize < newStack) { Array.Resize(ref Stack, newStack); StackSize = newStack; }
            if (GlyphSize < maxp.MaxSizeOfInstructions) { Array.Resize(ref GlyphIns, maxp.MaxSizeOfInstructions); GlyphSize = maxp.MaxSizeOfInstructions; }

            Pts = new TtZone();
            Zp1 = Pts; Zp2 = Pts; Zp0 = Pts;
            InstructionTrap = false;
            return FtErr.Ok;
        }

        /// <summary>TT_Save_Context.</summary>
        public void SaveContext(TtSize size)
        {
            size.NumFunctionDefs = NumFDefs;
            size.NumInstructionDefs = NumIDefs;
            size.MaxFunc = MaxFunc;
            size.MaxIns = MaxIns;
            for (int i = 0; i < 3; i++) size.CodeRangeTable[i] = CodeRangeTable[i];
        }

        /// <summary>TT_Run_Context (the debugger switch is irrelevant).</summary>
        public int RunContext()
        {
            int error = GotoCodeRange(CodeRangeGlyph, 0);
            if (error != FtErr.Ok) return error;

            Zp0 = Pts; Zp1 = Pts; Zp2 = Pts;

            GS.Gep0 = 1; GS.Gep1 = 1; GS.Gep2 = 1;
            GS.ProjX = 0x4000; GS.ProjY = 0;
            GS.FreeX = GS.ProjX; GS.FreeY = GS.ProjY;
            GS.DualX = GS.ProjX; GS.DualY = GS.ProjY;

            GS.RoundState = 1;
            GS.Loop = 1;

            Top = 0;
            CallTop = 0;

            return RunIns();
        }

        // ---- fixed point helpers

        private static int MulFix14(int a, int b)
        {
            unchecked
            {
                int sign = a ^ b;
                if (a < 0) a = -a;
                if (b < 0) b = -b;

                uint ah = (uint)((a >> 16) & 0xFFFF);
                uint al = (uint)(a & 0xFFFF);

                uint lo = al * (uint)b;
                uint mid = ah * (uint)b;
                uint hi = mid >> 16;
                mid = (mid << 16) + (1u << 13);
                lo += mid;
                if (lo < mid) hi += 1;

                mid = (lo >> 14) | (hi << 18);
                return sign >= 0 ? (int)mid : -(int)mid;
            }
        }

        private static int DotFix14(int ax, int ay, int bx, int by)
        {
            unchecked
            {
                int m, s, hi1, hi2, hi;
                uint l, lo1, lo2, lo;

                l = ((uint)ax & 0xFFFFu) * (uint)bx;
                m = (ax >> 16) * bx;

                lo1 = l + (uint)(m << 16);
                hi1 = (m >> 16) + ((int)l >> 31) + (lo1 < l ? 1 : 0);

                l = ((uint)ay & 0xFFFFu) * (uint)by;
                m = (ay >> 16) * by;

                lo2 = l + (uint)(m << 16);
                hi2 = (m >> 16) + ((int)l >> 31) + (lo2 < l ? 1 : 0);

                lo = lo1 + lo2;
                hi = hi1 + hi2 + (lo < lo1 ? 1 : 0);

                s = hi >> 31;
                l = lo + (uint)s;
                hi += s + (l < lo ? 1 : 0);
                lo = l;

                l = lo + 0x2000u;
                hi += (l < lo ? 1 : 0);

                return (int)((uint)(hi << 18) | (l >> 14));
            }
        }

        private static int VecLen(int x, int y)
        {
            return FtTrigon.FT_Vector_Length(new FtVector(x, y));
        }

        private static int Abs(int v) { return v < 0 ? -v : v; }

        private static bool Bounds(int x, int n) { return (uint)x >= (uint)n; }

        // ---- ratio / ppem

        private int CurrentRatio()
        {
            if (TtMetrics.Ratio == 0)
            {
                if (GS.ProjY == 0) TtMetrics.Ratio = TtMetrics.XRatio;
                else if (GS.ProjX == 0) TtMetrics.Ratio = TtMetrics.YRatio;
                else
                {
                    int x = FtCalc.FT_MulDiv(GS.ProjX, TtMetrics.XRatio, 0x4000);
                    int y = FtCalc.FT_MulDiv(GS.ProjY, TtMetrics.YRatio, 0x4000);
                    TtMetrics.Ratio = VecLen(x, y);
                }
            }
            return TtMetrics.Ratio;
        }

        private int CurrentPpem() { return FtCalc.FT_MulFix(TtMetrics.Ppem, CurrentRatio()); }

        // ---- cvt access

        private int ReadCvt(int idx)
        {
            return _stretchedCvt ? FtCalc.FT_MulFix(Cvt[idx], CurrentRatio()) : Cvt[idx];
        }

        private void WriteCvt(int idx, int value)
        {
            Cvt[idx] = _stretchedCvt ? FtCalc.FT_DivFix(value, CurrentRatio()) : value;
        }

        private void MoveCvt(int idx, int value)
        {
            Cvt[idx] += _stretchedCvt ? FtCalc.FT_DivFix(value, CurrentRatio()) : value;
        }

        // ---- code access

        private int CodeAt(int i) { return (i >= 0 && i < Code.Length) ? Code[i] : 0; }

        private short GetShortIns()
        {
            IP += 2;
            return (short)((CodeAt(IP - 2) << 8) + CodeAt(IP - 1));
        }

        private bool InsGotoCodeRange(int aRange, uint aIP)
        {
            if (aRange < 1 || aRange > 3) { Error = FtErr.Bad_Argument; return false; }
            TtCodeRange range = CodeRangeTable[aRange - 1];
            if (range.Base == null) { Error = FtErr.Invalid_CodeRange; return false; }
            if (aIP > (uint)range.Size) { Error = FtErr.Code_Overflow; return false; }
            Code = range.Base;
            CodeSize = range.Size;
            IP = (int)aIP;
            CurRange = aRange;
            return true;
        }

        // ---- point movement

        private void Move(TtZone zone, int point, int distance)
        {
            switch (_moveKind)
            {
                case 1:
                    zone.Cur[point].X += distance;
                    zone.Tags[point] |= FtConst.CurveTagTouchX;
                    break;
                case 2:
                    zone.Cur[point].Y += distance;
                    zone.Tags[point] |= FtConst.CurveTagTouchY;
                    break;
                default:
                    {
                        int v = GS.FreeX;
                        if (v != 0)
                        {
                            zone.Cur[point].X += FtCalc.FT_MulDiv(distance, v * 0x10000, FDotP);
                            zone.Tags[point] |= FtConst.CurveTagTouchX;
                        }
                        v = GS.FreeY;
                        if (v != 0)
                        {
                            zone.Cur[point].Y += FtCalc.FT_MulDiv(distance, v * 0x10000, FDotP);
                            zone.Tags[point] |= FtConst.CurveTagTouchY;
                        }
                    }
                    break;
            }
        }

        private void MoveOrig(TtZone zone, int point, int distance)
        {
            switch (_moveKind)
            {
                case 1:
                    zone.Org[point].X += distance;
                    break;
                case 2:
                    zone.Org[point].Y += distance;
                    break;
                default:
                    {
                        int v = GS.FreeX;
                        if (v != 0) zone.Org[point].X += FtCalc.FT_MulDiv(distance, v * 0x10000, FDotP);
                        v = GS.FreeY;
                        if (v != 0) zone.Org[point].Y += FtCalc.FT_MulDiv(distance, v * 0x10000, FDotP);
                    }
                    break;
            }
        }

        // ---- rounding

        private int RoundDist(int distance, int compensation)
        {
            switch (_roundKind)
            {
                case RoundOff: return RoundNone(distance, compensation);
                case RoundToGrid: return RoundToGridF(distance, compensation);
                case RoundUpToGrid: return RoundUpToGridF(distance, compensation);
                case RoundDownToGrid: return RoundDownToGridF(distance, compensation);
                case RoundToHalfGrid: return RoundToHalfGridF(distance, compensation);
                case RoundToDoubleGrid: return RoundToDoubleGridF(distance, compensation);
                case RoundSuper: return RoundSuperF(distance, compensation);
                case RoundSuper45: return RoundSuper45F(distance, compensation);
            }
            return distance;
        }

        private static int RoundNone(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = distance + compensation;
                if (distance != 0 && val < 0) val = 0;
            }
            else
            {
                val = distance - compensation;
                if (val > 0) val = 0;
            }
            return val;
        }

        private static int RoundToGridF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = distance + compensation + 32;
                if (distance != 0 && val > 0) val &= ~63;
                else val = 0;
            }
            else
            {
                val = -FtConst.PixRound(compensation - distance);
                if (val > 0) val = 0;
            }
            return val;
        }

        private static int RoundToHalfGridF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = FtConst.PixFloor(distance + compensation) + 32;
                if (distance != 0 && val < 0) val = 0;
            }
            else
            {
                val = -(FtConst.PixFloor(compensation - distance) + 32);
                if (val > 0) val = 0;
            }
            return val;
        }

        private static int RoundDownToGridF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = distance + compensation;
                if (distance != 0 && val > 0) val &= ~63;
                else val = 0;
            }
            else
            {
                val = -((compensation - distance) & -64);
                if (val > 0) val = 0;
            }
            return val;
        }

        private static int RoundUpToGridF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = distance + compensation + 63;
                if (distance != 0 && val > 0) val &= ~63;
                else val = 0;
            }
            else
            {
                val = -FtConst.PixCeil(compensation - distance);
                if (val > 0) val = 0;
            }
            return val;
        }

        private static int RoundToDoubleGridF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = distance + compensation + 16;
                if (distance != 0 && val > 0) val &= ~31;
                else val = 0;
            }
            else
            {
                val = -FtConst.PadRound(compensation - distance, 32);
                if (val > 0) val = 0;
            }
            return val;
        }

        private int RoundSuperF(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = (distance - Phase + Threshold + compensation) & -Period;
                if (distance != 0 && val < 0) val = 0;
                val += Phase;
            }
            else
            {
                val = -((Threshold - Phase - distance + compensation) & -Period);
                if (val > 0) val = 0;
                val -= Phase;
            }
            return val;
        }

        private int RoundSuper45F(int distance, int compensation)
        {
            int val;
            if (distance >= 0)
            {
                val = ((distance - Phase + Threshold + compensation) / Period) * Period;
                if (distance != 0 && val < 0) val = 0;
                val += Phase;
            }
            else
            {
                val = -(((Threshold - Phase - distance + compensation) / Period) * Period);
                if (val > 0) val = 0;
                val -= Phase;
            }
            return val;
        }

        private void ComputeRound(byte roundMode)
        {
            switch (roundMode)
            {
                case RoundOff: case RoundToGrid: case RoundUpToGrid: case RoundDownToGrid: case RoundToHalfGrid:
                case RoundToDoubleGrid: case RoundSuper: case RoundSuper45:
                    _roundKind = roundMode;
                    break;
            }
        }

        private void SetSuperRound(int gridPeriod, int selector)
        {
            switch (selector & 0xC0)
            {
                case 0: Period = gridPeriod / 2; break;
                case 0x40: Period = gridPeriod; break;
                case 0x80: Period = gridPeriod * 2; break;
                case 0xC0: Period = gridPeriod; break;
            }
            switch (selector & 0x30)
            {
                case 0: Phase = 0; break;
                case 0x10: Phase = Period / 4; break;
                case 0x20: Phase = Period / 2; break;
                case 0x30: Phase = Period * 3 / 4; break;
            }
            if ((selector & 0x0F) == 0) Threshold = Period - 1;
            else Threshold = ((selector & 0x0F) - 4) * Period / 8;

            Period /= 256;
            Phase /= 256;
            Threshold /= 256;
        }

        // ---- projection

        private int Project(int dx, int dy)
        {
            switch (_projKind)
            {
                case 1: return dx;
                case 2: return dy;
                default: return DotFix14(dx, dy, GS.ProjX, GS.ProjY);
            }
        }

        private int DualProject(int dx, int dy)
        {
            switch (_dualKind)
            {
                case 1: return dx;
                case 2: return dy;
                default: return DotFix14(dx, dy, GS.DualX, GS.DualY);
            }
        }

        private int ProjectDiff(FtVector a, FtVector b) { return Project(a.X - b.X, a.Y - b.Y); }
        private int DualDiff(FtVector a, FtVector b) { return DualProject(a.X - b.X, a.Y - b.Y); }
        private int FastProject(FtVector v) { return Project(v.X, v.Y); }
        private int FastDual(FtVector v) { return DualProject(v.X, v.Y); }

        private void ComputeFuncs()
        {
            if (GS.FreeX == 0x4000) FDotP = GS.ProjX * 0x10000;
            else if (GS.FreeY == 0x4000) FDotP = GS.ProjY * 0x10000;
            else FDotP = GS.ProjX * GS.FreeX * 4 + GS.ProjY * GS.FreeY * 4;

            if (GS.ProjX == 0x4000) _projKind = 1;
            else if (GS.ProjY == 0x4000) _projKind = 2;
            else _projKind = 0;

            if (GS.DualX == 0x4000) _dualKind = 1;
            else if (GS.DualY == 0x4000) _dualKind = 2;
            else _dualKind = 0;

            _moveKind = 0;
            if (FDotP == 0x40000000)
            {
                if (GS.FreeX == 0x4000) _moveKind = 1;
                else if (GS.FreeY == 0x4000) _moveKind = 2;
            }

            if (Abs(FDotP) < 0x4000000) FDotP = 0x40000000;

            TtMetrics.Ratio = 0;
        }

        /// <summary>Normalize: (vx, vy) to a 2.14 unit vector; leaves the vector alone for a zero input.</summary>
        private static void Normalize(int vx, int vy, ref short rx, ref short ry)
        {
            if (Abs(vx) < 0x10000 && Abs(vy) < 0x10000)
            {
                vx *= 0x100;
                vy *= 0x100;

                int w = VecLen(vx, vy);
                if (w == 0) return;

                rx = (short)FtCalc.FT_MulDiv(vx, 0x4000, w);
                ry = (short)FtCalc.FT_MulDiv(vy, 0x4000, w);
                return;
            }

            int ww = VecLen(vx, vy);
            vx = FtCalc.FT_MulDiv(vx, 0x4000, ww);
            vy = FtCalc.FT_MulDiv(vy, 0x4000, ww);

            ww = vx * vx + vy * vy;

            bool s1, s2;
            if (vx < 0) { vx = -vx; s1 = true; } else s1 = false;
            if (vy < 0) { vy = -vy; s2 = true; } else s2 = false;

            while (ww < 0x10000000)
            {
                if (vx < vy) vx++; else vy++;
                ww = vx * vx + vy * vy;
            }
            while (ww >= 0x10004000)
            {
                if (vx < vy) vx--; else vy--;
                ww = vx * vx + vy * vy;
            }

            if (s1) vx = -vx;
            if (s2) vy = -vy;

            rx = (short)vx;
            ry = (short)vy;
        }

        /// <summary>Ins_SxVTL: writes into the projection (0) or freedom (1) vector.</summary>
        private bool InsSxVTL(ushort aIdx1, ushort aIdx2, int aOpc, int which)
        {
            if (Bounds(aIdx1, Zp2.NPoints) || Bounds(aIdx2, Zp1.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return false;
            }

            FtVector p1 = Zp1.Cur[aIdx2];
            FtVector p2 = Zp2.Cur[aIdx1];

            int a = p1.X - p2.X;
            int b = p1.Y - p2.Y;

            if ((aOpc & 1) != 0)
            {
                int c = b;
                b = a;
                a = -c;
            }

            if (which == 0) Normalize(a, b, ref GS.ProjX, ref GS.ProjY);
            else Normalize(a, b, ref GS.FreeX, ref GS.FreeY);
            return true;
        }

        private bool ComputePointDisplacement(out int x, out int y, out TtZone zone, out ushort refp)
        {
            TtZone zp;
            ushort p;
            x = 0; y = 0; zone = null;

            if ((Opcode & 1) != 0)
            {
                zp = Zp0;
                p = GS.Rp1;
            }
            else
            {
                zp = Zp1;
                p = GS.Rp2;
            }

            if (Bounds(p, zp.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                refp = 0;
                return false;
            }

            zone = zp;
            refp = p;

            int d = ProjectDiff(zp.Cur[p], zp.Org[p]);

            x = FtCalc.FT_MulDiv(d, GS.FreeX * 0x10000, FDotP);
            y = FtCalc.FT_MulDiv(d, GS.FreeY * 0x10000, FDotP);
            return true;
        }

        private void MoveZp2Point(int point, int dx, int dy, bool touch)
        {
            if (point >= Zp2.Cur.Length) return;
            if (GS.FreeX != 0)
            {
                Zp2.Cur[point].X += dx;
                if (touch) Zp2.Tags[point] |= FtConst.CurveTagTouchX;
            }
            if (GS.FreeY != 0)
            {
                Zp2.Cur[point].Y += dy;
                if (touch) Zp2.Tags[point] |= FtConst.CurveTagTouchY;
            }
        }
    }
}
