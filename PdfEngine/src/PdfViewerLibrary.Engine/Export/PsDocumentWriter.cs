// Original code for PdfViewerLibrary.Engine, the C# PDF engine: writes pages of a PdfFile as a PostScript document (DSC 3.0)
// through PsOperatorListWalker and the CFX_PSRenderer port. The file structure follows what the replaced engine's PrintToFile
// writes (Adobe DSC header with Creator, Title, LanguageLevel, DocumentMedia, BoundingBox, Pages; one showpage per page,
// %%Trailer, %%EOF), observed as a black box; the drawing commands are those of PDFium's PostScript renderer.
//
// Differences from the replaced engine: each page sets its own paper size (the replaced one always wrote Letter), the pages
// carry %%Page comments, and a page that needs transparency, shadings or patterns is written as one image of the rendered
// page (150 dpi) instead of vector drawing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Stream = System.IO.Stream;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>The options of the PostScript export.</summary>
    public sealed class PsExportOptions
    {
        public PsExportOptions()
        {
            Level = PsRenderingLevel.Level2;
            FallbackDpi = 150;
        }

        /// <summary>The PostScript language level: Level2 (run length and JPEG images) or Level3 (Flate images).</summary>
        public PsRenderingLevel Level { get; set; }

        /// <summary>The resolution of the image that stands for a page the vector writer cannot express.</summary>
        public double FallbackDpi { get; set; }

        /// <summary>When true every page is written as an image (for tests and for troubleshooting).</summary>
        public bool ForceRaster { get; set; }

        /// <summary>The encoders; null uses <see cref="PsEncoderInterface.CreateDefault"/>.</summary>
        public PsEncoderInterface Encoders { get; set; }
    }

    /// <summary>What the export did for each page.</summary>
    public sealed class PsExportResult
    {
        public PsExportResult()
        {
            RasterPages = new List<int>();
            Errors = new List<string>();
        }

        public int PagesWritten { get; set; }

        /// <summary>The 1-based numbers of the pages written as an image, and why in <see cref="Errors"/>.</summary>
        public List<int> RasterPages { get; private set; }

        public List<string> Errors { get; private set; }
    }

    /// <summary>Writes a PostScript document.</summary>
    public static class PsDocumentWriter
    {
        /// <summary>
        /// Writes pages <paramref name="firstPage"/> to <paramref name="lastPage"/> (1-based, clamped to the document) to the stream.
        /// With no page in the range nothing is written and the result has no pages.
        /// </summary>
        public static PsExportResult Write(PdfFile file, Stream output, int firstPage, int lastPage, PsExportOptions options)
        {
            if (file == null) throw new ArgumentNullException("file");
            if (output == null) throw new ArgumentNullException("output");
            if (options == null) options = new PsExportOptions();
            PsExportResult result = new PsExportResult();
            int count = file.Catalog.NumPages;
            int first = Math.Max(1, firstPage);
            int last = Math.Min(count, lastPage);
            if (first > last) return result;

            PsEncoderInterface encoders = options.Encoders ?? PsEncoderInterface.CreateDefault();
            PsFontTracker tracker = new PsFontTracker();
            Dictionary<object, EnginePsFont> fontCache = new Dictionary<object, EnginePsFont>();
            DocumentInfo info = file.DocumentInfo;

            // The pages are rendered first: the header carries the bounding box over all of them.
            List<byte[]> pages = new List<byte[]>();
            List<double[]> sizes = new List<double[]>();
            double maxW = 0, maxH = 0;
            for (int number = first; number <= last; number++)
            {
                Page page = file.Catalog.GetPage(number - 1);
                double[] size;
                byte[] body = WritePage(page, number, options, encoders, tracker, fontCache, result, out size);
                pages.Add(body);
                sizes.Add(size);
                maxW = Math.Max(maxW, size[0]);
                maxH = Math.Max(maxH, size[1]);
                result.PagesWritten++;
            }

            StringBuilder header = new StringBuilder();
            string w0 = Round(sizes[0][0]), h0 = Round(sizes[0][1]);
            header.Append("%!PS-Adobe-3.0\n");
            header.Append("%%Creator: ").Append(Clean(info != null && !string.IsNullOrEmpty(info.Creator) ? info.Creator : "PdfViewerLibrary")).Append('\n');
            if (info != null && !string.IsNullOrEmpty(info.Title)) header.Append("%%Title: ").Append(Clean(info.Title)).Append('\n');
            header.Append("%%LanguageLevel: ").Append(options.Level == PsRenderingLevel.Level2 ? "2" : "3").Append('\n');
            header.Append("%%DocumentMedia: plain ").Append(w0).Append(' ').Append(h0).Append(" 0 () ()\n");
            header.Append("%%BoundingBox: 0 0 ").Append(Round(Math.Ceiling(maxW))).Append(' ').Append(Round(Math.Ceiling(maxH))).Append('\n');
            header.Append("%%Pages: ").Append(pages.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
            header.Append("%%EndComments\n");
            header.Append("%%BeginDefaults\n%%PageMedia: plain\n%%EndDefaults\n");
            header.Append("%%BeginProlog\n%%EndProlog\n");
            header.Append("%%BeginSetup\n%%EndSetup\n");
            Write(output, header.ToString());
            for (int i = 0; i < pages.Count; i++)
            {
                string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                StringBuilder pageHeader = new StringBuilder();
                pageHeader.Append("%%Page: ").Append(n).Append(' ').Append(n).Append('\n');
                pageHeader.Append("%%PageBoundingBox: 0 0 ").Append(Round(Math.Ceiling(sizes[i][0]))).Append(' ').Append(Round(Math.Ceiling(sizes[i][1]))).Append('\n');
                pageHeader.Append("%%BeginPageSetup\n");
                pageHeader.Append("/setpagedevice where { pop << /PageSize [").Append(Round(sizes[i][0])).Append(' ').Append(Round(sizes[i][1]))
                    .Append("] /ImagingBBox null >> setpagedevice } if\n");
                pageHeader.Append("%%EndPageSetup");
                Write(output, pageHeader.ToString());
                output.Write(pages[i], 0, pages[i].Length);
                Write(output, "showpage\n%%PageTrailer\n");
            }
            Write(output, "%%Trailer\n%%EOF\n");
            output.Flush();
            return result;
        }

        private static byte[] WritePage(Page page, int number, PsExportOptions options, PsEncoderInterface encoders,
            PsFontTracker tracker, Dictionary<object, EnginePsFont> fontCache, PsExportResult result, out double[] size)
        {
            double[] view = page.View;
            int rotate = page.Rotate;
            double x0 = view[0], y0 = view[1], x1 = view[2], y1 = view[3];
            double width = x1 - x0, height = y1 - y0;
            double[] baseMatrix;
            switch (rotate)
            {
                case 90:
                    baseMatrix = new[] { 0, -1.0, 1, 0, -y0, x1 };
                    break;
                case 180:
                    baseMatrix = new[] { -1.0, 0, 0, -1, x1, y1 };
                    break;
                case 270:
                    baseMatrix = new[] { 0, 1.0, -1, 0, y1, -x0 };
                    break;
                default:
                    baseMatrix = new[] { 1.0, 0, 0, 1, -x0, -y0 };
                    break;
            }
            if (rotate == 90 || rotate == 270)
            {
                double t = width;
                width = height;
                height = t;
            }
            double userUnit = page.UserUnit;
            if (userUnit > 0 && userUnit != 1)
            {
                baseMatrix = CanvasUtil.Mul(new[] { userUnit, 0, 0, userUnit, 0, 0 }, baseMatrix);
                width *= userUnit;
                height *= userUnit;
            }
            size = new[] { width, height };

            byte[] vector = null;
            string reason = null;
            if (!options.ForceRaster)
            {
                try
                {
                    vector = WriteVector(page, options, encoders, tracker, fontCache, baseMatrix, width, height, out reason);
                }
                catch (Exception ex)
                {
                    reason = ex.GetType().Name + ": " + ex.Message;
                }
                finally
                {
                    page.CleanupObjects();
                }
            }
            else
            {
                reason = "raster forced";
            }
            if (vector != null) return vector;

            result.RasterPages.Add(number);
            result.Errors.Add("page " + number + " written as an image: " + reason);
            return WriteRaster(page, options, encoders, tracker, width, height);
        }

        private static byte[] WriteVector(Page page, PsExportOptions options, PsEncoderInterface encoders, PsFontTracker tracker,
            Dictionary<object, EnginePsFont> fontCache, double[] baseMatrix, double width, double height, out string reason)
        {
            reason = null;
            OperatorList list = page.GetOperatorList();
            CanvasRenderServices services = PageRenderer.CreateServices(page);
            MemoryStream body = new MemoryStream();
            PsRenderer renderer = new PsRenderer(tracker, encoders);
            renderer.Init(body, options.Level, (int)Math.Ceiling(width), (int)Math.Ceiling(height));
            PsOperatorListWalker walker = new PsOperatorListWalker(renderer, services.Objects, services.OptionalContent, fontCache, baseMatrix);
            // The page clip: the paper.
            CfxPath paper = new CfxPath();
            paper.AppendRect(0, 0, (float)width, (float)height);
            renderer.SaveState();
            renderer.SetClipPathFill(paper, null, new CfxFillRenderOptions(CfxFillType.Winding));
            walker.Execute(list);
            if (walker.Unsupported)
            {
                reason = walker.UnsupportedReason;
                return null;
            }
            renderer.RestoreState(false);
            renderer.EndRendering();
            return body.ToArray();
        }

        private static byte[] WriteRaster(Page page, PsExportOptions options, PsEncoderInterface encoders, PsFontTracker tracker,
            double width, double height)
        {
            PageRenderOptions render = new PageRenderOptions();
            render.Dpi = options.FallbackDpi;
            DibBitmap bitmap = PageRenderer.Render(page, render, null);
            DibBitmap rgb = bitmap.ConvertTo(FxDibFormat.Bgr);
            MemoryStream body = new MemoryStream();
            PsRenderer renderer = new PsRenderer(tracker, encoders);
            renderer.Init(body, options.Level, (int)Math.Ceiling(width), (int)Math.Ceiling(height));
            FxDibResampleOptions resample = new FxDibResampleOptions();
            renderer.DrawDIBits(rgb, 0xFF000000, new CfxMatrix((float)width, 0, 0, (float)height, 0, 0), resample);
            renderer.EndRendering();
            return body.ToArray();
        }

        private static string Round(double v)
        {
            return Math.Round(v, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A comment value: printable ASCII on one line (a UTF-16 title is decoded first).</summary>
        private static string Clean(string value)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in value)
            {
                if (c >= 32 && c < 127) sb.Append(c);
                else if (c > 127 && c != 0xFFFD && c != 0xFEFF) sb.Append('?');
            }
            return sb.ToString().Trim();
        }

        private static void Write(Stream output, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            output.Write(bytes, 0, bytes.Length);
        }
    }
}
