// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttinterp.c (Ins_* instruction handlers and TT_RunIns).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    internal sealed partial class TtExecContext
    {
        // ---- flow control helpers

        private bool SkipCode()
        {
            IP += Length;

            if (IP < CodeSize)
            {
                Opcode = (byte)CodeAt(IP);
                Length = OpcodeLength[Opcode];

                if (Length < 0)
                {
                    if (IP + 1 > CodeSize) goto Fail_Overflow;
                    Length = 2 - Length * CodeAt(IP + 1);
                }

                if (IP + Length <= CodeSize) return true;
            }

        Fail_Overflow:
            Error = FtErr.Code_Overflow;
            return false;
        }

        private void InsIF(int a)
        {
            int nIfs;
            bool Out;

            if (Stack[a] != 0) return;

            nIfs = 1;
            Out = false;

            do
            {
                if (!SkipCode()) return;

                switch (Opcode)
                {
                    case 0x58: nIfs++; break;
                    case 0x1B: Out = nIfs == 1; break;
                    case 0x59: nIfs--; Out = nIfs == 0; break;
                }
            } while (!Out);
        }

        private void InsELSE()
        {
            int nIfs = 1;
            do
            {
                if (!SkipCode()) return;

                switch (Opcode)
                {
                    case 0x58: nIfs++; break;
                    case 0x59: nIfs--; break;
                }
            } while (nIfs != 0);
        }

        private void InsFDEF(int a)
        {
            uint n = (uint)Stack[a];
            int rec = 0;
            int limit = NumFDefs;
            for (; rec < limit; rec++)
            {
                if (FDefs[rec].Opc == n) break;
            }

            if (rec == limit)
            {
                if (NumFDefs >= MaxFDefs)
                {
                    Error = FtErr.Too_Many_Function_Defs;
                    return;
                }
                NumFDefs++;
            }

            if (n > 0xFFFFu)
            {
                Error = FtErr.Too_Many_Function_Defs;
                return;
            }

            FDefs[rec].Range = CurRange;
            FDefs[rec].Opc = (ushort)n;
            FDefs[rec].Start = IP + 1;
            FDefs[rec].Active = true;

            if (n > MaxFunc) MaxFunc = (ushort)n;

            while (SkipCode())
            {
                switch (Opcode)
                {
                    case 0x89: // IDEF
                    case 0x2C: // FDEF
                        Error = FtErr.Nested_DEFS;
                        return;
                    case 0x2D: // ENDF
                        return;
                }
            }
        }

        private void InsENDF()
        {
            if (CallTop <= 0)
            {
                Error = FtErr.ENDF_In_Exec_Stream;
                return;
            }

            CallTop--;
            int pi = CallTop;
            CallStack[pi].CurCount--;

            StepIns = false;

            if (CallStack[pi].CurCount > 0)
            {
                CallTop++;
                IP = CallStack[pi].CurRestart;
            }
            else
            {
                InsGotoCodeRange(CallStack[pi].CallerRange, (uint)CallStack[pi].CallerIP);
            }
        }

        /// <summary>Index of the active function definition for `f', or -1 (the `Fail' label).</summary>
        private int FindFunction(uint f)
        {
            if (f >= MaxFunc + 1) return -1;
            int def = (int)f;
            if (MaxFunc + 1 != (uint)NumFDefs || def >= FDefs.Length || FDefs[def].Opc != f)
            {
                def = 0;
                int limit = NumFDefs;
                while (def < limit && FDefs[def].Opc != f) def++;
                if (def == limit) return -1;
            }
            if (!FDefs[def].Active) return -1;
            return def;
        }

        private void InsCALL(int a)
        {
            uint f = (uint)Stack[a];
            int def = FindFunction(f);
            if (def < 0) { Error = FtErr.Invalid_Reference; return; }

            if (CallTop >= CallSize)
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            int pc = CallTop;
            CallStack[pc].CallerRange = CurRange;
            CallStack[pc].CallerIP = IP + 1;
            CallStack[pc].CurCount = 1;
            CallStack[pc].CurRestart = FDefs[def].Start;

            CallTop++;

            InsGotoCodeRange(FDefs[def].Range, (uint)FDefs[def].Start);

            StepIns = false;
        }

        private void InsLOOPCALL(int a)
        {
            uint f = (uint)Stack[a + 1];
            int def = FindFunction(f);
            if (def < 0) { Error = FtErr.Invalid_Reference; return; }

            if (CallTop >= CallSize)
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            if (Stack[a] > 0)
            {
                int pc = CallTop;
                CallStack[pc].CallerRange = CurRange;
                CallStack[pc].CallerIP = IP + 1;
                CallStack[pc].CurCount = Stack[a];
                CallStack[pc].CurRestart = FDefs[def].Start;

                CallTop++;

                InsGotoCodeRange(FDefs[def].Range, (uint)FDefs[def].Start);

                StepIns = false;
            }
        }

        private void InsIDEF(int a)
        {
            int def = 0;
            int limit = NumIDefs;
            for (; def < limit; def++)
                if (IDefs[def].Opc == (uint)Stack[a]) break;

            if (def == limit)
            {
                if (NumIDefs >= MaxIDefs)
                {
                    Error = FtErr.Too_Many_Instruction_Defs;
                    return;
                }
                NumIDefs++;
            }

            if (0 > Stack[a] || Stack[a] > 0x00FF)
            {
                Error = FtErr.Too_Many_Instruction_Defs;
                return;
            }

            IDefs[def].Opc = (byte)Stack[a];
            IDefs[def].Start = IP + 1;
            IDefs[def].Range = CurRange;
            IDefs[def].Active = true;

            if ((uint)Stack[a] > MaxIns) MaxIns = (byte)Stack[a];

            while (SkipCode())
            {
                switch (Opcode)
                {
                    case 0x89:
                    case 0x2C:
                        Error = FtErr.Nested_DEFS;
                        return;
                    case 0x2D:
                        return;
                }
            }
        }

        // ---- push instructions

        private void InsNPUSHB(int a)
        {
            ushort l = (ushort)CodeAt(IP + 1);

            if (Bounds(l, StackSize + 1 - Top))
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            for (ushort k = 1; k <= l; k++) Stack[a + k - 1] = CodeAt(IP + k + 1);

            NewTop += l;
        }

        private void InsNPUSHW(int a)
        {
            ushort l = (ushort)CodeAt(IP + 1);

            if (Bounds(l, StackSize + 1 - Top))
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            IP += 2;

            for (ushort k = 0; k < l; k++) Stack[a + k] = GetShortIns();

            StepIns = false;
            NewTop += l;
        }

        private void InsPUSHB(int a)
        {
            ushort l = (ushort)(Opcode - 0xB0 + 1);

            if (Bounds(l, StackSize + 1 - Top))
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            for (ushort k = 1; k <= l; k++) Stack[a + k - 1] = CodeAt(IP + k);
        }

        private void InsPUSHW(int a)
        {
            ushort l = (ushort)(Opcode - 0xB8 + 1);

            if (Bounds(l, StackSize + 1 - Top))
            {
                Error = FtErr.Stack_Overflow;
                return;
            }

            IP++;

            for (ushort k = 0; k < l; k++) Stack[a + k] = GetShortIns();

            StepIns = false;
        }

        // ---- point queries and moves

        private void InsGC(int a)
        {
            uint l = (uint)Stack[a];
            int r;

            if (l >= (uint)Zp2.NPoints)
            {
                if (PedanticHinting)
                {
                    Error = FtErr.Invalid_Reference;
                    return;
                }
                else r = 0;
            }
            else
            {
                if ((Opcode & 1) != 0) r = FastDual(Zp2.Org[l]);
                else r = FastProject(Zp2.Cur[l]);
            }

            Stack[a] = r;
        }

        private void InsSCFS(int a)
        {
            ushort l = (ushort)Stack[a];

            if (Bounds(l, Zp2.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int k = FastProject(Zp2.Cur[l]);

            Move(Zp2, l, Stack[a + 1] - k);

            // UNDOCUMENTED!  The MS rasterizer does that with twilight points (confirmed by Greg Hitchcock)
            if (GS.Gep2 == 0) Zp2.Org[l] = Zp2.Cur[l];
        }

        private void InsMD(int a)
        {
            ushort k = (ushort)Stack[a + 1];
            ushort l = (ushort)Stack[a];
            int d;

            if (Bounds(l, Zp0.NPoints) || Bounds(k, Zp1.NPoints))
            {
                if (PedanticHinting)
                {
                    Error = FtErr.Invalid_Reference;
                    return;
                }
                d = 0;
            }
            else
            {
                if ((Opcode & 1) != 0) d = ProjectDiff(Zp0.Cur[l], Zp1.Cur[k]);
                else
                {
                    FtVector vec1 = Zp0.Orus[l];
                    FtVector vec2 = Zp1.Orus[k];

                    if (Metrics.XScale == Metrics.YScale)
                    {
                        d = DualDiff(vec1, vec2);
                        d = FtCalc.FT_MulFix(d, Metrics.XScale);
                    }
                    else
                    {
                        FtVector vec;
                        vec.X = FtCalc.FT_MulFix(vec1.X - vec2.X, Metrics.XScale);
                        vec.Y = FtCalc.FT_MulFix(vec1.Y - vec2.Y, Metrics.YScale);
                        d = FastDual(vec);
                    }
                }
            }

            Stack[a] = d;
        }

        private void InsSDPVTL(int a)
        {
            ushort p1 = (ushort)Stack[a + 1];
            ushort p2 = (ushort)Stack[a];

            if (Bounds(p2, Zp1.NPoints) || Bounds(p1, Zp2.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int A, B, C;
            {
                FtVector v1 = Zp1.Org[p2];
                FtVector v2 = Zp2.Org[p1];
                A = v1.X - v2.X;
                B = v1.Y - v2.Y;
            }

            if ((Opcode & 1) != 0)
            {
                C = B;
                B = A;
                A = -C;
            }

            Normalize(A, B, ref GS.DualX, ref GS.DualY);

            {
                FtVector v1 = Zp1.Cur[p2];
                FtVector v2 = Zp2.Cur[p1];
                A = v1.X - v2.X;
                B = v1.Y - v2.Y;
            }

            if ((Opcode & 1) != 0)
            {
                C = B;
                B = A;
                A = -C;
            }

            Normalize(A, B, ref GS.ProjX, ref GS.ProjY);

            ComputeFuncs();
        }

        /// <summary>SZP0 (which 0), SZP1 (1), SZP2 (2), SZPS (3).</summary>
        private void InsSZP(int a, int which)
        {
            TtZone z;
            switch (Stack[a])
            {
                case 0: z = Twilight; break;
                case 1: z = Pts; break;
                default:
                    if (PedanticHinting) Error = FtErr.Invalid_Reference;
                    return;
            }
            ushort g = (ushort)Stack[a];
            switch (which)
            {
                case 0: Zp0 = z; GS.Gep0 = g; break;
                case 1: Zp1 = z; GS.Gep1 = g; break;
                case 2: Zp2 = z; GS.Gep2 = g; break;
                default:
                    Zp0 = z; Zp1 = z; Zp2 = z;
                    GS.Gep0 = g; GS.Gep1 = g; GS.Gep2 = g;
                    break;
            }
        }

        private void InsINSTCTRL(int a)
        {
            int k = Stack[a + 1];
            int l = Stack[a];

            if (k < 1 || k > 2)
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            if (l != 0) l = k;

            // FT_BOOL( ... ): the result is 0 or 1
            GS.InstructControl = (byte)((((byte)GS.InstructControl & ~(byte)k) | (byte)l) != 0 ? 1 : 0);
        }

        private void InsSCANCTRL(int a)
        {
            int A = Stack[a] & 0xFF;

            if (A == 0xFF)
            {
                GS.ScanControl = true;
                return;
            }
            else if (A == 0)
            {
                GS.ScanControl = false;
                return;
            }

            if ((Stack[a] & 0x100) != 0 && TtMetrics.Ppem <= A) GS.ScanControl = true;
            if ((Stack[a] & 0x200) != 0 && TtMetrics.Rotated) GS.ScanControl = true;
            if ((Stack[a] & 0x400) != 0 && TtMetrics.Stretched) GS.ScanControl = true;
            if ((Stack[a] & 0x800) != 0 && TtMetrics.Ppem > A) GS.ScanControl = false;
            if ((Stack[a] & 0x1000) != 0 && TtMetrics.Rotated) GS.ScanControl = false;
            if ((Stack[a] & 0x2000) != 0 && TtMetrics.Stretched) GS.ScanControl = false;
        }

        private void InsFLIPPT()
        {
            if (Top < GS.Loop)
            {
                Error = FtErr.Too_Few_Arguments;
                return;
            }

            while (GS.Loop > 0)
            {
                Args--;

                ushort point = (ushort)Stack[Args];

                if (Bounds(point, Pts.NPoints))
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                }
                else Pts.Tags[point] ^= (byte)FtConst.CurveTagOn;

                GS.Loop--;
            }

            GS.Loop = 1;
            NewTop = Args;
        }

        private void InsFLIPRGON(int a)
        {
            ushort k = (ushort)Stack[a + 1];
            ushort l = (ushort)Stack[a];

            if (Bounds(k, Pts.NPoints) || Bounds(l, Pts.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            for (int i = l; i <= k; i++) Pts.Tags[i] |= (byte)FtConst.CurveTagOn;
        }

        private void InsFLIPRGOFF(int a)
        {
            ushort k = (ushort)Stack[a + 1];
            ushort l = (ushort)Stack[a];

            if (Bounds(k, Pts.NPoints) || Bounds(l, Pts.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            for (int i = l; i <= k; i++) Pts.Tags[i] &= unchecked((byte)~FtConst.CurveTagOn);
        }

        private void InsSHP()
        {
            if (Top < GS.Loop)
            {
                Error = FtErr.Invalid_Reference;
                return;
            }

            int dx, dy;
            TtZone zp;
            ushort refp;
            if (!ComputePointDisplacement(out dx, out dy, out zp, out refp)) return;

            while (GS.Loop > 0)
            {
                Args--;
                ushort point = (ushort)Stack[Args];

                if (Bounds(point, Zp2.NPoints))
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                }
                else MoveZp2Point(point, dx, dy, true);

                GS.Loop--;
            }

            GS.Loop = 1;
            NewTop = Args;
        }

        private void InsSHC(int a)
        {
            short contour = (short)(ushort)Stack[a];

            if (Bounds(contour, Pts.NContours))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int dx, dy;
            TtZone zp;
            ushort refp;
            if (!ComputePointDisplacement(out dx, out dy, out zp, out refp)) return;

            ushort firstPoint, lastPoint;
            if (contour == 0) firstPoint = 0;
            else firstPoint = (ushort)(Pts.Contours[contour - 1] + 1 - Pts.FirstPoint);

            lastPoint = (ushort)(Pts.Contours[contour] - Pts.FirstPoint);

            // XXX: this is probably wrong... at least it prevents memory corruption
            if (Bounds(lastPoint, Zp2.NPoints))
            {
                if (Zp2.NPoints > 0) lastPoint = (ushort)(Zp2.NPoints - 1);
                else lastPoint = 0;
            }

            for (int i = firstPoint; i <= lastPoint; i++)
            {
                if (!ReferenceEquals(zp.Cur, Zp2.Cur) || refp != i) MoveZp2Point(i, dx, dy, true);
            }
        }

        private void InsSHZ(int a)
        {
            if (Bounds(Stack[a], 2))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int dx, dy;
            TtZone zp;
            ushort refp;
            if (!ComputePointDisplacement(out dx, out dy, out zp, out refp)) return;

            // XXX: UNDOCUMENTED! SHZ doesn't move the phantom points. Twilight zone has no real contours, so use `n_points'.
            ushort lastPoint;
            if (GS.Gep2 == 0 && Zp2.NPoints > 0) lastPoint = (ushort)(Zp2.NPoints - 1);
            else if (GS.Gep2 == 1 && Zp2.NContours > 0) lastPoint = Zp2.Contours[Zp2.NContours - 1];
            else lastPoint = 0;

            for (int i = 0; i <= lastPoint; i++)
            {
                if (!ReferenceEquals(zp.Cur, Zp2.Cur) || refp != i) MoveZp2Point(i, dx, dy, false);
            }
        }

        private void InsSHPIX(int a)
        {
            if (Top < GS.Loop + 1)
            {
                Error = FtErr.Invalid_Reference;
                return;
            }

            int dx = MulFix14(Stack[a], GS.FreeX);
            int dy = MulFix14(Stack[a], GS.FreeY);

            while (GS.Loop > 0)
            {
                Args--;

                ushort point = (ushort)Stack[Args];

                if (Bounds(point, Zp2.NPoints))
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                }
                else MoveZp2Point(point, dx, dy, true);

                GS.Loop--;
            }

            GS.Loop = 1;
            NewTop = Args;
        }

        private void InsMSIRP(int a)
        {
            ushort point = (ushort)Stack[a];

            if (Bounds(point, Zp1.NPoints) || Bounds(GS.Rp0, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            // UNDOCUMENTED!  The MS rasterizer does that with twilight points (confirmed by Greg Hitchcock)
            if (GS.Gep1 == 0)
            {
                Zp1.Org[point] = Zp0.Org[GS.Rp0];
                MoveOrig(Zp1, point, Stack[a + 1]);
                Zp1.Cur[point] = Zp1.Org[point];
            }

            int distance = ProjectDiff(Zp1.Cur[point], Zp0.Cur[GS.Rp0]);

            Move(Zp1, point, Stack[a + 1] - distance);

            GS.Rp1 = GS.Rp0;
            GS.Rp2 = point;

            if ((Opcode & 1) != 0) GS.Rp0 = point;
        }

        private void InsMDAP(int a)
        {
            ushort point = (ushort)Stack[a];

            if (Bounds(point, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int distance;
            if ((Opcode & 1) != 0)
            {
                int curDist = FastProject(Zp0.Cur[point]);
                distance = RoundDist(curDist, 0) - curDist;
            }
            else distance = 0;

            Move(Zp0, point, distance);

            GS.Rp0 = point;
            GS.Rp1 = point;
        }

        private void InsMIAP(int a)
        {
            uint cvtEntry = (uint)Stack[a + 1];
            ushort point = (ushort)Stack[a];

            if (Bounds(point, Zp0.NPoints) || cvtEntry >= (uint)CvtSize)
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int distance = ReadCvt((int)cvtEntry);

            if (GS.Gep0 == 0)   // twilight zone
            {
                Zp0.Org[point].X = MulFix14(distance, GS.FreeX);
                Zp0.Org[point].Y = MulFix14(distance, GS.FreeY);
                Zp0.Cur[point] = Zp0.Org[point];
            }

            int orgDist = FastProject(Zp0.Cur[point]);

            if ((Opcode & 1) != 0)   // rounding and control cut-in flag
            {
                if (Abs(distance - orgDist) > GS.ControlValueCutin) distance = orgDist;

                distance = RoundDist(distance, 0);
            }

            Move(Zp0, point, distance - orgDist);

            GS.Rp0 = point;
            GS.Rp1 = point;
        }

        private void InsMDRP(int a)
        {
            ushort point = (ushort)Stack[a];

            if (Bounds(point, Zp1.NPoints) || Bounds(GS.Rp0, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int orgDist, distance;

            // XXX: Is there some undocumented feature while in the twilight zone?
            if (GS.Gep0 == 0 || GS.Gep1 == 0)
            {
                FtVector vec1 = Zp1.Org[point];
                FtVector vec2 = Zp0.Org[GS.Rp0];
                orgDist = DualDiff(vec1, vec2);
            }
            else
            {
                FtVector vec1 = Zp1.Orus[point];
                FtVector vec2 = Zp0.Orus[GS.Rp0];

                if (Metrics.XScale == Metrics.YScale)
                {
                    orgDist = DualDiff(vec1, vec2);
                    orgDist = FtCalc.FT_MulFix(orgDist, Metrics.XScale);
                }
                else
                {
                    FtVector vec;
                    vec.X = FtCalc.FT_MulFix(vec1.X - vec2.X, Metrics.XScale);
                    vec.Y = FtCalc.FT_MulFix(vec1.Y - vec2.Y, Metrics.YScale);
                    orgDist = FastDual(vec);
                }
            }

            // single width cut-in test
            if (Abs(orgDist - GS.SingleWidthValue) < GS.SingleWidthCutin)
            {
                if (orgDist >= 0) orgDist = GS.SingleWidthValue;
                else orgDist = -GS.SingleWidthValue;
            }

            // round flag
            if ((Opcode & 4) != 0) distance = RoundDist(orgDist, 0);
            else distance = RoundNone(orgDist, 0);

            // minimum distance flag
            if ((Opcode & 8) != 0)
            {
                int minimumDistance = GS.MinimumDistance;

                if (orgDist >= 0)
                {
                    if (distance < minimumDistance) distance = minimumDistance;
                }
                else
                {
                    if (distance > -minimumDistance) distance = -minimumDistance;
                }
            }

            // now move the point
            orgDist = ProjectDiff(Zp1.Cur[point], Zp0.Cur[GS.Rp0]);

            Move(Zp1, point, distance - orgDist);

            GS.Rp1 = GS.Rp0;
            GS.Rp2 = point;

            if ((Opcode & 16) != 0) GS.Rp0 = point;
        }

        private void InsMIRP(int a)
        {
            ushort point = (ushort)Stack[a];
            uint cvtEntry = (uint)(Stack[a + 1] + 1);

            // XXX: UNDOCUMENTED! cvt[-1] = 0 always
            if (Bounds(point, Zp1.NPoints) || cvtEntry >= (uint)CvtSize + 1 || Bounds(GS.Rp0, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int cvtDist, distance, curDist, orgDist;

            if (cvtEntry == 0) cvtDist = 0;
            else cvtDist = ReadCvt((int)(cvtEntry - 1));

            // single width test
            if (Abs(cvtDist - GS.SingleWidthValue) < GS.SingleWidthCutin)
            {
                if (cvtDist >= 0) cvtDist = GS.SingleWidthValue;
                else cvtDist = -GS.SingleWidthValue;
            }

            // UNDOCUMENTED!  The MS rasterizer does that with twilight points (confirmed by Greg Hitchcock)
            if (GS.Gep1 == 0)
            {
                Zp1.Org[point].X = Zp0.Org[GS.Rp0].X + MulFix14(cvtDist, GS.FreeX);
                Zp1.Org[point].Y = Zp0.Org[GS.Rp0].Y + MulFix14(cvtDist, GS.FreeY);
                Zp1.Cur[point] = Zp0.Cur[point];
            }

            orgDist = DualDiff(Zp1.Org[point], Zp0.Org[GS.Rp0]);
            curDist = ProjectDiff(Zp1.Cur[point], Zp0.Cur[GS.Rp0]);

            // auto-flip test
            if (GS.AutoFlip)
            {
                if ((orgDist ^ cvtDist) < 0) cvtDist = -cvtDist;
            }

            // control value cut-in and round
            if ((Opcode & 4) != 0)
            {
                // XXX: UNDOCUMENTED!  Only perform cut-in test when both points refer to the same zone.
                if (GS.Gep0 == GS.Gep1)
                {
                    if (Abs(cvtDist - orgDist) >= GS.ControlValueCutin) cvtDist = orgDist;
                }
                distance = RoundDist(cvtDist, 0);
            }
            else distance = RoundNone(cvtDist, 0);

            // minimum distance test
            if ((Opcode & 8) != 0)
            {
                int minimumDistance = GS.MinimumDistance;

                if (orgDist >= 0)
                {
                    if (distance < minimumDistance) distance = minimumDistance;
                }
                else
                {
                    if (distance > -minimumDistance) distance = -minimumDistance;
                }
            }

            Move(Zp1, point, distance - curDist);

            GS.Rp1 = GS.Rp0;

            if ((Opcode & 16) != 0) GS.Rp0 = point;

            GS.Rp2 = point;
        }

        private void InsALIGNRP()
        {
            if (Top < GS.Loop || Bounds(GS.Rp0, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            while (GS.Loop > 0)
            {
                Args--;

                ushort point = (ushort)Stack[Args];

                if (Bounds(point, Zp1.NPoints))
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                }
                else
                {
                    int distance = ProjectDiff(Zp1.Cur[point], Zp0.Cur[GS.Rp0]);
                    Move(Zp1, point, -distance);
                }

                GS.Loop--;
            }

            GS.Loop = 1;
            NewTop = Args;
        }

        private void InsISECT(int a)
        {
            ushort point = (ushort)Stack[a];
            ushort a0 = (ushort)Stack[a + 1];
            ushort a1 = (ushort)Stack[a + 2];
            ushort b0 = (ushort)Stack[a + 3];
            ushort b1 = (ushort)Stack[a + 4];

            if (Bounds(b0, Zp0.NPoints) || Bounds(b1, Zp0.NPoints) || Bounds(a0, Zp1.NPoints) || Bounds(a1, Zp1.NPoints) ||
                Bounds(point, Zp2.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            // Cramer's rule
            int dbx = Zp0.Cur[b1].X - Zp0.Cur[b0].X;
            int dby = Zp0.Cur[b1].Y - Zp0.Cur[b0].Y;

            int dax = Zp1.Cur[a1].X - Zp1.Cur[a0].X;
            int day = Zp1.Cur[a1].Y - Zp1.Cur[a0].Y;

            int dx = Zp0.Cur[b0].X - Zp1.Cur[a0].X;
            int dy = Zp0.Cur[b0].Y - Zp1.Cur[a0].Y;

            Zp2.Tags[point] |= FtConst.CurveTagTouchBoth;

            int discriminant = FtCalc.FT_MulDiv(dax, -dby, 0x40) + FtCalc.FT_MulDiv(day, dbx, 0x40);

            if (Abs(discriminant) >= 0x40)
            {
                int val = FtCalc.FT_MulDiv(dx, -dby, 0x40) + FtCalc.FT_MulDiv(dy, dbx, 0x40);

                FtVector r;
                r.X = FtCalc.FT_MulDiv(val, dax, discriminant);
                r.Y = FtCalc.FT_MulDiv(val, day, discriminant);

                Zp2.Cur[point].X = Zp1.Cur[a0].X + r.X;
                Zp2.Cur[point].Y = Zp1.Cur[a0].Y + r.Y;
            }
            else
            {
                // else, take the middle of the middles of A and B
                Zp2.Cur[point].X = (Zp1.Cur[a0].X + Zp1.Cur[a1].X + Zp0.Cur[b0].X + Zp0.Cur[b1].X) / 4;
                Zp2.Cur[point].Y = (Zp1.Cur[a0].Y + Zp1.Cur[a1].Y + Zp0.Cur[b0].Y + Zp0.Cur[b1].Y) / 4;
            }
        }

        private void InsALIGNPTS(int a)
        {
            ushort p1 = (ushort)Stack[a];
            ushort p2 = (ushort)Stack[a + 1];

            if (Bounds(p1, Zp1.NPoints) || Bounds(p2, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            int distance = ProjectDiff(Zp0.Cur[p2], Zp1.Cur[p1]) / 2;

            Move(Zp1, p1, distance);
            Move(Zp0, p2, -distance);
        }

        private void InsIP()
        {
            if (Top < GS.Loop)
            {
                Error = FtErr.Invalid_Reference;
                return;
            }

            // We need to deal in a special way with the twilight zone.
            bool twilight = GS.Gep0 == 0 || GS.Gep1 == 0 || GS.Gep2 == 0;

            if (Bounds(GS.Rp1, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            // orus_base / cur_base are pointers into the zone arrays: keep array and index
            FtVector[] orusArr = twilight ? Zp0.Org : Zp0.Orus;
            int baseIdx = GS.Rp1;
            FtVector[] curArr = Zp0.Cur;

            int oldRange, curRange;
            if (Bounds(GS.Rp1, Zp0.NPoints) || Bounds(GS.Rp2, Zp1.NPoints))
            {
                oldRange = 0;
                curRange = 0;
            }
            else
            {
                if (twilight) oldRange = DualDiff(Zp1.Org[GS.Rp2], orusArr[baseIdx]);
                else oldRange = DualDiff(Zp1.Orus[GS.Rp2], orusArr[baseIdx]);

                curRange = ProjectDiff(Zp1.Cur[GS.Rp2], curArr[baseIdx]);
            }

            for (; GS.Loop > 0; --GS.Loop)
            {
                uint point = (uint)Stack[--Args];
                int orgDist, curDist, newDist;

                // check point bounds
                if (point >= (uint)Zp2.NPoints)
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                    continue;
                }

                if (twilight) orgDist = DualDiff(Zp2.Org[point], orusArr[baseIdx]);
                else orgDist = DualDiff(Zp2.Orus[point], orusArr[baseIdx]);

                curDist = ProjectDiff(Zp2.Cur[point], curArr[baseIdx]);

                // This is the same as what MS does for the invalid case: delta = (Original_Pt - Original_RP1) -
                // (Current_Pt - Current_RP1); in FreeType we simply don't move the point.
                if (orgDist != 0)
                    newDist = (oldRange != 0) ? FtCalc.FT_MulDiv(orgDist, curRange, oldRange) : curDist;
                else
                    newDist = 0;

                Move(Zp2, (ushort)point, newDist - curDist);
            }

            GS.Loop = 1;
            NewTop = Args;
        }

        private void InsUTP(int a)
        {
            ushort point = (ushort)Stack[a];

            if (Bounds(point, Zp0.NPoints))
            {
                if (PedanticHinting) Error = FtErr.Invalid_Reference;
                return;
            }

            byte mask = 0xFF;

            if (GS.FreeX != 0) mask &= unchecked((byte)~FtConst.CurveTagTouchX);
            if (GS.FreeY != 0) mask &= unchecked((byte)~FtConst.CurveTagTouchY);

            Zp0.Tags[point] &= mask;
        }

        // ---- IUP

        private static void IupShift(FtVector[] orgs, FtVector[] curs, bool useY, uint p1, uint p2, uint p)
        {
            int dx = useY ? curs[p].Y - orgs[p].Y : curs[p].X - orgs[p].X;

            if (dx != 0)
            {
                for (uint i = p1; i < p; i++)
                {
                    if (useY) curs[i].Y += dx; else curs[i].X += dx;
                }
                for (uint i = p + 1; i <= p2; i++)
                {
                    if (useY) curs[i].Y += dx; else curs[i].X += dx;
                }
            }
        }

        private static void IupInterpolate(FtVector[] orgs, FtVector[] curs, FtVector[] orus, bool useY, uint maxPoints,
            uint p1, uint p2, uint ref1, uint ref2)
        {
            if (p1 > p2) return;

            if (ref1 >= maxPoints || ref2 >= maxPoints) return;

            int orus1 = useY ? orus[ref1].Y : orus[ref1].X;
            int orus2 = useY ? orus[ref2].Y : orus[ref2].X;

            if (orus1 > orus2)
            {
                int tmpO = orus1;
                orus1 = orus2;
                orus2 = tmpO;

                uint tmpR = ref1;
                ref1 = ref2;
                ref2 = tmpR;
            }

            int org1 = useY ? orgs[ref1].Y : orgs[ref1].X;
            int org2 = useY ? orgs[ref2].Y : orgs[ref2].X;
            int delta1 = (useY ? curs[ref1].Y : curs[ref1].X) - org1;
            int delta2 = (useY ? curs[ref2].Y : curs[ref2].X) - org2;

            if (orus1 == orus2)
            {
                // simple shift of untouched points
                for (uint i = p1; i <= p2; i++)
                {
                    int x = useY ? orgs[i].Y : orgs[i].X;

                    if (x <= org1) x += delta1;
                    else x += delta2;

                    if (useY) curs[i].Y = x; else curs[i].X = x;
                }
            }
            else
            {
                int scale = 0;
                bool scaleValid = false;

                // interpolation
                for (uint i = p1; i <= p2; i++)
                {
                    int x = useY ? orgs[i].Y : orgs[i].X;

                    if (x <= org1) x += delta1;
                    else if (x >= org2) x += delta2;
                    else
                    {
                        if (!scaleValid)
                        {
                            scaleValid = true;
                            scale = FtCalc.FT_MulDiv(org2 + delta2 - (org1 + delta1), 0x10000, orus2 - orus1);
                        }

                        x = (org1 + delta1) + FtCalc.FT_MulFix((useY ? orus[i].Y : orus[i].X) - orus1, scale);
                    }
                    if (useY) curs[i].Y = x; else curs[i].X = x;
                }
            }
        }

        private void InsIUP()
        {
            // ignore empty outlines
            if (Pts.NContours == 0) return;

            byte mask;
            bool useY;
            if ((Opcode & 1) != 0)
            {
                mask = (byte)FtConst.CurveTagTouchX;
                useY = false;
            }
            else
            {
                mask = (byte)FtConst.CurveTagTouchY;
                useY = true;
            }
            FtVector[] orgs = Pts.Org, curs = Pts.Cur, orus = Pts.Orus;
            uint maxPoints = (uint)Pts.NPoints;

            short contour = 0;
            uint point = 0;

            do
            {
                uint endPoint = (uint)(Pts.Contours[contour] - Pts.FirstPoint);
                uint firstPoint = point;

                if (endPoint >= (uint)Pts.NPoints) endPoint = (uint)(Pts.NPoints - 1);

                while (point <= endPoint && (Pts.Tags[point] & mask) == 0) point++;

                if (point <= endPoint)
                {
                    uint firstTouched = point;
                    uint curTouched = point;

                    point++;

                    while (point <= endPoint)
                    {
                        if ((Pts.Tags[point] & mask) != 0)
                        {
                            IupInterpolate(orgs, curs, orus, useY, maxPoints, curTouched + 1, point - 1, curTouched, point);
                            curTouched = point;
                        }

                        point++;
                    }

                    if (curTouched == firstTouched) IupShift(orgs, curs, useY, firstPoint, endPoint, curTouched);
                    else
                    {
                        IupInterpolate(orgs, curs, orus, useY, maxPoints, (ushort)(curTouched + 1), endPoint, curTouched, firstTouched);

                        if (firstTouched > 0)
                            IupInterpolate(orgs, curs, orus, useY, maxPoints, firstPoint, firstTouched - 1, curTouched, firstTouched);
                    }
                }
                contour++;
            } while (contour < Pts.NContours);
        }

        // ---- DELTA instructions

        private void InsDELTAP(int a)
        {
            uint nump = (uint)Stack[a];

            for (uint k = 1; k <= nump; k++)
            {
                if (Args < 2)
                {
                    Error = FtErr.Too_Few_Arguments;
                    return;
                }

                Args -= 2;

                ushort A = (ushort)Stack[Args + 1];
                int B = Stack[Args];

                // XXX: Because some popular fonts contain some invalid DeltaP instructions, we simply ignore them when
                // the stacked point reference is off limit, rather than returning an error.
                if (!Bounds(A, Zp0.NPoints))
                {
                    uint C = ((uint)B & 0xF0) >> 4;

                    switch (Opcode)
                    {
                        case 0x5D:
                            break;
                        case 0x71:
                            C += 16;
                            break;
                        case 0x72:
                            C += 32;
                            break;
                    }

                    C += (uint)GS.DeltaBase;

                    if (CurrentPpem() == (int)C)
                    {
                        B = (int)(((uint)B & 0xF) - 8);
                        if (B >= 0) B++;
                        B = B * 64 / (1 << GS.DeltaShift);

                        Move(Zp0, A, B);
                    }
                }
                else
                {
                    if (PedanticHinting) Error = FtErr.Invalid_Reference;
                }
            }

            NewTop = Args;
        }

        private void InsDELTAC(int a)
        {
            uint nump = (uint)Stack[a];

            for (uint k = 1; k <= nump; k++)
            {
                if (Args < 2)
                {
                    Error = FtErr.Too_Few_Arguments;
                    return;
                }

                Args -= 2;

                uint A = (uint)Stack[Args + 1];
                int B = Stack[Args];

                if (A >= (uint)CvtSize)
                {
                    if (PedanticHinting)
                    {
                        Error = FtErr.Invalid_Reference;
                        return;
                    }
                }
                else
                {
                    uint C = ((uint)B & 0xF0) >> 4;

                    switch (Opcode)
                    {
                        case 0x73:
                            break;
                        case 0x74:
                            C += 16;
                            break;
                        case 0x75:
                            C += 32;
                            break;
                    }

                    C += (uint)GS.DeltaBase;

                    if (CurrentPpem() == (int)C)
                    {
                        B = (int)(((uint)B & 0xF) - 8);
                        if (B >= 0) B++;
                        B = B * 64 / (1 << GS.DeltaShift);

                        MoveCvt((int)A, B);
                    }
                }
            }

            NewTop = Args;
        }

        private void InsGETINFO(int a)
        {
            int k = 0;

            if ((Stack[a] & 1) != 0) k = 35;

            // Rotation: bit 1 -> result bit 8
            if ((Stack[a] & 2) != 0 && TtMetrics.Rotated) k |= 0x80;

            // Stretch: bit 2 -> result bit 9
            if ((Stack[a] & 4) != 0 && TtMetrics.Stretched) k |= 1 << 8;

            // Grayscale: bit 5 -> result bit 12
            if ((Stack[a] & 32) != 0 && Grayscale) k |= 1 << 12;

            Stack[a] = k;
        }

        private void InsUNKNOWN()
        {
            for (int def = 0; def < NumIDefs; def++)
            {
                if ((byte)IDefs[def].Opc == Opcode && IDefs[def].Active)
                {
                    if (CallTop >= CallSize)
                    {
                        Error = FtErr.Stack_Overflow;
                        return;
                    }

                    int ci = CallTop++;
                    CallStack[ci].CallerRange = CurRange;
                    CallStack[ci].CallerIP = IP + 1;
                    CallStack[ci].CurCount = 1;
                    CallStack[ci].CurRestart = IDefs[def].Start;

                    InsGotoCodeRange(IDefs[def].Range, (uint)IDefs[def].Start);

                    StepIns = false;
                    return;
                }
            }

            Error = FtErr.Invalid_Opcode;
        }

        private void InsMINDEX(int a)
        {
            int l = Stack[a];

            if (l <= 0 || l > Args)
            {
                Error = FtErr.Invalid_Reference;
                return;
            }

            int k = Stack[Args - l];

            Array.Copy(Stack, Args - l + 1, Stack, Args - l, l - 1);

            Stack[Args - 1] = k;
        }
    }
}
