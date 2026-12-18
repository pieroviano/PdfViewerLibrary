// Ported from FreeType 2.4.3 src/autofit/aflatin.h and aflatin.c (FreeType 2.4.3, commit a5a32c15).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// AF_USE_WARPER is not defined in 2.4.3 (see AfTypes.cs), so the warper branches of af_latin_hints_apply are not
// ported. AF_LOG output is not ported. Edge and segment pointers are indices (-1 = NULL), see AfHints.cs.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>The Latin script analyser.</summary>
    public sealed class AfLatinScriptClass : AfScriptClass
    {
        public static readonly AfLatinScriptClass Instance = new AfLatinScriptClass();

        private static readonly uint[] Ranges =
        {
            0x0020, 0x007F,   // Basic Latin (no control chars)
            0x00A0, 0x00FF,   // Latin-1 Supplement (no control chars)
            0x0100, 0x017F,   // Latin Extended-A
            0x0180, 0x024F,   // Latin Extended-B
            0x0250, 0x02AF,   // IPA Extensions
            0x02B0, 0x02FF,   // Spacing Modifier Letters
            0x0300, 0x036F,   // Combining Diacritical Marks
            0x0370, 0x03FF,   // Greek and Coptic
            0x0400, 0x04FF,   // Cyrillic
            0x0500, 0x052F,   // Cyrillic Supplement
            0x1D00, 0x1D7F,   // Phonetic Extensions
            0x1D80, 0x1DBF,   // Phonetic Extensions Supplement
            0x1DC0, 0x1DFF,   // Combining Diacritical Marks Supplement
            0x1E00, 0x1EFF,   // Latin Extended Additional
            0x1F00, 0x1FFF,   // Greek Extended
            0x2000, 0x206F,   // General Punctuation
            0x2070, 0x209F,   // Superscripts and Subscripts
            0x20A0, 0x20CF,   // Currency Symbols
            0x2150, 0x218F,   // Number Forms
            0x2460, 0x24FF,   // Enclosed Alphanumerics
            0x2C60, 0x2C7F,   // Latin Extended-C
            0x2DE0, 0x2DFF,   // Cyrillic Extended-A
            0xA640, 0xA69F,   // Cyrillic Extended-B
            0xA720, 0xA7FF,   // Latin Extended-D
            0xFB00, 0xFB06,   // Alphab. Present. Forms (Latin Ligs)
            0x1D400, 0x1D7FF, // Mathematical Alphanumeric Symbols
            0, 0
        };

        public override int Script { get { return AfConst.ScriptLatin; } }
        public override uint[] UniRanges { get { return Ranges; } }
        public override AfScriptMetrics NewMetrics() { return new AfLatinMetrics(); }
        public override bool HasMetricsInit { get { return true; } }
        public override bool HasMetricsScale { get { return true; } }
        public override bool HasHintsInit { get { return true; } }
        public override bool HasHintsApply { get { return true; } }

        public override void MetricsInit(AfScriptMetrics metrics, IAfFace face) { AfLatin.MetricsInit((AfLatinMetrics)metrics, face); }
        public override void MetricsScale(AfScriptMetrics metrics, AfScaler scaler) { AfLatin.MetricsScale((AfLatinMetrics)metrics, scaler); }
        public override int HintsInit(AfGlyphHints hints, AfScriptMetrics metrics) { return AfLatin.HintsInit(hints, (AfLatinMetrics)metrics); }
        public override int HintsApply(AfGlyphHints hints, FtOutline outline, AfScriptMetrics metrics) { return AfLatin.HintsApply(hints, outline, (AfLatinMetrics)metrics); }
    }

    internal static class AfLatin
    {
        // ---------------------------------------------------------------------------------------------------------
        // Latin (global) metrics management
        // ---------------------------------------------------------------------------------------------------------

        public static void MetricsInitWidths(AfLatinMetrics metrics, IAfFace face, uint charcode)
        {
            unchecked
            {
                // scan the array of segments in each direction
                var hints = new AfGlyphHints();

                metrics.Axis[AfConst.DimensionHorz].WidthCount = 0;
                metrics.Axis[AfConst.DimensionVert].WidthCount = 0;

                {
                    var dummy = new AfLatinMetrics();
                    AfScaler scaler = dummy.Scaler;

                    int glyphIndex = face.GetCharIndex(charcode);
                    if (glyphIndex == 0) goto Exit;

                    AfGlyph glyph;
                    if (!face.LoadGlyph(glyphIndex, out glyph) || glyph.Outline.NPoints <= 0) goto Exit;

                    dummy.UnitsPerEm = metrics.UnitsPerEm;
                    scaler.XScale = scaler.YScale = 0x10000;
                    scaler.XDelta = scaler.YDelta = 0;
                    scaler.Face = face;
                    scaler.RenderMode = AfConst.RenderModeNormal;
                    scaler.Flags = 0;

                    hints.Rescale(dummy);

                    if (hints.Reload(glyph.Outline) != 0) goto Exit;

                    for (int dim = 0; dim < AfConst.DimensionMax; dim++)
                    {
                        AfLatinAxis axis = metrics.Axis[dim];
                        AfAxisHints axhints = hints.Axis[dim];
                        int numWidths = 0;

                        if (ComputeSegments(hints, dim) != 0) goto Exit;
                        LinkSegments(hints, dim);

                        for (int s = 0; s < axhints.NumSegments; s++)
                        {
                            AfSegment seg = axhints.Segments[s];
                            int link = seg.Link;

                            // we only consider stem segments there!
                            if (link >= 0 && axhints.Segments[link].Link == s && link > s)
                            {
                                int dist = seg.Pos - axhints.Segments[link].Pos;
                                if (dist < 0) dist = -dist;

                                if (numWidths < AfConst.LatinMaxWidths) axis.Widths[numWidths++].Org = dist;
                            }
                        }

                        AfAngles.SortWidths(numWidths, axis.Widths);
                        axis.WidthCount = numWidths;
                    }
                }

            Exit:
                for (int dim = 0; dim < AfConst.DimensionMax; dim++)
                {
                    AfLatinAxis axis = metrics.Axis[dim];
                    int stdw = axis.WidthCount > 0 ? axis.Widths[0].Org : metrics.Constant(50);

                    // let's try 20% of the smallest width
                    axis.EdgeDistanceThreshold = stdw / 5;
                    axis.StandardWidth = stdw;
                    axis.ExtraLight = false;
                }
            }
        }

        private const int MaxTestCharacters = 12;

        private static readonly string[] BlueChars =
        {
            "THEZOCQS",
            "HEZLOCUS",
            "fijkdbh",
            "xzroesc",
            "xzroesc",
            "pqgjy"
        };

        private static bool IsTopBlue(int b)
        {
            return b == AfConst.LatinBlueCapitalTop || b == AfConst.LatinBlueSmallFTop || b == AfConst.LatinBlueSmallTop;
        }

        private static void MetricsInitBlues(AfLatinMetrics metrics, IAfFace face)
        {
            unchecked
            {
                var flats = new int[MaxTestCharacters];
                var rounds = new int[MaxTestCharacters];
                AfLatinAxis axis = metrics.Axis[AfConst.DimensionVert];

                // we compute the blues simply by loading each character from the string, then compute its
                // top-most or bottom-most points (depending on IsTopBlue)
                for (int bb = 0; bb < AfConst.LatinBlueMax; bb++)
                {
                    string chars = BlueChars[bb];
                    int numFlats = 0;
                    int numRounds = 0;

                    for (int pi = 0; pi < MaxTestCharacters && pi < chars.Length; pi++)
                    {
                        int bestY;
                        int bestPoint, bestFirst, bestLast;
                        bool round = false;

                        // load the character in the face -- skip unknown or empty ones
                        int glyphIndex = face.GetCharIndex((uint)chars[pi]);
                        if (glyphIndex == 0) continue;

                        AfGlyph glyph;
                        if (!face.LoadGlyph(glyphIndex, out glyph) || glyph.Outline.NPoints <= 0) continue;
                        FtOutline outline = glyph.Outline;

                        // now compute min or max point indices and coordinates
                        FtVector[] points = outline.Points;
                        bestPoint = -1;
                        bestY = 0;
                        bestFirst = 0;
                        bestLast = 0;

                        {
                            int first = 0;
                            int last = -1;

                            for (int nn = 0; nn < outline.NContours; first = last + 1, nn++)
                            {
                                int oldBestPoint = bestPoint;

                                last = outline.Contours[nn];

                                // Avoid single-point contours since they are never rasterized.
                                if (last <= first) continue;

                                if (IsTopBlue(bb))
                                {
                                    for (int pp = first; pp <= last; pp++)
                                        if (bestPoint < 0 || points[pp].Y > bestY)
                                        {
                                            bestPoint = pp;
                                            bestY = points[pp].Y;
                                        }
                                }
                                else
                                {
                                    for (int pp = first; pp <= last; pp++)
                                        if (bestPoint < 0 || points[pp].Y < bestY)
                                        {
                                            bestPoint = pp;
                                            bestY = points[pp].Y;
                                        }
                                }

                                if (bestPoint != oldBestPoint)
                                {
                                    bestFirst = first;
                                    bestLast = last;
                                }
                            }
                        }

                        // now check whether the point belongs to a straight or round segment; we first need to
                        // find in which contour the extremum lies, then inspect its previous and next points
                        if (bestPoint >= 0)
                        {
                            int prev, next;
                            int dist;

                            // now look for the previous and next points that are not on the same Y coordinate
                            prev = bestPoint;
                            next = prev;

                            do
                            {
                                if (prev > bestFirst) prev--;
                                else prev = bestLast;

                                dist = points[prev].Y - bestY;
                                if (dist < -5 || dist > 5) break;
                            } while (prev != bestPoint);

                            do
                            {
                                if (next < bestLast) next++;
                                else next = bestFirst;

                                dist = points[next].Y - bestY;
                                if (dist < -5 || dist > 5) break;
                            } while (next != bestPoint);

                            // now, set the `round' flag depending on the segment's kind
                            round = (outline.Tags[prev] & 3) != FtConst.CurveTagOn || (outline.Tags[next] & 3) != FtConst.CurveTagOn;
                        }

                        if (round) rounds[numRounds++] = bestY;
                        else flats[numFlats++] = bestY;
                    }

                    if (numFlats == 0 && numRounds == 0)
                    {
                        // we couldn't find a single glyph to compute this blue zone, we will simply ignore it then
                        continue;
                    }

                    // we have computed the contents of the `rounds' and `flats' tables, now determine the reference
                    // and overshoot position of the blue -- we simply take the median value after a simple sort
                    AfAngles.SortPos(numRounds, rounds);
                    AfAngles.SortPos(numFlats, flats);

                    AfLatinBlue blue = axis.Blues[axis.BlueCount];
                    axis.BlueCount++;

                    if (numFlats == 0)
                    {
                        blue.Ref.Org = blue.Shoot.Org = rounds[numRounds / 2];
                    }
                    else if (numRounds == 0)
                    {
                        blue.Ref.Org = blue.Shoot.Org = flats[numFlats / 2];
                    }
                    else
                    {
                        blue.Ref.Org = flats[numFlats / 2];
                        blue.Shoot.Org = rounds[numRounds / 2];
                    }

                    // there are sometimes problems: if the overshoot position of top zones is under its reference
                    // position, or the opposite for bottom zones. We must thus check everything there and correct the errors
                    if (blue.Shoot.Org != blue.Ref.Org)
                    {
                        int rf = blue.Ref.Org;
                        int shoot = blue.Shoot.Org;
                        bool overRef = shoot > rf;

                        if (IsTopBlue(bb) ^ overRef) blue.Shoot.Org = blue.Ref.Org = (shoot + rf) / 2;
                    }

                    blue.Flags = 0;
                    if (IsTopBlue(bb)) blue.Flags |= AfConst.LatinBlueTop;

                    // used later to adjust the y and x scales to optimize the pixel grid alignment of the top of small letters
                    if (bb == AfConst.LatinBlueSmallTop) blue.Flags |= AfConst.LatinBlueAdjustment;
                }
            }
        }

        public static void MetricsCheckDigits(AfLatinMetrics metrics, IAfFace face)
        {
            bool started = false, sameWidth = true;
            int oldAdvance = 0;

            // check whether all ASCII digits have the same advance width; digit `0' is 0x30 in all supported charmaps
            for (uint i = 0x30; i <= 0x39; i++)
            {
                int glyphIndex = face.GetCharIndex(i);
                if (glyphIndex == 0) continue;

                int advance;
                if (!face.GetAdvance(glyphIndex, out advance)) continue;

                if (started)
                {
                    if (advance != oldAdvance)
                    {
                        sameWidth = false;
                        break;
                    }
                }
                else
                {
                    oldAdvance = advance;
                    started = true;
                }
            }

            metrics.DigitsHaveSameWidth = sameWidth;
        }

        private static readonly AfEncoding[] LatinEncodings =
        {
            AfEncoding.Unicode, AfEncoding.AppleRoman, AfEncoding.AdobeStandard, AfEncoding.AdobeLatin1
        };

        public static void MetricsInit(AfLatinMetrics metrics, IAfFace face)
        {
            object oldmap = face.GetCharmap();
            bool found = false;

            metrics.UnitsPerEm = face.UnitsPerEm;

            // do we have a latin charmap in there?
            for (int ee = 0; ee < LatinEncodings.Length; ee++)
            {
                if (face.SelectCharmap(LatinEncodings[ee]))
                {
                    found = true;
                    break;
                }
            }

            if (found)
            {
                // For now, compute the standard width and height from the `o'.
                MetricsInitWidths(metrics, face, 'o');
                MetricsInitBlues(metrics, face);
                MetricsCheckDigits(metrics, face);
            }

            face.SetCharmap(oldmap);
        }

        private static void MetricsScaleDim(AfLatinMetrics metrics, AfScaler scaler, int dim)
        {
            unchecked
            {
                int scale, delta;

                if (dim == AfConst.DimensionHorz) { scale = scaler.XScale; delta = scaler.XDelta; }
                else { scale = scaler.YScale; delta = scaler.YDelta; }

                AfLatinAxis axis = metrics.Axis[dim];

                if (axis.OrgScale == scale && axis.OrgDelta == delta) return;

                axis.OrgScale = scale;
                axis.OrgDelta = delta;

                // correct X and Y scale to optimize the alignment of the top of small letters to the pixel grid
                {
                    AfLatinAxis vaxis = metrics.Axis[AfConst.DimensionVert];
                    AfLatinBlue blue = null;

                    for (int nn = 0; nn < vaxis.BlueCount; nn++)
                    {
                        if ((vaxis.Blues[nn].Flags & AfConst.LatinBlueAdjustment) != 0)
                        {
                            blue = vaxis.Blues[nn];
                            break;
                        }
                    }

                    if (blue != null)
                    {
                        int scaled = FtCalc.FT_MulFix(blue.Shoot.Org, scaler.YScale);
                        int fitted = (scaled + 40) & ~63;

                        if (scaled != fitted)
                        {
                            if (dim == AfConst.DimensionVert) scale = FtCalc.FT_MulDiv(scale, fitted, scaled);
                        }
                    }
                }

                axis.Scale = scale;
                axis.Delta = delta;

                if (dim == AfConst.DimensionHorz)
                {
                    metrics.Scaler.XScale = scale;
                    metrics.Scaler.XDelta = delta;
                }
                else
                {
                    metrics.Scaler.YScale = scale;
                    metrics.Scaler.YDelta = delta;
                }

                // scale the standard widths
                for (int nn = 0; nn < axis.WidthCount; nn++)
                {
                    AfWidth width = axis.Widths[nn];
                    width.Cur = FtCalc.FT_MulFix(width.Org, scale);
                    width.Fit = width.Cur;
                }

                // an extra-light axis corresponds to a standard width that is smaller than 0.75 pixels
                axis.ExtraLight = FtCalc.FT_MulFix(axis.StandardWidth, scale) < 32 + 8;

                if (dim == AfConst.DimensionVert)
                {
                    // scale the blue zones
                    for (int nn = 0; nn < axis.BlueCount; nn++)
                    {
                        AfLatinBlue blue = axis.Blues[nn];
                        int dist;

                        blue.Ref.Cur = FtCalc.FT_MulFix(blue.Ref.Org, scale) + delta;
                        blue.Ref.Fit = blue.Ref.Cur;
                        blue.Shoot.Cur = FtCalc.FT_MulFix(blue.Shoot.Org, scale) + delta;
                        blue.Shoot.Fit = blue.Shoot.Cur;
                        blue.Flags &= ~(uint)AfConst.LatinBlueActive;

                        // a blue zone is only active if it is less than 3/4 pixels tall
                        dist = FtCalc.FT_MulFix(blue.Ref.Org - blue.Shoot.Org, scale);
                        if (dist <= 48 && dist >= -48)
                        {
                            int delta1, delta2;

                            delta1 = blue.Shoot.Org - blue.Ref.Org;
                            delta2 = delta1;
                            if (delta1 < 0) delta2 = -delta2;

                            delta2 = FtCalc.FT_MulFix(delta2, scale);

                            if (delta2 < 32) delta2 = 0;
                            else if (delta2 < 64) delta2 = 32 + (((delta2 - 32) + 16) & ~31);
                            else delta2 = FtConst.PixRound(delta2);

                            if (delta1 < 0) delta2 = -delta2;

                            blue.Ref.Fit = FtConst.PixRound(blue.Ref.Cur);
                            blue.Shoot.Fit = blue.Ref.Fit + delta2;

                            blue.Flags |= AfConst.LatinBlueActive;
                        }
                    }
                }
            }
        }

        public static void MetricsScale(AfLatinMetrics metrics, AfScaler scaler)
        {
            metrics.Scaler.RenderMode = scaler.RenderMode;
            metrics.Scaler.Face = scaler.Face;

            MetricsScaleDim(metrics, scaler, AfConst.DimensionHorz);
            MetricsScaleDim(metrics, scaler, AfConst.DimensionVert);
        }

        // ---------------------------------------------------------------------------------------------------------
        // Latin glyph analysis
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>af_latin_hints_compute_segments.</summary>
        public static int ComputeSegments(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfPoint[] points = hints.Points;
                int majorDir = Math.Abs(axis.MajorDir);
                int segmentDir = majorDir;
                int segIdx = -1;

                axis.NumSegments = 0;

                // set up (u,v) in each point
                if (dim == AfConst.DimensionHorz)
                {
                    for (int i = 0; i < hints.NumPoints; i++) { points[i].U = points[i].Fx; points[i].V = points[i].Fy; }
                }
                else
                {
                    for (int i = 0; i < hints.NumPoints; i++) { points[i].U = points[i].Fy; points[i].V = points[i].Fx; }
                }

                // do each contour separately
                for (int c = 0; c < hints.NumContours; c++)
                {
                    int point = hints.Contours[c];
                    int last = points[point].Prev;
                    int onEdge = 0;
                    int minPos = 32000;     // minimum segment pos != min_coord
                    int maxPos = -32000;    // maximum segment pos != max_coord
                    bool passed;

                    if (point == last) continue;   // skip singletons -- just in case

                    if (Math.Abs(points[last].OutDir) == majorDir && Math.Abs(points[point].OutDir) == majorDir)
                    {
                        // we are already on an edge, try to locate its start
                        last = point;

                        for (; ; )
                        {
                            point = points[point].Prev;
                            if (Math.Abs(points[point].OutDir) != majorDir)
                            {
                                point = points[point].Next;
                                break;
                            }
                            if (point == last) break;
                        }
                    }

                    last = point;
                    passed = false;

                    for (; ; )
                    {
                        if (onEdge != 0)
                        {
                            AfSegment segment = axis.Segments[segIdx];
                            int u = points[point].U;
                            if (u < minPos) minPos = u;
                            if (u > maxPos) maxPos = u;

                            if (points[point].OutDir != segmentDir || point == last)
                            {
                                // we are just leaving an edge; record a new segment!
                                segment.Last = point;
                                segment.Pos = (short)((minPos + maxPos) >> 1);

                                // a segment is round if either its first or last point is a control point
                                if (((points[segment.First].Flags | points[point].Flags) & AfConst.FlagControl) != 0)
                                    segment.Flags |= AfConst.EdgeRound;

                                // compute segment size
                                minPos = maxPos = points[point].V;

                                int v = points[segment.First].V;
                                if (v < minPos) minPos = v;
                                if (v > maxPos) maxPos = v;

                                segment.MinCoord = (short)minPos;
                                segment.MaxCoord = (short)maxPos;
                                segment.Height = (short)(segment.MaxCoord - segment.MinCoord);

                                onEdge = 0;
                                segIdx = -1;
                            }
                        }

                        // now exit if we are at the start/end point
                        if (point == last)
                        {
                            if (passed) break;
                            passed = true;
                        }

                        if (onEdge == 0 && Math.Abs(points[point].OutDir) == majorDir)
                        {
                            // this is the start of a new segment!
                            segmentDir = points[point].OutDir;

                            // clear all segment fields
                            segIdx = axis.NewSegment();
                            AfSegment segment = axis.Segments[segIdx];
                            segment.ResetToSeg0();

                            segment.Dir = (sbyte)segmentDir;
                            minPos = maxPos = points[point].U;

                            segment.First = point;
                            segment.Last = point;
                            segment.Contour = c;
                            onEdge = 1;
                        }

                        point = points[point].Next;
                    }
                }

                // now slightly increase the height of segments when this makes sense -- this is used to better
                // detect and ignore serifs
                for (int s = 0; s < axis.NumSegments; s++)
                {
                    AfSegment segment = axis.Segments[s];
                    int first = segment.First;
                    int last = segment.Last;
                    int firstV = points[first].V;
                    int lastV = points[last].V;

                    if (first == last) continue;

                    if (firstV < lastV)
                    {
                        AfPoint p = points[points[first].Prev];
                        if (p.V < firstV) segment.Height = (short)(segment.Height + ((firstV - p.V) >> 1));

                        p = points[points[last].Next];
                        if (p.V > lastV) segment.Height = (short)(segment.Height + ((p.V - lastV) >> 1));
                    }
                    else
                    {
                        AfPoint p = points[points[first].Prev];
                        if (p.V > firstV) segment.Height = (short)(segment.Height + ((p.V - firstV) >> 1));

                        p = points[points[last].Next];
                        if (p.V < lastV) segment.Height = (short)(segment.Height + ((lastV - p.V) >> 1));
                    }
                }

                return FtErr.Ok;
            }
        }

        /// <summary>af_latin_hints_link_segments.</summary>
        public static void LinkSegments(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfSegment[] segments = axis.Segments;
                int limit = axis.NumSegments;
                var metrics = (AfLatinMetrics)hints.Metrics;

                int lenThreshold = metrics.Constant(8);
                if (lenThreshold == 0) lenThreshold = 1;

                int lenScore = metrics.Constant(6000);

                // now compare each segment to the others
                for (int i1 = 0; i1 < limit; i1++)
                {
                    AfSegment seg1 = segments[i1];

                    // the fake segments are introduced to hint the metrics -- we must never link them to anything
                    if (seg1.Dir != axis.MajorDir || seg1.First == seg1.Last) continue;

                    for (int i2 = 0; i2 < limit; i2++)
                    {
                        AfSegment seg2 = segments[i2];

                        if (seg1.Dir + seg2.Dir == 0 && seg2.Pos > seg1.Pos)
                        {
                            int pos1 = seg1.Pos;
                            int pos2 = seg2.Pos;
                            int dist = pos2 - pos1;
                            if (dist < 0) dist = -dist;

                            {
                                int min = seg1.MinCoord;
                                int max = seg1.MaxCoord;
                                int len, score;

                                if (min < seg2.MinCoord) min = seg2.MinCoord;
                                if (max > seg2.MaxCoord) max = seg2.MaxCoord;

                                len = max - min;
                                if (len >= lenThreshold)
                                {
                                    score = dist + lenScore / len;

                                    if (score < seg1.Score)
                                    {
                                        seg1.Score = score;
                                        seg1.Link = i2;
                                    }

                                    if (score < seg2.Score)
                                    {
                                        seg2.Score = score;
                                        seg2.Link = i1;
                                    }
                                }
                            }
                        }
                    }
                }

                // now, compute the `serif' segments
                for (int i1 = 0; i1 < limit; i1++)
                {
                    AfSegment seg1 = segments[i1];
                    int i2 = seg1.Link;

                    if (i2 >= 0)
                    {
                        if (segments[i2].Link != i1)
                        {
                            seg1.Link = -1;
                            seg1.Serif = segments[i2].Link;
                        }
                    }
                }
            }
        }

        /// <summary>af_latin_hints_compute_edges.</summary>
        public static int ComputeEdges(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                var metrics = (AfLatinMetrics)hints.Metrics;
                AfLatinAxis laxis = metrics.Axis[dim];
                AfSegment[] segments = axis.Segments;
                int segmentLimit = axis.NumSegments;
                int upDir;
                int scale;
                int edgeDistanceThreshold;
                int segmentLengthThreshold;

                axis.NumEdges = 0;

                scale = dim == AfConst.DimensionHorz ? hints.XScale : hints.YScale;
                upDir = dim == AfConst.DimensionHorz ? AfConst.DirUp : AfConst.DirRight;

                // We ignore all segments that are less than 1 pixels in length, to avoid many problems with serif
                // fonts. We compute the corresponding threshold in font units.
                if (dim == AfConst.DimensionHorz) segmentLengthThreshold = FtCalc.FT_DivFix(64, hints.YScale);
                else segmentLengthThreshold = 0;

                // We will begin by generating a sorted table of edges for the current direction. To do so, we
                // simply scan each segment and try to find an edge in our table that corresponds to its position.
                // If no edge is found, we create and insert a new edge in the sorted table. Otherwise, we simply add
                // the segment to the edge's list which will be processed in the second step to compute the edge's
                // properties. Note that the edges table is sorted along the segment/edge position.
                edgeDistanceThreshold = FtCalc.FT_MulFix(laxis.EdgeDistanceThreshold, scale);
                if (edgeDistanceThreshold > 64 / 4) edgeDistanceThreshold = 64 / 4;

                edgeDistanceThreshold = FtCalc.FT_DivFix(edgeDistanceThreshold, scale);

                for (int s = 0; s < segmentLimit; s++)
                {
                    AfSegment seg = segments[s];
                    int found = -1;

                    if (seg.Height < segmentLengthThreshold) continue;

                    // A special case for serif edges: If they are smaller than 1.5 pixels we ignore them.
                    if (seg.Serif >= 0 && 2 * seg.Height < 3 * segmentLengthThreshold) continue;

                    // look for an edge corresponding to the segment
                    for (int ee = 0; ee < axis.NumEdges; ee++)
                    {
                        AfEdge edge = axis.Edges[ee];
                        int dist = seg.Pos - edge.Fpos;
                        if (dist < 0) dist = -dist;

                        if (dist < edgeDistanceThreshold && edge.Dir == seg.Dir)
                        {
                            found = ee;
                            break;
                        }
                    }

                    if (found < 0)
                    {
                        // insert a new edge in the list and sort according to the position
                        int ei = axis.NewEdge(seg.Pos, seg.Dir);
                        AfEdge edge = axis.Edges[ei];

                        // add the segment to the new edge's list
                        edge.Zero();
                        edge.First = s;
                        edge.Last = s;
                        edge.Fpos = seg.Pos;
                        edge.Dir = seg.Dir;
                        edge.Opos = edge.Pos = FtCalc.FT_MulFix(seg.Pos, scale);
                        seg.EdgeNext = s;
                    }
                    else
                    {
                        // if an edge was found, simply add the segment to the edge's list
                        AfEdge f = axis.Edges[found];
                        seg.EdgeNext = f.First;
                        segments[f.Last].EdgeNext = s;
                        f.Last = s;
                    }
                }

                // Good, we will now compute each edge's properties according to segments found on its position.
                // Basically, these are: the edge's main direction; stem edge, serif edge or both (defaults to stem
                // then); rounded edge, straight or both (defaults to straight); link for edge.

                // first of all, set the `edge' field in each segment -- this is required in order to compute edge links
                {
                    AfEdge[] edges = axis.Edges;
                    int edgeLimit = axis.NumEdges;

                    for (int e = 0; e < edgeLimit; e++)
                    {
                        AfEdge edge = edges[e];
                        int sg = edge.First;

                        if (sg >= 0)
                        {
                            do
                            {
                                segments[sg].Edge = e;
                                sg = segments[sg].EdgeNext;
                            } while (sg != edge.First);
                        }
                    }

                    // now, compute each edge properties
                    for (int e = 0; e < edgeLimit; e++)
                    {
                        AfEdge edge = edges[e];
                        int isRound = 0;     // does it contain round segments?
                        int isStraight = 0;  // does it contain straight segments?
                        int ups = 0;         // number of upwards segments
                        int downs = 0;       // number of downwards segments

                        int sg = edge.First;

                        do
                        {
                            AfSegment seg = segments[sg];
                            bool isSerif;

                            // check for roundness of segment
                            if ((seg.Flags & AfConst.EdgeRound) != 0) isRound++;
                            else isStraight++;

                            // check for segment direction
                            if (seg.Dir == upDir) ups += seg.MaxCoord - seg.MinCoord;
                            else downs += seg.MaxCoord - seg.MinCoord;

                            // check for links -- if seg->serif is set, then seg->link must be ignored
                            isSerif = seg.Serif >= 0 && segments[seg.Serif].Edge >= 0 && segments[seg.Serif].Edge != e;

                            if ((seg.Link >= 0 && segments[seg.Link].Edge >= 0) || isSerif)
                            {
                                int edge2;
                                int seg2;

                                edge2 = edge.Link;
                                seg2 = seg.Link;

                                if (isSerif)
                                {
                                    seg2 = seg.Serif;
                                    edge2 = edge.Serif;
                                }

                                if (edge2 >= 0)
                                {
                                    int edgeDelta = edge.Fpos - edges[edge2].Fpos;
                                    if (edgeDelta < 0) edgeDelta = -edgeDelta;

                                    int segDelta = seg.Pos - segments[seg2].Pos;
                                    if (segDelta < 0) segDelta = -segDelta;

                                    if (segDelta < edgeDelta) edge2 = segments[seg2].Edge;
                                }
                                else
                                    edge2 = segments[seg2].Edge;

                                if (isSerif)
                                {
                                    edge.Serif = edge2;
                                    edges[edge2].Flags |= AfConst.EdgeSerif;
                                }
                                else
                                    edge.Link = edge2;
                            }

                            sg = seg.EdgeNext;
                        } while (sg != edge.First);

                        // set the round/straight flags
                        edge.Flags = AfConst.EdgeNormal;

                        if (isRound > 0 && isRound >= isStraight) edge.Flags |= AfConst.EdgeRound;

                        // gets rid of serifs if link is set
                        // XXX: This gets rid of many unpleasant artefacts! Example: the `c' in cour.pfa at size 13
                        if (edge.Serif >= 0 && edge.Link >= 0) edge.Serif = -1;
                    }
                }

                return FtErr.Ok;
            }
        }

        /// <summary>af_latin_hints_detect_features.</summary>
        public static int DetectFeatures(AfGlyphHints hints, int dim)
        {
            int error = ComputeSegments(hints, dim);
            if (error == 0)
            {
                LinkSegments(hints, dim);
                error = ComputeEdges(hints, dim);
            }
            return error;
        }

        /// <summary>af_latin_hints_compute_blue_edges.</summary>
        public static void ComputeBlueEdges(AfGlyphHints hints, AfLatinMetrics metrics)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[AfConst.DimensionVert];
                AfLatinAxis latin = metrics.Axis[AfConst.DimensionVert];
                int scale = latin.Scale;

                // compute which blue zones are active, i.e. have their scaled size < 3/4 pixels;
                // for each horizontal edge search the blue zone which is closest
                for (int e = 0; e < axis.NumEdges; e++)
                {
                    AfEdge edge = axis.Edges[e];
                    AfWidth bestBlue = null;
                    int bestDist;     // initial threshold

                    // compute the initial threshold as a fraction of the EM size
                    bestDist = FtCalc.FT_MulFix(metrics.UnitsPerEm / 40, scale);

                    if (bestDist > 64 / 2) bestDist = 64 / 2;

                    for (int bb = 0; bb < AfConst.LatinBlueMax; bb++)
                    {
                        AfLatinBlue blue = latin.Blues[bb];
                        bool isTopBlue, isMajorDir;

                        // skip inactive blue zones (i.e., those that are too small)
                        if ((blue.Flags & AfConst.LatinBlueActive) == 0) continue;

                        // if it is a top zone, check for right edges -- if it is a bottom zone, check for left edges
                        isTopBlue = (blue.Flags & AfConst.LatinBlueTop) != 0;
                        isMajorDir = edge.Dir == axis.MajorDir;

                        // if it is a top zone, the edge must be against the major direction; if it is a bottom zone,
                        // it must be in the major direction
                        if (isTopBlue ^ isMajorDir)
                        {
                            int dist;

                            // first of all, compare it to the reference position
                            dist = edge.Fpos - blue.Ref.Org;
                            if (dist < 0) dist = -dist;

                            dist = FtCalc.FT_MulFix(dist, scale);
                            if (dist < bestDist)
                            {
                                bestDist = dist;
                                bestBlue = blue.Ref;
                            }

                            // now, compare it to the overshoot position if the edge is rounded, and if the edge is
                            // over the reference position of a top zone, or under the reference position of a bottom zone
                            if ((edge.Flags & AfConst.EdgeRound) != 0 && dist != 0)
                            {
                                bool isUnderRef = edge.Fpos < blue.Ref.Org;

                                if (isTopBlue ^ isUnderRef)
                                {
                                    dist = edge.Fpos - blue.Shoot.Org;
                                    if (dist < 0) dist = -dist;

                                    dist = FtCalc.FT_MulFix(dist, scale);
                                    if (dist < bestDist)
                                    {
                                        bestDist = dist;
                                        bestBlue = blue.Shoot;
                                    }
                                }
                            }
                        }
                    }

                    if (bestBlue != null) edge.BlueEdge = bestBlue;
                }
            }
        }

        /// <summary>af_latin_hints_init.</summary>
        public static int HintsInit(AfGlyphHints hints, AfLatinMetrics metrics)
        {
            int mode;
            uint scalerFlags, otherFlags;
            IAfFace face = metrics.Scaler.Face;

            hints.Rescale(metrics);

            // correct x_scale and y_scale if needed, since they may have been modified by MetricsScaleDim above
            hints.XScale = metrics.Axis[AfConst.DimensionHorz].Scale;
            hints.XDelta = metrics.Axis[AfConst.DimensionHorz].Delta;
            hints.YScale = metrics.Axis[AfConst.DimensionVert].Scale;
            hints.YDelta = metrics.Axis[AfConst.DimensionVert].Delta;

            // compute flags depending on render mode, etc.
            mode = metrics.Scaler.RenderMode;

            scalerFlags = hints.ScalerFlags;
            otherFlags = 0;

            // We snap the width of vertical stems for the monochrome and horizontal LCD rendering targets only.
            if (mode == AfConst.RenderModeMono || mode == AfConst.RenderModeLcd) otherFlags |= AfConst.LatinHintsHorzSnap;

            // We snap the width of horizontal stems for the monochrome and vertical LCD rendering targets only.
            if (mode == AfConst.RenderModeMono || mode == AfConst.RenderModeLcdV) otherFlags |= AfConst.LatinHintsVertSnap;

            // We adjust stems to full pixels only if we don't use the `light' mode.
            if (mode != AfConst.RenderModeLight) otherFlags |= AfConst.LatinHintsStemAdjust;

            if (mode == AfConst.RenderModeMono) otherFlags |= AfConst.LatinHintsMono;

            // In `light' hinting mode we disable horizontal hinting completely. We also do it if the face is italic.
            if (mode == AfConst.RenderModeLight || face.IsItalic) scalerFlags |= AfConst.ScalerFlagNoHorizontal;

            hints.ScalerFlags = scalerFlags;
            hints.OtherFlags = otherFlags;

            return 0;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Latin glyph grid-fitting
        // ---------------------------------------------------------------------------------------------------------

        /// <summary>af_latin_snap_width: snap a given width in scaled coordinates to one of the current standard widths.</summary>
        private static int SnapWidth(AfWidth[] widths, int count, int width)
        {
            unchecked
            {
                int best = 64 + 32 + 2;
                int reference = width;
                int scaled;

                for (int n = 0; n < count; n++)
                {
                    int w = widths[n].Cur;
                    int dist = width - w;
                    if (dist < 0) dist = -dist;
                    if (dist < best)
                    {
                        best = dist;
                        reference = w;
                    }
                }

                scaled = FtConst.PixRound(reference);

                if (width >= reference)
                {
                    if (width < scaled + 48) width = reference;
                }
                else
                {
                    if (width > scaled - 48) width = reference;
                }

                return width;
            }
        }

        /// <summary>af_latin_compute_stem_width: compute the snapped width of a given stem.</summary>
        private static int ComputeStemWidth(AfGlyphHints hints, int dim, int width, int baseFlags, int stemFlags)
        {
            unchecked
            {
                var metrics = (AfLatinMetrics)hints.Metrics;
                AfLatinAxis axis = metrics.Axis[dim];
                int dist = width;
                int sign = 0;
                bool vertical = dim == AfConst.DimensionVert;

                if (!hints.DoStemAdjust || axis.ExtraLight) return width;

                if (dist < 0)
                {
                    dist = -width;
                    sign = 1;
                }

                if ((vertical && !hints.DoVertSnap) || (!vertical && !hints.DoHorzSnap))
                {
                    // smooth hinting process: very lightly quantize the stem width

                    // leave the widths of serifs alone
                    if ((stemFlags & AfConst.EdgeSerif) != 0 && vertical && dist < 3 * 64)
                        goto Done_Width;
                    else if ((baseFlags & AfConst.EdgeRound) != 0)
                    {
                        if (dist < 80) dist = 64;
                    }
                    else if (dist < 56) dist = 56;

                    if (axis.WidthCount > 0)
                    {
                        int delta;

                        // compare to standard width
                        delta = dist - axis.Widths[0].Cur;
                        if (delta < 0) delta = -delta;

                        if (delta < 40)
                        {
                            dist = axis.Widths[0].Cur;
                            if (dist < 48) dist = 48;

                            goto Done_Width;
                        }

                        if (dist < 3 * 64)
                        {
                            delta = dist & 63;
                            dist &= -64;

                            if (delta < 10) dist += delta;
                            else if (delta < 32) dist += 10;
                            else if (delta < 54) dist += 54;
                            else dist += delta;
                        }
                        else
                            dist = (dist + 32) & ~63;
                    }
                }
                else
                {
                    // strong hinting process: snap the stem width to integer pixels
                    int orgDist = dist;

                    dist = SnapWidth(axis.Widths, axis.WidthCount, dist);

                    if (vertical)
                    {
                        // in the case of vertical hinting, always round the stem heights to integer pixels
                        if (dist >= 64) dist = (dist + 16) & ~63;
                        else dist = 64;
                    }
                    else
                    {
                        if (hints.DoMono)
                        {
                            // monochrome horizontal hinting: snap widths to integer pixels with a different threshold
                            if (dist < 64) dist = 64;
                            else dist = (dist + 32) & ~63;
                        }
                        else
                        {
                            // for horizontal anti-aliased hinting, we adopt a more subtle approach: we strengthen
                            // small stems, round stems whose size is between 1 and 2 pixels to an integer,
                            // otherwise nothing
                            if (dist < 48) dist = (dist + 64) >> 1;
                            else if (dist < 128)
                            {
                                // We only round to an integer width if the corresponding distortion is less than
                                // 1/4 pixel. Otherwise this makes everything worse since the diagonals, which are
                                // not hinted, appear a lot bolder or thinner than the vertical stems.
                                int delta;

                                dist = (dist + 22) & ~63;
                                delta = dist - orgDist;
                                if (delta < 0) delta = -delta;

                                if (delta >= 16)
                                {
                                    dist = orgDist;
                                    if (dist < 48) dist = (dist + 64) >> 1;
                                }
                            }
                            else
                                // round otherwise to prevent color fringes in LCD mode
                                dist = (dist + 32) & ~63;
                        }
                    }
                }

            Done_Width:
                if (sign != 0) dist = -dist;

                return dist;
            }
        }

        /// <summary>af_latin_align_linked_edge: align one stem edge relative to the previous stem edge.</summary>
        private static void AlignLinkedEdge(AfGlyphHints hints, int dim, AfEdge baseEdge, AfEdge stemEdge)
        {
            unchecked
            {
                int dist = stemEdge.Opos - baseEdge.Opos;
                int fittedWidth = ComputeStemWidth(hints, dim, dist, baseEdge.Flags, stemEdge.Flags);
                stemEdge.Pos = baseEdge.Pos + fittedWidth;
            }
        }

        private static void AlignSerifEdge(AfGlyphHints hints, AfEdge baseEdge, AfEdge serif)
        {
            unchecked { serif.Pos = baseEdge.Pos + (serif.Opos - baseEdge.Opos); }
        }

        /// <summary>af_latin_hint_edges.</summary>
        public static void HintEdges(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfEdge[] edges = axis.Edges;
                int edgeLimit = axis.NumEdges;
                int nEdges;
                int anchor = -1;
                int hasSerifs = 0;

                // we begin by aligning all stems relative to the blue zone if needed -- that's only for horizontal edges
                if (dim == AfConst.DimensionVert && hints.DoBlues)
                {
                    for (int e = 0; e < edgeLimit; e++)
                    {
                        AfEdge edge = edges[e];
                        AfWidth blue;
                        int edge1, edge2;

                        if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                        blue = edge.BlueEdge;
                        edge1 = -1;
                        edge2 = edge.Link;

                        if (blue != null)
                        {
                            edge1 = e;
                        }
                        else if (edge2 >= 0 && edges[edge2].BlueEdge != null)
                        {
                            blue = edges[edge2].BlueEdge;
                            edge1 = edge2;
                            edge2 = e;
                        }

                        if (edge1 < 0) continue;

                        edges[edge1].Pos = blue.Fit;
                        edges[edge1].Flags |= AfConst.EdgeDone;

                        if (edge2 >= 0 && edges[edge2].BlueEdge == null)
                        {
                            AlignLinkedEdge(hints, dim, edges[edge1], edges[edge2]);
                            edges[edge2].Flags |= AfConst.EdgeDone;
                        }

                        if (anchor < 0) anchor = e;
                    }
                }

                // now we will align all stem edges, trying to maintain the relative order of stems in the glyph
                for (int e = 0; e < edgeLimit; e++)
                {
                    AfEdge edge = edges[e];
                    int e2;

                    if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                    // skip all non-stem edges
                    e2 = edge.Link;
                    if (e2 < 0)
                    {
                        hasSerifs++;
                        continue;
                    }

                    AfEdge edge2 = edges[e2];

                    // now align the stem

                    // this should not happen, but it's better to be safe
                    if (edge2.BlueEdge != null)
                    {
                        AlignLinkedEdge(hints, dim, edge2, edge);
                        edge.Flags |= AfConst.EdgeDone;
                        continue;
                    }

                    if (anchor < 0)
                    {
                        int orgLen, orgCenter, curLen;
                        int curPos1, error1, error2, uOff, dOff;

                        orgLen = edge2.Opos - edge.Opos;
                        curLen = ComputeStemWidth(hints, dim, orgLen, edge.Flags, edge2.Flags);

                        if (curLen <= 64) uOff = dOff = 32;
                        else
                        {
                            uOff = 38;
                            dOff = 26;
                        }

                        if (curLen < 96)
                        {
                            orgCenter = edge.Opos + (orgLen >> 1);
                            curPos1 = FtConst.PixRound(orgCenter);

                            error1 = orgCenter - (curPos1 - uOff);
                            if (error1 < 0) error1 = -error1;

                            error2 = orgCenter - (curPos1 + dOff);
                            if (error2 < 0) error2 = -error2;

                            if (error1 < error2) curPos1 -= uOff;
                            else curPos1 += dOff;

                            edge.Pos = curPos1 - curLen / 2;
                            edge2.Pos = edge.Pos + curLen;
                        }
                        else
                            edge.Pos = FtConst.PixRound(edge.Opos);

                        anchor = e;
                        edge.Flags |= AfConst.EdgeDone;

                        AlignLinkedEdge(hints, dim, edge, edge2);
                    }
                    else
                    {
                        int orgPos, orgLen, orgCenter, curLen;
                        int curPos1, curPos2, delta1, delta2;

                        orgPos = edges[anchor].Pos + (edge.Opos - edges[anchor].Opos);
                        orgLen = edge2.Opos - edge.Opos;
                        orgCenter = orgPos + (orgLen >> 1);

                        curLen = ComputeStemWidth(hints, dim, orgLen, edge.Flags, edge2.Flags);

                        if ((edge2.Flags & AfConst.EdgeDone) != 0)
                        {
                            edge.Pos = edge2.Pos - curLen;
                        }
                        else if (curLen < 96)
                        {
                            int uOff, dOff;

                            curPos1 = FtConst.PixRound(orgCenter);

                            if (curLen <= 64) uOff = dOff = 32;
                            else
                            {
                                uOff = 38;
                                dOff = 26;
                            }

                            delta1 = orgCenter - (curPos1 - uOff);
                            if (delta1 < 0) delta1 = -delta1;

                            delta2 = orgCenter - (curPos1 + dOff);
                            if (delta2 < 0) delta2 = -delta2;

                            if (delta1 < delta2) curPos1 -= uOff;
                            else curPos1 += dOff;

                            edge.Pos = curPos1 - curLen / 2;
                            edge2.Pos = curPos1 + curLen / 2;
                        }
                        else
                        {
                            orgPos = edges[anchor].Pos + (edge.Opos - edges[anchor].Opos);
                            orgLen = edge2.Opos - edge.Opos;
                            orgCenter = orgPos + (orgLen >> 1);

                            curLen = ComputeStemWidth(hints, dim, orgLen, edge.Flags, edge2.Flags);

                            curPos1 = FtConst.PixRound(orgPos);
                            delta1 = curPos1 + (curLen >> 1) - orgCenter;
                            if (delta1 < 0) delta1 = -delta1;

                            curPos2 = FtConst.PixRound(orgPos + orgLen) - curLen;
                            delta2 = curPos2 + (curLen >> 1) - orgCenter;
                            if (delta2 < 0) delta2 = -delta2;

                            edge.Pos = delta1 < delta2 ? curPos1 : curPos2;
                            edge2.Pos = edge.Pos + curLen;
                        }

                        edge.Flags |= AfConst.EdgeDone;
                        edge2.Flags |= AfConst.EdgeDone;

                        if (e > 0 && edge.Pos < edges[e - 1].Pos) edge.Pos = edges[e - 1].Pos;
                    }
                }

                // make sure that lowercase m's maintain their symmetry. In general, lowercase m's have six vertical
                // edges if they are sans serif, or twelve if they are with serifs. This implementation is based on
                // that assumption, and seems to work very well with most faces. However, if for a certain face this
                // assumption is not true, the m is just rendered like before. In addition, any stem correction will
                // only be applied to symmetrical glyphs (even if the glyph is not an m), so the potential for
                // unwanted distortion is relatively low. We don't handle horizontal edges since we can't easily
                // assure that the third (lowest) stem aligns with the base line; it might end up one pixel higher or lower.
                nEdges = edgeLimit;
                if (dim == AfConst.DimensionHorz && (nEdges == 6 || nEdges == 12))
                {
                    AfEdge edge1, edge2, edge3;
                    int dist1, dist2, span, delta;

                    if (nEdges == 6)
                    {
                        edge1 = edges[0];
                        edge2 = edges[2];
                        edge3 = edges[4];
                    }
                    else
                    {
                        edge1 = edges[1];
                        edge2 = edges[5];
                        edge3 = edges[9];
                    }

                    dist1 = edge2.Opos - edge1.Opos;
                    dist2 = edge3.Opos - edge2.Opos;

                    span = dist1 - dist2;
                    if (span < 0) span = -span;

                    if (span < 8)
                    {
                        delta = edge3.Pos - (2 * edge2.Pos - edge1.Pos);
                        edge3.Pos -= delta;
                        if (edge3.Link >= 0) edges[edge3.Link].Pos -= delta;

                        // move the serifs along with the stem
                        if (nEdges == 12)
                        {
                            edges[8].Pos -= delta;
                            edges[11].Pos -= delta;
                        }

                        edge3.Flags |= AfConst.EdgeDone;
                        if (edge3.Link >= 0) edges[edge3.Link].Flags |= AfConst.EdgeDone;
                    }
                }

                if (hasSerifs != 0 || anchor < 0)
                {
                    // now hint the remaining edges (serifs and single) in order to complete our processing
                    for (int e = 0; e < edgeLimit; e++)
                    {
                        AfEdge edge = edges[e];
                        int delta;

                        if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                        delta = 1000;

                        if (edge.Serif >= 0)
                        {
                            delta = edges[edge.Serif].Opos - edge.Opos;
                            if (delta < 0) delta = -delta;
                        }

                        if (delta < 64 + 16)
                        {
                            AlignSerifEdge(hints, edges[edge.Serif], edge);
                        }
                        else if (anchor < 0)
                        {
                            edge.Pos = FtConst.PixRound(edge.Opos);
                            anchor = e;
                        }
                        else
                        {
                            int before, after;

                            for (before = e - 1; before >= 0; before--)
                                if ((edges[before].Flags & AfConst.EdgeDone) != 0) break;

                            for (after = e + 1; after < edgeLimit; after++)
                                if ((edges[after].Flags & AfConst.EdgeDone) != 0) break;

                            if (before >= 0 && before < e && after < edgeLimit && after > e)
                            {
                                if (edges[after].Opos == edges[before].Opos) edge.Pos = edges[before].Pos;
                                else
                                    edge.Pos = edges[before].Pos +
                                               FtCalc.FT_MulDiv(edge.Opos - edges[before].Opos,
                                                                edges[after].Pos - edges[before].Pos,
                                                                edges[after].Opos - edges[before].Opos);
                            }
                            else
                            {
                                edge.Pos = edges[anchor].Pos + ((edge.Opos - edges[anchor].Opos + 16) & ~31);
                            }
                        }

                        edge.Flags |= AfConst.EdgeDone;

                        if (e > 0 && edge.Pos < edges[e - 1].Pos) edge.Pos = edges[e - 1].Pos;

                        if (e + 1 < edgeLimit && (edges[e + 1].Flags & AfConst.EdgeDone) != 0 && edge.Pos > edges[e + 1].Pos)
                            edge.Pos = edges[e + 1].Pos;
                    }
                }
            }
        }

        /// <summary>af_latin_hints_apply.</summary>
        public static int HintsApply(AfGlyphHints hints, FtOutline outline, AfLatinMetrics metrics)
        {
            int error = hints.Reload(outline);
            if (error != 0) return error;

            // analyze glyph outline
            if (hints.DoHorizontal)
            {
                error = DetectFeatures(hints, AfConst.DimensionHorz);
                if (error != 0) return error;
            }

            if (hints.DoVertical)
            {
                error = DetectFeatures(hints, AfConst.DimensionVert);
                if (error != 0) return error;

                ComputeBlueEdges(hints, metrics);
            }

            // grid-fit the outline
            for (int dim = 0; dim < AfConst.DimensionMax; dim++)
            {
                if ((dim == AfConst.DimensionHorz && hints.DoHorizontal) || (dim == AfConst.DimensionVert && hints.DoVertical))
                {
                    HintEdges(hints, dim);
                    hints.AlignEdgePoints(dim);
                    hints.AlignStrongPoints(dim);
                    hints.AlignWeakPoints(dim);
                }
            }

            hints.Save(outline);
            return error;
        }
    }
}
