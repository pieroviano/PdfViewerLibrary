// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code. The rules below were derived from the recorded
// output of the engine being replaced (PdfEngine/corpus/ACCEPTANCE.md, reference\<file>\page-NNN.txt, words-NNN.json,
// export-text*.txt); the evidence for each rule is in PdfEngine/corpus/TEXT-LAYOUT.md.
using System;
using System.Collections.Generic;
using System.Text;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>
    /// The text of one page: words with bounds, the physical-layout text (<see cref="Text"/>, what IPdfPage.Text
    /// returns and what ExportText writes with physLayout) and the reading-order text (ExportText without physLayout).
    /// </summary>
    public sealed class TextPageLayout
    {
        private readonly TextLayoutOptions _options;
        private readonly List<TextWord> _words;
        private readonly List<TextRow> _rows;
        private readonly List<List<int>> _blocks;
        private readonly List<List<TextRow>> _columnBlocks;
        private double _pitch;
        private bool _pitchFromFontTable;
        private readonly List<TextChar> _chars;
        private string _physText;
        private string _readingText;

        /// <summary>One row of the physical layout: the words whose baselines coincide, left to right.</summary>
        internal sealed class TextRow
        {
            public readonly List<TextWord> Words = new List<TextWord>();
            public double Baseline;
            public double FontSize;
        }

        public TextPageLayout(IEnumerable<TextChar> chars)
            : this(chars, default(TextPageGeometry), null)
        {
        }

        public TextPageLayout(IEnumerable<TextChar> chars, TextPageGeometry geometry)
            : this(chars, geometry, null)
        {
        }

        public TextPageLayout(IEnumerable<TextChar> chars, TextPageGeometry geometry, TextLayoutOptions options)
        {
            _options = options ?? new TextLayoutOptions();
            List<TextChar> list = new List<TextChar>();
            if (chars != null)
            {
                foreach (TextChar c in chars)
                {
                    if (c != null) list.Add(c);
                }
            }
            _chars = list;
            List<TextWord> built = BuildWords(list, _options);
            // Text is read along its own direction: the frame is the page turned so that the main direction of the
            // text of the page runs left to right (a page with /Rotate 90 whose text is displayed upright and one whose
            // text is displayed vertical both give ordinary lines).
            int mainDirection = MainDirection(built);
            foreach (TextWord w in built) ComputeFrame(w, geometry, mainDirection);
            _pitch = double.IsNaN(_options.PitchOverride) ? ComputePitch(list, out _pitchFromFontTable) : _options.PitchOverride;
            _rows = BuildRows(built, _options);
            if (double.IsNaN(_options.PitchOverride))
            {
                // Standard fonts: the line with the most characters gives the pitch (width / characters; radial_gradients/1..5).
                // Embedded fonts: the mean over all segments.
                double sp = _pitchFromFontTable ? LongestSegmentPitch() : SegmentPitch();
                if (sp > 0) _pitch = sp;
            }
            _blocks = BuildBlocks(_rows, _options);
            _columnBlocks = SplitColumns(_rows, _blocks, _options);
            _words = new List<TextWord>();
            foreach (List<TextRow> block in _columnBlocks)
            {
                foreach (TextRow r in block) _words.AddRange(r.Words);
            }
        }

        // Text set in columns is read column by column: in a block of at least MinColumnRows rows the x positions that at most
        // ColumnGutterCoverage of the rows cross are gutters, and the words are split at them (measured on the three column
        // pages perf_text_*: the recorded word list and the reading order text list the first column, then the second, ...).
        private static List<List<TextRow>> SplitColumns(List<TextRow> rows, List<List<int>> blocks, TextLayoutOptions o)
        {
            List<List<TextRow>> result = new List<List<TextRow>>();
            foreach (List<int> block in blocks)
            {
                List<double> gutters = block.Count >= o.MinColumnRows ? FindGutters(rows, block, o) : null;
                if (gutters == null || gutters.Count == 0)
                {
                    if (block.Count == 1)
                    {
                        // A row on its own whose words are far apart is several one line blocks (blendmode, radial_gradients).
                        SplitAtWideGaps(rows[block[0]], o, result);
                        continue;
                    }
                    List<TextRow> same = new List<TextRow>();
                    foreach (int r in block) same.Add(rows[r]);
                    result.Add(same);
                    continue;
                }
                List<List<TextRow>> columns = new List<List<TextRow>>();
                for (int k = 0; k <= gutters.Count; k++) columns.Add(new List<TextRow>());
                foreach (int r in block)
                {
                    TextRow row = rows[r];
                    TextRow[] parts = new TextRow[gutters.Count + 1];
                    foreach (TextWord w in row.Words)
                    {
                        int k = 0;
                        while (k < gutters.Count && w.FrameLeft >= gutters[k]) k++;
                        if (parts[k] == null)
                        {
                            parts[k] = new TextRow();
                            parts[k].Baseline = row.Baseline;
                        }
                        parts[k].Words.Add(w);
                        parts[k].FontSize = Math.Max(parts[k].FontSize, w.FontSize);
                    }
                    for (int k = 0; k < parts.Length; k++) if (parts[k] != null) columns[k].Add(parts[k]);
                }
                foreach (List<TextRow> c in columns) if (c.Count > 0) result.Add(c);
            }
            return result;
        }

        private static void SplitAtWideGaps(TextRow row, TextLayoutOptions o, List<List<TextRow>> result)
        {
            TextRow cur = null;
            TextWord prev = null;
            foreach (TextWord w in row.Words)
            {
                if (cur == null || (w.FrameLeft - prev.FrameRight) > o.RowSplitGap * Math.Max(w.FontSize, prev.FontSize))
                {
                    cur = new TextRow();
                    cur.Baseline = row.Baseline;
                    List<TextRow> block = new List<TextRow>();
                    block.Add(cur);
                    result.Add(block);
                }
                cur.Words.Add(w);
                cur.FontSize = Math.Max(cur.FontSize, w.FontSize);
                prev = w;
            }
        }

        // The x positions of the middle of the gutters of a block (see SplitColumns), or null.
        private static List<double> FindGutters(List<TextRow> rows, List<int> block, TextLayoutOptions o)
        {
            double min = double.MaxValue, max = double.MinValue;
            foreach (int r in block)
            {
                foreach (TextWord w in rows[r].Words)
                {
                    min = Math.Min(min, w.FrameLeft);
                    max = Math.Max(max, w.FrameRight);
                }
            }
            int bins = (int)Math.Ceiling(max - min) + 1;
            if (bins < 3 || bins > 20000) return null;
            int[] cover = new int[bins];
            foreach (int r in block)
            {
                bool[] seen = new bool[bins];
                foreach (TextWord w in rows[r].Words)
                {
                    int a = Math.Max(0, (int)Math.Floor(w.FrameLeft - min)), b = Math.Min(bins - 1, (int)Math.Floor(w.FrameRight - min));
                    for (int i = a; i <= b; i++) seen[i] = true;
                }
                for (int i = 0; i < bins; i++) if (seen[i]) cover[i]++;
            }
            int limit = (int)Math.Floor(o.ColumnGutterCoverage * block.Count);
            List<double> gutters = new List<double>();
            int start = -1;
            for (int i = 0; i <= bins; i++)
            {
                bool free = i < bins && cover[i] <= limit;
                if (free && start < 0) start = i;
                if (!free && start >= 0)
                {
                    // Interior runs only, at least MinGutterWidth wide.
                    if (start > 0 && i < bins && i - start >= o.MinGutterWidth) gutters.Add(min + (start + i) / 2.0);
                    start = -1;
                }
            }
            return ColumnsAreTextFlows(rows, block, gutters, min, o) ? gutters : null;
        }

        // Only columns of running text are read one after the other; the cells of a table (a few short words per row) keep
        // the row by row order (measured: ShowText-ShadingPattern, perf_shadings_axial_radial, many_inferred_links).
        private static bool ColumnsAreTextFlows(List<TextRow> rows, List<int> block, List<double> gutters, double min, TextLayoutOptions o)
        {
            double[] width = new double[gutters.Count + 1];
            double[] size = new double[gutters.Count + 1];
            int[] count = new int[gutters.Count + 1];
            foreach (int r in block)
            {
                double[] left = new double[gutters.Count + 1], right = new double[gutters.Count + 1];
                for (int k = 0; k < left.Length; k++) { left[k] = double.MaxValue; right[k] = double.MinValue; }
                foreach (TextWord w in rows[r].Words)
                {
                    int k = 0;
                    while (k < gutters.Count && w.FrameLeft >= gutters[k]) k++;
                    left[k] = Math.Min(left[k], w.FrameLeft);
                    right[k] = Math.Max(right[k], w.FrameRight);
                    size[k] = Math.Max(size[k], w.FontSize);
                }
                for (int k = 0; k < left.Length; k++)
                {
                    if (right[k] > left[k]) { width[k] += right[k] - left[k]; count[k]++; }
                }
            }
            for (int k = 0; k < width.Length; k++)
            {
                if (count[k] == 0 || width[k] / count[k] < o.MinColumnWidthEm * Math.Max(size[k], 1)) return false;
            }
            return true;
        }

        /// <summary>The characters the layout was built from, in content order.</summary>
        public IList<TextChar> Chars { get { return _chars; } }

        /// <summary>The words in reading order.</summary>
        public IList<TextWord> Words { get { return _words; } }

        /// <summary>Character pitch (points per column) used by the physical layout: the mean glyph advance of the page.</summary>
        public double Pitch { get { return _pitch; } }

        /// <summary>The page text in physical layout, lines separated by CR LF, ending with a form feed.</summary>
        public string Text
        {
            get { return _physText ?? (_physText = BuildPhysicalText()); }
        }

        /// <summary>The page text in reading order (blocks separated by a blank line), ending with a form feed.</summary>
        public string ReadingOrderText
        {
            get { return _readingText ?? (_readingText = BuildReadingText()); }
        }

        /// <summary>The ExportText output of this page.</summary>
        public string ExportText(bool physLayout)
        {
            return physLayout ? Text : ReadingOrderText;
        }

        /// <summary>The ExportText output of a document: the pages one after the other.</summary>
        public static string ExportText(IEnumerable<TextPageLayout> pages, bool physLayout)
        {
            StringBuilder sb = new StringBuilder();
            foreach (TextPageLayout page in pages) sb.Append(page.ExportText(physLayout));
            return sb.ToString();
        }

        // ---------------------------------------------------------------------------------------------------
        // Words
        // ---------------------------------------------------------------------------------------------------

        // The pitch (points per column) is derived from the font used by most glyphs of the page: font size times the
        // mean width of the font's width table when known (measured: 9 pt Helvetica gives 4.885 = 9 * 0.5428, the mean of
        // the 315 Helvetica widths, although the text itself averages 4.2 pt per glyph), else the mean advance of that
        // font's glyphs including space glyphs (within 4 % of the fitted pitch on the type1, cff, shading_extend,
        // rotated and issue6231_1 pages).
        private static double ComputePitch(List<TextChar> chars, out bool fromFontTable)
        {
            bool fromTable = false;
            Dictionary<string, double[]> groups = new Dictionary<string, double[]>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            foreach (TextChar c in chars)
            {
                if (c.Width <= 0 || c.Unicode.Length == 0) continue;
                string key = c.FontName + "\u0001" + c.FontSize.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                double[] g;
                if (!groups.TryGetValue(key, out g))
                {
                    g = new double[4];
                    groups[key] = g;
                    order.Add(key);
                }
                g[0] += 1;
                g[1] += c.Width;
                g[2] = c.FontSize;
                g[3] = c.FontAverageWidth;
            }
            double bestCount = 0, pitch = 1.0;
            foreach (string key in order)
            {
                double[] g = groups[key];
                if (g[0] > bestCount)
                {
                    bestCount = g[0];
                    pitch = double.IsNaN(g[3]) ? g[1] / g[0] : g[3] * g[2];
                    fromTable = !double.IsNaN(g[3]);
                }
            }
            fromFontTable = fromTable;
            return pitch > 0 ? pitch : 1.0;
        }

        private static bool BreaksWord(TextChar prev, TextChar c, TextLayoutOptions o)
        {
            if (prev.Rotation != c.Rotation) return true;
            double fs = Math.Max(prev.FontSize, c.FontSize);
            if (Math.Abs(prev.FontSize - c.FontSize) > o.FontSizeChange * fs) return true;
            if (Math.Abs(prev.Baseline - c.Baseline) > o.BaselineJoinTolerance * fs) return true;
            double gap;
            switch (c.Rotation & 3)
            {
                case 1: gap = c.Y - prev.Bottom; break;
                case 2: gap = prev.X - c.Right; break;
                case 3: gap = prev.Y - c.Bottom; break;
                default: gap = c.X - prev.Right; break;
            }
            return gap > o.WordBreakGap * fs || gap < -o.WordBackwardGap * fs;
        }

        internal static List<TextWord> BuildWords(List<TextChar> chars, TextLayoutOptions o)
        {
            List<TextWord> words = new List<TextWord>();
            TextWord cur = null;
            TextChar prev = null;
            StringBuilder sb = new StringBuilder();
            double minX = 0, minY = 0, maxX = 0, maxY = 0;
            foreach (TextChar c in chars)
            {
                if (c.IsSpace || TextChar.IsSpaceString(c.Unicode))
                {
                    if (cur != null)
                    {
                        cur.SpaceAfter = true;
                        Finish(cur, sb, minX, minY, maxX, maxY, words);
                        cur = null;
                    }
                    prev = null;
                    continue;
                }
                if (c.Unicode.Length == 0) continue;
                if (cur != null && BreaksWord(prev, c, o))
                {
                    Finish(cur, sb, minX, minY, maxX, maxY, words);
                    cur = null;
                }
                if (cur == null)
                {
                    cur = new TextWord
                    {
                        FontName = c.ReportedFontName ?? c.FontName,
                        FontSize = c.FontSize,
                        Color = c.Color,
                        Rotation = c.Rotation,
                        Baseline = c.Baseline
                    };
                    sb.Length = 0;
                    minX = c.X;
                    minY = c.Y;
                    maxX = c.Right;
                    maxY = c.Bottom;
                }
                else
                {
                    if (c.X < minX) minX = c.X;
                    if (c.Y < minY) minY = c.Y;
                    if (c.Right > maxX) maxX = c.Right;
                    if (c.Bottom > maxY) maxY = c.Bottom;
                }
                sb.Append(c.Unicode);
                cur.Length++;
                prev = c;
            }
            if (cur != null) Finish(cur, sb, minX, minY, maxX, maxY, words);
            return words;
        }

        // Position of the word in the unrotated page: left, right, baseline (in the frame, text of direction 0 reads
        // left to right on a horizontal baseline; other directions are placed by their bounding box).
        private static int MainDirection(List<TextWord> words)
        {
            int[] count = new int[4];
            foreach (TextWord w in words) count[w.Rotation & 3] += w.Text.Length;
            int best = 0;
            for (int d = 1; d < 4; d++)
            {
                if (count[d] > count[best]) best = d;
            }
            return best;
        }

        private static void ComputeFrame(TextWord w, TextPageGeometry geometry, int mainDirection)
        {
            int turn = mainDirection * 90;
            double dw = geometry.DisplayedWidth, dh = geometry.DisplayedHeight;
            TextPageGeometry g = turn % 180 == 0 ? new TextPageGeometry(dw, dh, turn) : new TextPageGeometry(dh, dw, turn);
            double u0, v0, u1, v1, ua, va;
            g.ToUnrotated(w.X, w.Y, out u0, out v0);
            g.ToUnrotated(w.X + w.Width, w.Y + w.Height, out u1, out v1);
            w.FrameLeft = Math.Min(u0, u1);
            w.FrameRight = Math.Max(u0, u1);
            w.FrameTop = Math.Min(v0, v1);
            w.FrameBottom = Math.Max(v0, v1);
            int dir = ((w.Rotation - mainDirection) % 4 + 4) % 4;
            w.FrameDirection = dir;
            if (dir == 0 || dir == 2)
            {
                // Baseline is a displayed coordinate across the text direction.
                double bx, by;
                if (w.Rotation == 0 || w.Rotation == 2) { bx = w.X; by = w.Baseline; }
                else { bx = w.Baseline; by = w.Y; }
                g.ToUnrotated(bx, by, out ua, out va);
                w.FrameBaseline = va;
            }
            else
            {
                w.FrameBaseline = w.FrameBottom;
            }
        }

        private static void Finish(TextWord w, StringBuilder sb, double minX, double minY, double maxX, double maxY, List<TextWord> words)
        {
            w.Text = sb.ToString();
            w.X = minX;
            w.Y = minY;
            w.Width = maxX - minX;
            w.Height = maxY - minY;
            words.Add(w);
        }

        // ---------------------------------------------------------------------------------------------------
        // Rows and blocks
        // ---------------------------------------------------------------------------------------------------

        private static List<TextRow> BuildRows(List<TextWord> words, TextLayoutOptions o)
        {
            // Stable sort by baseline, then by x.
            List<KeyValuePair<int, TextWord>> order = new List<KeyValuePair<int, TextWord>>();
            for (int i = 0; i < words.Count; i++) order.Add(new KeyValuePair<int, TextWord>(i, words[i]));
            order.Sort(delegate (KeyValuePair<int, TextWord> a, KeyValuePair<int, TextWord> b)
            {
                int c = a.Value.FrameBaseline.CompareTo(b.Value.FrameBaseline);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            List<TextRow> rows = new List<TextRow>();
            TextRow row = null;
            double last = 0, lastFs = 0;
            foreach (KeyValuePair<int, TextWord> kv in order)
            {
                TextWord w = kv.Value;
                double tol = o.BaselineJoinTolerance * Math.Min(lastFs, w.FontSize);
                if (row == null || w.FrameBaseline - last > tol)
                {
                    row = new TextRow();
                    rows.Add(row);
                }
                row.Words.Add(w);
                last = w.FrameBaseline;
                lastFs = w.FontSize;
            }
            foreach (TextRow r in rows)
            {
                List<KeyValuePair<int, TextWord>> ws = new List<KeyValuePair<int, TextWord>>();
                for (int i = 0; i < r.Words.Count; i++) ws.Add(new KeyValuePair<int, TextWord>(i, r.Words[i]));
                ws.Sort(delegate (KeyValuePair<int, TextWord> a, KeyValuePair<int, TextWord> b)
                {
                    int c = a.Value.FrameLeft.CompareTo(b.Value.FrameLeft);
                    return c != 0 ? c : a.Key.CompareTo(b.Key);
                });
                r.Words.Clear();
                foreach (KeyValuePair<int, TextWord> kv in ws) r.Words.Add(kv.Value);
                r.Baseline = r.Words[0].FrameBaseline;
                double fs = 0;
                foreach (TextWord w in r.Words) fs = Math.Max(fs, w.FontSize);
                r.FontSize = fs;
            }
            return rows;
        }

        private static List<List<int>> BuildBlocks(List<TextRow> rows, TextLayoutOptions o)
        {
            List<List<int>> blocks = new List<List<int>>();
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0 && (rows[i].Baseline - rows[i - 1].Baseline) <= o.BlockGap * Math.Max(rows[i - 1].FontSize, 1))
                {
                    blocks[blocks.Count - 1].Add(i);
                }
                else
                {
                    List<int> b = new List<int>();
                    b.Add(i);
                    blocks.Add(b);
                }
            }
            return blocks;
        }

        // ---------------------------------------------------------------------------------------------------
        // Physical layout
        // ---------------------------------------------------------------------------------------------------

        // Columns are counted from the left edge of the text, truncating (Courier probe: x = 200 over a pitch of 6 from x0 = 100 is column 16).
        private static int Col(double x, double x0, double pitch)
        {
            return (int)Math.Floor((x - x0) / pitch);
        }

        // A run of words of a row closer than GlueGap: laid out with single spaces. Words that overlap the previous one
        // slightly (touching text) are joined without a space.
        private sealed class Segment
        {
            public readonly List<TextWord> Words = new List<TextWord>();
            public readonly List<bool> Touching = new List<bool>();
            public double Left, Right;
            public int Length;
            public int Stripe;
            public int Row;

            public string Render()
            {
                bool any = false;
                foreach (bool t in Touching) any |= t;
                if (!any) return TextPageLayout.JoinWords(Words);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < Words.Count; i++)
                {
                    if (i > 0 && !Touching[i]) sb.Append(' ');
                    sb.Append(Words[i].Text);
                }
                return sb.ToString();
            }
        }

        // Right to left words are written in logical order: the words of an all right to left run in reverse order, each
        // word with its characters reversed, and the run wrapped in U+202B ... U+202C (measured on ArabicCIDTrueType: the
        // reference line is "RLE word3 word2 word1 PDF" for three words laid out left to right as word1 word2 word3).
        internal static string JoinWords(IList<TextWord> words)
        {
            if (words.Count > 0 && AllRightToLeft(words))
            {
                StringBuilder r = new StringBuilder();
                r.Append('\u202B');
                for (int i = words.Count - 1; i >= 0; i--)
                {
                    if (i < words.Count - 1) r.Append(' ');
                    r.Append(ReverseText(words[i].Text));
                }
                r.Append('\u202C');
                return r.ToString();
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < words.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(words[i].Text);
            }
            return sb.ToString();
        }

        private static bool AllRightToLeft(IList<TextWord> words)
        {
            foreach (TextWord w in words)
            {
                int rtl = 0, ltr = 0;
                foreach (char c in w.Text)
                {
                    if (IsRightToLeft(c)) rtl++;
                    else if (char.IsLetterOrDigit(c)) ltr++;
                }
                if (rtl == 0 || ltr > 0) return false;
            }
            return true;
        }

        private static bool IsRightToLeft(char c)
        {
            return (c >= '\u0590' && c <= '\u08FF') || (c >= '\uFB1D' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF');
        }

        private static string ReverseText(string text)
        {
            char[] a = text.ToCharArray();
            Array.Reverse(a);
            for (int i = 0; i + 1 < a.Length; i++)
            {
                if (char.IsLowSurrogate(a[i]) && char.IsHighSurrogate(a[i + 1]))
                {
                    char t = a[i]; a[i] = a[i + 1]; a[i + 1] = t; i++;
                }
            }
            return new string(a);
        }

        // The words of a row are chained into segments: a word joins the first segment it can follow, i.e. when
        // the gap is at most GlueGap (or the overlap at most OverlapTolerance, as for words that touch); a word that overlaps
        // the text of every open segment starts a segment of its own (measured on probes and on the three column pages
        // with mixed fonts, where a line of one column runs into the next). The segments are then packed into output lines:
        // in order of their right edge, each goes on the last line when it starts after the end of that line, else on a new
        // line below. Overlapping text therefore lands on an extra line above the main one (perf_text_cff, perf_text_standard14).
        // Each element of the result is one output line; Segment.Row tells the row it comes from.
        private List<List<Segment>> BuildSegments()
        {
            List<List<Segment>> lines = new List<List<Segment>>();
            for (int ri = 0; ri < _rows.Count; ri++)
            {
                TextRow row = _rows[ri];
                List<Segment> segs = new List<Segment>();
                List<TextWord> lastWord = new List<TextWord>();
                foreach (TextWord w in row.Words)
                {
                    int best = -1;
                    for (int k = 0; k < segs.Count; k++)
                    {
                        double gap = w.FrameLeft - segs[k].Right;
                        double fs = Math.Max(lastWord[k].FontSize, 1.0);
                        if (gap > _options.GlueGap * fs || gap < -Math.Max(_options.OverlapTolerance * fs, 1.0)) continue;
                        best = k;
                        break;
                    }
                    Segment cur;
                    bool touching = false;
                    if (best < 0)
                    {
                        cur = new Segment();
                        cur.Left = w.FrameLeft;
                        cur.Row = ri;
                        segs.Add(cur);
                        lastWord.Add(w);
                    }
                    else
                    {
                        cur = segs[best];
                        touching = w.FrameLeft - cur.Right < -_options.TouchOverlap * Math.Max(lastWord[best].FontSize, 1.0);
                        if (!touching) cur.Length++;
                        lastWord[best] = w;
                    }
                    cur.Words.Add(w);
                    cur.Touching.Add(touching);
                    cur.Length += w.Text.Length;
                    cur.Right = Math.Max(cur.Right, w.FrameRight);
                }
                foreach (Segment sg in segs)
                {
                    if (AllRightToLeft(sg.Words)) sg.Length += 2;
                }
                if (segs.Count == 1)
                {
                    lines.Add(segs);
                    continue;
                }
                segs.Sort(delegate (Segment a, Segment b)
                {
                    int c = a.Right.CompareTo(b.Right);
                    return c != 0 ? c : a.Left.CompareTo(b.Left);
                });
                List<List<Segment>> rowLines = new List<List<Segment>>();
                foreach (Segment sg in segs)
                {
                    List<Segment> last = rowLines.Count > 0 ? rowLines[rowLines.Count - 1] : null;
                    if (last != null && sg.Left >= last[last.Count - 1].Right - _options.OverlapTolerance * Math.Max(row.FontSize, 1.0))
                    {
                        last.Add(sg);
                    }
                    else
                    {
                        List<Segment> nl = new List<Segment>();
                        nl.Add(sg);
                        rowLines.Add(nl);
                    }
                }
                lines.AddRange(rowLines);
            }
            return lines;
        }

        // The x extents of all segments of the page are merged into stripes (x ranges that no segment crosses). A stripe
        // cannot start before the text of the previous stripe has ended, even when the two are on different rows: three
        // corpus pages carry an invisible 32 character line in the bottom left corner and every other line starts at
        // column 35 (32 + StripeGap).
        // The x extents of all segments of the page are merged into stripes (x ranges that no segment crosses). The first
        // stripe starts at column 0, every other one StripeGap columns after the end of the text of the previous stripe, even
        // when the two are on different rows (probe: a line of 30 characters, then a word far to the right on the next line
        // sits at column 33, however far it is; three corpus pages carry an invisible 32 character line in the bottom left
        // corner and every other line starts at column 35). A stripe that is crossed by a segment of an earlier one is
        // merged with it, and its words are placed by x.
        private int[] StripeShifts(List<List<Segment>> rows, double x0, double pitch)
        {
            List<Segment> all = new List<Segment>();
            foreach (List<Segment> r in rows) all.AddRange(r);
            List<KeyValuePair<int, Segment>> order = new List<KeyValuePair<int, Segment>>();
            for (int i = 0; i < all.Count; i++) order.Add(new KeyValuePair<int, Segment>(i, all[i]));
            order.Sort(delegate (KeyValuePair<int, Segment> a, KeyValuePair<int, Segment> b)
            {
                int c = a.Value.Left.CompareTo(b.Value.Left);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            List<double> stripeLeft = new List<double>();
            double stripeRight = 0;
            foreach (KeyValuePair<int, Segment> kv in order)
            {
                Segment sg = kv.Value;
                if (stripeLeft.Count > 0 && sg.Left <= stripeRight)
                {
                    stripeRight = Math.Max(stripeRight, sg.Right);
                }
                else
                {
                    stripeLeft.Add(sg.Left);
                    stripeRight = sg.Right;
                }
                sg.Stripe = stripeLeft.Count - 1;
            }
            int[] shifts = new int[stripeLeft.Count];
            int[] rawEnd = new int[stripeLeft.Count];
            double maxRight = x0;
            int maxLen = 0;
            for (int k = 0; k < rawEnd.Length; k++) rawEnd[k] = int.MinValue;
            foreach (Segment sg in all)
            {
                rawEnd[sg.Stripe] = Math.Max(rawEnd[sg.Stripe], Col(sg.Left, x0, pitch) + sg.Length);
                maxRight = Math.Max(maxRight, sg.Right);
                maxLen = Math.Max(maxLen, sg.Length);
            }
            // The shift is bounded by the width of the text in columns plus the longest segment and one gap so the output stays linear in the glyph count.
            int pageCols = (int)Math.Ceiling((maxRight - x0) / pitch) + maxLen + _options.StripeGap;
            int prevEnd = int.MinValue;
            for (int k = 0; k < stripeLeft.Count; k++)
            {
                int natural = Col(stripeLeft[k], x0, pitch);
                int shift = k > 0 ? Math.Min(prevEnd + _options.StripeGap - natural, pageCols - natural) : 0;
                shifts[k] = shift;
                prevEnd = Math.Max(natural, rawEnd[k]) + shift;
            }
            return shifts;
        }

        internal List<double[]> SegmentStats()
        {
            List<double[]> r = new List<double[]>();
            foreach (List<Segment> segs in BuildSegments())
                foreach (Segment sg in segs) r.Add(new[] { (double)sg.Length, sg.Right - sg.Left });
            return r;
        }

        private double LongestSegmentPitch()
        {
            double[] best = null;
            foreach (double[] q in SegmentStats()) if (best == null || q[0] > best[0]) best = q;
            return best != null && best[0] > 0 ? best[1] / best[0] : 0;
        }

        private double SegmentPitch()
        {
            double width = 0, chars = 0;
            foreach (List<Segment> segs in BuildSegments())
            {
                foreach (Segment sg in segs)
                {
                    width += sg.Right - sg.Left;
                    chars += sg.Length;
                }
            }
            return chars > 0 ? width / chars : 0;
        }

        private string BuildPhysicalText()
        {
            if (_rows.Count == 0) return "\f";
            double x0 = double.MaxValue;
            foreach (TextWord w in _words) x0 = Math.Min(x0, w.FrameLeft);
            double pitch = _pitch > 0 ? _pitch : 1.0;
            List<List<Segment>> rows = BuildSegments();
            int[] shifts = StripeShifts(rows, x0, pitch);
            StringBuilder sb = new StringBuilder();
            int prevRow = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                int ri = rows[i][0].Row;
                if (ri != prevRow && prevRow >= 0)
                {
                    int blanks = BlankLines(_rows[prevRow], _rows[ri]);
                    for (int k = 0; k < blanks; k++) sb.Append("\r\n");
                }
                prevRow = ri;
                StringBuilder line = new StringBuilder();
                foreach (Segment sg in rows[i])
                {
                    int c = Col(sg.Left, x0, pitch) + shifts[sg.Stripe];
                    if (line.Length > 0 && c < line.Length + 1) c = line.Length + 1;
                    if (c > line.Length) line.Append(' ', c - line.Length);
                    line.Append(sg.Render());
                }
                sb.Append(line.ToString());
                sb.Append("\r\n");
            }
            sb.Append('\f');
            return sb.ToString();
        }

        private int BlankLines(TextRow prev, TextRow cur)
        {
            double fs = Math.Max(prev.FontSize, 1.0);
            double r = (cur.Baseline - prev.Baseline) / fs;
            int n = (int)Math.Floor((r - _options.BlankLineOffset) / _options.BlankLineUnit);
            if (n < 0) n = 0;
            if (n > _options.MaxBlankLines) n = _options.MaxBlankLines;
            return n;
        }

        // ---------------------------------------------------------------------------------------------------
        // Reading order text
        // ---------------------------------------------------------------------------------------------------

        private static string RowText(TextRow row)
        {
            return JoinWords(row.Words);
        }

        private string BuildReadingText()
        {
            if (_rows.Count == 0) return "\f";
            StringBuilder sb = new StringBuilder();
            foreach (List<TextRow> block in _columnBlocks)
            {
                TextRow prevRow = null;
                foreach (TextRow row in block)
                {
                    string t = RowText(row);
                    if (prevRow != null)
                    {
                        if (_options.Dehyphenate && EndsWithHyphen(sb) && t.Length > 0 && char.IsLower(t[0]))
                        {
                            sb.Length--;
                        }
                        else if (Math.Abs(row.FontSize - prevRow.FontSize) > _options.FontSizeChange * 0.5 * Math.Max(prevRow.FontSize, 1))
                        {
                            sb.Append("\r\n");
                        }
                        else
                        {
                            sb.Append(' ');
                        }
                    }
                    sb.Append(t);
                    prevRow = row;
                }
                sb.Append("\r\n\r\n");
            }
            sb.Append('\f');
            return sb.ToString();
        }

        private static bool EndsWithHyphen(StringBuilder sb)
        {
            return sb.Length >= 2 && sb[sb.Length - 1] == '-' && char.IsLetter(sb[sb.Length - 2]);
        }
    }
}
