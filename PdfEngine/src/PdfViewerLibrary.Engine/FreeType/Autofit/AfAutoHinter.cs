// Ported from FreeType 2.4.3 src/autofit/afglobal.h/.c, afloader.h/.c and the load entry of afmodule.c
// (FreeType 2.4.3, commit a5a32c15), together with the part of FT_Load_Glyph (src/base/ftobjs.c) that runs after the
// auto-hinter returns (advance and linear advance).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Left out: the composite-glyph branch of af_loader_load_g and the glyph transform handling (internal->glyph_transformed):
// FT_Load_Glyph with FT_LOAD_NO_SCALE but without FT_LOAD_NO_RECURSE (what the auto-fitter requests) makes the drivers
// deliver composite and seac glyphs flattened as FT_GLYPH_FORMAT_OUTLINE, so that branch is only reachable with a
// face that returns FT_GLYPH_FORMAT_COMPOSITE, which IAfFace does not model. The embedded-bitmap (FT_HAS_FIXED_SIZES) hack
// of FT_Load_Glyph and the script `options` hook (FT_OPTION_AUTOFIT2, not compiled) are not ported either. The choice of
// whether FT_Load_Glyph uses the auto-hinter at all (FORCE_AUTOHINT, NO_HINTING, light mode, tricky fonts) belongs to the
// caller.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>afglobal.c: the per-face script coverage and script metrics (AF_FaceGlobalsRec).</summary>
    public sealed class AfFaceGlobals
    {
        // af_script_classes: { dummy, latin, cjk, indic } (FT_OPTION_AUTOFIT2 is off)
        internal static readonly AfScriptClass[] ScriptClasses =
        {
            AfDummyScriptClass.Instance,
            AfLatinScriptClass.Instance,
            AfCjkScriptClass.Instance,
            AfIndicScriptClass.Instance,
        };

        private readonly IAfFace _face;
        private readonly int _glyphCount;
        private readonly byte[] _glyphScripts;
        private readonly AfScriptMetrics[] _metrics = new AfScriptMetrics[AfConst.ScriptMax];

        /// <summary>af_face_globals_new.</summary>
        public AfFaceGlobals(IAfFace face)
        {
            _face = face;
            _glyphCount = face.GlyphCount;
            _glyphScripts = new byte[Math.Max(0, _glyphCount)];
            ComputeScriptCoverage();
        }

        /// <summary>The script class index (into the script table) plus the digit flag of each glyph.</summary>
        public byte GetGlyphScript(int glyphIndex) { return _glyphScripts[glyphIndex]; }

        /// <summary>Compute the script index of each glyph within a given face.</summary>
        private void ComputeScriptCoverage()
        {
            IAfFace face = _face;
            object oldCharmap = face.GetCharmap();
            byte[] gscripts = _glyphScripts;

            // the value 255 means `uncovered glyph'
            for (int i = 0; i < gscripts.Length; i++) gscripts[i] = AfConst.ScriptListNone;

            if (face.SelectCharmap(AfEncoding.Unicode))
            {
                // scan each script in a Unicode charmap
                for (int ss = 0; ss < ScriptClasses.Length; ss++)
                {
                    AfScriptClass clazz = ScriptClasses[ss];
                    uint[] ranges = clazz.UniRanges;

                    if (ranges == null) continue;

                    // Scan all unicode points in the range and set the corresponding glyph script index.
                    for (int r = 0; ranges[r] != 0; r += 2)
                    {
                        uint first = ranges[r];
                        uint last = ranges[r + 1];
                        uint charcode = first;
                        int gindex;

                        gindex = face.GetCharIndex(charcode);

                        if (gindex != 0 && gindex < _glyphCount && gscripts[gindex] == AfConst.ScriptListNone)
                            gscripts[gindex] = (byte)ss;

                        for (; ; )
                        {
                            charcode = face.GetNextChar(charcode, out gindex);

                            if (gindex == 0 || charcode > last) break;

                            if (gindex < _glyphCount && gscripts[gindex] == AfConst.ScriptListNone)
                                gscripts[gindex] = (byte)ss;
                        }
                    }
                }

                // mark ASCII digits
                for (uint i = 0x30; i <= 0x39; i++)
                {
                    int gindex = face.GetCharIndex(i);

                    if (gindex != 0 && gindex < _glyphCount) gscripts[gindex] |= AfConst.Digit;
                }
            }

            // By default, all uncovered glyphs are set to the latin script (AF_SCRIPT_LIST_DEFAULT).
            for (int nn = 0; nn < _glyphCount; nn++)
            {
                if ((gscripts[nn] & ~AfConst.Digit & 0xFF) == AfConst.ScriptListNone)
                {
                    gscripts[nn] = (byte)(gscripts[nn] & ~AfConst.ScriptListNone);
                    gscripts[nn] |= AfConst.ScriptListDefault;
                }
            }

            face.SetCharmap(oldCharmap);
        }

        /// <summary>af_face_globals_get_metrics (options == 0): the (lazily created) metrics of the glyph's script.</summary>
        public int GetMetrics(int glyphIndex, out AfScriptMetrics metricsOut)
        {
            metricsOut = null;
            if (glyphIndex < 0 || glyphIndex >= _glyphCount) return FtErr.Invalid_Argument;

            int gidx = _glyphScripts[glyphIndex] & AfConst.ScriptListNone;
            AfScriptClass clazz = ScriptClasses[gidx];

            AfScriptMetrics metrics = _metrics[clazz.Script];
            if (metrics == null)
            {
                // create the global metrics object when needed
                metrics = clazz.NewMetrics();
                metrics.Clazz = clazz;

                if (clazz.HasMetricsInit) clazz.MetricsInit(metrics, _face);

                _metrics[clazz.Script] = metrics;
            }

            metricsOut = metrics;
            return FtErr.Ok;
        }

        /// <summary>af_face_globals_is_digit.</summary>
        public bool IsDigit(int glyphIndex)
        {
            if (glyphIndex >= 0 && glyphIndex < _glyphCount) return (_glyphScripts[glyphIndex] & AfConst.Digit) != 0;
            return false;
        }
    }

    /// <summary>
    /// The result of an auto-hinted glyph load: the FT_GlyphSlot fields FT_Load_Glyph fills in (outline in 26.6 pixels,
    /// metrics, advance, linear advances and the lsb/rsb deltas).
    /// </summary>
    public sealed class AfHintedGlyph
    {
        /// <summary>The hinted outline in 26.6 pixel coordinates, shifted so that the origin is at the hinted pp1.</summary>
        public FtOutline Outline;

        /// <summary>slot->metrics (26.6).</summary>
        public FtGlyphMetrics Metrics;

        /// <summary>slot->advance (26.6): the (rounded) advance, vertical when FT_LOAD_VERTICAL_LAYOUT is set.</summary>
        public FtVector Advance;

        /// <summary>slot->linearHoriAdvance / linearVertAdvance (16.16 pixels).</summary>
        public int LinearHoriAdvance, LinearVertAdvance;

        /// <summary>slot->lsb_delta / rsb_delta (26.6): hinted minus unhinted left/right side bearing changes.</summary>
        public int LsbDelta, RsbDelta;
    }

    /// <summary>
    /// The auto-fitter for one face (FT_AutofitterRec with its AF_LoaderRec and the face's AF_FaceGlobals). Hinting
    /// state is reused between glyphs exactly like the C loader; use one instance per face and thread.
    /// </summary>
    public sealed class AfAutoHinter
    {
        private readonly IAfFace _face;
        private readonly AfFaceGlobals _globals;
        private readonly AfGlyphHints _hints = new AfGlyphHints();

        public AfAutoHinter(IAfFace face)
        {
            if (face == null) throw new ArgumentNullException("face");
            _face = face;
            _globals = new AfFaceGlobals(face);
        }

        public AfFaceGlobals Globals { get { return _globals; } }

        /// <summary>
        /// af_autofitter_load_glyph / af_loader_load_glyph, followed by the tail of FT_Load_Glyph. <paramref name="xScale"/> and
        /// <paramref name="yScale"/> are size->metrics.x_scale / y_scale (16.16, from <see cref="FtSize"/>), <paramref name="loadFlags"/> the
        /// FT_LOAD_* flags (the target mode, FT_LOAD_TARGET_LIGHT / NORMAL / MONO / LCD / LCD_V, selects the hinting mode).
        /// Returns an FtErr code; <paramref name="glyph"/> is null on failure.
        /// </summary>
        public int LoadGlyph(int glyphIndex, int xScale, int yScale, int loadFlags, out AfHintedGlyph glyph)
        {
            unchecked
            {
                glyph = null;

                var scaler = new AfScaler
                {
                    Face = _face,
                    XScale = xScale,
                    XDelta = 0,     // XXX: TODO: add support for sub-pixel hinting
                    YScale = yScale,
                    YDelta = 0,
                    RenderMode = AfConst.LoadTargetMode(loadFlags),
                    Flags = 0,
                };

                AfScriptMetrics metrics;
                int error = _globals.GetMetrics(glyphIndex, out metrics);
                if (error != 0) return error;

                if (metrics.Clazz.HasMetricsScale) metrics.Clazz.MetricsScale(metrics, scaler);
                else metrics.Scaler.CopyFrom(scaler);

                if (metrics.Clazz.HasHintsInit)
                {
                    error = metrics.Clazz.HintsInit(_hints, metrics);
                    if (error != 0) return error;
                }

                return LoadG(metrics, scaler, glyphIndex, loadFlags, xScale, yScale, out glyph);
            }
        }

        /// <summary>af_loader_load_g for a simple outline glyph (depth 0).</summary>
        private int LoadG(AfScriptMetrics metrics, AfScaler scaler, int glyphIndex, int loadFlags, int sizeXScale, int sizeYScale, out AfHintedGlyph result)
        {
            unchecked
            {
                result = null;
                AfGlyphHints hints = _hints;

                AfGlyph raw;
                if (!_face.LoadGlyph(glyphIndex, out raw)) return FtErr.Invalid_Glyph_Index;

                FtGlyphMetrics slotMetrics = raw.Metrics;
                int lsbDelta = 0, rsbDelta = 0;

                // set linear metrics
                int linearHoriAdvance = slotMetrics.HoriAdvance;
                int linearVertAdvance = slotMetrics.VertAdvance;

                // copy the outline points in the loader's current extra points, which is used to keep original glyph coordinates
                FtOutline outline = raw.Outline.Clone();

                // compute original horizontal phantom points (and ignore vertical ones)
                int pp1x = hints.XDelta;
                int pp2x = FtCalc.FT_MulFix(slotMetrics.HoriAdvance, hints.XScale) + hints.XDelta;

                // be sure to check for spacing glyphs
                if (outline.NPoints != 0)
                {
                    // now load the slot image into the auto-outline and run the automatic hinting process
                    if (metrics.Clazz.HasHintsApply) metrics.Clazz.HintsApply(hints, outline, metrics);

                    // we now need to hint the metrics according to the change in width/positioning that occurred
                    // during the hinting process
                    if (scaler.RenderMode != AfConst.RenderModeLight)
                    {
                        int oldRsb, oldLsb, newLsb;
                        int pp1xUh, pp2xUh;
                        AfAxisHints axis = hints.Axis[AfConst.DimensionHorz];

                        if (axis.NumEdges > 1 && hints.DoAdvance)
                        {
                            AfEdge edge1 = axis.Edges[0];                     // leftmost edge
                            AfEdge edge2 = axis.Edges[axis.NumEdges - 1];     // rightmost edge

                            oldRsb = pp2x - edge2.Opos;
                            oldLsb = edge1.Opos;
                            newLsb = edge1.Pos;

                            // remember unhinted values to later account for rounding errors
                            pp1xUh = newLsb - oldLsb;
                            pp2xUh = edge2.Pos + oldRsb;

                            // prefer too much space over too little space for very small sizes
                            if (oldLsb < 24) pp1xUh -= 8;
                            if (oldRsb < 24) pp2xUh += 8;

                            pp1x = FtConst.PixRound(pp1xUh);
                            pp2x = FtConst.PixRound(pp2xUh);

                            if (pp1x >= newLsb && oldLsb > 0) pp1x -= 64;
                            if (pp2x <= edge2.Pos && oldRsb > 0) pp2x += 64;

                            lsbDelta = pp1x - pp1xUh;
                            rsbDelta = pp2x - pp2xUh;
                        }
                        else
                        {
                            int p1 = pp1x;
                            int p2 = pp2x;

                            pp1x = FtConst.PixRound(p1);
                            pp2x = FtConst.PixRound(p2);

                            lsbDelta = pp1x - p1;
                            rsbDelta = pp2x - p2;
                        }
                    }
                    else
                    {
                        int p1 = pp1x;
                        int p2 = pp2x;

                        pp1x = FtConst.PixRound(p1 + hints.XminDelta);
                        pp2x = FtConst.PixRound(p2 + hints.XmaxDelta);

                        lsbDelta = pp1x - p1;
                        rsbDelta = pp2x - p2;
                    }
                }
                else
                {
                    // a spacing glyph: the base outline stays empty
                    outline = new FtOutline();
                }

                // Hint_Metrics (depth == 0)
                {
                    FtBBox bbox;
                    FtVector vvector;
                    vvector.X = slotMetrics.VertBearingX - slotMetrics.HoriBearingX;
                    vvector.Y = slotMetrics.VertBearingY - slotMetrics.HoriBearingY;
                    vvector.X = FtCalc.FT_MulFix(vvector.X, metrics.Scaler.XScale);
                    vvector.Y = FtCalc.FT_MulFix(vvector.Y, metrics.Scaler.YScale);

                    // we must translate our final outline by -pp1.x and compute the new metrics
                    if (pp1x != 0) FtOutlineOps.FT_Outline_Translate(outline, -pp1x, 0);

                    FtOutlineOps.FT_Outline_Get_CBox(outline, out bbox);

                    bbox.XMin = FtConst.PixFloor(bbox.XMin);
                    bbox.YMin = FtConst.PixFloor(bbox.YMin);
                    bbox.XMax = FtConst.PixCeil(bbox.XMax);
                    bbox.YMax = FtConst.PixCeil(bbox.YMax);

                    slotMetrics.Width = bbox.XMax - bbox.XMin;
                    slotMetrics.Height = bbox.YMax - bbox.YMin;
                    slotMetrics.HoriBearingX = bbox.XMin;
                    slotMetrics.HoriBearingY = bbox.YMax;

                    slotMetrics.VertBearingX = FtConst.PixFloor(bbox.XMin + vvector.X);
                    slotMetrics.VertBearingY = FtConst.PixFloor(bbox.YMax + vvector.Y);

                    // for mono-width fonts (like Andale, Courier, etc.) we need to keep the original rounded advance
                    // width; ditto for digits if all have the same advance width
                    if (_face.IsFixedWidth || (_globals.IsDigit(glyphIndex) && metrics.DigitsHaveSameWidth))
                    {
                        slotMetrics.HoriAdvance = FtCalc.FT_MulFix(slotMetrics.HoriAdvance, metrics.Scaler.XScale);

                        // Set delta values to 0. Otherwise code that uses them is going to ruin the fixed advance width.
                        lsbDelta = 0;
                        rsbDelta = 0;
                    }
                    else
                    {
                        // non-spacing glyphs must stay as-is
                        if (slotMetrics.HoriAdvance != 0) slotMetrics.HoriAdvance = pp2x - pp1x;
                    }

                    slotMetrics.VertAdvance = FtCalc.FT_MulFix(slotMetrics.VertAdvance, metrics.Scaler.YScale);

                    slotMetrics.HoriAdvance = FtConst.PixRound(slotMetrics.HoriAdvance);
                    slotMetrics.VertAdvance = FtConst.PixRound(slotMetrics.VertAdvance);
                }

                // the tail of FT_Load_Glyph: advance and linear advance
                var g = new AfHintedGlyph
                {
                    Outline = outline,
                    Metrics = slotMetrics,
                    LsbDelta = lsbDelta,
                    RsbDelta = rsbDelta,
                };

                if ((loadFlags & AfConst.LoadVerticalLayout) != 0) g.Advance = new FtVector(0, slotMetrics.VertAdvance);
                else g.Advance = new FtVector(slotMetrics.HoriAdvance, 0);

                // compute the linear advance in 16.16 pixels
                if ((loadFlags & AfConst.LoadLinearDesign) == 0)
                {
                    g.LinearHoriAdvance = FtCalc.FT_MulDiv(linearHoriAdvance, sizeXScale, 64);
                    g.LinearVertAdvance = FtCalc.FT_MulDiv(linearVertAdvance, sizeYScale, 64);
                }
                else
                {
                    g.LinearHoriAdvance = linearHoriAdvance;
                    g.LinearVertAdvance = linearVertAdvance;
                }

                result = g;
                return FtErr.Ok;
            }
        }
    }
}
