using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Text;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>Builds characters of Helvetica text (real AFM widths) the way a content stream would place them.</summary>
    internal static class TextTestHelper
    {
        public const double Ascent = 0.718, Descent = -0.207;

        private static readonly Dictionary<char, string> Names = new Dictionary<char, string>
        {
            { ' ', "space" }, { '.', "period" }, { ',', "comma" }, { ':', "colon" }, { '-', "hyphen" }, { '!', "exclam" },
            { '(', "parenleft" }, { ')', "parenright" }, { '/', "slash" }, { '=', "equal" }, { '\'', "quoteright" },
            { '0', "zero" }, { '1', "one" }, { '2', "two" }, { '3', "three" }, { '4', "four" }, { '5', "five" },
            { '6', "six" }, { '7', "seven" }, { '8', "eight" }, { '9', "nine" }
        };

        public static double Advance(char c, double fontSize)
        {
            string name;
            if (!Names.TryGetValue(c, out name)) name = c.ToString();
            int w;
            if (!FontMetrics.TryGetGlyphWidth("Helvetica", name, out w)) throw new ArgumentException("no width for " + c);
            return w * fontSize / 1000.0;
        }

        /// <summary>One run of text at (x, baseline), baseline measured from the top of the page.</summary>
        public static List<TextChar> Run(string text, double x, double baseline, double fontSize)
        {
            double end;
            return Run(text, x, baseline, fontSize, out end);
        }

        public static List<TextChar> Run(string text, double x, double baseline, double fontSize, out double endX)
        {
            List<TextChar> list = new List<TextChar>();
            double top = baseline - Ascent * fontSize, height = (Ascent - Descent) * fontSize;
            double pos = 0;
            foreach (char c in text)
            {
                double w = Advance(c, fontSize);
                TextChar tc = new TextChar(c.ToString(), x + pos, top, w, height, fontSize);
                tc.Baseline = baseline;
                tc.FontName = "Helvetica";
                tc.IsSpace = c == ' ';
                list.Add(tc);
                pos += w;
            }
            endX = x + pos;
            return list;
        }

        /// <summary>
        /// The same run written on an unrotated page and displayed with /Rotate 90: the text runs top to bottom on the
        /// displayed page, whose width is <paramref name="displayedWidth"/>.
        /// </summary>
        public static List<TextChar> RunRotated90(string text, double u, double baseline, double fontSize, double displayedWidth)
        {
            List<TextChar> list = new List<TextChar>();
            double top = baseline - Ascent * fontSize, height = (Ascent - Descent) * fontSize;
            double pos = 0;
            foreach (char c in text)
            {
                double w = Advance(c, fontSize);
                TextChar tc = new TextChar(c.ToString(), displayedWidth - (top + height), u + pos, height, w, fontSize);
                tc.Baseline = displayedWidth - baseline;
                tc.Rotation = 1;
                tc.FontName = "Helvetica";
                tc.IsSpace = c == ' ';
                list.Add(tc);
                pos += w;
            }
            return list;
        }

        public static List<TextChar> Concat(params List<TextChar>[] runs)
        {
            List<TextChar> all = new List<TextChar>();
            foreach (List<TextChar> r in runs) all.AddRange(r);
            return all;
        }
    }
}
