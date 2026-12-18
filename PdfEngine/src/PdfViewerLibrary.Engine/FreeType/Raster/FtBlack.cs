// Ported from FreeType 2.4.3 src/raster/ftraster.c (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The monochrome ("standard", Black) scan-line converter with FreeType's drop-out control.
//
// Memory model: the C code keeps profile records and their x-coordinate lists in one pool of `long` and links the
// records with pointers into that pool. The pool is an int[] here (`long` is 32 bits on Win64) and a profile record
// is represented by a TProfile object looked up by the pool index at which the C record would start. The record
// occupies AlignProfileSize = 13 longs there (sizeof(TProfile) is 48 on Win64), and the pool holds
// (FT_RENDER_POOL_SIZE - sizeof(TWorker) rounded to 8) / sizeof(long) = (16384 - 1136) / 4 = 3812 longs, so overflow
// (and with it band splitting) happens at exactly the same points as in the C build. All arithmetic wraps in 32 bits.
// Left out: the FT_RASTER_OPTION_ANTI_ALIASING code (that option is off in FreeType 2.4.3's ftraster.c as shipped,
// FT_RASTER_FLAG_AA is answered with Cannot_Render_Glyph), the DEBUG_RASTER code, the `_STANDALONE_` code and trace macros.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Raster
{
    /// <summary>The monochrome rasterizer (FT_Raster_Funcs ft_standard_raster, non anti-aliased).</summary>
    public sealed class FtBlackRaster
    {
        private const int PoolSize = 16384;
        private const int WorkerSize = 1136; // sizeof(TWorker) on Win64 (without the anti-aliasing members)
        private const int AlignProfileSize = 13;
        private const int SizeBuffLongs = (PoolSize - ((WorkerSize + 7) & ~7)) / 4;

        private const int FlowUp = 0x8;
        private const int OvershootTop = 0x10;
        private const int OvershootBottom = 0x20;

        private const int Failure = 1;
        private const int Success = 0;

        private enum TStates { Unknown, Ascending, Descending, Flat }

        private sealed class TProfile
        {
            public int X;
            public TProfile Link;
            public int Offset;
            public uint Flags;
            public int Height;
            public int Start;
            public ushort CountL;
            public TProfile Next;
        }

        private struct TPoint { public int X, Y; }

        // ---- worker state (TWorker) ----
        private int precisionBits, precision, precisionHalf, precisionStep, precisionJitter, scaleShift;

        private readonly int[] buf = new int[SizeBuffLongs];
        private readonly TProfile[] profiles = new TProfile[SizeBuffLongs];
        private int top, maxBuff;
        private readonly int sizeBuff = SizeBuffLongs;
        private int error;
        private int numTurns;
        private int arc;
        private int bWidth;
        private int lastX, lastY;
        private int minY, maxY;
        private ushort numProfs;
        private bool fresh, joint;
        private TProfile cProfile, fProfile, gProfile;
        private TStates state;
        private FtBitmap target;
        private FtOutline outline;
        private int traceOfs;
        private short traceIncr;
        private short grayMinX, grayMaxX;
        private bool horizontal; // Proc_Sweep_* set: false = Vertical_*, true = Horizontal_*
        private byte dropOutControl;
        private bool secondPass;
        private readonly TPoint[] arcs = new TPoint[3 * 32 + 1];
        private readonly short[] bandYMin = new short[16], bandYMax = new short[16];
        private int bandTop;

        private FtBlackRaster() { }

        /// <summary>
        /// ft_black_render for a monochrome target: scan-converts <paramref name="outline"/> into the Mono
        /// <paramref name="target"/> (pitch >= 0, y = 0 is the last row). The outline flags select drop-out control
        /// (IgnoreDropouts, SmartDropouts, IncludeStubs), HighPrecision and SinglePass. With FtRasterFlag.Aa the C code
        /// (anti-aliasing option off) returns Cannot_Render_Glyph, as does Direct. Returns 0 or an error code.
        /// </summary>
        public static int Render(FtOutline outline, FtBitmap target, int flags)
        {
            if (outline == null) return FtErr.Invalid_Outline;
            if (outline.NPoints == 0 || outline.NContours <= 0) return FtErr.Ok;
            if (outline.Contours == null || outline.Points == null) return FtErr.Invalid_Outline;
            if (outline.NPoints != outline.Contours[outline.NContours - 1] + 1) return FtErr.Invalid_Outline;

            if ((flags & FtRasterFlag.Direct) != 0) return FtErr.Cannot_Render_Glyph;
            if (target == null) return FtErr.Invalid_Outline;
            if (target.Width == 0 || target.Rows == 0) return FtErr.Ok;
            if (target.Buffer == null) return FtErr.Invalid_Outline;

            var r = new FtBlackRaster { outline = outline, target = target };
            return (flags & FtRasterFlag.Aa) != 0 ? FtErr.Cannot_Render_Glyph : r.RenderGlyph();
        }

        // ---- helpers (macros) ----

        private int Floor(int v) { return v & -precision; }
        private int Ceiling(int v) { return (v + precision - 1) & -precision; }
        private int Trunc(int v) { return v >> precisionBits; }
        private int Frac(int v) { return v & (precision - 1); }
        private int Scaled(int v) { return (v << scaleShift) - precisionHalf; }
        private bool IsBottomOvershoot(int v) { return Ceiling(v) - v >= precisionHalf; }
        private bool IsTopOvershoot(int v) { return v - Floor(v) >= precisionHalf; }

        private TProfile Prof(int index)
        {
            TProfile p = profiles[index];
            if (p == null) profiles[index] = p = new TProfile();
            return p;
        }

        private void SetHighPrecision(bool high)
        {
            if (high)
            {
                precisionBits = 12;
                precisionStep = 256;
                precisionJitter = 50;
            }
            else
            {
                precisionBits = 6;
                precisionStep = 32;
                precisionJitter = 2;
            }
            precision = 1 << precisionBits;
            precisionHalf = precision / 2;
        }

        // ---- profiles ----

        private bool NewProfile(TStates aState, bool overshoot)
        {
            if (fProfile == null)
            {
                cProfile = Prof(top);
                fProfile = cProfile;
                top += AlignProfileSize;
            }

            if (top >= maxBuff)
            {
                error = FtErr.Raster_Overflow;
                return true;
            }

            cProfile.Flags = 0;
            cProfile.Start = 0;
            cProfile.Height = 0;
            cProfile.Offset = top;
            cProfile.Link = null;
            cProfile.Next = null;

            cProfile.Flags = dropOutControl;

            switch (aState)
            {
                case TStates.Ascending:
                    cProfile.Flags |= FlowUp;
                    if (overshoot) cProfile.Flags |= OvershootBottom;
                    break;

                case TStates.Descending:
                    if (overshoot) cProfile.Flags |= OvershootTop;
                    break;

                default:
                    error = FtErr.Invalid_Outline;
                    return true;
            }

            if (gProfile == null) gProfile = cProfile;

            state = aState;
            fresh = true;
            joint = false;

            return false;
        }

        private bool EndProfile(bool overshoot)
        {
            int h = top - cProfile.Offset;

            if (h < 0)
            {
                error = FtErr.Raster_Negative_Height;
                return true;
            }

            if (h > 0)
            {
                TProfile oldProfile;

                cProfile.Height = h;
                if (overshoot)
                {
                    if ((cProfile.Flags & FlowUp) != 0)
                        cProfile.Flags |= OvershootTop;
                    else
                        cProfile.Flags |= OvershootBottom;
                }

                oldProfile = cProfile;
                cProfile = Prof(top);
                top += AlignProfileSize;

                cProfile.Height = 0;
                cProfile.Offset = top;
                oldProfile.Next = cProfile;
                numProfs++;
            }

            if (top >= maxBuff)
            {
                error = FtErr.Raster_Overflow;
                return true;
            }

            joint = false;
            return false;
        }

        private bool InsertYTurn(int y)
        {
            int y2, n;
            int yTurns;

            n = numTurns - 1;
            yTurns = sizeBuff - numTurns;

            // look for first y value that is <= */
            while (n >= 0 && y < buf[yTurns + n]) n--;

            // if it is <, simply insert it, ignore if == */
            if (n >= 0 && y > buf[yTurns + n])
            {
                while (n >= 0)
                {
                    y2 = buf[yTurns + n];
                    buf[yTurns + n] = y;
                    y = y2;
                    n--;
                }
            }

            if (n < 0)
            {
                maxBuff--;
                if (maxBuff <= top)
                {
                    error = FtErr.Raster_Overflow;
                    return true;
                }
                numTurns++;
                buf[sizeBuff - numTurns] = y;
            }

            return false;
        }

        private bool FinalizeProfileTable()
        {
            int bottom, topY;
            ushort n;
            TProfile p;

            n = numProfs;
            p = fProfile;

            if (n > 1 && p != null)
            {
                while (n > 0)
                {
                    if (n > 1)
                        p.Link = Prof(p.Offset + p.Height);
                    else
                        p.Link = null;

                    if ((p.Flags & FlowUp) != 0)
                    {
                        bottom = p.Start;
                        topY = p.Start + p.Height - 1;
                    }
                    else
                    {
                        bottom = p.Start - p.Height + 1;
                        topY = p.Start;
                        p.Start = bottom;
                        p.Offset += p.Height - 1;
                    }

                    if (InsertYTurn(bottom) || InsertYTurn(topY + 1)) return true;

                    p = p.Link;
                    n--;
                }
            }
            else
                fProfile = null;

            return false;
        }

        // ---- curve splitting ----

        private void SplitConic(int b)
        {
            int a, c;

            arcs[b + 4].X = arcs[b + 2].X;
            c = arcs[b + 1].X;
            a = arcs[b + 3].X = (arcs[b + 2].X + c) / 2;
            c = arcs[b + 1].X = (arcs[b + 0].X + c) / 2;
            arcs[b + 2].X = (a + c) / 2;

            arcs[b + 4].Y = arcs[b + 2].Y;
            c = arcs[b + 1].Y;
            a = arcs[b + 3].Y = (arcs[b + 2].Y + c) / 2;
            c = arcs[b + 1].Y = (arcs[b + 0].Y + c) / 2;
            arcs[b + 2].Y = (a + c) / 2;
        }

        private void SplitCubic(int b)
        {
            int a, c, d, e;

            arcs[b + 6].X = arcs[b + 3].X;
            c = arcs[b + 1].X;
            d = arcs[b + 2].X;
            arcs[b + 1].X = a = (arcs[b + 0].X + c + 1) >> 1;
            arcs[b + 5].X = e = (arcs[b + 3].X + d + 1) >> 1;
            c = (c + d + 1) >> 1;
            arcs[b + 2].X = a = (a + c + 1) >> 1;
            arcs[b + 4].X = e = (e + c + 1) >> 1;
            arcs[b + 3].X = (a + e + 1) >> 1;

            arcs[b + 6].Y = arcs[b + 3].Y;
            c = arcs[b + 1].Y;
            d = arcs[b + 2].Y;
            arcs[b + 1].Y = a = (arcs[b + 0].Y + c + 1) >> 1;
            arcs[b + 5].Y = e = (arcs[b + 3].Y + d + 1) >> 1;
            c = (c + d + 1) >> 1;
            arcs[b + 2].Y = a = (a + c + 1) >> 1;
            arcs[b + 4].Y = e = (e + c + 1) >> 1;
            arcs[b + 3].Y = (a + e + 1) >> 1;
        }

        private void Split(int degree, int b)
        {
            if (degree == 2) SplitConic(b); else SplitCubic(b);
        }

        // ---- lines and Beziers ----

        private bool LineUp(int x1, int y1, int x2, int y2, int miny, int maxy)
        {
            int Dx, Dy;
            int e1, e2, f1, f2, size;
            int Ix, Rx, Ax;
            int t;

            Dx = x2 - x1;
            Dy = y2 - y1;

            if (Dy <= 0 || y2 < miny || y1 > maxy) return false;

            if (y1 < miny)
            {
                // Take care: miny-y1 can be a very large value; we use a slow MulDiv function to avoid clipping bugs
                x1 += FtCalc.FT_MulDiv(Dx, miny - y1, Dy);
                e1 = Trunc(miny);
                f1 = 0;
            }
            else
            {
                e1 = Trunc(y1);
                f1 = Frac(y1);
            }

            if (y2 > maxy)
            {
                // x2 += FT_MulDiv( Dx, maxy - y2, Dy );  UNNECESSARY
                e2 = Trunc(maxy);
                f2 = 0;
            }
            else
            {
                e2 = Trunc(y2);
                f2 = Frac(y2);
            }

            if (f1 > 0)
            {
                if (e1 == e2) return false;
                else
                {
                    x1 += Dx * (precision - f1) / Dy;
                    e1 += 1;
                }
            }
            else if (joint)
            {
                top--;
                joint = false;
            }

            joint = f2 == 0;

            if (fresh)
            {
                cProfile.Start = e1;
                fresh = false;
            }

            size = e2 - e1 + 1;
            if (top + size >= maxBuff)
            {
                error = FtErr.Raster_Overflow;
                return true;
            }

            if (Dx > 0)
            {
                Ix = FtCalc.FT_MulDiv(precision, Dx, Dy);
                Rx = (precision * Dx) % Dy;
                Dx = 1;
            }
            else
            {
                Ix = FtCalc.FT_MulDiv(precision, -Dx, Dy) * -1;
                Rx = (precision * -Dx) % Dy;
                Dx = -1;
            }

            Ax = -Dy;
            t = top;

            while (size > 0)
            {
                buf[t++] = x1;

                x1 += Ix;
                Ax += Rx;
                if (Ax >= 0)
                {
                    Ax -= Dy;
                    x1 += Dx;
                }
                size--;
            }

            top = t;
            return false;
        }

        private bool LineDown(int x1, int y1, int x2, int y2, int miny, int maxy)
        {
            bool result, wasFresh;

            wasFresh = fresh;

            result = LineUp(x1, -y1, x2, -y2, -maxy, -miny);

            if (wasFresh && !fresh) cProfile.Start = -cProfile.Start;
            return result;
        }

        private bool BezierUp(int degree, int miny, int maxy)
        {
            int y1, y2, e, e2, e0;
            short f1;
            int a;
            int startArc;
            int t;

            a = arc;

            y1 = arcs[a + degree].Y;
            y2 = arcs[a].Y;
            t = top;

            if (y2 < miny || y1 > maxy) goto Fin;

            e2 = Floor(y2);

            if (e2 > maxy) e2 = maxy;

            e0 = miny;

            if (y1 < miny)
                e = miny;
            else
            {
                e = Ceiling(y1);
                f1 = (short)Frac(y1);
                e0 = e;

                if (f1 == 0)
                {
                    if (joint)
                    {
                        t--;
                        joint = false;
                    }

                    buf[t++] = arcs[a + degree].X;

                    e += precision;
                }
            }

            if (fresh)
            {
                cProfile.Start = Trunc(e0);
                fresh = false;
            }

            if (e2 < e) goto Fin;

            if ((t + Trunc(e2 - e) + 1) >= maxBuff)
            {
                top = t;
                error = FtErr.Raster_Overflow;
                return true;
            }

            startArc = a;

            while (a >= startArc && e <= e2)
            {
                joint = false;

                y2 = arcs[a].Y;

                if (y2 > e)
                {
                    y1 = arcs[a + degree].Y;
                    if (y2 - y1 >= precisionStep)
                    {
                        Split(degree, a);
                        a += degree;
                    }
                    else
                    {
                        buf[t++] = arcs[a + degree].X + (arcs[a].X - arcs[a + degree].X) * (e - y1) / (y2 - y1);
                        a -= degree;
                        e += precision;
                    }
                }
                else
                {
                    if (y2 == e)
                    {
                        joint = true;
                        buf[t++] = arcs[a].X;

                        e += precision;
                    }
                    a -= degree;
                }
            }

        Fin:
            top = t;
            arc -= degree;
            return false;
        }

        private bool BezierDown(int degree, int miny, int maxy)
        {
            int a = arc;
            bool result, wasFresh;

            arcs[a].Y = -arcs[a].Y;
            arcs[a + 1].Y = -arcs[a + 1].Y;
            arcs[a + 2].Y = -arcs[a + 2].Y;
            if (degree > 2) arcs[a + 3].Y = -arcs[a + 3].Y;

            wasFresh = fresh;

            result = BezierUp(degree, -maxy, -miny);

            if (wasFresh && !fresh) cProfile.Start = -cProfile.Start;

            arcs[a].Y = -arcs[a].Y;
            return result;
        }

        // ---- segments ----

        private bool LineTo(int x, int y)
        {
            // First, detect a change of direction
            switch (state)
            {
                case TStates.Unknown:
                    if (y > lastY)
                    {
                        if (NewProfile(TStates.Ascending, IsBottomOvershoot(lastY))) return true;
                    }
                    else
                    {
                        if (y < lastY)
                            if (NewProfile(TStates.Descending, IsTopOvershoot(lastY))) return true;
                    }
                    break;

                case TStates.Ascending:
                    if (y < lastY)
                    {
                        if (EndProfile(IsTopOvershoot(lastY)) || NewProfile(TStates.Descending, IsTopOvershoot(lastY)))
                            return true;
                    }
                    break;

                case TStates.Descending:
                    if (y > lastY)
                    {
                        if (EndProfile(IsBottomOvershoot(lastY)) || NewProfile(TStates.Ascending, IsBottomOvershoot(lastY)))
                            return true;
                    }
                    break;

                default:
                    break;
            }

            // Then compute the lines
            switch (state)
            {
                case TStates.Ascending:
                    if (LineUp(lastX, lastY, x, y, minY, maxY)) return true;
                    break;

                case TStates.Descending:
                    if (LineDown(lastX, lastY, x, y, minY, maxY)) return true;
                    break;

                default:
                    break;
            }

            lastX = x;
            lastY = y;

            return false;
        }

        private bool ConicTo(int cx, int cy, int x, int y)
        {
            int y1, y2, y3, x3 = 0, ymin, ymax;
            TStates stateBez;

            arc = 0;
            arcs[2].X = lastX;
            arcs[2].Y = lastY;
            arcs[1].X = cx;
            arcs[1].Y = cy;
            arcs[0].X = x;
            arcs[0].Y = y;

            y3 = 0;
            do
            {
                y1 = arcs[arc + 2].Y;
                y2 = arcs[arc + 1].Y;
                y3 = arcs[arc].Y;
                x3 = arcs[arc].X;

                // first, categorize the Bezier arc
                if (y1 <= y3)
                {
                    ymin = y1;
                    ymax = y3;
                }
                else
                {
                    ymin = y3;
                    ymax = y1;
                }

                if (y2 < ymin || y2 > ymax)
                {
                    // this arc has no given direction, split it!
                    SplitConic(arc);
                    arc += 2;
                }
                else if (y1 == y3)
                {
                    // this arc is flat, ignore it and pop it from the Bezier stack
                    arc -= 2;
                }
                else
                {
                    // the arc is y-monotonous, either ascending or descending
                    stateBez = y1 < y3 ? TStates.Ascending : TStates.Descending;
                    if (state != stateBez)
                    {
                        bool o = stateBez == TStates.Ascending ? IsBottomOvershoot(y1) : IsTopOvershoot(y1);

                        // finalize current profile if any
                        if (state != TStates.Unknown && EndProfile(o)) return true;

                        // create a new profile
                        if (NewProfile(stateBez, o)) return true;
                    }

                    // now call the appropriate routine
                    if (stateBez == TStates.Ascending)
                    {
                        if (BezierUp(2, minY, maxY)) return true;
                    }
                    else if (BezierDown(2, minY, maxY)) return true;
                }
            } while (arc >= 0);

            lastX = x3;
            lastY = y3;

            return false;
        }

        private bool CubicTo(int cx1, int cy1, int cx2, int cy2, int x, int y)
        {
            int y1, y2, y3, y4, x4 = 0, ymin1, ymax1, ymin2, ymax2;
            TStates stateBez;

            arc = 0;
            arcs[3].X = lastX;
            arcs[3].Y = lastY;
            arcs[2].X = cx1;
            arcs[2].Y = cy1;
            arcs[1].X = cx2;
            arcs[1].Y = cy2;
            arcs[0].X = x;
            arcs[0].Y = y;

            y4 = 0;
            do
            {
                y1 = arcs[arc + 3].Y;
                y2 = arcs[arc + 2].Y;
                y3 = arcs[arc + 1].Y;
                y4 = arcs[arc].Y;
                x4 = arcs[arc].X;

                // first, categorize the Bezier arc
                if (y1 <= y4)
                {
                    ymin1 = y1;
                    ymax1 = y4;
                }
                else
                {
                    ymin1 = y4;
                    ymax1 = y1;
                }

                if (y2 <= y3)
                {
                    ymin2 = y2;
                    ymax2 = y3;
                }
                else
                {
                    ymin2 = y3;
                    ymax2 = y2;
                }

                if (ymin2 < ymin1 || ymax2 > ymax1)
                {
                    // this arc has no given direction, split it!
                    SplitCubic(arc);
                    arc += 3;
                }
                else if (y1 == y4)
                {
                    // this arc is flat, ignore it and pop it from the Bezier stack
                    arc -= 3;
                }
                else
                {
                    // the arc is y-monotonous, either ascending or descending
                    stateBez = (y1 <= y4) ? TStates.Ascending : TStates.Descending;
                    if (state != stateBez)
                    {
                        bool o = stateBez == TStates.Ascending ? IsBottomOvershoot(y1) : IsTopOvershoot(y1);

                        // finalize current profile if any
                        if (state != TStates.Unknown && EndProfile(o)) return true;

                        if (NewProfile(stateBez, o)) return true;
                    }

                    // compute intersections
                    if (stateBez == TStates.Ascending)
                    {
                        if (BezierUp(3, minY, maxY)) return true;
                    }
                    else if (BezierDown(3, minY, maxY)) return true;
                }
            } while (arc >= 0);

            lastX = x4;
            lastY = y4;

            return false;
        }

        private static void Swap(ref int a, ref int b)
        {
            int swap = a;
            a = b;
            b = swap;
        }

        // Decompose_Curve: walks the contour [first, last] of the outline.
        private bool DecomposeCurve(ushort first, ushort last, bool flipped)
        {
            FtVector vLast, vControl, vStart;
            FtVector[] points = outline.Points;
            int point, limit, tags;
            uint tag;

            limit = last;

            vStart.X = Scaled(points[first].X);
            vStart.Y = Scaled(points[first].Y);
            vLast.X = Scaled(points[last].X);
            vLast.Y = Scaled(points[last].Y);

            if (flipped)
            {
                Swap(ref vStart.X, ref vStart.Y);
                Swap(ref vLast.X, ref vLast.Y);
            }

            vControl = vStart;

            point = first;
            tags = first;
            byte[] tagArr = outline.Tags;

            // A contour cannot start with a cubic control point!
            if ((tagArr[tags] & FtConst.CurveTagHasScanmode) != 0)
                dropOutControl = (byte)(tagArr[tags] >> 5);

            tag = (uint)FtConst.CurveTag(tagArr[tags]);

            if (tag == FtConst.CurveTagCubic) goto Invalid_Outline;

            if (tag == FtConst.CurveTagConic)
            {
                // first point is conic control. Yes, this happens.
                if (FtConst.CurveTag(tagArr[last]) == FtConst.CurveTagOn)
                {
                    // start at last point if it is on the curve
                    vStart = vLast;
                    limit--;
                }
                else
                {
                    // if both first and last points are conic, start at their middle and record its position for closure
                    vStart.X = (vStart.X + vLast.X) / 2;
                    vStart.Y = (vStart.Y + vLast.Y) / 2;

                    vLast = vStart;
                }
                point--;
                tags--;
            }

            lastX = vStart.X;
            lastY = vStart.Y;

            while (point < limit)
            {
                point++;
                tags++;

                tag = (uint)FtConst.CurveTag(tagArr[tags]);

                switch (tag)
                {
                    case FtConst.CurveTagOn: // emit a single line_to
                        {
                            int x, y;

                            x = Scaled(points[point].X);
                            y = Scaled(points[point].Y);
                            if (flipped) Swap(ref x, ref y);

                            if (LineTo(x, y)) return true;
                            continue;
                        }

                    case FtConst.CurveTagConic: // consume conic arcs
                        vControl.X = Scaled(points[point].X);
                        vControl.Y = Scaled(points[point].Y);

                        if (flipped) Swap(ref vControl.X, ref vControl.Y);

                    Do_Conic:
                        if (point < limit)
                        {
                            FtVector vMiddle;
                            int x, y;

                            point++;
                            tags++;
                            tag = (uint)FtConst.CurveTag(tagArr[tags]);

                            x = Scaled(points[point].X);
                            y = Scaled(points[point].Y);

                            if (flipped) Swap(ref x, ref y);

                            if (tag == FtConst.CurveTagOn)
                            {
                                if (ConicTo(vControl.X, vControl.Y, x, y)) return true;
                                continue;
                            }

                            if (tag != FtConst.CurveTagConic) goto Invalid_Outline;

                            vMiddle.X = (vControl.X + x) / 2;
                            vMiddle.Y = (vControl.Y + y) / 2;

                            if (ConicTo(vControl.X, vControl.Y, vMiddle.X, vMiddle.Y)) return true;

                            vControl.X = x;
                            vControl.Y = y;

                            goto Do_Conic;
                        }

                        if (ConicTo(vControl.X, vControl.Y, vStart.X, vStart.Y)) return true;

                        goto Close;

                    default: // FT_CURVE_TAG_CUBIC
                        {
                            int x1, y1, x2, y2, x3, y3;

                            if (point + 1 > limit || FtConst.CurveTag(tagArr[tags + 1]) != FtConst.CurveTagCubic)
                                goto Invalid_Outline;

                            point += 2;
                            tags += 2;

                            x1 = Scaled(points[point - 2].X);
                            y1 = Scaled(points[point - 2].Y);
                            x2 = Scaled(points[point - 1].X);
                            y2 = Scaled(points[point - 1].Y);

                            if (flipped)
                            {
                                Swap(ref x1, ref y1);
                                Swap(ref x2, ref y2);
                            }

                            if (point <= limit)
                            {
                                x3 = Scaled(points[point].X);
                                y3 = Scaled(points[point].Y);

                                if (flipped) Swap(ref x3, ref y3);

                                if (CubicTo(x1, y1, x2, y2, x3, y3)) return true;
                                continue;
                            }

                            if (CubicTo(x1, y1, x2, y2, vStart.X, vStart.Y)) return true;
                            goto Close;
                        }
                }
            }

            // close the contour with a line segment
            if (LineTo(vStart.X, vStart.Y)) return true;

        Close:
            return false;

        Invalid_Outline:
            error = FtErr.Invalid_Outline;
            return true;
        }

        private bool ConvertGlyph(bool flipped)
        {
            int i;
            uint start;
            TProfile lastProfile;

            fProfile = null;
            joint = false;
            fresh = false;

            maxBuff = sizeBuff - AlignProfileSize;

            numTurns = 0;

            cProfile = Prof(top);
            cProfile.Offset = top;
            numProfs = 0;

            start = 0;

            for (i = 0; i < outline.NContours; i++)
            {
                bool o;

                state = TStates.Unknown;
                gProfile = null;

                if (DecomposeCurve((ushort)start, (ushort)outline.Contours[i], flipped)) return true;

                start = (uint)(outline.Contours[i] + 1);

                // We must now see whether the extreme arcs join or not
                if (Frac(lastY) == 0 && lastY >= minY && lastY <= maxY)
                    if (gProfile != null && (gProfile.Flags & FlowUp) == (cProfile.Flags & FlowUp))
                        top--;
                // Note that gProfile can be nil if the contour is too small to be drawn

                lastProfile = cProfile;
                if ((cProfile.Flags & FlowUp) != 0)
                    o = IsTopOvershoot(lastY);
                else
                    o = IsBottomOvershoot(lastY);
                if (EndProfile(o)) return true;

                if (gProfile != null) lastProfile.Next = gProfile;
            }

            if (FinalizeProfileTable()) return true;

            return !(top < maxBuff);
        }

        // ---- sweep ----

        private static void InsNew(ref TProfile list, TProfile profile)
        {
            TProfile old = null; // owner of the link slot (null: the list head)
            TProfile current = list;
            int x = profile.X;

            while (current != null)
            {
                if (x < current.X) break;
                old = current;
                current = current.Link;
            }

            profile.Link = current;
            if (old == null) list = profile; else old.Link = profile;
        }

        private static void DelOld(ref TProfile list, TProfile profile)
        {
            TProfile old = null;
            TProfile current = list;

            while (current != null)
            {
                if (current == profile)
                {
                    if (old == null) list = current.Link; else old.Link = current.Link;
                    return;
                }

                old = current;
                current = current.Link;
            }
        }

        private void Sort(ref TProfile list)
        {
            TProfile old, current, next;

            // First, set the new X coordinate of each profile
            current = list;
            while (current != null)
            {
                current.X = buf[current.Offset];
                current.Offset += (current.Flags & FlowUp) != 0 ? 1 : -1;
                current.Height--;
                current = current.Link;
            }

            // Then sort them
            old = null;
            current = list;

            if (current == null) return;

            next = current.Link;

            while (next != null)
            {
                if (current.X <= next.X)
                {
                    old = current;
                    current = current.Link;

                    if (current == null) return;
                }
                else
                {
                    if (old == null) list = next; else old.Link = next;
                    current.Link = next.Link;
                    next.Link = current;

                    old = null;
                    current = list;
                }

                next = current.Link;
            }
        }

        private void SweepInit(ref short min, ref short max)
        {
            if (!horizontal)
            {
                // Vertical_Sweep_Init
                int pitch = target.Pitch;

                traceIncr = (short)-pitch;
                traceOfs = -min * pitch;
                if (pitch > 0) traceOfs += (int)((uint)(target.Rows - 1) * (uint)pitch);

                grayMinX = 0;
                grayMaxX = 0;
            }
        }

        private void SweepStep()
        {
            if (!horizontal) traceOfs += traceIncr;
        }

        private void SweepSpan(short y, int x1, int x2, TProfile left, TProfile right)
        {
            if (!horizontal) VerticalSweepSpan(x1, x2);
            else HorizontalSweepSpan(y, x1, x2);
        }

        private void SweepDrop(short y, int x1, int x2, TProfile left, TProfile right)
        {
            if (!horizontal) VerticalSweepDrop(y, x1, x2, left, right);
            else HorizontalSweepDrop(y, x1, x2, left, right);
        }

        private void VerticalSweepSpan(int x1, int x2)
        {
            int e1, e2;
            int c1, c2;
            byte f1, f2;
            int t;

            byte[] bt = target.Buffer;

            // Drop-out control
            e1 = Trunc(Ceiling(x1));

            if (x2 - x1 - precision <= precisionJitter)
                e2 = e1;
            else
                e2 = Trunc(Floor(x2));

            if (e2 >= 0 && e1 < bWidth)
            {
                if (e1 < 0) e1 = 0;
                if (e2 >= bWidth) e2 = bWidth - 1;

                c1 = (short)(e1 >> 3);
                c2 = (short)(e2 >> 3);

                f1 = (byte)(0xFF >> (e1 & 7));
                f2 = (byte)~(0x7F >> (e2 & 7));

                if (grayMinX > c1) grayMinX = (short)c1;
                if (grayMaxX < c2) grayMaxX = (short)c2;

                t = traceOfs + c1;

                c2 -= c1;

                if (c2 > 0)
                {
                    bt[t] |= f1;

                    // memset() is slower than the following code on many platforms.
                    c2--;
                    while (c2 > 0)
                    {
                        bt[++t] = 0xFF;
                        c2--;
                    }

                    bt[t + 1] |= f2;
                }
                else
                    bt[t] |= (byte)(f1 & f2);
            }
        }

        private void VerticalSweepDrop(short y, int x1, int x2, TProfile left, TProfile right)
        {
            int e1, e2, pxl;
            short c1, f1;
            byte[] bt = target.Buffer;

            // Drop-out control
            e1 = Ceiling(x1);
            e2 = Floor(x2);
            pxl = e1;

            if (e1 > e2)
            {
                int dropOut = (int)(left.Flags & 7);

                if (e1 == e2 + precision)
                {
                    switch (dropOut)
                    {
                        case 0: // simple drop-outs including stubs
                            pxl = e2;
                            break;

                        case 4: // smart drop-outs including stubs
                            pxl = Floor((x1 + x2 - 1) / 2 + precisionHalf);
                            break;

                        case 1: // simple drop-outs excluding stubs
                        case 5: // smart drop-outs excluding stubs
                            // Drop-out Control Rule #4
                            // The spec is not very clear regarding rule #4.  It presents a method that is way too costly to implement while the general
                            // idea seems to get rid of `stubs'.  Here, we only do so for stubs that lie at the very edge of the glyph.
                            if (left.Next == right && left.Height <= 0 && !((left.Flags & OvershootTop) != 0 && x2 - x1 >= precisionHalf))
                                return;

                            if (right.Next == left && left.Start == y && !((left.Flags & OvershootBottom) != 0 && x2 - x1 >= precisionHalf))
                                return;

                            if (dropOut == 1)
                                pxl = e2;
                            else
                                pxl = Floor((x1 + x2 - 1) / 2 + precisionHalf);

                            break;

                        default: // modes 2, 3, 6, 7
                            return; // no drop-out control
                    }

                    // undocumented but confirmed: If the drop-out would result in a pixel outside of the bounding box, use the pixel inside of the bounding box instead
                    e1 = pxl == e1 ? e2 : e1;

                    e1 = Trunc(e1);

                    c1 = (short)(e1 >> 3);
                    f1 = (short)(e1 & 7);

                    if (e1 >= 0 && e1 < bWidth && (bt[traceOfs + c1] & (0x80 >> f1)) != 0)
                        return;
                }
                else
                    return;
            }

            e1 = Trunc(pxl);

            if (e1 >= 0 && e1 < bWidth)
            {
                c1 = (short)(e1 >> 3);
                f1 = (short)(e1 & 7);

                if (grayMinX > c1) grayMinX = c1;
                if (grayMaxX < c1) grayMaxX = c1;

                bt[traceOfs + c1] |= (byte)(0x80 >> f1);
            }
        }

        private void HorizontalSweepSpan(short y, int x1, int x2)
        {
            int e1, e2;

            if (x2 - x1 < precision)
            {
                e1 = Ceiling(x1);
                e2 = Floor(x2);

                if (e1 == e2)
                {
                    int bits = y >> 3;
                    byte f1 = (byte)(0x80 >> (y & 7));

                    e1 = Trunc(e1);

                    if (e1 >= 0 && (uint)e1 < (uint)target.Rows)
                    {
                        int p;

                        p = bits - e1 * target.Pitch;
                        if (target.Pitch > 0) p += (int)((uint)(target.Rows - 1) * (uint)target.Pitch);

                        target.Buffer[p] |= f1;
                    }
                }
            }
        }

        private void HorizontalSweepDrop(short y, int x1, int x2, TProfile left, TProfile right)
        {
            int e1, e2, pxl;
            int bits;
            byte f1;
            byte[] bt = target.Buffer;

            // During the horizontal sweep, we only take care of drop-outs
            e1 = Ceiling(x1);
            e2 = Floor(x2);
            pxl = e1;

            if (e1 > e2)
            {
                int dropOut = (int)(left.Flags & 7);

                if (e1 == e2 + precision)
                {
                    switch (dropOut)
                    {
                        case 0: // simple drop-outs including stubs
                            pxl = e2;
                            break;

                        case 4: // smart drop-outs including stubs
                            pxl = Floor((x1 + x2 - 1) / 2 + precisionHalf);
                            break;

                        case 1: // simple drop-outs excluding stubs
                        case 5: // smart drop-outs excluding stubs
                            // see Vertical_Sweep_Drop for details
                            if (left.Next == right && left.Height <= 0 && !((left.Flags & OvershootTop) != 0 && x2 - x1 >= precisionHalf))
                                return;

                            if (right.Next == left && left.Start == y && !((left.Flags & OvershootBottom) != 0 && x2 - x1 >= precisionHalf))
                                return;

                            if (dropOut == 1)
                                pxl = e2;
                            else
                                pxl = Floor((x1 + x2 - 1) / 2 + precisionHalf);

                            break;

                        default: // modes 2, 3, 6, 7
                            return; // no drop-out control
                    }

                    // undocumented but confirmed: If the drop-out would result in a pixel outside of the bounding box, use the pixel inside of the bounding box instead
                    e1 = pxl == e1 ? e2 : e1;

                    e1 = Trunc(e1);

                    bits = y >> 3;
                    f1 = (byte)(0x80 >> (y & 7));

                    bits -= e1 * target.Pitch;
                    if (target.Pitch > 0) bits += (int)((uint)(target.Rows - 1) * (uint)target.Pitch);

                    if (e1 >= 0 && (uint)e1 < (uint)target.Rows && (bt[bits] & f1) != 0)
                        return;
                }
                else
                    return;
            }

            bits = y >> 3;
            f1 = (byte)(0x80 >> (y & 7));

            e1 = Trunc(pxl);

            if (e1 >= 0 && (uint)e1 < (uint)target.Rows)
            {
                bits -= e1 * target.Pitch;
                if (target.Pitch > 0) bits += (int)((uint)(target.Rows - 1) * (uint)target.Pitch);

                bt[bits] |= f1;
            }
        }

        private bool DrawSweep()
        {
            short y, yChange, yHeight;
            TProfile P, Q, pLeft, pRight;
            short minYs, maxYs, topS, bottomS, dropouts;
            int x1, x2, xs, e1, e2;
            TProfile waiting = null, drawLeft = null, drawRight = null;

            // First, compute min and max Y
            P = fProfile;
            maxYs = (short)Trunc(minY);
            minYs = (short)Trunc(maxY);

            while (P != null)
            {
                Q = P.Link;

                bottomS = (short)P.Start;
                topS = (short)(P.Start + P.Height - 1);

                if (minYs > bottomS) minYs = bottomS;
                if (maxYs < topS) maxYs = topS;

                P.X = 0;
                InsNew(ref waiting, P);

                P = Q;
            }

            // Check the Y-turns
            if (numTurns == 0)
            {
                error = FtErr.Invalid_Outline;
                return true;
            }

            // Now initialize the sweep
            SweepInit(ref minYs, ref maxYs);

            // Then compute the distance of each profile from min_Y
            P = waiting;

            while (P != null)
            {
                P.CountL = (ushort)(P.Start - minYs);
                P = P.Link;
            }

            // Let's go
            y = minYs;
            yHeight = 0;

            if (numTurns > 0 && buf[sizeBuff - numTurns] == minYs) numTurns--;

            while (numTurns > 0)
            {
                // look in the waiting list for new activations
                P = waiting;

                while (P != null)
                {
                    Q = P.Link;
                    P.CountL = (ushort)(P.CountL - yHeight);
                    if (P.CountL == 0)
                    {
                        DelOld(ref waiting, P);

                        if ((P.Flags & FlowUp) != 0)
                            InsNew(ref drawLeft, P);
                        else
                            InsNew(ref drawRight, P);
                    }

                    P = Q;
                }

                // sort the drawing lists
                Sort(ref drawLeft);
                Sort(ref drawRight);

                yChange = (short)buf[sizeBuff - numTurns--];
                yHeight = (short)(yChange - y);

                // now finally render the gray spans
                while (y < yChange)
                {
                    dropouts = 0;

                    pLeft = drawLeft;
                    pRight = drawRight;

                    while (pLeft != null)
                    {
                        x1 = pLeft.X;
                        x2 = pRight.X;

                        if (x1 > x2)
                        {
                            xs = x1;
                            x1 = x2;
                            x2 = xs;
                        }

                        e1 = Floor(x1);
                        e2 = Ceiling(x2);

                        bool skip = false;

                        if (x2 - x1 <= precision && e1 != x1 && e2 != x2)
                        {
                            if (e1 > e2 || e2 == e1 + precision)
                            {
                                int dropOut = (int)(pLeft.Flags & 7);

                                // a drop-out was detected
                                if (dropOut != 2)
                                {
                                    // mark it for later
                                    pLeft.X = x1;
                                    pRight.X = x2;

                                    // we use the high bit of the countL field to mark drop-outs
                                    pLeft.CountL = 1;
                                    dropouts++;
                                }

                                skip = true;
                            }
                        }

                        if (!skip) SweepSpan(y, x1, x2, pLeft, pRight);

                        pLeft = pLeft.Link;
                        pRight = pRight.Link;
                    }

                    // now perform the dropouts _after_ the span drawing -- drop-outs processing is based on the dropout flag
                    if (dropouts > 0)
                    {
                        pLeft = drawLeft;
                        pRight = drawRight;

                        while (pLeft != null)
                        {
                            if (pLeft.CountL != 0)
                            {
                                pLeft.CountL = 0;
                                SweepDrop(y, pLeft.X, pRight.X, pLeft, pRight);
                            }

                            pLeft = pLeft.Link;
                            pRight = pRight.Link;
                        }
                    }

                    SweepStep();

                    y++;

                    if (y < yChange)
                    {
                        Sort(ref drawLeft);
                        Sort(ref drawRight);
                    }
                }

                // now delete the profiles that are done
                P = drawLeft;
                while (P != null)
                {
                    Q = P.Link;
                    if (P.Height == 0) DelOld(ref drawLeft, P);
                    P = Q;
                }

                P = drawRight;
                while (P != null)
                {
                    Q = P.Link;
                    if (P.Height == 0) DelOld(ref drawRight, P);
                    P = Q;
                }
            }

            // for gray-scaling, flush the bitmap scanline cache
            while (y <= maxYs)
            {
                SweepStep();
                y++;
            }

            return false;
        }

        private int RenderSinglePass(bool flipped)
        {
            short i, j, k;

            while (bandTop >= 0)
            {
                maxY = bandYMax[bandTop] * precision;
                minY = bandYMin[bandTop] * precision;

                top = 0; // ras.buff
                error = FtErr.Ok;

                if (ConvertGlyph(flipped))
                {
                    if (error != FtErr.Raster_Overflow) return Failure;

                    error = FtErr.Ok;

                    // sub-banding
                    i = bandYMin[bandTop];
                    j = bandYMax[bandTop];

                    k = (short)((i + j) / 2);

                    if (bandTop >= 7 || k < i)
                    {
                        bandTop = 0;
                        error = FtErr.Invalid_Outline;

                        return error;
                    }

                    bandYMin[bandTop + 1] = k;
                    bandYMax[bandTop + 1] = j;

                    bandYMax[bandTop] = (short)(k - 1);

                    bandTop++;
                }
                else
                {
                    if (fProfile != null)
                        if (DrawSweep()) return error;
                    bandTop--;
                }
            }

            return Success;
        }

        private int RenderGlyph()
        {
            int err;

            SetHighPrecision((outline.Flags & FtConst.OutlineHighPrecision) != 0);
            scaleShift = precisionBits - 6; // precision_shift

            if ((outline.Flags & FtConst.OutlineIgnoreDropouts) != 0)
                dropOutControl = 2;
            else
            {
                if ((outline.Flags & FtConst.OutlineSmartDropouts) != 0)
                    dropOutControl = 4;
                else
                    dropOutControl = 0;

                if ((outline.Flags & FtConst.OutlineIncludeStubs) == 0)
                    dropOutControl += 1;
            }

            secondPass = (outline.Flags & FtConst.OutlineSinglePass) == 0;

            // Vertical Sweep
            horizontal = false;

            bandTop = 0;
            bandYMin[0] = 0;
            bandYMax[0] = (short)(target.Rows - 1);

            bWidth = (ushort)target.Width;

            if ((err = RenderSinglePass(false)) != 0) return err;

            // Horizontal Sweep
            if (secondPass && dropOutControl != 2)
            {
                horizontal = true;

                bandTop = 0;
                bandYMin[0] = 0;
                bandYMax[0] = (short)(target.Width - 1);

                if ((err = RenderSinglePass(true)) != 0) return err;
            }

            return FtErr.Ok;
        }
    }
}
