// Ported from pdf.js src/core/evaluator.js (PartialEvaluator.getOperatorList, buildPath, TranslatedFont.loadType3Data
// with #removeType3ColorOperators and #guessType3FontBBox) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine. See PartialEvaluator.cs.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Images;

namespace PdfViewerLibrary.Engine.Evaluator
{
    public sealed partial class PartialEvaluator
    {
        /// <summary>
        /// Evaluates a content stream (a page, form, pattern or Type 3 glyph) into <paramref name="operatorList"/>.
        /// Errors are recovered from when <see cref="EvaluatorOptions.IgnoreErrors"/> is set.
        /// </summary>
        public void GetOperatorList(BaseStream stream, Dict resources, OperatorList operatorList)
        {
            GetOperatorList(stream, resources, operatorList, null, null, null);
        }

        internal void GetOperatorList(BaseStream stream, Dict resources, OperatorList operatorList, EvalState initialState,
            Dict fallbackFontDict, RefSet prevRefs)
        {
            string objId = stream.Dict != null ? stream.Dict.ObjId : null;
            var seenRefs = new RefSet(prevRefs);

            if (objId != null)
            {
                if (prevRefs != null && prevRefs.Has(objId))
                {
                    throw new PdfException("getOperatorList - ignoring circular reference: " + objId);
                }
                seenRefs.Put(objId);
            }
            // Ensure that `resources`/`initialState` is correctly initialized, even if the provided parameter is e.g. null.
            resources = resources ?? Dict.Empty;
            initialState = initialState ?? new EvalState();

            if (operatorList == null)
            {
                throw new PdfException("getOperatorList: missing \"operatorList\" parameter");
            }

            var localImageCache = new LocalImageCache<CachedImageOps>();
            var localColorSpaceCache = new LocalColorSpaceCache();
            var localGStateCache = new LocalGStateCache();
            var localTilingPatternCache = new Dictionary<string, TilingPatternCacheEntry>();
            var localShadingPatternCache = new Dictionary<object, object>(ReferenceComparer.Instance);

            Dict xobjs = resources.Get("XObject") as Dict ?? Dict.Empty;
            Dict patterns = resources.Get("Pattern") as Dict ?? Dict.Empty;
            double[] baseTransform = initialState.Ctm;
            var stateManager = new StateManager(initialState);
            var preprocessor = new EvaluatorPreprocessor(stream, Xref, stateManager);
            int markedContentLevel = 0;

            try
            {
                while (true)
                {
                    int savedStatesDepth = preprocessor.SavedStatesDepth;
                    if (!preprocessor.Read())
                    {
                        break;
                    }
                    int fn = preprocessor.Fn;
                    List<object> args = preprocessor.Args;
                    EvalState state = stateManager.EvalState;

                    switch (fn)
                    {
                        case Ops.Restore:
                            if (savedStatesDepth == 0)
                            {
                                // Preserve the enclosing form or annotation state.
                                continue;
                            }
                            break;
                        case Ops.PaintXObject:
                        {
                            // eagerly compile XForm objects
                            var xobjName = args[0] as Name;
                            bool isValidName = xobjName != null;
                            string name = isValidName ? xobjName.Value : null;

                            if (isValidName)
                            {
                                CachedImageOps localImage = localImageCache.GetByName(name);
                                if (localImage != null)
                                {
                                    AddCachedImageOps(operatorList, localImage);
                                    continue;
                                }
                            }

                            try
                            {
                                if (!isValidName)
                                {
                                    throw new FormatError("XObject must be referred to by name.");
                                }

                                object xobj = xobjs.GetRaw(name);
                                var xobjRef = xobj as Ref;
                                if (xobjRef != null)
                                {
                                    CachedImageOps cachedImage = localImageCache.GetByRef(xobjRef) ??
                                        _regionalImageCache.GetByRef(xobjRef);
                                    if (cachedImage == null)
                                    {
                                        GlobalImageEntry globalEntry = _context.GlobalImageCache.GetData(xobjRef, _pageIndex);
                                        cachedImage = globalEntry != null ? globalEntry.Data as CachedImageOps : null;
                                    }
                                    if (cachedImage != null)
                                    {
                                        AddCachedImageOps(operatorList, cachedImage);
                                        continue;
                                    }

                                    xobj = Xref.Fetch(xobjRef);
                                }

                                var xobjStream = xobj as BaseStream;
                                if (xobjStream == null)
                                {
                                    throw new FormatError("XObject should be a stream");
                                }

                                var type = xobjStream.Dict.Get("Subtype") as Name;
                                if (type == null)
                                {
                                    throw new FormatError("XObject should have a Name subtype");
                                }

                                if (type.Value == "Form")
                                {
                                    stateManager.Save();
                                    BuildFormXObject(resources, xobjStream, null, operatorList,
                                        stateManager.EvalState.Clone(true), localColorSpaceCache, seenRefs);
                                    stateManager.Restore();
                                }
                                else if (type.Value == "Image")
                                {
                                    BuildPaintImageXObject(resources, xobjStream, false, operatorList, name, localImageCache,
                                        localColorSpaceCache);
                                }
                                else if (type.Value == "PS")
                                {
                                    // PostScript XObjects are unused when viewing documents.
                                    // See section 4.7.1 of Adobe's PDF reference.
                                    PdfLog.Information("Ignored XObject subtype PS");
                                }
                                else
                                {
                                    throw new FormatError("Unhandled XObject subtype " + type.Value);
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
                                    PdfLog.Warn("getOperatorList - ignoring XObject: \"" + reason.Message + "\".");
                                    continue;
                                }
                                throw;
                            }
                            continue;
                        }
                        case Ops.SetFont:
                        {
                            // eagerly collect all fonts
                            double fontSize = args[1] is double ? (double)args[1] : Num(args[1]);
                            string loadedName = HandleSetFont(resources, args, null, operatorList, state, fallbackFontDict,
                                seenRefs);
                            operatorList.AddDependency(loadedName);
                            operatorList.AddOp(Ops.SetFont, new object[] { loadedName, fontSize });
                            continue;
                        }
                        case Ops.EndInlineImage:
                        {
                            var inlineImage = args[0] as BaseStream;
                            string cacheKey = inlineImage != null ? inlineImage.CacheKey : null;
                            if (cacheKey != null)
                            {
                                CachedImageOps localImage = localImageCache.GetByName(cacheKey);
                                if (localImage != null)
                                {
                                    AddCachedImageOps(operatorList, localImage);
                                    continue;
                                }
                            }
                            BuildPaintImageXObject(resources, inlineImage, true, operatorList, cacheKey, localImageCache,
                                localColorSpaceCache);
                            continue;
                        }
                        case Ops.ShowText:
                        {
                            if (state.Font == null)
                            {
                                EnsureStateFont(state);
                                continue;
                            }
                            args = new List<object> { GlyphsToArray(ShowOperandGlyphs(args[0], state)) };
                            break;
                        }
                        case Ops.ShowSpacedText:
                        {
                            if (state.Font == null)
                            {
                                EnsureStateFont(state);
                                continue;
                            }
                            var combinedGlyphs = new List<object>();
                            var items = args[0] as List<object>;
                            if (items != null)
                            {
                                foreach (object arrItem in items)
                                {
                                    if (arrItem is string)
                                    {
                                        foreach (Glyph g in HandleText((string)arrItem, state))
                                        {
                                            combinedGlyphs.Add(g);
                                        }
                                    }
                                    else if (PdfNumber.IsNumber(arrItem))
                                    {
                                        combinedGlyphs.Add(PdfNumber.ToDouble(arrItem));
                                    }
                                }
                            }
                            args = new List<object> { combinedGlyphs.ToArray() };
                            fn = Ops.ShowText;
                            break;
                        }
                        case Ops.NextLineShowText:
                        {
                            if (state.Font == null)
                            {
                                EnsureStateFont(state);
                                continue;
                            }
                            object chars = args[0];
                            operatorList.AddOp(Ops.NextLine);
                            args = new List<object> { GlyphsToArray(ShowOperandGlyphs(chars, state)) };
                            fn = Ops.ShowText;
                            break;
                        }
                        case Ops.NextLineSetSpacingShowText:
                        {
                            if (state.Font == null)
                            {
                                EnsureStateFont(state);
                                continue;
                            }
                            operatorList.AddOp(Ops.NextLine);
                            operatorList.AddOp(Ops.SetWordSpacing, new object[] { args[0] });
                            operatorList.AddOp(Ops.SetCharSpacing, new object[] { args[1] });
                            object chars = args[2];
                            args = new List<object> { GlyphsToArray(ShowOperandGlyphs(chars, state)) };
                            fn = Ops.ShowText;
                            break;
                        }
                        case Ops.SetTextRenderingMode:
                            state.TextRenderingMode = (int)Num(args[0]);
                            break;

                        case Ops.SetFillColorSpace:
                        {
                            ColorSpace fillCS = TryGetColorSpace(args[0], resources, localColorSpaceCache);
                            state.FillColorSpace = fillCS ?? ColorSpaceUtils.Gray;
                            continue;
                        }
                        case Ops.SetStrokeColorSpace:
                        {
                            ColorSpace strokeCS = TryGetColorSpace(args[0], resources, localColorSpaceCache);
                            state.StrokeColorSpace = strokeCS ?? ColorSpaceUtils.Gray;
                            continue;
                        }
                        case Ops.SetFillColor:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            args = new List<object> { state.FillColorSpace.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            fn = Ops.SetFillRGBColor;
                            break;
                        case Ops.SetStrokeColor:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            args = new List<object> { state.StrokeColorSpace.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            fn = Ops.SetStrokeRGBColor;
                            break;
                        case Ops.SetFillGray:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            state.FillColorSpace = ColorSpaceUtils.Gray;
                            args = new List<object> { ColorSpaceUtils.Gray.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            fn = Ops.SetFillRGBColor;
                            break;
                        case Ops.SetStrokeGray:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            state.StrokeColorSpace = ColorSpaceUtils.Gray;
                            args = new List<object> { ColorSpaceUtils.Gray.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            fn = Ops.SetStrokeRGBColor;
                            break;
                        case Ops.SetFillCMYKColor:
                        case Ops.SetStrokeCMYKColor:
                        {
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            ColorSpace cmyk = ColorSpaceUtils.GetCmyk(Xref);
                            bool isFill = fn == Ops.SetFillCMYKColor;
                            if (isFill)
                            {
                                state.FillColorSpace = cmyk;
                            }
                            else
                            {
                                state.StrokeColorSpace = cmyk;
                            }
                            operatorList.AddOp(isFill ? Ops.SetFillRGBColor : Ops.SetStrokeRGBColor,
                                new object[] { cmyk.GetRgbHex(EvalUtil.ToDoubles(args), 0) });
                            continue;
                        }
                        case Ops.SetFillRGBColor:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            state.FillColorSpace = ColorSpaceUtils.Rgb;
                            args = new List<object> { ColorSpaceUtils.Rgb.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            break;
                        case Ops.SetStrokeRGBColor:
                            if (!EvalUtil.IsNumberArray(args))
                            {
                                continue;
                            }
                            state.StrokeColorSpace = ColorSpaceUtils.Rgb;
                            args = new List<object> { ColorSpaceUtils.Rgb.GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                            break;
                        case Ops.SetFillColorN:
                        case Ops.SetStrokeColorN:
                        {
                            bool isFill = fn == Ops.SetFillColorN;
                            int rgbOp = isFill ? Ops.SetFillRGBColor : Ops.SetStrokeRGBColor;
                            ColorSpace cs = isFill ? state.PatternFillColorSpace : state.PatternStrokeColorSpace;
                            var patternCS = cs as PatternCS;
                            if (patternCS != null)
                            {
                                if (args == null)
                                {
                                    continue;
                                }
                                HandleColorN(operatorList, fn, args, patternCS, patterns, resources, localColorSpaceCache,
                                    localTilingPatternCache, localShadingPatternCache, seenRefs, baseTransform);
                                continue;
                            }
                            if (EvalUtil.IsNumberArray(args))
                            {
                                args = new List<object> { (cs ?? ColorSpaceUtils.Gray).GetRgbHex(EvalUtil.ToDoubles(args), 0) };
                                fn = rgbOp;
                            }
                            else if (cs == null)
                            {
                                args = null;
                                fn = isFill ? Ops.SetFillTransparent : Ops.SetStrokeTransparent;
                            }
                            else
                            {
                                continue;
                            }
                            break;
                        }

                        case Ops.ShadingFill:
                        {
                            object shading;
                            try
                            {
                                var shadingRes = resources.Get("Shading") as Dict;
                                if (shadingRes == null)
                                {
                                    throw new FormatError("No shading resource found");
                                }

                                shading = shadingRes.Get(((Name)args[0]).Value);
                                if (shading == null)
                                {
                                    throw new FormatError("No shading object found");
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
                                    PdfLog.Warn("getOperatorList - ignoring Shading: \"" + reason.Message + "\".");
                                    continue;
                                }
                                throw;
                            }
                            string patternId = ParseShading(shading, resources, localColorSpaceCache,
                                localShadingPatternCache, state.Ctm);
                            if (patternId != null)
                            {
                                operatorList.AddOp(Ops.ShadingFill, new object[] { patternId });
                            }
                            continue;
                        }
                        case Ops.SetGState:
                        {
                            var gsName = args[0] as Name;
                            bool isValidName = gsName != null;
                            string name = isValidName ? gsName.Value : null;

                            if (isValidName)
                            {
                                List<object> localGStateObj = localGStateCache.GetByName(name);
                                if (localGStateObj != null)
                                {
                                    if (localGStateObj.Count > 0)
                                    {
                                        operatorList.AddOp(Ops.SetGState, new object[] { localGStateObj.ToArray() });
                                    }
                                    continue;
                                }
                            }

                            try
                            {
                                if (!isValidName)
                                {
                                    throw new FormatError("GState must be referred to by name.");
                                }

                                var extGState = resources.Get("ExtGState") as Dict;
                                if (extGState == null)
                                {
                                    throw new FormatError("ExtGState should be a dictionary.");
                                }

                                // TODO: Attempt to lookup cached GStates by reference as well, if and only if there are
                                //       PDF documents where doing so would significantly improve performance.
                                var gState = extGState.Get(name) as Dict;
                                if (gState == null)
                                {
                                    throw new FormatError("GState should be a dictionary.");
                                }

                                SetGState(resources, gState, operatorList, name, stateManager, localGStateCache,
                                    localColorSpaceCache, seenRefs);
                            }
                            catch (MissingDataException)
                            {
                                throw;
                            }
                            catch (Exception reason)
                            {
                                if (_ignoreErrors)
                                {
                                    PdfLog.Warn("getOperatorList - ignoring ExtGState: \"" + reason.Message + "\".");
                                    continue;
                                }
                                throw;
                            }
                            continue;
                        }
                        case Ops.SetLineWidth:
                        {
                            // The thickness should be a non-negative number, as per spec. When the value is negative,
                            // Acrobat and Poppler take the absolute value while PDFium takes the max of 0 and the value.
                            object thickness = args[0];
                            if (!PdfNumber.IsNumber(thickness))
                            {
                                PdfLog.Warn("Invalid setLineWidth: " + thickness);
                                continue;
                            }
                            args[0] = Math.Abs(PdfNumber.ToDouble(thickness));
                            break;
                        }
                        case Ops.SetDash:
                        {
                            object dashPhase = args[1];
                            if (!PdfNumber.IsNumber(dashPhase))
                            {
                                PdfLog.Warn("Invalid setDash: " + dashPhase);
                                continue;
                            }
                            var dashArray = args[0] as List<object>;
                            if (dashArray == null)
                            {
                                PdfLog.Warn("Invalid setDash: " + args[0]);
                                continue;
                            }
                            var dashes = new List<double>();
                            foreach (object x in dashArray)
                            {
                                if (PdfNumber.IsNumber(x))
                                {
                                    dashes.Add(PdfNumber.ToDouble(x));
                                }
                            }
                            args = new List<object> { dashes.ToArray(), PdfNumber.ToDouble(dashPhase) };
                            break;
                        }
                        case Ops.MoveTo:
                        case Ops.LineTo:
                        case Ops.CurveTo:
                        case Ops.CurveTo2:
                        case Ops.CurveTo3:
                        case Ops.ClosePath:
                        case Ops.Rectangle:
                            BuildPath(fn, args, state);
                            continue;
                        case Ops.Stroke:
                        case Ops.CloseStroke:
                        case Ops.Fill:
                        case Ops.EoFill:
                        case Ops.FillStroke:
                        case Ops.EoFillStroke:
                        case Ops.CloseFillStroke:
                        case Ops.CloseEOFillStroke:
                        case Ops.EndPath:
                        {
                            List<double> pathBuffer = state.PathBuffer;
                            float[] pathMinMax = state.PathMinMax;
                            if (fn == Ops.CloseStroke || fn == Ops.CloseFillStroke || fn == Ops.CloseEOFillStroke)
                            {
                                pathBuffer.Add(DrawOps.ClosePath);
                            }
                            if (pathBuffer.Count == 0)
                            {
                                operatorList.AddOp(Ops.ConstructPath, new object[] { fn, new object[] { null }, null });
                            }
                            else
                            {
                                var buffer = new float[pathBuffer.Count];
                                for (int i = 0; i < buffer.Length; i++)
                                {
                                    buffer[i] = (float)pathBuffer[i];
                                }
                                operatorList.AddOp(Ops.ConstructPath,
                                    new object[] { fn, new object[] { buffer }, (float[])pathMinMax.Clone() });
                                pathBuffer.Clear();
                                pathMinMax[0] = float.PositiveInfinity;
                                pathMinMax[1] = float.PositiveInfinity;
                                pathMinMax[2] = float.NegativeInfinity;
                                pathMinMax[3] = float.NegativeInfinity;
                            }
                            continue;
                        }
                        case Ops.SetTextMatrix:
                            operatorList.AddOp(fn, new object[] { ToFloat32(args) });
                            continue;
                        case Ops.MarkPoint:
                        case Ops.MarkPointProps:
                        case Ops.BeginCompat:
                        case Ops.EndCompat:
                            // Ignore operators where the corresponding handlers are known to be no-op in the renderer.
                            continue;
                        case Ops.BeginMarkedContentProps:
                        {
                            markedContentLevel++;
                            var tag = args[0] as Name;
                            if (tag == null)
                            {
                                PdfLog.Warn("Expected name for beginMarkedContentProps arg0=" + args[0]);
                                operatorList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", null });
                                continue;
                            }
                            if (tag.Value == "OC")
                            {
                                try
                                {
                                    OptionalContentProps data = ParseMarkedContentProps(args[1], resources);
                                    operatorList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", data });
                                }
                                catch (MissingDataException)
                                {
                                    throw;
                                }
                                catch (Exception reason)
                                {
                                    if (_ignoreErrors)
                                    {
                                        PdfLog.Warn("getOperatorList - ignoring beginMarkedContentProps: \"" + reason.Message + "\".");
                                        operatorList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", null });
                                        continue;
                                    }
                                    throw;
                                }
                                continue;
                            }
                            // Preserve only the MCID from non-OC property dictionaries.
                            var propsDict = args[1] as Dict;
                            object mcid = propsDict != null ? propsDict.Get("MCID") : null;
                            args = new List<object>
                            {
                                tag.Value,
                                PdfNumber.IsNumber(mcid) ? (object)PdfNumber.ToDouble(mcid) : mcid,
                            };
                            break;
                        }
                        case Ops.BeginMarkedContent:
                            if (ContainsDict(args))
                            {
                                PdfLog.Warn("getOperatorList - ignoring operator: " + fn);
                                continue;
                            }
                            markedContentLevel++;
                            break;
                        case Ops.EndMarkedContent:
                            if (ContainsDict(args))
                            {
                                PdfLog.Warn("getOperatorList - ignoring operator: " + fn);
                                continue;
                            }
                            if (markedContentLevel == 0)
                            {
                                continue;
                            }
                            markedContentLevel--;
                            break;
                        default:
                            // Avoid errors from Dict arguments.
                            if (ContainsDict(args))
                            {
                                PdfLog.Warn("getOperatorList - ignoring operator: " + fn);
                                continue;
                            }
                            break;
                    }
                    operatorList.AddOp(fn, ConvertArgs(args));
                }
                // Close marked content and graphics states left open by this stream.
                ClosePendingMarkedContentOps(operatorList, ref markedContentLevel);
                ClosePendingRestoreOps(operatorList, preprocessor);
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception reason)
            {
                if (_ignoreErrors)
                {
                    PdfLog.Warn("getOperatorList - ignoring errors during the evaluation: \"" + reason.Message + "\".");

                    ClosePendingMarkedContentOps(operatorList, ref markedContentLevel);
                    ClosePendingRestoreOps(operatorList, preprocessor);
                    return;
                }
                throw;
            }
        }

        private static void ClosePendingRestoreOps(OperatorList operatorList, EvaluatorPreprocessor preprocessor)
        {
            for (int i = 0, ii = preprocessor.SavedStatesDepth; i < ii; i++)
            {
                operatorList.AddOp(Ops.Restore, new object[0]);
            }
        }

        private static void ClosePendingMarkedContentOps(OperatorList operatorList, ref int markedContentLevel)
        {
            for (; markedContentLevel > 0; markedContentLevel--)
            {
                operatorList.AddOp(Ops.EndMarkedContent, new object[0]);
            }
        }

        private static bool ContainsDict(List<object> args)
        {
            if (args == null)
            {
                return false;
            }
            foreach (object a in args)
            {
                if (a is Dict)
                {
                    return true;
                }
            }
            return false;
        }

        private static object[] ConvertArgs(List<object> args)
        {
            if (args == null)
            {
                return null;
            }
            var result = new object[args.Count];
            for (int i = 0; i < result.Length; i++)
            {
                object a = args[i];
                var name = a as Name;
                result[i] = name != null ? name.Value : a;
            }
            return result;
        }

        private static object[] GlyphsToArray(List<Glyph> glyphs)
        {
            var result = new object[glyphs.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = glyphs[i];
            }
            return result;
        }

        private static float[] ToFloat32(List<object> args)
        {
            var result = new float[args.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (float)Num(args[i]);
            }
            return result;
        }

        private static void BuildPath(int fn, List<object> args, EvalState state)
        {
            float[] minMax = state.PathMinMax;
            List<double> pathBuffer = state.PathBuffer;
            switch (fn)
            {
                case Ops.Rectangle:
                {
                    double x = state.CurrentPointX = Num(args[0]);
                    double y = state.CurrentPointY = Num(args[1]);
                    double width = Num(args[2]);
                    double height = Num(args[3]);
                    double xw = x + width;
                    double yh = y + height;
                    if (width == 0 || height == 0)
                    {
                        pathBuffer.AddRange(new double[]
                        {
                            DrawOps.MoveTo, x, y, DrawOps.LineTo, xw, yh, DrawOps.ClosePath,
                        });
                    }
                    else
                    {
                        pathBuffer.AddRange(new double[]
                        {
                            DrawOps.MoveTo, x, y, DrawOps.LineTo, xw, y, DrawOps.LineTo, xw, yh, DrawOps.LineTo, x, yh,
                            DrawOps.ClosePath,
                        });
                    }
                    EvalUtil.RectBoundingBox(x, y, xw, yh, minMax);
                    break;
                }
                case Ops.MoveTo:
                {
                    double x = state.CurrentPointX = Num(args[0]);
                    double y = state.CurrentPointY = Num(args[1]);
                    pathBuffer.AddRange(new double[] { DrawOps.MoveTo, x, y });
                    EvalUtil.PointBoundingBox(x, y, minMax);
                    break;
                }
                case Ops.LineTo:
                {
                    double x = state.CurrentPointX = Num(args[0]);
                    double y = state.CurrentPointY = Num(args[1]);
                    pathBuffer.AddRange(new double[] { DrawOps.LineTo, x, y });
                    EvalUtil.PointBoundingBox(x, y, minMax);
                    break;
                }
                case Ops.CurveTo:
                {
                    double startX = state.CurrentPointX;
                    double startY = state.CurrentPointY;
                    double x1 = Num(args[0]), y1 = Num(args[1]), x2 = Num(args[2]), y2 = Num(args[3]);
                    double x = Num(args[4]), y = Num(args[5]);
                    state.CurrentPointX = x;
                    state.CurrentPointY = y;
                    pathBuffer.AddRange(new double[] { DrawOps.CurveTo, x1, y1, x2, y2, x, y });
                    EvalUtil.BezierBoundingBox(startX, startY, x1, y1, x2, y2, x, y, minMax);
                    break;
                }
                case Ops.CurveTo2:
                {
                    double startX = state.CurrentPointX;
                    double startY = state.CurrentPointY;
                    double x1 = Num(args[0]), y1 = Num(args[1]), x = Num(args[2]), y = Num(args[3]);
                    state.CurrentPointX = x;
                    state.CurrentPointY = y;
                    pathBuffer.AddRange(new double[] { DrawOps.CurveTo, startX, startY, x1, y1, x, y });
                    EvalUtil.BezierBoundingBox(startX, startY, startX, startY, x1, y1, x, y, minMax);
                    break;
                }
                case Ops.CurveTo3:
                {
                    double startX = state.CurrentPointX;
                    double startY = state.CurrentPointY;
                    double x1 = Num(args[0]), y1 = Num(args[1]), x = Num(args[2]), y = Num(args[3]);
                    state.CurrentPointX = x;
                    state.CurrentPointY = y;
                    pathBuffer.AddRange(new double[] { DrawOps.CurveTo, x1, y1, x, y, x, y });
                    EvalUtil.BezierBoundingBox(startX, startY, x1, y1, x, y, x, y, minMax);
                    break;
                }
                case Ops.ClosePath:
                    pathBuffer.Add(DrawOps.ClosePath);
                    break;
            }
        }

        // pdf.js TranslatedFont.loadType3Data: evaluates the CharProcs of a Type 3 font once.
        private void LoadType3Data(TranslatedFont translated, Dict resources, RefSet seenRefs)
        {
            Type3FontData data = translated.Type3Data;
            if (data.CharProcOperatorList != null)
            {
                return;
            }
            data.CharProcOperatorList = new Dictionary<string, OperatorList>();
            data.Dependencies = new HashSet<string>();

            // When parsing Type3 glyphs, always ignore them if there are errors. Compared to the parsing of e.g. an
            // entire page, it doesn't really make sense to only be able to render a Type3 glyph partially.
            var type3Evaluator = new PartialEvaluator(_context, _pageIndex, false);
            type3Evaluator._regionalImageCache = _regionalImageCache;
            // Prevent circular references in Type3 fonts.
            var type3FontRefs = new RefSet(_type3FontRefs);
            if (translated.Dict != null && translated.Dict.ObjId != null)
            {
                type3FontRefs.Put(translated.Dict.ObjId);
            }
            type3Evaluator._type3FontRefs = type3FontRefs;

            Dict charProcs = data.CharProcs;
            Dict fontResources = data.Resources ?? resources;

            double[] fb = data.FontBBox ?? new double[] { 0, 0, 0, 0 };
            double fontBBoxSize = Math.Sqrt((fb[2] - fb[0]) * (fb[2] - fb[0]) + (fb[3] - fb[1]) * (fb[3] - fb[1]));
            double[] glyphBBox = null;
            double[] charBBoxOverride = null;

            foreach (string key in charProcs.GetKeys())
            {
                try
                {
                    var operatorList = new OperatorList();
                    var charProc = charProcs.Get(key) as BaseStream;
                    if (charProc == null)
                    {
                        throw new FormatError("The CharProc is not a stream.");
                    }
                    type3Evaluator.GetOperatorList(charProc, fontResources, operatorList, null, null, seenRefs);

                    // According to the PDF specification, section "9.6.5 Type 3 Fonts" and "Table 113":
                    //  "A glyph description that begins with the d1 operator should not execute any operators that set
                    //   the colour (or other colour-related parameters) in the graphics state; any use of such
                    //   operators shall be ignored."
                    int first = operatorList.FnArray.Count > 0 ? operatorList.FnArray[0] : -1;
                    switch (first)
                    {
                        case Ops.SetCharWidthAndBounds:
                            RemoveType3ColorOperators(operatorList, fontBBoxSize, ref glyphBBox, ref charBBoxOverride);
                            break;
                        case Ops.SetCharWidth:
                            if (fontBBoxSize == 0)
                            {
                                GuessType3FontBBox(operatorList, ref charBBoxOverride);
                            }
                            // Reset inherited alpha for colored glyphs (issue 21430).
                            operatorList.FnArray.Insert(1, Ops.SetGState);
                            operatorList.ArgsArray.Insert(1, new object[]
                            {
                                new object[]
                                {
                                    new object[] { "ca", 1.0 },
                                    new object[] { "CA", 1.0 },
                                },
                            });
                            break;
                    }
                    operatorList.Flush();
                    data.CharProcOperatorList[key] = operatorList;

                    foreach (string dependency in operatorList.Dependencies)
                    {
                        data.Dependencies.Add(dependency);
                    }
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("Type3 font resource \"" + key + "\" is not available: \"" + ex.Message + "\".");
                    data.CharProcOperatorList[key] = new OperatorList();
                }
            }

            data.GlyphBBox = glyphBBox;
            if (charBBoxOverride != null)
            {
                data.IsCharBBox = true;
                data.FontBBox = charBBoxOverride;
            }
        }

        private static void RemoveType3ColorOperators(OperatorList operatorList, double fontBBoxSize, ref double[] glyphBBox,
            ref double[] charBBoxOverride)
        {
            object[] firstArgs = operatorList.ArgsArray[0];
            double[] charBBox = EvalUtil.NormalizeRect(new[]
            {
                PdfNumber.ToDouble(firstArgs[2]), PdfNumber.ToDouble(firstArgs[3]),
                PdfNumber.ToDouble(firstArgs[4]), PdfNumber.ToDouble(firstArgs[5]),
            });
            double width = charBBox[2] - charBBox[0];
            double height = charBBox[3] - charBBox[1];
            double charBBoxSize = Math.Sqrt(width * width + height * height);

            if (width == 0 || height == 0)
            {
                // Skip the d1 operator when its bounds are bogus (fixes issue14953.pdf).
                operatorList.FnArray.RemoveAt(0);
                operatorList.ArgsArray.RemoveAt(0);
            }
            else
            {
                if (glyphBBox == null)
                {
                    glyphBBox = EvalUtil.NewBBoxInit();
                }
                EvalUtil.RectBoundingBox(charBBox[0], charBBox[1], charBBox[2], charBBox[3], glyphBBox);
                if (fontBBoxSize == 0 || JsRound(charBBoxSize / fontBBoxSize) >= 10)
                {
                    // Override the fontBBox when it's undefined/empty, or when it's at least (approximately) one order of
                    // magnitude smaller than the charBBox (fixes issue14999_reduced.pdf).
                    if (charBBoxOverride == null)
                    {
                        charBBoxOverride = EvalUtil.NewBBoxInit();
                    }
                    EvalUtil.RectBoundingBox(charBBox[0], charBBox[1], charBBox[2], charBBox[3], charBBoxOverride);
                }
            }

            int i = 0, ii = operatorList.Length;
            while (i < ii)
            {
                switch (operatorList.FnArray[i])
                {
                    case Ops.SetCharWidthAndBounds:
                        break; // Handled above.
                    case Ops.SetStrokeColorSpace:
                    case Ops.SetFillColorSpace:
                    case Ops.SetStrokeColor:
                    case Ops.SetStrokeColorN:
                    case Ops.SetFillColor:
                    case Ops.SetFillColorN:
                    case Ops.SetStrokeGray:
                    case Ops.SetFillGray:
                    case Ops.SetStrokeRGBColor:
                    case Ops.SetFillRGBColor:
                    case Ops.SetStrokeCMYKColor:
                    case Ops.SetFillCMYKColor:
                    case Ops.ShadingFill:
                    case Ops.SetRenderingIntent:
                        operatorList.FnArray.RemoveAt(i);
                        operatorList.ArgsArray.RemoveAt(i);
                        ii--;
                        continue;

                    case Ops.SetGState:
                    {
                        object[] gStateObj = (object[])operatorList.ArgsArray[i][0];
                        var kept = new List<object>();
                        foreach (object entry in gStateObj)
                        {
                            string gStateKey = ((object[])entry)[0] as string;
                            switch (gStateKey)
                            {
                                case "TR":
                                case "TR2":
                                case "HT":
                                case "BG":
                                case "BG2":
                                case "UCR":
                                case "UCR2":
                                    continue;
                            }
                            kept.Add(entry);
                        }
                        if (kept.Count != gStateObj.Length)
                        {
                            operatorList.ArgsArray[i] = new object[] { kept.ToArray() };
                        }
                        break;
                    }
                }
                i++;
            }
        }

        private static double JsRound(double x)
        {
            return Math.Floor(x + 0.5);
        }

        // pdf.js passes the operand of a show text operator to Font.charsToGlyphs unchecked: a string gives its glyphs, an
        // operand without a length (a number, a name, a dictionary) gives no glyphs, and a missing operand or an array
        // (no charCodeAt) throws, which the caller's error handling deals with.
        private static List<Glyph> ShowOperandGlyphs(object operand, EvalState state)
        {
            var chars = operand as string;
            if (chars != null)
            {
                return HandleText(chars, state);
            }
            var list = operand as List<object>;
            if (operand == null || (list != null && list.Count > 0))
            {
                throw new FormatError("getOperatorList - invalid string operand of a show text operator.");
            }
            return new List<Glyph>();
        }

        private static void GuessType3FontBBox(OperatorList operatorList, ref double[] charBBoxOverride)
        {
            for (int i = 1, ii = operatorList.Length; i < ii; i++)
            {
                if (operatorList.FnArray[i] == Ops.ConstructPath)
                {
                    float[] minMax = operatorList.ArgsArray[i][2] as float[];
                    // Override the fontBBox when it's undefined/empty (fixes 19624.pdf).
                    if (charBBoxOverride == null)
                    {
                        charBBoxOverride = EvalUtil.NewBBoxInit();
                    }
                    if (minMax == null)
                    {
                        // pdf.js spreads the missing minMax of an empty path, which throws: the glyph is then replaced by an
                        // empty operator list by the caller.
                        throw new FormatError("Type3 glyph with an empty path has no bounding box.");
                    }
                    EvalUtil.RectBoundingBox(minMax[0], minMax[1], minMax[2], minMax[3], charBBoxOverride);
                }
            }
        }
    }
}
