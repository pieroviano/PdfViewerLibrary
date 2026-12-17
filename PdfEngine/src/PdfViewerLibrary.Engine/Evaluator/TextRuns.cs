// Ported (reduced) from pdf.js src/core/text_extraction.js (TextRuns, getSpaceThreshold, isSpaceGap, getBaselineDistance,
// getLineShift, makeItem, makeSpaceItem, transformAt, inferSpaces, getSpanText, createGlyph), src/core/text_layer_font.js
// (isZeroWidth) and src/shared/util.js (normalizeUnicode) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What is kept: the grouping of glyphs into runs along a baseline, the word space heuristics (a font space and a
// 0.102 em tracking threshold), the line end detection (a baseline shift of more than the run height ends the line, half
// of it when the cursor moves back), the attachment of zero width marks to their base glyph, and one text item per run
// with the leading space item of the gap to the previous run.
// What is left out, which this reduced version approximates by the simple rules above: the zero advance letter holding,
// the detection of overprinted glyphs (fake bold, shadows), the composition of spacing accents, the right to left runs
// (bidi reordering, mirrored glyphs, spaces on the right), the pending line break, the /ActualText replacement, the text
// layer font fitting (kerning, tracking, ligature and spacing fit: widths are the PDF advances), the merging and
// reordering of runs into lines (layoutBidiLines, mergeRuns, compactSpaces) and the structure tree. The output
// is therefore close to pdf.js but not identical for complex scripts and overprinted text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal sealed class TextRunGlyph
    {
        public string Unicode;
        public double Offset;
        public double Advance;
        public double CharSpacing;
        public bool Space;
        public bool TrackingStart;
    }

    internal sealed class TextRun
    {
        public string FontName;
        public float[] Transform;
        public double Scale;
        public double Height;
        public double? SpaceWidth;
        public bool Vertical;
        public bool IsArtifact;
        public TextItem LeadingSpace;
        public readonly List<TextRunGlyph> Glyphs = new List<TextRunGlyph>();
        public bool HasEOL;
    }

    internal static class TextUtil
    {
        public const double MinCssSpacing = 1.0 / 160;
        public const double MaxGlyphOverlap = 200;
        public const double PositionTolerance = 0.75;
        public const double MinSpaceThreshold = 102; // thousandths of an em
        public const double MaxSpaceWidth = 333; // thousandths of an em
        public const double Type3SpaceFactor = 0.25;

        private static readonly Regex NormalizeRegex = new Regex(
            "([\u00a0\u00b5\u037e\u0eb3\u2000-\u200a\u202f\u2126\ufb00-\ufb04\ufb06\ufb20-\ufb36\ufb38-\ufb3c\ufb3e\ufb40\ufb41\ufb43\ufb44\ufb46-\ufba1\ufba4-\ufba9\ufbae-\ufbb1\ufbd3-\ufbdc\ufbde-\ufbe7\ufbea-\ufbf8\ufbfc\ufbfd\ufc00-\ufc5d\ufc64-\ufcf1\ufcf5-\ufd3d\ufd88\ufdf4\ufdfa\ufdfb\ufe71\ufe77\ufe79\ufe7b\ufe7d]+)|(\ufb05+)",
            RegexOptions.CultureInvariant);

        /// <summary>pdf.js normalizeUnicode: NFKC of the ligature and presentation form characters only.</summary>
        public static string NormalizeUnicode(string str)
        {
            if (string.IsNullOrEmpty(str))
            {
                return str;
            }
            return NormalizeRegex.Replace(str, m => m.Groups[1].Success
                ? m.Groups[1].Value.Normalize(System.Text.NormalizationForm.FormKC)
                : "\u017ft");
        }

        /// <summary>pdf.js isZeroWidth: only non spacing marks and default ignorable code points.</summary>
        public static bool IsZeroWidth(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] < 0xad)
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c) && i + 1 < text.Length)
                {
                    int cp = char.ConvertToUtf32(c, text[i + 1]);
                    i++;
                    if (cp >= 0xE0000 && cp <= 0xE0FFF)
                    {
                        continue;
                    }
                    if (CharUnicodeInfo.GetUnicodeCategory(text, i - 1) == UnicodeCategory.NonSpacingMark)
                    {
                        continue;
                    }
                    return false;
                }
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }
                if (c == 0xad || c == 0x34f || c == 0x61c || c == 0x115f || c == 0x1160 || c == 0x17b4 || c == 0x17b5 ||
                    (c >= 0x180b && c <= 0x180f) || (c >= 0x200b && c <= 0x200f) || (c >= 0x202a && c <= 0x202e) ||
                    (c >= 0x2060 && c <= 0x206f) || c == 0x3164 || (c >= 0xfe00 && c <= 0xfe0f) || c == 0xfeff ||
                    c == 0xffa0 || (c >= 0xfff0 && c <= 0xfff8))
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        public static double GetSpaceThreshold(double? spaceWidth, double leftAdvance, double rightAdvance)
        {
            if (spaceWidth == null)
            {
                // Type 3 glyph widths can be far outside the usual range of an em.
                double left = Math.Abs(leftAdvance);
                double right = Math.Abs(rightAdvance);
                double min = Math.Min(left, right);
                double t = Type3SpaceFactor * (min != 0 && !double.IsNaN(min) ? min : (left != 0 ? left : right));
                return t != 0 && !double.IsNaN(t) ? t : MinSpaceThreshold;
            }
            // Half of the font space, between 0.102 and 0.1665 em.
            double sw = spaceWidth.Value;
            if (double.IsNaN(sw))
            {
                sw = 0;
            }
            return Math.Max(MinSpaceThreshold, Math.Min(sw, MaxSpaceWidth) / 2);
        }

        public static bool IsSpaceGap(double gap, double charSpacing, bool explicitSpace, double? spaceWidth,
            double leftAdvance, double rightAdvance, double tracking = 0)
        {
            // A whitespace glyph separates words even when the next glyph is moved back over it (ISO 32000-2, 14.8.2.6.2).
            if (explicitSpace)
            {
                return true;
            }
            // Tracking can occupy part of a word gap already encoded by the author.
            double threshold = (tracking > 0 ? 0.8 : 1) * GetSpaceThreshold(spaceWidth, leftAdvance, rightAdvance);
            // A TJ can cancel a negative Tc, so the glyphs still touch.
            return gap - charSpacing - tracking > threshold && (charSpacing >= 0 || gap > MinSpaceThreshold);
        }

        public static bool HasSameAxes(float[] left, float[] right)
        {
            return left[0] == right[0] && left[1] == right[1] && left[2] == right[2] && left[3] == right[3];
        }

        // Offsets and advances along the baseline are in thousandths of an em.
        public static float[] TransformAt(float[] transform, double offset, bool vertical)
        {
            var result = (float[])transform.Clone();
            result[4] = (float)(result[4] + ((vertical ? -transform[2] : transform[0]) * offset) / 1000);
            result[5] = (float)(result[5] + ((vertical ? -transform[3] : transform[1]) * offset) / 1000);
            return result;
        }

        public static TextItem MakeItem(string str, string dir, float[] transform, double length, string fontName)
        {
            bool vertical = dir == "ttb";
            return new TextItem
            {
                Str = str,
                Dir = dir,
                Transform = ToDoubles(transform),
                Width = vertical ? Hypot(transform[0], transform[1]) : length,
                Height = vertical ? length : Hypot(transform[2], transform[3]),
                FontName = fontName,
                HasEOL = false,
            };
        }

        public static TextItem MakeSpaceItem(float[] transform, double advance, double length, string fontName, string dir)
        {
            return MakeItem(" ", dir, TransformAt(transform, advance, dir == "ttb"), Math.Max(0, length), fontName);
        }

        public static double[] ToDoubles(float[] f)
        {
            var d = new double[f.Length];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = f[i];
            }
            return d;
        }

        public static double Hypot(double a, double b)
        {
            return Math.Sqrt(a * a + b * b);
        }

        // The move across the baseline from the origin `from` to `to`, in page units, without the text rise change.
        public static double GetLineShift(float[] from, double[] fromRise, float[] to, double[] toRise, double pa, double pb,
            double baselineLength)
        {
            double dx = to[4] - from[4] - (toRise[0] - fromRise[0]);
            double dy = to[5] - from[5] - (toRise[1] - fromRise[1]);
            return (dy * pa - dx * pb) / baselineLength;
        }

        /// <summary>The characters of the Hebrew, Arabic and related right to left blocks.</summary>
        public static bool IsRtlGlyph(string unicode)
        {
            if (string.IsNullOrEmpty(unicode))
            {
                return false;
            }
            char c = unicode[0];
            return (c >= 0x0590 && c <= 0x08ff) || c == 0x200f || (c >= 0xfb1d && c <= 0xfdff) || (c >= 0xfe70 && c <= 0xfeff);
        }
    }

    /// <summary>Collects the glyphs drawn by getTextContent into runs and emits the text items.</summary>
    internal sealed class TextRuns
    {
        private readonly Action<object> _emit;

        private TextRun _run;

        // The run of the last glyph, which may already be flushed.
        private TextRun _prevRun;
        private TextRunGlyph _prevGlyph;
        private readonly float[] _prevTransform = new float[6];
        private double[] _prevTextRise;
        private bool _space;
        private bool _trackingStart;

        // Open artifact sequences hide their glyphs from assistive technology.
        public int ArtifactDepth;

        public TextRuns(Action<object> emit)
        {
            _emit = emit;
        }

        public void AddSpace()
        {
            _space = true;
        }

        public void ResetTracking()
        {
            _trackingStart = true;
        }

        public void AddGlyph(string fontName, float[] transform, double[] textRise, string unicode, double advance,
            double charSpacing, double? spaceWidth, bool vertical)
        {
            // Project onto the writing axis: +x for horizontal text, -y for vertical.
            int axis = vertical ? 2 : 0;
            int sign = vertical ? -1 : 1;
            double a = sign * transform[axis], b = sign * transform[axis + 1], x = transform[4], y = transform[5];
            TextRun prevRun = _prevRun;
            float[] prevTransform = _prevTransform;
            bool sameAxes = prevRun != null && prevRun.Vertical == vertical && TextUtil.HasSameAxes(transform, prevTransform);

            double scale = sameAxes ? prevRun.Scale : TextUtil.Hypot(a, b) / 1000;
            if (scale == 0 || double.IsNaN(scale) || double.IsInfinity(scale))
            {
                return;
            }

            TextItem leadingSpace = null;
            if (prevRun != null && prevRun.Vertical != vertical)
            {
                Reset();
                prevRun = null;
            }
            else if (prevRun != null)
            {
                TextRunGlyph baseGlyph = _prevGlyph;
                double prevScale = prevRun.Scale;
                double? prevSpaceWidth = prevRun.SpaceWidth;
                string prevFontName = prevRun.FontName;
                double height = prevRun.Height;
                double pa = sign * prevTransform[axis], pb = sign * prevTransform[axis + 1];
                double baselineLength = 1000 * prevScale;
                double along = ((x - prevTransform[4]) * pa + (y - prevTransform[5]) * pb) / baselineLength;
                // The cursor can move back from the end of a glyph, e.g. to draw a spacing accent or a copy over a glyph.
                bool movesBack = along < -TextUtil.PositionTolerance;
                double lineShift = TextUtil.GetLineShift(prevTransform, _prevTextRise, transform, textRise, pa, pb, baselineLength);
                double shift = Math.Abs(lineShift);
                TextRun run = _run;
                bool sameFontAndAxes = prevFontName == fontName && sameAxes;
                bool canAttach = run != null && sameFontAndAxes && !_space;
                if (canAttach && shift <= height && TextUtil.IsZeroWidth(unicode))
                {
                    // Keep the mark with its base. Preserve the PDF advance and text-state spacing when the mark moves
                    // the cursor.
                    baseGlyph.Unicode += unicode;
                    baseGlyph.Advance += advance;
                    baseGlyph.CharSpacing += charSpacing;
                    return;
                }
                // Some PDFs position each RTL glyph to the left of the previous one. Measure that gap from the new
                // glyph's right edge.
                bool rtl = along < 0 && !vertical && sameAxes && a * transform[3] - b * transform[2] > 0 &&
                    TextUtil.IsRtlGlyph(unicode) && TextUtil.IsRtlGlyph(baseGlyph.Unicode);
                double leftAdvance = rtl ? advance : baseGlyph.Advance;
                double leftSpacing = rtl ? charSpacing : baseGlyph.CharSpacing;
                double gap = (rtl ? -along : along) / prevScale - leftAdvance;
                // Allow rounding errors at the cutoff so a 200-unit TJ can still be kerning.
                bool overlaps = gap + 1e-6 < Math.Min(leftSpacing, 0) - TextUtil.MaxGlyphOverlap;
                // Joining RTL letters on the same baseline can overlap more when the cursor moves forward.
                bool backwards = (!rtl && movesBack) ||
                    (overlaps && (movesBack || !TextUtil.IsRtlGlyph(unicode) || !TextUtil.IsRtlGlyph(baseGlyph.Unicode)));
                bool farRtl = rtl && gap > 600;
                if (shift > height * (movesBack || overlaps ? 0.5 : 1))
                {
                    FlushRun(true);
                }
                else if (run == null || !sameFontAndAxes || farRtl || backwards ||
                    Math.Abs((y - run.Transform[5]) * pa - (x - run.Transform[4]) * pb) > baselineLength * 0.25)
                {
                    FlushRun(false);
                    // A gap to a mirrored glyph isn't measured from its edge. A whitespace glyph still separates the
                    // words when the next one overlaps the previous glyph but starts after its origin.
                    if ((!backwards || (_space && !rtl && !movesBack)) && !farRtl && a * pa + b * pb > 0 &&
                        TextUtil.IsSpaceGap(gap, leftSpacing, _space, prevSpaceWidth, baseGlyph.Advance, advance))
                    {
                        leadingSpace = TextUtil.MakeSpaceItem(rtl ? transform : prevTransform, leftAdvance, gap * prevScale,
                            rtl ? fontName : prevFontName, vertical ? "ttb" : "ltr");
                    }
                }
            }

            if (_run == null)
            {
                _run = new TextRun
                {
                    FontName = fontName,
                    Transform = (float[])transform.Clone(),
                    Scale = scale,
                    Height = TextUtil.Hypot(transform[2 - axis], transform[3 - axis]),
                    SpaceWidth = spaceWidth,
                    Vertical = vertical,
                    IsArtifact = ArtifactDepth > 0,
                    LeadingSpace = leadingSpace,
                };
            }
            TextRun current = _run;
            float[] start = current.Transform;
            double offset = ((x - start[4]) * a + (y - start[5]) * b) / (1000 * scale * scale);
            bool space = current.Glyphs.Count > 0 && _space;
            bool trackingStart = _trackingStart;
            _space = _trackingStart = false;
            var glyph = new TextRunGlyph
            {
                Unicode = unicode,
                Offset = offset,
                Advance = advance,
                CharSpacing = charSpacing,
                Space = space,
                TrackingStart = trackingStart,
            };
            current.Glyphs.Add(glyph);
            _prevRun = current;
            _prevGlyph = glyph;
            Array.Copy(transform, _prevTransform, 6);
            _prevTextRise = textRise;
        }

        public void AddEmptyText(float[] transform, double[] textRise, bool vertical)
        {
            TextRun prevRun = _prevRun;
            if (prevRun == null || prevRun.Vertical != vertical)
            {
                return;
            }
            int axis = vertical ? 2 : 0;
            int sign = vertical ? -1 : 1;
            float[] prevTransform = _prevTransform;
            double lineShift = TextUtil.GetLineShift(prevTransform, _prevTextRise, transform, textRise,
                sign * prevTransform[axis], sign * prevTransform[axis + 1], 1000 * prevRun.Scale);
            // Nothing is drawn, hence half a line is enough, as when the cursor moves back for a glyph.
            if (Math.Abs(lineShift) > 0.5 * prevRun.Height)
            {
                Flush(true);
            }
        }

        public void SettlePendingBreak()
        {
        }

        public void Flush(bool hasEOL = false)
        {
            FlushRun(hasEOL);
        }

        private void FlushRun(bool hasEOL)
        {
            TextRun run = _run;
            if (run != null)
            {
                run.HasEOL = hasEOL;
                EmitRun(run);
                _run = null;
            }
            else if (hasEOL && _prevRun != null)
            {
                _emit(new TextItem
                {
                    Str = string.Empty,
                    Dir = _prevRun.Vertical ? "ttb" : "ltr",
                    Transform = TextUtil.ToDoubles(_prevTransform),
                    FontName = _prevRun.FontName,
                    Width = 0,
                    Height = 0,
                    HasEOL = true,
                });
            }
        }

        public void Reset()
        {
            Flush();
            _prevRun = null;
            _prevGlyph = null;
            _space = false;
        }

        private static double GetGap(TextRunGlyph left, TextRunGlyph right)
        {
            return right.Offset - left.Offset - left.Advance;
        }

        // Decides which gaps of the run are word spaces (pdf.js inferSpaces without tracking inference).
        private static void InferSpaces(TextRun run)
        {
            List<TextRunGlyph> glyphs = run.Glyphs;
            for (int i = 1; i < glyphs.Count; i++)
            {
                TextRunGlyph left = glyphs[i - 1], right = glyphs[i];
                double gap = GetGap(left, right);
                right.Space = TextUtil.IsSpaceGap(gap, left.CharSpacing, right.Space, run.SpaceWidth, left.Advance, right.Advance, 0);
            }
        }

        private void EmitRun(TextRun run)
        {
            List<TextRunGlyph> glyphs = run.Glyphs;
            if (glyphs.Count == 0)
            {
                return;
            }
            InferSpaces(run);
            var sb = new System.Text.StringBuilder(glyphs[0].Unicode);
            for (int i = 1; i < glyphs.Count; i++)
            {
                if (glyphs[i].Space)
                {
                    sb.Append(' ');
                }
                sb.Append(glyphs[i].Unicode);
            }
            TextRunGlyph first = glyphs[0], last = glyphs[glyphs.Count - 1];
            double end = last.Offset + last.Advance;
            TextItem item = TextUtil.MakeItem(sb.ToString(), run.Vertical ? "ttb" : "ltr",
                TextUtil.TransformAt(run.Transform, first.Offset, run.Vertical), Math.Abs(end - first.Offset) * run.Scale,
                run.FontName);
            item.HasEOL = run.HasEOL;
            if (run.LeadingSpace != null)
            {
                _emit(run.LeadingSpace);
            }
            _emit(item);
        }
    }
}
