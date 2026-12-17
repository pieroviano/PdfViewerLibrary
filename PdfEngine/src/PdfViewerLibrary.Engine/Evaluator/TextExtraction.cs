// Ported from pdf.js src/core/text_extraction.js (inferTracking, inferSpaces, makeTextItem, splitBidiRun, getBidiRun,
// followsOnBaseline, getLineOrder, sortRunsOnBaseline, isNextTo, touchesEnd, appendItem, appendUnorderedItem,
// dropFilledSpaces, appendLineEntry, getLeadingSpace, getLineGroup, makeLineGroup, getLineGroupBounds,
// trimSpaceToGroupGap, markLineEnd, layoutBidiLines, TextExtraction) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine. The glyph to run grouping is in TextRuns.cs.
//
// Left out, because they fit the spans to the fonts generated for the browser text layer and need their metrics (pdf.js
// only runs them when TextExtraction has an idFactory, i.e. text layer fonts): mergeRuns, mergeEntries, compactSpaces,
// attachSpace, layoutRun, layoutSpan, fitSpan, fitSpacing, widthFittedItem, the letterSpacing/wordSpacing/
// textLayerAdvance/textLayerStr/textLayerLigature properties and the textLayerFont style. Also left out: the
// intersector (text selection hit testing) and the structure tree /ActualText (loadStructActualText). The paths of
// the remaining code which consult the font metrics (getMetrics) take their metrics-less branch, as in pdf.js without
// an idFactory. The layout result is the one pdf.js gives to getTextContent consumers without text layer fonts.
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal delegate void SplitFn(List<int> levels, int start, Action<LayoutEntry, int> append);

    /// <summary>
    /// An entry of the reading order layout: a bidi run, a marked content marker, an end of line item, a space, or a
    /// group of entries (the plain objects of text_extraction.js).
    /// </summary>
    internal sealed class LayoutEntry
    {
        public TextItem Item;
        public TextItem Plain;
        public TextMarkedContent Marker;
        public string Type;
        public TextItem LeadingSpace;
        public bool HasEOL;
        public TextRun Run;
        public bool Unmirrored;
        public List<string> Types;
        public BidiContext BidiContext;
        public List<TextRunGlyph> BidiParts;
        public SplitFn Split;
        public Action Reverse;
        public List<LayoutEntry> Group;
        public LayoutEntry Begin;
        public LayoutEntry End;
        public Action SortOnBaseline;
        public bool HasRTL;

        public string Id
        {
            get { return Marker != null ? Marker.Id : null; }
        }

        /// <summary>The object to output: the item, the end of line item or the marker.</summary>
        public object Output
        {
            get { return (object)Item ?? (object)Plain ?? Marker; }
        }

        public void AssignFrom(LayoutEntry other)
        {
            Item = other.Item;
            LeadingSpace = other.LeadingSpace;
            HasEOL = other.HasEOL;
            Run = other.Run;
            Unmirrored = other.Unmirrored;
            Type = other.Type;
            Types = other.Types;
            BidiContext = other.BidiContext;
            BidiParts = other.BidiParts;
            Split = other.Split;
            Reverse = other.Reverse;
        }
    }

    internal static class TextLayout
    {
        private static readonly LayoutEntry LineEnd = new LayoutEntry();

        // ---- Space inference ----

        private static double GetGap(TextRunGlyph left, TextRunGlyph right)
        {
            return TextUtil.GetGap(left, right);
        }

        private sealed class Bin
        {
            public string Left, Right;
            public int Count;
            public bool DifferentPairs;
        }

        public static double InferTracking(List<TextRunGlyph> glyphs, int start, int end, double threshold)
        {
            var bins = new Dictionary<double, Bin>();
            var order = new List<double>();
            int samples = 0;
            for (int i = start + 1; i < end; i++)
            {
                TextRunGlyph left = glyphs[i - 1], right = glyphs[i];
                if (right.Space)
                {
                    continue;
                }
                double gap = GetGap(left, right) - left.CharSpacing;
                double value = TextUtil.RoundTextGap(gap);
                Bin bin;
                if (bins.TryGetValue(value, out bin))
                {
                    bin.Count++;
                    bin.DifferentPairs = bin.DifferentPairs || left.Unicode != bin.Left || right.Unicode != bin.Right;
                }
                else
                {
                    bins[value] = new Bin { Left = left.Unicode, Right = right.Unicode, Count = 1, DifferentPairs = false };
                    order.Add(value);
                }
                samples++;
            }

            // Prefer the gap closest to zero when two bins are equally frequent.
            double best = 0;
            int count = 0;
            foreach (double gap in order)
            {
                int frequency = bins[gap].Count;
                if (frequency > count || (frequency == count && Math.Abs(gap) < Math.Abs(best)))
                {
                    best = gap;
                    count = frequency;
                }
            }
            // A repeated pair alone is evidence of kerning. Repeated narrow gaps between different pairs are tracking.
            if (best == 0 || double.IsNaN(best) || count < 2 || !bins[best].DifferentPairs)
            {
                return 0;
            }
            if (Math.Abs(best) <= threshold)
            {
                return best;
            }
            // For wider gaps, look for a separate group of even wider word spaces.
            bool wider = false;
            foreach (double gap in order)
            {
                if (gap > best + threshold)
                {
                    wider = true;
                    break;
                }
            }
            double maxTracking = wider ? 2.5 * threshold : 1.5 * threshold;
            return best > 0 && best < maxTracking && 2 * count >= samples ? best : 0;
        }

        public static void InferSpaces(TextRun run)
        {
            List<TextRunGlyph> glyphs = run.Glyphs;
            double? spaceWidth = run.SpaceWidth;
            if (glyphs.Count < 2)
            {
                return;
            }
            for (int start = 0, end; start < glyphs.Count; start = end)
            {
                end = start + 1;
                while (end < glyphs.Count && !glyphs[end].TrackingStart)
                {
                    end++;
                }
                double tracking = spaceWidth == null
                    ? 0
                    : InferTracking(glyphs, start, end, TextUtil.GetSpaceThreshold(spaceWidth, 0, 0));
                for (int i = Math.Max(1, start); i < end; i++)
                {
                    TextRunGlyph left = glyphs[i - 1], right = glyphs[i];
                    double gap = GetGap(left, right);
                    // A line-positioning operator starts a new tracking measurement. There is no inferred tracking across
                    // the boundary between measurements.
                    double pairTracking = i == start ? 0 : tracking;
                    right.Space = TextUtil.IsSpaceGap(gap, left.CharSpacing, right.Space, spaceWidth, left.Advance,
                        right.Advance, pairTracking);
                }
            }
        }

        // ---- Bidi runs ----

        private static TextItem MakeTextItem(TextRun run, int first, int last, string str, string dir = null)
        {
            List<TextRunGlyph> glyphs = run.Glyphs;
            double start = glyphs[first].Offset;
            double end = glyphs[last].Offset + glyphs[last].Advance;
            return TextUtil.MakeItem(str, dir ?? (run.Vertical ? "ttb" : "ltr"),
                TextUtil.TransformAt(run.Transform, start, run.Vertical), Math.Abs(end - start) * run.Scale, run.FontName);
        }

        private static void UnmirrorTransform(double[] transform, double width)
        {
            double a = transform[0];
            double b = transform[1];
            // Move the origin along the baseline, then reverse the baseline direction.
            double scale = width / TextUtil.Hypot(a, b);
            transform[0] = -a;
            transform[1] = -b;
            transform[4] = TextUtil.Round32(transform[4] + a * scale);
            transform[5] = TextUtil.Round32(transform[5] + b * scale);
        }

        // Split only where the line assigns different levels within one font run. Keep each glyph at its original offset,
        // including on a reflected baseline.
        private static void SplitBidiRun(TextRun run, List<TextRunGlyph> parts, bool unmirrored, List<int> levels, int start,
            Action<LayoutEntry, int> append)
        {
            for (int i = 0; i < parts.Count;)
            {
                int level = levels[start + i];
                if (parts[i] == TextRunGlyph.SpacePart)
                {
                    TextRunGlyph left = parts[i + (unmirrored ? 1 : -1)];
                    TextRunGlyph right = parts[i + (unmirrored ? -1 : 1)];
                    TextItem item = TextUtil.MakeSpaceItem(run.Transform, left.Offset + left.Advance,
                        GetGap(left, right) * run.Scale, run.FontName, "ltr");
                    if (unmirrored)
                    {
                        UnmirrorTransform(item.Transform, item.Width);
                    }
                    append(new LayoutEntry { Item = item }, level);
                    i++;
                    continue;
                }
                int first = i++;
                // Keep the spaces between glyphs at the same level in the slice.
                while (i < parts.Count && levels[start + i] == level &&
                       (parts[i] != TextRunGlyph.SpacePart || (i + 1 < parts.Count && levels[start + i + 1] == level)))
                {
                    i++;
                }
                var slice = new List<TextRunGlyph>();
                for (int k = first; k < i; k++)
                {
                    if (parts[k] != TextRunGlyph.SpacePart)
                    {
                        slice.Add(parts[k]);
                    }
                }
                if (unmirrored)
                {
                    slice.Reverse();
                }
                // Any preceding gap has its own item.
                if (slice[0].Space)
                {
                    TextRunGlyph copy = slice[0].Clone();
                    copy.Space = false;
                    slice[0] = copy;
                }
                append(GetBidiRun(run.WithGlyphs(slice), unmirrored), level);
            }
        }

        public static LayoutEntry GetBidiRun(TextRun run, bool unmirrored)
        {
            List<TextRunGlyph> glyphs = run.Glyphs;
            bool vertical = run.Vertical, rtlOverride = run.RtlOverride;
            TextItem item = MakeTextItem(run, 0, glyphs.Count - 1, string.Empty);
            if (unmirrored)
            {
                UnmirrorTransform(item.Transform, item.Width);
            }
            string type = rtlOverride ? "R" : null;
            List<string> types = null;
            SplitFn split = null;
            Action reverse = null;
            BidiContext bidiContext = null;
            List<TextRunGlyph> bidiParts = null;
            if (run.IsActualText)
            {
                // The replacement is already in logical order.
                item.Str = glyphs[0].Unicode;
                if (!vertical)
                {
                    item.Dir = rtlOverride ? "rtl" : BidiUtil.GetLogicalDirection(item.Str);
                }
                type = type ?? BidiUtil.GetRunBidiType(item.Str, item.Dir);
            }
            else
            {
                // The glyphs tell bidi whether their Unicode is the shape to mirror.
                var parts = new List<TextRunGlyph>();
                foreach (TextRunGlyph glyph in glyphs)
                {
                    if (glyph.Space)
                    {
                        parts.Add(TextRunGlyph.SpacePart);
                    }
                    parts.Add(glyph);
                }
                if (unmirrored)
                {
                    parts.Reverse();
                }
                BidiResult result = BidiUtil.Bidi(parts, -1, vertical, null, parts.Count > 1, rtlOverride);
                item.Str = result.Str;
                item.Dir = result.Dir;
                if (result.Mixed != null)
                {
                    types = result.Mixed.Types;
                    bidiContext = result.Mixed.BidiContext;
                }
                type = type ?? BidiUtil.GetRunBidiType(item.Str, item.Dir, !vertical && parts.Count > 1);
                if (type == null)
                {
                    if (types == null)
                    {
                        types = new List<string>();
                        foreach (TextRunGlyph part in parts)
                        {
                            types.Add(BidiUtil.GetRunBidiType(part.Unicode, "ltr"));
                        }
                    }
                }
                else if (types == null && !rtlOverride && !vertical && parts.Count > 1 && BidiUtil.IsStrongBidiType(type) &&
                         BidiUtil.HasBidiBoundaryTypes(parts, type))
                {
                    // Classify the glyphs only if this run is later reordered with a line.
                    bidiParts = parts;
                }
                if (types != null || bidiParts != null)
                {
                    split = (levels, start, append) => SplitBidiRun(run, parts, unmirrored, levels, start, append);
                }
                if (!vertical && !BidiUtil.IsStrongBidiType(type) && type != "EN" && type != "AN" &&
                    (parts.Count > 1 || TextUtil.HasMirroredCharacter(item.Str)))
                {
                    // An odd line level reverses neutral glyphs even when none is mirrored.
                    reverse = () => { item.Str = BidiUtil.Bidi(parts, 1, false).Str; };
                }
            }
            return new LayoutEntry
            {
                Item = item,
                LeadingSpace = run.LeadingSpace,
                HasEOL = run.HasEOL,
                Run = null,
                Unmirrored = unmirrored,
                Type = type,
                Types = types,
                BidiContext = bidiContext,
                BidiParts = bidiParts,
                Split = split,
                Reverse = reverse,
            };
        }

        // ---- Reading order ----

        // Both origins are at the left edge of a horizontal span, including when its baseline is rotated. Allow
        // neighboring font sizes to shift it slightly.
        private static bool FollowsOnBaseline(TextItem left, TextItem right, bool allowOverlap)
        {
            double height = Math.Max(left.Height, right.Height);
            // A smaller run can be raised, e.g. a footnote call.
            double distance = TextUtil.GetBaselineDistance(left.Transform, right.Transform, height / 2, null);
            if (!(distance > 0))
            {
                return false;
            }
            double gap = distance - left.Width;
            // Joining RTL letters can overlap across a font change.
            double overlap = allowOverlap
                ? Math.Max(TextUtil.PositionTolerance,
                    Math.Min(Math.Min(left.Width, right.Width), Math.Min(left.Height, right.Height)) / 2)
                : TextUtil.PositionTolerance;
            return gap >= -overlap && gap <= TextUtil.MaxLineGap * height;
        }

        private static int GetLineOrder(LayoutEntry previous, LayoutEntry entry, TextItem space)
        {
            TextItem item = entry.Item;
            bool allowOverlap = previous.Type == "R" && entry.Type == "R";
            if (FollowsOnBaseline(space ?? previous.Item, item, allowOverlap))
            {
                return 1;
            }
            return FollowsOnBaseline(item, previous.Item, allowOverlap) ? -1 : 0;
        }

        private static bool HasRtlRun(LayoutEntry entry)
        {
            return entry.Type == "R" || entry.HasRTL || (entry.BidiContext != null && entry.BidiContext.HasRTL);
        }

        private static void SortRunsOnBaseline(List<LayoutEntry> runs)
        {
            // Resolve bidi levels from visual order, including on rotated lines. The sort is stable, as in JS.
            double a = runs[0].Item.Transform[0], b = runs[0].Item.Transform[1];
            var indexed = new List<KeyValuePair<int, LayoutEntry>>();
            for (int i = 0; i < runs.Count; i++)
            {
                indexed.Add(new KeyValuePair<int, LayoutEntry>(i, runs[i]));
            }
            indexed.Sort((x, y) =>
            {
                double[] t = x.Value.Item.Transform, r = y.Value.Item.Transform;
                double d = (t[4] - r[4]) * a + (t[5] - r[5]) * b;
                int c = d < 0 ? -1 : d > 0 ? 1 : 0;
                return c != 0 ? c : x.Key.CompareTo(y.Key);
            });
            for (int i = 0; i < runs.Count; i++)
            {
                runs[i] = indexed[i].Value;
            }
        }

        // Whether two runs meet on their baseline, possibly in different fonts.
        private static bool IsNextTo(TextItem left, TextItem right)
        {
            return Math.Abs(TextUtil.GetBaselineDistance(left.Transform, right.Transform,
                       Math.Min(left.Height, right.Height) / 2, null) - left.Width) <= TextUtil.PositionTolerance;
        }

        private static bool TouchesEnd(TextItem left, TextItem right)
        {
            double[] transform = left.Transform;
            double[] next = right.Transform;
            if (!TextUtil.HasSameAxes(transform, next))
            {
                return false;
            }
            double a = transform[0], b = transform[1];
            double width = left.Width / (b == 0 ? Math.Abs(a) : TextUtil.Hypot(a, b));
            // The positions are single precision floats.
            return TextUtil.Hypot(next[4] - transform[4] - a * width, next[5] - transform[5] - b * width) <=
                   TextUtil.EdgeTolerance;
        }

        private static void AppendItem(LayoutEntry entry, List<object> items)
        {
            items.Add(entry.Output);
        }

        private static void AppendUnorderedItem(LayoutEntry entry, List<object> items)
        {
            if (entry.LeadingSpace != null)
            {
                items.Add(entry.LeadingSpace);
            }
            AppendItem(entry, items);
            if (entry.HasEOL)
            {
                var last = items[items.Count - 1] as TextItem;
                if (last != null)
                {
                    last.HasEOL = true;
                }
            }
        }

        private static bool BeginsMarkedContent(LayoutEntry entry)
        {
            return entry.Type != null && entry.Type.StartsWith("beginMarkedContent", StringComparison.Ordinal);
        }

        // A wide gap on the left of a run drawn after the one on its right can be filled by text drawn later, e.g. the start
        // of a line drawn after its end: the space then ends up between two touching items.
        private static List<object> DropFilledSpaces(List<object> items)
        {
            int j = 0;
            for (int i = 0; i < items.Count; i++)
            {
                object spaceObj = items[i];
                var space = spaceObj as TextItem;
                var prev = j > 0 ? items[j - 1] as TextItem : null;
                var next = i + 1 < items.Count ? items[i + 1] as TextItem : null;
                if (space != null && space.Str == " " && space.Dir != "ttb" && !space.HasEOL &&
                    space.Width > TextUtil.MaxLineGap * space.Height && prev != null && !string.IsNullOrEmpty(prev.Str) &&
                    next != null && !string.IsNullOrEmpty(next.Str) && prev.Dir != "ttb" && next.Dir != "ttb" &&
                    (IsNextTo(next, prev) || IsNextTo(prev, next)))
                {
                    continue;
                }
                items[j++] = spaceObj;
            }
            items.RemoveRange(j, items.Count - j);
            return items;
        }

        private static void AppendLineEntry(List<LayoutEntry> line, LayoutEntry entry, TextItem space)
        {
            if (space == null)
            {
                line.Add(entry);
                return;
            }
            var gap = new LayoutEntry { Item = space, Type = "WS" };
            if (TouchesEnd(entry.Item, space))
            {
                line.Add(entry);
                line.Add(gap);
            }
            else
            {
                line.Add(gap);
                line.Add(entry);
            }
        }

        private static TextItem GetLeadingSpace(LayoutEntry entry, LayoutEntry previous)
        {
            TextItem leadingSpace = entry.LeadingSpace;
            return leadingSpace != null && previous != null && (previous.Group != null || entry.Group != null)
                ? TrimSpaceToGroupGap(leadingSpace, previous.Item, entry.Item)
                : leadingSpace;
        }

        private sealed class LineGroup
        {
            public LayoutEntry Entry;
            public LayoutEntry LineEnd;
            public int EndIndex;
        }

        // The marked content drawn as a part of a line, e.g. a footnote call, as one entry reordered with the line.
        private static LineGroup GetLineGroup(List<LayoutEntry> entries, int start, int depth = 0)
        {
            if (depth > 8)
            {
                return null;
            }
            // The end of the previous line, found at the first glyph of this one.
            int i = start + 1;
            LayoutEntry next = i < entries.Count ? entries[i] : null;
            LayoutEntry lineEnd = null;
            if (next != null && next.Plain != null && next.Plain.Str == string.Empty && next.HasEOL)
            {
                lineEnd = entries[i++];
            }
            var group = new List<LayoutEntry>();
            LayoutEntry previous = null;
            bool outOfOrder = false;
            for (int ii = entries.Count; i < ii; i++)
            {
                LayoutEntry entry = entries[i];
                if (BeginsMarkedContent(entry))
                {
                    LineGroup nested = GetLineGroup(entries, i, depth + 1);
                    if (nested == null || nested.LineEnd != null)
                    {
                        return null;
                    }
                    entry = nested.Entry;
                    i = nested.EndIndex;
                }
                TextItem item = entry.Item;
                if (item == null)
                {
                    if (entry.Type != "endMarkedContent" || previous == null)
                    {
                        return null;
                    }
                    return new LineGroup
                    {
                        Entry = MakeLineGroup(entries[start], group, entry, outOfOrder, previous.HasEOL),
                        LineEnd = lineEnd,
                        EndIndex = i,
                    };
                }
                if (item.Dir == "ttb" || (previous != null && previous.HasEOL))
                {
                    return null;
                }
                if (previous != null)
                {
                    int order = GetLineOrder(previous, entry, null);
                    if (order == 0)
                    {
                        return null;
                    }
                    outOfOrder = outOfOrder || order < 0;
                    AppendLineEntry(group, entry, GetLeadingSpace(entry, previous));
                }
                else
                {
                    group.Add(entry);
                }
                previous = entry;
            }
            return null;
        }

        private static LayoutEntry MakeLineGroup(LayoutEntry begin, List<LayoutEntry> group, LayoutEntry end, bool outOfOrder,
            bool hasEOL)
        {
            LayoutEntry first = group[0];
            // An LTR group can contain RTL runs that need visual ordering.
            bool hasRTL = group.Exists(HasRtlRun);
            Action sortOnBaseline = null;
            if (outOfOrder)
            {
                if (hasRTL)
                {
                    SortRunsOnBaseline(group);
                }
                else
                {
                    // Weak runs get their direction from the surrounding line.
                    sortOnBaseline = () => SortRunsOnBaseline(group);
                }
            }
            BidiContext bidiContext = BidiUtil.GetBidiRunContext(group);
            TextItem item = first.Item;
            string type = first.Type;
            if (group.Count > 1)
            {
                string firstStrong = bidiContext.FirstStrong, lastStrong = bidiContext.LastStrong;
                type = firstStrong == lastStrong ? (firstStrong ?? "ON") : "L";
                item = GetLineGroupBounds(group, type == "R" ? "rtl" : "ltr");
            }
            return new LayoutEntry
            {
                Item = item,
                Type = type,
                Begin = begin,
                Group = group,
                End = end,
                SortOnBaseline = sortOnBaseline,
                BidiContext = bidiContext,
                HasRTL = hasRTL,
                LeadingSpace = first.LeadingSpace,
                HasEOL = hasEOL,
            };
        }

        private static TextItem GetLineGroupBounds(List<LayoutEntry> group, string dir)
        {
            double[] t = group[0].Item.Transform;
            double length = TextUtil.Hypot(t[0], t[1]);
            double height = 0, left = 0, right = 0;
            double[] transform = t;
            foreach (LayoutEntry e in group)
            {
                TextItem item = e.Item;
                double[] r = item.Transform;
                double along = ((r[4] - t[4]) * t[0] + (r[5] - t[5]) * t[1]) / length;
                if (along < left)
                {
                    left = along;
                    transform = r;
                }
                right = Math.Max(right, along + item.Width);
                height = Math.Max(height, item.Height);
            }
            return new TextItem { Dir = dir, Transform = transform, Width = right - left, Height = height };
        }

        // A space measured between the glyphs in painting order can extend into the groups on either side. Keep the portion
        // between their visual bounds.
        private static TextItem TrimSpaceToGroupGap(TextItem space, TextItem left, TextItem right)
        {
            double[] transform = space.Transform;
            double width = space.Width;
            double tolerance = Math.Max(left.Height, right.Height) / 2;
            double scale = TextUtil.Hypot(transform[0], transform[1]);
            double leftStart = TextUtil.GetBaselineDistance(transform, left.Transform, tolerance, scale);
            double rightStart = TextUtil.GetBaselineDistance(transform, right.Transform, tolerance, scale);
            if (leftStart > rightStart)
            {
                double ts = leftStart;
                leftStart = rightStart;
                rightStart = ts;
                TextItem ti = left;
                left = right;
                right = ti;
            }
            double leftEnd = leftStart + left.Width;
            bool spansGap = leftStart <= TextUtil.EdgeTolerance && leftEnd >= -TextUtil.EdgeTolerance &&
                            rightStart <= width + TextUtil.EdgeTolerance &&
                            rightStart + right.Width >= width - TextUtil.EdgeTolerance;
            if (!spansGap)
            {
                return space;
            }
            double start = Math.Max(0, leftEnd);
            double gap = Math.Min(width, rightStart) - start;
            if (gap <= TextUtil.EdgeTolerance)
            {
                return null;
            }
            if (gap >= width - TextUtil.EdgeTolerance)
            {
                return space;
            }
            return TextUtil.MakeSpaceItem(transform, (1000 * start) / scale, gap, space.FontName, space.Dir);
        }

        private static void MarkLineEnd(List<object> items)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var item = items[i] as TextItem;
                if (item != null)
                {
                    item.HasEOL = true;
                    return;
                }
            }
        }

        public static List<object> LayoutBidiLines(List<LayoutEntry> entries)
        {
            var items = new List<object>();
            var line = new List<LayoutEntry>();
            string lastType = null;
            bool outOfOrder = false;

            Action<LayoutEntry> emit = entry =>
            {
                if (entry == LineEnd)
                {
                    MarkLineEnd(items);
                }
                else if (entry.Item != null && entry.Item.Dir == "ttb")
                {
                    AppendUnorderedItem(entry, items);
                }
                else
                {
                    AppendItem(entry, items);
                }
            };

            Action<LayoutEntry> appendEntry = null;
            appendEntry = entry =>
            {
                if (entry.Group == null)
                {
                    emit(entry);
                    return;
                }
                emit(entry.Begin);
                foreach (LayoutEntry inner in entry.Group)
                {
                    appendEntry(inner);
                }
                emit(entry.End);
            };

            Action<bool> flushLine = hasEOL =>
            {
                if (outOfOrder && line.Exists(HasRtlRun))
                {
                    SortRunsOnBaseline(line);
                }
                foreach (LayoutEntry entry in BidiUtil.ReorderBidiRuns(line, false, false).ToArray())
                {
                    appendEntry(entry);
                }
                line.Clear();
                outOfOrder = false;
                if (hasEOL)
                {
                    emit(LineEnd);
                    lastType = null;
                }
            };

            for (int i = 0, ii = entries.Count; i < ii; i++)
            {
                LayoutEntry entry = entries[i];
                LineGroup lineGroup = BeginsMarkedContent(entry) ? GetLineGroup(entries, i) : null;
                if (lineGroup != null)
                {
                    if (lineGroup.LineEnd != null)
                    {
                        flushLine(false);
                        emit(lineGroup.LineEnd);
                        lastType = null;
                    }
                    entry = lineGroup.Entry;
                    i = lineGroup.EndIndex;
                }
                TextItem item = entry.Item;
                if (item == null || item.Dir == "ttb")
                {
                    flushLine(false);
                    emit(entry);
                    if (item != null || entry.HasEOL)
                    {
                        lastType = null;
                    }
                    continue;
                }

                string type = entry.Type;
                LayoutEntry previous = line.Count > 0 ? line[line.Count - 1] : null;
                TextItem space = GetLeadingSpace(entry, previous);
                if (previous != null)
                {
                    bool atPrevious = space != null && TouchesEnd(previous.Item, space);
                    // Allow a gap to connect a label to a number or other weak run. Between strong runs, the endpoints must
                    // be close enough on their own.
                    TextItem gap = atPrevious && !(BidiUtil.IsStrongBidiType(previous.Type) && BidiUtil.IsStrongBidiType(type))
                        ? space
                        : null;
                    int order = GetLineOrder(previous, entry, gap);
                    if (order != 0)
                    {
                        outOfOrder = outOfOrder || order < 0;
                    }
                    else
                    {
                        if (atPrevious && previous.Item.Dir == item.Dir)
                        {
                            line.Add(new LayoutEntry { Item = space, Type = "WS" });
                            space = null;
                        }
                        flushLine(false);
                    }
                }

                if (space != null && line.Count == 0)
                {
                    // A space across a line or marked-content boundary still has context.
                    space.Dir = BidiUtil.GetSpaceBidiDir(lastType, type);
                    emit(new LayoutEntry { Plain = space });
                    space = null;
                }
                AppendLineEntry(line, entry, space);
                lastType = type;
                if (entry.HasEOL)
                {
                    flushLine(true);
                }
            }
            flushLine(false);

            return DropFilledSpaces(items);
        }
    }

    /// <summary>
    /// Buffers runs until send, inferring word spaces and reading order (pdf.js TextExtraction, without text layer fonts).
    /// </summary>
    internal sealed class TextExtraction
    {
        /// <summary>pdf.js FORMAT_ONLY_ACTUAL_TEXT.</summary>
        public static readonly ActualText FormatOnlyActualText = new ActualText(string.Empty, 0, null);

        private static readonly Regex LineBreaks = new Regex("[\t\n\v\f\r\u0085\\p{Zl}\\p{Zp}]+", RegexOptions.CultureInvariant);
        private static readonly Regex ControlChars = new Regex("\\p{Cc}", RegexOptions.CultureInvariant);

        private readonly TextContent _sink;
        private List<LayoutEntry> _content;
        private bool _hasRTL;

        /// <summary>The number of chunks collected during evaluation.</summary>
        public int ChunkCount;

        public TextExtraction(TextContent sink)
        {
            _sink = sink;
        }

        // /^\p{Cf}+$/u. .NET Framework still files the soft hyphen under dash punctuation (Unicode says Cf).
        private static bool IsAllFormatChars(string text)
        {
            if (text.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\u00ad')
                {
                    continue;
                }
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
#if NET40 || NET45
                    return false;
#else
                    if (CharUnicodeInfo.GetUnicodeCategory(text, i) != UnicodeCategory.Format) return false;
                    i++;
                    continue;
#endif
                }
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format)
                {
                    return false;
                }
            }
            return true;
        }

        public ActualText CreateActualText(object replacement, int level, bool enableNormalization)
        {
            var str = replacement as string;
            if (str == null)
            {
                return null;
            }
            // Fit the replacement on one line and drop non-printing controls.
            string text = PdfStringUtils.StringToPdfString(str);
            text = LineBreaks.Replace(text, " ");
            text = ControlChars.Replace(text, string.Empty);
            // Preserve the drawn text for format-only replacements, e.g. a discretionary hyphen needed by Find.
            if (IsAllFormatChars(text))
            {
                return FormatOnlyActualText;
            }
            return new ActualText(enableNormalization ? TextUtil.NormalizeUnicode(text) : text, level, null);
        }

        private static LayoutEntry PrepareRun(TextRun run)
        {
            TextLayout.InferSpaces(run);
            return TextLayout.GetBidiRun(run, TextUtil.HasReflectedBaseline(run));
        }

        /// <summary>Convert the runs, markers and end of line items of a chunk to layout entries.</summary>
        public void Collect(List<object> chunk)
        {
            ChunkCount++;
            if (_content == null)
            {
                _content = new List<LayoutEntry>();
            }
            foreach (object obj in chunk)
            {
                var run = obj as TextRun;
                if (run != null)
                {
                    LayoutEntry entry = PrepareRun(run);
                    run.BidiRun = entry;
                    _content.Add(entry);
                    _hasRTL = _hasRTL || entry.Item.Dir == "rtl" || (entry.BidiContext != null && entry.BidiContext.HasRTL);
                    continue;
                }
                var marker = obj as TextMarkedContent;
                if (marker != null)
                {
                    _content.Add(new LayoutEntry { Marker = marker, Type = marker.Type });
                    continue;
                }
                var plain = (TextItem)obj;
                _content.Add(new LayoutEntry { Plain = plain, HasEOL = plain.HasEOL });
            }
        }

        public bool AttachMark(TextRun run, TextRunGlyph glyph, string unicode, double charSpacing)
        {
            glyph.Unicode += unicode;
            glyph.CharSpacing += charSpacing;
            LayoutEntry entry = run.BidiRun;
            if (entry != null)
            {
                // The evaluator may have yielded after emitting the base. Refresh its bidi text while keeping the spacing
                // measurements and glyph positions.
                entry.AssignFrom(TextLayout.GetBidiRun(run, entry.Unmirrored));
            }
            return true;
        }

        private List<object> LayoutItems(List<LayoutEntry> entries)
        {
            if (_hasRTL)
            {
                return TextLayout.LayoutBidiLines(entries);
            }
            var items = new List<object>();
            foreach (LayoutEntry entry in entries)
            {
                if (entry.LeadingSpace != null)
                {
                    items.Add(entry.LeadingSpace);
                }
                items.Add(entry.Output);
                if (entry.HasEOL)
                {
                    var last = items[items.Count - 1] as TextItem;
                    if (last != null)
                    {
                        last.HasEOL = true;
                    }
                }
            }
            return items;
        }

        /// <summary>Lay out the collected entries and put the items into the text content.</summary>
        public void Send()
        {
            List<LayoutEntry> content = _content;
            if (content == null)
            {
                return;
            }
            _content = null;
            List<object> items = LayoutItems(content);
            _hasRTL = false;
            _sink.Items.AddRange(items);
        }
    }
}
