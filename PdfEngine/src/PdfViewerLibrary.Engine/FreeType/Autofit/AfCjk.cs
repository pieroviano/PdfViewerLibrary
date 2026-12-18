// Ported from FreeType 2.4.3 src/autofit/afcjk.h and afcjk.c (FreeType 2.4.3, commit a5a32c15). The algorithm is based
// on akito's autohint patch (http://www.kde.gr.jp/~akito/patch/freetype2/), as the original file says.
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// AF_CONFIG_OPTION_CJK is defined in the default ftoption.h. AF_USE_WARPER is not (see AfTypes.cs), so the warper
// branches are not ported; the `#if 0 fixedpitch` block of af_cjk_hint_edges is dead code and is not ported either.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>The CJK script analyser.</summary>
    public sealed class AfCjkScriptClass : AfScriptClass
    {
        public static readonly AfCjkScriptClass Instance = new AfCjkScriptClass();

        private static readonly uint[] Ranges =
        {
            0x2E80, 0x2EFF,   // CJK Radicals Supplement
            0x2F00, 0x2FDF,   // Kangxi Radicals
            0x3000, 0x303F,   // CJK Symbols and Punctuation
            0x3040, 0x309F,   // Hiragana
            0x30A0, 0x30FF,   // Katakana
            0x3100, 0x312F,   // Bopomofo
            0x3130, 0x318F,   // Hangul Compatibility Jamo
            0x31A0, 0x31BF,   // Bopomofo Extended
            0x31C0, 0x31EF,   // CJK Strokes
            0x31F0, 0x31FF,   // Katakana Phonetic Extensions
            0x3200, 0x32FF,   // Enclosed CJK Letters and Months
            0x3300, 0x33FF,   // CJK Compatibility
            0x3400, 0x4DBF,   // CJK Unified Ideographs Extension A
            0x4DC0, 0x4DFF,   // Yijing Hexagram Symbols
            0x4E00, 0x9FFF,   // CJK Unified Ideographs
            0xF900, 0xFAFF,   // CJK Compatibility Ideographs
            0xFE30, 0xFE4F,   // CJK Compatibility Forms
            0xFF00, 0xFFEF,   // Halfwidth and Fullwidth Forms
            0x20000, 0x2A6DF, // CJK Unified Ideographs Extension B
            0x2F800, 0x2FA1F, // CJK Compatibility Ideographs Supplement
            0, 0
        };

        public override int Script { get { return AfConst.ScriptCjk; } }
        public override uint[] UniRanges { get { return Ranges; } }
        public override AfScriptMetrics NewMetrics() { return new AfLatinMetrics(); }
        public override bool HasMetricsInit { get { return true; } }
        public override bool HasMetricsScale { get { return true; } }
        public override bool HasHintsInit { get { return true; } }
        public override bool HasHintsApply { get { return true; } }

        public override void MetricsInit(AfScriptMetrics metrics, IAfFace face) { AfCjk.MetricsInit((AfLatinMetrics)metrics, face); }
        public override void MetricsScale(AfScriptMetrics metrics, AfScaler scaler) { AfCjk.MetricsScale((AfLatinMetrics)metrics, scaler); }
        public override int HintsInit(AfGlyphHints hints, AfScriptMetrics metrics) { return AfCjk.HintsInit(hints, (AfLatinMetrics)metrics); }
        public override int HintsApply(AfGlyphHints hints, FtOutline outline, AfScriptMetrics metrics) { return AfCjk.HintsApply(hints, outline, (AfLatinMetrics)metrics); }
    }

    internal static class AfCjk
    {
        public static void MetricsInit(AfLatinMetrics metrics, IAfFace face)
        {
            object oldmap = face.GetCharmap();

            metrics.UnitsPerEm = face.UnitsPerEm;

            // TODO are there blues?
            if (face.SelectCharmap(AfEncoding.Unicode))
            {
                // latin's version would suffice
                AfLatin.MetricsInitWidths(metrics, face, 0x7530);
                AfLatin.MetricsCheckDigits(metrics, face);
            }

            face.SetCharmap(oldmap);
        }

        private static void MetricsScaleDim(AfLatinMetrics metrics, AfScaler scaler, int dim)
        {
            AfLatinAxis axis = metrics.Axis[dim];

            if (dim == AfConst.DimensionHorz)
            {
                axis.Scale = scaler.XScale;
                axis.Delta = scaler.XDelta;
            }
            else
            {
                axis.Scale = scaler.YScale;
                axis.Delta = scaler.YDelta;
            }
        }

        public static void MetricsScale(AfLatinMetrics metrics, AfScaler scaler)
        {
            metrics.Scaler.CopyFrom(scaler);

            MetricsScaleDim(metrics, scaler, AfConst.DimensionHorz);
            MetricsScaleDim(metrics, scaler, AfConst.DimensionVert);
        }

        // ---------------------------------------------------------------------------------------------------------
        // CJK glyph analysis
        // ---------------------------------------------------------------------------------------------------------

        private static int ComputeSegments(AfGlyphHints hints, int dim)
        {
            AfAxisHints axis = hints.Axis[dim];

            // FreeType 2.4.3 computes segment_limit before af_latin_hints_compute_segments runs, so the loop below
            // covers the segments left from before (none after a reload): reproduced on purpose
            int segmentLimit = axis.NumSegments;

            int error = AfLatin.ComputeSegments(hints, dim);
            if (error != 0) return error;

            // a segment is round if it doesn't have successive on-curve points.
            for (int s = 0; s < segmentLimit; s++)
            {
                AfSegment seg = axis.Segments[s];
                int pt = seg.First;
                int last = seg.Last;
                int f0 = hints.Points[pt].Flags & AfConst.FlagControl;
                int f1;

                seg.Flags &= ~AfConst.EdgeRound;

                for (; pt != last; f0 = f1)
                {
                    pt = hints.Points[pt].Next;
                    f1 = hints.Points[pt].Flags & AfConst.FlagControl;

                    if (f0 == 0 && f1 == 0) break;

                    if (pt == last) seg.Flags |= AfConst.EdgeRound;
                }
            }

            return FtErr.Ok;
        }

        private static void LinkSegments(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfSegment[] segments = axis.Segments;
                int limit = axis.NumSegments;
                int majorDir = axis.MajorDir;
                var metrics = (AfLatinMetrics)hints.Metrics;
                int lenThreshold;
                int distThreshold;

                lenThreshold = metrics.Constant(8);

                distThreshold = dim == AfConst.DimensionHorz ? hints.XScale : hints.YScale;
                distThreshold = FtCalc.FT_DivFix(64 * 3, distThreshold);

                // now compare each segment to the others
                for (int i1 = 0; i1 < limit; i1++)
                {
                    AfSegment seg1 = segments[i1];

                    // the fake segments are for metrics hinting only
                    if (seg1.First == seg1.Last) continue;

                    if (seg1.Dir != majorDir) continue;

                    for (int i2 = 0; i2 < limit; i2++)
                    {
                        AfSegment seg2 = segments[i2];

                        if (i2 != i1 && seg1.Dir + seg2.Dir == 0)
                        {
                            int dist = seg2.Pos - seg1.Pos;

                            if (dist < 0) continue;

                            {
                                int min = seg1.MinCoord;
                                int max = seg1.MaxCoord;
                                int len;

                                if (min < seg2.MinCoord) min = seg2.MinCoord;
                                if (max > seg2.MaxCoord) max = seg2.MaxCoord;

                                len = max - min;
                                if (len >= lenThreshold)
                                {
                                    if (dist * 8 < seg1.Score * 9 && (dist * 8 < seg1.Score * 7 || seg1.Len < len))
                                    {
                                        seg1.Score = dist;
                                        seg1.Len = len;
                                        seg1.Link = i2;
                                    }

                                    if (dist * 8 < seg2.Score * 9 && (dist * 8 < seg2.Score * 7 || seg2.Len < len))
                                    {
                                        seg2.Score = dist;
                                        seg2.Len = len;
                                        seg2.Link = i1;
                                    }
                                }
                            }
                        }
                    }
                }

                // now compute the `serif' segments
                //
                // In Hanzi, some strokes are wider on one or both of the ends. We either identify the stems on the
                // ends as serifs or remove the linkage, depending on the length of the stems.
                {
                    for (int i1 = 0; i1 < limit; i1++)
                    {
                        AfSegment seg1 = segments[i1];
                        int l1 = seg1.Link;

                        if (l1 < 0 || segments[l1].Link != i1 || segments[l1].Pos <= seg1.Pos) continue;

                        AfSegment link1 = segments[l1];

                        if (seg1.Score >= distThreshold) continue;

                        for (int i2 = 0; i2 < limit; i2++)
                        {
                            AfSegment seg2 = segments[i2];

                            if (seg2.Pos > seg1.Pos || i1 == i2) continue;

                            int l2 = seg2.Link;
                            if (l2 < 0 || segments[l2].Link != i2 || segments[l2].Pos < link1.Pos) continue;

                            AfSegment link2 = segments[l2];

                            if (seg1.Pos == seg2.Pos && link1.Pos == link2.Pos) continue;

                            if (seg2.Score <= seg1.Score || seg1.Score * 4 <= seg2.Score) continue;

                            // seg2 < seg1 < link1 < link2
                            if (seg1.Len >= seg2.Len * 3)
                            {
                                for (int sg = 0; sg < limit; sg++)
                                {
                                    AfSegment seg = segments[sg];
                                    int link = seg.Link;

                                    if (link == i2)
                                    {
                                        seg.Link = -1;
                                        seg.Serif = l1;
                                    }
                                    else if (link == l2)
                                    {
                                        seg.Link = -1;
                                        seg.Serif = i1;
                                    }
                                }
                            }
                            else
                            {
                                seg1.Link = -1;
                                link1.Link = -1;
                                break;
                            }
                        }
                    }
                }

                for (int i1 = 0; i1 < limit; i1++)
                {
                    AfSegment seg1 = segments[i1];
                    int i2 = seg1.Link;

                    if (i2 >= 0)
                    {
                        AfSegment seg2 = segments[i2];

                        seg2.NumLinked++;
                        if (seg2.Link != i1)
                        {
                            seg1.Link = -1;

                            if (seg2.Score < distThreshold || seg1.Score < seg2.Score * 4) seg1.Serif = seg2.Link;
                            else seg2.NumLinked--;
                        }
                    }
                }
            }
        }

        private static int SegmentDist(AfSegment a, AfSegment b)
        {
            return a.Pos > b.Pos ? a.Pos - b.Pos : b.Pos - a.Pos;
        }

        private static int ComputeEdges(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                var metrics = (AfLatinMetrics)hints.Metrics;
                AfLatinAxis laxis = metrics.Axis[dim];
                AfSegment[] segments = axis.Segments;
                int segmentLimit = axis.NumSegments;
                int scale;
                int edgeDistanceThreshold;

                axis.NumEdges = 0;

                scale = dim == AfConst.DimensionHorz ? hints.XScale : hints.YScale;

                // We begin by generating a sorted table of edges for the current direction. To do so, we simply scan
                // each segment and try to find an edge in our table that corresponds to its position. If no edge is
                // found, we create and insert a new edge in the sorted table. Otherwise, we simply add the segment
                // to the edge's list which is then processed in the second step to compute the edge's properties.
                // Note that the edges table is sorted along the segment/edge position.
                edgeDistanceThreshold = FtCalc.FT_MulFix(laxis.EdgeDistanceThreshold, scale);
                if (edgeDistanceThreshold > 64 / 4) edgeDistanceThreshold = FtCalc.FT_DivFix(64 / 4, scale);
                else edgeDistanceThreshold = laxis.EdgeDistanceThreshold;

                for (int s = 0; s < segmentLimit; s++)
                {
                    AfSegment seg = segments[s];
                    int found = -1;
                    int best = 0xFFFF;

                    // look for an edge corresponding to the segment
                    for (int ee = 0; ee < axis.NumEdges; ee++)
                    {
                        AfEdge edge = axis.Edges[ee];
                        int dist;

                        if (edge.Dir != seg.Dir) continue;

                        dist = seg.Pos - edge.Fpos;
                        if (dist < 0) dist = -dist;

                        if (dist < edgeDistanceThreshold && dist < best)
                        {
                            int link = seg.Link;

                            // check whether all linked segments of the candidate edge can make a single edge.
                            if (link >= 0)
                            {
                                int seg1 = edge.First;
                                int dist2 = 0;

                                do
                                {
                                    int link1 = segments[seg1].Link;

                                    if (link1 >= 0)
                                    {
                                        dist2 = SegmentDist(segments[link], segments[link1]);
                                        if (dist2 >= edgeDistanceThreshold) break;
                                    }
                                } while ((seg1 = segments[seg1].EdgeNext) != edge.First);

                                if (dist2 >= edgeDistanceThreshold) continue;
                            }

                            best = dist;
                            found = ee;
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
                        edge.Opos = edge.Pos = FtCalc.FT_MulFix(seg.Pos, scale);
                        seg.EdgeNext = s;
                        edge.Dir = seg.Dir;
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

                // Good, we now compute each edge's properties according to segments found on its position.
                // Basically, these are as follows: the edge's main direction; stem edge, serif edge or both (which
                // defaults to stem then); rounded edge, straight or both (which defaults to straight); link for edge.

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

                    // now compute each edge properties
                    for (int e = 0; e < edgeLimit; e++)
                    {
                        AfEdge edge = edges[e];
                        int isRound = 0;     // does it contain round segments?
                        int isStraight = 0;  // does it contain straight segments?

                        int sg = edge.First;

                        do
                        {
                            AfSegment seg = segments[sg];
                            bool isSerif;

                            // check for roundness of segment
                            if ((seg.Flags & AfConst.EdgeRound) != 0) isRound++;
                            else isStraight++;

                            // check for links -- if seg->serif is set, then seg->link must be ignored
                            isSerif = seg.Serif >= 0 && segments[seg.Serif].Edge != e;

                            if (seg.Link >= 0 || isSerif)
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

                                    int segDelta = SegmentDist(seg, segments[seg2]);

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

                        // get rid of serifs if link is set
                        // XXX: This gets rid of many unpleasant artefacts! Example: the `c' in cour.pfa at size 13
                        if (edge.Serif >= 0 && edge.Link >= 0) edge.Serif = -1;
                    }
                }

                return FtErr.Ok;
            }
        }

        private static int DetectFeatures(AfGlyphHints hints, int dim)
        {
            int error = ComputeSegments(hints, dim);
            if (error == 0)
            {
                LinkSegments(hints, dim);
                error = ComputeEdges(hints, dim);
            }
            return error;
        }

        /// <summary>af_cjk_hints_init.</summary>
        public static int HintsInit(AfGlyphHints hints, AfLatinMetrics metrics)
        {
            int mode;
            uint scalerFlags, otherFlags;

            hints.Rescale(metrics);

            // correct x_scale and y_scale when needed, since they may have been modified by MetricsScaleDim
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

            scalerFlags |= AfConst.ScalerFlagNoAdvance;

            hints.ScalerFlags = scalerFlags;
            hints.OtherFlags = otherFlags;

            return 0;
        }

        // ---------------------------------------------------------------------------------------------------------
        // CJK glyph grid-fitting
        // ---------------------------------------------------------------------------------------------------------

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

        private static int ComputeStemWidth(AfGlyphHints hints, int dim, int width, int baseFlags, int stemFlags)
        {
            unchecked
            {
                var metrics = (AfLatinMetrics)hints.Metrics;
                AfLatinAxis axis = metrics.Axis[dim];
                int dist = width;
                int sign = 0;
                bool vertical = dim == AfConst.DimensionVert;

                if (!hints.DoStemAdjust) return width;

                if (dist < 0)
                {
                    dist = -width;
                    sign = 1;
                }

                if ((vertical && !hints.DoVertSnap) || (!vertical && !hints.DoHorzSnap))
                {
                    // smooth hinting process: very lightly quantize the stem width
                    if (axis.WidthCount > 0)
                    {
                        if (Math.Abs(dist - axis.Widths[0].Cur) < 40)
                        {
                            dist = axis.Widths[0].Cur;
                            if (dist < 48) dist = 48;

                            goto Done_Width;
                        }
                    }

                    if (dist < 54) dist += (54 - dist) / 2;
                    else if (dist < 3 * 64)
                    {
                        int delta;

                        delta = dist & 63;
                        dist &= -64;

                        if (delta < 10) dist += delta;
                        else if (delta < 22) dist += 10;
                        else if (delta < 42) dist += delta;
                        else if (delta < 54) dist += 54;
                        else dist += delta;
                    }
                }
                else
                {
                    // strong hinting process: snap the stem width to integer pixels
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
                            else if (dist < 128) dist = (dist + 22) & ~63;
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

        private static void AlignLinkedEdge(AfGlyphHints hints, int dim, AfEdge baseEdge, AfEdge stemEdge)
        {
            unchecked
            {
                int dist = stemEdge.Opos - baseEdge.Opos;
                int fittedWidth = ComputeStemWidth(hints, dim, dist, baseEdge.Flags, stemEdge.Flags);
                stemEdge.Pos = baseEdge.Pos + fittedWidth;
            }
        }

        private static void AlignSerifEdge(AfEdge baseEdge, AfEdge serif)
        {
            unchecked { serif.Pos = baseEdge.Pos + (serif.Opos - baseEdge.Opos); }
        }

        private const int LightModeMaxHorzGap = 9;
        private const int LightModeMaxVertGap = 15;
        private const int LightModeMaxDeltaAbs = 14;

        private static int HintNormalStem(AfGlyphHints hints, AfEdge edge, AfEdge edge2, int anchor, int dim)
        {
            unchecked
            {
                int orgLen, curLen, orgCenter;
                int curPos1, curPos2;
                int dOff1, uOff1, dOff2, uOff2, delta;
                int offset;
                int threshold = 64;

                if (!hints.DoStemAdjust)
                {
                    if ((edge.Flags & AfConst.EdgeRound) != 0 && (edge2.Flags & AfConst.EdgeRound) != 0)
                    {
                        if (dim == AfConst.DimensionVert) threshold = 64 - LightModeMaxHorzGap;
                        else threshold = 64 - LightModeMaxVertGap;
                    }
                    else
                    {
                        if (dim == AfConst.DimensionVert) threshold = 64 - LightModeMaxHorzGap / 3;
                        else threshold = 64 - LightModeMaxVertGap / 3;
                    }
                }

                orgLen = edge2.Opos - edge.Opos;
                curLen = ComputeStemWidth(hints, dim, orgLen, edge.Flags, edge2.Flags);

                orgCenter = (edge.Opos + edge2.Opos) / 2 + anchor;
                curPos1 = orgCenter - curLen / 2;
                curPos2 = curPos1 + curLen;
                dOff1 = curPos1 - FtConst.PixFloor(curPos1);
                dOff2 = curPos2 - FtConst.PixFloor(curPos2);
                uOff1 = 64 - dOff1;
                uOff2 = 64 - dOff2;
                delta = 0;

                if (dOff1 == 0 || dOff2 == 0) goto Exit;

                if (curLen <= threshold)
                {
                    if (dOff2 < curLen)
                    {
                        if (uOff1 <= dOff2) delta = uOff1;
                        else delta = -dOff2;
                    }

                    goto Exit;
                }

                if (threshold < 64)
                {
                    if (dOff1 >= threshold || uOff1 >= threshold || dOff2 >= threshold || uOff2 >= threshold)
                        goto Exit;
                }

                offset = curLen % 64;

                if (offset < 32)
                {
                    if (uOff1 <= offset || dOff2 <= offset) goto Exit;
                }
                else
                    offset = 64 - threshold;

                dOff1 = threshold - uOff1;
                uOff1 = uOff1 - offset;
                uOff2 = threshold - dOff2;
                dOff2 = dOff2 - offset;

                if (dOff1 <= uOff1) uOff1 = -dOff1;
                if (dOff2 <= uOff2) uOff2 = -dOff2;

                if (Math.Abs(uOff1) <= Math.Abs(uOff2)) delta = uOff1;
                else delta = uOff2;

            Exit:
                if (!hints.DoStemAdjust)
                {
                    if (delta > LightModeMaxDeltaAbs) delta = LightModeMaxDeltaAbs;
                    else if (delta < -LightModeMaxDeltaAbs) delta = -LightModeMaxDeltaAbs;
                }

                curPos1 += delta;

                if (edge.Opos < edge2.Opos)
                {
                    edge.Pos = curPos1;
                    edge2.Pos = curPos1 + curLen;
                }
                else
                {
                    edge.Pos = curPos1 + curLen;
                    edge2.Pos = curPos1;
                }

                return delta;
            }
        }

        private static void HintEdges(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfEdge[] edges = axis.Edges;
                int edgeLimit = axis.NumEdges;
                int nEdges;
                int anchor = -1;
                int delta = 0;
                int skipped = 0;

                // now we align all stem edges.
                for (int e = 0; e < edgeLimit; e++)
                {
                    AfEdge edge = edges[e];
                    int e2;

                    if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                    // skip all non-stem edges
                    e2 = edge.Link;
                    if (e2 < 0)
                    {
                        skipped++;
                        continue;
                    }

                    AfEdge edge2 = edges[e2];

                    // now align the stem
                    if (e2 < e)
                    {
                        AlignLinkedEdge(hints, dim, edge2, edge);
                        edge.Flags |= AfConst.EdgeDone;
                        continue;
                    }

                    if (dim != AfConst.DimensionVert && anchor < 0)
                        delta = HintNormalStem(hints, edge, edge2, 0, AfConst.DimensionHorz);
                    else
                        HintNormalStem(hints, edge, edge2, delta, dim);

                    anchor = e;

                    edge.Flags |= AfConst.EdgeDone;
                    edge2.Flags |= AfConst.EdgeDone;
                }

                // make sure that lowercase m's maintain their symmetry (see af_latin_hint_edges)
                nEdges = edgeLimit;
                if (dim == AfConst.DimensionHorz && (nEdges == 6 || nEdges == 12))
                {
                    int i1, i2, i3;
                    int dist1, dist2, span;

                    if (nEdges == 6)
                    {
                        i1 = 0;
                        i2 = 2;
                        i3 = 4;
                    }
                    else
                    {
                        i1 = 1;
                        i2 = 5;
                        i3 = 9;
                    }

                    AfEdge edge1 = edges[i1], edge2 = edges[i2], edge3 = edges[i3];

                    dist1 = edge2.Opos - edge1.Opos;
                    dist2 = edge3.Opos - edge2.Opos;

                    span = dist1 - dist2;
                    if (span < 0) span = -span;

                    if (edge1.Link == i1 + 1 && edge2.Link == i2 + 1 && edge3.Link == i3 + 1 && span < 8)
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

                if (skipped == 0) return;

                // now hint the remaining edges (serifs and single) in order to complete our processing
                for (int e = 0; e < edgeLimit; e++)
                {
                    AfEdge edge = edges[e];

                    if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                    if (edge.Serif >= 0)
                    {
                        AlignSerifEdge(edges[edge.Serif], edge);
                        edge.Flags |= AfConst.EdgeDone;
                        skipped--;
                    }
                }

                if (skipped == 0) return;

                for (int e = 0; e < edgeLimit; e++)
                {
                    AfEdge edge = edges[e];
                    int before, after;

                    if ((edge.Flags & AfConst.EdgeDone) != 0) continue;

                    before = after = e;

                    while (--before >= 0)
                        if ((edges[before].Flags & AfConst.EdgeDone) != 0) break;

                    while (++after < edgeLimit)
                        if ((edges[after].Flags & AfConst.EdgeDone) != 0) break;

                    if (before >= 0 || after < edgeLimit)
                    {
                        if (before < 0) AlignSerifEdge(edges[after], edge);
                        else if (after >= edgeLimit) AlignSerifEdge(edges[before], edge);
                        else
                        {
                            if (edges[after].Fpos == edges[before].Fpos) edge.Pos = edges[before].Pos;
                            else
                                edge.Pos = edges[before].Pos +
                                           FtCalc.FT_MulDiv(edge.Fpos - edges[before].Fpos,
                                                            edges[after].Pos - edges[before].Pos,
                                                            edges[after].Fpos - edges[before].Fpos);
                        }
                    }
                }
            }
        }

        private static void AlignEdgePoints(AfGlyphHints hints, int dim)
        {
            unchecked
            {
                AfAxisHints axis = hints.Axis[dim];
                AfEdge[] edges = axis.Edges;
                AfSegment[] segments = axis.Segments;
                AfPoint[] points = hints.Points;
                bool snapping = (dim == AfConst.DimensionHorz && hints.DoHorzSnap) || (dim == AfConst.DimensionVert && hints.DoVertSnap);

                for (int e = 0; e < axis.NumEdges; e++)
                {
                    AfEdge edge = edges[e];

                    // move the points of each segment in each edge to the edge's position
                    int sg = edge.First;

                    if (snapping)
                    {
                        do
                        {
                            int point = segments[sg].First;

                            for (; ; )
                            {
                                if (dim == AfConst.DimensionHorz)
                                {
                                    points[point].X = edge.Pos;
                                    points[point].Flags |= AfConst.FlagTouchX;
                                }
                                else
                                {
                                    points[point].Y = edge.Pos;
                                    points[point].Flags |= AfConst.FlagTouchY;
                                }

                                if (point == segments[sg].Last) break;

                                point = points[point].Next;
                            }

                            sg = segments[sg].EdgeNext;
                        } while (sg != edge.First);
                    }
                    else
                    {
                        int delta = edge.Pos - edge.Opos;

                        do
                        {
                            int point = segments[sg].First;

                            for (; ; )
                            {
                                if (dim == AfConst.DimensionHorz)
                                {
                                    points[point].X += delta;
                                    points[point].Flags |= AfConst.FlagTouchX;
                                }
                                else
                                {
                                    points[point].Y += delta;
                                    points[point].Flags |= AfConst.FlagTouchY;
                                }

                                if (point == segments[sg].Last) break;

                                point = points[point].Next;
                            }

                            sg = segments[sg].EdgeNext;
                        } while (sg != edge.First);
                    }
                }
            }
        }

        /// <summary>af_cjk_hints_apply.</summary>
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
            }

            // grid-fit the outline
            for (int dim = 0; dim < AfConst.DimensionMax; dim++)
            {
                if ((dim == AfConst.DimensionHorz && hints.DoHorizontal) || (dim == AfConst.DimensionVert && hints.DoVertical))
                {
                    HintEdges(hints, dim);
                    AlignEdgePoints(hints, dim);
                    hints.AlignStrongPoints(dim);
                    hints.AlignWeakPoints(dim);
                }
            }

            hints.Save(outline);
            return error;
        }
    }
}
