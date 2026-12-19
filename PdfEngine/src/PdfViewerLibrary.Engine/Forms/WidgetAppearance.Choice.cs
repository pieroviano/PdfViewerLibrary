// Ported from pdf.js src/core/annotation.js (ChoiceWidgetAnnotation._getSelectedIndices, _getAppearance for list boxes)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine. See WidgetAppearance.cs for what is left out.
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Forms
{
    public partial class WidgetAnnotation
    {
        /// <summary>The values of a stored choice value: a string is one value, an array its items.</summary>
        internal static List<string> ValuesOf(object value)
        {
            var result = new List<string>();
            var s = value as string;
            if (s != null)
            {
                result.Add(s);
                return result;
            }
            var list = value as System.Collections.IEnumerable;
            if (list != null)
            {
                foreach (object item in list)
                {
                    var str = item as string;
                    if (str != null) result.Add(str);
                }
            }
            return result;
        }

        /// <summary>pdf.js _getSelectedIndices: the stored indices are only kept when they match the stored value.</summary>
        internal IList<int> GetSelectedIndices(ChoiceWidgetAnnotation choice, FormValueEntry entry)
        {
            if (entry == null || entry.Value == null) return choice.SelectedIndices;
            return ChoiceWidgetAnnotation.GetOptionIndices(choice.Options, ValuesOf(entry.Value), entry.Indices);
        }

        /// <summary>pdf.js ChoiceWidgetAnnotation._getAppearance for list boxes: the visible options with the selected ones highlighted.</summary>
        private AppearanceResult GetListAppearance(ChoiceWidgetAnnotation choice, FormValueEntry entry)
        {
            int? entryRotation = entry != null ? entry.Rotation : null;
            if (!entryRotation.HasValue && (entry == null || entry.Value == null) && !NeedAppearances)
            {
                // The annotation hasn't been rendered so use the appearance
                return null;
            }

            const double defaultPadding = 1;
            const double defaultHPadding = 2;
            int rotation = entryRotation.HasValue ? entryRotation.Value : Rotation;
            double totalWidth = Width, totalHeight = Height;
            if (rotation == 90 || rotation == 270)
            {
                double t = totalWidth;
                totalWidth = totalHeight;
                totalHeight = t;
            }

            IList<FieldOption> options = choice.Options;
            int lineCount = options.Count;
            IList<int> valueIndices = GetSelectedIndices(choice, entry);

            EnsureDefaultAppearance();
            DefaultAppearanceData da;
            string baseDefaultAppearance;
            lock (_daLock)
            {
                da = _defaultAppearanceData.Clone();
                baseDefaultAppearance = _defaultAppearanceText;
            }
            AppearanceFont font = GetFontData(da.FontName, MergedResources);

            string defaultAppearance;
            double fontSize = da.FontSize;
            if (fontSize == 0)
            {
                double lineHeightForSize = (totalHeight - defaultPadding) / Math.Max(lineCount, 1);
                double lineWidth = -1;
                string value = string.Empty;
                foreach (FieldOption option in options)
                {
                    string display = option.DisplayValue ?? string.Empty;
                    double width = font.GetTextWidth(display);
                    if (width > lineWidth)
                    {
                        lineWidth = width;
                        value = display;
                    }
                }
                double unusedLineHeight;
                defaultAppearance = ComputeFontSize(lineHeightForSize, totalWidth - 2 * defaultHPadding, value, font, -1, 0, da,
                    baseDefaultAppearance, out fontSize, out unusedLineHeight);
            }
            else
            {
                defaultAppearance = baseDefaultAppearance;
            }

            double lineHeight = fontSize * FormUtils.LineFactor;
            double vPadding = (lineHeight - fontSize) / 2;
            double numberOfVisibleLines = Math.Floor(totalHeight / lineHeight);

            int firstIndex = 0;
            if (valueIndices.Count > 0)
            {
                int minIndex = int.MaxValue, maxIndex = int.MinValue;
                foreach (int i in valueIndices)
                {
                    minIndex = Math.Min(minIndex, i);
                    maxIndex = Math.Max(maxIndex, i);
                }
                // MathClamp(maxIndex - numberOfVisibleLines + 1, 0, minIndex)
                firstIndex = (int)Math.Min(Math.Max(maxIndex - numberOfVisibleLines + 1, 0), minIndex);
            }
            int end = (int)Math.Min(firstIndex + numberOfVisibleLines + 1, lineCount);

            var buf = new List<string>
            {
                "/Tx BMC q",
                "1 1 " + Js(totalWidth) + " " + Js(totalHeight) + " re W n",
            };

            if (valueIndices.Count > 0)
            {
                // This value has been copied/pasted from annotation-choice-widget.pdf. It corresponds to rgb(153, 193, 218).
                buf.Add("0.600006 0.756866 0.854904 rg");

                // Highlight the lines in filling a blue rectangle at the selected positions.
                foreach (int index in valueIndices)
                {
                    if (firstIndex <= index && index < end)
                    {
                        buf.Add("1 " + Js(totalHeight - (index - firstIndex + 1) * lineHeight) + " " + Js(totalWidth) + " "
                            + Js(lineHeight) + " re f");
                    }
                }
            }
            buf.Add("BT");
            buf.Add(defaultAppearance);
            buf.Add("1 0 0 1 0 " + Js(totalHeight) + " Tm");

            double prevShift = 0;
            for (int i = firstIndex; i < end; i++)
            {
                string displayValue = options[i].DisplayValue ?? string.Empty;
                double vpadding = i == firstIndex ? vPadding : 0;
                buf.Add(RenderText(displayValue, font, fontSize, totalWidth, 0, ref prevShift, defaultHPadding, -lineHeight + vpadding));
            }

            buf.Add("ET Q EMC");
            return new AppearanceResult { Content = string.Join("\n", buf.ToArray()) };
        }

        private static string Js(double value)
        {
            return Fonts.JsNumber.ToString(value);
        }
    }
}
