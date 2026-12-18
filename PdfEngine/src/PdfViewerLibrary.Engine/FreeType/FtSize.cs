// Ported from FreeType 2.4.3 src/base/ftobjs.c: ft_recompute_scaled_metrics, FT_Request_Metrics (scalable case),
// FT_Set_Char_Size, FT_Set_Pixel_Sizes, and the FT_REQUEST_WIDTH/HEIGHT macros of internal/ftobjs.h
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// GRID_FIT_METRICS is defined in ftobjs.c, so the ascender is ceiled, the descender floored and height/max_advance
// rounded to whole pixels. Driver-specific adjustments of request_size (for instance tt_size_reset rounding the scale
// to an integer ppem for hinted TrueType) are not part of the base and are left to the driver ports.
// Left out: the bitmap-strike branches (FT_Select_Metrics, FT_Match_Size) - only scalable faces exist here.
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    /// <summary>The FT_FaceRec fields the size computations read (font units).</summary>
    public struct FtFaceInfo
    {
        public int UnitsPerEM;
        public int Ascender, Descender, Height, MaxAdvanceWidth;
        public FtBBox BBox;
    }

    public static class FtSize
    {
        private static int RequestWidth(ref FtSizeRequest req)
        {
            unchecked
            {
                return req.HoriResolution != 0 ? (int)((uint)req.Width * req.HoriResolution + 36) / 72 : req.Width;
            }
        }

        private static int RequestHeight(ref FtSizeRequest req)
        {
            unchecked
            {
                return req.VertResolution != 0 ? (int)((uint)req.Height * req.VertResolution + 36) / 72 : req.Height;
            }
        }

        /// <summary>ft_recompute_scaled_metrics (with GRID_FIT_METRICS).</summary>
        public static void RecomputeScaledMetrics(ref FtFaceInfo face, ref FtSizeMetrics metrics)
        {
            metrics.Ascender = FtConst.PixCeil(FtCalc.FT_MulFix(face.Ascender, metrics.YScale));
            metrics.Descender = FtConst.PixFloor(FtCalc.FT_MulFix(face.Descender, metrics.YScale));
            metrics.Height = FtConst.PixRound(FtCalc.FT_MulFix(face.Height, metrics.YScale));
            metrics.MaxAdvance = FtConst.PixRound(FtCalc.FT_MulFix(face.MaxAdvanceWidth, metrics.XScale));
        }

        /// <summary>FT_Request_Size for a scalable face without a driver request_size: returns FtErr.Ok or Invalid_Argument.</summary>
        public static int FT_Request_Size(ref FtFaceInfo face, FtSizeRequest req, out FtSizeMetrics metrics)
        {
            metrics = new FtSizeMetrics();
            if (req.Width < 0 || req.Height < 0 || req.Type >= FtSizeRequestType.Max)
                return FtErr.Invalid_Argument;
            FT_Request_Metrics(ref face, ref req, ref metrics);
            return FtErr.Ok;
        }

        /// <summary>FT_Request_Metrics, scalable face.</summary>
        public static void FT_Request_Metrics(ref FtFaceInfo face, ref FtSizeRequest req, ref FtSizeMetrics metrics)
        {
            unchecked
            {
                int w = 0, h = 0, scaledW = 0, scaledH = 0;
                bool calculatePpem = false;

                switch (req.Type)
                {
                    case FtSizeRequestType.Nominal:
                        w = h = face.UnitsPerEM;
                        break;
                    case FtSizeRequestType.RealDim:
                        w = h = face.Ascender - face.Descender;
                        break;
                    case FtSizeRequestType.BBox:
                        w = face.BBox.XMax - face.BBox.XMin;
                        h = face.BBox.YMax - face.BBox.YMin;
                        break;
                    case FtSizeRequestType.Cell:
                        w = face.MaxAdvanceWidth;
                        h = face.Ascender - face.Descender;
                        break;
                    case FtSizeRequestType.Scales:
                        metrics.XScale = req.Width;
                        metrics.YScale = req.Height;
                        if (metrics.XScale == 0) metrics.XScale = metrics.YScale;
                        else if (metrics.YScale == 0) metrics.YScale = metrics.XScale;
                        calculatePpem = true;
                        break;
                }

                if (!calculatePpem)
                {
                    if (w < 0) w = -w;
                    if (h < 0) h = -h;

                    scaledW = RequestWidth(ref req);
                    scaledH = RequestHeight(ref req);

                    if (req.Width != 0)
                    {
                        metrics.XScale = FtCalc.FT_DivFix(scaledW, w);
                        if (req.Height != 0)
                        {
                            metrics.YScale = FtCalc.FT_DivFix(scaledH, h);
                            if (req.Type == FtSizeRequestType.Cell)
                            {
                                if (metrics.YScale > metrics.XScale) metrics.YScale = metrics.XScale;
                                else metrics.XScale = metrics.YScale;
                            }
                        }
                        else
                        {
                            metrics.YScale = metrics.XScale;
                            scaledH = FtCalc.FT_MulDiv(scaledW, h, w);
                        }
                    }
                    else
                    {
                        metrics.XScale = metrics.YScale = FtCalc.FT_DivFix(scaledH, h);
                        scaledW = FtCalc.FT_MulDiv(scaledH, w, h);
                    }
                }

                // Calculate_Ppem
                if (req.Type != FtSizeRequestType.Nominal)
                {
                    scaledW = FtCalc.FT_MulFix(face.UnitsPerEM, metrics.XScale);
                    scaledH = FtCalc.FT_MulFix(face.UnitsPerEM, metrics.YScale);
                }

                metrics.XPpem = (ushort)((scaledW + 32) >> 6);
                metrics.YPpem = (ushort)((scaledH + 32) >> 6);

                RecomputeScaledMetrics(ref face, ref metrics);
            }
        }

        /// <summary>FT_Set_Char_Size: sizes in 26.6 points, resolutions in dpi (0 means 72).</summary>
        public static int FT_Set_Char_Size(ref FtFaceInfo face, int charWidth, int charHeight, uint horzResolution,
            uint vertResolution, out FtSizeMetrics metrics)
        {
            if (charWidth == 0) charWidth = charHeight;
            else if (charHeight == 0) charHeight = charWidth;

            if (horzResolution == 0) horzResolution = vertResolution;
            else if (vertResolution == 0) vertResolution = horzResolution;

            if (charWidth < 1 * 64) charWidth = 1 * 64;
            if (charHeight < 1 * 64) charHeight = 1 * 64;

            if (horzResolution == 0) horzResolution = vertResolution = 72;

            var req = new FtSizeRequest
            {
                Type = FtSizeRequestType.Nominal,
                Width = charWidth,
                Height = charHeight,
                HoriResolution = horzResolution,
                VertResolution = vertResolution,
            };
            return FT_Request_Size(ref face, req, out metrics);
        }

        /// <summary>FT_Set_Pixel_Sizes.</summary>
        public static int FT_Set_Pixel_Sizes(ref FtFaceInfo face, uint pixelWidth, uint pixelHeight, out FtSizeMetrics metrics)
        {
            if (pixelWidth == 0) pixelWidth = pixelHeight;
            else if (pixelHeight == 0) pixelHeight = pixelWidth;

            if (pixelWidth < 1) pixelWidth = 1;
            if (pixelHeight < 1) pixelHeight = 1;
            if (pixelWidth >= 0xFFFFu) pixelWidth = 0xFFFFu;
            if (pixelHeight >= 0xFFFFu) pixelHeight = 0xFFFFu;

            var req = new FtSizeRequest
            {
                Type = FtSizeRequestType.Nominal,
                Width = (int)(pixelWidth << 6),
                Height = (int)(pixelHeight << 6),
            };
            return FT_Request_Size(ref face, req, out metrics);
        }
    }
}
