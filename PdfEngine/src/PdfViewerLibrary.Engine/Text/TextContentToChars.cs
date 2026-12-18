// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code. Reads the TextContent that mirrors pdf.js getTextContent
// (src/core/text_extraction.js makeItem: transform, width = advance length, height, dir, hasEOL; PDF.js commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0) and turns the items into positioned characters.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>Relative advance of one character of a text item (any unit; only the proportions matter).</summary>
    public delegate double TextCharAdvance(TextItem item, TextStyle style, string character);

    /// <summary>
    /// Splits the items of a <see cref="TextContent"/> into <see cref="TextChar"/>s. The advance of an item (its Width, or
    /// Height for vertical text, in user space units) is shared out between its characters in proportion to the values
    /// of a per-character advance callback (default: <see cref="DefaultAdvance"/>); the integration passes the real glyph
    /// widths of the font through the callback. Marked content entries are skipped. An item with HasEOL is followed by a
    /// zero width space char so that the line end ends the word.
    /// </summary>
    public static class TextContentToChars
    {
        /// <summary>The viewport transform of an unrotated page of the given height: flips y so that the origin is at the top left.</summary>
        public static double[] UnrotatedViewport(double pageHeight, double originX, double originY)
        {
            return new double[] { 1, 0, 0, -1, -originX, pageHeight + originY };
        }

        /// <summary>
        /// Converts the items. <paramref name="viewport"/> is the 6 entry matrix that maps user space to page space (pdf.js
        /// PageViewport.transform at scale 1: it carries the page rotation and the flip of the y axis).
        /// </summary>
        public static List<TextChar> Convert(TextContent content, double[] viewport, TextCharAdvance advance)
        {
            return Convert(content, viewport, advance, null);
        }

        /// <summary>
        /// As above; <paramref name="fontName"/> returns the base font name of an item (for example "Helvetica-Bold"), which
        /// sets <see cref="TextChar.FontName"/> and, for a standard font, <see cref="TextChar.FontAverageWidth"/> (the column
        /// pitch rule of <see cref="TextPageLayout"/> needs it). Without the callback the style's FontFamily is used.
        /// </summary>
        public static List<TextChar> Convert(TextContent content, double[] viewport, TextCharAdvance advance, Func<TextItem, TextStyle, string> fontName)
        {
            return Convert(content, viewport, advance, fontName, null, null);
        }

        /// <summary>
        /// As above; <paramref name="verticalMetrics"/> may return {ascent, descent} in em units (descent negative) for an item,
        /// or null to use the style's: the reference sizes the word boxes of embedded fonts from the font descriptor.
        /// </summary>
        public static List<TextChar> Convert(TextContent content, double[] viewport, TextCharAdvance advance, Func<TextItem, TextStyle, string> fontName,
            Func<TextItem, TextStyle, double[]> verticalMetrics)
        {
            return Convert(content, viewport, advance, fontName, verticalMetrics, null);
        }

        /// <summary>
        /// As above; <paramref name="reportedFontName"/> returns the font name the word list reports (the BaseFont of the PDF),
        /// which can differ from the standard font name used for the metrics.
        /// </summary>
        public static List<TextChar> Convert(TextContent content, double[] viewport, TextCharAdvance advance, Func<TextItem, TextStyle, string> fontName,
            Func<TextItem, TextStyle, double[]> verticalMetrics, Func<TextItem, TextStyle, string> reportedFontName)
        {
            if (content == null) throw new ArgumentNullException("content");
            if (viewport == null || viewport.Length < 6) throw new ArgumentException("viewport");
            if (advance == null) advance = DefaultAdvance;
            List<TextChar> chars = new List<TextChar>();
            foreach (object o in content.Items)
            {
                TextItem item = o as TextItem;
                if (item != null) AddItem(content, item, viewport, advance, fontName, verticalMetrics, reportedFontName, chars);
            }
            return chars;
        }

        public static List<TextChar> Convert(TextContent content, double[] viewport)
        {
            return Convert(content, viewport, null);
        }

        /// <summary>A rough proportional advance for Latin text: narrow, ordinary, wide and capital glyphs.</summary>
        public static double DefaultAdvance(TextItem item, TextStyle style, string character)
        {
            if (character.Length == 0) return 0;
            char c = character[0];
            if (c == ' ') return 0.28;
            if ("iljI.,:;'|!".IndexOf(c) >= 0) return 0.26;
            if ("ftr()[]{}-\"".IndexOf(c) >= 0) return 0.34;
            if ("mwMW@".IndexOf(c) >= 0) return 0.85;
            if (char.IsUpper(c)) return 0.68;
            if (c >= 0x2E80) return 1.0;
            return 0.52;
        }

        private static void AddItem(TextContent content, TextItem item, double[] v, TextCharAdvance advance, Func<TextItem, TextStyle, string> fontNameOf,
            Func<TextItem, TextStyle, double[]> verticalMetrics, Func<TextItem, TextStyle, string> reportedFontName, List<TextChar> chars)
        {
            string str = item.Str ?? string.Empty;
            double[] t = item.Transform;
            // pdf.js emits a line end as a separate item with an empty str and hasEOL.
            if (str.Length == 0)
            {
                if (item.HasEOL) AddEol(chars);
                return;
            }
            if (t == null || t.Length < 6) return;
            TextStyle style = null;
            if (item.FontName != null) content.Styles.TryGetValue(item.FontName, out style);
            string baseFont = fontNameOf != null ? fontNameOf(item, style) : null;
            if (string.IsNullOrEmpty(baseFont) && style != null) baseFont = style.FontFamily;
            if (string.IsNullOrEmpty(baseFont)) baseFont = item.FontName ?? string.Empty;
            double avgWidth = TextFontMetrics.AverageWidth(baseFont);
            // Type 3 fonts carry no ascent/descent (NaN).
            double ascent = style != null && style.Ascent != 0 && !double.IsNaN(style.Ascent) ? style.Ascent : 0.8;
            double descent = style != null && style.Descent != 0 && !double.IsNaN(style.Descent) ? style.Descent : -0.2;
            double[] vm = verticalMetrics != null ? verticalMetrics(item, style) : null;
            if (vm != null) { ascent = vm[0]; descent = vm[1]; }
            bool vertical = item.Dir == "ttb";

            // Advance direction and the perpendicular "up" direction in user space (unit vectors).
            double ax, ay, fontHeight;
            if (vertical)
            {
                double len = Math.Sqrt(t[2] * t[2] + t[3] * t[3]);
                if (len == 0) return;
                ax = -t[2] / len;
                ay = -t[3] / len;
                fontHeight = Math.Sqrt(t[0] * t[0] + t[1] * t[1]);
            }
            else
            {
                double len = Math.Sqrt(t[0] * t[0] + t[1] * t[1]);
                if (len == 0) return;
                ax = t[0] / len;
                ay = t[1] / len;
                fontHeight = Math.Sqrt(t[2] * t[2] + t[3] * t[3]);
            }
            // "Up" is the advance direction turned 90 degrees counter-clockwise (the y axis of user space points up).
            double ux = -ay, uy = ax;
            double total = vertical ? item.Height : item.Width;

            List<string> glyphs = new List<string>();
            for (int i = 0; i < str.Length; i++)
            {
                if (char.IsHighSurrogate(str[i]) && i + 1 < str.Length)
                {
                    glyphs.Add(str.Substring(i, 2));
                    i++;
                }
                else
                {
                    glyphs.Add(str.Substring(i, 1));
                }
            }
            double[] weights = new double[glyphs.Count];
            double sum = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = Math.Max(0, advance(item, style, glyphs[i]));
                sum += weights[i];
            }
            double scale = Math.Sqrt(Math.Abs(v[0] * v[3] - v[1] * v[2]));
            double offset = 0;
            for (int i = 0; i < glyphs.Count; i++)
            {
                double w = sum > 0 ? total * weights[i] / sum : total / glyphs.Count;
                double ox = t[4] + ax * offset, oy = t[5] + ay * offset;
                // Corners of the glyph box in user space.
                double[] xs = new double[4], ys = new double[4];
                double[,] c = { { 0, descent }, { w, descent }, { w, ascent }, { 0, ascent } };
                for (int k = 0; k < 4; k++)
                {
                    double px = ox + ax * c[k, 0] + ux * c[k, 1] * fontHeight;
                    double py = oy + ay * c[k, 0] + uy * c[k, 1] * fontHeight;
                    xs[k] = v[0] * px + v[2] * py + v[4];
                    ys[k] = v[1] * px + v[3] * py + v[5];
                }
                double minX = Math.Min(Math.Min(xs[0], xs[1]), Math.Min(xs[2], xs[3]));
                double maxX = Math.Max(Math.Max(xs[0], xs[1]), Math.Max(xs[2], xs[3]));
                double minY = Math.Min(Math.Min(ys[0], ys[1]), Math.Min(ys[2], ys[3]));
                double maxY = Math.Max(Math.Max(ys[0], ys[1]), Math.Max(ys[2], ys[3]));
                // Direction in page space.
                double dx = v[0] * ax + v[2] * ay, dy = v[1] * ax + v[3] * ay;
                int rotation = Math.Abs(dx) >= Math.Abs(dy) ? (dx >= 0 ? 0 : 2) : (dy >= 0 ? 1 : 3);
                double bx = v[0] * ox + v[2] * oy + v[4], by = v[1] * ox + v[3] * oy + v[5];
                TextChar ch = new TextChar(glyphs[i], minX, minY, maxX - minX, maxY - minY, fontHeight * scale);
                ch.FontName = baseFont;
                ch.ReportedFontName = reportedFontName != null ? reportedFontName(item, style) : null;
                ch.FontAverageWidth = avgWidth;
                ch.Rotation = rotation;
                ch.Baseline = (rotation & 1) == 0 ? by : bx;
                ch.IsSpace = TextChar.IsSpaceString(glyphs[i]);
                chars.Add(ch);
                offset += w;
            }
            if (item.HasEOL) AddEol(chars);
        }

        private static void AddEol(List<TextChar> chars)
        {
            if (chars.Count == 0) return;
            TextChar last = chars[chars.Count - 1];
            // Zero width box at the end of the last glyph along its direction.
            double ex, ey;
            switch (last.Rotation)
            {
                case 1: ex = last.X; ey = last.Bottom; break;
                case 2: ex = last.X; ey = last.Y; break;
                case 3: ex = last.X; ey = last.Y; break;
                default: ex = last.Right; ey = last.Y; break;
            }
            bool along = (last.Rotation & 1) == 0;
            TextChar eol = new TextChar(" ", ex, ey, along ? 0 : last.Width, along ? last.Height : 0, last.FontSize);
            eol.IsSpace = true;
            eol.Rotation = last.Rotation;
            eol.Baseline = last.Baseline;
            chars.Add(eol);
        }
    }
}
