// Part of PdfViewerLibrary.Engine, the C# PDF engine: how glyphs are drawn (FreeType 2.4.3 port bitmaps or plain outlines).
using System;
using System.Globalization;
using PdfViewerLibrary.Engine.FreeType;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>How the pen position inside a pixel is quantised before a glyph bitmap is rendered.</summary>
    public enum GlyphOriginMode
    {
        /// <summary>Down to the step (the baseline "floor" of the glyph fidelity task when the step is 1).</summary>
        Floor,

        /// <summary>To the nearest step.</summary>
        Round,
    }

    /// <summary>How the pixel size a glyph is hinted at follows the exact size on the page.</summary>
    public enum GlyphSizeMode
    {
        /// <summary>The exact (fractional) size, to 1/64 pixel.</summary>
        Exact,

        /// <summary>The nearest whole number of pixels; the outline is then scaled by the remaining factor.</summary>
        Round,

        /// <summary>Down to a whole number of pixels, then scaled.</summary>
        Floor,

        /// <summary>Up to a whole number of pixels, then scaled.</summary>
        Ceil,
    }

    /// <summary>
    /// Settings of the hinted glyph path: glyphs are loaded with the FreeType 2.4.3 port (TrueType bytecode, PostScript hinter
    /// or auto-hinter), rasterised with its scan converters and cached as bitmaps. The defaults are the configuration that
    /// reproduces the reference renders best (decision table in corpus/ACCEPTANCE.md).
    /// </summary>
    public sealed class GlyphHintingOptions
    {
        public GlyphHintingOptions()
        {
            Enabled = true;
            TrueType = FtHintMode.Native;
            Type1 = FtHintMode.Native;
            Cff = FtHintMode.Native;
            OpenTypeCff = FtHintMode.Native;
            Substitute = FtHintMode.Auto;
            SubstituteTarget = FtTarget.Light;
            SystemFonts = true;
            SystemHint = FtHintMode.Native;
            SystemWholePixelPpem = 0;
            SystemTarget = FtTarget.Normal;
            TargetAa = FtTarget.Normal;
            TargetNoAa = FtTarget.Normal;
            NoAaThreshold = false;
            XSteps = 4;
            XStepsNoAa = 1;
            WholePixelPpem = 30;
            WholePixelGlyph = 0;
            XModeNoAa = GlyphOriginMode.Floor;
            YSteps = 1;
            XMode = GlyphOriginMode.Floor;
            YMode = GlyphOriginMode.Floor;
            SizeMode = GlyphSizeMode.Floor;
            SizeModeY = GlyphSizeMode.Floor;
            ScaleToSize = false;
            MinPpem = 6;
            MaxPpem = 256;
            CacheBytes = 32 * 1024 * 1024;
        }

        /// <summary>False draws every glyph as an outline path (no FreeType port involved).</summary>
        public bool Enabled { get; set; }

        /// <summary>Hinting of embedded TrueType (FontFile2, CIDFontType2).</summary>
        public FtHintMode TrueType { get; set; }

        /// <summary>Hinting of embedded Type 1 fonts (FontFile, converted to CFF by the font loader).</summary>
        public FtHintMode Type1 { get; set; }

        /// <summary>Hinting of embedded bare CFF (Type1C, CIDFontType0C).</summary>
        public FtHintMode Cff { get; set; }

        /// <summary>Hinting of OpenType fonts with CFF outlines.</summary>
        public FtHintMode OpenTypeCff { get; set; }

        /// <summary>Hinting of the bundled substitute fonts of fonts that are not embedded.</summary>
        public FtHintMode Substitute { get; set; }

        /// <summary>Use the installed Windows fonts as substitutes where there are some (Arial, Times New Roman, Courier New).</summary>
        public bool SystemFonts { get; set; }

        public FtHintMode SystemHint { get; set; }

        /// <summary>As <see cref="WholePixelPpem"/> for the system substitutes.</summary>
        public double SystemWholePixelPpem { get; set; }

        public FtTarget SystemTarget { get; set; }

        /// <summary>The load target of the substitute fonts (both with and without anti-aliasing).</summary>
        public FtTarget SubstituteTarget { get; set; }

        /// <summary>The load target (and render mode) when anti-aliasing is on.</summary>
        public FtTarget TargetAa { get; set; }

        /// <summary>The load target when anti-aliasing is off; Mono renders 1 bit bitmaps, the others threshold the gray bitmap at 50 %.</summary>
        public FtTarget TargetNoAa { get; set; }

        /// <summary>When anti-aliasing is off: true thresholds the gray bitmap at 50 % instead of using the monochrome scan converter.</summary>
        public bool NoAaThreshold { get; set; }

        /// <summary>Subpixel positions per pixel horizontally (1 = whole pixels; 64 is FreeType's precision).</summary>
        public int XSteps { get; set; }

        /// <summary>Translation of every glyph in device pixels (right, down) before the origin is quantised.</summary>
        public double OffsetX { get; set; }

        public double OffsetY { get; set; }

        /// <summary>From this many pixels per em on (0: never) glyphs are positioned at whole pixels horizontally.</summary>
        public double WholePixelPpem { get; set; }

        /// <summary>Glyphs whose hinted outline is at least this many pixels wide or high (0: never) are positioned at whole pixels horizontally.</summary>
        public double WholePixelGlyph { get; set; }

        /// <summary>The horizontal steps when anti-aliasing is off.</summary>
        public int XStepsNoAa { get; set; }

        public GlyphOriginMode XModeNoAa { get; set; }

        /// <summary>Subpixel positions per pixel vertically.</summary>
        public int YSteps { get; set; }

        public GlyphOriginMode XMode { get; set; }

        public GlyphOriginMode YMode { get; set; }

        public GlyphSizeMode SizeMode { get; set; }

        /// <summary>False draws the glyph at the hinting size without scaling it to the exact size.</summary>
        public bool ScaleToSize { get; set; }

        /// <summary>As <see cref="SizeMode"/> for the vertical size.</summary>
        public GlyphSizeMode SizeModeY { get; set; }

        /// <summary>Glyphs larger than this (pixels per em) are drawn as outline paths.</summary>
        public double MaxPpem { get; set; }

        /// <summary>Glyphs smaller than this many pixels per em (either axis) are drawn as outlines; the size is floored without scale back, which shrinks a 1.99 ppem glyph to half its size and a 1 ppem glyph to a speck; the corpus is unchanged for any value up to 8 and worse from 10.</summary>
        public double MinPpem { get; set; }

        /// <summary>Size limit of the shared glyph bitmap cache in bytes.</summary>
        public long CacheBytes { get; set; }

        public GlyphHintingOptions Clone()
        {
            return (GlyphHintingOptions)MemberwiseClone();
        }

        /// <summary>
        /// Applies "key=value;key=value" settings (a measurement aid): off, tt, t1, cff, otf, sub (none|native|auto|ft),
        /// aa, noaa (normal|light|mono), thr, ox, oy (pixels), size/sizex/sizey (exact|round|floor|ceil), rs, xs, xsn, xmn, ys (steps), xm, ym (floor|round), max, cache.
        /// </summary>
        public static GlyphHintingOptions Parse(string spec, GlyphHintingOptions start)
        {
            GlyphHintingOptions o = start == null ? new GlyphHintingOptions() : start.Clone();
            if (string.IsNullOrEmpty(spec)) return o;
            foreach (string part in spec.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split('=');
                string k = kv[0].Trim().ToLowerInvariant();
                string v = kv.Length > 1 ? kv[1].Trim().ToLowerInvariant() : "1";
                switch (k)
                {
                    case "off": o.Enabled = v == "0"; break;
                    case "tt": o.TrueType = Hint(v); break;
                    case "t1": o.Type1 = Hint(v); break;
                    case "cff": o.Cff = Hint(v); break;
                    case "otf": o.OpenTypeCff = Hint(v); break;
                    case "sub": o.Substitute = Hint(v); break;
                    case "syswp": o.SystemWholePixelPpem = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "sys": o.SystemFonts = v != "0"; break;
                    case "syshint": o.SystemHint = Hint(v); break;
                    case "systarget": o.SystemTarget = Target(v); break;
                    case "all": o.TrueType = o.Type1 = o.Cff = o.OpenTypeCff = o.Substitute = Hint(v); break;
                    case "subt": o.SubstituteTarget = Target(v); break;
                    case "aa": o.TargetAa = Target(v); break;
                    case "noaa": o.TargetNoAa = Target(v); break;
                    case "ox": o.OffsetX = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "oy": o.OffsetY = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "thr": o.NoAaThreshold = v != "0"; break;
                    case "xs": o.XSteps = int.Parse(v, CultureInfo.InvariantCulture); break;
                    case "wp": o.WholePixelPpem = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "wg": o.WholePixelGlyph = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "xsn": o.XStepsNoAa = int.Parse(v, CultureInfo.InvariantCulture); break;
                    case "xmn": o.XModeNoAa = v == "round" ? GlyphOriginMode.Round : GlyphOriginMode.Floor; break;
                    case "ys": o.YSteps = int.Parse(v, CultureInfo.InvariantCulture); break;
                    case "xm": o.XMode = v == "round" ? GlyphOriginMode.Round : GlyphOriginMode.Floor; break;
                    case "ym": o.YMode = v == "round" ? GlyphOriginMode.Round : GlyphOriginMode.Floor; break;
                    case "size": o.SizeMode = o.SizeModeY = Size(v); break;
                    case "rs": o.ScaleToSize = v != "0"; break;
                    case "sizex": o.SizeMode = Size(v); break;
                    case "sizey": o.SizeModeY = Size(v); break;
                    case "min": o.MinPpem = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "max": o.MaxPpem = double.Parse(v, CultureInfo.InvariantCulture); break;
                    case "cache": o.CacheBytes = long.Parse(v, CultureInfo.InvariantCulture); break;
                    default: throw new ArgumentException("Unknown glyph option " + k);
                }
            }
            return o;
        }

        private static GlyphSizeMode Size(string v)
        {
            return v == "round" ? GlyphSizeMode.Round : v == "floor" ? GlyphSizeMode.Floor : v == "ceil" ? GlyphSizeMode.Ceil : GlyphSizeMode.Exact;
        }

        private static FtHintMode Hint(string v)
        {
            switch (v)
            {
                case "none": return FtHintMode.None;
                case "native": return FtHintMode.Native;
                case "auto": return FtHintMode.Auto;
                case "ft": case "default": return FtHintMode.Default;
                default: throw new ArgumentException("Unknown hint mode " + v);
            }
        }

        private static FtTarget Target(string v)
        {
            switch (v)
            {
                case "normal": return FtTarget.Normal;
                case "light": return FtTarget.Light;
                case "mono": return FtTarget.Mono;
                default: throw new ArgumentException("Unknown target " + v);
            }
        }
    }
}
