// Ported from pdf.js src/core/text_extraction.js (ActualText, TextRuns, inferTracking, inferSpaces, getBidiRun,
// splitBidiRun, getSpaceOnRight and the geometry helpers), src/core/text_layer_font.js (isZeroWidth, roundTextGap),
// src/core/accent_tables.js (SpacingAccents) and src/shared/util.js (normalizeUnicode) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The glyph to run grouping is complete: the zero advance letter holding (#handleZeroAdvance), the overprint detection
// (#findOverprint), the spacing accent composition, the pending line break, line runs, /ActualText replacement runs, the
// tracking inference and the word space heuristics. See TextExtraction.cs for the reading order layout.
//
// Left out, as they only serve the browser text layer: the text layer fonts (TextLayerFonts: addGlyph, addKerning,
// addSpaceGap, addJoiningForms, ligature rules) and the fitting of spans to them (fitSpacing, widthFittedItem, layoutRun,
// layoutSpan, fitSpan, mergeRuns, compactSpaces), because they need the metrics of a generated browser font; the
// intersector (hit testing of the text layer), the structure tree /ActualText (loadStructActualText), and the
// letterSpacing/wordSpacing/textLayerAdvance properties of the items. Where pdf.js consults the metrics of a font
// (getMetrics), the path without text layer fonts is taken, which is the one pdf.js itself takes when there is no idFactory.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal sealed class TextRunGlyph
    {
        public static readonly TextRunGlyph SpacePart = new TextRunGlyph { Unicode = " " };

        public string Unicode;
        public bool IsUnicodeVisual;
        public double Offset;
        public double Advance;
        public double CharSpacing;
        public bool Space;
        public bool TrackingStart;
        public bool Ligature;
        public bool IsActualText;

        public TextRunGlyph Clone()
        {
            return (TextRunGlyph)MemberwiseClone();
        }
    }

    internal sealed class TextRun
    {
        public string FontName;
        public float[] Transform;
        public double Scale;
        public double Height;
        public double? SpaceWidth;
        public bool Vertical;
        public bool RtlOverride;
        public bool IsArtifact;
        public TextItem LeadingSpace;
        public bool? SpaceOnRight;
        public List<TextRunGlyph> Glyphs = new List<TextRunGlyph>();
        public bool HasLigatures;
        public bool IsActualText;
        public bool LogicalRTL;
        public bool HasEOL;
        public LayoutEntry BidiRun;
        public bool? HasRtlGlyphCache;

        public TextRun WithGlyphs(List<TextRunGlyph> glyphs)
        {
            var copy = (TextRun)MemberwiseClone();
            copy.Glyphs = glyphs;
            return copy;
        }
    }

    internal static class TextUtil
    {
        public const double MinCssSpacing = 1.0 / 160;
        public const double MaxGlyphOverlap = 200;
        public const double MaxInlineSpace = 600; // thousandths of an em
        public const double MaxLineGap = 2; // font heights
        public const int MaxLineRuns = 32;
        public const double MaxAccentSlant = 0.5;
        public const double MaxOverprintShift = 100; // thousandths of an em
        public const double MaxZeroAdvanceShift = 2000; // thousandths of an em
        public const double PositionTolerance = 0.75;
        public const double MinSpaceThreshold = 102; // thousandths of an em
        public const double MaxSpaceWidth = 333; // thousandths of an em
        public const double Type3SpaceFactor = 0.25;
        public const double EdgeTolerance = 1e-3;
        public const double GapStep = 5; // thousandths of an em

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
                ? m.Groups[1].Value.Normalize(NormalizationForm.FormKC)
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

        /// <summary>JS Math.round (ties toward +Infinity).</summary>
        public static double JsRound(double x)
        {
            return Math.Floor(x + 0.5);
        }

        public static double RoundTextGap(double gap)
        {
            return JsRound(gap / GapStep) * GapStep + 0.0;
        }

        public static double GetSpaceThreshold(double? spaceWidth, double leftAdvance, double rightAdvance)
        {
            if (spaceWidth == null)
            {
                // Type 3 glyph widths can be far outside the usual range of an em.
                double left = Math.Abs(leftAdvance);
                double right = Math.Abs(rightAdvance);
                double min = Math.Min(left, right);
                double pick = min != 0 && !double.IsNaN(min) ? min : (left != 0 && !double.IsNaN(left) ? left : right);
                double t = Type3SpaceFactor * pick;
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

        public static bool HasSameAxes(double[] left, double[] right)
        {
            return left[0] == right[0] && left[1] == right[1] && left[2] == right[2] && left[3] == right[3];
        }

        public static bool HasReflectedBaseline(TextRun run)
        {
            double d = run.Transform[3];
            return !run.Vertical && d > 0 &&
                   (double)run.Transform[0] * d - (double)run.Transform[1] * run.Transform[2] < 0;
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

        public static double Round32(double v)
        {
            return (float)v;
        }

        public static double Hypot(double a, double b)
        {
            return Math.Sqrt(a * a + b * b);
        }

        // Offsets and advances along the baseline are in thousandths of an em. The result is single precision.
        public static double[] TransformAt(double[] transform, double offset, bool vertical)
        {
            var result = (double[])transform.Clone();
            result[4] = Round32(result[4] + ((vertical ? -transform[2] : transform[0]) * offset) / 1000);
            result[5] = Round32(result[5] + ((vertical ? -transform[3] : transform[1]) * offset) / 1000);
            return result;
        }

        public static double[] TransformAt(float[] transform, double offset, bool vertical)
        {
            return TransformAt(ToDoubles(transform), offset, vertical);
        }

        public static TextItem MakeItem(string str, string dir, double[] transform, double length, string fontName)
        {
            bool vertical = dir == "ttb";
            return new TextItem
            {
                Str = str,
                Dir = dir,
                Transform = transform,
                Width = vertical ? Hypot(transform[0], transform[1]) : length,
                Height = vertical ? length : Hypot(transform[2], transform[3]),
                FontName = fontName,
                HasEOL = false,
            };
        }

        public static TextItem MakeSpaceItem(double[] transform, double advance, double length, string fontName, string dir)
        {
            return MakeItem(" ", dir, TransformAt(transform, advance, dir == "ttb"), Math.Max(0, length), fontName);
        }

        public static TextItem MakeSpaceItem(float[] transform, double advance, double length, string fontName, string dir)
        {
            return MakeSpaceItem(ToDoubles(transform), advance, length, fontName, dir);
        }

        // Project the distance between two origins onto a shared baseline.
        public static double GetBaselineDistance(double[] from, double[] to, double tolerance, double? lengthArg,
            bool vertical = false)
        {
            int axis = vertical ? 2 : 0;
            double a = from[axis], b = from[axis + 1], c = to[axis], d = to[axis + 1];
            double dot = a * c + b * d;
            if (dot <= 0 || Math.Abs(a * d - b * c) > 1e-6 * dot)
            {
                return double.NaN;
            }
            double dx = to[4] - from[4], dy = to[5] - from[5];
            double length = lengthArg ?? (b == 0 ? Math.Abs(a) : Hypot(a, b));
            return Math.Abs(a * dy - b * dx) <= length * tolerance
                ? (a * dx + b * dy) / (vertical ? -length : length)
                : double.NaN;
        }

        public static double GetBaselineDistance(float[] from, float[] to, double tolerance, double? length,
            bool vertical = false)
        {
            return GetBaselineDistance(ToDoubles(from), ToDoubles(to), tolerance, length, vertical);
        }

        public static TextRunGlyph CreateGlyph(string unicode, bool isUnicodeVisual, double offset, double advance,
            double charSpacing, bool space, bool trackingStart)
        {
            return new TextRunGlyph
            {
                Unicode = unicode,
                IsUnicodeVisual = isUnicodeVisual,
                Offset = offset,
                Advance = advance,
                CharSpacing = charSpacing,
                Space = space,
                TrackingStart = trackingStart,
                // A single PDF glyph can map to several Unicode characters.
                Ligature = unicode.Length > 2 || (unicode.Length == 2 && BidiUtil.CodePointAt(unicode, 0) <= 0xffff),
            };
        }

        // The move across the baseline from the origin `from` to `to`, in page units, without the text rise change.
        public static double GetLineShift(float[] from, double[] fromRise, float[] to, double[] toRise, double pa, double pb,
            double baselineLength)
        {
            double dx = to[4] - from[4] - (toRise[0] - fromRise[0]);
            double dy = to[5] - from[5] - (toRise[1] - fromRise[1]);
            return (dy * pa - dx * pb) / baselineLength;
        }

        public static double GetGap(TextRunGlyph left, TextRunGlyph right)
        {
            return right.Offset - left.Offset - left.Advance;
        }

        public static bool IsNonSpacingMarkOnly(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }
            foreach (int cp in BidiUtil.CodePoints(s))
            {
                if (BidiUtil.Category(cp) != UnicodeCategory.NonSpacingMark)
                {
                    return false;
                }
            }
            return true;
        }

        // /^(?!\p{Lm})\p{L}\p{M}*$/u
        public static bool IsAccentBase(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }
            List<int> cps = BidiUtil.CodePoints(s);
            UnicodeCategory first = BidiUtil.Category(cps[0]);
            if (!BidiUtil.IsLetter(first) || first == UnicodeCategory.ModifierLetter)
            {
                return false;
            }
            for (int i = 1; i < cps.Count; i++)
            {
                if (!BidiUtil.IsMark(BidiUtil.Category(cps[i])))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>JS /^\s+$/ (the JS whitespace set differs from the .NET one).</summary>
        public static bool IsJsWhitespaceOnly(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }
            foreach (char c in s)
            {
                bool ws = c == ' ' || (c >= '\t' && c <= '\r') || c == 0xa0 || c == 0x1680 || (c >= 0x2000 && c <= 0x200a) ||
                          c == 0x2028 || c == 0x2029 || c == 0x202f || c == 0x205f || c == 0x3000 || c == 0xfeff;
                if (!ws)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Whether a text is exactly one code point (JS /^.$/su).</summary>
        public static bool IsSingleCodePoint(string s)
        {
            return !string.IsNullOrEmpty(s) && BidiUtil.CodePoints(s).Count == 1;
        }

        public static bool HasMirroredCharacter(string s)
        {
            foreach (int cp in BidiUtil.CodePoints(s))
            {
                if (BidiTables.HasMirroredChar(BidiUtil.FromCodePoint(cp)))
                {
                    return true;
                }
            }
            return false;
        }

        // pdf.js SpacingAccents: spacing accent -> (combining marks, whether all marks are above the letter).
        public static readonly Dictionary<string, KeyValuePair<string, bool>> SpacingAccents = BuildAccents();

        private static Dictionary<string, KeyValuePair<string, bool>> BuildAccents()
        {
            var d = new Dictionary<string, KeyValuePair<string, bool>>();
            Action<string, string, bool> add = (k, m, above) => d[k] = new KeyValuePair<string, bool>(m, above);
            add("\u005e", "\u0302", true);
            add("\u0060", "\u0300", true);
            add("\u00a8", "\u0308", true);
            add("\u00af", "\u0304", true);
            add("\u00b4", "\u0301", true);
            add("\u00b8", "\u0327", false);
            add("\u02c6", "\u0302", true);
            add("\u02c7", "\u030c", true);
            add("\u02c9", "\u0304", true);
            add("\u02ca", "\u0301", true);
            add("\u02cb", "\u0300", true);
            add("\u02d8", "\u0306", true);
            add("\u02d9", "\u0307", true);
            add("\u02da", "\u030a", true);
            add("\u02db", "\u0328", false);
            add("\u02dc", "\u0303", true);
            add("\u02dd", "\u030b", true);
            add("\u037a", "\u0345", false);
            add("\u0384", "\u0301", true);
            add("\u0385", "\u0308\u0301", true);
            add("\u1fbd", "\u0313", true);
            add("\u1fbf", "\u0313", true);
            add("\u1fc0", "\u0342", true);
            add("\u1fc1", "\u0308\u0342", true);
            add("\u1fcd", "\u0313\u0300", true);
            add("\u1fce", "\u0313\u0301", true);
            add("\u1fcf", "\u0313\u0342", true);
            add("\u1fdd", "\u0314\u0300", true);
            add("\u1fde", "\u0314\u0301", true);
            add("\u1fdf", "\u0314\u0342", true);
            add("\u1fed", "\u0308\u0300", true);
            add("\u1fee", "\u0308\u0301", true);
            add("\u1fef", "\u0300", true);
            add("\u1ffd", "\u0301", true);
            add("\u1ffe", "\u0314", true);
            add("\u2017", "\u0333", false);
            add("\u203e", "\u0305", true);
            add("\u2e2f", "\u033e", true);
            add("\u309b", "\u3099", false);
            add("\u309c", "\u309a", false);
            add("\ua67f", "\ua67d", true);
            add("\ufc5e", "\u064c\u0651", false);
            add("\ufc5f", "\u064d\u0651", false);
            add("\ufc60", "\u064e\u0651", false);
            add("\ufc61", "\u064f\u0651", false);
            add("\ufc62", "\u0650\u0651", false);
            add("\ufc63", "\u0651\u0670", false);
            add("\ufe49", "\u0305", true);
            add("\ufe4a", "\u0305", true);
            add("\ufe4b", "\u0305", true);
            add("\ufe4c", "\u0305", true);
            add("\ufe70", "\u064b", false);
            add("\ufe72", "\u064c", false);
            add("\ufe74", "\u064d", false);
            add("\ufe76", "\u064e", false);
            add("\ufe78", "\u064f", false);
            add("\ufe7a", "\u0650", false);
            add("\ufe7c", "\u0651", false);
            add("\ufe7e", "\u0652", false);
            add("\uff3e", "\u0302", true);
            add("\uff40", "\u0300", true);
            add("\uffe3", "\u0304", true);
            return d;
        }
    }

    /// <summary>The replacement of a marked content sequence with /ActualText (pdf.js ActualText).</summary>
    internal sealed class ActualText
    {
        private sealed class First
        {
            public string FontName;
            public float[] Transform;
            public double[] Rise;
            public double A, B, Length, LengthSquared, LineTolerance;
            public double? SpaceWidth;
            public bool Vertical;
            public double CharSpacing;
        }

        private First _first;
        private bool _firstIsWhitespace;
        private int _glyphCount;
        private double _start;
        private double _end;

        public readonly string Text;
        public readonly int Level;

        // The drawn glyphs only give their metrics to the text layer font: not used without text layer fonts.
        public readonly TextRuns DrawnRuns;

        public ActualText(string text, int level, TextRuns drawnRuns)
        {
            Text = text;
            Level = level;
            DrawnRuns = drawnRuns;
        }

        public void AddGlyph(string fontName, float[] transform, double[] rise, double advance, double charSpacing,
            double? spaceWidth, bool vertical, bool isWhitespace)
        {
            int axis = vertical ? 2 : 0;
            int sign = vertical ? -1 : 1;
            double a = sign * (double)transform[axis], b = sign * (double)transform[axis + 1];
            if ((a == 0 && b == 0) || double.IsNaN(a) || double.IsInfinity(a) || double.IsNaN(b) || double.IsInfinity(b) ||
                double.IsNaN(advance) || double.IsInfinity(advance))
            {
                return;
            }
            _glyphCount++;

            First first = _first;
            // Whitespace supplies a baseline until the first non-whitespace glyph.
            if (first == null || (_firstIsWhitespace && !isWhitespace))
            {
                _first = new First
                {
                    FontName = fontName,
                    Transform = (float[])transform.Clone(),
                    Rise = rise,
                    A = a,
                    B = b,
                    Length = TextUtil.Hypot(a, b),
                    LengthSquared = a * a + b * b,
                    LineTolerance = 0.5 * TextUtil.Hypot(transform[2 - axis], transform[3 - axis]),
                    SpaceWidth = spaceWidth,
                    Vertical = vertical,
                    CharSpacing = charSpacing,
                };
                _firstIsWhitespace = isWhitespace;
                _start = 0;
                _end = Math.Max(0, advance);
                return;
            }
            // A span has one baseline: only the glyphs on the line of the first one give the extent of the replacement.
            double projection = a * first.A + b * first.B;
            if (first.Vertical != vertical || projection <= 0 ||
                Math.Abs(TextUtil.GetLineShift(first.Transform, first.Rise, transform, rise, first.A, first.B, first.Length)) >
                first.LineTolerance)
            {
                return;
            }
            double offset = (1000 * ((transform[4] - (double)first.Transform[4]) * first.A +
                                     (transform[5] - (double)first.Transform[5]) * first.B)) / first.LengthSquared;
            double scale = projection / first.LengthSquared;
            _start = Math.Min(_start, offset);
            double end = offset + Math.Max(0, advance * scale);
            if (end >= _end)
            {
                _end = end;
                first.CharSpacing = charSpacing * scale;
            }
        }

        public void Emit(TextRuns textRuns)
        {
            if (DrawnRuns != null)
            {
                DrawnRuns.Flush();
            }
            if (_first == null)
            {
                return;
            }
            // A whitespace replacement separates words like a whitespace glyph.
            if (TextUtil.IsJsWhitespaceOnly(Text))
            {
                textRuns.AddSpace();
            }
            else
            {
                First f = _first;
                textRuns.AddActualText(f.FontName, f.Transform, f.Rise, f.CharSpacing, f.SpaceWidth, f.Vertical, Text, _start,
                    _end - _start,
                    // One glyph replaced by one code point is drawn like a plain glyph.
                    _glyphCount == 1 && TextUtil.IsSingleCodePoint(Text));
            }
        }
    }

    /// <summary>
    /// The evaluator walks each content stream in PDF drawing order. A run retains the cursor positions on one baseline
    /// and with one font and text transform (pdf.js TextRuns).
    /// </summary>
    internal sealed class TextRuns
    {
        private sealed class HeldZero
        {
            public bool IsMark;
            public string FontName;
            public float[] Transform;
            public double[] TextRise;
            public string Unicode;
            public bool IsUnicodeVisual;
            public bool IsActualText;
            public double CharSpacing;
            public double? SpaceWidth;
            public bool Space;
            public bool TrackingStart;
        }

        private sealed class PendingBreak
        {
            public TextRun Before;
            public TextRun After;
            public float[] Transform;
            public double[] TextRise;
            public double Tolerance;
        }

        private sealed class Overprint
        {
            public TextRun Run;
            public int Index;
        }

        private readonly Action<object> _emit;
        private readonly TextExtraction _textExtraction;
        private TextRun _run;

        // The run of the last glyph, which may already be flushed.
        private TextRun _prevRun;
        private TextRunGlyph _prevGlyph;

        // Copied, since the caller reuses its transform for the next glyph.
        private readonly float[] _prevTransform = new float[6];
        private double[] _prevTextRise;
        private bool _space;
        private bool _trackingStart;

        // A run followed by text below its line, which ends the line unless some text comes back to its baseline.
        private PendingBreak _pendingBreak;

        // The last horizontal runs flushed on the current line.
        private readonly List<TextRun> _lineRuns = new List<TextRun>();

        // Zero-advance RTL letters or a mark, held until the next glyph: some fonts draw them ahead of the cursor, which
        // then moves back to draw a glyph under them.
        private List<HeldZero> _zeroAdvance = new List<HeldZero>();

        // The original of the last dropped glyph, used to find the rest of a copy.
        private Overprint _overprinted;

        /// <summary>A run doesn't mix glyphs with and without the override.</summary>
        public bool RtlOverride;

        /// <summary>Open artifact sequences hide their glyphs from assistive technology.</summary>
        public int ArtifactDepth;

        public TextRuns(Action<object> emit, TextExtraction textExtraction)
        {
            _emit = emit;
            _textExtraction = textExtraction;
        }

        public void AddSpace()
        {
            _space = true;
        }

        public void ResetTracking()
        {
            _trackingStart = true;
        }

        public void AddActualText(string fontName, float[] transform, double[] rise, double charSpacing, double? spaceWidth,
            bool vertical, string unicode, double start, double advance, bool singleGlyph)
        {
            if (!singleGlyph)
            {
                // Keep the replacement in one item with its own fitting.
                Flush();
            }
            // No word break between consecutive replacements (ISO 32000-1, 14.9.4).
            bool joined = !_space && _prevRun != null && _prevRun.IsActualText;
            AddGlyph(fontName, start != 0 ? ToF32(TextUtil.TransformAt(transform, start, vertical)) : transform, rise, unicode,
                false, advance, charSpacing, spaceWidth, vertical, singleGlyph, true);
            TextRun run = _run;
            if (run != null && !singleGlyph)
            {
                run.IsActualText = true;
                if (joined)
                {
                    run.LeadingSpace = null;
                    run.SpaceOnRight = null;
                }
                // Single-character replacements can have their own advance too.
                run.Glyphs[0].Ligature = run.HasLigatures = true;
                Flush();
            }
        }

        private static float[] ToF32(double[] d)
        {
            var f = new float[d.Length];
            for (int i = 0; i < d.Length; i++)
            {
                f[i] = (float)d[i];
            }
            return f;
        }

        // Return false when the glyph has been held for a later glyph. The glyphs to attach, if any, are in `held`.
        private bool HandleZeroAdvance(string fontName, float[] transform, double[] textRise, string unicode,
            bool isUnicodeVisual, double advance, double charSpacing, double? spaceWidth, bool vertical, bool isActualText,
            out List<HeldZero> heldResult)
        {
            heldResult = null;
            List<HeldZero> held = _zeroAdvance;
            bool zeroAdvance = !vertical && advance == 0 &&
                               (double)transform[0] * transform[3] - (double)transform[1] * transform[2] > 0;
            bool holdLetter = zeroAdvance && BidiUtil.IsRtlGlyph(unicode);
            if (held.Count > 0)
            {
                HeldZero first = held[0];
                HeldZero last = held[held.Count - 1];
                if (advance == 0 && !_space && TextUtil.IsZeroWidth(unicode) &&
                    IsNearZeroAdvance(last, fontName, transform, 0))
                {
                    // A mark on the last held letter.
                    last.Unicode += unicode;
                    last.CharSpacing += charSpacing;
                    return false;
                }
                if (!vertical && advance > 0 && (!first.IsMark || (BidiUtil.IsRtlGlyph(unicode) && IsAfterPrevGlyph(transform))) &&
                    held.TrueForAll(zero => IsNearZeroAdvance(zero, fontName, transform, advance)))
                {
                    _zeroAdvance = new List<HeldZero>();
                    _space = _space || first.Space;
                    _trackingStart = _trackingStart || first.TrackingStart;
                    heldResult = held;
                    return true;
                }
                if (!holdLetter || first.IsMark || !IsNearZeroAdvance(first, fontName, transform, 0))
                {
                    ReplayZeroAdvance();
                }
            }
            // RTL text drawn from left to right can draw a mark before its base, even when a word space precedes the mark.
            bool isMark = zeroAdvance && !holdLetter && !(_run != null && _run.LogicalRTL) &&
                          TextUtil.IsNonSpacingMarkOnly(unicode);
            if (!holdLetter && !isMark)
            {
                return true;
            }
            if (isMark && !_space && IsAfterLtrBase(fontName, transform))
            {
                // Marks on the active run are attached by addGlyph.
                if (_run != null)
                {
                    return true;
                }
                if (_textExtraction.AttachMark(_prevRun, _prevGlyph, unicode, charSpacing))
                {
                    return false;
                }
            }
            _zeroAdvance.Add(new HeldZero
            {
                IsMark = isMark,
                FontName = fontName,
                Transform = (float[])transform.Clone(),
                TextRise = textRise,
                Unicode = unicode,
                IsUnicodeVisual = isUnicodeVisual,
                IsActualText = isActualText,
                CharSpacing = charSpacing,
                SpaceWidth = spaceWidth,
                Space = _space,
                TrackingStart = _trackingStart,
            });
            _space = _trackingStart = false;
            return false;
        }

        // Whether a glyph is on the baseline of a held zero-advance letter and, when it has an advance, starts before the
        // letter and ends after it.
        private static bool IsNearZeroAdvance(HeldZero zero, string fontName, float[] transform, double advance)
        {
            float[] t = zero.Transform;
            if (zero.FontName != fontName || !TextUtil.HasSameAxes(t, transform))
            {
                return false;
            }
            double length = TextUtil.Hypot(t[0], t[1]);
            double along = TextUtil.GetBaselineDistance(t, transform, TextUtil.Hypot(t[2], t[3]), length);
            double em = length / 1000;
            if (advance == 0)
            {
                return Math.Abs(along) <= TextUtil.MaxZeroAdvanceShift * em;
            }
            // After a word space, moving back to draw the base identifies a mark positioned over that base.
            double maxAlong = zero.IsMark && zero.Space ? -TextUtil.PositionTolerance : TextUtil.PositionTolerance;
            return along <= maxAlong && along + advance * em >= -TextUtil.PositionTolerance;
        }

        // A marked-content boundary can flush the LTR base before its mark arrives.
        private bool IsAfterLtrBase(string fontName, float[] transform)
        {
            TextRunGlyph b = _prevGlyph;
            if (b == null || !BidiUtil.IsLtrMarkBase(BidiUtil.CodePointAt(b.Unicode, 0)))
            {
                return false;
            }
            if (_run != null)
            {
                return true;
            }
            TextRun run = _prevRun;
            if (run.Vertical || run.HasEOL || run.IsActualText || run.FontName != fontName ||
                !TextUtil.HasSameAxes(_prevTransform, transform))
            {
                return false;
            }
            double distance = TextUtil.GetBaselineDistance(_prevTransform, transform, run.Height / 2, 1000 * run.Scale);
            double end = (b.Advance + Math.Max(0, b.CharSpacing)) * run.Scale;
            return distance >= -TextUtil.PositionTolerance && distance <= end + TextUtil.PositionTolerance;
        }

        // Whether a glyph isn't drawn on the left of the previous one on its line.
        private bool IsAfterPrevGlyph(float[] transform)
        {
            float[] t = _prevTransform;
            if (_prevGlyph == null || !TextUtil.HasSameAxes(t, transform))
            {
                return true;
            }
            double distance = TextUtil.GetBaselineDistance(t, transform, TextUtil.Hypot(t[2], t[3]), null);
            return double.IsNaN(distance) || distance > 0;
        }

        // Add the held letters as drawn, without the next glyph.
        private void ReplayZeroAdvance()
        {
            List<HeldZero> held = _zeroAdvance;
            if (held.Count == 0)
            {
                return;
            }
            _zeroAdvance = new List<HeldZero>();
            bool space = _space, trackingStart = _trackingStart;
            foreach (HeldZero zero in held)
            {
                _space = zero.Space;
                _trackingStart = zero.TrackingStart;
                AddGlyph(zero.FontName, zero.Transform, zero.TextRise, zero.Unicode, zero.IsUnicodeVisual, 0, zero.CharSpacing,
                    zero.SpaceWidth, false, false, zero.IsActualText);
            }
            _space = _space || space;
            _trackingStart = _trackingStart || trackingStart;
        }

        public void AddGlyph(string fontName, float[] transform, double[] textRise, string unicode, bool isUnicodeVisual,
            double advance, double charSpacing, double? spaceWidth, bool vertical, bool lookAhead = true,
            bool isActualText = false)
        {
            Overprint overprinted = _overprinted;
            if (overprinted != null && advance == 0 && !isActualText && TextUtil.IsZeroWidth(unicode) &&
                overprinted.Run.Glyphs[overprinted.Index].Unicode.IndexOf(unicode, StringComparison.Ordinal) >= 0)
            {
                // A mark of the copy.
                return;
            }
            List<HeldZero> held = null;
            if ((_zeroAdvance.Count > 0 || (!vertical && advance == 0)) && lookAhead)
            {
                if (!HandleZeroAdvance(fontName, transform, textRise, unicode, isUnicodeVisual, advance, charSpacing,
                        spaceWidth, vertical, isActualText, out held))
                {
                    return;
                }
            }

            // Project onto the writing axis: +x for horizontal text, -y for vertical.
            int axis = vertical ? 2 : 0;
            int sign = vertical ? -1 : 1;
            double a = sign * (double)transform[axis], b = sign * (double)transform[axis + 1];
            double x = transform[4], y = transform[5];
            TextRun prevRun = _prevRun;
            float[] prevTransform = _prevTransform;
            bool sameAxes = prevRun != null && prevRun.Vertical == vertical && TextUtil.HasSameAxes(transform, prevTransform);

            double scale = sameAxes ? prevRun.Scale : TextUtil.Hypot(a, b) / 1000;
            if (scale == 0 || double.IsNaN(scale) || double.IsInfinity(scale))
            {
                return;
            }

            TextItem leadingSpace = null;
            bool? spaceOnRight = null;
            double pendingTolerance = 0;
            if (prevRun != null && prevRun.Vertical != vertical)
            {
                Reset();
            }
            else if (prevRun != null)
            {
                TextRunGlyph baseGlyph = _prevGlyph;
                double prevScale = prevRun.Scale;
                double? prevSpaceWidth = prevRun.SpaceWidth;
                string prevFontName = prevRun.FontName;
                double height = prevRun.Height;
                double pa = sign * (double)prevTransform[axis], pb = sign * (double)prevTransform[axis + 1];
                double baselineLength = 1000 * prevScale;
                double along = ((x - prevTransform[4]) * pa + (y - prevTransform[5]) * pb) / baselineLength;
                // The cursor can move back from the end of a glyph, e.g. to draw a spacing accent or a copy over a glyph.
                bool movesBack = along < -TextUtil.PositionTolerance;
                _overprinted = held == null && !isActualText && advance > 0
                    ? FindOverprint(fontName, transform, unicode, advance, movesBack)
                    : null;
                if (_overprinted != null)
                {
                    // Keep the first drawn glyph, and the cursor after it.
                    _space = _trackingStart = false;
                    return;
                }
                double lineShift = TextUtil.GetLineShift(prevTransform, _prevTextRise, transform, textRise, pa, pb,
                    baselineLength);
                double shift = Math.Abs(lineShift);
                TextRun run = _run;
                bool sameFontAndAxes = prevFontName == fontName && sameAxes;
                bool canAttach = run != null && sameFontAndAxes && !_space;
                if (canAttach && shift <= height && TextUtil.IsZeroWidth(unicode))
                {
                    // Keep the mark with its base for bidi and kerning. Preserve the PDF advance and text-state spacing
                    // when the mark moves the cursor.
                    baseGlyph.Unicode += unicode;
                    baseGlyph.Advance += advance;
                    baseGlyph.CharSpacing += charSpacing;
                    return;
                }
                if (canAttach && !vertical && held == null && !isActualText && !baseGlyph.IsActualText &&
                    ComposeSpacingAccent(transform, textRise, unicode, isUnicodeVisual, advance, charSpacing, along))
                {
                    return;
                }
                // Some PDFs position each RTL glyph to the left of the previous one. Measure that gap from the new
                // glyph's right edge.
                bool rtl = along < 0 && !vertical && sameAxes && a * transform[3] - b * transform[2] > 0 &&
                           BidiUtil.IsRtlGlyph(unicode) && BidiUtil.IsRtlGlyph(baseGlyph.Unicode);
                double leftAdvance = rtl ? advance : baseGlyph.Advance;
                double leftSpacing = rtl ? charSpacing : baseGlyph.CharSpacing;
                double gap = (rtl ? -along : along) / prevScale - leftAdvance;
                // Allow rounding errors at the cutoff so a 200-unit TJ can still be kerning.
                bool overlaps = gap + 1e-6 < Math.Min(leftSpacing, 0) - TextUtil.MaxGlyphOverlap;
                PendingBreak pending = _pendingBreak;
                bool returnsToLine = pending != null &&
                                     Math.Abs(TextUtil.GetLineShift(pending.Transform, pending.TextRise, transform, textRise,
                                         pending.Transform[0], pending.Transform[1], 1000 * pending.Before.Scale)) <
                                     pending.Tolerance;
                if (returnsToLine)
                {
                    _pendingBreak = null;
                }
                // Joining RTL letters on the same baseline can overlap more when the cursor moves forward.
                bool backwards = (!rtl && movesBack) ||
                                 (overlaps && (movesBack || !BidiUtil.IsRtlGlyph(unicode) || !BidiUtil.IsRtlGlyph(baseGlyph.Unicode)));
                bool farRTL = rtl && gap > TextUtil.MaxInlineSpace;
                if (!returnsToLine && shift > height * (movesBack || overlaps ? 0.5 : 1))
                {
                    FlushRun(true);
                }
                else if (run == null || !sameFontAndAxes || run.RtlOverride != (RtlOverride && !vertical) ||
                         (run.Glyphs.Count > 1 && run.LogicalRTL != rtl) || farRTL || backwards ||
                         Math.Abs((y - run.Transform[5]) * pa - (x - run.Transform[4]) * pb) > baselineLength * 0.25)
                {
                    FlushRun();
                    // A lower run that does not reach the previous baseline may be inline if later text returns to that
                    // baseline. The cross product tells us which side is below, even for rotated or reflected text.
                    if (!vertical && !returnsToLine && !backwards && !prevRun.HasEOL &&
                        lineShift * (pa * prevTransform[3] - pb * prevTransform[2]) < 0 &&
                        shift > TextUtil.Hypot(transform[2], transform[3]))
                    {
                        SettlePendingBreak();
                        pendingTolerance = shift / 2;
                    }
                    // A gap to a mirrored glyph isn't measured from its edge. Far on the left, RTL text can be a word drawn
                    // before the one on its left. A whitespace glyph still separates the words when the next one overlaps
                    // the previous glyph but starts after its origin.
                    if ((!backwards || (_space && !rtl && !movesBack)) && !farRTL && a * pa + b * pb > 0 &&
                        TextUtil.IsSpaceGap(gap, leftSpacing, _space, prevSpaceWidth, baseGlyph.Advance, advance))
                    {
                        leadingSpace = TextUtil.MakeSpaceItem(rtl ? transform : prevTransform, leftAdvance, gap * prevScale,
                            rtl ? fontName : prevFontName, vertical ? "ttb" : "ltr");
                    }
                    else if ((backwards || farRTL) && !vertical)
                    {
                        // The gap is known once the new run ends.
                        spaceOnRight = _space;
                    }
                }
                else if (rtl)
                {
                    run.LogicalRTL = true;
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
                    RtlOverride = RtlOverride && !vertical,
                    IsArtifact = ArtifactDepth > 0,
                    LeadingSpace = leadingSpace,
                    SpaceOnRight = spaceOnRight,
                };
            }
            if (pendingTolerance != 0)
            {
                _pendingBreak = new PendingBreak
                {
                    Before = prevRun,
                    After = _run,
                    Transform = (float[])_prevTransform.Clone(),
                    TextRise = _prevTextRise,
                    Tolerance = pendingTolerance,
                };
            }
            TextRun cur = _run;
            List<TextRunGlyph> glyphs = cur.Glyphs;
            float[] start = cur.Transform;
            double offset = ((x - start[4]) * a + (y - start[5]) * b) / (1000 * scale * scale);
            bool space = glyphs.Count > 0 && _space;
            bool trackingStart = _trackingStart;
            _space = _trackingStart = false;
            HeldZero mark = held != null && held[0].IsMark ? held[0] : null;
            if (held != null && mark == null)
            {
                // Place held letters between the previous glyph and the new base.
                double heldOffset = offset + (cur.LogicalRTL ? advance : 0);
                foreach (HeldZero zero in held)
                {
                    TextRunGlyph letter = TextUtil.CreateGlyph(zero.Unicode, zero.IsUnicodeVisual, heldOffset, 0,
                        zero.CharSpacing, space, trackingStart);
                    cur.HasLigatures = cur.HasLigatures || letter.Ligature;
                    glyphs.Add(letter);
                    space = trackingStart = false;
                }
            }
            TextRunGlyph glyph = TextUtil.CreateGlyph(unicode, isUnicodeVisual, offset, advance, charSpacing, space,
                trackingStart);
            if (isActualText)
            {
                glyph.IsActualText = true;
            }
            if (mark != null)
            {
                glyph.Unicode += mark.Unicode;
                glyph.CharSpacing += mark.CharSpacing;
            }
            cur.HasLigatures = cur.HasLigatures || glyph.Ligature;
            glyphs.Add(glyph);
            _prevRun = cur;
            _prevGlyph = glyph;
            Array.Copy(transform, _prevTransform, 6);
            _prevTextRise = textRise;
        }

        // Find the original of a glyph drawn again to fake bold text or a shadow.
        private Overprint FindOverprint(string fontName, float[] transform, string unicode, double advance, bool movesBack)
        {
            double tolerance = Math.Min(TextUtil.MaxOverprintShift, advance / 4);
            // A copy can repeat the last matched glyph or advance in either direction through the run.
            Overprint overprinted = _overprinted;
            Overprint match = (overprinted != null
                                  ? FindOverprintInRun(overprinted.Run, fontName, transform, unicode, advance, tolerance,
                                      overprinted.Index)
                                  : null) ??
                              FindOverprintInRun(_run, fontName, transform, unicode, advance, tolerance, null);
            // The original can be in a run flushed at a marked-content boundary. Look for it when the glyph moves back or
            // starts a run.
            if (match != null || (!movesBack && _run != null))
            {
                return match;
            }
            for (int i = _lineRuns.Count - 1; i >= 0; i--)
            {
                Overprint original = FindOverprintInRun(_lineRuns[i], fontName, transform, unicode, advance, tolerance, null);
                if (original != null)
                {
                    return original;
                }
            }
            return null;
        }

        // Only the glyphs next to `previousIndex` are checked, when it's defined.
        private Overprint FindOverprintInRun(TextRun run, string fontName, float[] transform, string unicode, double advance,
            double tolerance, int? previousIndex)
        {
            if (run == null || run.FontName != fontName || run.IsActualText ||
                // Keep the visible text drawn over an artifact shadow.
                (run.IsArtifact && ArtifactDepth == 0) || !TextUtil.HasSameAxes(run.Transform, transform))
            {
                return null;
            }
            List<TextRunGlyph> glyphs = run.Glyphs;
            double scale = run.Scale;
            double offset = TextUtil.GetBaselineDistance(run.Transform, transform, tolerance * scale, 1000 * scale,
                run.Vertical) / scale;
            double first = glyphs[0].Offset;
            double last = glyphs[glyphs.Count - 1].Offset;
            if (double.IsNaN(offset) || offset < Math.Min(first, last) - tolerance || offset > Math.Max(first, last) + tolerance)
            {
                return null;
            }
            int start = 0, end = glyphs.Count;
            if (previousIndex != null)
            {
                start = Math.Max(0, previousIndex.Value - 1);
                end = Math.Min(end, previousIndex.Value + 2);
            }
            for (int index = end - 1; index >= start; index--)
            {
                TextRunGlyph glyph = glyphs[index];
                if (Math.Abs(glyph.Offset - offset) <= tolerance && Math.Abs(glyph.Advance - advance) < 1 &&
                    !glyph.IsActualText && glyph.Unicode.StartsWith(unicode, StringComparison.Ordinal))
                {
                    return new Overprint { Run = run, Index = index };
                }
            }
            return null;
        }

        private static string ReplaceFirst(string s, string search, string replacement)
        {
            int i = s.IndexOf(search, StringComparison.Ordinal);
            return i < 0 ? s : s.Substring(0, i) + replacement + s.Substring(i + search.Length);
        }

        // Compose a spacing accent with the letter it's painted over, in either draw order.
        private bool ComposeSpacingAccent(float[] transform, double[] textRise, string unicode, bool isUnicodeVisual,
            double advance, double charSpacing, double along)
        {
            TextRun run = _run;
            TextRunGlyph previous = _prevGlyph;
            float[] prevTransform = _prevTransform;
            KeyValuePair<string, bool> previousAccent;
            bool hasPreviousAccent = TextUtil.SpacingAccents.TryGetValue(previous.Unicode, out previousAccent);
            KeyValuePair<string, bool> accent = previousAccent;
            if (!hasPreviousAccent && !TextUtil.SpacingAccents.TryGetValue(unicode, out accent))
            {
                return false;
            }
            string letter = hasPreviousAccent ? unicode : previous.Unicode;
            if (!TextUtil.IsAccentBase(letter))
            {
                return false;
            }

            // Both glyphs share the same axes. Measure their separation in text space so rotation, reflection, and shear
            // do not affect the overlap test.
            double p0 = transform[4], p1 = transform[5];
            double d = (double)prevTransform[0] * prevTransform[3] - (double)prevTransform[1] * prevTransform[2];
            double ox = (p0 * prevTransform[3] - p1 * prevTransform[2] + (double)prevTransform[2] * prevTransform[5] -
                         (double)prevTransform[4] * prevTransform[3]) / d;
            double oy = (-p0 * prevTransform[1] + p1 * prevTransform[0] + (double)prevTransform[4] * prevTransform[1] -
                         (double)prevTransform[5] * prevTransform[0]) / d;
            double centerOffset = 1000 * ox + (advance - previous.Advance) / 2;
            double rise = (hasPreviousAccent ? -1000 : 1000) * oy;
            double letterAdvance = hasPreviousAccent ? advance : previous.Advance;
            double tolerance = letterAdvance / 4 + Math.Max(0, rise) * TextUtil.MaxAccentSlant;
            if (!(Math.Abs(rise) <= 500 && Math.Abs(centerOffset) <= tolerance))
            {
                return false;
            }
            if (hasPreviousAccent)
            {
                // Give the accent's glyph the letter's position and metrics.
                if (run.Glyphs.Count == 1)
                {
                    if (run.LeadingSpace != null)
                    {
                        run.LeadingSpace.Width = Math.Max(0, run.LeadingSpace.Width + along);
                    }
                    Array.Copy(transform, run.Transform, 6);
                }
                else
                {
                    previous.Offset += along / run.Scale;
                }
                previous.Advance = advance;
                previous.CharSpacing = charSpacing;
                previous.IsUnicodeVisual = isUnicodeVisual;
                Array.Copy(transform, prevTransform, 6);
                _prevTextRise = textRise;
            }
            // Positioning the accent doesn't start a tracking measurement.
            _trackingStart = false;
            string marks = accent.Key;
            bool above = accent.Value;
            // An accent above a dotless i or j replaces the dot.
            if (above)
            {
                letter = ReplaceFirst(ReplaceFirst(letter, "\u0131", "i"), "\u0237", "j");
            }
            previous.Unicode = (letter + marks).Normalize(NormalizationForm.FormC);
            return true;
        }

        // Text without glyphs, e.g. an empty line in a form field, can end a line.
        public void AddEmptyText(float[] transform, double[] textRise, bool vertical)
        {
            ReplayZeroAdvance();
            TextRun prevRun = _prevRun;
            if (prevRun == null || prevRun.Vertical != vertical)
            {
                return;
            }
            int axis = vertical ? 2 : 0;
            int sign = vertical ? -1 : 1;
            float[] prevTransform = _prevTransform;
            double lineShift = TextUtil.GetLineShift(prevTransform, _prevTextRise, transform, textRise,
                sign * (double)prevTransform[axis], sign * (double)prevTransform[axis + 1], 1000 * prevRun.Scale);
            // Nothing is drawn, hence half a line is enough, as when the cursor moves back for a glyph.
            if (Math.Abs(lineShift) > 0.5 * prevRun.Height)
            {
                Flush(true);
            }
        }

        public void SettlePendingBreak()
        {
            PendingBreak pending = _pendingBreak;
            if (pending != null)
            {
                pending.Before.HasEOL = true;
                // The preceding run may already have been collected for layout.
                if (pending.Before.BidiRun != null)
                {
                    pending.Before.BidiRun.HasEOL = true;
                }
                pending.After.LeadingSpace = null;
                _pendingBreak = null;
            }
        }

        public void Flush(bool hasEOL = false)
        {
            ReplayZeroAdvance();
            FlushRun(hasEOL);
        }

        private void FlushRun(bool hasEOL = false)
        {
            List<TextRun> lineRuns = _lineRuns;
            if (hasEOL)
            {
                SettlePendingBreak();
            }
            TextRun run = _run;
            if (run != null)
            {
                if (run.LogicalRTL)
                {
                    // The fitter walks glyphs along the baseline, with each gap and tracking boundary attached to the glyph
                    // on its right.
                    List<TextRunGlyph> glyphs = run.Glyphs;
                    double start = glyphs[glyphs.Count - 1].Offset;
                    run.Transform = ToF32(TextUtil.TransformAt(run.Transform, start, false));
                    for (int i = 0; i < glyphs.Count; i++)
                    {
                        glyphs[i].Offset -= start;
                        glyphs[i].Space = i + 1 < glyphs.Count && glyphs[i + 1].Space;
                        glyphs[i].TrackingStart = i + 1 < glyphs.Count && glyphs[i + 1].TrackingStart;
                    }
                    glyphs.Reverse();
                    if (_overprinted != null && _overprinted.Run == run)
                    {
                        _overprinted.Index = glyphs.Count - 1 - _overprinted.Index;
                    }
                }
                if (run.SpaceOnRight != null)
                {
                    run.LeadingSpace = GetSpaceOnRight(run, lineRuns);
                }
                run.HasEOL = hasEOL;
                _emit(run);
                if (!hasEOL && !run.Vertical)
                {
                    if (lineRuns.Count == TextUtil.MaxLineRuns)
                    {
                        lineRuns.RemoveAt(0);
                    }
                    lineRuns.Add(run);
                }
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
            if (hasEOL)
            {
                lineRuns.Clear();
            }
        }

        public void Reset()
        {
            SettlePendingBreak();
            Flush();
            _prevRun = null;
            _prevGlyph = null;
            _overprinted = null;
            _lineRuns.Clear();
            _space = false;
        }

        private static bool HasRtlGlyph(TextRun run)
        {
            if (run.HasRtlGlyphCache == null)
            {
                bool result = run.LogicalRTL;
                if (!result)
                {
                    foreach (TextRunGlyph g in run.Glyphs)
                    {
                        if (BidiUtil.IsRtlGlyph(g.Unicode))
                        {
                            result = true;
                            break;
                        }
                    }
                }
                run.HasRtlGlyphCache = result;
            }
            return run.HasRtlGlyphCache.Value;
        }

        // The space between a run and the nearest run on its right on its line, drawn before it. With RTL text, e.g. a
        // number following an Arabic word, they're read in that order.
        private static TextItem GetSpaceOnRight(TextRun run, List<TextRun> lineRuns)
        {
            if (lineRuns.Count == 0 || TextUtil.HasReflectedBaseline(run))
            {
                return null;
            }
            double axisLength = 1000 * run.Scale;
            TextRun right = null;
            double nearest = double.PositiveInfinity;
            foreach (TextRun other in lineRuns)
            {
                double distance = TextUtil.GetBaselineDistance(run.Transform, other.Transform,
                    Math.Min(run.Height, other.Height) / 2, axisLength);
                // An overlapping run on the right is the nearest one too.
                if (distance > 0 && distance < nearest && !TextUtil.HasReflectedBaseline(other))
                {
                    right = other;
                    nearest = distance;
                }
            }
            if (right == null || !(HasRtlGlyph(run) || HasRtlGlyph(right)))
            {
                return null;
            }
            // Both runs are flushed: their last and first glyphs face each other.
            TextRunGlyph last = run.Glyphs[run.Glyphs.Count - 1];
            double end = last.Offset + last.Advance;
            double length = nearest - end * run.Scale;
            // In the units of the right run, which can have another font size.
            double ratio = run.Scale / right.Scale;
            if (TextUtil.IsSpaceGap(length / right.Scale, last.CharSpacing * ratio, run.SpaceOnRight == true, right.SpaceWidth,
                    last.Advance * ratio, right.Glyphs[0].Advance))
            {
                return TextUtil.MakeSpaceItem(run.Transform, end, length, run.FontName, "ltr");
            }
            return null;
        }
    }
}
