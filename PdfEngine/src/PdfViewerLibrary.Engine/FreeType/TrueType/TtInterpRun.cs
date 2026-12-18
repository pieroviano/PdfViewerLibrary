// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttinterp.c (TT_RunIns with the DO_* macros of the
// TT_CONFIG_OPTION_INTERPRETER_SWITCH variant).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    internal sealed partial class TtExecContext
    {
        /// <summary>TT_RunIns: executes the current code range until it ends; returns the FreeType error code.</summary>
        public int RunIns()
        {
            try
            {
                return RunInsCore();
            }
            catch (IndexOutOfRangeException)
            {
                // memory errors of the C code (corrupt fonts only)
                Error = FtErr.Invalid_Reference;
                if (Size != null) Size.CvtReady = false;
                return Error;
            }
        }

        private int RunInsCore()
        {
            int insCounter = 0;

            TtMetrics.Ratio = 0;

            _stretchedCvt = Metrics.XPpem != Metrics.YPpem;

            ComputeFuncs();
            ComputeRound((byte)GS.RoundState);

            do
            {
                Opcode = (byte)CodeAt(IP);

                if ((Length = OpcodeLength[Opcode]) < 0)
                {
                    if (IP + 1 > CodeSize) goto LErrorCodeOverflow;
                    Length = 2 - Length * CodeAt(IP + 1);
                }

                if (IP + Length > CodeSize) goto LErrorCodeOverflow;

                // First, let's check for empty stack and overflow
                Args = Top - (PopPushCount[Opcode] >> 4);

                if (Args < 0)
                {
                    Error = FtErr.Too_Few_Arguments;
                    goto LErrorLabel;
                }

                NewTop = Args + (PopPushCount[Opcode] & 15);

                // `new_top' is the new top of the stack, after the instruction's execution.
                if ((uint)NewTop > (uint)StackSize)
                {
                    Error = FtErr.Stack_Overflow;
                    goto LErrorLabel;
                }

                StepIns = true;
                Error = FtErr.Ok;

                Execute();

                if (Error != FtErr.Ok)
                {
                    switch (Error)
                    {
                        // looking for redefined instructions
                        case FtErr.Invalid_Opcode:
                            {
                                for (int def = 0; def < NumIDefs; def++)
                                {
                                    if (IDefs[def].Active && Opcode == (byte)IDefs[def].Opc)
                                    {
                                        if (CallTop >= CallSize)
                                        {
                                            Error = FtErr.Invalid_Reference;
                                            goto LErrorLabel;
                                        }

                                        int ci = CallTop;
                                        CallStack[ci].CallerRange = CurRange;
                                        CallStack[ci].CallerIP = IP + 1;
                                        CallStack[ci].CurCount = 1;
                                        CallStack[ci].CurRestart = IDefs[def].Start;

                                        if (!InsGotoCodeRange(IDefs[def].Range, (uint)IDefs[def].Start)) goto LErrorLabel;

                                        goto LSuiteLabel;
                                    }
                                }
                            }

                            Error = FtErr.Invalid_Opcode;
                            goto LErrorLabel;

                        default:
                            goto LErrorLabel;
                    }
                }

                Top = NewTop;

                if (StepIns) IP += Length;

                // increment instruction counter and check if we didn't run this program for too long
                if (++insCounter > MaxRunnableOpcodes) return FtErr.Execution_Too_Long;

            LSuiteLabel:

                if (IP >= CodeSize)
                {
                    if (CallTop > 0)
                    {
                        Error = FtErr.Code_Overflow;
                        goto LErrorLabel;
                    }
                    else goto LNoError;
                }
            } while (!InstructionTrap);

        LNoError:
            return FtErr.Ok;

        LErrorCodeOverflow:
            Error = FtErr.Code_Overflow;

        LErrorLabel:
            // If any errors have occurred, function tables may be broken. Force a re-execution of `prep' and `fpgm'
            // tables if no bytecode debugger is run.
            if (Error != 0 && !InstructionTrap)
            {
                if (Size != null) Size.CvtReady = false;
            }

            return Error;
        }

        private void Execute()
        {
            int a = Args;
            int[] s = Stack;
            byte opcode = Opcode;

            switch (opcode)
            {
                case 0x00:
                case 0x01:
                case 0x02:
                case 0x03:
                case 0x04:
                case 0x05:
                    {
                        short AA = (short)((opcode & 1) << 14);
                        short BB = (short)(AA ^ 0x4000);

                        if (opcode < 4)
                        {
                            GS.ProjX = AA;
                            GS.ProjY = BB;

                            GS.DualX = AA;
                            GS.DualY = BB;
                        }

                        if ((opcode & 2) == 0)
                        {
                            GS.FreeX = AA;
                            GS.FreeY = BB;
                        }

                        ComputeFuncs();
                    }
                    break;

                case 0x06:
                case 0x07: // SPVTL
                    if (InsSxVTL((ushort)s[a + 1], (ushort)s[a], Opcode, 0))
                    {
                        GS.DualX = GS.ProjX; GS.DualY = GS.ProjY;
                        ComputeFuncs();
                    }
                    break;

                case 0x08:
                case 0x09: // SFVTL
                    if (InsSxVTL((ushort)s[a + 1], (ushort)s[a], Opcode, 1))
                    {
                        ComputeFuncs();
                    }
                    break;

                case 0x0A: // SPVFS
                    {
                        short S = (short)s[a + 1];
                        int Y = S;
                        S = (short)s[a];
                        int X = S;

                        Normalize(X, Y, ref GS.ProjX, ref GS.ProjY);

                        GS.DualX = GS.ProjX; GS.DualY = GS.ProjY;
                        ComputeFuncs();
                    }
                    break;

                case 0x0B: // SFVFS
                    {
                        short S = (short)s[a + 1];
                        int Y = S;
                        S = (short)s[a];
                        int X = S;

                        Normalize(X, Y, ref GS.FreeX, ref GS.FreeY);
                        ComputeFuncs();
                    }
                    break;

                case 0x0C: // GPV
                    s[a] = GS.ProjX;
                    s[a + 1] = GS.ProjY;
                    break;

                case 0x0D: // GFV
                    s[a] = GS.FreeX;
                    s[a + 1] = GS.FreeY;
                    break;

                case 0x0E: // SFVTPV
                    GS.FreeX = GS.ProjX; GS.FreeY = GS.ProjY;
                    ComputeFuncs();
                    break;

                case 0x0F: InsISECT(a); break;

                case 0x10: GS.Rp0 = (ushort)s[a]; break;
                case 0x11: GS.Rp1 = (ushort)s[a]; break;
                case 0x12: GS.Rp2 = (ushort)s[a]; break;

                case 0x13: InsSZP(a, 0); break;
                case 0x14: InsSZP(a, 1); break;
                case 0x15: InsSZP(a, 2); break;
                case 0x16: InsSZP(a, 3); break;

                case 0x17: // SLOOP
                    if (s[a] < 0) Error = FtErr.Bad_Argument;
                    else GS.Loop = s[a];
                    break;

                case 0x18: // RTG
                    GS.RoundState = RoundToGrid;
                    _roundKind = RoundToGrid;
                    break;

                case 0x19: // RTHG
                    GS.RoundState = RoundToHalfGrid;
                    _roundKind = RoundToHalfGrid;
                    break;

                case 0x1A: GS.MinimumDistance = s[a]; break; // SMD

                case 0x1B: InsELSE(); break;

                case 0x1C: // JMPR
                    IP += s[a];
                    if (IP < 0) Error = FtErr.Bad_Argument;
                    StepIns = false;
                    break;

                case 0x1D: GS.ControlValueCutin = s[a]; break; // SCVTCI
                case 0x1E: GS.SingleWidthCutin = s[a]; break; // SSWCI
                case 0x1F: GS.SingleWidthValue = s[a] >> 10; break; // SSW

                case 0x20: s[a + 1] = s[a]; break; // DUP

                case 0x21: break; // POP

                case 0x22: NewTop = 0; break; // CLEAR

                case 0x23: // SWAP
                    {
                        int l = s[a];
                        s[a] = s[a + 1];
                        s[a + 1] = l;
                    }
                    break;

                case 0x24: s[a] = Top; break; // DEPTH

                case 0x25: // CINDEX
                    {
                        int l = s[a];

                        if (l <= 0 || l > Args) Error = FtErr.Invalid_Reference;
                        else s[a] = s[Args - l];
                    }
                    break;

                case 0x26: InsMINDEX(a); break;
                case 0x27: InsALIGNPTS(a); break;
                case 0x28: InsUNKNOWN(); break;
                case 0x29: InsUTP(a); break;
                case 0x2A: InsLOOPCALL(a); break;
                case 0x2B: InsCALL(a); break;
                case 0x2C: InsFDEF(a); break;
                case 0x2D: InsENDF(); break;
                case 0x2E:
                case 0x2F: InsMDAP(a); break;
                case 0x30:
                case 0x31: InsIUP(); break;
                case 0x32:
                case 0x33: InsSHP(); break;
                case 0x34:
                case 0x35: InsSHC(a); break;
                case 0x36:
                case 0x37: InsSHZ(a); break;
                case 0x38: InsSHPIX(a); break;
                case 0x39: InsIP(); break;
                case 0x3A:
                case 0x3B: InsMSIRP(a); break;
                case 0x3C: InsALIGNRP(); break;

                case 0x3D: // RTDG
                    GS.RoundState = RoundToDoubleGrid;
                    _roundKind = RoundToDoubleGrid;
                    break;

                case 0x3E:
                case 0x3F: InsMIAP(a); break;
                case 0x40: InsNPUSHB(a); break;
                case 0x41: InsNPUSHW(a); break;

                case 0x42: // WS
                    {
                        uint i = (uint)s[a];

                        if (i >= (uint)StoreSize)
                        {
                            if (PedanticHinting) Error = FtErr.Invalid_Reference;
                        }
                        else Storage[i] = s[a + 1];
                    }
                    break;

                case 0x43: // RS
                    {
                        uint i = (uint)s[a];

                        if (i >= (uint)StoreSize)
                        {
                            if (PedanticHinting) Error = FtErr.Invalid_Reference;
                            else s[a] = 0;
                        }
                        else s[a] = Storage[i];
                    }
                    break;

                case 0x44: // WCVTP
                    {
                        uint i = (uint)s[a];

                        if (i >= (uint)CvtSize)
                        {
                            if (PedanticHinting) Error = FtErr.Invalid_Reference;
                        }
                        else WriteCvt((int)i, s[a + 1]);
                    }
                    break;

                case 0x45: // RCVT
                    {
                        uint i = (uint)s[a];

                        if (i >= (uint)CvtSize)
                        {
                            if (PedanticHinting) Error = FtErr.Invalid_Reference;
                            else s[a] = 0;
                        }
                        else s[a] = ReadCvt((int)i);
                    }
                    break;

                case 0x46:
                case 0x47: InsGC(a); break;
                case 0x48: InsSCFS(a); break;
                case 0x49:
                case 0x4A: InsMD(a); break;

                case 0x4B: s[a] = CurrentPpem(); break; // MPPEM
                case 0x4C: s[a] = CurrentPpem(); break; // MPS

                case 0x4D: GS.AutoFlip = true; break;  // FLIPON
                case 0x4E: GS.AutoFlip = false; break; // FLIPOFF

                case 0x4F: Error = FtErr.Debug_OpCode; break; // DEBUG

                case 0x50: s[a] = s[a] < s[a + 1] ? 1 : 0; break;   // LT
                case 0x51: s[a] = s[a] <= s[a + 1] ? 1 : 0; break;  // LTEQ
                case 0x52: s[a] = s[a] > s[a + 1] ? 1 : 0; break;   // GT
                case 0x53: s[a] = s[a] >= s[a + 1] ? 1 : 0; break;  // GTEQ
                case 0x54: s[a] = s[a] == s[a + 1] ? 1 : 0; break;  // EQ
                case 0x55: s[a] = s[a] != s[a + 1] ? 1 : 0; break;  // NEQ

                case 0x56: s[a] = (RoundDist(s[a], 0) & 127) == 64 ? 1 : 0; break; // ODD
                case 0x57: s[a] = (RoundDist(s[a], 0) & 127) == 0 ? 1 : 0; break;  // EVEN

                case 0x58: InsIF(a); break;
                case 0x59: break; // EIF

                case 0x5A: s[a] = (s[a] != 0 && s[a + 1] != 0) ? 1 : 0; break; // AND
                case 0x5B: s[a] = (s[a] != 0 || s[a + 1] != 0) ? 1 : 0; break; // OR
                case 0x5C: s[a] = s[a] == 0 ? 1 : 0; break;                    // NOT

                case 0x5D: InsDELTAP(a); break;

                case 0x5E: GS.DeltaBase = (short)s[a]; break;  // SDB
                case 0x5F: GS.DeltaShift = (short)s[a]; break; // SDS

                case 0x60: s[a] += s[a + 1]; break; // ADD
                case 0x61: s[a] -= s[a + 1]; break; // SUB

                case 0x62: // DIV
                    if (s[a + 1] == 0) Error = FtErr.Divide_By_Zero;
                    else s[a] = FtCalc.FT_MulDiv_No_Round(s[a], 64, s[a + 1]);
                    break;

                case 0x63: s[a] = FtCalc.FT_MulDiv(s[a], s[a + 1], 64); break; // MUL
                case 0x64: s[a] = Abs(s[a]); break;                             // ABS
                case 0x65: s[a] = -s[a]; break;                                 // NEG
                case 0x66: s[a] = FtConst.PixFloor(s[a]); break;                // FLOOR
                case 0x67: s[a] = FtConst.PixCeil(s[a]); break;                 // CEILING

                case 0x68:
                case 0x69:
                case 0x6A:
                case 0x6B: s[a] = RoundDist(s[a], 0); break;  // ROUND

                case 0x6C:
                case 0x6D:
                case 0x6E:
                case 0x6F: s[a] = RoundNone(s[a], 0); break;  // NROUND

                case 0x70: // WCVTF
                    {
                        uint i = (uint)s[a];

                        if (i >= (uint)CvtSize)
                        {
                            if (PedanticHinting) Error = FtErr.Invalid_Reference;
                        }
                        else Cvt[i] = FtCalc.FT_MulFix(s[a + 1], TtMetrics.Scale);
                    }
                    break;

                case 0x71:
                case 0x72: InsDELTAP(a); break;

                case 0x73:
                case 0x74:
                case 0x75: InsDELTAC(a); break;

                case 0x76: // SROUND
                    SetSuperRound(0x4000, s[a]);
                    GS.RoundState = RoundSuper;
                    _roundKind = RoundSuper;
                    break;

                case 0x77: // S45ROUND
                    SetSuperRound(0x2D41, s[a]);
                    GS.RoundState = RoundSuper45;
                    _roundKind = RoundSuper45;
                    break;

                case 0x78: // JROT
                    if (s[a + 1] != 0)
                    {
                        IP += s[a];
                        if (IP < 0) Error = FtErr.Bad_Argument;
                        StepIns = false;
                    }
                    break;

                case 0x79: // JROF
                    if (s[a + 1] == 0)
                    {
                        IP += s[a];
                        if (IP < 0) Error = FtErr.Bad_Argument;
                        StepIns = false;
                    }
                    break;

                case 0x7A: // ROFF
                    GS.RoundState = RoundOff;
                    _roundKind = RoundOff;
                    break;

                case 0x7B: InsUNKNOWN(); break;

                case 0x7C: // RUTG
                    GS.RoundState = RoundUpToGrid;
                    _roundKind = RoundUpToGrid;
                    break;

                case 0x7D: // RDTG
                    GS.RoundState = RoundDownToGrid;
                    _roundKind = RoundDownToGrid;
                    break;

                case 0x7E:
                case 0x7F: break; // SANGW, AA

                case 0x80: InsFLIPPT(); break;
                case 0x81: InsFLIPRGON(a); break;
                case 0x82: InsFLIPRGOFF(a); break;

                case 0x83:
                case 0x84: InsUNKNOWN(); break;

                case 0x85: InsSCANCTRL(a); break;

                case 0x86:
                case 0x87: InsSDPVTL(a); break;

                case 0x88: InsGETINFO(a); break;
                case 0x89: InsIDEF(a); break;

                case 0x8A: // ROLL
                    {
                        int A = s[a + 2];
                        int B = s[a + 1];
                        int C = s[a];

                        s[a + 2] = C;
                        s[a + 1] = A;
                        s[a] = B;
                    }
                    break;

                case 0x8B: if (s[a + 1] > s[a]) s[a] = s[a + 1]; break; // MAX
                case 0x8C: if (s[a + 1] < s[a]) s[a] = s[a + 1]; break; // MIN

                case 0x8D: // SCANTYPE
                    if (s[a] >= 0) GS.ScanType = s[a];
                    break;

                case 0x8E: InsINSTCTRL(a); break;

                case 0x8F: InsUNKNOWN(); break;

                default:
                    if (opcode >= 0xE0) InsMIRP(a);
                    else if (opcode >= 0xC0) InsMDRP(a);
                    else if (opcode >= 0xB8) InsPUSHW(a);
                    else if (opcode >= 0xB0) InsPUSHB(a);
                    else InsUNKNOWN();
                    break;
            }
        }
    }
}
