// Part of PdfViewerLibrary.Engine, the C# PDF engine. Replaces the worker plumbing of pdf.js (handler, idFactory,
// fontCache, globalImageCache, ...) around PartialEvaluator (src/core/evaluator.js, src/core/document.js; PDF.js
// commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0, Copyright Mozilla Foundation) with a per document
// object that owns the shared caches and the objects pdf.js sends to the main thread.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>The options of the evaluator that matter here (the others of pdf.js are browser options).</summary>
    public sealed class EvaluatorOptions
    {
        public EvaluatorOptions()
        {
            IgnoreErrors = true;
            CompileType3Masks = false;
        }

        /// <summary>
        /// pdf.js turns the image mask of a Type 3 glyph into a filled path (compileType3Glyph). The reference renderer draws
        /// such a mask as a bitmap scaled onto whole pixels, so the renderer keeps it as an image mask by default (false);
        /// true restores the pdf.js behaviour.
        /// </summary>
        public bool CompileType3Masks { get; set; }

        /// <summary>
        /// Recover from errors in a content stream, form, image, pattern or font (warn, skip it and go on) instead of
        /// throwing. The default is true, as in the pdf.js viewer API (stopAtErrors false).
        /// </summary>
        public bool IgnoreErrors { get; set; }
    }

    /// <summary>
    /// What pdf.js sends to the main thread besides the operator list: decoded images ("img_" objects, by object id),
    /// shading patterns ("pattern_" objects) and the loaded fonts (by loaded name). The operator lists refer to them by id.
    /// </summary>
    public sealed class EvaluatorObjects
    {
        public EvaluatorObjects()
        {
            Images = new Dictionary<string, ImageData>();
            Patterns = new Dictionary<string, ShadingIR>();
            Fonts = new Dictionary<string, TranslatedFont>();
        }

        /// <summary>The decoded images by object id; the value is null when the image could not be decoded.</summary>
        public Dictionary<string, ImageData> Images { get; private set; }

        /// <summary>The shading IRs by object id (the id in a shadingFill operation or a "Shading" pattern colour).</summary>
        public Dictionary<string, ShadingIR> Patterns { get; private set; }

        /// <summary>The fonts by loaded name (the name in setFont and in the "Font" entry of setGState).</summary>
        public Dictionary<string, TranslatedFont> Fonts { get; private set; }

        private static void RemoveKeysWithPrefix<T>(Dictionary<string, T> map, string prefix)
        {
            var keys = new List<string>();
            foreach (string key in map.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    keys.Add(key);
                }
            }
            foreach (string key in keys)
            {
                map.Remove(key);
            }
        }

        /// <summary>
        /// The page cleanup of pdf.js (PDFPageProxy.cleanup drops the page's objs): removes the images and shading
        /// patterns that only the operator list of the page refers to ("img_p{page}_n", "pattern_p{page}_n"). The images
        /// of the global image cache and of Type 3 fonts, which several pages share, and the fonts are kept.
        /// </summary>
        public void CleanupPage(int pageIndex)
        {
            string suffix = "_p" + pageIndex.ToString(CultureInfo.InvariantCulture) + "_";
            RemoveKeysWithPrefix(Images, "img" + suffix);
            RemoveKeysWithPrefix(Patterns, "pattern" + suffix);
        }

        /// <summary>Removes the page-local images and shading patterns of every page (see <see cref="CleanupPage"/>).</summary>
        public void Cleanup()
        {
            RemoveKeysWithPrefix(Images, "img_p");
            RemoveKeysWithPrefix(Patterns, "pattern_p");
        }
    }

    /// <summary>The shared state of the pages of one document: the font, colour space and image caches and the objects.</summary>
    public sealed class EvaluatorContext
    {
        private static readonly ConditionalWeakTable<Catalog, EvaluatorContext> Contexts =
            new ConditionalWeakTable<Catalog, EvaluatorContext>();

        private readonly Dictionary<int, int> _objCounters = new Dictionary<int, int>();

        public EvaluatorContext(IXRef xref, EvaluatorOptions options = null, string docId = "g_d0")
        {
            if (xref == null) throw new ArgumentNullException("xref");
            Xref = xref;
            Options = options ?? new EvaluatorOptions();
            DocId = docId;
            FontLoader = new FontLoader(xref, new FontLoaderOptions { IgnoreErrors = Options.IgnoreErrors }, null, docId);
            GlobalColorSpaceCache = new GlobalColorSpaceCache();
            GlobalImageCache = new GlobalImageCache();
            PdfFunctionFactory = new PdfFunctionFactory(xref);
            Objects = new EvaluatorObjects();
        }

        /// <summary>The context of a document (created on first use with the default options).</summary>
        public static EvaluatorContext For(Catalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            lock (Contexts)
            {
                EvaluatorContext context;
                if (!Contexts.TryGetValue(catalog, out context))
                {
                    context = new EvaluatorContext(catalog.Xref);
                    Contexts.Add(catalog, context);
                }
                return context;
            }
        }

        /// <summary>Replaces the context of a document (e.g. to change the options).</summary>
        public static void Set(Catalog catalog, EvaluatorContext context)
        {
            lock (Contexts)
            {
                Contexts.Remove(catalog);
                Contexts.Add(catalog, context);
            }
        }

        public IXRef Xref { get; private set; }
        public EvaluatorOptions Options { get; private set; }
        public string DocId { get; private set; }
        public FontLoader FontLoader { get; private set; }
        public GlobalColorSpaceCache GlobalColorSpaceCache { get; private set; }
        public GlobalImageCache GlobalImageCache { get; private set; }
        public PdfFunctionFactory PdfFunctionFactory { get; private set; }
        public EvaluatorObjects Objects { get; private set; }

        /// <summary>pdf.js _localIdFactory.createObjId: "p{pageIndex}_{n}".</summary>
        internal string CreateObjId(int pageIndex)
        {
            lock (_objCounters)
            {
                int n;
                _objCounters.TryGetValue(pageIndex, out n);
                _objCounters[pageIndex] = ++n;
                return "p" + pageIndex.ToString(CultureInfo.InvariantCulture) + "_" + n.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>The soft mask options of a form XObject drawn as a soft mask (pdf.js smaskOptions).</summary>
    public sealed class SoftMaskOptions
    {
        /// <summary>"Alpha" or "Luminosity".</summary>
        public string Subtype { get; set; }

        /// <summary>The backdrop colour as "#rrggbb" (from /BC converted through the group colour space), or null.</summary>
        public string Backdrop { get; set; }

        /// <summary>The raw /BC numbers while the group is being built.</summary>
        internal double[] BackdropComponents { get; set; }

        /// <summary>The /TR transfer function sampled for the 256 input values, or null.</summary>
        public byte[] TransferMap { get; set; }
    }

    /// <summary>The argument of beginGroup and endGroup (pdf.js groupOptions).</summary>
    public sealed class GroupOptions : IIsolationInfo
    {
        /// <summary>The form /Matrix, or null.</summary>
        public double[] Matrix { get; set; }

        /// <summary>The form /BBox (rounded to float), or null.</summary>
        public float[] BBox { get; set; }

        /// <summary>The soft mask the group is painted as, or null.</summary>
        public SoftMaskOptions SMask { get; set; }

        public bool Isolated { get; set; }
        public bool Knockout { get; set; }
        public bool NeedsIsolation { get; set; }
        public bool HasSoftMask { get; set; }

        /// <summary>The group colour space has one component: render the content in grayscale.</summary>
        public bool IsGray { get; set; }
    }

    /// <summary>The cached operations of an image (pdf.js cacheData of the image caches).</summary>
    internal sealed class CachedImageOps
    {
        public string ObjId;
        public int Fn;
        public object[] Args;
        public object OptionalContent;
        public bool HasMask;
    }
}
