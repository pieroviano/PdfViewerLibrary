// Ported from pdf.js src/core/evaluator.js (PartialEvaluator.buildFormXObject, buildPaintImageXObject,
// handleSMask, _createTransferMap, handleTransferFunction, handleTilingType, handleSetFont, handleText, setGState,
// parseShading, handleColorN, TranslatedFont.loadType3Data) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine. See PartialEvaluator.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Evaluator
{
    public sealed partial class PartialEvaluator
    {
        private OptionalContentProps ParseMarkedContentProps(object contentProperties, Dict resources)
        {
            return EvaluatorUtils.ParseMarkedContentProps(Xref, contentProperties, resources);
        }

        private void BuildFormXObject(Dict resources, BaseStream xobj, SoftMaskOptions smask, OperatorList operatorList,
            EvalState initialState, LocalColorSpaceCache localColorSpaceCache, RefSet seenRefs)
        {
            Dict dict = xobj.Dict;
            double[] matrix = EvalUtil.LookupMatrix(dict.GetArray("Matrix"), null);
            double[] bbox = DocumentUtils.LookupNormalRect(dict.GetArray("BBox"), null);
            float[] f32bbox = null;
            if (bbox != null)
            {
                f32bbox = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    f32bbox[i] = (float)bbox[i];
                    if (float.IsNaN(f32bbox[i]) || float.IsInfinity(f32bbox[i]))
                    {
                        f32bbox = null;
                        break;
                    }
                }
            }

            bool hasOptionalContent = false;
            OptionalContentProps optionalContent = null;
            if (dict.Has("OC"))
            {
                optionalContent = ParseMarkedContentProps(dict.Get("OC"), resources);
                hasOptionalContent = true;
            }
            if (hasOptionalContent)
            {
                operatorList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", optionalContent });
            }

            var group = dict.Get("Group") as Dict;
            OperatorList newOpList;
            GroupOptions groupOptions = null;

            // If it's a group, a new canvas will be created that is the size of the bounding box and translated to the
            // correct position so we don't need to apply the bounding box to it.
            float[] f32matrix = null;
            if (matrix != null)
            {
                f32matrix = new float[6];
                for (int i = 0; i < 6; i++)
                {
                    f32matrix[i] = (float)matrix[i];
                }
            }
            object[] args = { f32matrix, group == null ? f32bbox : null };
            var localResources = dict.Get("Resources") as Dict;

            if (group != null)
            {
                groupOptions = new GroupOptions
                {
                    Matrix = matrix,
                    BBox = f32bbox,
                    SMask = smask,
                    Isolated = false,
                    Knockout = false,
                    NeedsIsolation = false,
                    HasSoftMask = false,
                    IsGray = false,
                };

                var groupSubtype = group.Get("S") as Name;
                ColorSpace colorSpace = null;
                if (groupSubtype != null && groupSubtype.Value == "Transparency")
                {
                    groupOptions.Isolated = Truthy(group.Get("I"));
                    groupOptions.Knockout = Truthy(group.Get("K"));
                    if (group.Has("CS"))
                    {
                        colorSpace = TryGetColorSpace(group.GetRaw("CS"), resources, localColorSpaceCache);
                    }
                }

                // When the group color space is gray (a single component) the group's content must be rendered in
                // grayscale, see issue 7998.
                groupOptions.IsGray = colorSpace != null && colorSpace.NumComps == 1;

                if (smask != null && smask.BackdropComponents != null)
                {
                    if (colorSpace == null)
                    {
                        colorSpace = ColorSpaceUtils.Rgb;
                    }
                    smask.Backdrop = colorSpace.GetRgbHex(smask.BackdropComponents, 0);
                    smask.BackdropComponents = null;
                }
                else if (smask != null && smask.Subtype == "Luminosity")
                {
                    // Per PDF spec 11.6.5.2: when /BC is missing the backdrop is the initial value of the group colour
                    // space, which is black for all standard colour spaces.
                    smask.Backdrop = "#000000";
                }

                newOpList = new CheckedOperatorList();
            }
            else
            {
                newOpList = operatorList;
                operatorList.AddOp(Ops.PaintFormXObjectBegin, args);
            }

            if (matrix != null)
            {
                initialState.Ctm = EvalUtil.Transform(initialState.Ctm, matrix);
            }
            GetOperatorList(xobj, localResources ?? resources, newOpList, initialState, null, seenRefs);

            if (group != null)
            {
                groupOptions.NeedsIsolation = ((CheckedOperatorList)newOpList).NeedsIsolation || smask != null;
                groupOptions.HasSoftMask = ((CheckedOperatorList)newOpList).HasSoftMask || smask != null;
                operatorList.AddOp(Ops.BeginGroup, new object[] { groupOptions });
                operatorList.AddOp(Ops.PaintFormXObjectBegin, args);
                operatorList.AddOpList(newOpList);
                operatorList.AddOp(Ops.PaintFormXObjectEnd, new object[0]);
                operatorList.AddOp(Ops.EndGroup, new object[] { groupOptions });
            }
            else
            {
                operatorList.AddOp(Ops.PaintFormXObjectEnd, new object[0]);
            }

            if (hasOptionalContent)
            {
                operatorList.AddOp(Ops.EndMarkedContent, new object[0]);
            }
        }

        private string NewImageObjId(string prefix)
        {
            return prefix + "_" + CreateObjId();
        }

        private void BuildPaintImageXObject(Dict resources, BaseStream image, bool isInline, OperatorList operatorList,
            string cacheKey, LocalImageCache<CachedImageOps> localImageCache, LocalColorSpaceCache localColorSpaceCache)
        {
            Dict dict = image.Dict;
            string imageRefId = dict.ObjId;
            Ref imageRef = RefOf(imageRefId);
            object wObj = dict.Get("W", "Width");
            object hObj = dict.Get("H", "Height");

            if (!(Truthy(wObj) && PdfNumber.IsNumber(wObj)) || !(Truthy(hObj) && PdfNumber.IsNumber(hObj)))
            {
                PdfLog.Warn("Image dimensions are missing, or not numbers.");
                return;
            }
            double w = PdfNumber.ToDouble(wObj);
            double h = PdfNumber.ToDouble(hObj);

            OptionalContentProps optionalContent = null;
            if (dict.Has("OC"))
            {
                optionalContent = ParseMarkedContentProps(dict.Get("OC"), resources);
            }

            bool imageMask = Truthy(dict.Get("IM", "ImageMask"));
            int fn;
            object[] args;
            if (imageMask)
            {
                // This depends on a tmpCanvas being filled with the current fillStyle, such that processing the pixel
                // data can't be done here. Instead of creating a complete PDFImage, only read the information needed
                // for later.
                ImageMaskData imgData = PdfImage.CreateMask(image);

                if (imgData.IsSingleOpaquePixel)
                {
                    // Handles special case of mainly LaTeX documents which use image masks to draw lines with the
                    // current fill style.
                    fn = Ops.PaintSolidColorImageMask;
                    args = new object[0];
                    operatorList.AddImageOps(fn, args, optionalContent, false);

                    if (cacheKey != null)
                    {
                        var cacheData = new CachedImageOps { Fn = fn, Args = args, OptionalContent = optionalContent };
                        localImageCache.Set(cacheKey, imageRef, cacheData);

                        if (imageRef != null)
                        {
                            _regionalImageCache.Set(imageRef, cacheData);
                        }
                    }
                    return;
                }

                if (ParsingType3Font && _context.Options.CompileType3Masks)
                {
                    // NOTE: Compared to other image resources we don't bother caching Type3-glyph image masks, since
                    // we've not come across any cases where that actually helps.
                    Type3GlyphPath compiled = FontsUtils.CompileType3Glyph(imgData.Data, imgData.Width, imgData.Height);
                    if (compiled != null)
                    {
                        args = new object[] { Type3GlyphPath.RawFillPath, new object[] { compiled.Path }, compiled.BBox };
                        operatorList.AddImageOps(Ops.ConstructPath, args, optionalContent, false);
                        return;
                    }
                    PdfLog.Warn("Cannot compile Type3 glyph.");

                    // If compilation failed, or was disabled, fallback to using an inline image mask; this case should
                    // be extremely rare.
                    operatorList.AddImageOps(Ops.PaintImageMaskXObject, new object[] { imgData }, optionalContent, false);
                    return;
                }

                fn = Ops.PaintImageMaskXObject;
                args = new object[] { imgData };
                operatorList.AddImageOps(fn, args, optionalContent, false);

                if (cacheKey != null)
                {
                    var cacheData = new CachedImageOps { Fn = fn, Args = args, OptionalContent = optionalContent };
                    localImageCache.Set(cacheKey, imageRef, cacheData);

                    if (imageRef != null)
                    {
                        _regionalImageCache.Set(imageRef, cacheData);
                    }
                }
                return;
            }

            const int SmallImageDimensions = 200;
            bool hasMask = dict.Has("SMask") || dict.Has("Mask");
            // Inlining small images into the queue as RGB data.
            if (isInline && w + h < SmallImageDimensions && !hasMask)
            {
                try
                {
                    PdfImage imageObj = PdfImage.BuildImage(NewImageOptions(resources, image, isInline, localColorSpaceCache));
                    // We force the use of RGBA_32BPP images here, because we can't handle any other kind.
                    ImageData inlineData = imageObj.CreateImageData(true);
                    operatorList.AddImageOps(Ops.PaintInlineImageXObject, new object[] { inlineData }, optionalContent, false);
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception reason)
                {
                    string msg = "Unable to decode inline image: \"" + reason.Message + "\".";
                    if (!_ignoreErrors)
                    {
                        throw new PdfException(msg, reason);
                    }
                    PdfLog.Warn(msg);
                }
                return;
            }

            // If there is no imageMask, create the PDFImage and a lot of image processing can be done here.
            string objId = NewImageObjId("img");
            bool cacheGlobally = false;
            CachedImageOps globalCacheData = null;

            if (ParsingType3Font)
            {
                objId = _context.DocId + "_type3_" + objId;
            }
            else if (cacheKey != null && imageRef != null)
            {
                cacheGlobally = _context.GlobalImageCache.ShouldCache(imageRef, _pageIndex);

                if (cacheGlobally)
                {
                    if (isInline) throw new InvalidOperationException("Cannot cache an inline image globally.");
                    objId = _context.DocId + "_" + objId;
                }
            }

            // Ensure that the dependency is added before the image is decoded.
            operatorList.AddDependency(objId);

            fn = Ops.PaintImageXObject;
            args = new object[] { objId, w, h };
            operatorList.AddImageOps(fn, args, optionalContent, hasMask);

            if (cacheGlobally)
            {
                globalCacheData = new CachedImageOps
                {
                    ObjId = objId,
                    Fn = fn,
                    Args = args,
                    OptionalContent = optionalContent,
                    HasMask = hasMask,
                };

                if (_context.GlobalImageCache.HasDecodeFailed(imageRef))
                {
                    _context.GlobalImageCache.SetData(imageRef, globalCacheData);
                    _context.Objects.Images[objId] = null;
                    return;
                }
            }

            // The bookkeeping of the caches comes before the decoding (which pdf.js does asynchronously), so that the
            // size of the decoded image can be recorded.
            if (cacheKey != null)
            {
                var cacheData = new CachedImageOps
                {
                    ObjId = objId,
                    Fn = fn,
                    Args = args,
                    OptionalContent = optionalContent,
                    HasMask = hasMask,
                };
                localImageCache.Set(cacheKey, imageRef, cacheData);

                if (imageRef != null)
                {
                    _regionalImageCache.Set(imageRef, cacheData);

                    if (cacheGlobally)
                    {
                        _context.GlobalImageCache.SetData(imageRef, globalCacheData);
                    }
                }
            }

            try
            {
                PdfImage imageObj = PdfImage.BuildImage(NewImageOptions(resources, image, isInline, localColorSpaceCache));
                ImageData imgData = imageObj.CreateImageData(false);
                if (cacheGlobally)
                {
                    _context.GlobalImageCache.AddByteSize(imageRef, imgData.Data.Length);
                }
                _context.Objects.Images[objId] = imgData;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception reason)
            {
                PdfLog.Warn("Unable to decode image \"" + objId + "\": \"" + reason.Message + "\".");

                if (imageRef != null)
                {
                    _context.GlobalImageCache.AddDecodeFailed(imageRef);
                }
                _context.Objects.Images[objId] = null;
            }
        }

        private PdfImageOptions NewImageOptions(Dict resources, BaseStream image, bool isInline, LocalColorSpaceCache localColorSpaceCache)
        {
            return new PdfImageOptions
            {
                Xref = Xref,
                Res = resources,
                Image = image,
                IsInline = isInline,
                PdfFunctionFactory = _context.PdfFunctionFactory,
                GlobalColorSpaceCache = _context.GlobalColorSpaceCache,
                LocalColorSpaceCache = localColorSpaceCache,
            };
        }

        private byte[] CreateTransferMap(object fn)
        {
            PdfFunction transferFn = _context.PdfFunctionFactory.Create(fn);
            var map = new byte[256];
            var src = new double[1];
            var dest = new double[1];
            for (int i = 0; i < 256; i++)
            {
                // The Float32Array scratch value of pdf.js.
                src[0] = (float)(i / 255.0);
                dest[0] = 0;
                transferFn.Invoke(src, 0, dest, 0);
                double v = (float)dest[0] * 255.0;
                map[i] = double.IsNaN(v) || double.IsInfinity(v) ? (byte)0 : unchecked((byte)(int)v);
            }
            return map;
        }

        private void HandleSMask(Dict smask, Dict resources, OperatorList operatorList, StateManager stateManager,
            LocalColorSpaceCache localColorSpaceCache, RefSet seenRefs)
        {
            var smaskContent = smask.Get("G") as BaseStream;
            var subtype = smask.Get("S") as Name;
            var smaskOptions = new SoftMaskOptions { Subtype = subtype.Value };
            var backdrop = smask.Get("BC") as List<object>;
            if (backdrop != null)
            {
                smaskOptions.BackdropComponents = EvalUtil.ToDoubles(backdrop);
            }

            // The SMask might have a alpha/luminosity value transfer function -- we will build a map of integer values
            // in range 0..255 to be fast.
            object transferObj = smask.Get("TR");
            if (PdfFunctionFactory.IsPdfFunction(transferObj))
            {
                smaskOptions.TransferMap = CreateTransferMap(transferObj);
            }

            BuildFormXObject(resources, smaskContent, smaskOptions, operatorList,
                stateManager.EvalState.Clone(true), localColorSpaceCache, seenRefs);
        }

        // Returns the transfer maps (byte[256] or null per component), or null.
        private byte[][] HandleTransferFunction(object tr)
        {
            var transferArray = new List<object>();
            var trList = tr as List<object>;
            if (trList != null)
            {
                // If all entries in the array are the same, we can just use one of them.
                bool allSame = trList.Count > 1;
                if (allSame)
                {
                    for (int i = 0; i < trList.Count; i++)
                    {
                        if (!ReferenceEquals(trList[i], trList[0]) && !Equals(trList[i], trList[0]))
                        {
                            allSame = false;
                            break;
                        }
                    }
                }
                if (allSame)
                {
                    transferArray.Add(trList[0]);
                }
                else
                {
                    transferArray.AddRange(trList);
                }
            }
            else if (PdfFunctionFactory.IsPdfFunction(tr))
            {
                transferArray.Add(tr);
            }
            else
            {
                return null; // Not a valid transfer function entry.
            }

            var transferMaps = new List<byte[]>();
            int numFns = 0, numEffectfulFns = 0;
            foreach (object entry in transferArray)
            {
                object transferObj = Xref.FetchIfRef(entry);
                numFns++;

                var transferName = transferObj as Name;
                if (transferName != null && transferName.Value == "Identity")
                {
                    transferMaps.Add(null);
                    continue;
                }
                if (!PdfFunctionFactory.IsPdfFunction(transferObj))
                {
                    return null; // Not a valid transfer function object.
                }
                transferMaps.Add(CreateTransferMap(transferObj));
                numEffectfulFns++;
            }

            if (!(numFns == 1 || numFns == 4))
            {
                return null; // Only 1 or 4 functions are supported, by the specification.
            }
            if (numEffectfulFns == 0)
            {
                return null; // Only /Identity transfer functions found, which are no-ops.
            }
            return transferMaps.ToArray();
        }

        private void HandleTilingType(int fn, string color, Dict resources, BaseStream pattern, Dict patternDict,
            OperatorList operatorList, Dictionary<string, TilingPatternCacheEntry> localTilingPatternCache, RefSet seenRefs,
            double[] baseTransform)
        {
            // Create an IR of the pattern code.
            var tilingOpList = new CheckedOperatorList();
            double[] matrix = EvalUtil.LookupMatrix(patternDict.GetArray("Matrix"), null);
            var initialState = new EvalState();
            initialState.Ctm = matrix != null ? EvalUtil.Transform(baseTransform, matrix) : baseTransform;
            // Merge the available resources, to prevent issues when the patternDict is missing some /Resources entries
            // (fixes issue6541.pdf).
            Dict patternResources = Dict.Merge(Xref, new object[] { patternDict.Get("Resources"), resources });

            try
            {
                GetOperatorList(pattern, patternResources, tilingOpList, initialState, null, seenRefs);
                bool needsIsolation = tilingOpList.NeedsIsolation;
                TilingPatternIR tilingPatternIR = Pattern.GetTilingPatternIR(tilingOpList, patternDict, color, needsIsolation);
                // Add the dependencies to the parent operator list so they are resolved before the sub operator list is
                // executed synchronously.
                operatorList.AddDependencies(tilingOpList.Dependencies);
                operatorList.AddOp(fn, new object[] { tilingPatternIR });

                if (patternDict.ObjId != null)
                {
                    if (!localTilingPatternCache.ContainsKey(patternDict.ObjId))
                    {
                        localTilingPatternCache[patternDict.ObjId] = new TilingPatternCacheEntry
                        {
                            OperatorListIR = tilingOpList,
                            NeedsIsolation = needsIsolation,
                            Dict = patternDict,
                        };
                    }
                }
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception reason)
            {
                if (_ignoreErrors)
                {
                    PdfLog.Warn("handleTilingType - ignoring pattern: \"" + reason.Message + "\".");
                    return;
                }
                throw;
            }
        }

        // pdf.js handleSetFont: loads the font, makes it the current font and returns its loaded name.
        private string HandleSetFont(Dict resources, List<object> fontArgs, object fontRef, OperatorList operatorList,
            EvaluatorState state, Dict fallbackFontDict, RefSet seenRefs)
        {
            string fontName = null;
            if (fontArgs != null && fontArgs.Count > 0 && fontArgs[0] is Name)
            {
                fontName = ((Name)fontArgs[0]).Value;
            }

            TranslatedFont translated = LoadFont(fontName, fontRef, resources, fallbackFontDict, seenRefs);

            if (translated.Font.IsType3Font && translated.Type3Data != null && translated.Type3Data.Dependencies != null)
            {
                // Add the dependencies to the parent operatorList so they are resolved before Type3 operatorLists are
                // executed synchronously.
                operatorList.AddDependencies(translated.Type3Data.Dependencies);
            }

            var evalState = state as EvalState;
            if (evalState != null)
            {
                evalState.Font = translated.Font;
                evalState.TranslatedFont = translated;
            }
            _context.Objects.Fonts[translated.LoadedName] = translated;
            return translated.LoadedName;
        }

        // pdf.js loadFont followed by TranslatedFont.loadType3Data for Type 3 fonts.
        private TranslatedFont LoadFont(string fontName, object font, Dict resources, Dict fallbackFontDict, RefSet seenRefs)
        {
            FontLoader loader = _context.FontLoader;
            RefSet savedRefs = loader.Type3FontRefs;
            bool savedParsing = loader.ParsingType3Font;
            loader.Type3FontRefs = _type3FontRefs;
            loader.ParsingType3Font = _type3FontRefs != null;
            TranslatedFont translated;
            try
            {
                translated = loader.LoadFont(fontName, font, resources, fallbackFontDict);
            }
            finally
            {
                loader.Type3FontRefs = savedRefs;
                loader.ParsingType3Font = savedParsing;
            }

            if (translated.Font != null && translated.Font.IsType3Font && translated.Type3Data != null)
            {
                LoadType3Data(translated, resources, seenRefs);
            }
            return translated;
        }

        // pdf.js handleText: the glyphs of a string (the font face paths of buildFontPaths are not needed here).
        private static List<Glyph> HandleText(string chars, EvalState state)
        {
            return state.Font.CharsToGlyphs(chars);
        }

        private void EnsureStateFont(EvaluatorState state)
        {
            var evalState = state as EvalState;
            var textState = state as TextState;
            if ((evalState != null && evalState.Font != null) || (textState != null && textState.Font != null))
            {
                return;
            }
            var reason = new FormatError("Missing setFont (Tf) operator before text rendering operator.");

            if (_ignoreErrors)
            {
                PdfLog.Warn("ensureStateFont: \"" + reason.Message + "\".");
                return;
            }
            throw reason;
        }

        private void SetGState(Dict resources, Dict gState, OperatorList operatorList, string cacheKey,
            StateManager stateManager, LocalGStateCache localGStateCache, LocalColorSpaceCache localColorSpaceCache,
            RefSet seenRefs)
        {
            string gStateRef = gState.ObjId;
            bool isSimpleGState = true;
            // This list holds the converted/processed state data.
            var gStateObj = new List<object>();
            var deferred = new List<Action>();
            foreach (KeyValuePair<string, object> entry in gState)
            {
                string key = entry.Key;
                object value = entry.Value;
                switch (key)
                {
                    case "Type":
                        break;
                    case "LW":
                        if (!PdfNumber.IsNumber(value))
                        {
                            PdfLog.Warn("Invalid LW (line width): " + value);
                            break;
                        }
                        gStateObj.Add(new object[] { key, Math.Abs(PdfNumber.ToDouble(value)) });
                        break;
                    case "LC":
                    case "LJ":
                    case "ML":
                    case "FL":
                    case "CA":
                    case "ca":
                        gStateObj.Add(new object[] { key, PdfNumber.IsNumber(value) ? PdfNumber.ToDouble(value) : value });
                        break;
                    case "RI":
                        gStateObj.Add(new object[] { key, value is Name ? ((Name)value).Value : value });
                        break;
                    case "D":
                        gStateObj.Add(new object[] { key, ConvertDash(value) });
                        break;
                    case "Font":
                    {
                        isSimpleGState = false;
                        var fontValue = value as List<object>;
                        string fontKey = key;
                        deferred.Add(() =>
                        {
                            string loadedName = HandleSetFont(resources, null, fontValue != null ? fontValue[0] : null,
                                operatorList, stateManager.State, null, seenRefs);
                            operatorList.AddDependency(loadedName);
                            gStateObj.Add(new object[]
                            {
                                fontKey,
                                new object[] { loadedName, fontValue != null && fontValue.Count > 1 ? Num(fontValue[1]) : double.NaN },
                            });
                        });
                        break;
                    }
                    case "BM":
                        gStateObj.Add(new object[] { key, NormalizeBlendMode(value) });
                        break;
                    case "SMask":
                    {
                        var smaskName = value as Name;
                        if (smaskName != null && smaskName.Value == "None")
                        {
                            gStateObj.Add(new object[] { key, false });
                            break;
                        }
                        var smaskDict = value as Dict;
                        if (smaskDict != null)
                        {
                            isSimpleGState = false;
                            deferred.Add(() => HandleSMask(smaskDict, resources, operatorList, stateManager,
                                localColorSpaceCache, seenRefs));
                            gStateObj.Add(new object[] { key, true });
                        }
                        else
                        {
                            PdfLog.Warn("Unsupported SMask type");
                        }
                        break;
                    }
                    case "TR":
                        // TR2 takes precedence over TR (see PDF 32000-1:2008, Table 58), so ignore TR when a TR2 entry
                        // is present in the same dictionary.
                        if (gState.Has("TR2"))
                        {
                            break;
                        }
                        gStateObj.Add(new object[] { "TR", HandleTransferFunction(value) });
                        break;
                    case "TR2":
                        // For TR2 the name /Default denotes "the transfer function that was in effect at the start of
                        // the page"; a page always starts with the identity transfer function, hence /Default (and
                        // /Identity) means "no transfer function" here.
                        gStateObj.Add(new object[] { "TR", HandleTransferFunction(value) });
                        break;
                    // Only generate info log messages for the following since they are unlikely to have a big impact
                    // on the rendering.
                    case "OP":
                    case "op":
                    case "OPM":
                    case "BG":
                    case "BG2":
                    case "UCR":
                    case "UCR2":
                    case "HT":
                    case "SM":
                    case "SA":
                    case "AIS":
                    case "TK":
                        PdfLog.Information("graphic state operator " + key);
                        break;
                    default:
                        PdfLog.Information("Unknown graphic state operator " + key);
                        break;
                }
            }
            foreach (Action action in deferred)
            {
                action();
            }

            if (gStateObj.Count > 0)
            {
                operatorList.AddOp(Ops.SetGState, new object[] { gStateObj.ToArray() });
            }

            if (isSimpleGState)
            {
                localGStateCache.Set(cacheKey, gStateRef, gStateObj);
            }
        }

        // The /D value [dashArray dashPhase] as { double[], double } (anything else is passed through).
        private object ConvertDash(object value)
        {
            var list = value as List<object>;
            if (list == null || list.Count != 2)
            {
                return value;
            }
            object arr = Xref.FetchIfRef(list[0]);
            var dashList = arr as List<object>;
            if (dashList == null || !PdfNumber.IsNumber(list[1]))
            {
                return value;
            }
            var dashes = new List<double>();
            foreach (object d in dashList)
            {
                object resolved = Xref.FetchIfRef(d);
                if (PdfNumber.IsNumber(resolved))
                {
                    dashes.Add(PdfNumber.ToDouble(resolved));
                }
            }
            return new object[] { dashes.ToArray(), PdfNumber.ToDouble(list[1]) };
        }

        // pdf.js parseShading: the id of the shading pattern object, or null.
        private string ParseShading(object shading, Dict resources, LocalColorSpaceCache localColorSpaceCache,
            Dictionary<object, object> localShadingPatternCache, double[] transform)
        {
            // Shadings and patterns may be referenced by the same name but the resource dictionary could be different
            // so we can't use the name for the cache key.
            object cached;
            localShadingPatternCache.TryGetValue(shading, out cached);
            if (cached is string)
            {
                return (string)cached;
            }
            try
            {
                var cachedEntry = cached as ShadingCacheEntry;
                BaseShading parsed = cachedEntry != null
                    ? cachedEntry.Parsed
                    : Pattern.ParseShading(shading, Xref, resources, _context.PdfFunctionFactory,
                        _context.GlobalColorSpaceCache, localColorSpaceCache);
                var functionBased = parsed as FunctionBasedShading;
                if (functionBased == null)
                {
                    string id = SendShadingPattern(parsed.GetIR());
                    localShadingPatternCache[shading] = id;
                    return id;
                }

                // A shading dictionary can be reused at different scales.
                ShadingCacheEntry entry = cachedEntry ?? new ShadingCacheEntry { Parsed = functionBased };
                int[] grid = functionBased.GetSamplingGrid(transform);
                var sb = new StringBuilder();
                for (int i = 0; i < grid.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(grid[i].ToString(CultureInfo.InvariantCulture));
                }
                string gridKey = sb.ToString();
                string gridId;
                if (!entry.Ids.TryGetValue(gridKey, out gridId))
                {
                    gridId = SendShadingPattern(functionBased.GetIR(grid));
                    entry.Ids[gridKey] = gridId;
                }
                localShadingPatternCache[shading] = entry;
                return gridId;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception reason)
            {
                if (_ignoreErrors)
                {
                    PdfLog.Warn("parseShading - ignoring shading: \"" + reason.Message + "\".");
                    return null;
                }
                throw;
            }
        }

        private string SendShadingPattern(ShadingIR patternIR)
        {
            string id = "pattern_" + CreateObjId();
            if (ParsingType3Font)
            {
                id = _context.DocId + "_type3_" + id;
            }
            _context.Objects.Patterns[id] = patternIR;
            return id;
        }

        private void HandleColorN(OperatorList operatorList, int fn, List<object> args, PatternCS cs, Dict patterns,
            Dict resources, LocalColorSpaceCache localColorSpaceCache,
            Dictionary<string, TilingPatternCacheEntry> localTilingPatternCache,
            Dictionary<object, object> localShadingPatternCache, RefSet seenRefs, double[] baseTransform)
        {
            // compile tiling patterns
            object patternName = args[args.Count - 1];
            args.RemoveAt(args.Count - 1);
            // SCN/scn applies patterns along with normal colors
            var patternNameObj = patternName as Name;
            if (patternNameObj != null)
            {
                object rawPattern = patterns.GetRaw(patternNameObj.Value);

                TilingPatternCacheEntry localTilingPattern = null;
                var rawRef = rawPattern as Ref;
                if (rawRef != null)
                {
                    localTilingPatternCache.TryGetValue(rawRef.ToString(), out localTilingPattern);
                }
                if (localTilingPattern != null)
                {
                    try
                    {
                        string cachedColor = cs.Base != null ? cs.Base.GetRgbHex(EvalUtil.ToDoubles(args), 0) : null;
                        TilingPatternIR tilingPatternIR = Pattern.GetTilingPatternIR(localTilingPattern.OperatorListIR,
                            localTilingPattern.Dict, cachedColor, localTilingPattern.NeedsIsolation);
                        operatorList.AddOp(fn, new object[] { tilingPatternIR });
                        return;
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        // Handle any errors during normal TilingPattern parsing.
                    }
                }

                object pattern = Xref.FetchIfRef(rawPattern);
                if (pattern != null)
                {
                    var patternStream = pattern as BaseStream;
                    Dict dict = patternStream != null ? patternStream.Dict : pattern as Dict;
                    object typeNum = dict != null ? dict.Get("PatternType") : null;

                    if (PdfNumber.IsNumber(typeNum) && PdfNumber.ToDouble(typeNum) == PatternTypeTiling)
                    {
                        string color = cs.Base != null ? cs.Base.GetRgbHex(EvalUtil.ToDoubles(args), 0) : null;
                        HandleTilingType(fn, color, resources, patternStream, dict, operatorList, localTilingPatternCache,
                            seenRefs, baseTransform);
                        return;
                    }
                    if (PdfNumber.IsNumber(typeNum) && PdfNumber.ToDouble(typeNum) == PatternTypeShading)
                    {
                        object shading = dict.Get("Shading");
                        double[] matrix = EvalUtil.LookupMatrix(dict.GetArray("Matrix"), null);
                        string objId = ParseShading(shading, resources, localColorSpaceCache, localShadingPatternCache,
                            matrix != null ? EvalUtil.Transform(baseTransform, matrix) : baseTransform);
                        if (objId != null)
                        {
                            operatorList.AddOp(fn, new object[] { "Shading", objId, matrix });
                        }
                        return;
                    }
                    throw new FormatError("Unknown PatternType: " + typeNum);
                }
            }
            throw new FormatError("Unknown PatternName: " + patternName);
        }
    }
}
