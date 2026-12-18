// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original glue code (not a port) that stands in for the face/size part
// of the FreeType 2.4.3 API (commit a5a32c15) used under the FreeType License (FTL): FT_Set_Char_Size and the driver
// selection of FT_Load_Glyph (src/base/ftobjs.c): native TrueType bytecode, native PostScript hinter or the auto-hinter.
using System;
using System.Threading;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType.Autofit;
using PdfViewerLibrary.Engine.FreeType.PsHinter;
using PdfViewerLibrary.Engine.FreeType.TrueType;

namespace PdfViewerLibrary.Engine.FreeType
{
    /// <summary>Which hinter a glyph load uses.</summary>
    public enum FtHintMode
    {
        /// <summary>FT_LOAD_NO_HINTING: scaled outline only.</summary>
        None,

        /// <summary>FT_LOAD_NO_AUTOHINT: the TrueType bytecode or the PostScript hinter of the font format.</summary>
        Native,

        /// <summary>FT_LOAD_FORCE_AUTOHINT.</summary>
        Auto,

        /// <summary>FT_LOAD_DEFAULT: FT_Load_Glyph's own choice (native, except the auto-hinter for the light target).</summary>
        Default,
    }

    /// <summary>FT_LOAD_TARGET_xxx.</summary>
    public enum FtTarget
    {
        Normal,
        Light,
        Mono,
    }

    /// <summary>
    /// One font program opened with the FreeType port, with its current size. A face is not thread safe; every call locks it.
    /// </summary>
    internal sealed class FtFontFace
    {
        private static long _nextId;

        private readonly object _sync = new object();
        private readonly Func<IAfFace> _afFactory;
        private TtFace _tt;
        private PsFace _ps;
        private AfAutoHinter _af;
        private bool _afTried;
        private int _w = -1, _h = -1;
        private int[] _glyphMap; // caller glyph id -> index in the Type 1 face (-1: none)

        public readonly long Id = Interlocked.Increment(ref _nextId);

        private FtFontFace(Func<IAfFace> afFactory)
        {
            _afFactory = afFactory;
        }

