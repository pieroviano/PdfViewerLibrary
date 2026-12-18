// Unscaled, unhinted TrueType outlines as FreeType 2.4.3 hands them to the auto-fitter (FT_LOAD_NO_SCALE, composites
// flattened): TT_Load_Simple_Glyph, TT_Load_Composite_Glyph and TT_Process_Composite_Component of src/truetype/ttgload.c
// (commit a5a32c15), default ftoption.h (TT_CONFIG_OPTION_COMPONENT_OFFSET_SCALED off, no bytecode: the glyphs are not hinted).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The engine's glyph compiler (pdf.js port) turns TrueType glyphs into path commands and loses the implied on-curve
// points, so its outlines cannot be bit-identical to FreeType's. This loader reads the glyf data directly instead.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    internal sealed class TtGlyfLoader
    {
        private const int OnCurve = 1, XShort = 2, YShort = 4, Repeat = 8, XSame = 16, YSame = 32;
        private const int ArgsAreWords = 0x1, ArgsAreXyValues = 0x2, HaveScale = 0x8, MoreComponents = 0x20, HaveXyScale = 0x40,
                          Have2x2 = 0x80, ScaledComponentOffset = 0x800;

        private readonly byte[] _d;
        private readonly int _glyf, _glyfLength, _loca, _locaLength;
        private readonly bool _longLoca;
        private readonly int _numGlyphs;
        private readonly int _maxComponentDepth;
        private const int MaxPoints = 0xFFFF;

        public TtGlyfLoader(byte[] data, int glyf, int glyfLength, int loca, int locaLength, bool longLoca, int numGlyphs, int maxComponentDepth)
        {
            _maxComponentDepth = maxComponentDepth > 100 ? 100 : maxComponentDepth;
            _d = data; _glyf = glyf; _glyfLength = glyfLength; _loca = loca; _locaLength = locaLength; _longLoca = longLoca; _numGlyphs = numGlyphs;
        }

        private sealed class Pts
        {
            public readonly List<FtVector> P = new List<FtVector>();
            public readonly List<byte> T = new List<byte>();
            public readonly List<short> C = new List<short>();
        }

        private int S16(int o) { return (short)((_d[o] << 8) | _d[o + 1]); }
        private int U16(int o) { return (_d[o] << 8) | _d[o + 1]; }

        /// <summary>Offset and length of the glyph's data; false when the loca entry is invalid. A zero length is an empty glyph.</summary>
        private bool Locate(int gid, out int pos, out int len)
        {
            pos = 0; len = 0;
            if (gid < 0 || gid >= _numGlyphs) return false;
            long p1, p2;
            if (_longLoca)
            {
                if (4 * (gid + 1) + 4 > _locaLength) return false;
                int o = _loca + 4 * gid;
                p1 = ((long)U16(o) << 16) | (uint)U16(o + 2);
                p2 = ((long)U16(o + 4) << 16) | (uint)U16(o + 6);
            }
            else
            {
                if (2 * (gid + 1) + 2 > _locaLength) return false;
                int o = _loca + 2 * gid;
                p1 = 2L * U16(o);
                p2 = 2L * U16(o + 2);
            }
            if (p1 > _glyfLength) return false;
            if (p2 > _glyfLength || p2 < p1) p2 = _glyfLength;
            pos = _glyf + (int)p1;
            len = (int)(p2 - p1);
            return true;
        }

        /// <summary>The header bounding box (xMin, yMax) used by FreeType for the horizontal bearings.</summary>
        public bool TryHeader(int gid, out int xMin, out int yMax)
        {
            xMin = 0; yMax = 0;
            int pos, len;
            if (!Locate(gid, out pos, out len)) return false;
            if (len == 0) return true;
            if (len < 10) return false;
            xMin = S16(pos + 2);
            yMax = S16(pos + 8);
            return true;
        }

        public bool Load(int gid, out FtOutline outline)
        {
            outline = null;
            var pts = new Pts();
            if (!LoadInto(gid, pts, 0)) return false;
            var o = new FtOutline();
            o.NPoints = pts.P.Count;
            o.NContours = pts.C.Count;
            o.Points = pts.P.ToArray();
            o.Tags = pts.T.ToArray();
            o.Contours = pts.C.ToArray();
            outline = o;
            return true;
        }

        private bool LoadInto(int gid, Pts dst, int depth)
        {
            unchecked
            {
                // ttgload.c load_truetype_glyph: Invalid_Composite; the point total is capped against hostile nesting
                if (depth > 1 && depth > _maxComponentDepth) return false;
                int pos, len;
                if (!Locate(gid, out pos, out len)) return false;
                if (len == 0) return true;                 // an empty glyph
                if (len < 10) return false;
                int nContours = S16(pos);
                int p = pos + 10, limit = pos + len;

                if (nContours >= 0) return Simple(nContours, p, limit, dst);
                if (nContours != -1) return false;

                // composite
                int startPoint = dst.P.Count;
                int startContour = dst.C.Count;
                int flags;
                do
                {
                    if (p + 4 > limit) return false;
                    flags = U16(p);
                    int index = U16(p + 2);
                    p += 4;
                    int count = 2;
                    if ((flags & ArgsAreWords) != 0) count += 2;
                    if ((flags & HaveScale) != 0) count += 2;
                    else if ((flags & HaveXyScale) != 0) count += 4;
                    else if ((flags & Have2x2) != 0) count += 8;
                    if (p + count > limit) return false;

                    int arg1, arg2;
                    if ((flags & ArgsAreWords) != 0) { arg1 = S16(p); arg2 = S16(p + 2); p += 4; }
                    else { arg1 = (sbyte)_d[p]; arg2 = (sbyte)_d[p + 1]; p += 2; }

                    int xx = 0x10000, yy = 0x10000, xy = 0, yx = 0;
                    if ((flags & HaveScale) != 0) { xx = S16(p) << 2; yy = xx; p += 2; }
                    else if ((flags & HaveXyScale) != 0) { xx = S16(p) << 2; yy = S16(p + 2) << 2; p += 4; }
                    else if ((flags & Have2x2) != 0) { xx = S16(p) << 2; yx = S16(p + 2) << 2; xy = S16(p + 4) << 2; yy = S16(p + 6) << 2; p += 8; }

                    // load the component after the points loaded so far
                    int numBase = dst.P.Count;
                    var comp = new Pts();
                    if (!LoadInto(index, comp, depth + 1)) return false;
                    foreach (short c in comp.C) dst.C.Add((short)(c + numBase));
                    dst.P.AddRange(comp.P);
                    dst.T.AddRange(comp.T);
                    if (dst.P.Count > MaxPoints) return false;
                    int numPoints = dst.P.Count;

                    // TT_Process_Composite_Component
                    bool haveScale = (flags & (HaveScale | HaveXyScale | Have2x2)) != 0;
                    var matrix = new FtMatrix(xx, xy, yx, yy);
                    if (haveScale)
                    {
                        for (int i = numBase; i < numPoints; i++)
                        {
                            FtVector v = dst.P[i];
                            FtCalc.FT_Vector_Transform(ref v, ref matrix);
                            dst.P[i] = v;
                        }
                    }

                    int x, y;
                    if ((flags & ArgsAreXyValues) == 0)
                    {
                        int k = (int)((uint)arg1 + (uint)startPoint);
                        int l = (int)((uint)arg2 + (uint)numBase);
                        if (k >= numBase || l >= numPoints || k < 0 || l < 0) return false;
                        x = dst.P[k].X - dst.P[l].X;
                        y = dst.P[k].Y - dst.P[l].Y;
                    }
                    else
                    {
                        x = arg1; y = arg2;
                        if (x == 0 && y == 0) continue;
                        if (haveScale && (flags & ScaledComponentOffset) != 0)
                        {
                            int macX = FtCalc.FT_SqrtFixed(FtCalc.FT_MulFix(xx, xx) + FtCalc.FT_MulFix(xy, xy));
                            int macY = FtCalc.FT_SqrtFixed(FtCalc.FT_MulFix(yy, yy) + FtCalc.FT_MulFix(yx, yx));
                            x = FtCalc.FT_MulFix(x, macX);
                            y = FtCalc.FT_MulFix(y, macY);
                        }
                    }
                    if (x != 0 || y != 0)
                    {
                        for (int i = numBase; i < numPoints; i++) dst.P[i] = new FtVector(dst.P[i].X + x, dst.P[i].Y + y);
                    }
                } while ((flags & MoreComponents) != 0);
                return true;
            }
        }

        private bool Simple(int nContours, int p, int limit, Pts dst)
        {
            unchecked
            {
                if (nContours >= 0xFFF || p + (nContours + 1) * 2 > limit) return false;
                int baseIndex = dst.P.Count;
                if (baseIndex + nContours > MaxPoints) return false;
                int prev = -1;
                var ends = new int[nContours];
                for (int i = 0; i < nContours; i++)
                {
                    int e = U16(p);
                    p += 2;
                    if (e <= prev && i > 0) return false;      // contour ends must increase (Invalid_Table)
                    if (i > 0 && e < prev) return false;
                    ends[i] = e;
                    prev = e;
                }
                int nPoints = nContours > 0 ? ends[nContours - 1] + 1 : 0;
                if (nContours > 0 && ends[0] < 0) return false;

                // skip the instructions
                if (p + 2 > limit) return false;
                int nIns = U16(p);
                p += 2;
                if (p + nIns > limit) return false;
                p += nIns;

                if (baseIndex + nPoints > MaxPoints) return false;
                var flags = new byte[nPoints];
                for (int i = 0; i < nPoints;)
                {
                    if (p >= limit) return false;
                    byte c = _d[p++];
                    flags[i++] = c;
                    if ((c & Repeat) != 0)
                    {
                        if (p >= limit) return false;
                        int count = _d[p++];
                        if (i + count > nPoints) return false;
                        while (count-- > 0) flags[i++] = c;
                    }
                }

                var xs = new int[nPoints];
                int x = 0;
                for (int i = 0; i < nPoints; i++)
                {
                    int f = flags[i], y = 0;
                    if ((f & XShort) != 0)
                    {
                        if (p + 1 > limit) return false;
                        y = _d[p++];
                        if ((f & XSame) == 0) y = -y;
                    }
                    else if ((f & XSame) == 0)
                    {
                        if (p + 2 > limit) return false;
                        y = S16(p);
                        p += 2;
                    }
                    x += y;
                    xs[i] = x;
                }
                int yy = 0;
                for (int i = 0; i < nPoints; i++)
                {
                    int f = flags[i], d = 0;
                    if ((f & YShort) != 0)
                    {
                        if (p + 1 > limit) return false;
                        d = _d[p++];
                        if ((f & YSame) == 0) d = -d;
                    }
                    else if ((f & YSame) == 0)
                    {
                        if (p + 2 > limit) return false;
                        d = S16(p);
                        p += 2;
                    }
                    yy += d;
                    dst.P.Add(new FtVector(xs[i], yy));
                    dst.T.Add((byte)(f & OnCurve));
                }
                for (int i = 0; i < nContours; i++) dst.C.Add((short)(ends[i] + baseIndex));
                return true;
            }
        }
    }
}
