// Ported from FreeType 2.4.3 src/type1/t1gload.c (T1_Load_Glyph), src/type1/t1objs.c (T1_Size_Init, T1_Size_Request),
// src/cff/cffgload.c (cff_slot_load), src/cff/cffobjs.c (cff_size_init, cff_size_request), src/pshinter/pshmod.c (the
// module wide hints record) and src/base/ftobjs.c (FT_Load_Glyph, ft_glyphslot_grid_fit_metrics)
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Public API: open a Type 1 or CFF font program, set a size and load hinted or unhinted glyph outlines the way
// FT_Load_Glyph does with FT_LOAD_NO_AUTOHINT (the native PostScript hinter, never the auto-hinter).
//
// Configuration: FreeType 2.4.3's default ftoption.h (T1_MAX_SUBRS_CALLS 16, T1_MAX_CHARSTRINGS_OPERANDS 256,
// GRID_FIT_METRICS on, no multiple master support used by this port, no incremental interface).
//
// Left out: FT_LOAD_NO_RECURSE (sub-glyph output), FT_LOAD_RENDER, FT_LOAD_ADVANCE_ONLY, the face transform, embedded
// bitmaps, charmaps, glyph names of CFF fonts, multiple masters.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>FT_LOAD_xxx flags understood by <see cref="PsFace.LoadGlyph"/>.</summary>
    public static class PsLoadFlags
    {
        public const int Default = 0;
        public const int NoScale = 0x1;
        public const int NoHinting = 0x2;
        public const int VerticalLayout = 0x10;
        public const int LinearDesign = 0x2000;
        public const int NoAutohint = 0x8000;
        public const int TargetNormal = 0;
        public const int TargetLight = 1 << 16;
        public const int TargetMono = 2 << 16;
        public const int TargetLcd = 3 << 16;
        public const int TargetLcdV = 4 << 16;
    }

    /// <summary>The hinter module state shared by every face of a "library" (the module wide PS_HintsRec).</summary>
    public sealed class PsHinterModule
    {
        internal readonly PsHints Hints = new PsHints();
    }

    /// <summary>A loaded glyph (the FT_GlyphSlot fields that matter).</summary>
    public sealed class PsGlyph
    {
        /// <summary>The outline in 26.6 pixels (or font units with NoScale).</summary>
        public FtOutline Outline;
        public FtGlyphMetrics Metrics;
        public FtVector Advance;
        public int LinearHoriAdvance;
        public int LinearVertAdvance;
    }

    /// <summary>A Type 1 or CFF font with a size, loading glyphs through FreeType's native PostScript hinter.</summary>
    public sealed class PsFace
    {
        private readonly PsHinterModule _module;
        private readonly PsType1Font _t1;
        private readonly PsCffFont _cff;
        private readonly PsGlyphLoader _loader = new PsGlyphLoader();

        private FtFaceInfo _info;
        private FtSizeMetrics _metrics;
        private PshGlobals _t1Globals;
        private PshGlobals _topGlobals;
        private PshGlobals[] _subGlobals;

        private PsFace(PsHinterModule module, PsType1Font t1, PsCffFont cff)
        {
            _module = module ?? new PsHinterModule();
            _t1 = t1;
            _cff = cff;

            if (t1 != null)
            {
                _info = t1.FaceInfo;
                _t1Globals = new PshGlobals(t1.Private);
                ComputeT1MaxAdvance();
            }
            else
            {
                _info = cff.FaceInfo;
                _topGlobals = new PshGlobals(PsCffFont.MakePrivateDict(cff.TopFont));
                _subGlobals = new PshGlobals[cff.SubFonts.Length];
                for (int i = 0; i < _subGlobals.Length; i++)
                    _subGlobals[i] = new PshGlobals(PsCffFont.MakePrivateDict(cff.SubFonts[i]));
            }
        }

        /// <summary>Opens a Type 1 font program (PFA, PFB or a PDF /FontFile stream).</summary>
        public static PsFace OpenType1(byte[] data, PsHinterModule module, out int error)
        {
            PsType1Font font = PsType1Font.Load(data, out error);
            return font == null ? null : new PsFace(module, font, null);
        }

        /// <summary>Opens a bare CFF font program (a PDF /FontFile3 Type1C or CIDFontType0C stream).</summary>
        public static PsFace OpenCff(byte[] data, PsHinterModule module, out int error)
        {
            PsCffFont font = PsCffFont.Load(data, out error);
            return font == null ? null : new PsFace(module, null, font);
        }

        public bool IsCff { get { return _cff != null; } }

        /// <summary>For a CID-keyed CFF font the glyph index given to LoadGlyph is a CID.</summary>
        public bool IsCidKeyed { get { return _cff != null && _cff.IsCidKeyed; } }

        /// <summary>The number of glyphs (face->num_glyphs).</summary>
        public int NumGlyphs { get { return _t1 != null ? _t1.NumGlyphs : _cff.FaceNumGlyphs; } }

        /// <summary>Face metrics in font units.</summary>
        public FtFaceInfo Info { get { return _info; } }

        /// <summary>The metrics of the current size.</summary>
        public FtSizeMetrics SizeMetrics { get { return _metrics; } }

        /// <summary>The glyph name of a Type 1 glyph, or null.</summary>
        public string GetGlyphName(int glyphIndex)
        {
            return _t1 != null ? _t1.GetGlyphName(glyphIndex) : null;
        }

        /// <summary>The glyph index of a Type 1 glyph name, or -1.</summary>
        public int GetGlyphIndex(string name)
        {
            return _t1 != null ? _t1.GetGlyphIndex(name) : -1;
        }

        // ---- sizes ----

        public int SetPixelSizes(int pixelWidth, int pixelHeight)
        {
            int e = FtSize.FT_Set_Pixel_Sizes(ref _info, (uint)pixelWidth, (uint)pixelHeight, out _metrics);
            if (e == 0) ApplyScale();
            return e;
        }

        /// <summary>FT_Set_Char_Size: sizes in 26.6 points, resolutions in dpi.</summary>
        public int SetCharSize(int charWidth, int charHeight, uint horzResolution, uint vertResolution)
        {
            int e = FtSize.FT_Set_Char_Size(ref _info, charWidth, charHeight, horzResolution, vertResolution, out _metrics);
            if (e == 0) ApplyScale();
            return e;
        }

        public int RequestSize(FtSizeRequest request)
        {
            int e = FtSize.FT_Request_Size(ref _info, request, out _metrics);
            if (e == 0) ApplyScale();
            return e;
        }

        private void ApplyScale()
        {
            if (_t1 != null)
            {
                _t1Globals.SetScale(_metrics.XScale, _metrics.YScale, 0, 0);
                return;
            }

            int topUpm = _cff.TopFont.FontDict.UnitsPerEm;
            _topGlobals.SetScale(_metrics.XScale, _metrics.YScale, 0, 0);

            for (int i = _cff.SubFonts.Length; i > 0; i--)
            {
                int subUpm = _cff.SubFonts[i - 1].FontDict.UnitsPerEm;
                int xScale, yScale;

                if (topUpm != subUpm)
                {
                    xScale = FtCalc.FT_MulDiv(_metrics.XScale, topUpm, subUpm);
                    yScale = FtCalc.FT_MulDiv(_metrics.YScale, topUpm, subUpm);
                }
                else
                {
                    xScale = _metrics.XScale;
                    yScale = _metrics.YScale;
                }

                _subGlobals[i - 1].SetScale(xScale, yScale, 0, 0);
            }
        }

        // ---- Type 1 max advance (T1_Compute_Max_Advance) ----

        private void ComputeT1MaxAdvance()
        {
            var decoder = new PsT1Decoder(_t1, new PsGlyphLoader(), null, null, FtRenderMode.Normal);
            decoder.MetricsOnly = true;
            int maxAdvance = 0;

            for (int g = 0; g < _t1.NumGlyphs; g++)
            {
                decoder.ParseGlyph(g);
                if (g == 0 || decoder.Advance.X > maxAdvance) maxAdvance = decoder.Advance.X;
            }

            _info.MaxAdvanceWidth = (short)(FtCalc.FT_RoundFix(maxAdvance) >> 16);
        }

        // ---- glyph loading ----

        /// <summary>
        /// FT_Load_Glyph with the native hinter. <paramref name="loadFlags"/> is a combination of PsLoadFlags values
        /// (the hinting target is taken from bits 16 to 19).
        /// </summary>
        public int LoadGlyph(int glyphIndex, int loadFlags, out PsGlyph glyph)
        {
            glyph = null;

            if (glyphIndex < 0) return FtErr.Invalid_Argument;

            if ((loadFlags & 0x400) != 0) return FtErr.Unimplemented_Feature; // FT_LOAD_NO_RECURSE

            if ((loadFlags & PsLoadFlags.NoScale) != 0) loadFlags |= PsLoadFlags.NoHinting | 0x8; // NO_BITMAP
            loadFlags &= ~0x4; // FT_LOAD_RENDER

            var g = new PsGlyph();
            int error = _t1 != null ? LoadT1(g, glyphIndex, loadFlags) : LoadCff(g, glyphIndex, loadFlags);
            if (error != 0) return error;

            error = FtOutline.FT_Outline_Check(g.Outline);
            if (error != 0) return error;

            if ((loadFlags & PsLoadFlags.NoHinting) == 0) GridFitMetrics(ref g.Metrics, (loadFlags & PsLoadFlags.VerticalLayout) != 0);

            if ((loadFlags & PsLoadFlags.VerticalLayout) != 0)
            {
                g.Advance.X = 0;
                g.Advance.Y = g.Metrics.VertAdvance;
            }
            else
            {
                g.Advance.X = g.Metrics.HoriAdvance;
                g.Advance.Y = 0;
            }

            if ((loadFlags & PsLoadFlags.LinearDesign) == 0)
            {
                g.LinearHoriAdvance = FtCalc.FT_MulDiv(g.LinearHoriAdvance, _metrics.XScale, 64);
                g.LinearVertAdvance = FtCalc.FT_MulDiv(g.LinearVertAdvance, _metrics.YScale, 64);
            }

            glyph = g;
            return FtErr.Ok;
        }

        private static void GridFitMetrics(ref FtGlyphMetrics m, bool vertical)
        {
            unchecked
            {
                int right, bottom;

                if (vertical)
                {
                    m.HoriBearingX = FtConst.PixFloor(m.HoriBearingX);
                    m.HoriBearingY = FtConst.PixCeil(m.HoriBearingY);

                    right = FtConst.PixCeil(m.VertBearingX + m.Width);
                    bottom = FtConst.PixCeil(m.VertBearingY + m.Height);

                    m.VertBearingX = FtConst.PixFloor(m.VertBearingX);
                    m.VertBearingY = FtConst.PixFloor(m.VertBearingY);

                    m.Width = right - m.VertBearingX;
                    m.Height = bottom - m.VertBearingY;
                }
                else
                {
                    m.VertBearingX = FtConst.PixFloor(m.VertBearingX);
                    m.VertBearingY = FtConst.PixFloor(m.VertBearingY);

                    right = FtConst.PixCeil(m.HoriBearingX + m.Width);
                    bottom = FtConst.PixFloor(m.HoriBearingY - m.Height);

                    m.HoriBearingX = FtConst.PixFloor(m.HoriBearingX);
                    m.HoriBearingY = FtConst.PixCeil(m.HoriBearingY);

                    m.Width = right - m.HoriBearingX;
                    m.Height = m.HoriBearingY - bottom;
                }

                m.HoriAdvance = FtConst.PixRound(m.HoriAdvance);
                m.VertAdvance = FtConst.PixRound(m.VertAdvance);
            }
        }

        private static void SynthesizeVerticalMetrics(ref FtGlyphMetrics m, int advance)
        {
            unchecked
            {
                int height = m.Height;

                if (m.HoriBearingY < 0)
                {
                    if (height < m.HoriBearingY) height = m.HoriBearingY;
                }
                else if (m.HoriBearingY > 0)
                {
                    height -= m.HoriBearingY;
                }

                if (advance == 0) advance = height * 12 / 10;

                m.VertBearingX = m.HoriBearingX - m.HoriAdvance / 2;
                m.VertBearingY = (advance - height) / 2;
                m.VertAdvance = advance;
            }
        }

        private static FtRenderMode TargetMode(int loadFlags)
        {
            return (FtRenderMode)((loadFlags >> 16) & 15);
        }

        private static void ScalePoints(FtOutline o, int xScale, int yScale)
        {
            for (int n = 0; n < o.NPoints; n++)
            {
                o.Points[n].X = FtCalc.FT_MulFix(o.Points[n].X, xScale);
                o.Points[n].Y = FtCalc.FT_MulFix(o.Points[n].Y, yScale);
            }
        }

        private int LoadT1(PsGlyph glyph, int glyphIndex, int loadFlags)
        {
            unchecked
            {
                if (glyphIndex >= _t1.NumGlyphs) return FtErr.Invalid_Argument;

                int xScale = _metrics.XScale, yScale = _metrics.YScale;

                bool hinting = (loadFlags & PsLoadFlags.NoScale) == 0 && (loadFlags & PsLoadFlags.NoHinting) == 0;

                var decoder = new PsT1Decoder(_t1, _loader, hinting ? _module.Hints : null, _t1Globals,
                    TargetMode(loadFlags));

                int error = decoder.ParseGlyph(glyphIndex);
                if (error != 0) return error;

                FtMatrix fontMatrix = _t1.FontMatrix;
                FtVector fontOffset = _t1.FontOffset;

                FtOutline outline = _loader.BaseOutline();
                outline.Flags = FtConst.OutlineReverseFill;

                FtGlyphMetrics metrics = new FtGlyphMetrics();
                FtVector advance;

                metrics.HoriAdvance = FtCalc.FT_RoundFix(decoder.Advance.X) >> 16;
                glyph.LinearHoriAdvance = FtCalc.FT_RoundFix(decoder.Advance.X) >> 16;

                if ((loadFlags & PsLoadFlags.VerticalLayout) != 0)
                {
                    metrics.VertAdvance = (_t1.FontBBox.YMax - _t1.FontBBox.YMin) >> 16;
                    glyph.LinearVertAdvance = metrics.VertAdvance;
                }
                else
                {
                    metrics.VertAdvance = FtCalc.FT_RoundFix(decoder.Advance.Y) >> 16;
                    glyph.LinearVertAdvance = FtCalc.FT_RoundFix(decoder.Advance.Y) >> 16;
                }

                if (_metrics.YPpem < 24) outline.Flags |= FtConst.OutlineHighPrecision;

                if (fontMatrix.Xx != 0x10000 || fontMatrix.Yy != fontMatrix.Xx || fontMatrix.Xy != 0 || fontMatrix.Yx != 0)
                    FtOutlineOps.FT_Outline_Transform(outline, ref fontMatrix);

                if (fontOffset.X != 0 || fontOffset.Y != 0)
                    FtOutlineOps.FT_Outline_Translate(outline, fontOffset.X, fontOffset.Y);

                advance = new FtVector(metrics.HoriAdvance, 0);
                FtCalc.FT_Vector_Transform(ref advance, ref fontMatrix);
                metrics.HoriAdvance = advance.X + fontOffset.X;

                advance = new FtVector(0, metrics.VertAdvance);
                FtCalc.FT_Vector_Transform(ref advance, ref fontMatrix);
                metrics.VertAdvance = advance.Y + fontOffset.Y;

                if ((loadFlags & PsLoadFlags.NoScale) == 0)
                {
                    // hinting && hints_funcs: the hinter already scaled the points
                    if (!hinting) ScalePoints(outline, xScale, yScale);

                    metrics.HoriAdvance = FtCalc.FT_MulFix(metrics.HoriAdvance, xScale);
                    metrics.VertAdvance = FtCalc.FT_MulFix(metrics.VertAdvance, yScale);
                }

                FinishMetrics(outline, ref metrics, loadFlags);

                glyph.Outline = outline;
                glyph.Metrics = metrics;
                return FtErr.Ok;
            }
        }

        private static void FinishMetrics(FtOutline outline, ref FtGlyphMetrics metrics, int loadFlags)
        {
            FtBBox cbox;
            FtOutlineOps.FT_Outline_Get_CBox(outline, out cbox);

            metrics.Width = cbox.XMax - cbox.XMin;
            metrics.Height = cbox.YMax - cbox.YMin;
            metrics.HoriBearingX = cbox.XMin;
            metrics.HoriBearingY = cbox.YMax;

            if ((loadFlags & PsLoadFlags.VerticalLayout) != 0) SynthesizeVerticalMetrics(ref metrics, metrics.VertAdvance);
        }

        private int LoadCff(PsGlyph glyph, int glyphIndex, int loadFlags)
        {
            unchecked
            {
                bool forceScaling = false;

                if (_cff.TopFont.FontDict.CidRegistry != 0xFFFF && _cff.Cids != null)
                {
                    if (glyphIndex != 0)
                    {
                        glyphIndex = _cff.CidToGIndex(glyphIndex);
                        if (glyphIndex == 0) return FtErr.Invalid_Argument;
                    }
                }
                else if (glyphIndex >= _cff.NumGlyphs)
                {
                    return FtErr.Invalid_Argument;
                }

                // cff Load_Glyph drops the size for FT_LOAD_NO_SCALE: unit scales and no HIGH_PRECISION flag
                bool noSize = (loadFlags & PsLoadFlags.NoScale) != 0;
                int xScale = noSize ? 0x10000 : _metrics.XScale, yScale = noSize ? 0x10000 : _metrics.YScale;
                FtMatrix fontMatrix;
                FtVector fontOffset;

                if (_cff.SubFonts.Length > 0)
                {
                    int fdIndex = _cff.FdSelectGet(glyphIndex);
                    if (fdIndex >= _cff.SubFonts.Length) fdIndex = _cff.SubFonts.Length - 1;

                    int topUpm = _cff.TopFont.FontDict.UnitsPerEm;
                    int subUpm = _cff.SubFonts[fdIndex].FontDict.UnitsPerEm;
                    fontMatrix = _cff.SubFonts[fdIndex].FontDict.FontMatrix;
                    fontOffset = _cff.SubFonts[fdIndex].FontDict.FontOffset;

                    if (topUpm != subUpm)
                    {
                        xScale = FtCalc.FT_MulDiv(xScale, topUpm, subUpm);
                        yScale = FtCalc.FT_MulDiv(yScale, topUpm, subUpm);
                        forceScaling = true;
                    }
                }
                else
                {
                    fontMatrix = _cff.TopFont.FontDict.FontMatrix;
                    fontOffset = _cff.TopFont.FontDict.FontOffset;
                }

                bool hinting = (loadFlags & PsLoadFlags.NoScale) == 0 && (loadFlags & PsLoadFlags.NoHinting) == 0;

                var decoder = new PsCffDecoder(_cff, _loader, hinting ? _module.Hints : null, _topGlobals, _subGlobals,
                    TargetMode(loadFlags));

                int error = decoder.ParseGlyph(glyphIndex);
                if (error != 0) return error;

                FtOutline outline = _loader.BaseOutline();
                FtGlyphMetrics metrics = new FtGlyphMetrics();
                FtVector advance;

                metrics.HoriAdvance = decoder.GlyphWidth;
                glyph.LinearHoriAdvance = decoder.GlyphWidth;

                // A bare CFF has no OS/2 table: sTypoAscender - sTypoDescender is 0.
                metrics.VertAdvance = 0;
                glyph.LinearVertAdvance = metrics.VertAdvance;

                outline.Flags = 0;
                if (!noSize && _metrics.YPpem < 24) outline.Flags |= FtConst.OutlineHighPrecision;
                outline.Flags |= FtConst.OutlineReverseFill;

                if (!(fontMatrix.Xx == 0x10000 && fontMatrix.Yy == 0x10000 && fontMatrix.Xy == 0 && fontMatrix.Yx == 0))
                    FtOutlineOps.FT_Outline_Transform(outline, ref fontMatrix);

                if (!(fontOffset.X == 0 && fontOffset.Y == 0))
                    FtOutlineOps.FT_Outline_Translate(outline, fontOffset.X, fontOffset.Y);

                advance = new FtVector(metrics.HoriAdvance, 0);
                FtCalc.FT_Vector_Transform(ref advance, ref fontMatrix);
                metrics.HoriAdvance = advance.X + fontOffset.X;

                advance = new FtVector(0, metrics.VertAdvance);
                FtCalc.FT_Vector_Transform(ref advance, ref fontMatrix);
                metrics.VertAdvance = advance.Y + fontOffset.Y;

                if ((loadFlags & PsLoadFlags.NoScale) == 0 || forceScaling)
                {
                    if (!hinting) ScalePoints(outline, xScale, yScale);

                    metrics.HoriAdvance = FtCalc.FT_MulFix(metrics.HoriAdvance, xScale);
                    metrics.VertAdvance = FtCalc.FT_MulFix(metrics.VertAdvance, yScale);
                }

                FtBBox cbox;
                FtOutlineOps.FT_Outline_Get_CBox(outline, out cbox);

                metrics.Width = cbox.XMax - cbox.XMin;
                metrics.Height = cbox.YMax - cbox.YMin;
                metrics.HoriBearingX = cbox.XMin;
                metrics.HoriBearingY = cbox.YMax;

                if ((loadFlags & PsLoadFlags.VerticalLayout) != 0)
                    SynthesizeVerticalMetrics(ref metrics, metrics.VertAdvance);

                glyph.Outline = outline;
                glyph.Metrics = metrics;
                return FtErr.Ok;
            }
        }
    }
}
