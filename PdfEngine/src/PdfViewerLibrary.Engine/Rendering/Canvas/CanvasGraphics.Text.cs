// Ported from pdf.js src/display/canvas.js (CanvasGraphics text operators: beginText, endText, setFont, moveText,
// setTextMatrix, nextLine, paintChar, showText, showType3Text, setCharWidthAndBounds), PDF.js commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0, Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Differences from pdf.js: the browser draws glyphs with fillText/strokeText of a FontFace; here every glyph is drawn
// from its outline (the path generator branch of paintChar), so the font size clamping (fontSizeScale), the remeasure /
// measureText width fitting, isInvalidPDFjsFont text and the rotated vertical glyph placement are left out. Glyph paths
// are cached per font and glyph. Fonts without an embedded program (MissingFile) have no outlines and draw nothing.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    public sealed partial class CanvasGraphics
    {
        private static readonly ConditionalWeakTable<Font, Dictionary<int, CfxPath>> GlyphPathCache =
            new ConditionalWeakTable<Font, Dictionary<int, CfxPath>>();

        private List<CfxPath> _pendingTextPaths;

        private void BeginText()
        {
            _current.TextMatrix = null;
            _current.TextMatrixScale = 1;
            _current.X = _current.LineX = 0;
            _current.Y = _current.LineY = 0;
        }

        private void EndText()
        {
            List<CfxPath> paths = _pendingTextPaths;
            _pendingTextPaths = null;
            if (paths == null) return;
            CfxPath all = new CfxPath();
            foreach (CfxPath p in paths) all.Append(p, null);
            // As ctx.clip(newPath): an empty path clips everything.
            if (all.Count == 0) all.AppendRect(0, 0, 0, 0);
            _drv.SetClipPathFill(all, null, FillOptions(false, _antiAlias));
        }

        private void MoveText(double x, double y)
        {
            _current.X = _current.LineX += x;
            _current.Y = _current.LineY += y;
        }

        private void SetTextMatrix(double[] matrix)
        {
            if (matrix == null) return;
            _current.TextMatrix = matrix;
            _current.TextMatrixScale = Hypot(matrix[0], matrix[1]);
            _current.X = _current.LineX = 0;
            _current.Y = _current.LineY = 0;
        }

        private void SetFont(string fontRefName, double size)
        {
            object fontObj = fontRefName != null && _services.Objects != null ? _services.Objects.Get(fontRefName) : null;
            if (fontObj == null) throw new InvalidOperationException("Can't find font for " + fontRefName);
            double[] fm = null;
            Font font = fontObj as Font;
            Type3RenderFont type3 = fontObj as Type3RenderFont;
            if (font != null) fm = font.FontMatrix;
            else if (type3 != null) fm = type3.FontMatrix;
            _current.FontMatrix = fm != null && fm.Length >= 6 ? fm : CanvasExtraState.FontIdentityMatrix;

            // The spec for Tf (setFont) says that 'size' specifies the font 'scale', and in some docs this can be
            // negative (inverted x-y axes).
            if (size < 0)
            {
                size = -size;
                _current.FontDirection = -1;
            }
            else
            {
                _current.FontDirection = 1;
            }
            _current.Font = fontObj;
            _current.FontSize = size;
        }

        private static CfxPath GetGlyphPath(Font font, int glyphId)
        {
            if (glyphId < 0) return null;
            Dictionary<int, CfxPath> cache = GlyphPathCache.GetOrCreateValue(font);
            lock (cache)
            {
                CfxPath path;
                if (cache.TryGetValue(glyphId, out path)) return path;
                try
                {
                    GlyphOutline outline = font.GetGlyphOutline(glyphId);
                    path = outline == null ? null : BuildPath(outline.GetPath());
                }
                catch (Exception)
                {
                    path = null; // A corrupt glyph draws nothing.
                }
                cache[glyphId] = path;
                return path;
            }
        }

        private void ShowText(IList glyphs)
        {
            if (glyphs == null) return;
            CanvasExtraState current = _current;
            Type3RenderFont type3 = current.Font as Type3RenderFont;
            if (type3 != null)
            {
                bool startedT3 = BeginElement();
                try { ShowType3Text(type3, glyphs); }
                finally { EndElement(startedT3); }
                return;
            }
            Font font = current.Font as Font;
            double fontSize = current.FontSize;
            if (font == null || fontSize == 0) return;

            bool started = BeginElement();
            try
            {
                double charSpacing = current.CharSpacing;
                double wordSpacing = current.WordSpacing;
                int fontDirection = current.FontDirection;
                double textHScale = current.TextHScale * fontDirection;
                bool vertical = font.Vertical;
                double spacingDir = vertical ? 1 : -1;
                double widthAdvanceScale = fontSize * current.FontMatrix[0];

                double[] m = _ctm;
                if (current.TextMatrix != null) m = CanvasUtil.Mul(m, current.TextMatrix);
                m = CanvasUtil.Mul(m, new[] { 1.0, 0, 0, 1, current.X, current.Y + current.TextRise });
                m = CanvasUtil.Mul(m, new[] { textHScale, 0, 0, fontDirection > 0 ? -1.0 : 1.0, 0, 0 });

                int mode = current.TextRenderingMode;
                int fillStrokeMode = mode & TextRenderingMode.FillStrokeMask;
                bool needsFill = fillStrokeMode == TextRenderingMode.Fill || fillStrokeMode == TextRenderingMode.FillStroke;
                bool needsStroke = fillStrokeMode == TextRenderingMode.Stroke || fillStrokeMode == TextRenderingMode.FillStroke;
                bool addToPath = (mode & TextRenderingMode.AddToPathFlag) != 0;

                double lineWidth = current.LineWidth;
                double scale = current.TextMatrixScale;
                if (scale == 0 || lineWidth == 0)
                {
                    if (needsStroke) lineWidth = SinglePixelWidth(m);
                }
                else
                {
                    lineWidth /= scale;
                }

                double x = 0;
                for (int i = 0; i < glyphs.Count; i++)
                {
                    object item = glyphs[i];
                    Glyph glyph = item as Glyph;
                    if (glyph == null)
                    {
                        x += spacingDir * CanvasUtil.Num(item) * fontSize / 1000;
                        continue;
                    }

                    double spacing = (glyph.IsSpace ? wordSpacing : 0) + charSpacing;
                    double width = glyph.Width;
                    double scaledX, scaledY;
                    if (vertical)
                    {
                        double[] vmetric = glyph.VMetric;
                        if (vmetric != null && vmetric.Length >= 3)
                        {
                            double vx = -vmetric[1] * widthAdvanceScale;
                            double vy = vmetric[2] * widthAdvanceScale;
                            width = -vmetric[0];
                            scaledX = vx;
                            scaledY = x + vy;
                        }
                        else
                        {
                            scaledX = 0;
                            scaledY = x;
                        }
                    }
                    else
                    {
                        scaledX = x;
                        scaledY = 0;
                    }

                    if (_contentVisible && font.MissingFile && (needsFill || needsStroke || addToPath))
                    {
                        // No font program: the outline comes from the bundled substitute font, by Unicode.
                        PaintSubstitute(font, glyph, m, scaledX, scaledY, fontSize, needsFill, needsStroke, addToPath, lineWidth);
                    }
                    // Only draw the glyph if it is actually in the embedded font file.
                    else if (_contentVisible && glyph.IsInFont && (needsFill || needsStroke || addToPath))
                    {
                        PaintChar(font, glyph.GlyphId, m, scaledX, scaledY, fontSize, needsFill, needsStroke, addToPath, lineWidth);
                        if (glyph.Accent != null && glyph.Accent.Offset != null)
                        {
                            PaintChar(font, glyph.Accent.GlyphId, m, scaledX + fontSize * glyph.Accent.Offset[0],
                                scaledY - fontSize * glyph.Accent.Offset[1], fontSize, needsFill, needsStroke, addToPath, lineWidth);
                        }
                    }

                    double charWidth = vertical
                        ? width * widthAdvanceScale - spacing * fontDirection
                        : width * widthAdvanceScale + spacing * fontDirection;
                    x += charWidth;
                }
                if (vertical) current.Y -= x;
                else current.X += x * textHScale;
            }
            finally
            {
                EndElement(started);
            }
        }

        /// <summary>pdf.js paintChar, the path generator branch: fills and/or strokes one glyph outline.</summary>
        private void PaintChar(Font font, int glyphId, double[] m, double x, double y, double fontSize, bool fill,
            bool stroke, bool addToPath, double lineWidth)
        {
            GlyphHintingOptions h = HintingOptions;
            if (h != null && glyphId >= 0 && font.Data != null)
            {
                double[] gm = CanvasUtil.Mul(m, new[] { fontSize, 0, 0, -fontSize, x, y });
                if (TryPaintHinted(EmbeddedFace(font), HintModeOf(h, font), glyphId, gm, fill, stroke, addToPath, lineWidth, fontSize, false)) return;
            }
            PaintGlyphPath(GetGlyphPath(font, glyphId), m, x, y, fontSize, fill, stroke, addToPath, lineWidth);
        }

        private void PaintSubstitute(Font font, Glyph glyph, double[] m, double x, double y, double fontSize, bool fill, bool stroke,
            bool addToPath, double lineWidth)
        {
            GlyphHintingOptions h = HintingOptions;
            string fontChar = glyph.FontChar;
            if (h != null && !string.IsNullOrEmpty(fontChar))
            {
                int code = char.IsHighSurrogate(fontChar[0]) && fontChar.Length > 1 ? char.ConvertToUtf32(fontChar[0], fontChar[1]) : fontChar[0];
                SubstituteFont sub = (h.SystemFonts ? SubstituteFont.ForSystem(font) : null) ?? SubstituteFont.For(font);
                int gid = sub == null ? -1 : sub.GetGlyphId(code);
                if (gid < 0 && sub != null && sub.IsSystem)
                {
                    // The system font lacks the glyph: the Foxit font, hinted as before.
                    sub = SubstituteFont.For(font);
                    gid = sub == null ? -1 : sub.GetGlyphId(code);
                }
                if (gid < 0 && h.SystemFonts && SubstituteFont.IsCjk(code))
                {
                    sub = SubstituteFont.ForCjk(code);
                    gid = sub == null ? -1 : sub.GetGlyphId(code);
                }
                if (gid >= 0)
                {
                    double[] gm = CanvasUtil.Mul(m, new[] { fontSize, 0, 0, -fontSize, x, y });
                    FtFontFace face = SubstituteFace(sub);
                    if (TryPaintHinted(face, sub.IsSystem ? h.SystemHint : h.Substitute, gid, gm, fill, stroke, addToPath, lineWidth, fontSize, true, sub.IsSystem)) return;
                    // Too large or too small to hint: keep the chosen font, unhinted.
                    if (sub.IsSystem && TryPaintUnhinted(face, gid, gm, fill, stroke, addToPath, lineWidth, fontSize)) return;
                }
            }
            PaintGlyphPath(GetSubstitutePath(font, glyph), m, x, y, fontSize, fill, stroke, addToPath, lineWidth);
        }

        private static readonly ConditionalWeakTable<Font, Dictionary<int, CfxPath>> SubstitutePathCache =
            new ConditionalWeakTable<Font, Dictionary<int, CfxPath>>();

        /// <summary>The outline of a glyph of a font without a program, from the bundled substitute font.</summary>
        private static CfxPath GetSubstitutePath(Font font, Glyph glyph)
        {
            string fontChar = glyph.FontChar;
            if (string.IsNullOrEmpty(fontChar)) return null;
            int code = char.IsHighSurrogate(fontChar[0]) && fontChar.Length > 1 ? char.ConvertToUtf32(fontChar[0], fontChar[1]) : fontChar[0];
            Dictionary<int, CfxPath> cache = SubstitutePathCache.GetOrCreateValue(font);
            lock (cache)
            {
                CfxPath path;
                if (cache.TryGetValue(code, out path)) return path;
                SubstituteFont sub = SubstituteFont.For(font);
                GlyphOutline outline = sub == null ? null : sub.GetOutline(code);
                path = outline == null ? null : BuildPath(outline.GetPath());
                cache[code] = path;
                return path;
            }
        }

        private void PaintGlyphPath(CfxPath path, double[] m, double x, double y, double fontSize, bool fill,
            bool stroke, bool addToPath, double lineWidth)
        {
            if (path == null || path.Count == 0)
            {
                if (addToPath)
                {
                    if (_pendingTextPaths == null) _pendingTextPaths = new List<CfxPath>();
                }
                return;
            }
            // translate(x, y), scale(fontSize, -fontSize)
            double[] gm = CanvasUtil.Mul(m, new[] { fontSize, 0, 0, -fontSize, x, y });
            GlyphPlacement.Place(gm, _services.TextSnapBaseline,
                _antiAlias ? _services.TextOffsetX : _services.TextOffsetXNoAa, _services.TextOffsetY);
            PaintGlyphPathFinal(path, gm, fill, stroke, addToPath, lineWidth, fontSize);
        }

        /// <summary>Fills, strokes and/or collects a glyph path under the final glyph matrix (origin included).</summary>
        private void PaintGlyphPathFinal(CfxPath path, double[] gm, bool fill, bool stroke, bool addToPath, double lineWidth, double fontSize)
        {
            if (path == null || path.Count == 0)
            {
                if (addToPath && _pendingTextPaths == null) _pendingTextPaths = new List<CfxPath>();
                return;
            }
            if (fill) DrawFill(path, gm, false);
            if (stroke) DrawStrokeCore(path, gm, MakeGraphState(lineWidth / fontSize, 1));
            if (addToPath)
            {
                CfxPath device = new CfxPath(path);
                device.Transform(CanvasUtil.ToCfx(gm));
                if (_pendingTextPaths == null) _pendingTextPaths = new List<CfxPath>();
                _pendingTextPaths.Add(device);
            }
        }

        /// <summary>pdf.js showType3Text: every glyph is a small operator list.</summary>
        private void ShowType3Text(Type3RenderFont font, IList glyphs)
        {
            CanvasExtraState current = _current;
            double fontSize = current.FontSize;
            int fontDirection = current.FontDirection;
            double spacingDir = font.Vertical ? 1 : -1;
            double charSpacing = current.CharSpacing;
            double wordSpacing = current.WordSpacing;
            double textHScale = current.TextHScale * fontDirection;
            double[] fontMatrix = current.FontMatrix ?? CanvasExtraState.FontIdentityMatrix;
            bool isTextVisible = current.TextRenderingMode != TextRenderingMode.Invisible;
            if (fontSize == 0) return;

            double[] saved = _ctm;
            try
            {
                double[] m = _ctm;
                if (current.TextMatrix != null) m = CanvasUtil.Mul(m, current.TextMatrix);
                m = CanvasUtil.Mul(m, new[] { 1.0, 0, 0, 1, current.X, current.Y + current.TextRise });
                m = CanvasUtil.Mul(m, new[] { textHScale, 0, 0, (double)fontDirection, 0, 0 });
                _ctm = m;

                for (int i = 0; i < glyphs.Count; i++)
                {
                    object item = glyphs[i];
                    Glyph glyph = item as Glyph;
                    if (glyph == null)
                    {
                        double spacingLength = spacingDir * CanvasUtil.Num(item) * fontSize / 1000;
                        _ctm = CanvasUtil.Mul(_ctm, new[] { 1.0, 0, 0, 1, spacingLength, 0 });
                        current.X += spacingLength * textHScale;
                        continue;
                    }

                    double spacing = (glyph.IsSpace ? wordSpacing : 0) + charSpacing;
                    OperatorList operatorList = null;
                    if (glyph.OperatorListId != null && font.CharProcOperatorLists != null)
                    {
                        font.CharProcOperatorLists.TryGetValue(glyph.OperatorListId, out operatorList);
                    }
                    if (operatorList == null)
                    {
                        PdfLog.Warn("Type3 character \"" + glyph.OperatorListId + "\" is not available.");
                    }
                    else if (_contentVisible && isTextVisible)
                    {
                        Save();
                        int floor = _stackFloor;
                        _stackFloor = _stateStack.Count;
                        _type3Depth++;
                        try
                        {
                            _ctm = CanvasUtil.Mul(_ctm, new[] { fontSize, 0, 0, fontSize, 0, 0 });
                            _ctm = CanvasUtil.Mul(_ctm, fontMatrix);
                            // The reference draws a Type 3 glyph from a bitmap cache at a whole pixel origin (floor).
                            _ctm[4] = Math.Floor(_ctm[4] + 1e-7);
                            _ctm[5] = Math.Floor(_ctm[5] + 1e-7);
                            ExecuteOperatorList(operatorList);
                        }
                        finally
                        {
                            _type3Depth--;
                            UnwindStateTo(_stackFloor);
                            _stackFloor = floor;
                            Restore();
                        }
                    }

                    double width = glyph.Width * fontMatrix[0] * fontSize + spacing * fontDirection;
                    _ctm = CanvasUtil.Mul(_ctm, new[] { 1.0, 0, 0, 1, width, 0 });
                    current.X += width * textHScale;
                }
            }
            finally
            {
                _ctm = saved;
            }
        }

        private int _type3Depth;

        private void SetCharWidthAndBounds(double llx, double lly, double urx, double ury)
        {
            // d1: an uncoloured glyph is painted, strokes included, with the current fill colour (PDF 32000 9.6.5).
            if (_type3Depth > 0)
            {
                _current.StrokeColor = _current.FillColor;
                _current.StrokePattern = _current.FillPattern;
                _current.PatternStroke = _current.PatternFill;
            }
            // The glyph bounding box clips the glyph description (d1), then endPath.
            ClipRect(new[] { llx, lly, urx, ury }, _ctm);
            ConsumePath(new CfxPath());
        }
    }
}
