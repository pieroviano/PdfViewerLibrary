// Ported from pdf.js src/core/annotation.js (ButtonWidgetAnnotation: #getAppearanceValue, #getOperatorListForAppearance,
// getOperatorList, #getZapfDingbatsWidth, #getCaptionMark, #setAppearances, #createAppearance, fallbackFontDict)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: a check box or radio button is drawn with its on or off appearance stream chosen from the value in the
// form store (not from /AS). A widget without the stream it needs (no /AP, or /NeedAppearances) gets a generated one:
// the border and background of /MK and a ZapfDingbats mark (the /MK /CA character, else a check mark or a disc).
// Left out: the HTML display layer variants (separate checked/unchecked canvases) and the flattened appearance.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Forms
{
    public partial class WidgetAnnotation
    {
        private sealed class ButtonAppearances
        {
            public BaseStream Checked;
            public BaseStream Unchecked;
        }

        private ButtonAppearances _buttonAppearances;
        private static Dict _fallbackFontDict;

        /// <summary>pdf.js fallbackFontDict: ZapfDingbats as an in-memory font (not written to a file).</summary>
        internal static Dict FallbackFontDict
        {
            get
            {
                if (_fallbackFontDict == null)
                {
                    var dict = new Dict();
                    dict.Set("BaseFont", Name.Get("ZapfDingbats"));
                    dict.Set("Type", Name.Get("FallbackType"));
                    dict.Set("Subtype", Name.Get("FallbackType"));
                    dict.Set("Encoding", Name.Get("ZapfDingbatsEncoding"));
                    _fallbackFontDict = dict;
                }
                return _fallbackFontDict;
            }
        }

        // The width of a ZapfDingbats character code, 0 when there is no such glyph (pdf.js #getZapfDingbatsWidth).
        private static int GetZapfDingbatsWidth(char ch)
        {
            string[] encoding = Encodings.ZapfDingbatsEncoding;
            if (ch >= encoding.Length) return 0;
            string glyphName = encoding[ch];
            object metrics;
            if (glyphName == null || !FontMetrics.GetMetrics().TryGetValue("ZapfDingbats", out metrics)) return 0;
            var widths = metrics as Dictionary<string, int>;
            int width;
            return widths != null && widths.TryGetValue(glyphName, out width) ? width : 0;
        }

        // /MK /CA uses ZapfDingbats character codes, e.g. "H" for a star (pdf.js #getCaptionMark).
        private char? GetCaptionMark()
        {
            var mk = Dict.Get("MK") as Dict;
            var caption = mk != null ? mk.Get("CA") as string : null;
            if (caption == null) return null;
            string text = PdfStringUtils.StringToPdfString(caption);
            if (text.Length == 0) return null;
            return GetZapfDingbatsWidth(text[0]) != 0 ? (char?)text[0] : null;
        }

        /// <summary>The streams drawn for the checked and unchecked state (pdf.js #setAppearances): the stored ones, else generated ones.</summary>
        internal void GetButtonStreams(ButtonWidgetAnnotation button, out BaseStream checkedStream, out BaseStream uncheckedStream)
        {
            ButtonAppearances cached = _buttonAppearances;
            if (cached == null)
            {
                BaseStream checkedAp = null, uncheckedAp = null;
                var ap = Dict.Get("AP") as Dict;
                var normal = ap != null ? ap.Get("N") as Dict : null;
                if (normal != null && !NeedAppearances)
                {
                    // Regenerate both states when /NeedAppearances is set.
                    if (button.OnStateName != null) checkedAp = normal.Get(button.OnStateName) as BaseStream;
                    uncheckedAp = normal.Get("Off") as BaseStream;
                }
                char mark = GetCaptionMark() ?? (button.CheckBox ? '\x33' : '\x6C');

                cached = new ButtonAppearances();
                bool hasChecked = checkedAp != null;
                cached.Checked = hasChecked ? checkedAp : CreateButtonAppearance(button, mark, true);
                cached.Unchecked = uncheckedAp;
                if (!hasChecked && cached.Unchecked == null) cached.Unchecked = CreateButtonAppearance(button, mark, false);
                _buttonAppearances = cached;
            }
            checkedStream = cached.Checked;
            uncheckedStream = cached.Unchecked;
        }

        /// <summary>pdf.js #createAppearance: the generated stream of a state (null for an unchecked state without border and background).</summary>
        private BaseStream CreateButtonAppearance(ButtonWidgetAnnotation button, char mark, bool isChecked)
        {
            int rotation = Rotation;
            double width = rotation % 180 == 0 ? Width : Height;
            double height = rotation % 180 == 0 ? Height : Width;

            // Use round borders and backgrounds for disc-style radio buttons.
            bool isCircle = button.RadioButton && mark == '\x6C';
            string appearance = GetBorderAndBackgroundAppearances(null, isCircle);
            if (isChecked)
            {
                DefaultAppearanceData da = GetDefaultAppearanceData();
                // Leave a margin when autosizing the mark.
                const double fontRatio = 0.8;
                double fontSize = da.FontSize != 0 ? da.FontSize : Math.Min(width, height) * fontRatio;

                // Approximate the glyph height as 0.705 em for vertical centering.
                double glyphWidth = GetZapfDingbatsWidth(mark) / 1000.0 * fontSize;
                string xShift = FormUtils.NumberToString((width - glyphWidth) / 2);
                string yShift = FormUtils.NumberToString((height - 0.705 * fontSize) / 2);
                string color = DefaultAppearanceUtils.GetPdfColor(da.FontColor, true);
                appearance += "BT /PdfJsZaDb " + Fonts.JsNumber.ToString(fontSize) + " Tf " + color + " " + xShift + " " + yShift
                    + " Td (" + PdfSerializerEscape(mark.ToString()) + ") Tj ET";
            }
            else if (appearance.Length == 0)
            {
                return null;
            }
            appearance = "q " + appearance + " Q";

            var dict = new Dict(Page.Xref);
            dict.Set("FormType", 1);
            dict.Set("Subtype", Name.Get("Form"));
            dict.Set("Type", Name.Get("XObject"));
            dict.Set("BBox", new List<object> { 0.0, 0.0, width, height });
            double[] matrix = GetRotationMatrix(null);
            dict.Set("Matrix", new List<object> { matrix[0], matrix[1], matrix[2], matrix[3], matrix[4], matrix[5] });
            dict.Set("Length", appearance.Length);

            var resources = new Dict(Page.Xref);
            var font = new Dict(Page.Xref);
            font.Set("PdfJsZaDb", FallbackFontDict);
            resources.Set("Font", font);
            dict.Set("Resources", resources);
            return new StringStream(appearance, dict);
        }

        // Null to use the stored appearance, otherwise the checked state (pdf.js #getAppearanceValue).
        internal bool? GetAppearanceValue(ButtonWidgetAnnotation button, FormValueEntry entry)
        {
            object value = entry != null ? entry.Value : null;
            bool hasStored = Appearance != null && !NeedAppearances;
            if (value == null && hasStored) return null;
            if (value is bool) return (bool)value;
            return button.IsChecked;
        }

        private OperatorList GetButtonOperatorList(ButtonWidgetAnnotation button, PartialEvaluator evaluator, RenderingIntent intent)
        {
            if (button.PushButton) return base.GetOperatorList(evaluator, intent);

            FormValueEntry entry = Form != null ? Form.GetEntry(Id) : null;
            bool? value = GetAppearanceValue(button, entry);
            if (value == null)
            {
                if (NeedAppearances) return null;
                return base.GetOperatorList(evaluator, intent);
            }

            BaseStream checkedStream, uncheckedStream;
            GetButtonStreams(button, out checkedStream, out uncheckedStream);
            BaseStream appearance = value.Value ? checkedStream : uncheckedStream;
            if (appearance == null) return null;

            double[] matrixOverride = entry != null && entry.Rotation.HasValue && entry.Rotation.Value != 0 ? GetRotationMatrix(entry) : null;
            return DrawAppearanceStream(evaluator, appearance, matrixOverride);
        }

        /// <summary>The operator list of an appearance stream at the widget rectangle (as Annotation.GetOperatorList, for a given stream).</summary>
        internal OperatorList DrawAppearanceStream(PartialEvaluator evaluator, BaseStream appearance, double[] matrixOverride)
        {
            Dict appearanceDict = appearance.Dict ?? new Dict();
            var resources = appearanceDict.Get("Resources") as Dict;
            double[] bbox = LookupBox(appearanceDict.GetArray("BBox"), new[] { 0, 0, Width, Height });
            double[] matrix = matrixOverride ?? EvalUtil.LookupMatrix(appearanceDict.GetArray("Matrix"), new double[] { 1, 0, 0, 1, 0, 0 });
            double[] transform = GetTransformMatrix(Rect, bbox, matrix);

            var opList = new OperatorList();
            if (OptionalContent != null) opList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", OptionalContent });
            opList.AddOp(Ops.BeginAnnotation, new object[] { Id, Rect, transform, matrix, false });
            var initialState = new EvalState();
            initialState.Ctm = EvalUtil.Transform(transform, matrix);
            appearance.Reset();
            try
            {
                evaluator.GetOperatorList(appearance, resources, opList, initialState, this is ButtonWidgetAnnotation ? FallbackFontDict : null, null);
            }
            finally
            {
                appearance.Reset();
            }
            opList.AddOp(Ops.EndAnnotation);
            if (OptionalContent != null) opList.AddOp(Ops.EndMarkedContent);
            return opList;
        }

        private static double[] LookupBox(object arr, double[] fallback)
        {
            if (!DocumentUtils.IsNumberArray(arr, 4)) return fallback;
            var l = (List<object>)arr;
            return new[] { PdfNumber.ToDouble(l[0]), PdfNumber.ToDouble(l[1]), PdfNumber.ToDouble(l[2]), PdfNumber.ToDouble(l[3]) };
        }
    }
}
