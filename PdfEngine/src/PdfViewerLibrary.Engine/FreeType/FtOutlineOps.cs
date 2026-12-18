// Ported from FreeType 2.4.3 src/base/ftoutln.c and src/base/ftbbox.c (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Left out: FT_Outline_Render / FT_Outline_Get_Bitmap (they need the renderer list; the rasterizer ports provide
// their own entry points), FT_Outline_Done (managed memory), and the `#if 0` code of ftoutln.c.
// Pointer arithmetic of the C code is expressed with array indices; all arithmetic is unchecked and 32-bit.
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    public static class FtOutlineOps
    {
        /// <summary>FT_Outline_Decompose: walks the contours and emits move/line/conic/cubic segments.</summary>
        public static int FT_Outline_Decompose(FtOutline outline, IFtOutlineFuncs funcs)
        {
            unchecked
            {
                if (outline == null || funcs == null) return FtErr.Invalid_Argument;

                int shift = funcs.Shift;
                int delta = funcs.Delta;
                FtVector[] pts = outline.Points;
                byte[] tagsArr = outline.Tags;
                int first = 0;
                int error;

                for (int n = 0; n < outline.NContours; n++)
                {
                    int last = outline.Contours[n];
                    if (last < 0) return FtErr.Invalid_Outline;

                    int limit = last;
                    FtVector vStart = pts[first];
                    vStart.X = (vStart.X << shift) - delta;
                    vStart.Y = (vStart.Y << shift) - delta;

                    FtVector vLast = pts[last];
                    vLast.X = (vLast.X << shift) - delta;
                    vLast.Y = (vLast.Y << shift) - delta;

                    FtVector vControl = vStart;
                    int point = first;
                    int tags = first;
                    int tag = FtConst.CurveTag(tagsArr[tags]);

                    // A contour cannot start with a cubic control point.
                    if (tag == FtConst.CurveTagCubic) return FtErr.Invalid_Outline;

                    if (tag == FtConst.CurveTagConic)
                    {
                        // First point is a conic control.
                        if (FtConst.CurveTag(tagsArr[last]) == FtConst.CurveTagOn)
                        {
                            vStart = vLast;
                            limit--;
                        }
                        else
                        {
                            vStart.X = (vStart.X + vLast.X) / 2;
                            vStart.Y = (vStart.Y + vLast.Y) / 2;
                            vLast = vStart;
                        }
                        point--;
                        tags--;
                    }

                    error = funcs.MoveTo(ref vStart);
                    if (error != 0) return error;

                    bool closed = false; // true once a segment ended the contour itself (goto Close)
                    while (point < limit)
                    {
                        point++;
                        tags++;
                        tag = FtConst.CurveTag(tagsArr[tags]);

                        if (tag == FtConst.CurveTagOn)
                        {
                            var vec = new FtVector((pts[point].X << shift) - delta, (pts[point].Y << shift) - delta);
                            error = funcs.LineTo(ref vec);
                            if (error != 0) return error;
                            continue;
                        }

                        if (tag == FtConst.CurveTagConic)
                        {
                            vControl.X = (pts[point].X << shift) - delta;
                            vControl.Y = (pts[point].Y << shift) - delta;

                            bool done = false;
                            while (true) // Do_Conic
                            {
                                if (point < limit)
                                {
                                    point++;
                                    tags++;
                                    tag = FtConst.CurveTag(tagsArr[tags]);

                                    var vec = new FtVector((pts[point].X << shift) - delta, (pts[point].Y << shift) - delta);

                                    if (tag == FtConst.CurveTagOn)
                                    {
                                        error = funcs.ConicTo(ref vControl, ref vec);
                                        if (error != 0) return error;
                                        break; // continue the outer loop
                                    }

                                    if (tag != FtConst.CurveTagConic) return FtErr.Invalid_Outline;

                                    var vMiddle = new FtVector((vControl.X + vec.X) / 2, (vControl.Y + vec.Y) / 2);
                                    error = funcs.ConicTo(ref vControl, ref vMiddle);
                                    if (error != 0) return error;
                                    vControl = vec;
                                    continue;
                                }

                                error = funcs.ConicTo(ref vControl, ref vStart);
                                done = true;
                                break;
                            }
                            if (done)
                            {
                                if (error != 0) return error;
                                closed = true;
                                break;
                            }
                            continue;
                        }

                        // FT_CURVE_TAG_CUBIC
                        {
                            if (point + 1 > limit || FtConst.CurveTag(tagsArr[tags + 1]) != FtConst.CurveTagCubic)
                                return FtErr.Invalid_Outline;

                            point += 2;
                            tags += 2;

                            var vec1 = new FtVector((pts[point - 2].X << shift) - delta, (pts[point - 2].Y << shift) - delta);
                            var vec2 = new FtVector((pts[point - 1].X << shift) - delta, (pts[point - 1].Y << shift) - delta);

                            if (point <= limit)
                            {
                                var vec = new FtVector((pts[point].X << shift) - delta, (pts[point].Y << shift) - delta);
                                error = funcs.CubicTo(ref vec1, ref vec2, ref vec);
                                if (error != 0) return error;
                                continue;
                            }

                            error = funcs.CubicTo(ref vec1, ref vec2, ref vStart);
                            if (error != 0) return error;
                            closed = true;
                            break;
                        }
                    }

                    if (!closed)
                    {
                        // Close the contour with a line segment.
                        error = funcs.LineTo(ref vStart);
                        if (error != 0) return error;
                    }

                    first = last + 1;
                }
                return FtErr.Ok;
            }
        }

        /// <summary>FT_Outline_Get_CBox: control box of all points.</summary>
        public static void FT_Outline_Get_CBox(FtOutline outline, out FtBBox cbox)
        {
            cbox = new FtBBox();
            if (outline == null) return;

            int xMin, yMin, xMax, yMax;
            if (outline.NPoints == 0)
            {
                xMin = yMin = xMax = yMax = 0;
            }
            else
            {
                FtVector[] p = outline.Points;
                xMin = xMax = p[0].X;
                yMin = yMax = p[0].Y;
                for (int i = 1; i < outline.NPoints; i++)
                {
                    int x = p[i].X, y = p[i].Y;
                    if (x < xMin) xMin = x;
                    if (x > xMax) xMax = x;
                    if (y < yMin) yMin = y;
                    if (y > yMax) yMax = y;
                }
            }
            cbox.XMin = xMin; cbox.XMax = xMax;
            cbox.YMin = yMin; cbox.YMax = yMax;
        }

        /// <summary>FT_Outline_Translate.</summary>
        public static void FT_Outline_Translate(FtOutline outline, int xOffset, int yOffset)
        {
            if (outline == null) return;
            unchecked
            {
                FtVector[] p = outline.Points;
                for (int n = 0; n < outline.NPoints; n++)
                {
                    p[n].X += xOffset;
                    p[n].Y += yOffset;
                }
            }
        }

        /// <summary>FT_Outline_Reverse: reverses every contour and toggles FT_OUTLINE_REVERSE_FILL.</summary>
        public static void FT_Outline_Reverse(FtOutline outline)
        {
            if (outline == null) return;
            int first = 0;
            for (int n = 0; n < outline.NContours; n++)
            {
                int last = outline.Contours[n];

                for (int p = first, q = last; p < q; p++, q--)
                {
                    FtVector sw = outline.Points[p];
                    outline.Points[p] = outline.Points[q];
                    outline.Points[q] = sw;
                }
                for (int p = first, q = last; p < q; p++, q--)
                {
                    byte sw = outline.Tags[p];
                    outline.Tags[p] = outline.Tags[q];
                    outline.Tags[q] = sw;
                }
                first = last + 1;
            }
            outline.Flags ^= FtConst.OutlineReverseFill;
        }

        /// <summary>FT_Outline_Transform: applies a 16.16 matrix to every point.</summary>
        public static void FT_Outline_Transform(FtOutline outline, ref FtMatrix matrix)
        {
            if (outline == null) return;
            for (int i = 0; i < outline.NPoints; i++)
                FtCalc.FT_Vector_Transform(ref outline.Points[i], ref matrix);
        }

        /// <summary>FT_Outline_Embolden (2.4.3 version: one strength for both axes).</summary>
        public static int FT_Outline_Embolden(FtOutline outline, int strength)
        {
            unchecked
            {
                if (outline == null) return FtErr.Invalid_Argument;

                strength /= 2;
                if (strength == 0) return FtErr.Ok;

                FtOrientation orientation = FT_Outline_Get_Orientation(outline);
                if (orientation == FtOrientation.None)
                    return outline.NContours != 0 ? FtErr.Invalid_Argument : FtErr.Ok;

                int rotate = orientation == FtOrientation.TrueType ? -FtTrigon.FT_ANGLE_PI2 : FtTrigon.FT_ANGLE_PI2;

                FtVector[] points = outline.Points;
                int first = 0;
                for (int c = 0; c < outline.NContours; c++)
                {
                    int last = outline.Contours[c];
                    FtVector vFirst = points[first];
                    FtVector vPrev = points[last];
                    FtVector vCur = vFirst;
                    FtVector vNext;

                    for (int n = first; n <= last; n++)
                    {
                        vNext = n < last ? points[n + 1] : vFirst;

                        FtVector inV = new FtVector(vCur.X - vPrev.X, vCur.Y - vPrev.Y);
                        FtVector outV = new FtVector(vNext.X - vCur.X, vNext.Y - vCur.Y);

                        int angleIn = FtTrigon.FT_Atan2(inV.X, inV.Y);
                        int angleOut = FtTrigon.FT_Atan2(outV.X, outV.Y);
                        int angleDiff = FtTrigon.FT_Angle_Diff(angleIn, angleOut);
                        int scale = FtTrigon.FT_Cos(angleDiff / 2);

                        if (scale < 0x4000 && scale > -0x4000)
                        {
                            inV.X = inV.Y = 0;
                        }
                        else
                        {
                            int d = FtCalc.FT_DivFix(strength, scale);
                            FtTrigon.FT_Vector_From_Polar(out inV, d, angleIn + angleDiff / 2 - rotate);
                        }

                        points[n].X = vCur.X + strength + inV.X;
                        points[n].Y = vCur.Y + strength + inV.Y;

                        vPrev = vCur;
                        vCur = vNext;
                    }
                    first = last + 1;
                }
                return FtErr.Ok;
            }
        }

        /// <summary>FT_Outline_Get_Orientation: nonzero-winding test on the control polygon of the leftmost contour.</summary>
        public static FtOrientation FT_Outline_Get_Orientation(FtOutline outline)
        {
            unchecked
            {
                int xmin = 32768, xminYmin = 32768, xminYmax = -32768;
                int xminFirst = -1, xminLast = -1;
                var result = new[] { FtOrientation.None, FtOrientation.None, FtOrientation.None };
                var rayY = new int[3];

                if (outline == null || outline.NPoints <= 0) return FtOrientation.TrueType;

                FtVector[] pts = outline.Points;
                int first = 0;
                for (int c = 0; c < outline.NContours; c++)
                {
                    int last = outline.Contours[c];
                    int cxmin = 32768, cxmax = -32768, cymin = 32768, cymax = -32768;

                    if (last < first + 2)
                    {
                        first = last + 1;
                        continue;
                    }

                    for (int point = first; point <= last; point++)
                    {
                        if (pts[point].X < cxmin) cxmin = pts[point].X;
                        if (pts[point].X > cxmax) cxmax = pts[point].X;
                        if (pts[point].Y < cymin) cymin = pts[point].Y;
                        if (pts[point].Y > cymax) cymax = pts[point].Y;
                    }

                    if (cxmin < xmin && cxmin != cxmax && cymin != cymax)
                    {
                        xmin = cxmin;
                        xminYmin = cymin;
                        xminYmax = cymax;
                        xminFirst = first;
                        xminLast = last;
                    }
                    first = last + 1;
                }

                if (xmin == 32768) return FtOrientation.TrueType;

                rayY[0] = (xminYmin * 3 + xminYmax) >> 2;
                rayY[1] = (xminYmin + xminYmax) >> 1;
                rayY[2] = (xminYmin + xminYmax * 3) >> 2;

                for (int i = 0; i < 3; i++)
                {
                RedoRay:
                    int leftX = 32768, rightX = -32768;
                    int left1 = -1, left2 = -1, right1 = -1, right2 = -1;

                    int prev = xminLast;
                    for (int point = xminFirst; point <= xminLast; prev = point, ++point)
                    {
                        if (pts[point].Y == rayY[i] || pts[prev].Y == rayY[i])
                        {
                            rayY[i]++;
                            goto RedoRay;
                        }

                        if ((pts[point].Y < rayY[i] && pts[prev].Y < rayY[i]) ||
                            (pts[point].Y > rayY[i] && pts[prev].Y > rayY[i]))
                            continue;

                        int tmpX = FtCalc.FT_MulDiv(pts[point].X - pts[prev].X,
                                                    rayY[i] - pts[prev].Y,
                                                    pts[point].Y - pts[prev].Y) + pts[prev].X;

                        if (tmpX < leftX)
                        {
                            leftX = tmpX;
                            left1 = prev;
                            left2 = point;
                        }
                        if (tmpX > rightX)
                        {
                            rightX = tmpX;
                            right1 = prev;
                            right2 = point;
                        }
                    }

                    if (left1 >= 0 && right1 >= 0)
                    {
                        if (pts[left1].Y < pts[left2].Y && pts[right1].Y > pts[right2].Y)
                            result[i] = FtOrientation.TrueType;
                        else if (pts[left1].Y > pts[left2].Y && pts[right1].Y < pts[right2].Y)
                            result[i] = FtOrientation.PostScript;
                        else
                            result[i] = FtOrientation.None;
                    }
                }

                if (result[0] != FtOrientation.None && (result[0] == result[1] || result[0] == result[2]))
                    return result[0];
                if (result[1] != FtOrientation.None && result[1] == result[2])
                    return result[1];
                return FtOrientation.TrueType;
            }
        }

        // ---- ftbbox.c ----

        private sealed class BBoxWalker : IFtOutlineFuncs
        {
            public FtVector Last;
            public FtBBox Box;

            public int Shift { get { return 0; } }
            public int Delta { get { return 0; } }

            public int MoveTo(ref FtVector to) { Last = to; return 0; }
            public int LineTo(ref FtVector to) { Last = to; return 0; }

            public int ConicTo(ref FtVector control, ref FtVector to)
            {
                if (control.X < Box.XMin || control.X > Box.XMax)
                    ConicCheck(Last.X, control.X, to.X, ref Box.XMin, ref Box.XMax);
                if (control.Y < Box.YMin || control.Y > Box.YMax)
                    ConicCheck(Last.Y, control.Y, to.Y, ref Box.YMin, ref Box.YMax);
                Last = to;
                return 0;
            }

            public int CubicTo(ref FtVector c1, ref FtVector c2, ref FtVector to)
            {
                if (c1.X < Box.XMin || c1.X > Box.XMax || c2.X < Box.XMin || c2.X > Box.XMax)
                    CubicCheck(Last.X, c1.X, c2.X, to.X, ref Box.XMin, ref Box.XMax);
                if (c1.Y < Box.YMin || c1.Y > Box.YMax || c2.Y < Box.YMin || c2.Y > Box.YMax)
                    CubicCheck(Last.Y, c1.Y, c2.Y, to.Y, ref Box.YMin, ref Box.YMax);
                Last = to;
                return 0;
            }
        }

        private static void ConicCheck(int y1, int y2, int y3, ref int min, ref int max)
        {
            unchecked
            {
                bool suite = false;
                if (y1 <= y3 && y2 == y1) // flat arc
                    suite = true;
                else if (y1 < y3)
                {
                    if (y2 >= y1 && y2 <= y3) suite = true; // ascending arc
                }
                else
                {
                    if (y2 >= y3 && y2 <= y1) // descending arc
                    {
                        y2 = y1;
                        y1 = y3;
                        y3 = y2;
                        suite = true;
                    }
                }

                if (!suite)
                    y1 = y3 = y1 - FtCalc.FT_MulDiv(y2 - y1, y2 - y1, y1 - 2 * y2 + y3);

                if (y1 < min) min = y1;
                if (y3 > max) max = y3;
            }
        }

        private static void TestCubicExtrema(int y1, int y2, int y3, int y4, int u, ref int min, ref int max)
        {
            unchecked
            {
                int b = y3 - 2 * y2 + y1;
                int c = y2 - y1;
                int d = y1;

                if (u > 0 && u < 0x10000)
                {
                    int uu = FtCalc.FT_MulFix(u, u);
                    int y = d + FtCalc.FT_MulFix(c, 2 * u) + FtCalc.FT_MulFix(b, uu);
                    if (y < min) min = y;
                    if (y > max) max = y;
                }
            }
        }

        private static void CubicCheck(int y1, int y2, int y3, int y4, ref int min, ref int max)
        {
            unchecked
            {
                // Always compare first and last points.
                if (y1 < min) min = y1;
                else if (y1 > max) max = y1;
                if (y4 < min) min = y4;
                else if (y4 > max) max = y4;

                if (y1 <= y4)
                {
                    if (y1 <= y2 && y2 <= y4 && y1 <= y3 && y3 <= y4) return; // flat or ascending
                }
                else
                {
                    if (y1 >= y2 && y2 >= y4 && y1 >= y3 && y3 >= y4) return; // descending
                }

                int a = y4 - 3 * y3 + 3 * y2 - y1;
                int b = y3 - 2 * y2 + y1;
                int c = y2 - y1;
                int d, t;

                {
                    uint t1, t2;
                    int shift = 0;

                    t1 = (uint)((a >= 0) ? a : -a);
                    t2 = (uint)((b >= 0) ? b : -b);
                    t1 |= t2;
                    t2 = (uint)((c >= 0) ? c : -c);
                    t1 |= t2;

                    if (t1 == 0) return; // all coefficients are 0

                    if (t1 > 0x7FFFFFu)
                    {
                        do
                        {
                            shift++;
                            t1 >>= 1;
                        } while (t1 > 0x7FFFFFu);

                        a >>= shift;
                        b >>= shift;
                        c >>= shift;
                    }
                    else if (t1 < 0x400000u)
                    {
                        do
                        {
                            shift++;
                            t1 <<= 1;
                        } while (t1 < 0x400000u);

                        a <<= shift;
                        b <<= shift;
                        c <<= shift;
                    }
                }

                if (a == 0)
                {
                    if (b != 0)
                    {
                        t = -FtCalc.FT_DivFix(c, b) / 2;
                        TestCubicExtrema(y1, y2, y3, y4, t, ref min, ref max);
                    }
                }
                else
                {
                    d = FtCalc.FT_MulFix(b, b) - FtCalc.FT_MulFix(a, c);
                    if (d < 0) return;

                    if (d == 0)
                    {
                        t = -FtCalc.FT_DivFix(b, a);
                        TestCubicExtrema(y1, y2, y3, y4, t, ref min, ref max);
                    }
                    else
                    {
                        d = FtCalc.FT_SqrtFixed(d);
                        t = -FtCalc.FT_DivFix(b - d, a);
                        TestCubicExtrema(y1, y2, y3, y4, t, ref min, ref max);
                        t = -FtCalc.FT_DivFix(b + d, a);
                        TestCubicExtrema(y1, y2, y3, y4, t, ref min, ref max);
                    }
                }
            }
        }

        /// <summary>FT_Outline_Get_BBox: exact bounding box including Bezier extrema. Returns FtErr.Ok or an error.</summary>
        public static int FT_Outline_Get_BBox(FtOutline outline, out FtBBox abbox)
        {
            abbox = new FtBBox();
            if (outline == null) return FtErr.Invalid_Outline;

            if (outline.NPoints == 0 || outline.NContours <= 0)
                return 0;

            FtVector[] p = outline.Points;
            FtBBox cbox, bbox;
            bbox.XMin = bbox.XMax = cbox.XMin = cbox.XMax = p[0].X;
            bbox.YMin = bbox.YMax = cbox.YMin = cbox.YMax = p[0].Y;

            for (int n = 1; n < outline.NPoints; n++)
            {
                int x = p[n].X, y = p[n].Y;

                if (x < cbox.XMin) cbox.XMin = x;
                if (x > cbox.XMax) cbox.XMax = x;
                if (y < cbox.YMin) cbox.YMin = y;
                if (y > cbox.YMax) cbox.YMax = y;

                if (FtConst.CurveTag(outline.Tags[n]) == FtConst.CurveTagOn)
                {
                    if (x < bbox.XMin) bbox.XMin = x;
                    if (x > bbox.XMax) bbox.XMax = x;
                    if (y < bbox.YMin) bbox.YMin = y;
                    if (y > bbox.YMax) bbox.YMax = y;
                }
            }

            if (cbox.XMin < bbox.XMin || cbox.XMax > bbox.XMax || cbox.YMin < bbox.YMin || cbox.YMax > bbox.YMax)
            {
                var walker = new BBoxWalker { Box = bbox };
                int error = FT_Outline_Decompose(outline, walker);
                if (error != 0) return error;
                abbox = walker.Box;
            }
            else
                abbox = bbox;
            return FtErr.Ok;
        }
    }
}
