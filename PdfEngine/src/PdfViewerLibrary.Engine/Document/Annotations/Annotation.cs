// Ported from pdf.js src/core/annotation.js (Annotation: constructor, setFlags, setRectangle, setColor, setRotation,
// setBorderAndBackgroundColors, setBorderStyle, #setOptionalContent, _isViewable, _isPrintable, mustBeViewed,
// mustBePrinted, viewable, printable, getOperatorList; getNormalAppearance, getTransformMatrix, getQuadPoints)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the subclasses' own data (link actions, popups, markup replies, text content, rich text), generated
// appearances (a later phase adds them for widgets), the annotation storage and JS sandbox, the separate canvas of
// annotations (the separate annotation canvas, hasOwnCanvas, which pdf.js uses for NoRotate and button/read-only widgets,
// is not ported: without an annotation canvas map pdf.js draws those inline too; NoRotate/NoZoom positioning belongs to
// the annotation layer and is not ported), the structure tree, and editing/saving.
//
// Extension points for field annotations: the constructor is protected, <see cref="IsViewable"/>,
// <see cref="IsPrintable"/>, <see cref="MustBeViewed"/>, <see cref="MustBePrinted"/> and <see cref="GetOperatorList"/> are
// virtual, and <see cref="AnnotationFactory.Create"/> is where a subtype/field type is mapped to a class. Widgets are the
// base class for now (their Widget-specific viewability is built in).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Document.Annotations
{
    /// <summary>An annotation of a page: its geometry, flags, border, colours and normal appearance.</summary>
    public class Annotation
    {
        private readonly bool _knownSubtype;

        /// <param name="page">The page the annotation is on.</param>
        /// <param name="dict">The annotation dictionary.</param>
        /// <param name="annotRef">The annotation reference, or null when the dictionary is inlined.</param>
        /// <param name="id">The id: the reference string, or "annot_p{pageIndex}_N" for an inlined dictionary.</param>
        /// <param name="subtype">The /Subtype name, or null.</param>
        /// <param name="knownSubtype">Whether <paramref name="subtype"/> is a type pdf.js has a class for.</param>
        protected internal Annotation(Page page, Dict dict, Ref annotRef, string id, string subtype, bool knownSubtype)
        {
            if (page == null) throw new ArgumentNullException("page");
            if (dict == null) throw new ArgumentNullException("dict");
            Page = page;
            Dict = dict;
            Ref = annotRef;
            Id = id;
            Subtype = subtype;
            _knownSubtype = knownSubtype;

            Title = ParseString(dict.Get("T"));
            Contents = ParseString(dict.Get("Contents"));
            AnnotationName = dict.Get("NM") as string;
            ModificationDate = dict.Get("M") as string;
            SetFlags(dict.Get("F"));
            if (subtype == "Popup") InheritPopupFlags(dict);
            Rect = DocumentUtils.LookupNormalRect(dict.GetArray("Rect"), new double[] { 0, 0, 0, 0 });
            Color = GetRgbColor(dict.GetArray("C"), new byte[3]);
            SetBorderStyle(dict);
            Appearance = GetNormalAppearance(dict);
            SetOptionalContent(dict);

            var mk = dict.Get("MK") as Dict;
            if (mk != null)
            {
                BorderColor = GetRgbColor(mk.GetArray("BC"), null);
                BackgroundColor = GetRgbColor(mk.GetArray("BG"), null);
            }
            SetRotation(mk, dict);
            if (subtype == "Highlight" || subtype == "Underline" || subtype == "Squiggly" || subtype == "StrikeOut")
            {
                // Markup annotations with invalid /QuadPoints are neither viewable nor printable.
                HasInvalidQuadPoints = !HasValidQuadPoints(dict);
            }
        }

        /// <summary>True when the dictionary has neither /BS nor /Border (pdf.js _noBorderEntries).</summary>
        protected bool NoBorderEntries { get; private set; }

        public Page Page { get; private set; }

        public Dict Dict { get; private set; }

        /// <summary>The annotation reference, or null when the dictionary is inlined.</summary>
        public Ref Ref { get; private set; }

        /// <summary>The reference string ("12R"), or "annot_p{pageIndex}_N" for an inlined dictionary; unique on the page.</summary>
        public string Id { get; private set; }

        /// <summary>The /Subtype name ("Link", "Widget", "Stamp", ...), or null when missing.</summary>
        public string Subtype { get; private set; }

        /// <summary>The normalised /Rect, [0, 0, 0, 0] when invalid.</summary>
        public double[] Rect { get; private set; }

        public double Width { get { return Rect[2] - Rect[0]; } }

        public double Height { get { return Rect[3] - Rect[1]; } }

        /// <summary>The /F bits (<see cref="AnnotationFlag"/>); 0 when absent or invalid.</summary>
        public int Flags { get; private set; }

        /// <summary>The /C colour as RGB; black when absent, null when /C is an empty array (transparent).</summary>
        public byte[] Color { get; private set; }

        /// <summary>The /MK /BC border colour as RGB, or null.</summary>
        public byte[] BorderColor { get; private set; }

        /// <summary>The /MK /BG background colour as RGB, or null.</summary>
        public byte[] BackgroundColor { get; private set; }

        /// <summary>The widget rotation (/MK /R, else /Rotate): 0, 90, 180 or 270.</summary>
        public int Rotation { get; private set; }

        public AnnotationBorderStyle BorderStyle { get; private set; }

        /// <summary>The normal appearance stream (/AP /N, selected with /AS when /N is a dictionary), or null.</summary>
        public BaseStream Appearance { get; protected set; }

        /// <summary>The optional content of the annotation (/OC), or null.</summary>
        public OptionalContentProps OptionalContent { get; private set; }

        /// <summary>The /Contents text, decoded; empty when absent.</summary>
        public string Contents { get; private set; }

        /// <summary>The /T title, decoded; empty when absent.</summary>
        public string Title { get; private set; }

        /// <summary>The /NM name (unique identifier), or null.</summary>
        public string AnnotationName { get; private set; }

        /// <summary>The /M modification date string, or null.</summary>
        public string ModificationDate { get; private set; }

        public bool HasAppearance { get { return Appearance != null; } }

        public bool NoRotate { get { return (Flags & AnnotationFlag.NoRotate) != 0; } }

        public bool NoZoom { get { return (Flags & AnnotationFlag.NoZoom) != 0; } }

        /// <summary>True for a Highlight/Underline/Squiggly/StrikeOut with missing or invalid /QuadPoints.</summary>
        protected bool HasInvalidQuadPoints { get; private set; }

        public bool HasFlag(int flag)
        {
            return (Flags & flag) != 0;
        }

        // pdf.js: !!(quadPoints !== null && (flags === 0 || _isViewable(flags))).
        public bool Viewable
        {
            get { return !HasInvalidQuadPoints && (!_flagsNonZero || IsViewable(Flags)); }
        }

        public bool Printable
        {
            get { return !HasInvalidQuadPoints && _flagsNonZero && IsPrintable(Flags); }
        }

        private bool IsWidget { get { return Subtype == "Widget"; } }

        /// <summary>Not Invisible and not NoView. Widgets are always viewable here (JS may show them; see MustBeViewed).</summary>
        protected virtual bool IsViewable(int flags)
        {
            if (IsWidget) return true;
            return (flags & AnnotationFlag.Invisible) == 0 && (flags & AnnotationFlag.NoView) == 0;
        }

        /// <summary>The Print flag set and neither Hidden nor Invisible (in Acrobat Hidden cancels Print).</summary>
        protected virtual bool IsPrintable(int flags)
        {
            return (flags & AnnotationFlag.Print) != 0 && (flags & AnnotationFlag.Hidden) == 0
                && (flags & AnnotationFlag.Invisible) == 0;
        }

        /// <summary>Whether the annotation is drawn on the screen.</summary>
        public virtual bool MustBeViewed()
        {
            bool visible = Viewable && (Flags & AnnotationFlag.Hidden) == 0;
            // A widget's Viewable ignores NoView (its visibility can be changed by script); canvas drawing honours it.
            if (IsWidget) visible = visible && (Flags & AnnotationFlag.NoView) == 0;
            return visible;
        }

        /// <summary>Whether the annotation is drawn when printing.</summary>
        public virtual bool MustBePrinted()
        {
            return Printable;
        }

        /// <summary>Whether the annotation is drawn for <paramref name="intent"/> (pdf.js Page.getOperatorList).</summary>
        public bool MustBeDrawn(RenderingIntent intent)
        {
            if ((intent & RenderingIntent.Any) != 0) return true;
            if ((intent & RenderingIntent.Display) != 0 && MustBeViewed()) return true;
            return (intent & RenderingIntent.Print) != 0 && MustBePrinted();
        }

        /// <summary>
        /// The operator list of the appearance: BeginMarkedContentProps (when /OC), BeginAnnotation(id, rect, transform,
        /// matrix, false), the appearance stream, EndAnnotation, EndMarkedContent. Null when there is no appearance.
        /// </summary>
        internal virtual OperatorList GetOperatorList(PartialEvaluator evaluator, RenderingIntent intent)
        {
            BaseStream appearance = Appearance;
            if (appearance == null) return null;

            Dict appearanceDict = appearance.Dict ?? new Dict();
            Dict resources = appearanceDict.Get("Resources") as Dict;
            double[] bbox = LookupRect(appearanceDict.GetArray("BBox"), new[] { 0, 0, Width, Height });
            double[] matrix = EvalUtil.LookupMatrix(appearanceDict.GetArray("Matrix"), new double[] { 1, 0, 0, 1, 0, 0 });
            double[] transform = GetTransformMatrix(Rect, bbox, matrix);

            var opList = new OperatorList();
            if (OptionalContent != null)
            {
                opList.AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", OptionalContent });
            }
            opList.AddOp(Ops.BeginAnnotation, new object[] { Id, Rect, transform, matrix, false });

            var initialState = new EvalState();
            initialState.Ctm = EvalUtil.Transform(transform, matrix);
            // pdf.js reset(): the cached annotation's stream must be readable again for the next evaluation.
            appearance.Reset();
            try
            {
                evaluator.GetOperatorList(appearance, resources, opList, initialState, null, null);
            }
            finally
            {
                appearance.Reset();
            }
            opList.AddOp(Ops.EndAnnotation);
            if (OptionalContent != null)
            {
                opList.AddOp(Ops.EndMarkedContent);
            }
            return opList;
        }

        /// <summary>
        /// 12.5.5 Algorithm: Appearance streams. The matrix that maps the bounding box of the transformed appearance
        /// BBox onto <paramref name="rect"/> (pdf.js getTransformMatrix, with its 32-bit float bounding box).
        /// </summary>
        public static double[] GetTransformMatrix(double[] rect, double[] bbox, double[] matrix)
        {
            var minMax = new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity };
            ShadingUtil.AxialAlignedBoundingBox(bbox, matrix, minMax);
            double minX = (float)minMax[0], minY = (float)minMax[1], maxX = (float)minMax[2], maxY = (float)minMax[3];
            if (minX == maxX || minY == maxY)
            {
                // From a real file whose bbox was [0, 0, 0, 0]: just translate to the rect.
                return new double[] { 1, 0, 0, 1, rect[0], rect[1] };
            }
            double xRatio = (rect[2] - rect[0]) / (maxX - minX);
            double yRatio = (rect[3] - rect[1]) / (maxY - minY);
            return new[] { xRatio, 0, 0, yRatio, rect[0] - minX * xRatio, rect[1] - minY * yRatio };
        }

        private static double[] LookupRect(object arr, double[] fallback)
        {
            if (!DocumentUtils.IsNumberArray(arr, 4)) return fallback;
            var l = (List<object>)arr;
            return new[] { PdfNumber.ToDouble(l[0]), PdfNumber.ToDouble(l[1]), PdfNumber.ToDouble(l[2]), PdfNumber.ToDouble(l[3]) };
        }

        // The /N stream; with a state dictionary /AS selects the entry.
        internal static BaseStream GetNormalAppearance(Dict dict)
        {
            var appearanceStates = dict.Get("AP") as Dict;
            object normal = appearanceStates != null ? appearanceStates.Get("N") : null;
            var states = normal as Dict;
            if (states != null)
            {
                var state = dict.Get("AS") as Name;
                normal = state != null ? states.Get(state.Value) : null;
            }
            return normal as BaseStream;
        }

        private static string ParseString(object data)
        {
            var s = data as string;
            return s != null ? PdfStringUtils.StringToPdfString(s) : string.Empty;
        }

        // True when the original /F number is non-zero (it may still truncate to 0 in the 32-bit Flags).
        private bool _flagsNonZero;

        // A non-viewable Popup inherits the flags of its parent when the parent is viewable (pdf.js PopupAnnotation).
        private void InheritPopupFlags(Dict dict)
        {
            var parent = dict.Get("Parent") as Dict;
            if (parent == null) return;
            var rt = parent.Get("RT") as Name;
            if (rt != null && rt.Value == "Group")
            {
                parent = parent.Get("IRT") as Dict;
                if (parent == null) return;
            }
            if (Viewable) return;
            object parentFlags = parent.Get("F");
            int parentBits = PdfNumber.IsInteger(parentFlags) && PdfNumber.ToDouble(parentFlags) > 0
                ? unchecked((int)(long)PdfNumber.ToDouble(parentFlags)) : 0;
            if (!IsViewable(parentBits)) return;
            SetFlags(parentFlags);
        }

        /// <summary>Sets bits of <see cref="Flags"/> (a text field with /PMD is hidden, pdf.js TextWidgetAnnotation).</summary>
        protected void AddFlag(int flag)
        {
            Flags |= flag;
        }

        private void SetFlags(object flags)
        {
            int value = 0;
            if (PdfNumber.IsInteger(flags) && PdfNumber.ToDouble(flags) > 0)
            {
                value = unchecked((int)(long)PdfNumber.ToDouble(flags));
                _flagsNonZero = true;
            }
            Flags = value;
            if ((Flags & AnnotationFlag.Invisible) != 0 && _knownSubtype)
            {
                // The flag only applies to types without a handler (12.5.3): a known type is displayed.
                Flags ^= AnnotationFlag.Invisible;
            }
        }

        private void SetRotation(Dict mk, Dict dict)
        {
            Rotation = 0;
            object value = mk != null ? mk.Get("R") : dict.Get("Rotate");
            if (PdfNumber.IsInteger(value) && PdfNumber.ToDouble(value) != 0)
            {
                long angle = (long)PdfNumber.ToDouble(value) % 360;
                if (angle < 0) angle += 360;
                if (angle % 90 == 0) Rotation = (int)angle;
            }
        }

        private void SetBorderStyle(Dict dict)
        {
            BorderStyle = new AnnotationBorderStyle();
            if (dict.Has("BS"))
            {
                var bs = dict.Get("BS") as Dict;
                if (bs != null)
                {
                    var type = bs.Get("Type") as Name;
                    if (bs.Get("Type") == null || (type != null && type.Value == "Border"))
                    {
                        BorderStyle.SetWidth(bs.Get("W"), Rect);
                        BorderStyle.SetStyle(bs.Get("S"));
                        BorderStyle.SetDashArray(bs.GetArray("D"), false);
                    }
                }
            }
            else if (dict.Has("Border"))
            {
                var array = dict.GetArray("Border") as List<object>;
                if (array != null)
                {
                    if (array.Count >= 3)
                    {
                        BorderStyle.SetHorizontalCornerRadius(array[0]);
                        BorderStyle.SetVerticalCornerRadius(array[1]);
                        BorderStyle.SetWidth(array[2], Rect);
                        if (array.Count == 4) BorderStyle.SetDashArray(array[3], true);
                    }
                    else if (array.Count == 0)
                    {
                        BorderStyle.SetWidth(0, null);
                    }
                }
            }
            else
            {
                // No border entries: the spec says a solid border of width 1, Adobe Reader draws none (issue 6179).
                NoBorderEntries = true;
                BorderStyle.SetWidth(0, null);
            }
        }

        private void SetOptionalContent(Dict dict)
        {
            if (!dict.Has("OC")) return;
            try
            {
                object oc = dict.Get("OC");
                if (oc is Dict)
                {
                    OptionalContent = EvaluatorUtils.ParseMarkedContentProps(Page.Xref, oc, Dict.Empty);
                }
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("#setOptionalContent: " + ex.Message);
            }
        }

        // pdf.js _getRgbColor: 0 entries is transparent (null), 1 gray, 3 RGB, 4 CMYK; anything else the default.
        internal static byte[] GetRgbColor(object color, byte[] defaultColor)
        {
            var list = color as List<object>;
            if (list == null) return defaultColor;
            ColorSpace colorSpace;
            switch (list.Count)
            {
                case 0: return null;
                case 1: colorSpace = ColorSpaceUtils.Gray; break;
                case 3: colorSpace = ColorSpaceUtils.Rgb; break;
                case 4: colorSpace = ColorSpaceUtils.DeviceCmyk; break;
                default: return defaultColor;
            }
            var src = new double[list.Count];
            for (int i = 0; i < src.Length; i++)
            {
                src[i] = PdfNumber.IsNumber(list[i]) ? PdfNumber.ToDouble(list[i]) : 0;
            }
            var rgb = new byte[3];
            colorSpace.GetRgbItem(src, 0, rgb, 0);
            return rgb;
        }

        // pdf.js getQuadPoints(dict, null): a non-empty number array whose length is a multiple of 8.
        private static bool HasValidQuadPoints(Dict dict)
        {
            var quadPoints = dict.GetArray("QuadPoints") as List<object>;
            return quadPoints != null && DocumentUtils.IsNumberArray(quadPoints, -1) && quadPoints.Count != 0
                && quadPoints.Count % 8 == 0;
        }
    }
}
