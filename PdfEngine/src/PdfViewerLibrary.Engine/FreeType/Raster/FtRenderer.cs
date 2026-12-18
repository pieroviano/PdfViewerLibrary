// Ported from FreeType 2.4.3 src/smooth/ftsmooth.c (ft_smooth_render_generic and its three renderers), src/raster/ftrend1.c
// (ft_raster1_render) and the render dispatch of FT_Render_Glyph_Internal (src/base/ftobjs.c), plus FT_Outline_Get_Bitmap
// (src/base/ftoutln.c) (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// FreeType 2.4.3 configuration (include/freetype/config/ftoption.h as shipped): FT_CONFIG_OPTION_SUBPIXEL_RENDERING is
// NOT defined (patent-encumbered LCD filtering off), so the LCD renderers (FT_RENDER_MODE_LCD / LCD_V) replicate each
// coverage value three times horizontally / vertically without filtering, exactly as the #else branch of
// ft_smooth_render_generic does; both are included here and need no filter. FT_CONFIG_OPTION_PIC is off.
// FT_RASTER_OPTION_ANTI_ALIASING (ftraster.c) is off, so FT_RENDER_MODE_MONO is the only mode of the monochrome renderer.
// The glyph slot is replaced by FtRenderedGlyph; the C code translates the slot's outline in place and restores it,
// here the input outline is never modified (a private copy of the points is translated instead).
// FT_Glyph_To_Bitmap on an outline glyph goes through FT_Render_Glyph_Internal with a slot whose outline is the glyph's,
// so it yields what Render(outline, mode, origin) returns (the origin is passed to the renderer as FT_Glyph_To_Bitmap does).
// Not ported: FT_Render_Glyph's slot/face bookkeeping, renderer registry, module/class tables, FT_Glyph_* wrappers.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Raster
{
    /// <summary>FT_Render_Mode.</summary>
    public enum FtRenderMode
    {
        Normal = 0,
        Light = 1,
        Mono = 2,
        Lcd = 3,
        LcdV = 4,
    }

    /// <summary>
    /// What FT_Render_Glyph leaves in a glyph slot: the bitmap plus the bearings (slot->bitmap_left / bitmap_top, the
    /// pixel position of the bitmap's left edge and top edge relative to the outline's origin, y up).
    /// </summary>
    public sealed class FtRenderedGlyph
    {
        public FtBitmap Bitmap;
        public int Left;
        public int Top;
    }

    /// <summary>Renders FT_Outline values to bitmaps like FT_Render_Glyph / FT_Glyph_To_Bitmap / FT_Outline_Get_Bitmap.</summary>
    public static class FtRenderer
    {
        // Allocations beyond this are answered with Out_Of_Memory instead of exhausting the process.
        private const long MaxBitmapBytes = 1L << 28;

        /// <summary>
        /// Renders the outline (26.6 pixel coordinates, already scaled and possibly hinted; the outline flags such as
        /// EvenOddFill, HighPrecision, IgnoreDropouts, SmartDropouts, IncludeStubs, SinglePass are honoured) into a new bitmap:
        /// Normal and Light give an 8-bit coverage bitmap (FtPixelMode.Gray, 256 grays), Mono a 1-bit one (FtPixelMode.Mono),
        /// Lcd a Lcd bitmap three times as wide and LcdV one three times as high (both unfiltered, see the file header).
        /// Returns FtErr.Ok or a FreeType error code (glyph too large: Raster_Overflow; rasterizer failures as in C).
        /// </summary>
        public static int Render(FtOutline outline, FtRenderMode mode, out FtRenderedGlyph glyph)
        {
            return Render(outline, mode, null, out glyph);
        }

        /// <summary>As <see cref="Render(FtOutline, FtRenderMode, out FtRenderedGlyph)"/> with the outline first translated by <paramref name="origin"/> (26.6).</summary>
        public static int Render(FtOutline outline, FtRenderMode mode, FtVector? origin, out FtRenderedGlyph glyph)
        {
            glyph = null;
            if (outline == null) return FtErr.Invalid_Argument;

            // Private point copy: translating and restoring is not needed this way.
            var work = new FtOutline
            {
                NContours = outline.NContours,
                NPoints = outline.NPoints,
                Points = new FtVector[outline.NPoints],
                Tags = outline.Tags,
                Contours = outline.Contours,
                Flags = outline.Flags,
            };
            Array.Copy(outline.Points, work.Points, outline.NPoints);

            switch (mode)
            {
                case FtRenderMode.Mono:
                    return RenderMono(work, origin, out glyph);
                case FtRenderMode.Normal:
                case FtRenderMode.Light:
                    return RenderSmooth(work, origin, FtRenderMode.Normal, out glyph);
                case FtRenderMode.Lcd:
                case FtRenderMode.LcdV:
                    return RenderSmooth(work, origin, mode, out glyph);
                default:
                    return FtErr.Unimplemented_Feature;
            }
        }

        /// <summary>
        /// FT_Outline_Get_Bitmap: renders the outline, without translating it, into a caller-allocated bitmap whose
        /// PixelMode is Mono or Gray (zeroed by the caller as FreeType requires; width, rows, pitch, buffer set).
        /// </summary>
        public static int FT_Outline_Get_Bitmap(FtOutline outline, FtBitmap abitmap)
        {
            if (outline == null || abitmap == null) return FtErr.Invalid_Argument;
            if (abitmap.PixelMode == FtPixelMode.Gray)
            {
                int err = FtGraysRaster.Render(outline, abitmap, FtRasterFlag.Aa, null, default(FtBBox));
                return err;
            }
            return FtBlackRaster.Render(outline, abitmap, FtRasterFlag.Default);
        }

        private static int RenderSmooth(FtOutline outline, FtVector? origin, FtRenderMode mode, out FtRenderedGlyph glyph)
        {
            glyph = null;
            bool hmul = mode == FtRenderMode.Lcd;
            bool vmul = mode == FtRenderMode.LcdV;

            if (origin.HasValue) FtOutlineOps.FT_Outline_Translate(outline, origin.Value.X, origin.Value.Y);

            FtBBox cbox;
            FtOutlineOps.FT_Outline_Get_CBox(outline, out cbox);

            // Translate so that the glyph origin (the lower left pixel corner) is at (0,0), pixel aligned.
            cbox.XMin = FtConst.PixFloor(cbox.XMin);
            cbox.YMin = FtConst.PixFloor(cbox.YMin);
            cbox.XMax = FtConst.PixCeil(cbox.XMax);
            cbox.YMax = FtConst.PixCeil(cbox.YMax);

            uint width, height;
            unchecked
            {
                if (cbox.XMin < 0 && cbox.XMax > int.MaxValue + cbox.XMin) return FtErr.Raster_Overflow;
                width = (uint)((cbox.XMax - cbox.XMin) >> 6);

                if (cbox.YMin < 0 && cbox.YMax > int.MaxValue + cbox.YMin) return FtErr.Raster_Overflow;
                height = (uint)((cbox.YMax - cbox.YMin) >> 6);
            }

            uint widthOrg = width, heightOrg = height;

            uint pitch = width;
            if (hmul)
            {
                width = width * 3;
                pitch = (width + 3) & ~3u; // FT_PAD_CEIL( width, 4 )
            }
            if (vmul) height *= 3;

            int xShift = cbox.XMin;
            int yShift = cbox.YMin;
            int xLeft = cbox.XMin >> 6;
            int yTop = cbox.YMax >> 6;

            // The `FT_UINT_MAX > 0xFFFFU' branch.
            if (width > 0x7FFFU || height > 0x7FFFU) return FtErr.Raster_Overflow;

            var bitmap = new FtBitmap
            {
                PixelMode = FtPixelMode.Gray,
                NumGrays = 256,
                Width = (int)width,
                Rows = (int)height,
                Pitch = (int)pitch,
            };

            FtOutlineOps.FT_Outline_Translate(outline, -xShift, -yShift);

            if ((long)pitch * height > MaxBitmapBytes) return FtErr.Out_Of_Memory;
            bitmap.Buffer = new byte[(int)(pitch * height)];

            int error = FtGraysRaster.Render(outline, bitmap, FtRasterFlag.Aa, null, default(FtBBox));

            if (hmul)
            {
                // Replicate every pixel three times (no LCD filter: FT_CONFIG_OPTION_SUBPIXEL_RENDERING is off).
                byte[] buffer = bitmap.Buffer;
                int line = 0;
                for (uint hh = heightOrg; hh > 0; hh--, line += (int)pitch)
                {
                    int end = line + (int)width;
                    for (uint xx = widthOrg; xx > 0; xx--)
                    {
                        byte pixel = buffer[line + (int)xx - 1];
                        buffer[end - 3] = pixel;
                        buffer[end - 2] = pixel;
                        buffer[end - 1] = pixel;
                        end -= 3;
                    }
                }
            }

            if (vmul)
            {
                byte[] buffer = bitmap.Buffer;
                int read = (int)((height - heightOrg) * pitch);
                int write = 0;
                for (uint hh = heightOrg; hh > 0; hh--)
                {
                    Array.Copy(buffer, read, buffer, write, (int)pitch);
                    write += (int)pitch;
                    Array.Copy(buffer, read, buffer, write, (int)pitch);
                    write += (int)pitch;
                    Array.Copy(buffer, read, buffer, write, (int)pitch);
                    write += (int)pitch;
                    read += (int)pitch;
                }
            }

            if (error != 0) return error;

            if (hmul) bitmap.PixelMode = FtPixelMode.Lcd;
            if (vmul) bitmap.PixelMode = FtPixelMode.LcdV;

            glyph = new FtRenderedGlyph { Bitmap = bitmap, Left = xLeft, Top = yTop };
            return FtErr.Ok;
        }

        private static int RenderMono(FtOutline outline, FtVector? origin, out FtRenderedGlyph glyph)
        {
            glyph = null;

            if (origin.HasValue) FtOutlineOps.FT_Outline_Translate(outline, origin.Value.X, origin.Value.Y);

            FtBBox cbox;
            FtOutlineOps.FT_Outline_Get_CBox(outline, out cbox);

            cbox.XMin = FtConst.PixFloor(cbox.XMin);
            cbox.YMin = FtConst.PixFloor(cbox.YMin);
            cbox.XMax = FtConst.PixCeil(cbox.XMax);
            cbox.YMax = FtConst.PixCeil(cbox.YMax);

            uint width, height, pitch;
            unchecked
            {
                width = (uint)((cbox.XMax - cbox.XMin) >> 6);
                height = (uint)((cbox.YMax - cbox.YMin) >> 6);
                pitch = ((width + 15) >> 4) << 1;
            }

            var bitmap = new FtBitmap
            {
                PixelMode = FtPixelMode.Mono,
                Width = (int)width,
                Rows = (int)height,
                Pitch = (int)pitch,
            };

            if ((long)pitch * height > MaxBitmapBytes || width > int.MaxValue || height > int.MaxValue) return FtErr.Out_Of_Memory;
            bitmap.Buffer = new byte[(int)(pitch * height)];

            FtOutlineOps.FT_Outline_Translate(outline, -cbox.XMin, -cbox.YMin);

            int error = FtBlackRaster.Render(outline, bitmap, FtRasterFlag.Default);
            if (error != 0) return error;

            glyph = new FtRenderedGlyph { Bitmap = bitmap, Left = cbox.XMin >> 6, Top = cbox.YMax >> 6 };
            return FtErr.Ok;
        }
    }
}
