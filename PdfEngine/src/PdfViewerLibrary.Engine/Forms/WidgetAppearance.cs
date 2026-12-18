// Ported from pdf.js src/core/annotation.js (WidgetAnnotation: getRotationMatrix, getBorderAndBackgroundAppearances,
// getOperatorList, _ensureDefaultAppearance, _getAppearance, _getFontData, _getTextWidth, _computeFontSize, _renderText,
// _getSaveFieldResources) and src/core/default_appearance.js (see DefaultAppearance.cs) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: generates the appearance of a widget whose value was set through AcroForm.SetValue (or of every widget
// with a value when the AcroForm has /NeedAppearances true), and draws it in place of the stored /AP. The multi-line,
// comb, choice and button parts are in WidgetAppearance.Text.cs, .Choice.cs and .Button.cs.
//
// Left out: the annotation storage (the value store of FormValues.cs plays its role: only the value and rotation of an
// entry are used, not formattedValue, noView or noPrint), the XFA datasets values, the HTML display layer paths of
// getOperatorList (ANNOTATIONS_FORMS, separate canvases), the worker/task plumbing, the flattener.
// Deviations: (1) text that the field font cannot encode is drawn through a FakeUnicodeFont (see FakeUnicodeFont.cs) for
// display and print, the sans-serif widths come from the Helvetica metrics instead of a canvas; for saving no appearance
// is written and /NeedAppearances is set, as in pdf.js. (2) The dictionaries of the field resources are never changed:
// the fake font goes into a copy. (3) An empty choice value does not trip an assertion, it gives an empty appearance.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>The value (and rotation) of a widget that was changed through the form API (pdf.js annotationStorage entry).</summary>
    internal sealed class FormValueEntry
    {
        /// <summary>A string (text, combo, list), a bool (check box, radio button: on or off) or a string[] (multiple selection).</summary>
        public object Value;

        /// <summary>Preferred option indices of a choice (duplicated export values, pdf.js issue 22720).</summary>
        public int[] Indices;

        /// <summary>A rotation (0, 90, 180, 270) that replaces /MK /R.</summary>
        public int? Rotation;
    }

    /// <summary>A generated appearance: the content stream text, or "write /NeedAppearances instead".</summary>
    internal sealed class AppearanceResult
    {
        public string Content;

        /// <summary>The text cannot be encoded by the field font and the appearance is for saving: no appearance is written.</summary>
        public bool NeedAppearances;

        /// <summary>The resources to draw <see cref="Content"/> with when they differ from the merged field resources (fake font), else null.</summary>
        public Dict Resources;
    }

    /// <summary>The font of an appearance: the engine font (or the stand-in of a font that failed to load).</summary>
    internal sealed class AppearanceFont
    {
        private readonly IPdfFont _font;
        private readonly Font _real;

        public AppearanceFont(IPdfFont font)
        {
            _font = font;
            _real = font as Font;
        }

        public double Ascent { get { return _real != null ? _real.Ascent : double.NaN; } }

        public double Descent { get { return _real != null ? _real.Descent : double.NaN; } }

        public List<string> EncodeString(string str) { return _font.EncodeString(str); }

        public List<Glyph> CharsToGlyphs(string chars) { return _font.CharsToGlyphs(chars); }

        public List<int[]> GetCharPositions(string chars)
        {
            if (_real != null) return _real.GetCharPositions(chars);
            var positions = new List<int[]>();
            for (int i = 0; i < chars.Length; i++) positions.Add(new[] { i, i + 1 });
            return positions;
        }

        /// <summary>pdf.js _getTextWidth: the width of the string at font size 1.</summary>
        public double GetTextWidth(string text)
        {
            double sum = 0;
            foreach (Glyph g in CharsToGlyphs(text)) sum += g.Width;
            return sum / 1000;
        }
    }

    public partial class WidgetAnnotation
    {
        private static readonly Regex Eol = new Regex("\r\n?|\n", RegexOptions.CultureInvariant);
        private static readonly Regex FirstEol = new Regex("\r\n?|\n", RegexOptions.CultureInvariant);

        private DefaultAppearanceData _defaultAppearanceData;
        private string _defaultAppearanceText;
        private readonly object _daLock = new object();

        /// <summary>The form document default says the viewer must generate the appearances (/NeedAppearances true).</summary>
        internal bool NeedAppearances { get { return Form != null && Form.NeedAppearances; } }

        /// <summary>Text and choice widgets have generated appearances.</summary>
        internal bool HasText { get { return this is TextWidgetAnnotation || this is ChoiceWidgetAnnotation; } }

        /// <summary>The parsed /DA (font name and size, colour); a copy of it, so callers can change it.</summary>
        internal DefaultAppearanceData GetDefaultAppearanceData()
        {
            lock (_daLock)
            {
                if (_defaultAppearanceData == null)
                {
                    _defaultAppearanceData = DefaultAppearanceUtils.Parse(DefaultAppearance, Page.Xref);
                    _defaultAppearanceText = DefaultAppearance;
                }
                return _defaultAppearanceData.Clone();
            }
        }

        /// <summary>The /DA string (as it is in the file; "" when there is none until <see cref="EnsureDefaultAppearance"/>).</summary>
        internal string DefaultAppearanceString
        {
            get
            {
                GetDefaultAppearanceData();
                return _defaultAppearanceText;
            }
        }

        /// <summary>pdf.js _ensureDefaultAppearance: a widget without /DA gets Helvetica, auto size, black.</summary>
        internal void EnsureDefaultAppearance()
        {
            lock (_daLock)
            {
                GetDefaultAppearanceData();
                if (!string.IsNullOrEmpty(_defaultAppearanceText)) return;
                // DA is required. If Helvetica is missing, the evaluator supplies a font.
                _defaultAppearanceData = new DefaultAppearanceData { FontName = "Helvetica", FontSize = 0 };
                _defaultAppearanceText = DefaultAppearanceUtils.Create(_defaultAppearanceData);
            }
        }

        private int EffectiveRotation(FormValueEntry entry)
        {
            return entry != null && entry.Rotation.HasValue ? entry.Rotation.Value : Rotation;
        }

        /// <summary>pdf.js getRotationMatrix.</summary>
        internal double[] GetRotationMatrix(FormValueEntry entry)
        {
            int rotation = EffectiveRotation(entry);
            return rotation == 0 ? FormUtils.IdentityMatrix : FormUtils.GetRotationMatrix(rotation, Width, Height);
        }

        /// <summary>pdf.js getBorderAndBackgroundAppearances: the content that paints the /MK background and border.</summary>
        internal string GetBorderAndBackgroundAppearances(FormValueEntry entry, bool isCircle)
        {
            int rotation = EffectiveRotation(entry);
            if (BackgroundColor == null && BorderColor == null) return string.Empty;
            double width, height;
            if (rotation == 0 || rotation == 180) { width = Width; height = Height; }
            else { width = Height; height = Width; }
            // A border color without border entries defaults to a one-point stroke.
            double borderWidth = 0;
            if (BorderColor != null)
            {
                borderWidth = BorderStyle.Width != 0 ? BorderStyle.Width : (NoBorderEntries ? 1 : 0);
            }

            string path;
            if (isCircle)
            {
                // Inset the circle by half the stroke width to keep it inside the bbox.
                double r = (Math.Min(width, height) - borderWidth) / 2;
                double k = r * (4.0 / 3) * Math.Tan(Math.PI / 8);
                double cx = width / 2, cy = height / 2;
                Func<double, double, string> p = (x, y) => FormUtils.NumberToString(x) + " " + FormUtils.NumberToString(y);
                path = p(cx + r, cy) + " m "
                    + p(cx + r, cy + k) + " " + p(cx + k, cy + r) + " " + p(cx, cy + r) + " c "
                    + p(cx - k, cy + r) + " " + p(cx - r, cy + k) + " " + p(cx - r, cy) + " c "
                    + p(cx - r, cy - k) + " " + p(cx - k, cy - r) + " " + p(cx, cy - r) + " c "
                    + p(cx + k, cy - r) + " " + p(cx + r, cy - k) + " " + p(cx + r, cy) + " c h";
            }
            else
            {
                path = "0 0 " + JsNumber.ToString(width) + " " + JsNumber.ToString(height) + " re";
            }

            string str = string.Empty;
            if (BackgroundColor != null)
            {
                str = DefaultAppearanceUtils.GetPdfColor(BackgroundColor, true) + " " + path + " f ";
            }
            if (borderWidth > 0)
            {
                str += JsNumber.ToString(borderWidth) + " w " + DefaultAppearanceUtils.GetPdfColor(BorderColor, false) + " " + path + " S ";
            }
            return str;
        }

        /// <summary>The fonts are loaded without a worker: pdf.js _getFontData (loadFont by name, falling back to Helvetica).</summary>
        internal AppearanceFont GetFontData(string fontName, Dict resources)
        {
            TranslatedFont translated = EvaluatorContext.For(Page.Catalog).FontLoader.LoadFont(
                string.IsNullOrEmpty(fontName) ? null : fontName, null, resources);
            return new AppearanceFont(translated.Font);
        }

        /// <summary>
        /// The appearance content for the value of <paramref name="entry"/> (pdf.js _getAppearance); null when the stored
        /// appearance is to be used. <paramref name="forSave"/> is the SAVE intent: a text the font cannot encode asks for /NeedAppearances.
        /// </summary>
        internal AppearanceResult GetAppearance(FormValueEntry entry, bool forSave)
        {
            var choice = this as ChoiceWidgetAnnotation;
            if (choice != null && !choice.Combo) return GetListAppearance(choice, entry);
            if (!HasText) return null;
            return GetTextAppearance(entry, forSave);
        }

        // ---- drawing ----

        /// <summary>
        /// pdf.js WidgetAnnotation.getOperatorList: with a value set through the form API (or /NeedAppearances) the generated
        /// appearance is drawn instead of the stored one. Untouched widgets keep their /AP.
        /// </summary>
        internal override OperatorList GetOperatorList(PartialEvaluator evaluator, RenderingIntent intent)
        {
            var button = this as ButtonWidgetAnnotation;
            if (button != null) return GetButtonOperatorList(button, evaluator, intent);
            if (!HasText) return base.GetOperatorList(evaluator, intent);

            FormValueEntry entry = Form != null ? Form.GetEntry(Id) : null;
            AppearanceResult result = GetAppearance(entry, false);
            if (Appearance != null && result == null) return base.GetOperatorList(evaluator, intent);

            // Even if there is an appearance stream, ignore it. This is the behaviour used by Adobe Reader.
            // Without /DA (and none ensured while building the content) nothing is drawn, not even the empty-value content (pdf.js: !this._defaultAppearance).
            if (string.IsNullOrEmpty(DefaultAppearanceString) || result == null || result.Content == null) return new OperatorList();
            return DrawContent(evaluator, new StringStream(result.Content), result.Resources ?? MergedResources, GetRotationMatrix(entry));
        }

        /// <summary>The operator list of a content string drawn at the widget rectangle (BBox [0 0 w h], no matrix).</summary>
        internal OperatorList DrawContent(PartialEvaluator evaluator, BaseStream stream, Dict resources, double[] rotationMatrix)
        {
            double[] matrix = { 1, 0, 0, 1, 0, 0 };
            double[] bbox = { 0, 0, Width, Height };
            double[] transform = GetTransformMatrix(Rect, bbox, matrix);

            var opList = new OperatorList();
            if (OptionalContent != null) opList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", OptionalContent });
            opList.AddOp(Ops.BeginAnnotation, new object[] { Id, Rect, transform, rotationMatrix, false });
            var initialState = new EvalState();
            initialState.Ctm = EvalUtil.Transform(transform, rotationMatrix);
            evaluator.GetOperatorList(stream, resources, opList, initialState, null, null);
            opList.AddOp(Ops.EndAnnotation);
            if (OptionalContent != null) opList.AddOp(Ops.EndMarkedContent);
            return opList;
        }

        // ---- font size and text placement ----

        private static double RoundWithTwoDigits(double x) { return Math.Floor(x * 100) / 100; }

        /// <summary>The state of one line of a multi-line text while computing the font size.</summary>
        internal sealed class SplitCache
        {
            public string Line;
            public List<Glyph> Glyphs;
            public List<int[]> Positions;
        }

        /// <summary>
        /// pdf.js _computeFontSize: the default appearance string to use, the font size and the line height. A font size
        /// of 0 in the /DA is computed from the height (and the width for one line).
        /// </summary>
        internal string ComputeFontSize(double height, double width, string text, AppearanceFont font, int lineCount, double maxWidth,
            DefaultAppearanceData da, string defaultAppearance, out double fontSize, out double lineHeightResult)
        {
            fontSize = da.FontSize;
            double lineHeight = (fontSize != 0 ? fontSize : 12) * FormUtils.LineFactor;
            double numberOfLines = JsNumber.Round(height / lineHeight);

            if (fontSize == 0)
            {
                // A zero value for size means that the font shall be auto-sized: its size shall be computed as a
                // function of the height of the annotation rectangle (see 12.7.3.3).
                if (lineCount == -1)
                {
                    // Get the text width for a font size of 1.
                    double textWidth = font.GetTextWidth(text);
                    // width / textWidth is the max font size to fit the width. height / LINE_FACTOR is the max font size to fit the height.
                    fontSize = RoundWithTwoDigits(Math.Min(height / FormUtils.LineFactor, width / textWidth));
                    numberOfLines = 1;
                }
                else
                {
                    string[] lines = Eol.Split(text);
                    var cachedLines = new List<SplitCache>();
                    foreach (string line in lines)
                    {
                        string encoded = string.Concat(font.EncodeString(line));
                        cachedLines.Add(new SplitCache { Line = encoded, Glyphs = font.CharsToGlyphs(encoded), Positions = font.GetCharPositions(encoded) });
                    }

                    // Return true when the text doesn't fit the given height.
                    Func<double, bool> isTooBig = fsize =>
                    {
                        double totalHeight = 0;
                        foreach (SplitCache cache in cachedLines)
                        {
                            List<string> chunks = SplitLine(null, font, fsize, width, maxWidth, cache);
                            totalHeight += chunks.Count * fsize;
                            if (totalHeight > height) return true;
                        }
                        return false;
                    };

                    // Hard to guess how many lines there are: compute a fake number of lines based on height and a font
                    // size equal to 12 (the default font size in Acrobat), then adjust the font size to what we have really.
                    numberOfLines = Math.Max(numberOfLines, lineCount);
                    Func<double, double> getFontSize = n => RoundWithTwoDigits(height / n / FormUtils.LineFactor);

                    if (height > 0 && isTooBig(getFontSize(numberOfLines)))
                    {
                        // Smaller font sizes cannot increase the wrapped text height. Find the first fitting line count
                        // with exponential and binary searches (bug 2069428).
                        double low = numberOfLines, high = 2 * numberOfLines;
                        while (isTooBig(getFontSize(high)))
                        {
                            low = high;
                            high *= 2;
                        }
                        while (high - low > 1)
                        {
                            double mid = Math.Floor((low + high) / 2);
                            if (isTooBig(getFontSize(mid))) low = mid;
                            else high = mid;
                        }
                        numberOfLines = high;
                    }
                    fontSize = getFontSize(numberOfLines);
                }

                defaultAppearance = DefaultAppearanceUtils.Create(new DefaultAppearanceData
                {
                    FontSize = fontSize,
                    FontName = da.FontName,
                    FontColor = da.FontColor,
                });
            }

            lineHeightResult = height / numberOfLines;
            return defaultAppearance;
        }

        /// <summary>pdf.js _renderText: one "x y Td (text) Tj" with the shift of the alignment relative to the previous one.</summary>
        internal static string RenderText(string text, AppearanceFont font, double fontSize, double totalWidth, int? alignment,
            ref double prevShift, double hPadding, double vPadding)
        {
            // TODO in pdf.js: take into account how the text is rendered (ligatures of Arabic text).
            double shift;
            if (alignment == 1)
            {
                double width = font.GetTextWidth(text) * fontSize;
                shift = (totalWidth - width) / 2;
            }
            else if (alignment == 2)
            {
                double width = font.GetTextWidth(text) * fontSize;
                shift = totalWidth - width - hPadding;
            }
            else
            {
                shift = hPadding;
            }
            string shiftStr = FormUtils.NumberToString(shift - prevShift);
            prevShift = shift;
            return shiftStr + " " + FormUtils.NumberToString(vPadding) + " Td (" + PdfSerializerEscape(text) + ") Tj";
        }

        internal static string PdfSerializerEscape(string s)
        {
            return Writing.PdfSerializer.EscapeString(s);
        }

        // ---- saving ----

        /// <summary>
        /// pdf.js _getSaveFieldResources: the resources of the saved appearance stream. The field's own resources (or the
        /// appearance's) when they have the /DA font, else a copy of them with that font taken from the AcroForm /DR.
        /// </summary>
        internal Dict GetSaveFieldResources(IXRef xref, string fontName)
        {
            Dict localResources = LocalResources;
            Dict appearanceResources = Appearance != null && Appearance.Dict != null ? Appearance.Dict.Get("Resources") as Dict : null;
            if (string.IsNullOrEmpty(fontName)) return localResources ?? Dict.Empty;

            foreach (Dict resources in new[] { localResources, appearanceResources })
            {
                if (resources == null) continue;
                var localFont = resources.Get("Font") as Dict;
                if (localFont != null && localFont.Has(fontName)) return resources;
            }
            Dict acroFormResources = AcroFormResources;
            if (acroFormResources != null)
            {
                var acroFormFont = acroFormResources.Get("Font") as Dict;
                if (acroFormFont != null && acroFormFont.Has(fontName))
                {
                    var subFontDict = new Dict(xref);
                    subFontDict.Set(fontName, acroFormFont.GetRaw(fontName));
                    var subResourcesDict = new Dict(xref);
                    subResourcesDict.Set("Font", subFontDict);
                    return Dict.Merge(xref, new object[] { subResourcesDict, localResources }, true);
                }
            }
            return localResources ?? Dict.Empty;
        }
    }
}
