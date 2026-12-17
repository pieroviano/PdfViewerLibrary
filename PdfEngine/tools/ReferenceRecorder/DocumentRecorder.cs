using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary;
using PdfViewerLibrary.Enums;

namespace ReferenceRecorder
{
    /// <summary>
    /// Records the output of today's engine for one document, through the public wrapper API only.
    /// </summary>
    /// <remarks>
    /// Renders use the wrapper's HDC path: <c>RenderDpi</c> and <c>Zoom</c> are set to the DPI (the engine treats
    /// zoom as DPI: zoom 150 gives 1275x1650 pixels for a Letter page), <c>CurrentPage</c> selects the page,
    /// <c>PageWidth</c>/<c>PageHeight</c> give the pixel size (swapped for /Rotate 90 and 270, which they ignore), and <c>RenderPage</c>/<c>DrawPageHdc</c> draw into the
    /// HDC of an off-screen white 32 bpp bitmap. <c>IPdfPage.GetBitmap</c> throws AccessViolationException and
    /// <c>LoadThumbnail</c> returns a blank bitmap, so neither is used.
    /// Anti-aliasing is the process-wide <c>IPdfParam.AntiAlias</c>/<c>VectorAntiAlias</c> pair.
    /// </remarks>
    internal static class DocumentRecorder
    {
        public const int MaxPages = 10;
        private const long MaxPixels = 36_000_000;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private static readonly (int Dpi, bool Aa)[] Renders = { (72, true), (150, true), (150, false) };

        private static string _dir;
        private static readonly List<string> Errors = new List<string>();
        private static int _pagesRecorded;
        private static ISet<string> _skip;
        private static string _fatal;

        public static int Run(string pdf, string dir, string password, ISet<string> skip)
        {
            _dir = dir;
            _skip = skip ?? new HashSet<string>();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "progress.txt"), string.Empty);
            var doc = new JObject { ["file"] = Path.GetFileName(pdf), ["hasPassword"] = password != null };
            var status = "ok";
            IPdfWrapper wrapper = null;
            try
            {
                Step("create");
                wrapper = new PdfWrapperCreator().GetPdfWrapper();
                if (wrapper == null) throw new InvalidOperationException("PdfWrapperCreator returned null");
                if (password != null)
                {
                    wrapper.UserPassword = password;
                    wrapper.OwnerPassword = password;
                }

                Step("load");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool loaded;
                try { loaded = wrapper.LoadPdf(pdf); }
                catch (Exception ex) { loaded = false; doc["loadError"] = ex.GetType().Name + ": " + ex.Message; }
                doc["loaded"] = loaded;
                doc["loadSeconds"] = Math.Round(sw.Elapsed.TotalSeconds, 3);
                if (!loaded)
                {
                    status = "failed";
                    Save("document.json", doc);
                    WriteStatus(status);
                    return 0;
                }

                var count = wrapper.PageCount;
                doc["pageCount"] = count;
                doc["pagesRecorded"] = Math.Min(count, MaxPages);
                Metadata(wrapper, doc);
                Safe("outline", () => doc["outline"] = Outline(wrapper.Outline, 0));
                var pages = new JArray();
                doc["pages"] = pages;
                for (var i = 1; i <= Math.Min(count, MaxPages); i++)
                {
                    var page = new JObject { ["index"] = i };
                    pages.Add(page);
                    var idx = i;
                    Safe("pageinfo " + i, () => PageInfo(wrapper, idx, page));
                    Safe("links " + i, () => page["links"] = Links(wrapper, idx));
                }

                Save("document.json", doc);

                Safe("export-text", () => ExportText(wrapper, count));

                for (var i = 1; i <= Math.Min(count, MaxPages); i++)
                {
                    var idx = i;
                    Safe("text " + i, () => PageText(wrapper, idx));
                    Safe("words " + i, () => PageWords(wrapper, idx));
                    foreach (var r in Renders)
                    {
                        var rr = r;
                        Safe("render " + i + " " + rr.Dpi + (rr.Aa ? " aa" : " noaa"), () => Render(wrapper, idx, rr.Dpi, rr.Aa));
                    }

                    _pagesRecorded = i;
                }

                if (Errors.Count > 0) status = "partial";
            }
            catch (Exception ex)
            {
                Errors.Add("fatal: " + ex);
                _fatal = ex.GetType().Name + ": " + ex.Message;
                status = "failed";
                doc["fatal"] = ex.ToString();
                Save("document.json", doc);
            }
            finally
            {
                try { wrapper?.Dispose(); } catch (Exception ex) { Errors.Add("dispose: " + ex.Message); }
            }

