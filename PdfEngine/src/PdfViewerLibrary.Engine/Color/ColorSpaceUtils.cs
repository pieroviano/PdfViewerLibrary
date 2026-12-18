// Ported from pdf.js src/core/colorspace_utils.js (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
//
// Left out: the ICC profile engine (pdf.js's wasm/qcms based IccColorSpace and the wasm CMYK profile of getCmyk).
// pdf.js takes the same path when the engine is unavailable: an ICCBased space becomes its /Alternate colour
// space when that has the right number of components, otherwise DeviceGray / DeviceRGB / DeviceCMYK by /N.
// Also left out: the async API (parsing is synchronous).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    public static class ColorSpaceUtils
    {
        private static readonly DeviceGrayCS GrayCS = new DeviceGrayCS();
        private static readonly DeviceRgbCS RgbCS = new DeviceRgbCS();
        private static readonly DeviceRgbaCS RgbaCS = new DeviceRgbaCS();
        private static readonly DeviceCmykCS CmykCS = new DeviceCmykCS();

        public static ColorSpace Gray { get { return GrayCS; } }
        public static ColorSpace Rgb { get { return RgbCS; } }
        public static ColorSpace Rgba { get { return RgbaCS; } }
        public static ColorSpace DeviceCmyk { get { return CmykCS; } }

        /// <summary>DeviceCMYK (pdf.js <c>getCmyk</c> without the ICC profile based variant).</summary>
        public static ColorSpace GetCmyk(IXRef xref)
        {
            return CmykCS;
        }

        private sealed class ParseOptions
        {
            public IXRef Xref;
            public Dict Resources;
            public PdfFunctionFactory PdfFunctionFactory;
            public GlobalColorSpaceCache GlobalColorSpaceCache;
            public HashSet<string> SeenObjId;
        }

        /// <summary>
        /// Parses a colour space object: a name, a reference, or an array. Spaces are cached by reference (globally, for
        /// the document) and by name or reference (locally, for the resource scope).
        /// </summary>
        /// <param name="cs">The colour space object (name, array, or reference to one).</param>
        /// <param name="resources">The resources dictionary used to resolve names such as /Cs1, or null.</param>
        public static ColorSpace Parse(object cs, IXRef xref, Dict resources, PdfFunctionFactory pdfFunctionFactory,
            GlobalColorSpaceCache globalColorSpaceCache, LocalColorSpaceCache localColorSpaceCache)
        {
            if (globalColorSpaceCache == null) throw new ArgumentNullException("globalColorSpaceCache");
            if (localColorSpaceCache == null) throw new ArgumentNullException("localColorSpaceCache");
            var options = new ParseOptions
            {
                Xref = xref,
                Resources = resources,
                PdfFunctionFactory = pdfFunctionFactory,
                GlobalColorSpaceCache = globalColorSpaceCache,
                SeenObjId = new HashSet<string>()
            };
            string csName = null;
            Ref csRef = null;

            // Check if the colour space is cached first, to avoid re-parsing it.
            if (cs is Ref)
            {
                csRef = (Ref)cs;

                ColorSpace cachedCS = globalColorSpaceCache.GetByRef(csRef) ?? localColorSpaceCache.GetByRef(csRef);
                if (cachedCS != null) return cachedCS;
                cs = xref.Fetch(csRef);
            }
            var nameCs = cs as Name;
            if (nameCs != null)
            {
                csName = nameCs.Value;

                ColorSpace cachedCS = localColorSpaceCache.GetByName(csName);
                if (cachedCS != null) return cachedCS;
            }

            ColorSpace parsed = csRef != null ? ParseAndCacheGlobally(cs, csRef, options) : ParseCore(cs, options);
            // Attempt to cache the parsed colour space by name and/or reference.
            if (!string.IsNullOrEmpty(csName) || csRef != null)
            {
                localColorSpaceCache.Set(string.IsNullOrEmpty(csName) ? null : csName, csRef, parsed);
            }
            return parsed;
        }

        private static ColorSpace ParseAndCacheGlobally(object cs, Ref csRef, ParseOptions options)
        {
            ColorSpace parsedCS = ParseCore(cs, options);
            options.GlobalColorSpaceCache.Set(null, csRef, parsedCS);
            return parsedCS;
        }

        // Only invoked from ParseCore, when parsing "sub" colour spaces.
        private static ColorSpace SubParse(object cs, ParseOptions options)
        {
            var r = cs as Ref;
            if (r == null) return ParseCore(cs, options);
            return options.GlobalColorSpaceCache.GetByRef(r) ?? ParseAndCacheGlobally(r, r, options);
        }

        private static object Item(List<object> list, int i)
        {
            return i < list.Count ? list[i] : null;
        }

        // The numeric value of an entry, or null when it is not a number.
        private static double[] ToDoubles(object arr)
        {
            var list = arr as List<object>;
            if (list == null) return null;
            var result = new double[list.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = PdfNumber.IsNumber(list[i]) ? PdfNumber.ToDouble(list[i]) : double.NaN;
            }
            return result;
        }

        private static ColorSpace ParseCore(object cs, ParseOptions options)
        {
            IXRef xref = options.Xref;
            Dict resources = options.Resources;

            string objId = null;
            if (cs is Ref)
            {
                objId = cs.ToString();
            }
            else if (cs is Dict)
            {
                objId = ((Dict)cs).ObjId;
            }
            else if (cs is Name)
            {
                // Since the name can be "anything", ensure that it cannot match the string-format of a reference.
                objId = "name_" + ((Name)cs).Value;
            }
            if (objId != null)
            {
                if (options.SeenObjId.Contains(objId)) throw new FormatError("Circular color space: " + objId);
                options.SeenObjId.Add(objId);
            }

            cs = xref.FetchIfRef(cs);
            var csNameObj = cs as Name;
            if (csNameObj != null)
            {
                switch (csNameObj.Value)
                {
                    case "G":
                    case "DeviceGray":
                        return Gray;
                    case "RGB":
                    case "DeviceRGB":
                        return Rgb;
                    case "DeviceRGBA":
                        return Rgba;
                    case "CMYK":
                    case "DeviceCMYK":
                        return GetCmyk(xref);
                    case "Pattern":
                        return new PatternCS(null);
                    default:
                        if (resources != null)
                        {
                            var colorSpaces = resources.Get("ColorSpace") as Dict;
                            object resourcesCS = colorSpaces != null ? colorSpaces.Get(csNameObj.Value) : null;
                            if (IsTruthy(resourcesCS))
                            {
                                if (resourcesCS is Name) return ParseCore(resourcesCS, options);
                                cs = resourcesCS;
                                break;
                            }
                        }
                        // Fallback to the default gray colour space.
                        PdfLog.Warn("Unrecognized ColorSpace: " + csNameObj.Value);
                        return Gray;
                }
            }
            var arr = cs as List<object>;
            if (arr != null)
            {
                var modeName = xref.FetchIfRef(Item(arr, 0)) as Name;
                if (modeName == null) throw new FormatError("Invalid ColorSpace array: the first entry must be a name.");
                string mode = modeName.Value;
                Dict paramsDict;
                ColorSpace baseCS;
                double[] whitePoint, blackPoint;

                switch (mode)
                {
                    case "G":
                    case "DeviceGray":
                        return Gray;
                    case "RGB":
                    case "DeviceRGB":
                        return Rgb;
                    case "CMYK":
                    case "DeviceCMYK":
                        return GetCmyk(xref);
                    case "CalGray":
                    {
                        paramsDict = ParamsDict(xref, arr);
                        whitePoint = ToDoubles(paramsDict.GetArray("WhitePoint"));
                        blackPoint = ToDoubles(paramsDict.GetArray("BlackPoint"));
                        object gamma = paramsDict.Get("Gamma");
                        return new CalGrayCS(whitePoint, blackPoint, PdfNumber.IsNumber(gamma) ? PdfNumber.ToDouble(gamma) : (double?)null);
                    }
                    case "CalRGB":
                    {
                        paramsDict = ParamsDict(xref, arr);
                        whitePoint = ToDoubles(paramsDict.GetArray("WhitePoint"));
                        blackPoint = ToDoubles(paramsDict.GetArray("BlackPoint"));
                        double[] gamma = ToDoubles(paramsDict.GetArray("Gamma"));
                        double[] matrix = ToDoubles(paramsDict.GetArray("Matrix"));
                        return new CalRGBCS(whitePoint, blackPoint, gamma, matrix);
                    }
                    case "ICCBased":
                    {
                        object iccRef = Item(arr, 1);
                        bool isRef = iccRef is Ref;
                        ColorSpace cachedCS = isRef ? options.GlobalColorSpaceCache.GetByRef((Ref)iccRef) : null;
                        if (cachedCS != null) return cachedCS;

                        var stream = xref.FetchIfRef(iccRef) as BaseStream;
                        if (stream == null || stream.Dict == null) throw new FormatError("Invalid ICCBased colour space: no profile stream.");
                        Dict dict = stream.Dict;
                        object n = dict.Get("N");
                        int numComps = PdfNumber.IsInteger(n) ? PdfNumber.ToInt(n) : int.MinValue;

                        // No ICC engine: use the /Alternate colour space, or the device space for /N.
                        object altRaw = dict.GetRaw("Alternate");
                        if (IsTruthy(altRaw))
                        {
                            ColorSpace altCS = SubParse(altRaw, options);
                            // Ensure that the number of components are correct, and also (indirectly) that it is not a PatternCS.
                            if (altCS.NumComps == numComps) return altCS;
                            PdfLog.Warn("ICCBased color space: Ignoring incorrect /Alternate entry.");
                        }
                        if (numComps == 1) return Gray;
                        if (numComps == 3) return Rgb;
                        if (numComps == 4) return GetCmyk(xref);
                        break;
                    }
                    case "Pattern":
                    {
                        object b = Item(arr, 1);
                        return new PatternCS(IsTruthy(b) ? SubParse(b, options) : null);
                    }
                    case "I":
                    case "Indexed":
                    {
                        baseCS = SubParse(Item(arr, 1), options);
                        object hi = xref.FetchIfRef(Item(arr, 2));
                        double hiVal = PdfNumber.IsNumber(hi) ? JsMath.Clamp(PdfNumber.ToDouble(hi), 0, 255) : 0;
                        object lookup = xref.FetchIfRef(Item(arr, 3));
                        return new IndexedCS(baseCS, (int)hiVal, lookup);
                    }
                    case "Separation":
                    case "DeviceN":
                    {
                        object name = xref.FetchIfRef(Item(arr, 1));
                        var names = name as List<object>;
                        int numComps = names != null ? names.Count : 1;
                        baseCS = SubParse(Item(arr, 2), options);
                        PdfFunction tintFn = options.PdfFunctionFactory.Create(Item(arr, 3));
                        return new AlternateCS(numComps, baseCS, tintFn);
                    }
                    case "Lab":
                    {
                        paramsDict = ParamsDict(xref, arr);
                        whitePoint = ToDoubles(paramsDict.GetArray("WhitePoint"));
                        blackPoint = ToDoubles(paramsDict.GetArray("BlackPoint"));
                        double[] range = ToDoubles(paramsDict.GetArray("Range"));
                        return new LabCS(whitePoint, blackPoint, range);
                    }
                    default:
                        // Fallback to the default gray colour space.
                        PdfLog.Warn("Unimplemented ColorSpace object: " + mode);
                        return Gray;
                }
            }
            // Fallback to the default gray colour space.
            PdfLog.Warn("Unrecognized ColorSpace object: " + (cs == null ? "undefined" : cs.ToString()));
            return Gray;
        }

        private static Dict ParamsDict(IXRef xref, List<object> arr)
        {
            var d = xref.FetchIfRef(Item(arr, 1)) as Dict;
            if (d == null) throw new FormatError("Invalid ColorSpace array: the parameter dictionary is missing.");
            return d;
        }

        // JS truthiness of a PDF value (null / false / 0 / "" are falsy).
        private static bool IsTruthy(object o)
        {
            if (o == null) return false;
            if (o is bool) return (bool)o;
            if (o is int) return (int)o != 0;
            if (o is double) return (double)o != 0 && !double.IsNaN((double)o);
            var s = o as string;
            if (s != null) return s.Length > 0;
            return true;
        }
    }
}
