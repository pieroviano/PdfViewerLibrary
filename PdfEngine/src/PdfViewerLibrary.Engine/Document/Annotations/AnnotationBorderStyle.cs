// Ported from pdf.js src/core/annotation.js (AnnotationBorderStyle) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document.Annotations
{
    /// <summary>The border of an annotation, from /BS or /Border.</summary>
    public sealed class AnnotationBorderStyle
    {
        public AnnotationBorderStyle()
        {
            Width = 1;
            RawWidth = 1;
            Style = AnnotationBorderStyleType.Solid;
            DashArray = new List<object> { 3 };
        }

        public double Width { get; internal set; }

        public double RawWidth { get; internal set; }

        public AnnotationBorderStyleType Style { get; internal set; }

        /// <summary>The dash lengths (numbers).</summary>
        public List<object> DashArray { get; internal set; }

        public int HorizontalCornerRadius { get; internal set; }

        public int VerticalCornerRadius { get; internal set; }

        /// <summary>Sets the width; a Name gives 0 and a width larger than half the rectangle is ignored (1).</summary>
        internal void SetWidth(object width, double[] rect)
        {
            rect = rect ?? new double[] { 0, 0, 0, 0 };
            // Some corrupt PDF generators provide the width as a Name; Adobe Reader draws no border then.
            if (width is Name)
            {
                Width = 0;
                return;
            }
            if (PdfNumber.IsNumber(width))
            {
                double w = PdfNumber.ToDouble(width);
                if (w > 0)
                {
                    RawWidth = w;
                    double maxWidth = (rect[2] - rect[0]) / 2;
                    double maxHeight = (rect[3] - rect[1]) / 2;
                    // Large widths would overflow the /Rect (bug1552113.pdf).
                    if (maxWidth > 0 && maxHeight > 0 && (w > maxWidth || w > maxHeight))
                    {
                        PdfLog.Warn("AnnotationBorderStyle.setWidth - ignoring width: " + w);
                        w = 1;
                    }
                }
                Width = w;
            }
        }

        internal void SetStyle(object style)
        {
            var name = style as Name;
            if (name == null) return;
            switch (name.Value)
            {
                case "S": Style = AnnotationBorderStyleType.Solid; break;
                case "D": Style = AnnotationBorderStyleType.Dashed; break;
                case "B": Style = AnnotationBorderStyleType.Beveled; break;
                case "I": Style = AnnotationBorderStyleType.Inset; break;
                case "U": Style = AnnotationBorderStyleType.Underline; break;
            }
        }

        /// <summary>A dash array must hold non-negative numbers, not all zero; otherwise Adobe draws no border.</summary>
        internal void SetDashArray(object dashArray, bool forceStyle)
        {
            var list = dashArray as List<object>;
            if (list != null)
            {
                bool isValid = true, allZeros = true;
                foreach (object element in list)
                {
                    double v = PdfNumber.IsNumber(element) ? PdfNumber.ToDouble(element) : double.NaN;
                    if (!(v >= 0))
                    {
                        isValid = false;
                        break;
                    }
                    if (v > 0) allZeros = false;
                }
                if (list.Count == 0 || (isValid && !allZeros))
                {
                    DashArray = list;
                    if (forceStyle) Style = AnnotationBorderStyleType.Dashed;
                }
                else
                {
                    Width = 0;
                }
            }
            else if (dashArray != null && !(dashArray is bool && !(bool)dashArray) && !IsZero(dashArray))
            {
                Width = 0;
            }
        }

        private static bool IsZero(object o)
        {
            return PdfNumber.IsNumber(o) && PdfNumber.ToDouble(o) == 0;
        }

        internal void SetHorizontalCornerRadius(object radius)
        {
            if (PdfNumber.IsInteger(radius)) HorizontalCornerRadius = (int)PdfNumber.ToDouble(radius);
        }

        internal void SetVerticalCornerRadius(object radius)
        {
            if (PdfNumber.IsInteger(radius)) VerticalCornerRadius = (int)PdfNumber.ToDouble(radius);
        }
    }
}
