// Ported from pdf.js src/core/annotation.js (WidgetAnnotation.getFlattenedAppearance, ChoiceWidgetAnnotation/TextWidgetAnnotation
// flattening through _getAppearance with the SAVE intent, ButtonWidgetAnnotation.getFlattenedAppearance) and src/core/flattener.js
// (#getAppearanceToFlatten, #copyObject) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: the appearance a widget shows now (the generated one for a changed field, the stored /AP /N chosen by /AS or
// by the value for buttons) as a form XObject that the page content can draw, with the matrix that places it at the widget
// rectangle. A stored appearance keeps its object (found by its /AP /N path); the degenerate BBox fallback is ported.
// Left out: the structure tree tags. Barcode (/PMD) widgets are kept by FormFlattener, as in pdf.js.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>The form XObject a widget is flattened into: an existing object (<see cref="StreamRef"/>) or a new stream.</summary>
    internal sealed class FlattenedAppearance
    {
        public Ref StreamRef;
        public BaseStream NewStream;
        public double[] Transform;
    }

    public partial class WidgetAnnotation
    {
        /// <summary>
        /// The appearance to draw. <paramref name="draw"/> false with a null result: nothing to draw but the widget can go
        /// (no appearance, or a button state without one); null with <paramref name="draw"/> true: the value cannot be drawn
        /// (the font cannot encode it), the widget is kept.
        /// </summary>
        internal FlattenedAppearance GetFlattenedAppearance(FormValueEntry entry, IXRef xref, out bool draw)
        {
            draw = true;
            BaseStream stream = null;
            bool stored = false;
            string stateName = null;
            var button = this as ButtonWidgetAnnotation;
            if (button != null)
            {
                if (button.PushButton)
                {
                    stream = Appearance;
                    stored = true;
                }
                else
                {
                    bool? value = GetAppearanceValue(button, entry);
                    if (value == null) { stream = Appearance; stored = true; }
                    else
                    {
                        BaseStream checkedStream, uncheckedStream;
                        GetButtonStreams(button, out checkedStream, out uncheckedStream);
                        stream = value.Value ? checkedStream : uncheckedStream;
                        stateName = value.Value ? button.OnStateName : "Off";
                        stored = !NeedAppearances && stream != null && stateName != null;
                        if (stream == null)
                        {
                            draw = false; // pdf.js: an empty form.
                            return null;
                        }
                    }
                }
            }
            else if (HasText)
            {
                AppearanceResult result = GetAppearance(entry, true);
                if (result == null) { stream = Appearance; stored = true; }
                else if (result.NeedAppearances || result.Content == null) return null; // The font cannot encode the value.
                else
                {
                    int rotation = entry != null && entry.Rotation.HasValue ? entry.Rotation.Value : Rotation;
                    stream = CreateAppearanceStream(result.Content, xref, entry, rotation);
                }
            }
            else
            {
                stream = Appearance;
                stored = true;
            }
            if (stream == null)
            {
                // Nothing is drawn for the widget on screen, so flattening it changes no pixel: the widget goes (pdf.js keeps it).
                draw = false;
                return null;
            }
            return Describe(stream, xref, stored ? FindStoredRef(stateName, xref) : null);
        }

        private FlattenedAppearance Describe(BaseStream stream, IXRef xref, Ref stored)
        {
            Dict dict = stream.Dict;
            double[] size = { 0, 0, Width, Height };
            double[] matrix = EvalUtil.LookupMatrix(dict != null ? dict.GetArray("Matrix") : null, new double[] { 1, 0, 0, 1, 0, 0 });
            double[] originalBBox = LookupBBox(dict != null ? dict.GetArray("BBox") : null);
            double[] bbox = originalBBox ?? size;
            double[] transform = GetTransformMatrix(Rect, bbox, matrix);

            // A degenerate box (zero width or height once transformed) is replaced by the rectangle size mapped back through the matrix.
            var box = new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity };
            Shading.ShadingUtil.AxialAlignedBoundingBox(bbox, matrix, box);
            bool replaced = false;
            if (box[0] == box[2] || box[1] == box[3])
            {
                replaced = true;
                double det = matrix[0] * matrix[3] - matrix[1] * matrix[2];
                double[] inverse = { matrix[3] / det, -matrix[1] / det, -matrix[2] / det, matrix[0] / det,
                    (matrix[2] * matrix[5] - matrix[4] * matrix[3]) / det, (matrix[4] * matrix[1] - matrix[0] * matrix[5]) / det };
                var fallback = new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity };
                Shading.ShadingUtil.AxialAlignedBoundingBox(size, inverse, fallback);
                bbox = AllFinite(fallback) ? fallback : size;
            }
            if (!AllFinite(transform) || !AllFinite(bbox)) return null;

            var result = new FlattenedAppearance { Transform = transform };
            if (stored != null && originalBBox != null && !replaced && Primitives.IsName(dict.Get("Subtype"), "Form")) result.StreamRef = stored;
            else result.NewStream = CopyAsForm(stream, bbox, xref);
            return result;
        }

        private static bool AllFinite(double[] values)
        {
            foreach (double d in values) if (double.IsNaN(d) || double.IsInfinity(d)) return false;
            return true;
        }

        private static double[] LookupBBox(object arr)
        {
            if (!DocumentUtils.IsNumberArray(arr, 4)) return null;
            var l = (List<object>)arr;
            return new[] { PdfNumber.ToDouble(l[0]), PdfNumber.ToDouble(l[1]), PdfNumber.ToDouble(l[2]), PdfNumber.ToDouble(l[3]) };
        }

        // The /AP /N object of the appearance, by path as pdf.js does: /N itself, or its entry for the state (/AS when null).
        private Ref FindStoredRef(string stateName, IXRef xref)
        {
            var ap = Dict.Get("AP") as Dict;
            if (ap == null) return null;
            object raw = ap.GetRaw("N");
            object n = xref.FetchIfRef(raw);
            var states = n as Dict;
            if (states == null) return n is BaseStream ? raw as Ref : null;
            if (stateName == null)
            {
                var state = Dict.Get("AS") as Name;
                if (state == null) return null;
                stateName = state.Value;
            }
            var sr = states.GetRaw(stateName) as Ref;
            return sr != null && xref.FetchIfRef(sr) is BaseStream ? sr : null;
        }

        // pdf.js #copyObject for a stream: the decoded bytes in a new Form XObject (no filters), BBox filled in.
        private static BaseStream CopyAsForm(BaseStream stream, double[] bbox, IXRef xref)
        {
            var dict = new Dict(xref);
            if (stream.Dict != null)
            {
                foreach (KeyValuePair<string, object> kv in stream.Dict.GetRawEntries())
                {
                    if (kv.Key == "Filter" || kv.Key == "DecodeParms" || kv.Key == "Length" || kv.Key == "DL") continue;
                    dict.Set(kv.Key, kv.Value);
                }
            }
            dict.Set("Subtype", Name.Get("Form"));
            dict.Set("BBox", new List<object> { bbox[0], bbox[1], bbox[2], bbox[3] });
            var resources = dict.Get("Resources") as Dict;
            if (resources != null) dict.Set("Resources", WithRealFallbackFont(resources, xref));

            stream.Reset();
            string content = stream.GetString();
            stream.Reset();
            return new StringStream(content, dict);
        }

        // The in-memory fallback font of generated button appearances is written as the real ZapfDingbats font.
        private static Dict WithRealFallbackFont(Dict resources, IXRef xref)
        {
            var fonts = resources.Get("Font") as Dict;
            if (fonts == null || !ReferenceEquals(fonts.Get("PdfJsZaDb"), FallbackFontDict)) return resources;
            var font = new Dict(xref);
            font.Set("Type", Name.Get("Font"));
            font.Set("Subtype", Name.Get("Type1"));
            font.Set("BaseFont", Name.Get("ZapfDingbats"));
            var newFonts = fonts.Clone();
            newFonts.Set("PdfJsZaDb", font);
            Dict newResources = resources.Clone();
            newResources.Set("Font", newFonts);
            return newResources;
        }
    }
}
