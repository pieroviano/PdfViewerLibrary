// Ported from pdf.js src/core/evaluator.js (PartialEvaluator: getOperatorList and its helpers buildFormXObject,
// buildPaintImageXObject, handleSMask, handleTransferFunction, handleTilingType, handleSetFont, handleText, setGState,
// buildPath, parseShading, handleColorN, hasBlendModes, normalizeBlendMode) and src/core/evaluator_utils.js
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the worker plumbing (handler, task, abort and time slicing, streaming to the renderer, operatorList.ready),
// the system font substitution and the font face paths (buildFontPaths: glyph outlines are drawn through the font
// renderer), the decoded image hand over of the browser (setDecodedImage, CopyLocalImage, ImageBitmap, ImageResizer),
// the binary pattern compilation of Type 3 fonts (compilePatternInfo), and annotation appearance streams.
// Adapted: everything is synchronous. Decoded images, shading IRs and fonts that pdf.js sends to the main thread are
// stored in EvaluatorObjects. Operator arguments follow the conventions in OperatorList.cs: numbers are boxed double,
// names are strings, a setDash is { double[] dashArray, double phase }, a setFont is { string loadedName, double size },
// setTextMatrix is { float[6] }, colours are "#rrggbb" strings, showText is { object[] of Glyph and double }, a tiling
// pattern colour is { TilingPatternIR }, a shading pattern colour is { "Shading", string patternId, double[] matrix or null },
// paintFormXObjectBegin is { float[] matrix or null, float[] bbox or null }, beginGroup/endGroup are { GroupOptions },
// beginMarkedContentProps is { "OC", OptionalContentProps or null } or { string tag, object mcid }, beginMarkedContent is
// { string tag }, paintImageMaskXObject is { ImageMaskData } and paintInlineImageXObject is { ImageData }.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal sealed class LocalGStateCache
    {
        private readonly Dictionary<string, List<object>> _byName = new Dictionary<string, List<object>>();
        private readonly Dictionary<string, List<object>> _byRef = new Dictionary<string, List<object>>();
        private readonly Dictionary<string, string> _nameRefMap = new Dictionary<string, string>();

        public List<object> GetByName(string name)
        {
            string r;
            List<object> data;
            if (name != null && _nameRefMap.TryGetValue(name, out r) && _byRef.TryGetValue(r, out data)) return data;
            return name != null && _byName.TryGetValue(name, out data) ? data : null;
        }

        public void Set(string name, string objId, List<object> data)
        {
            if (name == null) throw new ArgumentException("LocalGStateCache.set - expected \"name\" argument.");
            if (objId != null)
            {
                if (_byRef.ContainsKey(objId)) return;
                _nameRefMap[name] = objId;
                _byRef[objId] = data;
                return;
            }
            if (_byName.ContainsKey(name)) return;
            _byName[name] = data;
        }
    }

    internal sealed class TilingPatternCacheEntry
    {
        public OperatorList OperatorListIR;
        public bool NeedsIsolation;
        public Dict Dict;
    }

    internal sealed class ShadingCacheEntry
    {
        public FunctionBasedShading Parsed;
        public readonly Dictionary<string, string> Ids = new Dictionary<string, string>();
    }

    internal sealed class ReferenceComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceComparer Instance = new ReferenceComparer();

        bool IEqualityComparer<object>.Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }

    /// <summary>The content stream evaluator: turns content streams into operator lists and text content.</summary>
    public sealed partial class PartialEvaluator
    {
        private const int PatternTypeTiling = 1;
        private const int PatternTypeShading = 2;

        private readonly EvaluatorContext _context;
        private readonly int _pageIndex;
        private readonly bool _ignoreErrors;
        private BaseRegionalCache _regionalImageCache = new BaseRegionalCache();

        // Set while evaluating the CharProcs of a Type 3 font (pdf.js type3FontRefs).
        private RefSet _type3FontRefs;

        public PartialEvaluator(EvaluatorContext context, int pageIndex)
            : this(context, pageIndex, context.Options.IgnoreErrors)
        {
        }

        private PartialEvaluator(EvaluatorContext context, int pageIndex, bool ignoreErrors)
        {
            if (context == null) throw new ArgumentNullException("context");
            _context = context;
            _pageIndex = pageIndex;
            _ignoreErrors = ignoreErrors;
        }

        public EvaluatorContext Context
        {
            get { return _context; }
        }

        private IXRef Xref
        {
            get { return _context.Xref; }
        }

        private bool ParsingType3Font
        {
            get { return _type3FontRefs != null; }
        }


        private sealed class BaseRegionalCache : BaseLocalCache<CachedImageOps>
        {
            public BaseRegionalCache()
                : base(true)
            {
            }

            public void Set(Ref r, CachedImageOps data)
            {
                if (r == null) throw new ArgumentException("RegionalImageCache.set - expected \"ref\" argument.");
                if (RefCache.Has(r)) return;
                RefCache.Put(r, data);
            }
        }

        private static bool Truthy(object o)
        {
            if (o == null) return false;
            if (o is bool) return (bool)o;
            if (o is string) return ((string)o).Length > 0;
            if (PdfNumber.IsNumber(o))
            {
                double d = PdfNumber.ToDouble(o);
                return d != 0 && !double.IsNaN(d);
            }
            return true;
        }

        private static double Num(object o)
        {
            return PdfNumber.IsNumber(o) ? PdfNumber.ToDouble(o) : double.NaN;
        }

        private static Ref RefOf(string objId)
        {
            return objId == null ? null : Ref.FromString(objId);
        }

        // Convert PDF blend mode names to HTML5 blend mode names.
        internal static string NormalizeBlendMode(object value, bool parsingArray = false)
        {
            var array = value as List<object>;
            if (array != null)
            {
                // Use the first *supported* BM value in the Array (fixes issue11279.pdf).
                foreach (object val in array)
                {
                    string maybeBM = NormalizeBlendMode(val, true);
                    if (maybeBM != null)
                    {
                        return maybeBM;
                    }
                }
                PdfLog.Warn("Unsupported blend mode Array.");
                return "source-over";
            }

            var name = value as Name;
            if (name != null)
            {
                switch (name.Value)
                {
                    case "Normal":
                    case "Compatible":
                        return "source-over";
                    case "Multiply":
                        return "multiply";
                    case "Screen":
                        return "screen";
                    case "Overlay":
                        return "overlay";
                    case "Darken":
                        return "darken";
                    case "Lighten":
                        return "lighten";
                    case "ColorDodge":
                        return "color-dodge";
                    case "ColorBurn":
                        return "color-burn";
                    case "HardLight":
                        return "hard-light";
                    case "SoftLight":
                        return "soft-light";
                    case "Difference":
                        return "difference";
                    case "Exclusion":
                        return "exclusion";
                    case "Hue":
                        return "hue";
                    case "Saturation":
                        return "saturation";
                    case "Color":
                        return "color";
                    case "Luminosity":
                        return "luminosity";
                }
                PdfLog.Warn("Unsupported blend mode: " + name.Value);
            }
            return parsingArray ? null : "source-over";
        }

        private static void AddCachedImageOps(OperatorList opList, CachedImageOps cached)
        {
            if (cached.ObjId != null)
            {
                opList.AddDependency(cached.ObjId);
            }
            opList.AddImageOps(cached.Fn, cached.Args, cached.OptionalContent, cached.HasMask);
        }

        /// <summary>
        /// pdf.js hasBlendModes: whether the resources (and the XObjects they use) set a blend mode other than Normal.
        /// </summary>
        public bool HasBlendModes(Dict resources, RefSet nonBlendModesSet = null)
        {
            if (resources == null)
            {
                return false;
            }
            if (nonBlendModesSet == null)
            {
                nonBlendModesSet = new RefSet();
            }
            if (resources.ObjId != null && nonBlendModesSet.Has(resources.ObjId))
            {
                return false;
            }

            var processed = new RefSet(nonBlendModesSet);
            if (resources.ObjId != null)
            {
                processed.Put(resources.ObjId);
            }

            var nodes = new Queue<Dict>();
            nodes.Enqueue(resources);
            IXRef xref = Xref;
            while (nodes.Count > 0)
            {
                Dict node = nodes.Dequeue();
                // First check the current resources for blend modes.
                var graphicStates = node.Get("ExtGState") as Dict;
                if (graphicStates != null)
                {
                    foreach (object rawState in graphicStates.GetRawValues())
                    {
                        object graphicState = rawState;
                        var stateRef = graphicState as Ref;
                        if (stateRef != null)
                        {
                            if (processed.Has(stateRef))
                            {
                                continue; // The ExtGState has already been processed.
                            }
                            try
                            {
                                graphicState = xref.Fetch(stateRef);
                            }
                            catch (Exception ex)
                            {
                                // Avoid parsing a corrupt ExtGState more than once.
                                processed.Put(stateRef);
                                PdfLog.Information("hasBlendModes - ignoring ExtGState: \"" + ex.Message + "\".");
                                continue;
                            }
                        }
                        var stateDict = graphicState as Dict;
                        if (stateDict == null)
                        {
                            continue;
                        }
                        if (stateDict.ObjId != null)
                        {
                            processed.Put(stateDict.ObjId);
                        }

                        object bm = stateDict.Get("BM");
                        var bmName = bm as Name;
                        if (bmName != null)
                        {
                            if (bmName.Value != "Normal")
                            {
                                return true;
                            }
                            continue;
                        }
                        var bmArray = bm as List<object>;
                        if (bmArray != null)
                        {
                            foreach (object element in bmArray)
                            {
                                var elementName = element as Name;
                                if (elementName != null && elementName.Value != "Normal")
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
                // Descend into the XObjects to look for more resources and blend modes.
                var xObjects = node.Get("XObject") as Dict;
                if (xObjects == null)
                {
                    continue;
                }
                foreach (object rawXObject in xObjects.GetRawValues())
                {
                    object xObject = rawXObject;
                    var xRef = xObject as Ref;
                    if (xRef != null)
                    {
                        if (processed.Has(xRef))
                        {
                            // The XObject has already been processed, and by avoiding a redundant fetch we can
                            // significantly reduce the load time for badly generated PDF files (issue6961.pdf).
                            continue;
                        }
                        try
                        {
                            xObject = xref.Fetch(xRef);
                        }
                        catch (Exception ex)
                        {
                            // Avoid parsing a corrupt XObject more than once.
                            processed.Put(xRef);
                            PdfLog.Information("hasBlendModes - ignoring XObject: \"" + ex.Message + "\".");
                            continue;
                        }
                    }
                    var xStream = xObject as BaseStream;
                    if (xStream == null)
                    {
                        continue;
                    }
                    if (xStream.Dict.ObjId != null)
                    {
                        processed.Put(xStream.Dict.ObjId);
                    }
                    var xResources = xStream.Dict.Get("Resources") as Dict;
                    if (xResources == null)
                    {
                        continue;
                    }
                    // Checking objId to detect an infinite loop.
                    if (xResources.ObjId != null && processed.Has(xResources.ObjId))
                    {
                        continue;
                    }

                    nodes.Enqueue(xResources);
                    if (xResources.ObjId != null)
                    {
                        processed.Put(xResources.ObjId);
                    }
                }
            }

            // When no blend modes exist, there's no need re-fetch/re-parse any of the processed Refs again for
            // subsequent pages.
            foreach (string r in processed)
            {
                nonBlendModesSet.Put(r);
            }
            return false;
        }

        private ColorSpace GetColorSpace(object cs, Dict resources, LocalColorSpaceCache localColorSpaceCache)
        {
            return ColorSpaceUtils.Parse(cs, Xref, resources, _context.PdfFunctionFactory, _context.GlobalColorSpaceCache,
                localColorSpaceCache);
        }

        // pdf.js _handleColorSpace: with ignoreErrors a colour space that fails to parse is replaced by null.
        private ColorSpace TryGetColorSpace(object cs, Dict resources, LocalColorSpaceCache localColorSpaceCache)
        {
            try
            {
                return GetColorSpace(cs, resources, localColorSpaceCache);
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (_ignoreErrors)
                {
                    PdfLog.Warn("_handleColorSpace - ignoring ColorSpace: \"" + ex.Message + "\".");
                    return null;
                }
                throw;
            }
        }

        private string CreateObjId()
        {
            return _context.CreateObjId(_pageIndex);
        }
    }
}
