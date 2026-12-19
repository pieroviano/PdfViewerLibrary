// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the public entry point that renders a page of a
// PdfFile (evaluator -> operator list -> CanvasGraphics on the AGG driver) with the real shading, soft mask and optional
// content implementations.
using System;
using System.Collections.Generic;
using System.Drawing;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>The objects of the evaluator (images, shading IRs, fonts) as the render object store of the canvas.</summary>
    public sealed class EvaluatorObjectStore : IRenderObjectStore
    {
        private readonly EvaluatorObjects _objects;
        private readonly Dictionary<TranslatedFont, object> _fonts = new Dictionary<TranslatedFont, object>();

        public EvaluatorObjectStore(EvaluatorObjects objects)
        {
            if (objects == null) throw new ArgumentNullException("objects");
            _objects = objects;
        }

        public object Get(string id)
        {
            if (id == null) return null;
            Fonts.TranslatedFont font;
            if (_objects.Fonts.TryGetValue(id, out font)) return ConvertFont(font);
            Images.ImageData image;
            if (_objects.Images.TryGetValue(id, out image)) return image;
            ShadingIR shading;
            if (_objects.Patterns.TryGetValue(id, out shading)) return shading;
            return null;
        }

        private object ConvertFont(TranslatedFont translated)
        {
            if (translated == null || translated.Font == null) return null;
            Fonts.Font font = translated.Font as Fonts.Font;
            if (font != null && !font.IsType3Font) return font;
            Type3FontData data = translated.Type3Data;
            if (data == null) return null;
            object cached;
            if (_fonts.TryGetValue(translated, out cached)) return cached;
            Type3RenderFont result = new Type3RenderFont();
            if (data.FontMatrix != null) result.FontMatrix = data.FontMatrix;
            if (data.CharProcOperatorList != null)
            {
                foreach (KeyValuePair<string, OperatorList> pair in data.CharProcOperatorList)
                {
                    result.CharProcOperatorLists[pair.Key] = pair.Value;
                }
                _fonts[translated] = result;
            }
            return result;
        }
    }

    /// <summary>Optional content visibility from the /OCProperties /D configuration of the catalog.</summary>
    public sealed class DocumentOptionalContent : IOptionalContentVisibility
    {
        private readonly HashSet<string> _on = new HashSet<string>();
        private readonly HashSet<string> _off = new HashSet<string>();
        private readonly bool _baseOff;

        public DocumentOptionalContent(Catalog catalog)
        {
            Dict props = catalog != null ? catalog.CatalogDict.Get("OCProperties") as Dict : null;
            Dict config = props != null ? props.Get("D") as Dict : null;
            if (config == null) return;
            Name baseState = config.Get("BaseState") as Name;
            _baseOff = baseState != null && baseState.Value == "OFF";
            Fill(config.Get("ON") as List<object>, _on);
            Fill(config.Get("OFF") as List<object>, _off);
        }

        private static void Fill(List<object> list, HashSet<string> set)
        {
            if (list == null) return;
            foreach (object o in list)
            {
                if (o is Ref) set.Add(o.ToString());
            }
        }

        private bool GroupVisible(string id)
        {
            if (id == null) return true;
            if (_baseOff) return _on.Contains(id);
            return !_off.Contains(id);
        }

        public bool IsVisible(object properties)
        {
            OptionalContentProps p = properties as OptionalContentProps;
            if (p == null) return true;
            if (p.Type == "OCG") return GroupVisible(p.Id);
            if (p.Expression != null) return Evaluate(p.Expression, 0);
            if (p.Ids != null && p.Ids.Count > 0)
            {
                int on = 0;
                foreach (string id in p.Ids) if (GroupVisible(id)) on++;
                int count = p.Ids.Count;
                switch (p.Policy)
                {
                    case "AllOn": return on == count;
                    case "AnyOff": return on < count;
                    case "AllOff": return on == 0;
                    default: return on > 0;
                }
            }
            if (p.Id != null) return GroupVisible(p.Id);
            return true;
        }

        private bool Evaluate(List<object> expression, int depth)
        {
            if (expression.Count < 2 || depth > 10) return true;
            string op = expression[0] as string;
            bool? result = null;
            for (int i = 1; i < expression.Count; i++)
            {
                object item = expression[i];
                bool v;
                List<object> nested = item as List<object>;
                if (nested != null) v = Evaluate(nested, depth + 1);
                else v = GroupVisible(item as string);
                if (op == "Not") return !v;
                if (op == "And") result = (result ?? true) && v;
                else result = (result ?? false) || v;
            }
            return result ?? true;
        }
    }

    /// <summary>Renders the pages of a <see cref="PdfFile"/>.</summary>
    public static class PageRenderer
    {
        /// <summary>The services of a render of a page of this document: real painters, objects and optional content.</summary>
        internal static CanvasRenderServices CreateServices(Page page)
        {
            CanvasRenderServices services = new CanvasRenderServices();
            services.Objects = new EvaluatorObjectStore(page.Objects);
            services.ShadingPainter = new ShadingPainter();
            services.SoftMaskCompositor = new SoftMaskCompositor();
            services.OptionalContent = new DocumentOptionalContent(page.Catalog);
            return services;
        }

        /// <summary>Renders the page (0-based) to a BGRA bitmap of round(width * dpi / 72) by round(height * dpi / 72) pixels.</summary>
        public static DibBitmap Render(PdfFile file, int pageIndex, PageRenderOptions options)
        {
            return Render(file, pageIndex, options, null);
        }

        /// <param name="errors">Receives the messages of the operators that failed (the render goes on); may be null.</param>
        public static DibBitmap Render(PdfFile file, int pageIndex, PageRenderOptions options, IList<string> errors)
        {
            if (file == null) throw new ArgumentNullException("file");
            Page page = file.Catalog.GetPage(pageIndex);
            return Render(page, options, errors);
        }

        public static DibBitmap Render(Page page, PageRenderOptions options, IList<string> errors)
        {
            if (page == null) throw new ArgumentNullException("page");
            if (options == null) options = new PageRenderOptions();
            CanvasRenderServices services = CreateServices(page);
            services.TextOffsetX = options.TextOffsetX;
            services.TextOffsetY = options.TextOffsetY;
            services.TextOffsetXNoAa = options.TextOffsetXNoAa;
            services.TextSnapBaseline = options.TextSnapBaseline;
            services.GlyphHinting = options.GlyphHinting;
            try
            {
                OperatorList list = page.GetOperatorList(options.Intent, options.DrawAnnotations);
                DibBitmap bitmap = OperatorListRenderer.Render(list, page, options, services);
                if (errors != null)
                {
                    foreach (string e in services.Errors) errors.Add(e);
                }
                return bitmap;
            }
            finally
            {
                page.CleanupObjects();
            }
        }

#if !ENGINE_NO_GDI
        /// <summary>As <see cref="Render(PdfFile,int,PageRenderOptions)"/>, as a 32 bpp ARGB System.Drawing bitmap (the caller disposes it).</summary>
        public static Bitmap RenderToBitmap(PdfFile file, int pageIndex, PageRenderOptions options)
        {
            return OperatorListRenderer.ToBitmap(Render(file, pageIndex, options, null));
        }
#endif

        /// <summary>The size in pixels of the render of a page.</summary>
        public static Size GetPixelSize(Page page, PageRenderOptions options)
        {
            if (options == null) options = new PageRenderOptions();
            PageViewport v = PageViewport.Create(page.View, page.Rotate, page.UserUnit, options);
            return new Size(v.PixelWidth, v.PixelHeight);
        }
    }
}
