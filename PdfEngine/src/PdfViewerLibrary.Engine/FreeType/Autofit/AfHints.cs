// Ported from FreeType 2.4.3 src/autofit/afhints.h and afhints.c (FreeType 2.4.3, commit a5a32c15).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// C pointers into the point, segment and edge arrays are represented by indices (-1 = NULL) so that the pointer
// arithmetic and comparisons of the C code carry over unchanged. The arrays are reused from glyph to glyph like the
// buffers of AF_GlyphHintsRec. Left out: the AF_DEBUG dump functions, AF_USE_WARPER's af_glyph_hints_scale_dim
// (the warper is not compiled in 2.4.3), AF_SORT_SEGMENTS (xx-disabled), af_glyph_hints_done (managed memory).
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>AF_PointRec.</summary>
    public sealed class AfPoint
    {
        public int Flags;          // FT_UShort
        public int InDir;          // FT_Char
        public int OutDir;         // FT_Char
        public int Ox, Oy;         // original, scaled position
        public short Fx, Fy;       // original, unscaled position (font units)
        public int X, Y;           // current position
        public int U, V;           // current (x,y) or (y,x) depending on context
        public int Next;           // index of the next point in the contour
        public int Prev;           // index of the previous point in the contour
    }

    /// <summary>AF_SegmentRec.</summary>
    public sealed class AfSegment
    {
        public int Flags;          // FT_Byte
        public int Dir;            // FT_Char
        public short Pos;
        public short MinCoord;
        public short MaxCoord;
        public short Height;
        public int Edge = -1;      // index into AfAxisHints.Edges
        public int EdgeNext = -1;  // index into AfAxisHints.Segments
        public int Link = -1;
        public int Serif = -1;
        public int NumLinked;
        public int Score;
        public int Len;
        public int First = -1;     // point indices
        public int Last = -1;
        public int Contour = -1;   // index into AfGlyphHints.Contours

        /// <summary>segment[0] = seg0 of af_latin_hints_compute_segments (score 32000, normal flags, everything else zero).</summary>
        public void ResetToSeg0()
        {
            Flags = AfConst.EdgeNormal; Dir = 0; Pos = 0; MinCoord = 0; MaxCoord = 0; Height = 0;
            Edge = -1; EdgeNext = -1; Link = -1; Serif = -1; NumLinked = 0; Score = 32000; Len = 0;
            First = -1; Last = -1; Contour = -1;
        }
    }

    /// <summary>AF_EdgeRec.</summary>
    public sealed class AfEdge
    {
        public short Fpos;
        public int Opos;
        public int Pos;
        public int Flags;          // FT_Byte
        public int Dir;            // FT_Char
        public int Scale;
        public AfWidth BlueEdge;   // non-null if this is a blue edge
        public int Link = -1;      // index into AfAxisHints.Edges
        public int Serif = -1;
        public short NumLinked;
        public int Score;
        public int First = -1;     // segment indices
        public int Last = -1;

        public void Zero()
        {
            Fpos = 0; Opos = 0; Pos = 0; Flags = 0; Dir = 0; Scale = 0; BlueEdge = null; Link = -1; Serif = -1;
            NumLinked = 0; Score = 0; First = -1; Last = -1;
        }

        public void CopyFrom(AfEdge o)
        {
            Fpos = o.Fpos; Opos = o.Opos; Pos = o.Pos; Flags = o.Flags; Dir = o.Dir; Scale = o.Scale; BlueEdge = o.BlueEdge;
            Link = o.Link; Serif = o.Serif; NumLinked = o.NumLinked; Score = o.Score; First = o.First; Last = o.Last;
        }
    }

    /// <summary>AF_AxisHintsRec.</summary>
    public sealed class AfAxisHints
    {
        public int NumSegments;
        public AfSegment[] Segments = new AfSegment[0];
        public int NumEdges;
        public AfEdge[] Edges = new AfEdge[0];
        public int MajorDir;

        public int MaxSegments { get { return Segments.Length; } }
        public int MaxEdges { get { return Edges.Length; } }

        /// <summary>af_axis_hints_new_segment: the slot is NOT cleared (the caller overwrites it).</summary>
        public int NewSegment()
        {
            if (NumSegments >= Segments.Length)
            {
                int oldMax = Segments.Length;
                int newMax = unchecked(oldMax + (oldMax >> 2) + 4);
                var n = new AfSegment[newMax];
                Array.Copy(Segments, n, oldMax);
                for (int i = oldMax; i < newMax; i++) n[i] = new AfSegment();
                Segments = n;
            }
            return NumSegments++;
        }

        /// <summary>af_axis_hints_new_edge: inserts a zeroed edge sorted by <paramref name="fpos"/>; returns its index.</summary>
        public int NewEdge(int fpos, int dir)
        {
            if (NumEdges >= Edges.Length)
            {
                int oldMax = Edges.Length;
                int newMax = unchecked(oldMax + (oldMax >> 2) + 4);
                var n = new AfEdge[newMax];
                Array.Copy(Edges, n, oldMax);
                for (int i = oldMax; i < newMax; i++) n[i] = new AfEdge();
                Edges = n;
            }

            AfEdge[] edges = Edges;
            int edge = NumEdges;
            while (edge > 0)
            {
                if (edges[edge - 1].Fpos < fpos) break;

                // we want the edge with same position and minor direction to appear before those in the major one
                if (edges[edge - 1].Fpos == fpos && dir == MajorDir) break;

                edges[edge].CopyFrom(edges[edge - 1]);
                edge--;
            }

            NumEdges++;
            edges[edge].Zero();
            edges[edge].Fpos = unchecked((short)fpos);
            edges[edge].Dir = unchecked((sbyte)dir);
            return edge;
        }
    }

    /// <summary>AF_GlyphHintsRec: the working state of the hinter for one glyph.</summary>
    public sealed class AfGlyphHints
    {
        public int XScale;
        public int XDelta;
        public int YScale;
        public int YDelta;
        public int EdgeDistanceThreshold;

        public int NumPoints;
        public AfPoint[] Points = new AfPoint[0];
        public int NumContours;
        public int[] Contours = new int[0];     // index of the first point of each contour

        public readonly AfAxisHints[] Axis = { new AfAxisHints(), new AfAxisHints() };

        public uint ScalerFlags;
        public uint OtherFlags;
        public AfScriptMetrics Metrics;
        public int XminDelta;
        public int XmaxDelta;

        public bool TestScaler(int f) { return (ScalerFlags & (uint)f) != 0; }
        public bool TestOther(int f) { return (OtherFlags & (uint)f) != 0; }
        public bool DoHorizontal { get { return !TestScaler(AfConst.ScalerFlagNoHorizontal); } }
        public bool DoVertical { get { return !TestScaler(AfConst.ScalerFlagNoVertical); } }
        public bool DoAdvance { get { return !TestScaler(AfConst.ScalerFlagNoAdvance); } }
        public bool DoBlues { get { return true; } }
        public bool DoHorzSnap { get { return TestOther(AfConst.LatinHintsHorzSnap); } }
        public bool DoVertSnap { get { return TestOther(AfConst.LatinHintsVertSnap); } }
        public bool DoStemAdjust { get { return TestOther(AfConst.LatinHintsStemAdjust); } }
        public bool DoMono { get { return TestOther(AfConst.LatinHintsMono); } }

        /// <summary>af_direction_compute: the direction value of a given vector.</summary>
        public static int DirectionCompute(int dx, int dy)
        {
            unchecked
            {
                int ll, ss;       // long and short arm lengths
                int dir;          // candidate direction

                if (dy >= dx)
                {
                    if (dy >= -dx) { dir = AfConst.DirUp; ll = dy; ss = dx; }
                    else { dir = AfConst.DirLeft; ll = -dx; ss = dy; }
                }
                else // dy < dx
                {
                    if (dy >= -dx) { dir = AfConst.DirRight; ll = dx; ss = dy; }
                    else { dir = AfConst.DirDown; ll = dy; ss = dx; }
                }

                ss *= 14;
                if (Math.Abs(ll) <= Math.Abs(ss)) dir = AfConst.DirNone;
                return dir;
            }
        }

        /// <summary>af_glyph_hints_rescale.</summary>
        public void Rescale(AfScriptMetrics metrics)
        {
            Metrics = metrics;
            ScalerFlags = metrics.Scaler.Flags;
        }

        /// <summary>af_glyph_hints_reload: recomputes all points of the hints from the (font unit) outline.</summary>
        public int Reload(FtOutline outline)
        {
            unchecked
            {
                int xScale = XScale, yScale = YScale, xDelta = XDelta, yDelta = YDelta;

                NumPoints = 0;
                NumContours = 0;
                Axis[0].NumSegments = 0;
                Axis[0].NumEdges = 0;
                Axis[1].NumSegments = 0;
                Axis[1].NumEdges = 0;

                // first of all, reallocate the contours array when necessary
                int newMax = outline.NContours;
                if (newMax > Contours.Length)
                {
                    newMax = (newMax + 3) & ~3;
                    var c = new int[newMax];
                    Array.Copy(Contours, c, Contours.Length);
                    Contours = c;
                }

                // then reallocate the points arrays if necessary -- two additional positions are reserved
                newMax = outline.NPoints + 2;
                if (newMax > Points.Length)
                {
                    newMax = (newMax + 2 + 7) & ~7;
                    var p = new AfPoint[newMax];
                    Array.Copy(Points, p, Points.Length);
                    for (int i = Points.Length; i < newMax; i++) p[i] = new AfPoint();
                    Points = p;
                }

                NumPoints = outline.NPoints;
                NumContours = outline.NContours;

                // The outline flags cannot be trusted for the fill direction (broken fonts), so recompute it.
                Axis[AfConst.DimensionHorz].MajorDir = AfConst.DirUp;
                Axis[AfConst.DimensionVert].MajorDir = AfConst.DirLeft;
                if (FtOutlineOps.FT_Outline_Get_Orientation(outline) == FtOrientation.PostScript)
                {
                    Axis[AfConst.DimensionHorz].MajorDir = AfConst.DirDown;
                    Axis[AfConst.DimensionVert].MajorDir = AfConst.DirRight;
                }

                XScale = xScale; YScale = yScale; XDelta = xDelta; YDelta = yDelta;
                XminDelta = 0;
                XmaxDelta = 0;

                AfPoint[] points = Points;
                if (NumPoints == 0) return FtErr.Ok;

                int pointLimit = NumPoints;

                // compute coordinates & Bezier flags, next and prev
                {
                    int end = outline.Contours[0];
                    int prev = end;
                    int contourIndex = 0;

                    for (int point = 0; point < pointLimit; point++)
                    {
                        AfPoint pt = points[point];
                        FtVector vec = outline.Points[point];
                        int tag = outline.Tags[point];

                        pt.Fx = (short)vec.X;
                        pt.Fy = (short)vec.Y;
                        pt.Ox = pt.X = FtCalc.FT_MulFix(vec.X, xScale) + xDelta;
                        pt.Oy = pt.Y = FtCalc.FT_MulFix(vec.Y, yScale) + yDelta;

                        switch (tag & 3)
                        {
                            case FtConst.CurveTagConic: pt.Flags = AfConst.FlagConic; break;
                            case FtConst.CurveTagCubic: pt.Flags = AfConst.FlagCubic; break;
                            default: pt.Flags = 0; break;
                        }

                        pt.Prev = prev;
                        points[prev].Next = point;
                        prev = point;

                        if (point == end)
                        {
                            if (++contourIndex < outline.NContours)
                            {
                                end = outline.Contours[contourIndex];
                                prev = end;
                            }
                        }
                    }
                }

                // set-up the contours array
                {
                    int idx = 0;
                    for (int c = 0; c < NumContours; c++)
                    {
                        Contours[c] = idx;
                        idx = (short)(outline.Contours[c] + 1);
                    }
                }

                // compute directions of in & out vectors
                {
                    int first = 0;
                    int prev;
                    int inX = 0, inY = 0;
                    int inDir = AfConst.DirNone;

                    for (int point = 0; point < pointLimit; point++)
                    {
                        AfPoint pt = points[point];
                        int outX, outY;

                        if (point == first)
                        {
                            prev = pt.Prev;
                            inX = pt.Fx - points[prev].Fx;
                            inY = pt.Fy - points[prev].Fy;
                            inDir = DirectionCompute(inX, inY);
                            first = prev + 1;
                        }

                        pt.InDir = (sbyte)inDir;

                        AfPoint next = points[pt.Next];
                        outX = next.Fx - pt.Fx;
                        outY = next.Fy - pt.Fy;

                        inDir = DirectionCompute(outX, outY);
                        pt.OutDir = (sbyte)inDir;

                        bool weak = false;
                        if ((pt.Flags & (AfConst.FlagConic | AfConst.FlagCubic)) != 0)
                            weak = true;
                        else if (pt.OutDir == pt.InDir)
                        {
                            if (pt.OutDir != AfConst.DirNone) weak = true;
                            else if (FtCalc.ft_corner_is_flat(inX, inY, outX, outY) != 0) weak = true;
                        }
                        else if (pt.InDir == -pt.OutDir)
                            weak = true;

                        if (weak) pt.Flags |= AfConst.FlagWeakInterpolation;

                        inX = outX;
                        inY = outY;
                    }
                }

                return FtErr.Ok;
            }
        }

        /// <summary>af_glyph_hints_save: writes the hinted positions back to the outline.</summary>
        public void Save(FtOutline outline)
        {
            for (int i = 0; i < NumPoints; i++)
            {
                AfPoint point = Points[i];
                outline.Points[i] = new FtVector(point.X, point.Y);
                if ((point.Flags & AfConst.FlagConic) != 0) outline.Tags[i] = FtConst.CurveTagConic;
                else if ((point.Flags & AfConst.FlagCubic) != 0) outline.Tags[i] = FtConst.CurveTagCubic;
                else outline.Tags[i] = FtConst.CurveTagOn;
            }
        }

        /// <summary>af_glyph_hints_align_edge_points.</summary>
        public void AlignEdgePoints(int dim)
        {
            AfAxisHints axis = Axis[dim];
            AfSegment[] segments = axis.Segments;

            for (int s = 0; s < axis.NumSegments; s++)
            {
                AfSegment seg = segments[s];
                if (seg.Edge < 0) continue;
                AfEdge edge = axis.Edges[seg.Edge];

                int point = seg.First;
                int last = seg.Last;
                for (; ; )
                {
                    if (dim == AfConst.DimensionHorz)
                    {
                        Points[point].X = edge.Pos;
                        Points[point].Flags |= AfConst.FlagTouchX;
                    }
                    else
                    {
                        Points[point].Y = edge.Pos;
                        Points[point].Flags |= AfConst.FlagTouchY;
                    }

                    if (point == last) break;
                    point = Points[point].Next;
                }
            }
        }

        /// <summary>af_glyph_hints_align_strong_points: the equivalent of the TrueType IP instruction.</summary>
        public void AlignStrongPoints(int dim)
        {
            unchecked
            {
                AfAxisHints axis = Axis[dim];
                AfEdge[] edges = axis.Edges;
                int numEdges = axis.NumEdges;
                int touchFlag = dim == AfConst.DimensionHorz ? AfConst.FlagTouchX : AfConst.FlagTouchY;

                if (numEdges <= 0) return;

                for (int pi = 0; pi < NumPoints; pi++)
                {
                    AfPoint point = Points[pi];
                    int u, ou, fu;     // point position
                    int delta;

                    if ((point.Flags & touchFlag) != 0) continue;

                    // if this point is candidate to weak interpolation, interpolate it after all strong points
                    if ((point.Flags & AfConst.FlagWeakInterpolation) != 0 && (point.Flags & AfConst.FlagInflection) == 0)
                        continue;

                    if (dim == AfConst.DimensionVert) { u = point.Fy; ou = point.Oy; }
                    else { u = point.Fx; ou = point.Ox; }

                    fu = u;

                    // is the point before the first edge?
                    AfEdge edge = edges[0];
                    delta = edge.Fpos - u;
                    if (delta >= 0)
                    {
                        u = edge.Pos - (edge.Opos - ou);
                        goto Store_Point;
                    }

                    // is the point after the last edge?
                    edge = edges[numEdges - 1];
                    delta = u - edge.Fpos;
                    if (delta >= 0)
                    {
                        u = edge.Pos + (ou - edge.Opos);
                        goto Store_Point;
                    }

                    {
                        int min, max, mid;
                        int fpos;

                        // find enclosing edges
                        min = 0;
                        max = numEdges;

                        // for small edge counts, a linear search is better
                        if (max <= 8)
                        {
                            int nn;
                            for (nn = 0; nn < max; nn++)
                                if (edges[nn].Fpos >= u) break;

                            if (edges[nn].Fpos == u)
                            {
                                u = edges[nn].Pos;
                                goto Store_Point;
                            }
                            min = nn;
                        }
                        else
                        {
                            while (min < max)
                            {
                                mid = (max + min) >> 1;
                                edge = edges[mid];
                                fpos = edge.Fpos;

                                if (u < fpos) max = mid;
                                else if (u > fpos) min = mid + 1;
                                else
                                {
                                    // we are on the edge
                                    u = edge.Pos;
                                    goto Store_Point;
                                }
                            }
                        }

                        {
                            AfEdge before = edges[min - 1];
                            AfEdge after = edges[min];

                            if (before.Scale == 0)
                                before.Scale = FtCalc.FT_DivFix(after.Pos - before.Pos, after.Fpos - before.Fpos);

                            u = before.Pos + FtCalc.FT_MulFix(fu - before.Fpos, before.Scale);
                        }
                    }

                Store_Point:
                    // save the point position
                    if (dim == AfConst.DimensionHorz) point.X = u;
                    else point.Y = u;

                    point.Flags |= touchFlag;
                }
            }
        }

        private void IupShift(int p1, int p2, int refIdx)
        {
            unchecked
            {
                int delta = Points[refIdx].U - Points[refIdx].V;
                if (delta == 0) return;

                for (int p = p1; p < refIdx; p++) Points[p].U = Points[p].V + delta;
                for (int p = refIdx + 1; p <= p2; p++) Points[p].U = Points[p].V + delta;
            }
        }

        private void IupInterp(int p1, int p2, int ref1, int ref2)
        {
            unchecked
            {
                AfPoint r1 = Points[ref1], r2 = Points[ref2];
                int v1 = r1.V;
                int v2 = r2.V;
                int d1 = r1.U - v1;
                int d2 = r2.U - v2;

                if (p1 > p2) return;

                if (v1 == v2)
                {
                    for (int p = p1; p <= p2; p++)
                    {
                        int u = Points[p].V;
                        if (u <= v1) u += d1;
                        else u += d2;
                        Points[p].U = u;
                    }
                    return;
                }

                if (v1 < v2)
                {
                    for (int p = p1; p <= p2; p++)
                    {
                        int u = Points[p].V;
                        if (u <= v1) u += d1;
                        else if (u >= v2) u += d2;
                        else u = r1.U + FtCalc.FT_MulDiv(u - v1, r2.U - r1.U, v2 - v1);
                        Points[p].U = u;
                    }
                }
                else
                {
                    for (int p = p1; p <= p2; p++)
                    {
                        int u = Points[p].V;
                        if (u <= v2) u += d2;
                        else if (u >= v1) u += d1;
                        else u = r1.U + FtCalc.FT_MulDiv(u - v1, r2.U - r1.U, v2 - v1);
                        Points[p].U = u;
                    }
                }
            }
        }

        /// <summary>af_glyph_hints_align_weak_points: the equivalent of the TrueType IUP instruction.</summary>
        public void AlignWeakPoints(int dim)
        {
            int touchFlag;

            // PASS 1: Move segment points to edge positions
            if (dim == AfConst.DimensionHorz)
            {
                touchFlag = AfConst.FlagTouchX;
                for (int i = 0; i < NumPoints; i++) { Points[i].U = Points[i].X; Points[i].V = Points[i].Ox; }
            }
            else
            {
                touchFlag = AfConst.FlagTouchY;
                for (int i = 0; i < NumPoints; i++) { Points[i].U = Points[i].Y; Points[i].V = Points[i].Oy; }
            }

            for (int c = 0; c < NumContours; c++)
            {
                int firstTouched, lastTouched;
                int point = Contours[c];
                int endPoint = Points[point].Prev;
                int firstPoint = point;

                // find first touched point
                for (; ; )
                {
                    if (point > endPoint) goto NextContour;   // no touched point in contour
                    if ((Points[point].Flags & touchFlag) != 0) break;
                    point++;
                }

                firstTouched = point;
                lastTouched = point;

                for (; ; )
                {
                    // skip any touched neighbours
                    while (point < endPoint && (Points[point + 1].Flags & touchFlag) != 0) point++;

                    lastTouched = point;

                    // find the next touched point, if any
                    point++;
                    for (; ; )
                    {
                        if (point > endPoint) goto EndContour;
                        if ((Points[point].Flags & touchFlag) != 0) break;
                        point++;
                    }

                    // interpolate between last_touched and point
                    IupInterp(lastTouched + 1, point - 1, lastTouched, point);
                }

            EndContour:
                // special case: only one point was touched
                if (lastTouched == firstTouched)
                {
                    IupShift(firstPoint, endPoint, firstTouched);
                }
                else // interpolate the last part
                {
                    if (lastTouched < endPoint) IupInterp(lastTouched + 1, endPoint, lastTouched, firstTouched);
                    if (firstTouched > 0) IupInterp(firstPoint, firstTouched - 1, lastTouched, firstTouched);
                }

            NextContour:;
            }

            // now save the interpolated values back to x/y
            if (dim == AfConst.DimensionHorz)
                for (int i = 0; i < NumPoints; i++) Points[i].X = Points[i].U;
            else
                for (int i = 0; i < NumPoints; i++) Points[i].Y = Points[i].U;
        }
    }
}
