// Ported from FreeType 2.4.3 src/cff/cffgload.c (cff_decoder_parse_charstrings, cff_operator_seac, the cff_builder_*
// functions, cff_decoder_prepare) (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The Type 2 charstring interpreter that drives the hint recorder and builds the outline in font units.
//
// Differences from the C code: the `random` operator uses the fixed seed 0x7384 instead of an address based one, the
// width-only mode and the FT_LOAD_NO_RECURSE sub-glyph path are not provided, and an operand read below the bottom of the
// stack (undefined behaviour in C) reads 0. The unimplemented operators (blend, store, load, not) return
// Unimplemented_Feature exactly like the C code, and `eq` keeps FreeType's one-operand behaviour.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    internal sealed class PsCffDecoder
    {
        private const int MaxOperands = 48;
        private const int MaxSubrsCalls = 32;
        private const int MaxTransElements = 32;

        private enum Op
        {
            Unknown = 0, RMoveTo, HMoveTo, VMoveTo, RLineTo, HLineTo, VLineTo, RrCurveTo, HhCurveTo, HvCurveTo,
            RCurveLine, RLineCurve, VhCurveTo, VvCurveTo, Flex, HFlex, HFlex1, Flex1, EndChar, HStem, VStem, HStemHm,
            VStemHm, HintMask, CntrMask, DotSection, Abs, Add, Sub, Div, Neg, Random, Mul, Sqrt, Blend, Drop, Exch,
            Index, Roll, Dup, Put, Get, Store, Load, And, Or, Not, Eq, IfElse, CallSubr, CallGSubr, Return, Hsbw,
            ClosePath, CallOtherSubr, Pop, Seac, Sbw, SetCurrentPoint, Max
        }

        private const int CountCheckWidth = 0x80;
        private const int CountExact = 0x40;
        private const int CountClearStack = 0x20;

        private static readonly byte[] ArgumentCounts =
        {
            0,
            2 | CountCheckWidth | CountExact,
            1 | CountCheckWidth | CountExact,
            1 | CountCheckWidth | CountExact,
            0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack,
            0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack, 0 | CountClearStack,
            13, 7, 9, 11,
            0 | CountCheckWidth,
            2 | CountCheckWidth, 2 | CountCheckWidth, 2 | CountCheckWidth, 2 | CountCheckWidth,
            0 | CountCheckWidth, 0 | CountCheckWidth,
            0, 1, 2, 2, 2, 1, 0, 2, 1, 1, 1, 2, 1, 2, 1, 2, 1, 4, 3, 2, 2, 1, 2, 4, 1, 1, 0, 2, 0, 0, 0, 5, 4, 2
        };

        private readonly PsCffFont _cff;
        private readonly PsGlyphLoader _loader;
        private readonly PsHints _hinter; // null when not hinting
        private readonly PshGlobals _topGlobals;
        private readonly PshGlobals[] _subGlobals;
        private PshGlobals _hintsGlobals;
        private readonly FtRenderMode _hintMode;
        private readonly byte[] _d;

        private readonly int[] _stack = new int[64];
        private int _top;
        private readonly int[] _zoneBase = new int[MaxSubrsCalls + 1];
        private readonly int[] _zoneLimit = new int[MaxSubrsCalls + 1];
        private readonly int[] _zoneCursor = new int[MaxSubrsCalls + 1];
        private readonly int[] _buildChar = new int[MaxTransElements];

        private int _numGlobals;
        private int[] _globals;
        private int _globalsBias;
        private int _numLocals;
        private int[] _locals;
        private int _localsBias;

        public int GlyphWidth;
        private int _nominalWidth;
        private int _numHints;
        private bool _readWidth;
        private bool _seac;


        private bool _pathBegun;
        private int _posX, _posY;
        public FtVector LeftBearing;
        public FtVector Advance;

        public PsCffDecoder(PsCffFont cff, PsGlyphLoader loader, PsHints hinter, PshGlobals topGlobals,
            PshGlobals[] subGlobals, FtRenderMode hintMode)
        {
            _cff = cff;
            _d = cff.Data;
            _loader = loader;
            _hinter = hinter;
            _topGlobals = topGlobals;
            _subGlobals = subGlobals;
            _hintMode = hintMode;
            _hintsGlobals = hinter != null ? topGlobals : null;
            _loader.Rewind();

            _numGlobals = cff.NumGlobals;
            _globals = cff.GlobalSubrs;
            _globalsBias = ComputeBias(cff.TopFont.FontDict.CharstringType, _numGlobals);
        }

        private static int ComputeBias(int inCharstringType, int numSubrs)
        {
            unchecked
            {
                if (inCharstringType == 1) return 0;
                if (numSubrs < 1240) return 107;
                if ((uint)numSubrs < 33900u) return 1131;
                return 32768;
            }
        }

        /// <summary>cff_decoder_prepare.</summary>
        public int Prepare(int glyphIndex)
        {
            PsCffFont.SubFont sub = _cff.TopFont;

            if (_cff.SubFonts.Length > 0)
            {
                int fdIndex = _cff.FdSelectGet(glyphIndex);

                if (fdIndex >= _cff.SubFonts.Length) return FtErr.Invalid_File_Format;

                sub = _cff.SubFonts[fdIndex];

                if (_hinter != null && _subGlobals != null) _hintsGlobals = _subGlobals[fdIndex];
            }

            _numLocals = sub.NumLocals;
            _locals = sub.LocalSubrs;
            _localsBias = ComputeBias(_cff.TopFont.FontDict.CharstringType, _numLocals);

            GlyphWidth = sub.Private.DefaultWidth;
            _nominalWidth = sub.Private.NominalWidth;
            return FtErr.Ok;
        }

        // ---- builder ----

        private int StartPoint(int x, int y)
        {
            int error = FtErr.Ok;
            if (!_pathBegun)
            {
                _pathBegun = true;
                error = _loader.AddContour();
                if (error == 0) error = AddPoint1(x, y);
            }
            return error;
        }

        private int AddPoint1(int x, int y)
        {
            int error = _loader.CheckPoints(1, 0);
            if (error == 0) _loader.AddPointTrunc(x, y, true);
            return error;
        }

        private int CheckPoints(int count)
        {
            return _loader.CheckPoints(count, 0);
        }

        private void AddPoint(int x, int y, bool flag)
        {
            _loader.AddPointTrunc(x, y, flag);
        }

        private int At(int i)
        {
            return i >= 0 ? _stack[i] : 0;
        }

        private int Seac(int asb, int adx, int ady, int bchar, int achar)
        {
            unchecked
            {
                if (_seac) return FtErr.Syntax_Error;

                adx += LeftBearing.X;
                ady += LeftBearing.Y;

                int bcharIndex = _cff.LookupGlyphByStdCharCode(bchar);
                int acharIndex = _cff.LookupGlyphByStdCharCode(achar);

                if (bcharIndex < 0 || acharIndex < 0) return FtErr.Syntax_Error;

                _loader.Prepare();

                int pos, len;
                int error = _cff.GetGlyphData(bcharIndex, out pos, out len);
                if (error == 0)
                {
                    _seac = true;
                    error = ParseCharStrings(pos, len);
                    _seac = false;
                    if (error != 0) return error;
                }

                FtVector leftBearing = LeftBearing;
                FtVector advance = Advance;
                int glyphWidth = GlyphWidth;

                LeftBearing.X = 0;
                LeftBearing.Y = 0;

                _posX = adx - asb;
                _posY = ady;

                error = _cff.GetGlyphData(acharIndex, out pos, out len);
                if (error == 0)
                {
                    _seac = true;
                    error = ParseCharStrings(pos, len);
                    _seac = false;
                    if (error != 0) return error;
                }

                LeftBearing = leftBearing;
                Advance = advance;
                GlyphWidth = glyphWidth;

                _posX = 0;
                _posY = 0;
                return error;
            }
        }

        /// <summary>Runs the charstring of a glyph (cff_get_glyph_data followed by cff_decoder_parse_charstrings).</summary>
        public int ParseGlyph(int glyphIndex)
        {
            int pos, len;
            int error = _cff.GetGlyphData(glyphIndex, out pos, out len);
            if (error != 0) return error;
            error = Prepare(glyphIndex);
            if (error != 0) return error;
            return ParseCharStrings(pos, len);
        }

        private int ParseCharStrings(int charstringBase, int charstringLen)
        {
            unchecked
            {
                byte[] d = _d;
                int zone = 0;
                int ip, limit;
                int x, y;
                int charstringType = _cff.TopFont.FontDict.CharstringType;
                PsHints hinter = _hinter;
                int error = FtErr.Ok;
                int[] stack = _stack;

                _numHints = 0;
                _readWidth = true;

                int seed = 0x7384;

                _top = 0;
                _pathBegun = false;

                _zoneBase[0] = charstringBase;
                limit = _zoneLimit[0] = Math.Min(charstringBase + charstringLen, d.Length);
                ip = _zoneCursor[0] = charstringBase;

                x = _posX;
                y = _posY;

                if (hinter != null) hinter.T2Open();

                while (ip < limit)
                {
                    int v = d[ip++];

                    if (v >= 32 || v == 28)
                    {
                        int shift = 16;
                        int val;

                        if (v == 28)
                        {
                            if (ip + 1 >= limit) return FtErr.Invalid_File_Format;

                            val = (short)((d[ip] << 8) | d[ip + 1]);
                            ip += 2;
                        }
                        else if (v < 247)
                        {
                            val = v - 139;
                        }
                        else if (v < 251)
                        {
                            if (ip >= limit) return FtErr.Invalid_File_Format;

                            val = (v - 247) * 256 + d[ip++] + 108;
                        }
                        else if (v < 255)
                        {
                            if (ip >= limit) return FtErr.Invalid_File_Format;

                            val = -(v - 251) * 256 - d[ip++] - 108;
                        }
                        else
                        {
                            if (ip + 3 >= limit) return FtErr.Invalid_File_Format;

                            val = (d[ip] << 24) | (d[ip + 1] << 16) | (d[ip + 2] << 8) | d[ip + 3];
                            ip += 4;

                            if (charstringType == 2) shift = 0;
                        }

                        if (_top >= MaxOperands) return FtErr.Stack_Overflow;

                        val <<= shift;
                        stack[_top++] = val;
                    }
                    else
                    {
                        int args = _top;
                        int numArgs = args;
                        int reqArgs;
                        Op op = Op.Unknown;

                        switch (v)
                        {
                            case 1: op = Op.HStem; break;
                            case 3: op = Op.VStem; break;
                            case 4: op = Op.VMoveTo; break;
                            case 5: op = Op.RLineTo; break;
                            case 6: op = Op.HLineTo; break;
                            case 7: op = Op.VLineTo; break;
                            case 8: op = Op.RrCurveTo; break;
                            case 9: op = Op.ClosePath; break;
                            case 10: op = Op.CallSubr; break;
                            case 11: op = Op.Return; break;

                            case 12:
                                if (ip >= limit) return FtErr.Invalid_File_Format;

                                v = d[ip++];

                                switch (v)
                                {
                                    case 0: op = Op.DotSection; break;
                                    case 1: op = Op.VStem; break;
                                    case 2: op = Op.HStem; break;
                                    case 3: op = Op.And; break;
                                    case 4: op = Op.Or; break;
                                    case 5: op = Op.Not; break;
                                    case 6: op = Op.Seac; break;
                                    case 7: op = Op.Sbw; break;
                                    case 8: op = Op.Store; break;
                                    case 9: op = Op.Abs; break;
                                    case 10: op = Op.Add; break;
                                    case 11: op = Op.Sub; break;
                                    case 12: op = Op.Div; break;
                                    case 13: op = Op.Load; break;
                                    case 14: op = Op.Neg; break;
                                    case 15: op = Op.Eq; break;
                                    case 16: op = Op.CallOtherSubr; break;
                                    case 17: op = Op.Pop; break;
                                    case 18: op = Op.Drop; break;
                                    case 20: op = Op.Put; break;
                                    case 21: op = Op.Get; break;
                                    case 22: op = Op.IfElse; break;
                                    case 23: op = Op.Random; break;
                                    case 24: op = Op.Mul; break;
                                    case 26: op = Op.Sqrt; break;
                                    case 27: op = Op.Dup; break;
                                    case 28: op = Op.Exch; break;
                                    case 29: op = Op.Index; break;
                                    case 30: op = Op.Roll; break;
                                    case 33: op = Op.SetCurrentPoint; break;
                                    case 34: op = Op.HFlex; break;
                                    case 35: op = Op.Flex; break;
                                    case 36: op = Op.HFlex1; break;
                                    case 37: op = Op.Flex1; break;
                                    default: ip--; break;
                                }
                                break;

                            case 13: op = Op.Hsbw; break;
                            case 14: op = Op.EndChar; break;
                            case 16: op = Op.Blend; break;
                            case 18: op = Op.HStemHm; break;
                            case 19: op = Op.HintMask; break;
                            case 20: op = Op.CntrMask; break;
                            case 21: op = Op.RMoveTo; break;
                            case 22: op = Op.HMoveTo; break;
                            case 23: op = Op.VStemHm; break;
                            case 24: op = Op.RCurveLine; break;
                            case 25: op = Op.RLineCurve; break;
                            case 26: op = Op.VvCurveTo; break;
                            case 27: op = Op.HhCurveTo; break;
                            case 29: op = Op.CallGSubr; break;
                            case 30: op = Op.VhCurveTo; break;
                            case 31: op = Op.HvCurveTo; break;
                        }

                        if (op == Op.Unknown) return FtErr.Invalid_File_Format;

                        reqArgs = ArgumentCounts[(int)op];

                        if ((reqArgs & CountCheckWidth) != 0)
                        {
                            if (numArgs > 0 && _readWidth)
                            {
                                bool setWidthOk;

                                switch (op)
                                {
                                    case Op.HMoveTo:
                                    case Op.VMoveTo:
                                        setWidthOk = (numArgs & 2) != 0;
                                        break;

                                    case Op.HStem:
                                    case Op.VStem:
                                    case Op.HStemHm:
                                    case Op.VStemHm:
                                    case Op.RMoveTo:
                                    case Op.HintMask:
                                    case Op.CntrMask:
                                        setWidthOk = (numArgs & 1) != 0;
                                        break;

                                    case Op.EndChar:
                                        setWidthOk = (numArgs == 5) || (numArgs == 1);
                                        break;

                                    default:
                                        setWidthOk = false;
                                        break;
                                }

                                if (setWidthOk)
                                {
                                    GlyphWidth = _nominalWidth + (stack[0] >> 16);
                                    numArgs--;
                                }
                            }

                            _readWidth = false;
                            reqArgs = 0;
                        }

                        reqArgs &= 0x000F;

                        if (numArgs < reqArgs) return FtErr.Too_Few_Arguments;

                        args -= reqArgs;
                        numArgs -= reqArgs;

                        switch (op)
                        {
                            case Op.HStem:
                            case Op.VStem:
                            case Op.HStemHm:
                            case Op.VStemHm:
                                if (hinter != null)
                                    hinter.T2Stems((op == Op.HStem || op == Op.HStemHm) ? 1 : 0, numArgs / 2, stack,
                                        args - (numArgs & ~1));

                                _numHints += numArgs / 2;

                                args = 0;
                                break;

                            case Op.HintMask:
                            case Op.CntrMask:
                                if (numArgs > 0)
                                {
                                    if (hinter != null)
                                        hinter.T2Stems(0, numArgs / 2, stack, args - (numArgs & ~1));

                                    _numHints += numArgs / 2;
                                }

                                if ((ip + ((_numHints + 7) >> 3)) >= limit) return FtErr.Invalid_File_Format;

                                if (hinter != null)
                                {
                                    if (op == Op.HintMask)
                                        hinter.T2Mask((uint)_loader.CurPoints, (uint)_numHints, d, ip);
                                    else
                                        hinter.T2Counter((uint)_numHints, d, ip);
                                }

                                ip += (_numHints + 7) >> 3;

                                args = 0;
                                break;

                            case Op.RMoveTo:
                                CloseContour();
                                _pathBegun = false;

                                x += At(args - 2);
                                y += At(args - 1);

                                args = 0;
                                break;

                            case Op.VMoveTo:
                                CloseContour();
                                _pathBegun = false;

                                y += At(args - 1);

                                args = 0;
                                break;

                            case Op.HMoveTo:
                                CloseContour();
                                _pathBegun = false;

                                x += At(args - 1);

                                args = 0;
                                break;

                            case Op.RLineTo:
                                if (StartPoint(x, y) != 0 || CheckPoints(numArgs / 2) != 0) return error;

                                if (numArgs < 2) return FtErr.Too_Few_Arguments;

                                args -= numArgs & ~1;
                                while (args < _top)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, true);
                                    args += 2;
                                }
                                args = 0;
                                break;

                            case Op.HLineTo:
                            case Op.VLineTo:
                            {
                                int phase = op == Op.HLineTo ? 1 : 0;

                                if (numArgs < 1) return FtErr.Too_Few_Arguments;

                                if (StartPoint(x, y) != 0 || CheckPoints(numArgs) != 0) return error;

                                args = 0;
                                while (args < _top)
                                {
                                    if (phase != 0) x += stack[args];
                                    else y += stack[args];

                                    if (AddPoint1(x, y) != 0) return error;

                                    args++;
                                    phase ^= 1;
                                }
                                args = 0;
                                break;
                            }

                            case Op.RrCurveTo:
                            {
                                int nargs;

                                if (numArgs < 6) return FtErr.Too_Few_Arguments;

                                nargs = numArgs - numArgs % 6;

                                if (StartPoint(x, y) != 0 || CheckPoints(nargs / 2) != 0) return error;

                                args -= nargs;
                                while (args < _top)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, false);

                                    x += stack[args + 2];
                                    y += stack[args + 3];
                                    AddPoint(x, y, false);

                                    x += stack[args + 4];
                                    y += stack[args + 5];
                                    AddPoint(x, y, true);

                                    args += 6;
                                }
                                args = 0;
                                break;
                            }

                            case Op.VvCurveTo:
                            {
                                int nargs;

                                if (numArgs < 4) return FtErr.Too_Few_Arguments;

                                nargs = numArgs - numArgs % 4;
                                if (numArgs - nargs > 0) nargs += 1;

                                if (StartPoint(x, y) != 0) return error;

                                args -= nargs;
                                if ((nargs & 1) != 0)
                                {
                                    x += stack[args];
                                    args++;
                                    nargs--;
                                }

                                if (CheckPoints(3 * (nargs / 4)) != 0) return error;

                                while (args < _top)
                                {
                                    y += stack[args];
                                    AddPoint(x, y, false);

                                    x += stack[args + 1];
                                    y += stack[args + 2];
                                    AddPoint(x, y, false);

                                    y += stack[args + 3];
                                    AddPoint(x, y, true);

                                    args += 4;
                                }
                                args = 0;
                                break;
                            }

                            case Op.HhCurveTo:
                            {
                                int nargs;

                                if (numArgs < 4) return FtErr.Too_Few_Arguments;

                                nargs = numArgs - numArgs % 4;
                                if (numArgs - nargs > 0) nargs += 1;

                                if (StartPoint(x, y) != 0) return error;

                                args -= nargs;
                                if ((nargs & 1) != 0)
                                {
                                    y += stack[args];
                                    args++;
                                    nargs--;
                                }

                                if (CheckPoints(3 * (nargs / 4)) != 0) return error;

                                while (args < _top)
                                {
                                    x += stack[args];
                                    AddPoint(x, y, false);

                                    x += stack[args + 1];
                                    y += stack[args + 2];
                                    AddPoint(x, y, false);

                                    x += stack[args + 3];
                                    AddPoint(x, y, true);

                                    args += 4;
                                }
                                args = 0;
                                break;
                            }

                            case Op.VhCurveTo:
                            case Op.HvCurveTo:
                            {
                                int phase;
                                int nargs;

                                if (StartPoint(x, y) != 0) return error;

                                if (numArgs < 4) return FtErr.Too_Few_Arguments;

                                nargs = numArgs - numArgs % 4;
                                if (numArgs - nargs > 0) nargs += 1;

                                args -= nargs;
                                if (CheckPoints((nargs / 4) * 3) != 0) return FtErr.Too_Few_Arguments;

                                phase = op == Op.HvCurveTo ? 1 : 0;

                                while (nargs >= 4)
                                {
                                    nargs -= 4;
                                    if (phase != 0)
                                    {
                                        x += stack[args];
                                        AddPoint(x, y, false);

                                        x += stack[args + 1];
                                        y += stack[args + 2];
                                        AddPoint(x, y, false);

                                        y += stack[args + 3];
                                        if (nargs == 1) x += stack[args + 4];
                                        AddPoint(x, y, true);
                                    }
                                    else
                                    {
                                        y += stack[args];
                                        AddPoint(x, y, false);

                                        x += stack[args + 1];
                                        y += stack[args + 2];
                                        AddPoint(x, y, false);

                                        x += stack[args + 3];
                                        if (nargs == 1) y += stack[args + 4];
                                        AddPoint(x, y, true);
                                    }
                                    args += 4;
                                    phase ^= 1;
                                }
                                args = 0;
                                break;
                            }

                            case Op.RLineCurve:
                            {
                                int numLines;
                                int nargs;

                                if (numArgs < 8) return FtErr.Too_Few_Arguments;

                                nargs = numArgs & ~1;
                                numLines = (nargs - 6) / 2;

                                if (StartPoint(x, y) != 0 || CheckPoints(numLines + 3) != 0) return error;

                                args -= nargs;

                                while (numLines > 0)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, true);

                                    args += 2;
                                    numLines--;
                                }

                                x += stack[args];
                                y += stack[args + 1];
                                AddPoint(x, y, false);

                                x += stack[args + 2];
                                y += stack[args + 3];
                                AddPoint(x, y, false);

                                x += stack[args + 4];
                                y += stack[args + 5];
                                AddPoint(x, y, true);

                                args = 0;
                                break;
                            }

                            case Op.RCurveLine:
                            {
                                int numCurves;
                                int nargs;

                                if (numArgs < 8) return FtErr.Too_Few_Arguments;

                                nargs = numArgs - 2;
                                nargs = nargs - nargs % 6 + 2;
                                numCurves = (nargs - 2) / 6;

                                if (StartPoint(x, y) != 0 || CheckPoints(numCurves * 3 + 2) != 0) return error;

                                args -= nargs;

                                while (numCurves > 0)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, false);

                                    x += stack[args + 2];
                                    y += stack[args + 3];
                                    AddPoint(x, y, false);

                                    x += stack[args + 4];
                                    y += stack[args + 5];
                                    AddPoint(x, y, true);

                                    args += 6;
                                    numCurves--;
                                }

                                x += stack[args];
                                y += stack[args + 1];
                                AddPoint(x, y, true);

                                args = 0;
                                break;
                            }

                            case Op.HFlex1:
                            {
                                int startY;

                                if (StartPoint(x, y) != 0 || CheckPoints(6) != 0) return error;

                                startY = y;

                                x += stack[args];
                                y += stack[args + 1];
                                AddPoint(x, y, false);

                                x += stack[args + 2];
                                y += stack[args + 3];
                                AddPoint(x, y, false);

                                x += stack[args + 4];
                                AddPoint(x, y, true);

                                x += stack[args + 5];
                                AddPoint(x, y, false);

                                x += stack[args + 6];
                                y += stack[args + 7];
                                AddPoint(x, y, false);

                                x += stack[args + 8];
                                y = startY;
                                AddPoint(x, y, true);

                                args = 0;
                                break;
                            }

                            case Op.HFlex:
                            {
                                int startY;

                                if (StartPoint(x, y) != 0 || CheckPoints(6) != 0) return error;

                                startY = y;

                                x += stack[args];
                                AddPoint(x, y, false);

                                x += stack[args + 1];
                                y += stack[args + 2];
                                AddPoint(x, y, false);

                                x += stack[args + 3];
                                AddPoint(x, y, true);

                                x += stack[args + 4];
                                AddPoint(x, y, false);

                                x += stack[args + 5];
                                y = startY;
                                AddPoint(x, y, false);

                                x += stack[args + 6];
                                AddPoint(x, y, true);

                                args = 0;
                                break;
                            }

                            case Op.Flex1:
                            {
                                int startX, startY;
                                int dx = 0, dy = 0;
                                bool horizontal;
                                int count;
                                int temp;

                                if (StartPoint(x, y) != 0 || CheckPoints(6) != 0) return error;

                                startX = x;
                                startY = y;

                                temp = args;
                                for (count = 5; count > 0; count--)
                                {
                                    dx += stack[temp];
                                    dy += stack[temp + 1];
                                    temp += 2;
                                }

                                if (dx < 0) dx = -dx;
                                if (dy < 0) dy = -dy;

                                horizontal = dx > dy;

                                for (count = 5; count > 0; count--)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, count == 3);
                                    args += 2;
                                }

                                if (horizontal)
                                {
                                    x += stack[args];
                                    y = startY;
                                }
                                else
                                {
                                    x = startX;
                                    y += stack[args];
                                }

                                AddPoint(x, y, true);

                                args = 0;
                                break;
                            }

                            case Op.Flex:
                            {
                                int count;

                                if (StartPoint(x, y) != 0 || CheckPoints(6) != 0) return error;

                                for (count = 6; count > 0; count--)
                                {
                                    x += stack[args];
                                    y += stack[args + 1];
                                    AddPoint(x, y, count == 4 || count == 1);
                                    args += 2;
                                }

                                args = 0;
                                break;
                            }

                            case Op.Seac:
                                error = Seac(stack[args], stack[args + 1], stack[args + 2], stack[args + 3] >> 16,
                                    stack[args + 4] >> 16);

                                _loader.Add();
                                return error;

                            case Op.EndChar:
                                if (numArgs >= 4)
                                {
                                    int glyphWidth = GlyphWidth;

                                    error = Seac(0, At(args - 4), At(args - 3), At(args - 2) >> 16, At(args - 1) >> 16);

                                    GlyphWidth = glyphWidth;
                                }
                                else
                                {
                                    CloseContour();

                                    if (hinter != null)
                                    {
                                        if (hinter.Close((uint)_loader.CurPoints) != 0) return FtErr.Invalid_File_Format;

                                        PshAlgo.Apply(hinter, _loader.CurrentView(), _hintsGlobals, _hintMode);
                                    }

                                    _loader.Add();
                                }
                                return error;

                            case Op.Abs:
                                if (stack[args] < 0) stack[args] = -stack[args];
                                args++;
                                break;

                            case Op.Add:
                                stack[args] += stack[args + 1];
                                args++;
                                break;

                            case Op.Sub:
                                stack[args] -= stack[args + 1];
                                args++;
                                break;

                            case Op.Div:
                                stack[args] = FtCalc.FT_DivFix(stack[args], stack[args + 1]);
                                args++;
                                break;

                            case Op.Neg:
                                stack[args] = -stack[args];
                                args++;
                                break;

                            case Op.Random:
                            {
                                int rand = seed;

                                if (rand >= 0x8000) rand++;

                                stack[args] = rand;

                                seed = FtCalc.FT_MulFix(seed, 0x10000 - seed);
                                if (seed == 0) seed += 0x2873;

                                args++;
                                break;
                            }

                            case Op.Mul:
                                stack[args] = FtCalc.FT_MulFix(stack[args], stack[args + 1]);
                                args++;
                                break;

                            case Op.Sqrt:
                                if (stack[args] > 0)
                                {
                                    int count = 9;
                                    int root = stack[args];
                                    int newRoot;

                                    for (;;)
                                    {
                                        newRoot = (root + FtCalc.FT_DivFix(stack[args], root) + 1) >> 1;

                                        if (newRoot == root || count <= 0) break;
                                        root = newRoot;
                                    }

                                    stack[args] = newRoot;
                                }
                                else
                                {
                                    stack[args] = 0;
                                }
                                args++;
                                break;

                            case Op.Drop:
                                break;

                            case Op.Exch:
                            {
                                int tmp = stack[args];

                                stack[args] = stack[args + 1];
                                stack[args + 1] = tmp;
                                args += 2;
                                break;
                            }

                            case Op.Index:
                            {
                                int idx = stack[args] >> 16;

                                if (idx < 0) idx = 0;
                                else if (idx > numArgs - 2) idx = numArgs - 2;

                                stack[args] = At(args - (idx + 1));
                                args++;
                                break;
                            }

                            case Op.Roll:
                            {
                                int count = stack[args] >> 16;
                                int idx = stack[args + 1] >> 16;

                                if (count <= 0) count = 1;

                                args -= count;
                                if (args < 0) return FtErr.Too_Few_Arguments;

                                if (idx >= 0)
                                {
                                    while (idx > 0)
                                    {
                                        int tmp = stack[args + count - 1];
                                        int i;

                                        for (i = count - 2; i >= 0; i--) stack[args + i + 1] = stack[args + i];

                                        stack[args] = tmp;
                                        idx--;
                                    }
                                }
                                else
                                {
                                    while (idx < 0)
                                    {
                                        int tmp = stack[args];
                                        int i;

                                        for (i = 0; i < count - 1; i++) stack[args + i] = stack[args + i + 1];

                                        stack[args + count - 1] = tmp;
                                        idx++;
                                    }
                                }

                                args += count;
                                break;
                            }

                            case Op.Dup:
                                stack[args + 1] = stack[args];
                                args += 2;
                                break;

                            case Op.Put:
                            {
                                int val = stack[args];
                                int idx = stack[args + 1] >> 16;

                                if (idx >= 0 && idx < MaxTransElements) _buildChar[idx] = val;
                                break;
                            }

                            case Op.Get:
                            {
                                int idx = stack[args] >> 16;
                                int val = 0;

                                if (idx >= 0 && idx < MaxTransElements) val = _buildChar[idx];

                                stack[args] = val;
                                args++;
                                break;
                            }

                            case Op.DotSection:
                                break;

                            case Op.ClosePath:
                                args = 0;
                                break;

                            case Op.Hsbw:
                                GlyphWidth = _nominalWidth + (stack[args + 1] >> 16);

                                LeftBearing.X = stack[args];
                                LeftBearing.Y = 0;

                                x = _posX + stack[args];
                                y = _posY;
                                args = 0;
                                break;

                            case Op.Sbw:
                                GlyphWidth = _nominalWidth + (stack[args + 2] >> 16);

                                LeftBearing.X = stack[args];
                                LeftBearing.Y = stack[args + 1];

                                x = _posX + stack[args];
                                y = _posY + stack[args + 1];
                                args = 0;
                                break;

                            case Op.SetCurrentPoint:
                                x = _posX + stack[args];
                                y = _posY + stack[args + 1];
                                args = 0;
                                break;

                            case Op.CallOtherSubr:
                                args -= 2 + (At(args - 2) >> 16);

                                if (args < 0) return FtErr.Too_Few_Arguments;
                                break;

                            case Op.Pop:
                                args++;
                                break;

                            case Op.And:
                            {
                                bool cond = stack[args] != 0 && stack[args + 1] != 0;

                                stack[args] = cond ? 0x10000 : 0;
                                args++;
                                break;
                            }

                            case Op.Or:
                            {
                                bool cond = stack[args] != 0 || stack[args + 1] != 0;

                                stack[args] = cond ? 0x10000 : 0;
                                args++;
                                break;
                            }

                            case Op.Eq:
                            {
                                bool cond = stack[args] == 0;

                                stack[args] = cond ? 0x10000 : 0;
                                args++;
                                break;
                            }

                            case Op.IfElse:
                            {
                                bool cond = stack[args + 2] <= stack[args + 3];

                                if (!cond) stack[args] = stack[args + 1];
                                args++;
                                break;
                            }

                            case Op.CallSubr:
                            case Op.CallGSubr:
                            {
                                bool local = op == Op.CallSubr;
                                uint idx = (uint)((stack[args] >> 16) + (local ? _localsBias : _globalsBias));
                                int num = local ? _numLocals : _numGlobals;
                                int[] table = local ? _locals : _globals;

                                if (idx >= (uint)num || table == null) return FtErr.Invalid_File_Format;

                                if (zone >= MaxSubrsCalls) return FtErr.Invalid_File_Format;

                                _zoneCursor[zone] = ip;

                                zone++;

                                int zb = table[idx];
                                int zl = table[idx + 1];
                                if (zl > d.Length) zl = d.Length;
                                _zoneBase[zone] = zb;
                                _zoneLimit[zone] = zl;
                                _zoneCursor[zone] = zb;

                                if (zl == zb || zb > zl) return FtErr.Invalid_File_Format;

                                ip = zb;
                                limit = zl;
                                break;
                            }

                            case Op.Return:
                                if (zone <= 0) return FtErr.Invalid_File_Format;

                                zone--;
                                ip = _zoneCursor[zone];
                                limit = _zoneLimit[zone];
                                break;

                            default:
                                return FtErr.Unimplemented_Feature;
                        }

                        _top = args;

                        if (_top >= MaxOperands) return FtErr.Stack_Overflow;
                    }
                }

                return error;
            }
        }

        private void CloseContour()
        {
            _loader.T1CloseContour();
        }
    }
}
