// Ported from pdf.js src/core/evaluator.js (PartialEvaluator.getTextContent) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The text state machine, the glyph iteration, the marked content markers and the form XObject recursion follow
// pdf.js. The grouping of glyphs into text items is the reduced TextRuns of TextRuns.cs.
// Left out: /ActualText and the structure tree (loadStructActualText, FORMAT_ONLY_ACTUAL_TEXT), the text layer font
// bookkeeping (textLayerFonts), the intersector, the chunked collection and the worker plumbing.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Images;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>The options of <see cref="PartialEvaluator.GetTextContent"/> (pdf.js getTextContent parameters).</summary>
    public sealed class TextContentOptions
    {
        /// <summary>Emit TextMarkedContent markers for the structure content items and artifacts (includeMarkedContent).</summary>
        public bool IncludeMarkedContent { get; set; }

        /// <summary>Keep the ligature and presentation form characters as they are (the reverse of enableNormalization).</summary>
        public bool DisableNormalization { get; set; }

        /// <summary>Keep the whitespace glyphs and the empty strings (keepWhiteSpace).</summary>
        public bool KeepWhiteSpace { get; set; }

        /// <summary>The prefix of the marked content ids, e.g. "p12R" (pdf.js getPageObjId); defaults to "p" + page index.</summary>
        public string PageObjId { get; set; }
    }

    public sealed partial class PartialEvaluator
    {
        private sealed class TextExtractionState
        {
            public TextContent Content;
            public HashSet<string> SeenStyles = new HashSet<string>();
            public double[] ViewBox;
            public TextContentOptions Options;
            public bool EnableNormalization;
        }

        /// <summary>
        /// pdf.js getTextContent: the text items of a content stream. <paramref name="viewBox"/> is the page /View: glyphs
        /// drawn outside of it are dropped.
        /// </summary>
        public TextContent GetTextContent(BaseStream stream, Dict resources, TextContentOptions options, double[] viewBox,
            string lang)
        {
            options = options ?? new TextContentOptions();
            var ext = new TextExtractionState
            {
                Content = new TextContent { Lang = lang },
                ViewBox = viewBox,
                Options = options,
                EnableNormalization = !options.DisableNormalization,
            };
            GetTextContentCore(stream, resources, null, ext, null, string.Empty);
            return ext.Content;
        }

        private static bool IsVertical(IPdfFont font)
        {
            var f = font as Font;
            return f != null && f.Vertical;
        }

        private void GetTextContentCore(BaseStream stream, Dict resources, StateManager stateManager,
            TextExtractionState ext, RefSet prevRefs, string markedContentScope)
        {
            string objId = stream.Dict != null ? stream.Dict.ObjId : null;
            var seenRefs = new RefSet(prevRefs);

            if (objId != null)
            {
                if (prevRefs != null && prevRefs.Has(objId))
                {
                    throw new PdfException("getTextContent - ignoring circular reference: " + objId);
                }
                seenRefs.Put(objId);
            }
            // Ensure that `resources`/`stateManager` is correctly initialized, even if the provided parameter is null.
            resources = resources ?? Dict.Empty;
            stateManager = stateManager ?? new StateManager(new TextState());

            var walker = new TextWalker(this, resources, stateManager, ext, seenRefs, markedContentScope);
            try
            {
                walker.Run(stream);
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception reason)
            {
                if (_ignoreErrors)
                {
                    // Error(s) in the TextContent -- allow text-extraction to continue.
                    PdfLog.Warn("getTextContent - ignoring errors during the extraction: \"" + reason.Message + "\".");
                    walker.CloseContent();
                    return;
                }
                throw;
            }
        }

        private sealed class TextWalker
        {
            private static readonly double[] NoTextRise = { 0, 0 };

            private readonly PartialEvaluator _self;
            private readonly Dict _resources;
            private readonly StateManager _stateManager;
            private readonly TextExtractionState _ext;
            private readonly RefSet _seenRefs;
            private readonly string _markedContentScope;
            private readonly TextRuns _textRuns;
            private readonly TextContent _textContent;

            // Keep the emitted begin marker (if any) for each open sequence.
            private readonly List<TextMarkedContent> _markedContentStack = new List<TextMarkedContent>();
            private int? _textMarkedContentLevel;

            private TextState _textState;
            private readonly float[] _textSpaceMatrix = new float[6];
            private readonly float[] _glyphTransform = new float[6];

            public TextWalker(PartialEvaluator self, Dict resources, StateManager stateManager, TextExtractionState ext,
                RefSet seenRefs, string markedContentScope)
            {
                _self = self;
                _resources = resources;
                _stateManager = stateManager;
                _ext = ext;
                _seenRefs = seenRefs;
                _markedContentScope = markedContentScope;
                _textContent = ext.Content;
                _textRuns = new TextRuns(item => _textContent.Items.Add(item));
            }

            private bool EnableMarkedContent
            {
                get { return _ext.Options.IncludeMarkedContent; }
            }

            // The glyph space of a small Type 3 font can be sized by its bbox: the item height, hence the text layer em,
            // is then the bbox height.
            private double GetType3HeightScale()
            {
                TextState ts = _textState;
                if (ts.Font != null && ts.Font.IsType3Font && ts.TranslatedFont != null && ts.TranslatedFont.Type3Data != null)
                {
                    Type3FontData data = ts.TranslatedFont.Type3Data;
                    if ((ts.FontSize <= 1 || data.IsCharBBox) && !EvalUtil.ArrayEquals(ts.FontMatrix, EvalUtil.FontIdentityMatrix))
                    {
                        double glyphHeight = data.FontBBox[3] - data.FontBBox[1];
                        if (glyphHeight > 0)
                        {
                            return glyphHeight * ts.FontMatrix[3];
                        }
                    }
                }
                return 1;
            }

            private float[] GetCurrentTextTransform(float[] result)
            {
                // 9.4.4 Text Space Details
                _textSpaceMatrix[0] = (float)(_textState.FontSize * _textState.TextHScale);
                _textSpaceMatrix[3] = (float)(_textState.FontSize * GetType3HeightScale());
                _textSpaceMatrix[5] = (float)_textState.TextRise;
                EvalUtil.Transform(_textState.TextMatrix, _textSpaceMatrix, result);
                EvalUtil.Transform(_textState.Ctm, result, result);
                return result;
            }

            private void EnsureTextStyle()
            {
                string loadedName = _textState.LoadedName;
                if (_ext.SeenStyles.Add(loadedName))
                {
                    var font = _textState.Font as Font;
                    _textContent.Styles[loadedName] = new TextStyle
                    {
                        FontFamily = font != null ? font.FallbackName : null,
                        Ascent = font != null ? font.Ascent : 0,
                        Descent = font != null ? font.Descent : 0,
                        Vertical = font != null && font.Vertical,
                    };
                }
            }

            private void HandleSetFont(string fontName, object fontRef, double fontSize)
            {
                _textState.FontSize = fontSize;
                TranslatedFont translated = _self.LoadFont(fontName, fontRef, _resources, null, _seenRefs);
                _textState.TranslatedFont = translated;
                _textState.LoadedName = translated.LoadedName;
                _textState.Font = translated.Font;
                var font = translated.Font as Font;
                _textState.FontMatrix = font != null && font.FontMatrix != null ? font.FontMatrix : EvalUtil.FontIdentityMatrix;
            }

            // Line-positioning operators replace the text position and start a new spacing measurement, even when the new
            // position is on the same line.
            private void ResetTextMatrix()
            {
                _textState.SetTextMatrix(_textState.TextLineMatrix);
                _textRuns.ResetTracking();
            }

            private void MoveText(double x, double y)
            {
                _textState.TranslateTextLineMatrix(x, y);
                ResetTextMatrix();
            }

            // Move the cursor along the writing direction.
            private void AdvanceTextMatrix(double distance, bool vertical)
            {
                if (vertical)
                {
                    _textState.TranslateTextMatrix(0, -distance);
                }
                else
                {
                    _textState.TranslateTextMatrix(distance * _textState.TextHScale, 0);
                }
            }

            // The rise offset in page space, the same for all the glyphs of a text.
            private double[] GetTextRiseOffset(float[] transform)
            {
                double fontSize = _textState.FontSize, textRise = _textState.TextRise;
                if (textRise == 0)
                {
                    return NoTextRise;
                }
                // The transform's y axis is scaled by the Type 3 height scale.
                double scale = textRise / (fontSize * GetType3HeightScale());
                return new[] { transform[2] * scale, transform[3] * scale };
            }

            private void BuildTextRun(string chars, double extraSpacing)
            {
                TextState ts = _textState;
                IPdfFont font = ts.Font;
                double fontSize = ts.FontSize;
                double[] fontMatrix = ts.FontMatrix;
                string loadedName = ts.LoadedName;
                bool vertical = IsVertical(font);
                if (string.IsNullOrEmpty(chars))
                {
                    // A TJ number moves the cursor without painting a glyph or adding Tc.
                    AdvanceTextMatrix(extraSpacing, vertical);
                    if (_ext.Options.KeepWhiteSpace)
                    {
                        // An empty string can be an empty line, e.g. in a multiline field.
                        float[] t = GetCurrentTextTransform(_glyphTransform);
                        _textRuns.AddEmptyText(t, GetTextRiseOffset(t), vertical);
                    }
                    return;
                }
                List<Glyph> glyphs = font.CharsToGlyphs(chars);
                double unitScale = fontMatrix[0] * 1000;
                // A negative font matrix mirrors the glyphs, which then advance against the text space x axis.
                int axisSign = !vertical && unitScale < 0 ? -1 : 1;
                var realFont = font as Font;
                double? spaceWidth = null;
                if (!font.IsType3Font && realFont != null)
                {
                    spaceWidth = (vertical ? Math.Abs(realFont.DefaultVMetrics[0]) : realFont.SpaceWidth) * unitScale * axisSign;
                }
                double charSpacing = vertical ? -ts.CharSpacing : ts.CharSpacing;
                double wordSpacing = vertical ? -ts.WordSpacing : ts.WordSpacing;
                double charSpacingUnits = ((1000 * charSpacing) / fontSize) * axisSign;
                bool keepGlyphWhitespace = _ext.Options.KeepWhiteSpace;
                double[] rise = null;
                for (int i = 0, ii = glyphs.Count; i < ii; i++)
                {
                    Glyph glyph = glyphs[i];
                    CharUnicodeCategory category = Unicode.GetCharUnicodeCategory(glyph.Unicode ?? string.Empty);
                    bool isWhitespace = category.IsWhitespace;
                    bool isInvisibleFormatMark = category.IsInvisibleFormatMark;
                    double advance = (vertical ? -glyph.VMetric[0] : glyph.Width) * unitScale;
                    // The generated glyph has a positive extent even if W2 moves the cursor back up the column. Keep the
                    // signed advance for positioning.
                    double extent = vertical ? Math.Abs(advance) : advance * axisSign;
                    double spacing = charSpacing + (glyph.IsSpace ? wordSpacing : 0) + (i + 1 == ii ? extraSpacing : 0);
                    if (isWhitespace && !keepGlyphWhitespace)
                    {
                        _textRuns.AddSpace();
                    }
                    else if (!isInvisibleFormatMark)
                    {
                        string unicode = _ext.EnableNormalization
                            ? TextUtil.NormalizeUnicode(glyph.Unicode)
                            : glyph.Unicode;
                        float[] transform = GetCurrentTextTransform(_glyphTransform);
                        double x = transform[4], y = transform[5];
                        double endX = x + ((vertical ? -transform[2] : transform[0]) * advance) / 1000;
                        double endY = y + ((vertical ? -transform[3] : transform[1]) * advance) / 1000;
                        double[] viewBox = _ext.ViewBox;
                        if (!string.IsNullOrEmpty(unicode) &&
                            (viewBox == null ||
                             (Math.Max(x, endX) >= viewBox[0] && Math.Min(x, endX) <= viewBox[2] &&
                              Math.Max(y, endY) >= viewBox[1] && Math.Min(y, endY) <= viewBox[3])))
                        {
                            EnsureTextStyle();
                            if (rise == null)
                            {
                                rise = GetTextRiseOffset(transform);
                            }
                            if (axisSign < 0)
                            {
                                transform[0] = -transform[0];
                                transform[1] = -transform[1];
                            }
                            _textRuns.AddGlyph(loadedName, transform, rise, unicode, extent, charSpacingUnits, spaceWidth,
                                vertical);
                        }
                    }
                    AdvanceTextMatrix((advance * fontSize) / 1000 + spacing, vertical);
                }
            }

            private void CloseMarkedContent(int level)
            {
                while (_markedContentStack.Count > level)
                {
                    TextMarkedContent marker = _markedContentStack[_markedContentStack.Count - 1];
                    _markedContentStack.RemoveAt(_markedContentStack.Count - 1);
                    if (marker != null)
                    {
                        _textRuns.Flush();
                        _textContent.Items.Add(new TextMarkedContent { Type = "endMarkedContent" });
                        if (marker.Tag == "Artifact")
                        {
                            _textRuns.ArtifactDepth--;
                        }
                    }
                }
            }

            public void CloseContent()
            {
                CloseMarkedContent(0);
                _textRuns.Flush();
            }

            public void Run(BaseStream stream)
            {
                var preprocessor = new EvaluatorPreprocessor(stream, _self.Xref, _stateManager);
                Dict xobjs = null;
                var emptyXObjectCache = new LocalImageCache<string>();
                var emptyGStateCache = new LocalGStateCache();
                var showSpacedTextBuffer = new System.Text.StringBuilder();

                while (preprocessor.Read())
                {
                    // preprocessor.Read() already handles save, restore and transform operations, so we don't need to
                    // worry about them here.
                    _textState = _stateManager.TextState;
                    int fn = preprocessor.Fn;
                    List<object> args = preprocessor.Args;
                    TextState textState = _textState;

                    switch (fn)
                    {
                        case Ops.SetFont:
                        {
                            var fontName = args[0] as Name;
                            HandleSetFont(fontName != null ? fontName.Value : null, null, Num(args[1]));
                            break;
                        }
                        case Ops.SetTextRise:
                            textState.TextRise = Num(args[0]);
                            break;
                        case Ops.SetHScale:
                            textState.TextHScale = Num(args[0]) / 100;
                            break;
                        case Ops.SetLeading:
                            textState.Leading = Num(args[0]);
                            break;
                        case Ops.SetLeadingMoveText:
                            textState.Leading = -Num(args[1]);
                            MoveText(Num(args[0]), Num(args[1]));
                            break;
                        case Ops.MoveText:
                            MoveText(Num(args[0]), Num(args[1]));
                            break;
                        case Ops.NextLine:
                            MoveText(0, -textState.Leading);
                            break;
                        case Ops.SetTextMatrix:
                            textState.SetTextLineMatrix(EvalUtil.ToDoubles(args));
                            ResetTextMatrix();
                            break;
                        case Ops.SetCharSpacing:
                            textState.CharSpacing = Num(args[0]);
                            break;
                        case Ops.SetWordSpacing:
                            textState.WordSpacing = Num(args[0]);
                            break;
                        case Ops.BeginText:
                            textState.SetTextLineMatrix(EvalUtil.IdentityMatrix);
                            ResetTextMatrix();
                            _textMarkedContentLevel = _markedContentStack.Count;
                            break;
                        case Ops.EndText:
                            if (_textMarkedContentLevel != null)
                            {
                                CloseMarkedContent(_textMarkedContentLevel.Value);
                            }
                            _textMarkedContentLevel = null;
                            break;
                        case Ops.ShowSpacedText:
                        {
                            if (textState.Font == null)
                            {
                                _self.EnsureStateFont(textState);
                                continue;
                            }

                            double spaceFactor = ((IsVertical(textState.Font) ? 1 : -1) * textState.FontSize) / 1000;
                            var items = args[0] as List<object>;
                            if (items != null)
                            {
                                foreach (object item in items)
                                {
                                    if (item is string)
                                    {
                                        showSpacedTextBuffer.Append((string)item);
                                    }
                                    else if (PdfNumber.IsNumber(item) && PdfNumber.ToDouble(item) != 0)
                                    {
                                        // PDF Specification 5.3.2 states: The number is expressed in thousandths of a
                                        // unit of text space. This amount is subtracted from the current horizontal or
                                        // vertical coordinate, depending on the writing mode. In the default coordinate
                                        // system, a positive adjustment has the effect of moving the next glyph painted
                                        // either to the left or down by the given amount.
                                        string str = showSpacedTextBuffer.ToString();
                                        showSpacedTextBuffer.Length = 0;
                                        BuildTextRun(str, PdfNumber.ToDouble(item) * spaceFactor);
                                    }
                                }
                            }

                            if (showSpacedTextBuffer.Length > 0)
                            {
                                string str = showSpacedTextBuffer.ToString();
                                showSpacedTextBuffer.Length = 0;
                                BuildTextRun(str, 0);
                            }
                            break;
                        }
                        case Ops.ShowText:
                            if (textState.Font == null)
                            {
                                _self.EnsureStateFont(textState);
                                continue;
                            }
                            BuildTextRun(args[0] as string, 0);
                            break;
                        case Ops.NextLineShowText:
                        case Ops.NextLineSetSpacingShowText:
                            if (textState.Font == null)
                            {
                                _self.EnsureStateFont(textState);
                                continue;
                            }
                            if (fn == Ops.NextLineSetSpacingShowText)
                            {
                                textState.WordSpacing = Num(args[0]);
                                textState.CharSpacing = Num(args[1]);
                            }
                            MoveText(0, -textState.Leading);
                            BuildTextRun(args[args.Count - 1] as string, 0);
                            break;
                        case Ops.PaintXObject:
                        {
                            _textRuns.Flush();
                            xobjs = xobjs ?? (_resources.Get("XObject") as Dict ?? Dict.Empty);

                            var xobjName = args[0] as Name;
                            bool isValidName = xobjName != null;
                            string name = isValidName ? xobjName.Value : null;

                            if (isValidName && emptyXObjectCache.GetByName(name) != null)
                            {
                                break;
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
                                    if (emptyXObjectCache.GetByRef(xobjRef) != null)
                                    {
                                        break;
                                    }

                                    if (_self._context.GlobalImageCache.GetData(xobjRef, _self._pageIndex) != null)
                                    {
                                        break;
                                    }

                                    xobj = _self.Xref.Fetch(xobjRef);
                                }

                                var xobjStream = xobj as BaseStream;
                                if (xobjStream == null)
                                {
                                    throw new FormatError("XObject should be a stream");
                                }
                                Dict dict = xobjStream.Dict;

                                var type = dict.Get("Subtype") as Name;
                                if (type == null)
                                {
                                    throw new FormatError("XObject should have a Name subtype");
                                }

                                if (type.Value != "Form")
                                {
                                    emptyXObjectCache.Set(name, RefOf(dict.ObjId), "1");
                                    break;
                                }

                                // Use a new `StateManager` to prevent incorrect positioning of textItems *after* the
                                // Form XObject, since errors in the data can otherwise prevent `restore` operators from
                                // executing.
                                var xObjStateManager = new StateManager(_stateManager.State.CloneState());

                                double[] matrix = EvalUtil.LookupMatrix(dict.GetArray("Matrix"), null);
                                if (matrix != null)
                                {
                                    xObjStateManager.Transform(EvalUtil.ToBoxedDoubles(matrix));
                                }

                                var localResources = dict.Get("Resources") as Dict;
                                // MCIDs are local to a form XObject having /StructParents.
                                bool hasLocalMcids = PdfNumber.IsInteger(dict.Get("StructParents")) && dict.ObjId != null;

                                int itemCount = _textContent.Items.Count;
                                _self.GetTextContentCore(xobjStream, localResources ?? _resources, xObjStateManager, _ext,
                                    _seenRefs, hasLocalMcids ? "_x" + dict.ObjId : _markedContentScope);
                                if (_textContent.Items.Count == itemCount)
                                {
                                    emptyXObjectCache.Set(name, RefOf(dict.ObjId), "1");
                                }
                            }
                            catch (MissingDataException)
                            {
                                throw;
                            }
                            catch (Exception reason)
                            {
                                if (_self._ignoreErrors)
                                {
                                    // Error(s) in the XObject -- allow text-extraction to continue.
                                    PdfLog.Warn("getTextContent - ignoring XObject: \"" + reason.Message + "\".");
                                    break;
                                }
                                throw;
                            }
                            break;
                        }
                        case Ops.SetGState:
                        {
                            var gsName = args[0] as Name;
                            bool isValidName = gsName != null;
                            string name = isValidName ? gsName.Value : null;

                            if (isValidName && emptyGStateCache.GetByName(name) != null)
                            {
                                break;
                            }

                            try
                            {
                                if (!isValidName)
                                {
                                    throw new FormatError("GState must be referred to by name.");
                                }

                                var extGState = _resources.Get("ExtGState") as Dict;
                                if (extGState == null)
                                {
                                    throw new FormatError("ExtGState should be a dictionary.");
                                }

                                var gState = extGState.Get(name) as Dict;
                                if (gState == null)
                                {
                                    throw new FormatError("GState should be a dictionary.");
                                }

                                var gStateFont = gState.Get("Font") as List<object>;
                                if (gStateFont == null)
                                {
                                    emptyGStateCache.Set(name, gState.ObjId, new List<object>());
                                    break;
                                }
                                _textRuns.Flush();

                                HandleSetFont(null, gStateFont[0], Num(gStateFont[1]));
                            }
                            catch (MissingDataException)
                            {
                                throw;
                            }
                            catch (Exception reason)
                            {
                                if (_self._ignoreErrors)
                                {
                                    // Error(s) in the ExtGState -- allow text-extraction to continue.
                                    PdfLog.Warn("getTextContent - ignoring ExtGState: \"" + reason.Message + "\".");
                                    break;
                                }
                                throw;
                            }
                            break;
                        }
                        case Ops.BeginMarkedContent:
                        case Ops.BeginMarkedContentProps:
                        {
                            bool hasProps = fn == Ops.BeginMarkedContentProps;
                            Dict props = hasProps ? EvaluatorUtils.GetMarkedContentProps(args[1], _resources) : null;
                            object mcid = EnableMarkedContent && props != null ? props.Get("MCID") : null;
                            var tagName = args[0] as Name;
                            string tag = tagName != null ? tagName.Value : null;
                            bool hasMcid = PdfNumber.IsInteger(mcid);
                            bool isArtifact = tag == "Artifact";
                            // The text layer uses markers for structure content and artifacts.
                            bool emitMarkedContent = EnableMarkedContent && (hasMcid || isArtifact);
                            TextMarkedContent marker = null;
                            if (emitMarkedContent)
                            {
                                _textRuns.Flush();
                                if (isArtifact)
                                {
                                    _textRuns.ArtifactDepth++;
                                }
                                string pageObjId = _ext.Options.PageObjId ??
                                    "p" + _self._pageIndex.ToString(CultureInfo.InvariantCulture);
                                marker = hasProps
                                    ? new TextMarkedContent
                                    {
                                        Type = "beginMarkedContentProps",
                                        Id = hasMcid
                                            ? pageObjId + _markedContentScope + "_mc" +
                                              PdfNumber.ToInt(mcid).ToString(CultureInfo.InvariantCulture)
                                            : null,
                                        Tag = tag,
                                    }
                                    : new TextMarkedContent { Type = "beginMarkedContent", Tag = tag };
                                _textContent.Items.Add(marker);
                            }
                            _markedContentStack.Add(marker);
                            break;
                        }
                        case Ops.EndMarkedContent:
                            // Ignore unmatched EMC operators (issue 15629).
                            CloseMarkedContent(Math.Max(0, _markedContentStack.Count - 1));
                            break;
                    }
                }
                CloseContent();
            }
        }
    }
}
