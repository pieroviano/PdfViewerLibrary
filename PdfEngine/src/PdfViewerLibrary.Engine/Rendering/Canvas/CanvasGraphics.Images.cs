// Ported from pdf.js src/display/canvas.js (CanvasGraphics paintImageXObject, paintImageXObjectRepeat,
// paintInlineImageXObject, paintInlineImageXObjectGroup, paintImageMaskXObject, paintImageMaskXObjectRepeat,
// paintImageMaskXObjectGroup, paintSolidColorImageMask, putBinaryImageData / putBinaryImageMask, and
// getImageSmoothingEnabled), PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The image is stretched or transformed onto the unit square of the current matrix by the PDFium AGG image renderer
// (the unit square has the image's top row at y = 1, as in pdf.js after scale(1/width, -1/height)). Left out: the
// repeated halving of large images (_scaleImage, the stretch engine does its own area weighting), the cached mask
// canvases, the transfer function and pattern coloured image masks (a mask painted with a pattern uses the last solid
// fill colour).
using System;
using System.Collections;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    public sealed partial class CanvasGraphics
    {
        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }

        private readonly Dictionary<object, DibBitmap> _dibCache = new Dictionary<object, DibBitmap>(new ReferenceComparer());

        private DibBitmap GetImageDib(ImageData img)
        {
            DibBitmap dib;
            if (!_dibCache.TryGetValue(img, out dib))
            {
                dib = ImageConversion.ToDib(img);
                _dibCache[img] = dib;
            }
            return dib;
        }

        private DibBitmap GetMaskDib(object mask, byte[] data, int width, int height)
        {
            DibBitmap dib;
            if (!_dibCache.TryGetValue(mask, out dib))
            {
                dib = ImageConversion.ToMaskDib(data, width, height);
                _dibCache[mask] = dib;
            }
            return dib;
        }

        /// <summary>Draws a bitmap onto the unit square of <paramref name="m"/>.</summary>
        private void DrawDib(DibBitmap dib, double[] m, bool interpolate, bool isMask, uint maskColor, double alpha)
        {
            if (isMask && _type3Depth > 0) m = SnapMaskToPixels(m);
            FxDibResampleOptions options = new FxDibResampleOptions();
            if (interpolate)
            {
                options.InterpolateBilinear = true;
            }
            else
            {
                // getImageSmoothingEnabled: smoothing only when the image is not magnified more than 4/3 (the CSS
                // pixel ratio); magnified images stay blocky.
                // Util.singularValueDecompose2dScale of the matrix scaled by the image size.
                double m0 = m[0] / dib.Width, m1 = m[1] / dib.Width, m2 = m[2] / dib.Height, m3 = m[3] / dib.Height;
                double sa = m0 * m0 + m1 * m1, sb = m0 * m2 + m1 * m3, sc = m2 * m2 + m3 * m3;
                double first = (sa + sc) / 2;
                double second = Math.Sqrt(first * first - (sa * sc - sb * sb));
                float major = (float)Math.Sqrt(first + second == 0 ? 1 : first + second);
                float minor = (float)Math.Sqrt(first - second == 0 ? 1 : first - second);
                float limit = (float)(4.0 / 3.0);
                if (major > limit || minor > limit) options.NoSmoothing = true;
            }
            // Type 3 glyph masks are already snapped to whole pixels; the outer-rectangle growth would add a pixel.
            options.ReferenceMapping = !(isMask && _type3Depth > 0);
            Agg.AggImageRenderer renderer = _drv.StartDIBits(dib, isMask ? 1f : (float)alpha, isMask ? maskColor : 0u,
                CanvasUtil.ToCfx(m), options, BlendMode.Normal);
            if (renderer == null) return;
            while (_drv.ContinueDIBits(renderer))
            {
            }
        }

        /// <summary>
        /// The mask of a Type 3 glyph is scaled onto a whole pixel rectangle (the reference caches Type 3 glyphs as bitmaps);
        /// only axis aligned matrices are snapped.
        /// </summary>
        private static double[] SnapMaskToPixels(double[] m)
        {
            if (Math.Abs(m[1]) > 1e-9 || Math.Abs(m[2]) > 1e-9) return m;
            double x0 = Math.Min(m[4], m[4] + m[0]), x1 = Math.Max(m[4], m[4] + m[0]);
            double y0 = Math.Min(m[5], m[5] + m[3]), y1 = Math.Max(m[5], m[5] + m[3]);
            x0 = Math.Floor(x0 + 0.5); x1 = Math.Floor(x1 + 0.5); y0 = Math.Floor(y0 + 0.5); y1 = Math.Floor(y1 + 0.5);
            if (x1 <= x0) x1 = x0 + 1;
            if (y1 <= y0) y1 = y0 + 1;
            return new[]
            {
                m[0] < 0 ? x0 - x1 : x1 - x0, 0, 0, m[3] < 0 ? y0 - y1 : y1 - y0,
                m[0] < 0 ? x1 : x0, m[3] < 0 ? y1 : y0,
            };
        }

        private void PaintImageXObject(string objId)
        {
            if (!_contentVisible) return;
            object data = objId != null && _services.Objects != null ? _services.Objects.Get(objId) : null;
            if (data == null)
            {
                PdfLog.Warn("Dependent image isn't ready yet");
                return;
            }
            if (data is ImageMaskData) PaintImageMaskXObject(data);
            else PaintInlineImageXObject(data);
        }

        private void PaintInlineImageXObject(object imgData)
        {
            ImageData img = imgData as ImageData;
            if (!_contentVisible || img == null) return;
            bool started = BeginElement();
            try
            {
                DrawDib(GetImageDib(img), _ctm, img.Interpolate, false, 0, _current.FillAlpha);
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintImageXObjectRepeat(string objId, double scaleX, double scaleY, double[] positions)
        {
            if (!_contentVisible) return;
            ImageData img = objId != null && _services.Objects != null ? _services.Objects.Get(objId) as ImageData : null;
            if (img == null)
            {
                PdfLog.Warn("Dependent image isn't ready yet");
                return;
            }
            bool started = BeginElement();
            try
            {
                DibBitmap dib = GetImageDib(img);
                for (int i = 0; positions != null && i + 1 < positions.Length; i += 2)
                {
                    double[] m = CanvasUtil.Mul(_ctm, new[] { scaleX, 0, 0, scaleY, positions[i], positions[i + 1] });
                    DrawDib(dib, m, img.Interpolate, false, 0, _current.FillAlpha);
                }
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintInlineImageXObjectGroup(object atlasObj, IList map)
        {
            ImageData atlas = atlasObj as ImageData;
            if (!_contentVisible || atlas == null || map == null) return;
            bool started = BeginElement();
            try
            {
                DibBitmap dib = GetImageDib(atlas);
                foreach (object o in map)
                {
                    InlineImageGroupItem entry = o as InlineImageGroupItem;
                    if (entry == null) continue;
                    DibBitmap part = dib.ClipTo(new FxRect(entry.X, entry.Y, entry.X + entry.W, entry.Y + entry.H));
                    if (part == null) continue;
                    double[] t = CanvasUtil.ToMatrix(entry.Transform);
                    if (t == null) continue;
                    DrawDib(part, CanvasUtil.Mul(_ctm, t), atlas.Interpolate, false, 0, _current.FillAlpha);
                }
            }
            finally
            {
                EndElement(started);
            }
        }

        private uint MaskColor
        {
            get { return FillArgb; }
        }

        private void FillUnitSquare(double[] m)
        {
            CfxPath p = new CfxPath();
            p.AppendRect(0, 0, 1, 1);
            DrawFillSolid(p, m);
        }

        /// <summary>Fills with the current solid fill colour even when a pattern is selected.</summary>
        private void DrawFillSolid(CfxPath path, double[] m)
        {
            uint color = MaskColor;
            if ((color >> 24) == 0) return;
            _drv.DrawPath(path, CanvasUtil.ToCfx(m), null, color, 0, false, FillOptions(false, _antiAlias));
        }

        private void PaintImageMaskXObject(object imgData)
        {
            ImageMaskData mask = imgData as ImageMaskData;
            if (!_contentVisible || mask == null) return;
            bool started = BeginElement();
            try
            {
                if (mask.IsSingleOpaquePixel)
                {
                    FillUnitSquare(_ctm);
                }
                else
                {
                    DibBitmap dib = GetMaskDib(mask, mask.Data, mask.Width, mask.Height);
                    DrawDib(dib, _ctm, mask.Interpolate, true, MaskColor, 1);
                }
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintImageMaskXObjectRepeat(object imgData, double scaleX, double skewX, double skewY, double scaleY,
            double[] positions)
        {
            ImageMaskData mask = imgData as ImageMaskData;
            if (!_contentVisible || mask == null) return;
            bool started = BeginElement();
            try
            {
                DibBitmap dib = mask.IsSingleOpaquePixel ? null : GetMaskDib(mask, mask.Data, mask.Width, mask.Height);
                for (int i = 0; positions != null && i + 1 < positions.Length; i += 2)
                {
                    double[] m = CanvasUtil.Mul(_ctm, new[] { scaleX, skewX, skewY, scaleY, positions[i], positions[i + 1] });
                    if (dib == null) FillUnitSquare(m);
                    else DrawDib(dib, m, mask.Interpolate, true, MaskColor, 1);
                }
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintImageMaskXObjectGroup(IList images)
        {
            if (!_contentVisible || images == null) return;
            bool started = BeginElement();
            try
            {
                foreach (object o in images)
                {
                    ImageMaskGroupItem item = o as ImageMaskGroupItem;
                    if (item == null) continue;
                    double[] t = CanvasUtil.ToMatrix(item.Transform);
                    if (t == null) continue;
                    DibBitmap dib = GetMaskDib(item, item.Data, item.Width, item.Height);
                    DrawDib(dib, CanvasUtil.Mul(_ctm, t), item.Interpolate, true, MaskColor, 1);
                }
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintSolidColorImageMask()
        {
            if (!_contentVisible) return;
            bool started = BeginElement();
            try
            {
                FillUnitSquare(_ctm);
            }
            finally
            {
                EndElement(started);
            }
        }
    }

    /// <summary>Conversion of the decoded image objects of the Images port to DIB bitmaps.</summary>
    internal static class ImageConversion
    {
        public static DibBitmap ToDib(ImageData img)
        {
            int w = img.Width, h = img.Height;
            if (w <= 0 || h <= 0) throw new ArgumentException("The image has no pixels.");
            byte[] data = img.Data;
            DibBitmap dib = new DibBitmap();
            switch (img.Kind)
            {
                case ImageKind.Rgba32Bpp:
                {
                    Require(data, (long)w * h * 4);
                    Create(dib, w, h, FxDibFormat.Bgra);
                    byte[] buf = dib.GetBuffer();
                    for (int y = 0; y < h; y++)
                    {
                        int s = y * w * 4;
                        int d = y * (int)dib.Pitch;
                        for (int x = 0; x < w; x++, s += 4, d += 4)
                        {
                            buf[d] = data[s + 2];
                            buf[d + 1] = data[s + 1];
                            buf[d + 2] = data[s];
                            buf[d + 3] = data[s + 3];
                        }
                    }
                    return dib;
                }
                case ImageKind.Rgb24Bpp:
                {
                    Require(data, (long)w * h * 3);
                    Create(dib, w, h, FxDibFormat.Bgr);
                    byte[] buf = dib.GetBuffer();
                    for (int y = 0; y < h; y++)
                    {
                        int s = y * w * 3;
                        int d = y * (int)dib.Pitch;
                        for (int x = 0; x < w; x++, s += 3, d += 3)
                        {
                            buf[d] = data[s + 2];
                            buf[d + 1] = data[s + 1];
                            buf[d + 2] = data[s];
                        }
                    }
                    return dib;
                }
                case ImageKind.Grayscale1Bpp:
                {
                    int rowBytes = (w + 7) >> 3;
                    Require(data, (long)rowBytes * h);
                    Create(dib, w, h, FxDibFormat.Bgr);
                    byte[] buf = dib.GetBuffer();
                    for (int y = 0; y < h; y++)
                    {
                        int d = y * (int)dib.Pitch;
                        for (int x = 0; x < w; x++, d += 3)
                        {
                            byte v = (data[y * rowBytes + (x >> 3)] & (0x80 >> (x & 7))) != 0 ? (byte)255 : (byte)0;
                            buf[d] = buf[d + 1] = buf[d + 2] = v;
                        }
                    }
                    return dib;
                }
                default:
                    throw new ArgumentException("Unknown image kind " + img.Kind + ".");
            }
        }

        /// <summary>A 1 bit mask (0 = painted) to an 8 bit coverage mask (255 = painted).</summary>
        public static DibBitmap ToMaskDib(byte[] data, int w, int h)
        {
            if (w <= 0 || h <= 0) throw new ArgumentException("The mask has no pixels.");
            int rowBytes = (w + 7) >> 3;
            Require(data, (long)rowBytes * h);
            DibBitmap dib = new DibBitmap();
            Create(dib, w, h, FxDibFormat.Mask8bpp);
            byte[] buf = dib.GetBuffer();
            for (int y = 0; y < h; y++)
            {
                int d = y * (int)dib.Pitch;
                for (int x = 0; x < w; x++)
                {
                    buf[d + x] = (data[y * rowBytes + (x >> 3)] & (0x80 >> (x & 7))) == 0 ? (byte)255 : (byte)0;
                }
            }
            return dib;
        }

        private static void Require(byte[] data, long length)
        {
            if (data == null || data.Length < length) throw new ArgumentException("The image data is shorter than its size.");
        }

        private static void Create(DibBitmap dib, int w, int h, FxDibFormat format)
        {
            if (!dib.Create(w, h, format)) throw new InvalidOperationException("Cannot allocate a " + w + "x" + h + " bitmap.");
        }
    }
}
