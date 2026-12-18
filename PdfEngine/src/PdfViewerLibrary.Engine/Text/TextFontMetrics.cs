// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>
    /// Mean glyph width (em fraction) of the standard fonts, the value to put in <see cref="TextChar.FontAverageWidth"/>
    /// for a standard font that has no /Widths array. Measured: three pages of 9 pt Helvetica (TCPDF output) get a column
    /// pitch of 4.9 pt, which is 9 times the mean of all 315 widths of the Helvetica table (0.5428).
    /// </summary>
    public static class TextFontMetrics
    {
        private static readonly Dictionary<string, double> Cache = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Mean width of all glyphs of a standard font in em units; NaN when the font is not a standard font.</summary>
        public static double AverageWidth(string fontName)
        {
            string name = Normalize(fontName);
            if (name == null) return double.NaN;
            lock (Cache)
            {
                double v;
                if (Cache.TryGetValue(name, out v)) return v;
                v = Compute(name);
                Cache[name] = v;
                return v;
            }
        }

        private static double Compute(string name)
        {
            object m;
            if (!FontMetrics.GetMetrics().TryGetValue(name, out m)) return double.NaN;
            if (m is int) return (int)m / 1000.0;
            Dictionary<string, int> widths = (Dictionary<string, int>)m;
            if (widths.Count == 0) return double.NaN;
            double sum = 0;
            foreach (int w in widths.Values) sum += w;
            return sum / widths.Count / 1000.0;
        }

        private static string Normalize(string fontName)
        {
            if (string.IsNullOrEmpty(fontName)) return null;
            string n = fontName;
            if (n.Length > 7 && n[6] == '+') n = n.Substring(7);
            n = n.Replace(" ", string.Empty);
            string lower = n.ToLowerInvariant();
            bool bold = lower.IndexOf("bold", StringComparison.Ordinal) >= 0;
            bool italic = lower.IndexOf("italic", StringComparison.Ordinal) >= 0 || lower.IndexOf("oblique", StringComparison.Ordinal) >= 0;
            string family;
            if (lower.StartsWith("helvetica", StringComparison.Ordinal) || lower.StartsWith("arial", StringComparison.Ordinal)) family = "Helvetica";
            else if (lower.StartsWith("courier", StringComparison.Ordinal)) family = "Courier";
            else if (lower.StartsWith("times", StringComparison.Ordinal)) family = "Times";
            else if (lower.StartsWith("symbol", StringComparison.Ordinal)) return "Symbol";
            else if (lower.StartsWith("zapfdingbats", StringComparison.Ordinal)) return "ZapfDingbats";
            else return null;
            if (family == "Times")
            {
                return bold ? (italic ? "Times-BoldItalic" : "Times-Bold") : (italic ? "Times-Italic" : "Times-Roman");
            }
            string style = bold ? (italic ? "BoldOblique" : "Bold") : (italic ? "Oblique" : null);
            return style == null ? family : family + "-" + style;
        }
    }
}
