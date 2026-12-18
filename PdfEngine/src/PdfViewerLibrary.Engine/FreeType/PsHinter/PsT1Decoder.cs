// Ported from FreeType 2.4.3 src/psaux/t1decode.c (t1_decoder_parse_charstrings, t1operator_seac), the T1 builder of
// src/psaux/psobjs.c and the glyph loading glue of src/type1/t1gload.c (T1_Load_Glyph)
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The Type 1 charstring interpreter that drives the hint recorder and builds the outline in font units.
//
// Differences from the C code: the `random` othersubr (28) uses the fixed seed 0x7384 instead of an address based one
// (the C seed is not reproducible), multiple master operators raise a syntax error (no blend data is loaded), and the
// FT_LOAD_NO_RECURSE sub-glyph path and the metrics-only mode are not provided. A read past the end of a charstring,
// which reads neighbouring memory in C, is reported as a syntax error.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    internal sealed class PsT1Decoder
    {
        private const int MaxSubrsCalls = 16;
        private const int MaxOperands = 256;

        private enum Op
        {
            None = 0, EndChar, Hsbw, Seac, Sbw, ClosePath, HLineTo, HMoveTo, HvCurveTo, RLineTo, RMoveTo, RrCurveTo,
            VhCurveTo, VLineTo, VMoveTo, DotSection, HStem, HStem3, VStem, VStem3, Div, CallOtherSubr, CallSubr, Pop,
            Return, SetCurrentPoint, Unknown15, Max
        }

        private static readonly int[] ArgsCount =
        {
            0, 0, 2, 5, 4, 0, 1, 1, 4, 2, 2, 6, 4, 1, 1, 0, 2, 6, 2, 6, 2, -1, 1, 0, 0, 2, 2
        };

        private sealed class Zone
        {
            public byte[] Base;
            public int Limit;
            public int Cursor;
        }

        private const int ParseStart = 0, ParseHaveWidth = 1, ParseHaveMoveto = 2, ParseHavePath = 3;

        private readonly PsType1Font _font;
        private readonly PsGlyphLoader _loader;
        private readonly PsHints _hinter; // null when not hinting
        private readonly PshGlobals _globals;
        private readonly FtRenderMode _hintMode;

        private readonly int[] _stack = new int[MaxOperands];
        private int _top;
        private readonly Zone[] _zones = new Zone[MaxSubrsCalls + 1];
        private int _flexState;
        private int _numFlexVectors;
        private bool _seac;

        private int _parseState;
        private int _posX, _posY;
        public FtVector LeftBearing;
        public FtVector Advance;
        public bool MetricsOnly;

        public PsT1Decoder(PsType1Font font, PsGlyphLoader loader, PsHints hinter, PshGlobals globals, FtRenderMode hintMode)
        {
            _font = font;
            _loader = loader;
            _hinter = hinter;
            _globals = globals;
            _hintMode = hintMode;
            for (int i = 0; i < _zones.Length; i++) _zones[i] = new Zone();
            _loader.Rewind();
        }

        private int StartPoint(int x, int y)
        {
            int error = FtErr.Invalid_File_Format;

            if (_parseState == ParseHavePath)
            {
                error = FtErr.Ok;
            }
            else
            {
                _parseState = ParseHavePath;
                error = _loader.AddContour();
                if (error == 0) error = AddPoint1(x, y);
            }
            return error;
        }

        private int AddPoint1(int x, int y)
        {
            int error = _loader.CheckPoints(1, 0);
            if (error == 0) _loader.AddPointFixed(x, y, true);
            return error;
        }

        private int CheckPoints(int count)
        {
            return _loader.CheckPoints(count, 0);
        }

        private void AddPoint(int x, int y, bool flag)
        {
            _loader.AddPointFixed(x, y, flag);
        }

        private int LookupGlyphByStdCharCode(int charcode)
        {
            if (charcode < 0 || charcode > 255) return -1;

            string glyphName = Fonts.CffTables.CFFStandardStrings[PsCffTables.StandardEncoding[charcode]];

            for (int n = 0; n < _font.NumGlyphs; n++)
            {
                string name = _font.GlyphNames[n];
                if (name != null && name[0] == glyphName[0] && name == glyphName) return n;
            }
            return -1;
        }

        private int Seac(int asb, int adx, int ady, int bchar, int achar)
        {
            unchecked
            {
                if (_seac) return FtErr.Syntax_Error;

                adx += LeftBearing.X;

                int bcharIndex = LookupGlyphByStdCharCode(bchar);
                int acharIndex = LookupGlyphByStdCharCode(achar);

                if (bcharIndex < 0 || acharIndex < 0) return FtErr.Syntax_Error;

                _loader.Prepare();

                _seac = true;
                int error = ParseGlyph(bcharIndex);
                _seac = false;
                if (error != 0) return error;

                FtVector leftBearing = LeftBearing;
                FtVector advance = Advance;

                LeftBearing.X = 0;
                LeftBearing.Y = 0;

                _posX = adx - asb;
                _posY = ady;

                _seac = true;
                error = ParseGlyph(acharIndex);
                _seac = false;
                if (error != 0) return error;

                LeftBearing = leftBearing;
                Advance = advance;

                _posX = 0;
                _posY = 0;
                return FtErr.Ok;
            }
        }

        /// <summary>T1_Parse_Glyph: runs the charstring of a glyph.</summary>
        public int ParseGlyph(int glyphIndex)
        {
            byte[] cs = _font.CharStrings[glyphIndex];
            if (cs == null) return FtErr.Syntax_Error;
            return ParseCharStrings(cs, cs.Length);
        }

        private int ParseCharStrings(byte[] charstringBase, int charstringLen)
        {
            unchecked
            {
                int zone = 0;
                int x, y, origX;
                int knownOtherSubrResultCnt = 0;
                int unknownOtherSubrResultCnt = 0;
                bool largeInt;
                int seed = 0x7384;
                PsHints hinter = _hinter;

                _top = 0;
                _parseState = ParseStart;

                byte[] cb = charstringBase;
                Zone z = _zones[0];
                z.Base = charstringBase;
                int limit = z.Limit = charstringLen;
                int ip = z.Cursor = 0;

                x = origX = _posX;
                y = _posY;

                if (hinter != null) hinter.T1Open();

                largeInt = false;

                while (ip < limit)
                {
                    int top = _top;
                    Op op = Op.None;
                    int value = 0;

                    switch (cb[ip++])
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
                        case 13: op = Op.Hsbw; break;
                        case 14: op = Op.EndChar; break;
                        case 15: op = Op.Unknown15; break;
                        case 21: op = Op.RMoveTo; break;
                        case 22: op = Op.HMoveTo; break;
                        case 30: op = Op.VhCurveTo; break;
                        case 31: op = Op.HvCurveTo; break;

                        case 12:
                            if (ip >= limit) return FtErr.Syntax_Error;

                            switch (cb[ip++])
                            {
                                case 0: op = Op.DotSection; break;
                                case 1: op = Op.VStem3; break;
                                case 2: op = Op.HStem3; break;
                                case 6: op = Op.Seac; break;
                                case 7: op = Op.Sbw; break;
                                case 12: op = Op.Div; break;
                                case 16: op = Op.CallOtherSubr; break;
                                case 17: op = Op.Pop; break;
                                case 33: op = Op.SetCurrentPoint; break;
                                default: return FtErr.Syntax_Error;
                            }
                            break;

                        case 255:
                            if (ip + 4 > limit) return FtErr.Syntax_Error;

                            value = (int)(((uint)cb[ip] << 24) | ((uint)cb[ip + 1] << 16) | ((uint)cb[ip + 2] << 8) | cb[ip + 3]);
                            ip += 4;

                            if (value > 32000 || value < -32000)
                            {
                                if (largeInt) { /* no `div' after large integer: the previous one is dropped below */ }
                                else largeInt = true;
                            }
                            else
                            {
                                if (!largeInt) value <<= 16;
                            }
                            break;

                        default:
                            if (cb[ip - 1] >= 32)
                            {
                                if (cb[ip - 1] < 247)
                                {
                                    value = cb[ip - 1] - 139;
                                }
                                else
                                {
                                    if (++ip > limit) return FtErr.Syntax_Error;

                                    if (cb[ip - 2] < 251) value = ((cb[ip - 2] - 247) << 8) + cb[ip - 1] + 108;
                                    else value = -(((cb[ip - 2] - 251) << 8) + cb[ip - 1] + 108);
                                }

                                if (!largeInt) value <<= 16;
                            }
                            else
                            {
                                return FtErr.Syntax_Error;
                            }
                            break;
                    }

                    if (unknownOtherSubrResultCnt > 0)
                    {
                        switch (op)
                        {
                            case Op.CallSubr:
                            case Op.Return:
                            case Op.None:
                            case Op.Pop:
                                break;

                            default:
                                unknownOtherSubrResultCnt = 0;
                                break;
                        }
                    }

                    if (largeInt && !(op == Op.None || op == Op.Div)) largeInt = false;

                    if (op == Op.None)
                    {
                        if (top >= MaxOperands) return FtErr.Syntax_Error;

                        _stack[top++] = value;
                        _top = top;
                    }
                    else if (op == Op.CallOtherSubr)
                    {
                        int subrNo, argCnt;

                        if (top < 2) return FtErr.Stack_Underflow;

                        top -= 2;

                        subrNo = _stack[top + 1] >> 16;
                        argCnt = _stack[top] >> 16;

                        if (argCnt > top) return FtErr.Stack_Underflow;

                        top -= argCnt;

                        knownOtherSubrResultCnt = 0;
                        unknownOtherSubrResultCnt = 0;

                        switch (subrNo)
                        {
                            case 1:
                                if (argCnt != 0) return FtErr.Syntax_Error;

                                _flexState = 1;
                                _numFlexVectors = 0;
                                if (StartPoint(x, y) != 0 || CheckPoints(6) != 0) return FtErr.Invalid_File_Format;
                                break;

                            case 2:
                            {
                                if (argCnt != 0) return FtErr.Syntax_Error;

                                int idx = _numFlexVectors++;
                                if (idx > 0 && idx < 7) AddPoint(x, y, idx == 3 || idx == 6);
                            }
                            break;

                            case 0:
                                if (argCnt != 3) return FtErr.Syntax_Error;

                                if (_flexState == 0 || _numFlexVectors != 7) return FtErr.Syntax_Error;

                                _stack[top] = x;
                                _stack[top + 1] = y;
                                knownOtherSubrResultCnt = 2;
                                break;

                            case 3:
                                if (argCnt != 1) return FtErr.Syntax_Error;

                                knownOtherSubrResultCnt = 1;

                                if (hinter != null) hinter.T1Reset((uint)_loader.CurPoints);
                                break;

                            case 12:
                            case 13:
                                top = 0;
                                break;

                            case 14:
                            case 15:
                            case 16:
                            case 17:
                            case 18:
                                // multiple masters: no blend data is loaded
                                return FtErr.Syntax_Error;

                            case 19:
                            case 24:
                            case 25:
                                // need a blend: `arg_cnt != n || blend == NULL' leads to Unexpected_OtherSubr
                                return FtErr.Syntax_Error;

                            case 20:
                                if (argCnt != 2) return FtErr.Syntax_Error;

                                _stack[top] += _stack[top + 1];
                                knownOtherSubrResultCnt = 1;
                                break;

                            case 21:
                                if (argCnt != 2) return FtErr.Syntax_Error;

                                _stack[top] -= _stack[top + 1];
                                knownOtherSubrResultCnt = 1;
                                break;

                            case 22:
                                if (argCnt != 2) return FtErr.Syntax_Error;

                                _stack[top] = FtCalc.FT_MulFix(_stack[top], _stack[top + 1]);
                                knownOtherSubrResultCnt = 1;
                                break;

                            case 23:
                                if (argCnt != 2 || _stack[top + 1] == 0) return FtErr.Syntax_Error;

                                _stack[top] = FtCalc.FT_DivFix(_stack[top], _stack[top + 1]);
                                knownOtherSubrResultCnt = 1;
                                break;

                            case 27:
                                if (argCnt != 4) return FtErr.Syntax_Error;

                                if (_stack[top + 2] > _stack[top + 3]) _stack[top] = _stack[top + 1];

                                knownOtherSubrResultCnt = 1;
                                break;

                            case 28:
                                if (argCnt != 0) return FtErr.Syntax_Error;

                                {
                                    int rand = seed;
                                    if (rand >= 0x8000) rand++;

                                    _stack[top] = rand;

                                    seed = FtCalc.FT_MulFix(seed, 0x10000 - seed);
                                    if (seed == 0) seed += 0x2873;
                                }
                                knownOtherSubrResultCnt = 1;
                                break;

                            default:
                                unknownOtherSubrResultCnt = argCnt;
                                break;
                        }

                        top += knownOtherSubrResultCnt;

                        _top = top;
                    }
                    else
                    {
                        int numArgs = ArgsCount[(int)op];

                        if (top < numArgs) return FtErr.Stack_Underflow;

                        top -= numArgs;

                        switch (op)
                        {
                            case Op.EndChar:
                                _loader.T1CloseContour();

                                if (hinter != null)
                                {
                                    if (hinter.Close((uint)_loader.CurPoints) != 0) return FtErr.Syntax_Error;

                                    PshAlgo.Apply(hinter, _loader.CurrentView(), _globals, _hintMode);
                                }

                                _loader.Add();
                                return FtErr.Ok;

                            case Op.Hsbw:
                                _parseState = ParseHaveWidth;

                                LeftBearing.X += _stack[top];

                                Advance.X = _stack[top + 1];
                                Advance.Y = 0;

                                origX = x = _posX + _stack[top];
                                y = _posY;
                                if (MetricsOnly) return FtErr.Ok;
                                break;

                            case Op.Seac:
                                return Seac(_stack[top], _stack[top + 1], _stack[top + 2], _stack[top + 3] >> 16,
                                    _stack[top + 4] >> 16);

                            case Op.Sbw:
                                _parseState = ParseHaveWidth;

                                LeftBearing.X += _stack[top];
                                LeftBearing.Y += _stack[top + 1];

                                Advance.X = _stack[top + 2];
                                Advance.Y = _stack[top + 3];

                                x = _posX + _stack[top];
                                y = _posY + _stack[top + 1];
                                if (MetricsOnly) return FtErr.Ok;
                                break;

                            case Op.ClosePath:
                                if (_parseState == ParseHavePath || _parseState == ParseHaveMoveto) _loader.T1CloseContour();

                                _parseState = ParseHaveWidth;
                                break;

                            case Op.HLineTo:
                                if (StartPoint(x, y) != 0) return FtErr.Invalid_File_Format;

                                x += _stack[top];
                                if (AddPoint1(x, y) != 0) return FtErr.Invalid_File_Format;
                                break;

                            case Op.HMoveTo:
                                x += _stack[top];
                                if (_flexState == 0)
                                {
                                    if (_parseState == ParseStart) return FtErr.Syntax_Error;
                                    _parseState = ParseHaveMoveto;
                                }
                                break;

                            case Op.HvCurveTo:
                                if (StartPoint(x, y) != 0 || CheckPoints(3) != 0) return FtErr.Invalid_File_Format;

                                x += _stack[top];
                                AddPoint(x, y, false);

                                x += _stack[top + 1];
                                y += _stack[top + 2];
                                AddPoint(x, y, false);

                                y += _stack[top + 3];
                                AddPoint(x, y, true);
                                break;

                            case Op.RLineTo:
                                if (StartPoint(x, y) != 0) return FtErr.Invalid_File_Format;

                                x += _stack[top];
                                y += _stack[top + 1];
                                if (AddPoint1(x, y) != 0) return FtErr.Invalid_File_Format;
                                break;

                            case Op.RMoveTo:
                                x += _stack[top];
                                y += _stack[top + 1];

                                if (_flexState == 0)
                                {
                                    if (_parseState == ParseStart) return FtErr.Syntax_Error;
                                    _parseState = ParseHaveMoveto;
                                }
                                break;

                            case Op.RrCurveTo:
                                if (StartPoint(x, y) != 0 || CheckPoints(3) != 0) return FtErr.Invalid_File_Format;

                                x += _stack[top];
                                y += _stack[top + 1];
                                AddPoint(x, y, false);

                                x += _stack[top + 2];
                                y += _stack[top + 3];
                                AddPoint(x, y, false);

                                x += _stack[top + 4];
                                y += _stack[top + 5];
                                AddPoint(x, y, true);
                                break;

                            case Op.VhCurveTo:
                                if (StartPoint(x, y) != 0 || CheckPoints(3) != 0) return FtErr.Invalid_File_Format;

                                y += _stack[top];
                                AddPoint(x, y, false);

                                x += _stack[top + 1];
                                y += _stack[top + 2];
                                AddPoint(x, y, false);

                                x += _stack[top + 3];
                                AddPoint(x, y, true);
                                break;

                            case Op.VLineTo:
                                if (StartPoint(x, y) != 0) return FtErr.Invalid_File_Format;

                                y += _stack[top];
                                if (AddPoint1(x, y) != 0) return FtErr.Invalid_File_Format;
                                break;

                            case Op.VMoveTo:
                                y += _stack[top];

                                if (_flexState == 0)
                                {
                                    if (_parseState == ParseStart) return FtErr.Syntax_Error;
                                    _parseState = ParseHaveMoveto;
                                }
                                break;

                            case Op.Div:
                                _stack[top] = FtCalc.FT_DivFix(_stack[top], _stack[top + 1]);
                                ++top;

                                largeInt = false;
                                break;

                            case Op.CallSubr:
                            {
                                int idx = _stack[top] >> 16;

                                if (idx < 0 || idx >= _font.NumSubrs) return FtErr.Syntax_Error;

                                if (zone >= MaxSubrsCalls) return FtErr.Syntax_Error;

                                _zones[zone].Cursor = ip;

                                zone++;

                                Zone nz = _zones[zone];
                                nz.Base = _font.Subrs[idx];
                                if (nz.Base == null) return FtErr.Syntax_Error;
                                nz.Limit = nz.Base.Length;
                                nz.Cursor = 0;

                                cb = nz.Base;
                                ip = 0;
                                limit = nz.Limit;
                                break;
                            }

                            case Op.Pop:
                                if (knownOtherSubrResultCnt > 0)
                                {
                                    knownOtherSubrResultCnt--;
                                    break;
                                }

                                if (unknownOtherSubrResultCnt == 0) return FtErr.Syntax_Error;

                                unknownOtherSubrResultCnt--;
                                top++;
                                break;

                            case Op.Return:
                                if (zone <= 0) return FtErr.Syntax_Error;

                                zone--;
                                ip = _zones[zone].Cursor;
                                limit = _zones[zone].Limit;
                                cb = _zones[zone].Base;
                                break;

                            case Op.DotSection:
                                break;

                            case Op.HStem:
                                if (hinter != null) hinter.T1Stem(1, _stack, top);
                                break;

                            case Op.HStem3:
                                if (hinter != null) hinter.T1Stem3(1, _stack, top);
                                break;

                            case Op.VStem:
                                if (hinter != null)
                                {
                                    _stack[top] += origX;
                                    hinter.T1Stem(0, _stack, top);
                                }
                                break;

                            case Op.VStem3:
                                if (hinter != null)
                                {
                                    int dx = origX;

                                    _stack[top] += dx;
                                    _stack[top + 2] += dx;
                                    _stack[top + 4] += dx;
                                    hinter.T1Stem3(0, _stack, top);
                                }
                                break;

                            case Op.SetCurrentPoint:
                                x = _stack[top];
                                y = _stack[top + 1];
                                _flexState = 0;
                                break;

                            case Op.Unknown15:
                                break;

                            default:
                                return FtErr.Syntax_Error;
                        }

                        _top = top;
                    }
                }

                // Fail: the loop ended without endchar (error is Ok in C)
                return FtErr.Ok;
            }
        }
    }
}
