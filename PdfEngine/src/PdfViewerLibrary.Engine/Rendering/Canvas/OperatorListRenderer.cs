// Entry points of the page renderer: sets up the page coordinate system from the page boxes, rotation and DPI, runs the
// CanvasGraphics over an operator list (pdf.js PDFPageProxy.render / InternalRenderTask), and converts the result to
// System.Drawing bitmaps and raw BGRA bytes. PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0,
// Copyright Mozilla Foundation (src/display/api.js). Part of PdfViewerLibrary.Engine, the C# PDF engine.
// Left out: render task cancellation, progressive rendering and the intent / annotation modes.
using System;
using System.Drawing;
#if !ENGINE_NO_GDI
using System.Drawing.Imaging;
#endif
using System.Runtime.InteropServices;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>Renders an operator list to a bitmap.</summary>
    public static class OperatorListRenderer
    {
        /// <summary>
        /// Renders <paramref name="operatorList"/> for a page with the given view box (the crop box), /Rotate and
        /// /UserUnit. The bitmap is BGRA, <c>floor(width * dpi / 72)</c> by <c>floor(height * dpi / 72)</c> pixels (swapped
        /// for a rotation of 90 or 270 degrees), cleared with <see cref="PageRenderOptions.Background"/>.
        /// </summary>
        public static DibBitmap Render(OperatorList operatorList, double[] view, int pageRotate, double userUnit,
            PageRenderOptions options, CanvasRenderServices services)
        {
            if (options == null) options = new PageRenderOptions();
            PageViewport viewport = PageViewport.Create(view, pageRotate, userUnit, options);
            return Render(operatorList, viewport, options, services);
        }

        /// <summary>Renders for a <see cref="Page"/>: its view box, rotation and user unit.</summary>
        public static DibBitmap Render(OperatorList operatorList, Page page, PageRenderOptions options,
            CanvasRenderServices services)
        {
            if (page == null) throw new ArgumentNullException("page");
            return Render(operatorList, page.View, page.Rotate, page.UserUnit, options, services);
        }

        public static DibBitmap Render(OperatorList operatorList, PageViewport viewport, PageRenderOptions options,
            CanvasRenderServices services)
        {
            if (viewport == null) throw new ArgumentNullException("viewport");
            if (options == null) options = new PageRenderOptions();
            if (services == null) services = new CanvasRenderServices();
            DibBitmap bitmap = new DibBitmap();
            if (!bitmap.Create(viewport.PixelWidth, viewport.PixelHeight, FxDibFormat.Bgra))
            {
                throw new InvalidOperationException("Cannot allocate a " + viewport.PixelWidth + "x" + viewport.PixelHeight +
                    " bitmap.");
            }
            CanvasGraphics graphics = new CanvasGraphics(bitmap, services, options.AntiAlias);
            graphics.BeginDrawing(viewport.Transform, options.Background);
            try
            {
                graphics.ExecuteOperatorList(operatorList);
            }
            finally
            {
                graphics.EndDrawing();
            }
            return bitmap;
        }

        /// <summary>The pixels as BGRA bytes, rows top to bottom without padding (width * 4 bytes per row).</summary>
        public static byte[] ToBgraBytes(this DibBitmap bitmap)
        {
            if (bitmap == null) throw new ArgumentNullException("bitmap");
            int w = bitmap.Width, h = bitmap.Height;
            byte[] result = new byte[w * h * 4];
            byte[] buf = bitmap.GetBuffer();
            int bpp = bitmap.Bpp / 8;
            if (bitmap.Format == FxDibFormat.Bgra)
            {
                // Whole rows are the same bytes: copy them instead of going pixel by pixel.
                for (int y = 0; y < h; y++)
                {
                    Buffer.BlockCopy(buf, y * (int)bitmap.Pitch, result, y * w * 4, w * 4);
                }
                return result;
            }
            for (int y = 0; y < h; y++)
            {
                int s = y * (int)bitmap.Pitch;
                int d = y * w * 4;
                for (int x = 0; x < w; x++, s += bpp, d += 4)
                {
                    switch (bitmap.Format)
                    {
                        case FxDibFormat.Bgra:
                            result[d] = buf[s];
                            result[d + 1] = buf[s + 1];
                            result[d + 2] = buf[s + 2];
                            result[d + 3] = buf[s + 3];
                            break;
                        case FxDibFormat.Mask8bpp:
                            result[d] = result[d + 1] = result[d + 2] = 0;
                            result[d + 3] = buf[s];
                            break;
                        case FxDibFormat.Rgb8bpp:
                            result[d] = result[d + 1] = result[d + 2] = buf[s];
                            result[d + 3] = 255;
                            break;
                        default: // Bgr, Bgrx
                            result[d] = buf[s];
                            result[d + 1] = buf[s + 1];
                            result[d + 2] = buf[s + 2];
                            result[d + 3] = 255;
                            break;
                    }
                }
            }
            return result;
        }

#if !ENGINE_NO_GDI
        /// <summary>A 32 bpp ARGB System.Drawing bitmap with a copy of the pixels (the caller disposes it).</summary>
        public static Bitmap ToBitmap(this DibBitmap bitmap)
        {
            bool direct = bitmap.Format == FxDibFormat.Bgra;
            byte[] bgra = direct ? bitmap.GetBuffer() : bitmap.ToBgraBytes();
            int pitch = direct ? (int)bitmap.Pitch : bitmap.Width * 4;
            Bitmap result = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppArgb);
            BitmapData data = result.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int rowBytes = bitmap.Width * 4;
                for (int y = 0; y < bitmap.Height; y++)
                {
                    Marshal.Copy(bgra, y * pitch, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), rowBytes);
                }
            }
            finally
            {
                result.UnlockBits(data);
            }
            return result;
        }
#endif
    }
}
