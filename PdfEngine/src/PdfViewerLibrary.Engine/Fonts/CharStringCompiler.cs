// Ported from pdf.js src/core/font_renderer.js (getSubroutineBias, compileCharString), PDF.js project, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Type 2 charstring interpreter producing path commands.</summary>
    internal sealed class CharStringCompiler
    {
        /// <summary>JS array semantics for an empty operand stack: pop/shift yield undefined, i.e. NaN in arithmetic.</summary>
        private sealed class OperandStack
        {
            private double[] _items = new double[48];
            private int _head, _count;

            public int Length { get { return _count; } }

            public void Push(double v)
            {
                if (_head + _count == _items.Length)
                {
                    var n = new double[Math.Max(_items.Length, _count * 2)];
                    Array.Copy(_items, _head, n, 0, _count);
                    _items = n;
                    _head = 0;
                }
                _items[_head + _count++] = v;
            }

            public double Pop() { return _count == 0 ? double.NaN : _items[_head + --_count]; }

            public double Shift()
            {
                if (_count == 0) return double.NaN;
                _count--;
                return _items[_head++];
            }

            public void Clear() { _head = 0; _count = 0; }
        }

        private readonly OperandStack _stack = new OperandStack();
        private readonly GlyphCommands _cmds;
        private readonly Type2Compiled _font;
        private readonly int _glyphId;
        private double _x, _y;
        private int _stems;
        private double[] _firstPoint;

        private CharStringCompiler(GlyphCommands cmds, Type2Compiled font, int glyphId)
        {
            _cmds = cmds;
            _font = font;
            _glyphId = glyphId;
        }

        public static int GetSubroutineBias(byte[][] subrs)
        {
            int numSubrs = subrs.Length;
            if (numSubrs >= 33900) return 32768;
            return numSubrs < 1240 ? 107 : 1131;
        }

        public static void Compile(byte[] charStringCode, GlyphCommands cmds, Type2Compiled font, int glyphId)
        {
            new CharStringCompiler(cmds, font, glyphId).Parse(charStringCode);
        }

        private void MoveTo(double x, double y)
        {
            // Close the current subpath in adding a straight line to the first point.
            if (_firstPoint != null) _cmds.Add(GlyphCommandType.LineTo, _firstPoint);
            _firstPoint = new[] { x, y };
            _cmds.Add(GlyphCommandType.MoveTo, new[] { x, y });
        }

        private void LineTo(double x, double y)
        {
            _cmds.Add(GlyphCommandType.LineTo, new[] { x, y });
        }

        private void BezierCurveTo(double x1, double y1, double x2, double y2, double x, double y)
        {
            _cmds.Add(GlyphCommandType.CurveTo, new[] { x1, y1, x2, y2, x, y });
        }

        /// <summary>JS <c>array[n]</c> for a numeric index: null when n is not an in-range integer.</summary>
        private static byte[] Subr(byte[][] subrs, double n)
        {
            if (double.IsNaN(n) || n < 0 || n >= subrs.Length || n != Math.Floor(n)) return null;
            return subrs[(int)n];
        }

        private string StandardEncodingName(double code)
        {
            if (_font.StandardEncoding == null)
                throw new InvalidOperationException("FontRendererFactory.StandardEncodingLookup is not set (needed for seac).");
            if (double.IsNaN(code) || code < 0 || code > 255 || code != Math.Floor(code)) return null;
            return _font.StandardEncoding((int)code);
        }

        /// <summary>lookupCmap(font.cmap, String.fromCharCode(font.glyphNameMap[StandardEncoding[code]])).</summary>
        private int SeacGlyphId(double code)
        {
            if (_font.GlyphNameMap == null)
                throw new InvalidOperationException("FontRendererFactory.GlyphNameToUnicode is not set (needed for seac).");
            string name = StandardEncodingName(code);
            int unicode = name == null ? -1 : _font.GlyphNameMap(name);
            int charCode = unicode < 0 ? 0 : (unicode & 0xffff); // String.fromCharCode(undefined) is "\0"
            return CompiledFont.LookupCmap(_font.Cmap, charCode);
        }

        private void CompileSeacPart(int glyphId)
        {
            byte[] glyph = glyphId < _font.Glyphs.Count ? _font.Glyphs[glyphId] : null;
            if (glyph == null) throw new FormatError("Missing glyph " + glyphId + " referenced by seac.");
            Compile(glyph, _cmds, _font, glyphId);
        }

        private void Parse(byte[] code)
        {
            if (code == null) throw new FormatError("Missing charstring.");
            int i = 0;
            while (i < code.Length)
            {
                bool stackClean = false;
                int v = code[i++];
                double xa, xb, ya, yb, y1, y2, y3, n;
                byte[] subrCode;
                switch (v)
                {
                    case 1: // hstem
                    case 3: // vstem
                    case 18: // hstemhm
                    case 23: // vstemhm
                        _stems += _stack.Length >> 1;
                        stackClean = true;
                        break;
                    case 4: // vmoveto
                        _y += _stack.Pop();
                        MoveTo(_x, _y);
                        stackClean = true;
                        break;
                    case 5: // rlineto
                        while (_stack.Length > 0)
                        {
                            _x += _stack.Shift();
                            _y += _stack.Shift();
                            LineTo(_x, _y);
                        }
                        break;
                    case 6: // hlineto
                        while (_stack.Length > 0)
                        {
                            _x += _stack.Shift();
                            LineTo(_x, _y);
                            if (_stack.Length == 0) break;
                            _y += _stack.Shift();
                            LineTo(_x, _y);
                        }
                        break;
                    case 7: // vlineto
                        while (_stack.Length > 0)
                        {
                            _y += _stack.Shift();
                            LineTo(_x, _y);
                            if (_stack.Length == 0) break;
                            _x += _stack.Shift();
                            LineTo(_x, _y);
                        }
                        break;
                    case 8: // rrcurveto
                        while (_stack.Length > 0)
                        {
                            xa = _x + _stack.Shift();
                            ya = _y + _stack.Shift();
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb + _stack.Shift();
                            _y = yb + _stack.Shift();
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        break;
                    case 10: // callsubr
                        n = _stack.Pop();
                        subrCode = null;
                        if (_font.IsCFFCIDFont)
                        {
                            int fdIndex = _font.FdSelect.GetFDIndex(_glyphId);
                            if (fdIndex >= 0 && fdIndex < _font.FdArray.Count)
                            {
                                byte[][] subrs = _font.FdArray[fdIndex].Subrs;
                                if (subrs != null)
                                {
                                    // Add subroutine bias.
                                    n += GetSubroutineBias(subrs);
                                    subrCode = Subr(subrs, n);
                                }
                            }
                            else
                            {
                                PdfLog.Warn("Invalid fd index for glyph index.");
                            }
                        }
                        else
                        {
                            subrCode = Subr(_font.Subrs, n + _font.SubrsBias);
                        }
                        if (subrCode != null) Parse(subrCode);
                        break;
                    case 11: // return
                        return;
                    case 12:
                        v = i < code.Length ? code[i++] : -1;
                        switch (v)
                        {
                            case 34: // flex
                                xa = _x + _stack.Shift();
                                xb = xa + _stack.Shift();
                                y1 = _y + _stack.Shift();
                                _x = xb + _stack.Shift();
                                BezierCurveTo(xa, _y, xb, y1, _x, y1);
                                xa = _x + _stack.Shift();
                                xb = xa + _stack.Shift();
                                _x = xb + _stack.Shift();
                                BezierCurveTo(xa, y1, xb, _y, _x, _y);
                                break;
                            case 35: // flex
                                xa = _x + _stack.Shift();
                                ya = _y + _stack.Shift();
                                xb = xa + _stack.Shift();
                                yb = ya + _stack.Shift();
                                _x = xb + _stack.Shift();
                                _y = yb + _stack.Shift();
                                BezierCurveTo(xa, ya, xb, yb, _x, _y);
                                xa = _x + _stack.Shift();
                                ya = _y + _stack.Shift();
                                xb = xa + _stack.Shift();
                                yb = ya + _stack.Shift();
                                _x = xb + _stack.Shift();
                                _y = yb + _stack.Shift();
                                BezierCurveTo(xa, ya, xb, yb, _x, _y);
                                _stack.Pop(); // fd
                                break;
                            case 36: // hflex1
                                xa = _x + _stack.Shift();
                                y1 = _y + _stack.Shift();
                                xb = xa + _stack.Shift();
                                y2 = y1 + _stack.Shift();
                                _x = xb + _stack.Shift();
                                BezierCurveTo(xa, y1, xb, y2, _x, y2);
                                xa = _x + _stack.Shift();
                                xb = xa + _stack.Shift();
                                y3 = y2 + _stack.Shift();
                                _x = xb + _stack.Shift();
                                BezierCurveTo(xa, y2, xb, y3, _x, _y);
                                break;
                            case 37: // flex1
                                {
                                    double x0 = _x, y0 = _y;
                                    xa = _x + _stack.Shift();
                                    ya = _y + _stack.Shift();
                                    xb = xa + _stack.Shift();
                                    yb = ya + _stack.Shift();
                                    _x = xb + _stack.Shift();
                                    _y = yb + _stack.Shift();
                                    BezierCurveTo(xa, ya, xb, yb, _x, _y);
                                    xa = _x + _stack.Shift();
                                    ya = _y + _stack.Shift();
                                    xb = xa + _stack.Shift();
                                    yb = ya + _stack.Shift();
                                    _x = xb;
                                    _y = yb;
                                    if (Math.Abs(_x - x0) > Math.Abs(_y - y0)) _x += _stack.Shift();
                                    else _y += _stack.Shift();
                                    BezierCurveTo(xa, ya, xb, yb, _x, _y);
                                    break;
                                }
                            default:
                                throw new FormatError("unknown operator: 12 " + (v < 0 ? "undefined" : v.ToString()));
                        }
                        break;
                    case 14: // endchar
                        if (_stack.Length >= 4)
                        {
                            double achar = _stack.Pop();
                            double bchar = _stack.Pop();
                            _y = _stack.Pop();
                            _x = _stack.Pop();
                            _cmds.Save();
                            _cmds.Translate(_x, _y);
                            CompileSeacPart(SeacGlyphId(achar));
                            _cmds.Restore();
                            CompileSeacPart(SeacGlyphId(bchar));
                        }
                        return;
                    case 19: // hintmask
                    case 20: // cntrmask
                        _stems += _stack.Length >> 1;
                        i += (_stems + 7) >> 3;
                        stackClean = true;
                        break;
                    case 21: // rmoveto
                        _y += _stack.Pop();
                        _x += _stack.Pop();
                        MoveTo(_x, _y);
                        stackClean = true;
                        break;
                    case 22: // hmoveto
                        _x += _stack.Pop();
                        MoveTo(_x, _y);
                        stackClean = true;
                        break;
                    case 24: // rcurveline
                        while (_stack.Length > 2)
                        {
                            xa = _x + _stack.Shift();
                            ya = _y + _stack.Shift();
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb + _stack.Shift();
                            _y = yb + _stack.Shift();
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        _x += _stack.Shift();
                        _y += _stack.Shift();
                        LineTo(_x, _y);
                        break;
                    case 25: // rlinecurve
                        while (_stack.Length > 6)
                        {
                            _x += _stack.Shift();
                            _y += _stack.Shift();
                            LineTo(_x, _y);
                        }
                        xa = _x + _stack.Shift();
                        ya = _y + _stack.Shift();
                        xb = xa + _stack.Shift();
                        yb = ya + _stack.Shift();
                        _x = xb + _stack.Shift();
                        _y = yb + _stack.Shift();
                        BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        break;
                    case 26: // vvcurveto
                        if (_stack.Length % 2 != 0) _x += _stack.Shift();
                        while (_stack.Length > 0)
                        {
                            xa = _x;
                            ya = _y + _stack.Shift();
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb;
                            _y = yb + _stack.Shift();
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        break;
                    case 27: // hhcurveto
                        if (_stack.Length % 2 != 0) _y += _stack.Shift();
                        while (_stack.Length > 0)
                        {
                            xa = _x + _stack.Shift();
                            ya = _y;
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb + _stack.Shift();
                            _y = yb;
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        break;
                    case 28:
                        _stack.Push(FontBytes.I16(code, i));
                        i += 2;
                        break;
                    case 29: // callgsubr
                        n = _stack.Pop() + _font.GsubrsBias;
                        subrCode = Subr(_font.Gsubrs, n);
                        if (subrCode != null) Parse(subrCode);
                        break;
                    case 30: // vhcurveto
                        while (_stack.Length > 0)
                        {
                            xa = _x;
                            ya = _y + _stack.Shift();
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb + _stack.Shift();
                            _y = yb + (_stack.Length == 1 ? _stack.Shift() : 0);
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                            if (_stack.Length == 0) break;

                            xa = _x + _stack.Shift();
                            ya = _y;
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _y = yb + _stack.Shift();
                            _x = xb + (_stack.Length == 1 ? _stack.Shift() : 0);
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        break;
                    case 31: // hvcurveto
                        while (_stack.Length > 0)
                        {
                            xa = _x + _stack.Shift();
                            ya = _y;
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _y = yb + _stack.Shift();
                            _x = xb + (_stack.Length == 1 ? _stack.Shift() : 0);
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                            if (_stack.Length == 0) break;

                            xa = _x;
                            ya = _y + _stack.Shift();
                            xb = xa + _stack.Shift();
                            yb = ya + _stack.Shift();
                            _x = xb + _stack.Shift();
                            _y = yb + (_stack.Length == 1 ? _stack.Shift() : 0);
                            BezierCurveTo(xa, ya, xb, yb, _x, _y);
                        }
                        break;
                    default:
                        if (v < 32) throw new FormatError("unknown operator: " + v);
                        if (v < 247)
                        {
                            _stack.Push(v - 139);
                        }
                        else if (v < 251)
                        {
                            _stack.Push((v - 247) * 256 + FontBytes.Byte(code, i++) + 108);
                        }
                        else if (v < 255)
                        {
                            _stack.Push(-(v - 251) * 256 - FontBytes.Byte(code, i++) - 108);
                        }
                        else
                        {
                            _stack.Push(FontBytes.I32(code, i) / 65536.0);
                            i += 4;
                        }
                        break;
                }
                if (stackClean) _stack.Clear();
            }
        }
    }
}
