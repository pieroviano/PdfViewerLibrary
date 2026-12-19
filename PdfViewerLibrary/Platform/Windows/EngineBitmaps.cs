using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Rendering;

namespace PdfViewerLibrary.Platform
{
    /// <summary>
    /// Turns the engine output into <see cref="Bitmap" />s. The Windows engine returns GDI+ bitmaps itself. The GTK build
    /// compiles <c>PdfViewerLibrary.Gtk/Platform/Gtk/EngineBitmaps.cs</c> instead, with the same surface.
    /// </summary>
    internal static class EngineBitmaps
    {
        private static readonly System.Lazy<ImageCodecInfo> JpegCodec = new System.Lazy<ImageCodecInfo>(
            () => ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid));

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

        /// <summary>JPEG data of the page (0-based), encoded by GDI+ with the given quality (0 to 100).</summary>
        public static byte[] RenderJpeg(PdfViewerLibrary.Engine.Core.PdfFile file, int pageIndex, double dpi, int quality)
        {
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = true, DrawAnnotations = true, Intent = RenderingIntent.Display };
            using (var bitmap = PageRenderer.RenderToBitmap(file, pageIndex, options))
            using (var parameters = new EncoderParameters(1))
            using (var stream = new MemoryStream())
            {
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)System.Math.Max(0, System.Math.Min(100, quality)));
                bitmap.Save(stream, JpegCodec.Value, parameters);
                return stream.ToArray();
            }
        }
    }
}