            WriteStatus(status);
            return 0;
        }

        private static void WriteStatus(string status)
        {
            var o = new JObject
            {
                ["status"] = status,
                ["pagesRecorded"] = _pagesRecorded,
                ["errors"] = new JArray(Errors),
                ["fatal"] = _fatal
            };
            Save("status.json", o);
        }

        private static void Step(string name)
        {
            File.AppendAllText(Path.Combine(_dir, "progress.txt"), name + Environment.NewLine);
        }

        // Native crashes surface as AccessViolationException; catch them so the other outputs are still written.
        [HandleProcessCorruptedStateExceptions]
        [SecurityCritical]
        private static void Safe(string step, Action action)
        {
            var dot = step.IndexOf('.');
            if (_skip.Contains(step) || (dot > 0 && _skip.Contains(step.Substring(0, dot) + ".*")))
            {
                Errors.Add(step + ": skipped, it crashed the process in an earlier attempt");
                return;
            }

            Step(step);
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Errors.Add(step + ": " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static void Save(string name, JToken token)
        {
            File.WriteAllText(Path.Combine(_dir, name), JsonText.Indented(token), Utf8);
        }

        private static string D(DateTime d)
        {
            return d == default(DateTime) ? null : d.ToString("s");
        }

        // One step per property: a native heap corruption kills the process, and the parent then reruns
        // the document with the offending step skipped.
        private static void Metadata(IPdfWrapper w, JObject doc)
        {
            var m = new JObject();
            doc["metadata"] = m;
            Safe("metadata.title", () => m["title"] = w.Title);
            Safe("metadata.author", () => m["author"] = w.Author);
            Safe("metadata.subject", () => m["subject"] = w.Subject);
            Safe("metadata.keywords", () => m["keywords"] = w.Keywords);
            Safe("metadata.creator", () => m["creator"] = w.Creator);
            Safe("metadata.producer", () => m["producer"] = w.Producer);
            Safe("metadata.creationDate", () => m["creationDate"] = D(w.CreationDate));
            Safe("metadata.lastModifiedDate", () => m["lastModifiedDate"] = D(w.LastModifiedDate));
        }

        private static void PageInfo(IPdfWrapper w, int i, JObject page)
        {
            var p = w.Pages[i];
            // Raw Width/Height are in 1/10 mm (a Letter page is 2159 x 2794).
            page["rawWidth"] = p.Width;
            page["rawHeight"] = p.Height;
            page["widthPoints"] = Math.Round(p.Width / 10.0 / 25.4 * 72, 2);
            page["heightPoints"] = Math.Round(p.Height / 10.0 / 25.4 * 72, 2);
            page["rotation"] = p.Rotation;
            page["isoName"] = p.IsoaName;
            page["imagesCount"] = p.ImagesCount;
        }

        private static JObject Rect(Rectangle r)
        {
            return new JObject { ["x"] = r.X, ["y"] = r.Y, ["width"] = r.Width, ["height"] = r.Height };
        }

        private static JObject Dest(ILinkDest d)
        {
            if (d == null) return null;
            return new JObject
            {
                ["page"] = d.Page,
                ["changeLeft"] = d.ChangeLeft,
                ["changeTop"] = d.ChangeTop,
                ["changeZoom"] = d.ChangeZoom,
                ["left"] = d.Left,
                ["top"] = d.Top,
                ["right"] = d.Right,
                ["bottom"] = d.Bottom,
                ["zoom"] = d.Zoom
            };
        }

        private static T Try<T>(Func<T> f)
        {
            try { return f(); } catch (Exception) { return default(T); }
        }

        private static JArray Outline(IList<IOutlineItem> items, int depth)
        {
            var arr = new JArray();
            if (items == null || depth > 20) return arr;
            foreach (var it in items)
            {
                var o = new JObject
                {
                    ["title"] = it.Title,
                    ["kidsCount"] = it.KidsCount,
                    ["kind"] = Try(() => it.GetKind().ToString()),
                    ["destination"] = Try(() => Dest(it.Destination))
                };
                var kids = it.Children;
                o["children"] = Outline(kids, depth + 1);
                arr.Add(o);
            }

            return arr;
        }

        private static JArray Links(IPdfWrapper w, int page)
        {
            var arr = new JArray();
            var links = w.GetLinks(page);
            if (links == null) return arr;
            foreach (var l in links)
            {
                var o = new JObject { ["bounds"] = Rect(l.Bounds) };
                var a = l.Action;
                if (a != null)
                {
                    o["kind"] = a.Kind.ToString();
                    if (a is IPageLinkUri u) o["url"] = u.Url;
                    if (a is IPageLinkGoTo g)
                    {
                        o["destinationName"] = g.DestinationName;
                        o["destination"] = Try(() => Dest(g.Destination));
                    }
                }

                arr.Add(o);
            }

            return arr;
        }

        private static void ExportText(IPdfWrapper w, int count)
        {
            var path = Path.Combine(_dir, "export-text.txt");
            var rc = w.ExportText(path, 1, count, false, false);
            Step("export-text rc=" + rc);
            var path2 = Path.Combine(_dir, "export-text-physlayout.txt");
            w.ExportText(path2, 1, count, true, false);
        }

        private static void PageText(IPdfWrapper w, int i)
        {
            File.WriteAllText(Path.Combine(_dir, "page-" + i.ToString("000") + ".txt"), w.Pages[i].Text ?? string.Empty, Utf8);
        }

        private static void PageWords(IPdfWrapper w, int i)
        {
            var arr = new JArray();
            foreach (var word in w.Pages[i].WordList)
            {
                var c = word.ForeColor;
                arr.Add(new JObject
                {
                    ["text"] = word.Word,
                    ["bounds"] = Rect(word.Bounds),
                    ["fontName"] = word.FontName,
                    ["fontSize"] = word.FontSize,
                    ["color"] = string.Format("#{0:x2}{1:x2}{2:x2}", c.R, c.G, c.B),
                    ["length"] = word.Length
                });
            }

            Save("words-" + i.ToString("000") + ".json", arr);
        }

        private static void Render(IPdfWrapper w, int page, int dpi, bool aa)
        {
            IPdfParam param = new PdfViewerLibrary.Wrapping.x64.PdfParam(); // x64 host; the setters are process-wide statics
            param.AntiAlias = aa;
            param.VectorAntiAlias = aa;
            w.RenderDpi = dpi;
            w.Zoom = dpi;
            w.CurrentPage = page;
            var width = w.PageWidth;
            var height = w.PageHeight;
            // PageWidth/PageHeight ignore /Rotate; the engine draws the rotated page, so swap for 90/270.
            var rot = ((w.Pages[page].Rotation % 360) + 360) % 360;
            if (rot == 90 || rot == 270)
            {
                var t = width; width = height; height = t;
            }

            if (width <= 0 || height <= 0 || (long)width * height > MaxPixels)
                throw new InvalidOperationException("unsupported render size " + width + "x" + height);
            using (var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                w.ClientBounds = new Rectangle(0, 0, width, height);
                var hdc = g.GetHdc();
                try
                {
                    var ok = w.RenderPage(hdc, true, false);
                    var ok2 = w.DrawPageHdc(hdc);
                    if (!ok && !ok2) throw new InvalidOperationException("RenderPage and DrawPageHdc returned false");
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }

                var name = string.Format("render-{0:000}-{1}-{2}.png", page, dpi, aa ? "aa" : "noaa");
                bmp.Save(Path.Combine(_dir, name), ImageFormat.Png);
            }
        }
    }
}