        /// <summary>Opens a font program; null when the FreeType loaders reject it.</summary>
        /// <param name="afFactory">Builds the auto-hinter's view of the font; null disables the auto-hinter.</param>
        public static FtFontFace Open(byte[] data, FontDataFormat format, Func<IAfFace> afFactory)
        {
            if (data == null) return null;
            try
            {
                var face = new FtFontFace(afFactory);
                int err;
                switch (format)
                {
                    case FontDataFormat.TrueType:
                        err = TtFace.Open(data, out face._tt);
                        break;
                    case FontDataFormat.Cff:
                        face._ps = PsFace.OpenCff(data, new PsHinterModule(), out err);
                        break;
                    case FontDataFormat.OpenTypeCff:
                        byte[] cff = FindTable(data, "CFF ");
                        if (cff == null) return null;
                        face._ps = PsFace.OpenCff(cff, new PsHinterModule(), out err);
                        break;
                    default:
                        return null;
                }
                return err == 0 && (face._tt != null || face._ps != null) ? face : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Opens an original Type 1 program (PFA/PFB). <paramref name="glyphNames"/> gives the name of each glyph id the caller
        /// uses (ids of the converted CFF); null when a name is unknown.
        /// </summary>
        public static FtFontFace OpenType1(byte[] data, System.Collections.Generic.IList<string> glyphNames, Func<IAfFace> afFactory)
        {
            if (data == null || glyphNames == null) return null;
            try
            {
                var face = new FtFontFace(afFactory);
                int err;
                face._ps = PsFace.OpenType1(data, new PsHinterModule(), out err);
                if (err != 0 || face._ps == null) return null;
                var map = new int[glyphNames.Count];
                for (int i = 0; i < map.Length; i++)
                    map[i] = glyphNames[i] == null ? -1 : face._ps.GetGlyphIndex(glyphNames[i]);
                face._glyphMap = map;
                return face;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public bool IsTrueType { get { return _tt != null; } }

        private static byte[] FindTable(byte[] d, string tag)
        {
            if (d.Length < 12) return null;
            int n = (d[4] << 8) | d[5];
            for (int i = 0, p = 12; i < n && p + 16 <= d.Length; i++, p += 16)
            {
                if (d[p] != tag[0] || d[p + 1] != tag[1] || d[p + 2] != tag[2] || d[p + 3] != tag[3]) continue;
                long off = ((long)d[p + 8] << 24) | ((long)d[p + 9] << 16) | ((long)d[p + 10] << 8) | d[p + 11];
                long len = ((long)d[p + 12] << 24) | ((long)d[p + 13] << 16) | ((long)d[p + 14] << 8) | d[p + 15];
                if (off < 0 || len <= 0 || off + len > d.Length) return null;
                var r = new byte[len];
                Array.Copy(d, off, r, 0, len);
                return r;
            }
            return null;
        }

        private bool SetSize(int w26, int h26)
        {
            if (w26 == _w && h26 == _h) return true;
            var req = new FtSizeRequest { Type = FtSizeRequestType.Nominal, Width = w26, Height = h26 };
            int err = _tt != null ? _tt.RequestSize(req) : _ps.RequestSize(req);
            if (err != 0) { _w = _h = -1; return false; }
            _w = w26;
            _h = h26;
            return true;
        }

        private AfAutoHinter AutoHinter()
        {
            if (!_afTried)
            {
                _afTried = true;
                try
                {
                    if (_afFactory != null) _af = new AfAutoHinter(_afFactory());
                }
                catch (Exception ex)
                {
                    _af = null;
                    Core.PdfLog.Warn("The auto-hinter cannot read the font: " + ex.Message); if (Environment.GetEnvironmentVariable("PDFENGINE_DEBUG") != null) Console.Error.WriteLine(ex);
                }
            }
            return _af;
        }

        /// <summary>
        /// FT_Set_Char_Size (sizes in 26.6 pixels) plus FT_Load_Glyph without rendering. The outline is in 26.6 pixels, y up,
        /// origin at the pen. <paramref name="transformOk"/> is false when the face transform is not a slant/90 degree rotation
        /// (FT_Load_Glyph then never auto-hints).
        /// </summary>
        public bool Load(int glyphId, int w26, int h26, FtHintMode mode, FtTarget target, bool transformOk, out FtOutline outline)
        {
            outline = null;
            lock (_sync)
            {
                try
                {
                    if (glyphId < 0 || !SetSize(w26, h26)) return false;
                    int ft = target == FtTarget.Light ? FtLoad.TargetLight : target == FtTarget.Mono ? FtLoad.TargetMono : FtLoad.TargetNormal;

                    bool auto = false;
                    if (mode == FtHintMode.Auto) auto = true;
                    else if (mode == FtHintMode.Default)
                        auto = transformOk && target == FtTarget.Light && !(_tt != null && _tt.IsTricky);
                    if (auto && (_tt != null && _tt.IsTricky || AutoHinter() == null)) auto = false;
                    if (auto) return LoadAuto(glyphId, ft, out outline);
                    if (_glyphMap != null)
                    {
                        if (glyphId >= _glyphMap.Length || _glyphMap[glyphId] < 0) return false;
                        glyphId = _glyphMap[glyphId];
                    }

                    int flags = FtLoad.NoBitmap | FtLoad.NoAutohint | ft;
                    if (mode == FtHintMode.None) flags |= FtLoad.NoHinting;
                    if (_tt != null)
                    {
                        TtGlyph g;
                        if (_tt.LoadGlyph(glyphId, flags, out g) != 0 || g == null) return false;
                        outline = g.Outline;
                    }
                    else
                    {
                        PsGlyph g;
                        if (_ps.LoadGlyph(glyphId, flags & ~FtLoad.NoBitmap, out g) != 0 || g == null) return false;
                        outline = g.Outline;
                    }
                    return outline != null;
                }
                catch (Exception)
                {
                    // A broken glyph program draws nothing hinted; the caller falls back to the plain outline.
                    outline = null;
                    return false;
                }
            }
        }

        private bool LoadAuto(int glyphId, int target, out FtOutline outline)
        {
            outline = null;
            FtSizeMetrics m = _tt != null ? _tt.SizeMetrics : _ps.SizeMetrics;
            AfHintedGlyph g;
            int flags = AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | target;
            if (_af.LoadGlyph(glyphId, m.XScale, m.YScale, flags, out g) != 0 || g == null) return false;
            outline = g.Outline;
            if (outline == null) return false;
            // The auto-hinter keeps the flags its inner NO_SCALE load left in the slot: the PostScript drivers set
            // HIGH_PRECISION below 24 ppem and REVERSE_FILL regardless of NO_SCALE, the TrueType driver neither.
            outline.Flags = 0;
            if (_ps != null) outline.Flags = FtConst.OutlineReverseFill | (m.YPpem < 24 ? FtConst.OutlineHighPrecision : 0);
            return true;
        }
    }
}
