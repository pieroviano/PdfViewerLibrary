// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttdriver.c (Load_Glyph) and src/base/ftobjs.c (FT_Load_Glyph,
// ft_glyphslot_grid_fit_metrics; GRID_FIT_METRICS is defined).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// There is no autohinter in this port: FT_LOAD_DEFAULT means native bytecode hinting for the truetype driver, as in a
// FreeType build with only the sfnt and truetype modules. No transform is set on the face.
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    public sealed partial class TtFace
    {
        internal int GotoTableForLoader(out uint offset, out uint length)
        {
            return GotoTable(TagGlyf, out offset, out length);
        }

        /// <summary>
        /// FT_Load_Glyph for the truetype driver. Returns the FreeType error code; <paramref name="glyph"/> is null on error.
        /// The size set with <see cref="SetPixelSizes"/> (or the other size functions) is used unless FT_LOAD_NO_SCALE is given.
        /// </summary>
        public int LoadGlyph(int glyphIndex, int loadFlags, out TtGlyph glyph)
        {
            glyph = null;
            var slot = new TtGlyph();

            // FT_Load_Glyph
            if ((loadFlags & FtLoad.NoRecurse) != 0) loadFlags |= FtLoad.NoScale | FtLoad.IgnoreTransform;

            if ((loadFlags & FtLoad.NoScale) != 0)
            {
                loadFlags |= FtLoad.NoHinting | FtLoad.NoBitmap;
                loadFlags &= ~FtLoad.Render;
            }

            int driverFlags = loadFlags;
            int error;

            // Load_Glyph (ttdriver.c)
            if ((uint)glyphIndex >= (uint)NumGlyphsRoot) return FtErr.Invalid_Argument;

            if ((driverFlags & FtLoad.NoHinting) != 0)
            {
                // tricky fonts need their bytecode
                if (IsTrickyFace) driverFlags &= ~FtLoad.NoHinting;

                if ((driverFlags & FtLoad.NoAutohint) != 0) driverFlags |= FtLoad.NoHinting;
            }

            if ((driverFlags & (FtLoad.NoRecurse | FtLoad.NoScale)) != 0)
            {
                driverFlags |= FtLoad.NoBitmap | FtLoad.NoScale;

                if (!IsTrickyFace) driverFlags |= FtLoad.NoHinting;
            }

            error = TtLoader.Load(this, Size, slot, glyphIndex, driverFlags);
            if (error != FtErr.Ok) return error;

            if (slot.Format == FtGlyphFormat.Outline)
            {
                error = FtOutline.FT_Outline_Check(slot.Outline);
                if (error != FtErr.Ok) return error;

                if ((loadFlags & FtLoad.NoHinting) == 0)
                    GridFitMetrics(ref slot.Metrics, (loadFlags & FtLoad.VerticalLayout) != 0);
            }

            if ((loadFlags & FtLoad.VerticalLayout) != 0)
            {
                slot.AdvanceX = 0;
                slot.AdvanceY = slot.Metrics.VertAdvance;
            }
            else
            {
                slot.AdvanceX = slot.Metrics.HoriAdvance;
                slot.AdvanceY = 0;
            }

            if ((loadFlags & FtLoad.LinearDesign) == 0)
            {
                FtSizeMetrics metrics = Size.RootMetrics;
                slot.LinearHoriAdvance = FtCalc.FT_MulDiv(slot.LinearHoriAdvance, metrics.XScale, 64);
                slot.LinearVertAdvance = FtCalc.FT_MulDiv(slot.LinearVertAdvance, metrics.YScale, 64);
            }

            glyph = slot;
            return FtErr.Ok;
        }

        /// <summary>ft_glyphslot_grid_fit_metrics.</summary>
        private static void GridFitMetrics(ref FtGlyphMetrics metrics, bool vertical)
        {
            unchecked
            {
                int right, bottom;

                if (vertical)
                {
                    metrics.HoriBearingX = FtConst.PixFloor(metrics.HoriBearingX);
                    metrics.HoriBearingY = FtConst.PixCeil(metrics.HoriBearingY);

                    right = FtConst.PixCeil(metrics.VertBearingX + metrics.Width);
                    bottom = FtConst.PixCeil(metrics.VertBearingY + metrics.Height);

                    metrics.VertBearingX = FtConst.PixFloor(metrics.VertBearingX);
                    metrics.VertBearingY = FtConst.PixFloor(metrics.VertBearingY);

                    metrics.Width = right - metrics.VertBearingX;
                    metrics.Height = bottom - metrics.VertBearingY;
                }
                else
                {
                    metrics.VertBearingX = FtConst.PixFloor(metrics.VertBearingX);
                    metrics.VertBearingY = FtConst.PixFloor(metrics.VertBearingY);

                    right = FtConst.PixCeil(metrics.HoriBearingX + metrics.Width);
                    bottom = FtConst.PixFloor(metrics.HoriBearingY - metrics.Height);

                    metrics.HoriBearingX = FtConst.PixFloor(metrics.HoriBearingX);
                    metrics.HoriBearingY = FtConst.PixCeil(metrics.HoriBearingY);

                    metrics.Width = right - metrics.HoriBearingX;
                    metrics.Height = metrics.HoriBearingY - bottom;
                }

                metrics.HoriAdvance = FtConst.PixRound(metrics.HoriAdvance);
                metrics.VertAdvance = FtConst.PixRound(metrics.VertAdvance);
            }
        }
    }
}
