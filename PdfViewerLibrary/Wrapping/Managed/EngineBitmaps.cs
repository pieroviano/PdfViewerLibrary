using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// Turns the engine output into <see cref="Bitmap" />s. The Windows engine returns GDI+ bitmaps itself. The
    /// engine of the GTK build (<c>net10.0</c>, no <c>System.Drawing</c>) returns <see cref="DibBitmap" /> and raw image
    /// data, which are converted here, once per render, into the bitmaps of <c>Gtk.Drawing</c>.
    /// </summary>
    internal static class EngineBitmaps
    {
#if GTK
        private static readonly object InitLock = new object();
        private static bool _initialized;

        /// <summary>
        /// Initializes GTK once per process, from a thread on which that works. Gtk.Drawing otherwise initializes it in the
        /// static constructor of <c>Image</c>, on whichever thread creates the first image. GDK on Windows needs a
        /// single-threaded apartment for that (<c>OleInitialize</c>): on the multithreaded main thread of a console application or on a
        /// pool thread the host dies with "OleInitialize failed". When the calling thread is not an STA thread, the
        /// initialization runs on a dedicated STA background thread that stays alive for the process; the exports only need
        /// pixbufs and Cairo surfaces, which any thread can use afterwards. Called by <see cref="PdfWrapperCreator" />.
        /// </summary>
        public static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            lock (InitLock)
            {
                if (_initialized)
                {
                    return;
                }

                if (Environment.OSVersion.Platform == PlatformID.Win32NT
                    && Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                {
                    Exception error = null;
                    var ready = new ManualResetEventSlim();
                    var thread = new Thread(() =>
                    {
                        try
                        {
                            global::System.Windows.Forms.Application.Init();
                        }
                        catch (Exception ex)
                        {
                            error = ex;
                        }
                        finally
                        {
                            ready.Set();
                        }

                        // The apartment lives as long as the thread.
                        Thread.Sleep(Timeout.Infinite);
                    })
                    { IsBackground = true, Name = "GTK initialization" };
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                    ready.Wait();
                    if (error != null)
                    {
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
                    }
                }
                else
                {
                    global::System.Windows.Forms.Application.Init();
                }

                _initialized = true;
            }
        }

        /// <summary>Renders the page (0-based) as a 32 bpp ARGB bitmap. The caller disposes it.</summary>
        public static Bitmap Render(PdfViewerLibrary.Engine.Core.PdfFile file, int pageIndex, PageRenderOptions options)
        {
            return ToBitmap(PageRenderer.Render(file, pageIndex, options));
        }

        /// <summary>The image at the index of the page's image list. The caller disposes it.</summary>
        public static Bitmap GetImage(PdfViewerLibrary.Engine.Export.PageImageList images, int index)
        {
            var raw = images.GetImageData(index);
            return raw == null ? null : ToBitmap(raw);
        }

        /// <summary>
        /// Copies the pixels of the engine bitmap (BGRA bytes, the layout of <c>Format32bppArgb</c>) into a bitmap. Gtk.Drawing
        /// copies them once into its Pixbuf and draws from a cached Cairo surface, so a page costs one conversion per render.
        /// </summary>
        public static Bitmap ToBitmap(DibBitmap dib)
        {
            var direct = dib.Format == FxDibFormat.Bgra;
            var bgra = direct ? dib.GetBuffer() : dib.ToBgraBytes();
            var stride = direct ? (int)dib.Pitch : dib.Width * 4;
            return FromPixels(dib.Width, dib.Height, stride, PixelFormat.Format32bppArgb, bgra);
        }

        /// <summary>The raw image as GDI+ lays it out: 8 bpp gray (indexed) or 24 bpp BGR.</summary>
        public static Bitmap ToBitmap(PdfViewerLibrary.Engine.Export.RawImageData raw)
        {
            if (raw.Format == PdfViewerLibrary.Engine.Export.RawImageFormat.Gray8)
            {
                // GDI+ rows are padded to a multiple of four bytes.
                var grayStride = (raw.Width + 3) & ~3;
                var gray = new byte[grayStride * raw.Height];
                for (var y = 0; y < raw.Height; y++)
                {
                    Buffer.BlockCopy(raw.Data, y * raw.Stride, gray, y * grayStride, raw.Width);
                }

                var grayBitmap = FromPixels(raw.Width, raw.Height, grayStride, PixelFormat.Format8bppIndexed, gray);
                var palette = grayBitmap.Palette;
                for (var i = 0; i < palette.Entries.Length && i < 256; i++)
                {
                    palette.Entries[i] = Color.FromArgb(i, i, i);
                }

                grayBitmap.Palette = palette;
                return grayBitmap;
            }

            var stride = (raw.Width * 3 + 3) & ~3;
            var bgr = new byte[stride * raw.Height];
            for (var y = 0; y < raw.Height; y++)
            {
                var s = y * raw.Stride;
                var d = y * stride;
                for (var x = 0; x < raw.Width; x++, s += 3, d += 3)
                {
                    bgr[d] = raw.Data[s + 2];
                    bgr[d + 1] = raw.Data[s + 1];
                    bgr[d + 2] = raw.Data[s];
                }
            }

            return FromPixels(raw.Width, raw.Height, stride, PixelFormat.Format24bppRgb, bgr);
        }

        private static Bitmap FromPixels(int width, int height, int stride, PixelFormat format, byte[] pixels)
        {
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                return new Bitmap(width, height, stride, format, handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }
        }
#else
        public static void EnsureInitialized()
        {
        }

        public static Bitmap Render(PdfViewerLibrary.Engine.Core.PdfFile file, int pageIndex, PageRenderOptions options)
        {
            return PageRenderer.RenderToBitmap(file, pageIndex, options);
        }

        public static Bitmap GetImage(PdfViewerLibrary.Engine.Export.PageImageList images, int index)
        {
            return images.GetImage(index);
        }
#endif
    }
}
