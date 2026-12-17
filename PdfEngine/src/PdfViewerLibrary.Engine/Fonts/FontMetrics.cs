// Ported from pdf.js src/core/metrics.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The glyph widths of the standard 14 fonts (glyph space units, 1/1000 of text space) and the basic font
// metrics. The data is generated (FontMetrics.Generated.cs).
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Ascent, descent, cap height and x-height of a standard font (NaN where pdf.js has none).</summary>
    public sealed class FontBasicMetrics
    {
        public double Ascent { get; internal set; }
        public double Descent { get; internal set; }
        public double CapHeight { get; internal set; }
        public double XHeight { get; internal set; }
    }

    public static partial class FontMetrics
    {
        private static readonly Lazy<Dictionary<string, object>> _metrics = new Lazy<Dictionary<string, object>>(() =>
        {
            var t = new Dictionary<string, object>();
            for (int i = 0; i < MetricsData.Length; i += 2)
            {
                var v = MetricsData[i + 1];
                var packed = v as string;
                t[(string)MetricsData[i]] = packed != null ? (object)FontData.ParseNameInt(packed, false) : v;
            }
            return t;
        });

        private static readonly Lazy<Dictionary<string, FontBasicMetrics>> _basicMetrics =
            new Lazy<Dictionary<string, FontBasicMetrics>>(() =>
            {
                var t = new Dictionary<string, FontBasicMetrics>();
                for (int i = 0; i < BasicMetricsData.Length; i += 5)
                {
                    t[(string)BasicMetricsData[i]] = new FontBasicMetrics
                    {
                        Ascent = (double)BasicMetricsData[i + 1],
                        Descent = (double)BasicMetricsData[i + 2],
                        CapHeight = (double)BasicMetricsData[i + 3],
                        XHeight = (double)BasicMetricsData[i + 4],
                    };
                }
                return t;
            });

        /// <summary>
        /// Standard font name to widths: an <c>int</c> (the width of every glyph, for the Courier fonts) or a
        /// <c>Dictionary&lt;string,int&gt;</c> from glyph name to width. Shared; do not modify.
        /// </summary>
        public static Dictionary<string, object> GetMetrics() { return _metrics.Value; }

        public static Dictionary<string, FontBasicMetrics> GetFontBasicMetrics() { return _basicMetrics.Value; }

        /// <summary>The width of a glyph of a standard font; false when the font or the glyph is not known.</summary>
        public static bool TryGetGlyphWidth(string standardFontName, string glyphName, out int width)
        {
            width = 0;
            object m;
            if (standardFontName == null || !GetMetrics().TryGetValue(standardFontName, out m)) return false;
            if (m is int)
            {
                width = (int)m;
                return true;
            }
            return glyphName != null && ((Dictionary<string, int>)m).TryGetValue(glyphName, out width);
        }
    }
}
