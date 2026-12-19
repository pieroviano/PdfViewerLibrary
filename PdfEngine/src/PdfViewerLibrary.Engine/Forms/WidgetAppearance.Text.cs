// Ported from pdf.js src/core/annotation.js (WidgetAnnotation._getAppearance, TextWidgetAnnotation._getCombAppearance,
// _getMultilineAppearance, _splitLine) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine. See WidgetAppearance.cs for what is left out.
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Forms
{
    public partial class WidgetAnnotation
    {
        private string EmptyAppearance(string colors)
        {
            return "/Tx BMC q " + colors + "Q EMC";
        }

        // The text of a stored value: a one element array is its element, an empty one is no text.
        private static string ValueText(object value)
        {
            var s = value as string;
            if (s != null) return s;
            var strings = value as IEnumerable<string>;
            if (strings != null)
            {
                foreach (string item in strings) return item;
                return string.Empty;
            }
            var objects = value as IEnumerable<object>;
            if (objects != null)
            {
                foreach (object item in objects) return item as string ?? string.Empty;
            }
            return null;
        }

        // pdf.js tests !value; an empty choice value (an empty array is truthy in JS) also has nothing to draw.
        private static bool IsEmptyValue(object value)
        {
            if (value == null) return true;
            var s = value as string;
            if (s != null) return s.Length == 0;
            var list = value as System.Collections.IEnumerable;
            return list != null && !list.GetEnumerator().MoveNext();
        }

        /// <summary>pdf.js WidgetAnnotation._getAppearance for text fields and combo boxes.</summary>
        private AppearanceResult GetTextAppearance(FormValueEntry entry, bool forSave)
        {
            if (Password) return null;
            object value = null;
            int? entryRotation = null;
            if (entry != null)
            {
                value = entry.Value;
                entryRotation = entry.Rotation;
            }

            if (!entryRotation.HasValue && value == null && !NeedAppearances)
            {
                // The annotation hasn't been rendered so use the appearance.
                return null;
            }

            // Empty or it has a trailing whitespace.
            string colors = GetBorderAndBackgroundAppearances(entry, false);

            if (value == null)
            {
                value = FieldValue;
                if (IsEmptyValue(value)) return new AppearanceResult { Content = EmptyAppearance(colors) };
            }

            string text = ValueText(value);
            if (text == null) return new AppearanceResult { Content = EmptyAppearance(colors) };
            text = text.TrimEnd();

            var choice = this as ChoiceWidgetAnnotation;
            if (choice != null && choice.Combo)
            {
                // The value can be one of the exportValue or any other values.
                IList<int> indices = GetSelectedIndices(choice, entry);
                if (indices.Count > 0 && indices[0] >= 0 && indices[0] < choice.Options.Count)
                {
                    FieldOption option = choice.Options[indices[0]];
                    if (option.ExportValue == text) text = !string.IsNullOrEmpty(option.DisplayValue) ? option.DisplayValue : text;
                }
            }

            if (text.Length == 0)
            {
                // the field is empty: nothing to render
                return new AppearanceResult { Content = EmptyAppearance(colors) };
            }

            int rotation = entryRotation.HasValue ? entryRotation.Value : Rotation;

            var textWidget = this as TextWidgetAnnotation;
            bool multiLine = textWidget != null && textWidget.MultiLine;
            bool comb = textWidget != null && textWidget.Comb;
            int? alignment = textWidget != null ? textWidget.TextAlignment : null;

            int lineCount = -1;
            var lines = new List<string>();
            // The text is normalized (NFC) so that a letter and its diacritics are one character the font can encode.
            if (multiLine)
            {
                foreach (string line in Eol.Split(text)) lines.Add(Normalize(line));
                lineCount = lines.Count;
            }
            else
            {
                lines.Add(Normalize(FirstEol.Replace(text, string.Empty, 1)));
            }

            const double defaultPadding = 1;
            const double defaultHPadding = 2;
            double totalWidth = Width, totalHeight = Height;
            if (rotation == 90 || rotation == 270)
            {
                double t = totalWidth;
                totalWidth = totalHeight;
                totalHeight = t;
            }

            EnsureDefaultAppearance();
            DefaultAppearanceData da;
            string baseDefaultAppearance;
            lock (_daLock)
            {
                da = _defaultAppearanceData.Clone();
                baseDefaultAppearance = _defaultAppearanceText;
            }

            if (da.FontSize == 0 && (totalWidth <= 2 * defaultHPadding || totalHeight <= 2 * defaultPadding))
            {
                // No space remains for auto-sized text after padding (see bug 2069428).
                return new AppearanceResult { Content = EmptyAppearance(colors) };
            }

            Dict resources = MergedResources;
            AppearanceFont font = GetFontData(da.FontName, resources);

            string defaultAppearance;
            double fontSize, lineHeight;
            var encodedLines = new List<string>();
            bool encodingError = false;
            foreach (string line in lines)
            {
                List<string> encodedString = font.EncodeString(line);
                if (encodedString.Count > 1) encodingError = true;
                encodedLines.Add(string.Concat(encodedString));
            }

            if (encodingError && forSave)
            {
                // We don't have a way to render the field, so we just rely on the /NeedAppearances trick to let the
                // different software correctly render this pdf.
                return new AppearanceResult { NeedAppearances = true };
            }

            Dict resultResources = null;
            if (encodingError)
            {
                // The font cannot encode the text: fall back on a fake unicode font (mapped to the sans-serif font
                // for the rendering). A printed form can be rendered differently, but there is something to render.
                var fake = new FakeUnicodeFont(comb ? "monospace" : "sans-serif");
                Dict fakeResources = fake.CreateFontResources(string.Join(string.Empty, lines.ToArray()));
                resultResources = MergeFontResources(resources, fakeResources.Get("Font") as Dict);

                font = GetFontData(fake.FontName, resultResources);
                for (int i = 0; i < encodedLines.Count; i++) encodedLines[i] = FormUtils.StringToUtf16String(lines[i], false);

                var fakeDa = da.Clone();
                fakeDa.FontSize = 0;
                fakeDa.FontName = fake.FontName;
                defaultAppearance = ComputeFontSize(totalHeight - 2 * defaultPadding, totalWidth - 2 * defaultHPadding, text, font,
                    lineCount, totalWidth - defaultHPadding, fakeDa, baseDefaultAppearance, out fontSize, out lineHeight);
            }
            else
            {
                defaultAppearance = ComputeFontSize(totalHeight - 2 * defaultPadding, totalWidth - 2 * defaultHPadding, text, font,
                    lineCount, totalWidth - defaultHPadding, da, baseDefaultAppearance, out fontSize, out lineHeight);
            }

            double descent = font.Descent;
            if (double.IsNaN(descent)) descent = FormUtils.BaselineFactor * lineHeight;
            else descent = Math.Max(FormUtils.BaselineFactor * lineHeight, Math.Abs(descent) * fontSize);

            // Take into account the space we have to compute the default vertical padding.
            double defaultVPadding = Math.Min(Math.Floor((totalHeight - fontSize) / 2), defaultPadding);

            double fontAscent = font.Ascent, fontDescent = font.Descent;
            if (double.IsNaN(fontAscent) || double.IsNaN(fontDescent) || (fontAscent == 0 && fontDescent == 0))
            {
                fontAscent = FormUtils.LineFactor - FormUtils.LineDescentFactor;
                fontDescent = FormUtils.LineDescentFactor;
            }
            else
            {
                fontDescent = Math.Abs(fontDescent);
            }
            double vShift = (totalHeight - (fontAscent + fontDescent) * fontSize) / 2 + fontDescent * fontSize;

            string content;
            if (multiLine)
            {
                content = GetMultilineAppearance(defaultAppearance, encodedLines, font, fontSize, totalWidth, totalHeight, alignment,
                    defaultHPadding, defaultVPadding, descent, lineHeight, entry);
            }
            else if (comb)
            {
                content = GetCombAppearance(defaultAppearance, font, encodedLines[0], fontSize, totalWidth, vShift, alignment,
                    IsRightToLeft(lines[0]), entry);
            }
            else
            {
                double bottomPadding = vShift;
                if (alignment == 0 || alignment > 2)
                {
                    // Left alignment: nothing to do
                    content = "/Tx BMC q " + colors + "BT " + defaultAppearance + " 1 0 0 1 " + FormUtils.NumberToString(defaultHPadding) + " "
                        + FormUtils.NumberToString(bottomPadding) + " Tm (" + PdfSerializerEscape(encodedLines[0]) + ") Tj ET Q EMC";
                }
                else
                {
                    double prevShift = 0;
                    string renderedText = RenderText(encodedLines[0], font, fontSize, totalWidth, alignment, ref prevShift,
                        defaultHPadding, bottomPadding);
                    content = "/Tx BMC q " + colors + "BT " + defaultAppearance + " 1 0 0 1 0 0 Tm " + renderedText + " ET Q EMC";
                }
            }
            return new AppearanceResult { Content = content, Resources = resultResources };
        }

        private static string Normalize(string s)
        {
            try
            {
                return s.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
                return s; // Invalid surrogates.
            }
        }

        private static bool IsRightToLeft(string text)
        {
            var glyphs = new List<TextRunGlyph>(text.Length);
            foreach (char c in text) glyphs.Add(new TextRunGlyph { Unicode = c.ToString() });
            BidiResult result = BidiUtil.Bidi(glyphs, -1, false);
            return result != null && result.Dir == "rtl";
        }

        // A copy of the resources whose /Font dictionary also has the fonts of newFonts.
        private Dict MergeFontResources(Dict resources, Dict newFonts)
        {
            Dict copy = resources != null ? resources.Clone() : new Dict(Page.Xref);
            copy.AssignXref(Page.Xref);
            var oldFont = copy.Get("Font") as Dict;
            Dict fonts = oldFont != null ? oldFont.Clone() : new Dict(Page.Xref);
            foreach (KeyValuePair<string, object> kv in newFonts.GetRawEntries()) fonts.Set(kv.Key, kv.Value);
            copy.Set("Font", fonts);
            return copy;
        }

        /// <summary>pdf.js TextWidgetAnnotation._getCombAppearance.</summary>
        private string GetCombAppearance(string defaultAppearance, AppearanceFont font, string text, double fontSize, double width,
            double vShift, int? alignment, bool isRtl, FormValueEntry entry)
        {
            var textWidget = (TextWidgetAnnotation)this;
            double combWidth = width / textWidget.MaxLen;
            // Empty or it has a trailing whitespace.
            string colors = GetBorderAndBackgroundAppearances(entry, false);

            var cells = new List<KeyValuePair<string, double>>();
            foreach (int[] position in font.GetCharPositions(text))
            {
                string glyph = text.Substring(position[0], position[1] - position[0]);
                cells.Add(new KeyValuePair<string, double>(glyph, font.GetTextWidth(glyph) * fontSize));
            }
            if (isRtl) cells.Reverse();

            double textWidth = combWidth * cells.Count;
            double hShift = 0;
            if (alignment == 1) hShift += Math.Floor((width - textWidth) / (2 * combWidth)) * combWidth;
            else if (alignment == 2) hShift += width - textWidth;

            var buf = new List<string>();
            double previousWidth = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                string glyph = cells[i].Key;
                double glyphWidth = cells[i].Value;
                double shift = i == 0 ? (combWidth - glyphWidth) / 2 : combWidth + (previousWidth - glyphWidth) / 2;
                buf.Add(FormUtils.NumberToString(shift) + " 0 Td (" + PdfSerializerEscape(glyph) + ") Tj");
                previousWidth = glyphWidth;
            }
            string renderedComb = string.Join(" ", buf.ToArray());

            return "/Tx BMC q " + colors + "BT " + defaultAppearance + " 1 0 0 1 " + FormUtils.NumberToString(hShift) + " "
                + FormUtils.NumberToString(vShift) + " Tm " + renderedComb + " ET Q EMC";
        }

        /// <summary>pdf.js TextWidgetAnnotation._getMultilineAppearance.</summary>
        private string GetMultilineAppearance(string defaultAppearance, List<string> lines, AppearanceFont font, double fontSize,
            double width, double height, int? alignment, double hPadding, double vPadding, double descent, double lineHeight,
            FormValueEntry entry)
        {
            var buf = new List<string>();
            double totalWidth = width - 2 * hPadding;
            double prevShift = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                List<string> chunks = SplitLine(line, font, fontSize, totalWidth, width - hPadding, null);
                double padding = chunks.Count == 1 && font.GetTextWidth(line) * fontSize > totalWidth ? hPadding / 2 : hPadding;
                for (int j = 0; j < chunks.Count; j++)
                {
                    double vShift = i == 0 && j == 0 ? -vPadding - (lineHeight - descent) : -lineHeight;
                    buf.Add(RenderText(chunks[j], font, fontSize, width, alignment, ref prevShift, padding, vShift));
                }
            }

            // Empty or it has a trailing whitespace.
            string colors = GetBorderAndBackgroundAppearances(entry, false);
            string renderedText = string.Join("\n", buf.ToArray());
            return "/Tx BMC q " + colors + "BT " + defaultAppearance + " 1 0 0 1 0 " + FormUtils.NumberToString(height) + " Tm "
                + renderedText + " ET Q EMC";
        }

        /// <summary>pdf.js TextWidgetAnnotation._splitLine: the chunks a line breaks into at the given width (cache: precomputed line, glyphs and positions).</summary>
        internal static List<string> SplitLine(string line, AppearanceFont font, double fontSize, double width, double maxWidth, SplitCache cache)
        {
            if (cache != null && !string.IsNullOrEmpty(cache.Line)) line = cache.Line;

            List<Glyph> glyphs = cache != null && cache.Glyphs != null ? cache.Glyphs : font.CharsToGlyphs(line);

            if (glyphs.Count <= 1)
            {
                // Nothing to split
                return new List<string> { line };
            }

            double scale = fontSize / 1000;
            double sum = 0;
            foreach (Glyph g in glyphs) sum += g.Width;
            if (sum * scale <= maxWidth)
            {
                // Allow half the horizontal padding.
                return new List<string> { line };
            }

            List<int[]> positions = cache != null && cache.Positions != null ? cache.Positions : font.GetCharPositions(line);
            var chunks = new List<string>();

            int lastSpacePosInStringStart = -1, lastSpacePosInStringEnd = -1, lastSpacePos = -1, startChunk = 0;
            double currentWidth = 0;

            for (int i = 0, ii = glyphs.Count; i < ii; i++)
            {
                int start = positions[i][0], end = positions[i][1];
                Glyph glyph = glyphs[i];
                double glyphWidth = glyph.Width * scale;
                if (glyph.Unicode == " ")
                {
                    if (currentWidth + glyphWidth > width)
                    {
                        // We can break here
                        chunks.Add(line.Substring(startChunk, start - startChunk));
                        startChunk = start;
                        currentWidth = glyphWidth;
                        lastSpacePosInStringStart = -1;
                        lastSpacePos = -1;
                    }
                    else
                    {
                        currentWidth += glyphWidth;
                        lastSpacePosInStringStart = start;
                        lastSpacePosInStringEnd = end;
                        lastSpacePos = i;
                    }
                }
                else if (currentWidth + glyphWidth > width)
                {
                    // We must break to the last white position (if available)
                    if (lastSpacePosInStringStart != -1)
                    {
                        chunks.Add(line.Substring(startChunk, lastSpacePosInStringEnd - startChunk));
                        startChunk = lastSpacePosInStringEnd;
                        i = lastSpacePos + 1;
                        lastSpacePosInStringStart = -1;
                        currentWidth = 0;
                    }
                    else
                    {
                        // Just break in the middle of the word
                        chunks.Add(line.Substring(startChunk, start - startChunk));
                        startChunk = start;
                        currentWidth = glyphWidth;
                    }
                }
                else
                {
                    currentWidth += glyphWidth;
                }
            }

            if (startChunk < line.Length) chunks.Add(line.Substring(startChunk));
            return chunks;
        }
    }
}
