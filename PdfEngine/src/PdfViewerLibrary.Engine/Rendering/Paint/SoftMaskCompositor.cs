// Project: PdfViewerLibrary.Engine. Soft mask (SMask) construction after pdf.js src/display/canvas.js
// (_prepareSMaskCanvas: luminosity 0.3 R + 0.59 G + 0.11 B of the group composited over the backdrop colour, alpha
// masks use the group alpha, both through the transfer map) (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0, Copyright Mozilla Foundation); group compositing through the PDFium compositor in Rendering/Dib
// (core/fpdfapi/render/cpdf_renderstatus.cpp CompositeDIBitmap, BSD-3-Clause, Copyright The PDFium Authors), so the
// blend formulas are not reimplemented here.
//
// Isolated/knockout: these are properties of how the group content is rendered (its initial backdrop and how its
// objects combine), which belong to the renderer that produces the group bitmap; compositing the finished group
// needs only the blend mode, soft mask, alpha and clip, as in PDFium.
using System;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    /// <summary>Applies soft masks and composites transparency groups.</summary>
    public sealed class SoftMaskCompositor : ISoftMaskCompositor
    {
        public DibBitmap BuildMask(DibBitmap maskGroup, bool luminosity, uint backdropArgb, byte[] transfer)
        {
            if (maskGroup == null) throw new ArgumentNullException("maskGroup");
            if (transfer != null && transfer.Length != 256)
            {
                throw new ArgumentException("The transfer table must have 256 entries.", "transfer");
            }
            FxDibFormat f = maskGroup.Format;
            if (f != FxDibFormat.Bgra && f != FxDibFormat.Bgrx && f != FxDibFormat.Bgr)
            {
                throw new ArgumentException("The mask group must be an ARGB or RGB bitmap.", "maskGroup");
            }
            int w = maskGroup.Width, h = maskGroup.Height;
            var mask = new DibBitmap();
            if (!mask.Create(w, h, FxDibFormat.Mask8bpp))
            {
                throw new InvalidOperationException("Cannot allocate the soft mask.");
            }
            int bpp = maskGroup.Bpp / 8;
            bool hasAlpha = f == FxDibFormat.Bgra;
            double bcA = (backdropArgb >> 24) / 255.0;
            double bcR = (backdropArgb >> 16) & 0xff, bcG = (backdropArgb >> 8) & 0xff, bcB = backdropArgb & 0xff;
            for (int y = 0; y < h; y++)
            {
                int so, mo;
                byte[] src = maskGroup.GetScanline(y, out so);
                byte[] dst = mask.GetScanline(y, out mo);
                for (int x = 0; x < w; x++, so += bpp)
                {
                    int v;
                    if (luminosity)
                    {
                        double sa = hasAlpha ? src[so + 3] / 255.0 : 1;
                        double back = (1 - sa) * bcA;
                        double r = src[so + 2] * sa + bcR * back;
                        double g = src[so + 1] * sa + bcG * back;
                        double b = src[so] * sa + bcB * back;
                        v = (int)PaintMath.JsRound(0.3 * r + 0.59 * g + 0.11 * b);
                    }
                    else
                    {
                        v = hasAlpha ? src[so + 3] : 255;
                    }
                    if (v > 255) v = 255;
                    dst[mo + x] = transfer != null ? transfer[v] : (byte)v;
                }
            }
            return mask;
        }

        public void CompositeGroup(DibBitmap target, DibBitmap group, int left, int top, DibBitmap softMask,
            BlendMode blendMode, double alpha, AggClipRgn clip)
        {
            if (target == null) throw new ArgumentNullException("target");
            if (group == null) throw new ArgumentNullException("group");
            if (clip == null) throw new ArgumentNullException("clip");
            if (!(alpha > 0))
            {
                return;
            }
            if (group.Format != FxDibFormat.Bgra && !group.ConvertFormat(FxDibFormat.Bgra))
            {
                throw new InvalidOperationException("Cannot convert the group to ARGB.");
            }
            // Only the part of the group that is composited needs the mask and alpha.
            FxRect region = new FxRect(Math.Max(0, clip.Box.Left - left), Math.Max(0, clip.Box.Top - top),
                Math.Min(group.Width, clip.Box.Right - left), Math.Min(group.Height, clip.Box.Bottom - top));
            if (softMask != null)
            {
                group.MultiplyAlphaMask(softMask, region);
            }
            if (alpha < 1)
            {
                group.MultiplyAlpha((float)alpha, region);
            }
            target.CompositeBitmap(left, top, group.Width, group.Height, group, 0, 0, blendMode, clip.Box, clip.Mask, false);
        }
    }
}
