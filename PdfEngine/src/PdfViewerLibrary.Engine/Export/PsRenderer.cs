// Port of: core/fxge/win32/cfx_psrenderer.h, cfx_psrenderer.cpp (the path, clip, image and text output; levels 2 and 3, Type 3
// and Type 42 fonts)
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Left out: CPSOutput (the GDI ExtEscape / GdiComment sink: the renderer writes to any Stream), the CFX_GlyphCache and
// CFX_Font classes (IPsFont stands for them). Differences: a Bezier segment closes its figure when the close flag is on its
// last point (CfxPath keeps it there; the C++ looked at the first point and lost the "h" after curves); an image without
// a fax encoder is written uncompressed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>The PostScript language level the renderer writes for (<c>CFX_PSRenderer::RenderingLevel</c>).</summary>
    public enum PsRenderingLevel
    {
        Level2,
        Level3,
        Level3Type42,
    }

    /// <summary>One glyph of a text run (the used members of <c>TextCharPos</c>).</summary>
    public struct PsTextCharPos
    {
        public float OriginX;
        public float OriginY;
        public int GlyphIndex;
        public bool GlyphAdjust;

        /// <summary>The 2x2 matrix [a b c d] applied to the glyph outline when <see cref="GlyphAdjust"/>.</summary>
        public float[] AdjustMatrix;

        public int FontCharWidth;
    }

    /// <summary>Writes the drawing commands of a page as PostScript (<c>CFX_PSRenderer</c>).</summary>
    public sealed class PsRenderer
    {
        private sealed class Glyph
        {
            public IPsFont Font;
            public int GlyphIndex;
            public float[] AdjustMatrix;
        }

        private const int GlyphsPerDescendantFont = 256;

        private readonly PsFontTracker _fontTracker;
        private readonly PsEncoderInterface _encoder;
        private readonly List<Glyph> _psFontList = new List<Glyph>();
        private readonly List<FxRect> _clipBoxStack = new List<FxRect>();
        private readonly MemoryStream _preamble = new MemoryStream();
        private readonly MemoryStream _output = new MemoryStream();
        private Stream _stream;
        private bool _inited;
        private bool _graphStateSet;
        private bool _colorSet;
        private PsRenderingLevel? _level;
        private uint _lastColor;
        private FxRect _clipBox;
        private CfxGraphStateData _curGraphState = new CfxGraphStateData();

        public PsRenderer(PsFontTracker fontTracker, PsEncoderInterface encoder)
        {
            if (fontTracker == null) throw new ArgumentNullException("fontTracker");
            _fontTracker = fontTracker;
            _encoder = encoder;
        }

        public FxRect GetClipBox()
        {
            return _clipBox;
        }

        public void Init(Stream stream, PsRenderingLevel level, int width, int height)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _level = level;
            _stream = stream;
            _clipBox = new FxRect(0, 0, width, height);
        }

        /// <summary>Ends the output (the <c>restore</c> that closes the page save) and flushes it to the stream.</summary>
        public void EndRendering()
        {
            if (!_inited) return;
            WriteString("\nrestore\n");
            _inited = false;
            if (_preamble.Length > 0)
            {
                _stream.Write(_preamble.GetBuffer(), 0, (int)_preamble.Length);
                _preamble.SetLength(0);
            }
            _stream.Write(_output.GetBuffer(), 0, (int)_output.Length);
            _output.SetLength(0);
        }

        private void StartRendering()
        {
            if (_inited) return;
            WriteString("\nsave\n/im/initmatrix load def\n"
                + "/n/newpath load def/m/moveto load def/l/lineto load def/c/curveto load def/h/closepath load def\n"
                + "/f/fill load def/F/eofill load def/s/stroke load def/W/clip load def/W*/eoclip load def\n"
                + "/rg/setrgbcolor load def/k/setcmykcolor load def\n"
                + "/J/setlinecap load def/j/setlinejoin load def/w/setlinewidth load def/M/setmiterlimit load def/d/setdash load def\n"
                + "/q/gsave load def/Q/grestore load def/iM/imagemask load def\n"
                + "/Tj/show load def/Ff/findfont load def/Fs/scalefont load def/Sf/setfont load def\n"
                + "/cm/concat load def/Cm/currentmatrix load def/mx/matrix load def/sm/setmatrix load def\n");
            _inited = true;
        }

        public void SaveState()
        {
            StartRendering();
            WriteString("q\n");
            _clipBoxStack.Add(_clipBox);
        }

        public void RestoreState(bool keepSaved)
        {
            StartRendering();
            WriteString("Q\n");
            if (keepSaved) WriteString("q\n");
            _colorSet = false;
            _graphStateSet = false;
            if (_clipBoxStack.Count == 0) return;
            _clipBox = _clipBoxStack[_clipBoxStack.Count - 1];
            if (!keepSaved) _clipBoxStack.RemoveAt(_clipBoxStack.Count - 1);
        }

        private void OutputPath(CfxPath path, CfxMatrix? objectToDevice)
        {
            StringBuilder buf = new StringBuilder();
            int size = path.Count;
            for (int i = 0; i < size; i++)
            {
                CfxPointType type = path.GetType(i);
                bool closing = path.IsClosingFigure(i);
                CfxPointF pos = path.GetPoint(i);
                if (objectToDevice.HasValue) pos = objectToDevice.Value.Transform(pos);
                buf.Append(Num(pos.X)).Append(' ').Append(Num(pos.Y));
                switch (type)
                {
                    case CfxPointType.Move:
                        buf.Append(" m ");
                        break;
                    case CfxPointType.Line:
                        buf.Append(" l ");
                        if (closing) buf.Append("h ");
                        break;
                    case CfxPointType.Bezier:
                    {
                        if (i + 2 >= size) goto done;
                        CfxPointF pos1 = path.GetPoint(i + 1);
                        CfxPointF pos2 = path.GetPoint(i + 2);
                        if (objectToDevice.HasValue)
                        {
                            pos1 = objectToDevice.Value.Transform(pos1);
                            pos2 = objectToDevice.Value.Transform(pos2);
                        }
                        buf.Append(' ').Append(Num(pos1.X)).Append(' ').Append(Num(pos1.Y)).Append(' ')
                            .Append(Num(pos2.X)).Append(' ').Append(Num(pos2.Y)).Append(" c");
                        if (closing || path.IsClosingFigure(i + 2)) buf.Append(" h");
                        buf.Append('\n');
                        i += 2;
                        break;
                    }
                }
            }
        done:
            WriteString(buf.ToString());
        }

        public void SetClipPathFill(CfxPath path, CfxMatrix? objectToDevice, CfxFillRenderOptions fillOptions)
        {
            StartRendering();
            OutputPath(path, objectToDevice);
            CfxFloatRect rect = path.GetBoundingBox();
            if (objectToDevice.HasValue) rect = objectToDevice.Value.TransformRect(rect);
            // The C++ stores these in this (left, left + right, top + bottom, bottom) order; its own unit test pins it.
            _clipBox.Left = (int)rect.Left;
            _clipBox.Right = (int)(rect.Left + rect.Right);
            _clipBox.Top = (int)(rect.Top + rect.Bottom);
            _clipBox.Bottom = (int)rect.Bottom;
            WriteString("W");
            if (fillOptions.FillType != CfxFillType.Winding) WriteString("*");
            WriteString(" n\n");
        }

        public void SetClipPathStroke(CfxPath path, CfxMatrix objectToDevice, CfxGraphStateData graphState)
        {
            StartRendering();
            SetGraphState(graphState);
            WriteString(MatrixPrefix(objectToDevice));
            OutputPath(path, null);
            CfxFloatRect rect = path.GetBoundingBoxForStrokePath(graphState.LineWidth, graphState.MiterLimit);
            _clipBox.Intersect(objectToDevice.TransformRect(rect).GetOuterRect());
            WriteString("strokepath W n sm\n");
        }

        private static string MatrixPrefix(CfxMatrix m)
        {
            return "mx Cm [" + Num(m.A) + " " + Num(m.B) + " " + Num(m.C) + " " + Num(m.D) + " " + Num(m.E) + " " + Num(m.F) + "]cm ";
        }

        /// <summary>Fills and/or strokes a path; false (nothing written) when a colour is translucent or both are transparent.</summary>
        public bool DrawPath(CfxPath path, CfxMatrix? objectToDevice, CfxGraphStateData graphState, uint fillColor,
            uint strokeColor, CfxFillRenderOptions fillOptions)
        {
            StartRendering();
            int fillAlpha = (int)(fillColor >> 24);
            int strokeAlpha = (int)(strokeColor >> 24);
            if (fillAlpha != 0 && fillAlpha < 255) return false;
            if (strokeAlpha != 0 && strokeAlpha < 255) return false;
            if (fillAlpha == 0 && strokeAlpha == 0) return false;

            if (strokeAlpha != 0)
            {
                SetGraphState(graphState);
                if (objectToDevice.HasValue) WriteString(MatrixPrefix(objectToDevice.Value));
            }

            OutputPath(path, strokeAlpha != 0 ? null : objectToDevice);
            if (fillOptions.FillType != CfxFillType.NoFill && fillAlpha != 0)
            {
                SetColor(fillColor);
                if (fillOptions.FillType == CfxFillType.Winding)
                {
                    WriteString(strokeAlpha != 0 ? "q f Q " : "f");
                }
                else if (fillOptions.FillType == CfxFillType.EvenOdd)
                {
                    WriteString(strokeAlpha != 0 ? "q F Q " : "F");
                }
            }

            if (strokeAlpha != 0)
            {
                SetColor(strokeColor);
                WriteString("s");
                if (objectToDevice.HasValue) WriteString(" sm");
            }
            WriteString("\n");
            return true;
        }

        private void SetGraphState(CfxGraphStateData graphState)
        {
            StringBuilder buf = new StringBuilder();
            if (!_graphStateSet || _curGraphState.LineCap != graphState.LineCap)
            {
                buf.Append((int)graphState.LineCap).Append(" J\n");
            }
            if (!_graphStateSet || !SameDash(_curGraphState.DashArray, graphState.DashArray))
            {
                buf.Append('[');
                foreach (float dash in graphState.DashArray) buf.Append(Num(dash)).Append(' ');
                buf.Append(']').Append(Num(graphState.DashPhase)).Append(" d\n");
            }
            if (!_graphStateSet || _curGraphState.LineJoin != graphState.LineJoin)
            {
                buf.Append((int)graphState.LineJoin).Append(" j\n");
            }
            if (!_graphStateSet || _curGraphState.LineWidth != graphState.LineWidth)
            {
                buf.Append(Num(graphState.LineWidth)).Append(" w\n");
            }
            if (!_graphStateSet || _curGraphState.MiterLimit != graphState.MiterLimit)
            {
                buf.Append(Num(graphState.MiterLimit)).Append(" M\n");
            }
            _curGraphState = new CfxGraphStateData(graphState);
            _graphStateSet = true;
            WriteString(buf.ToString());
        }

        private static bool SameDash(float[] a, float[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        public bool SetDIBits(DibBase bitmap, uint color, int left, int top)
        {
            StartRendering();
            CfxMatrix matrix = GetFlipMatrix(bitmap.Width, bitmap.Height, left, top);
            return DrawDIBits(bitmap, color, matrix, new FxDibResampleOptions());
        }

        public bool StretchDIBits(DibBase bitmap, uint color, int destLeft, int destTop, int destWidth, int destHeight,
            FxDibResampleOptions options)
        {
            StartRendering();
            CfxMatrix matrix = GetFlipMatrix(destWidth, destHeight, destLeft, destTop);
            return DrawDIBits(bitmap, color, matrix, options);
        }

        /// <summary>CFX_RenderDevice::GetFlipMatrix.</summary>
        public static CfxMatrix GetFlipMatrix(float width, float height, float left, float top)
        {
            return new CfxMatrix(width, 0, 0, -height, left, top + height);
        }

        /// <summary>
        /// Draws a bitmap onto the unit square transformed by <paramref name="matrix"/>, its top row at y = 1. False when the
        /// bitmap has an alpha channel, a translucent mask or no data, which the caller must draw another way.
        /// </summary>
        public bool DrawDIBits(DibBase bitmap, uint color, CfxMatrix matrix, FxDibResampleOptions options)
        {
            StartRendering();
            if ((matrix.A == 0 && matrix.B == 0) || (matrix.C == 0 && matrix.D == 0)) return true;
            if (bitmap.IsAlphaFormat) return false;
            int alpha = (int)(color >> 24);
            if (bitmap.IsMaskFormat && (alpha < 255 || bitmap.Bpp != 1)) return false;

            WriteString("q\n");
            StringBuilder buf = new StringBuilder();
            buf.Append('[').Append(Num(matrix.A)).Append(' ').Append(Num(matrix.B)).Append(' ').Append(Num(matrix.C)).Append(' ')
                .Append(Num(matrix.D)).Append(' ').Append(Num(matrix.E)).Append(' ').Append(Num(matrix.F)).Append("]cm ");
            int width = bitmap.Width;
            int height = bitmap.Height;
            buf.Append(width).Append(' ').Append(height);

            if (bitmap.Bpp == 1 && !bitmap.HasPalette)
            {
                bool compressed;
                byte[] data = FaxCompressData(bitmap, out compressed);
                if (data == null || data.Length == 0) return false;
                if (bitmap.IsMaskFormat)
                {
                    SetColor(color);
                    _colorSet = false;
                    buf.Append(" true[");
                }
                else
                {
                    buf.Append(" 1[");
                }
                buf.Append(width).Append(" 0 0 -").Append(height).Append(" 0 ").Append(height).Append("]currentfile/ASCII85Decode filter ");
                if (compressed)
                {
                    buf.Append("<</K -1/EndOfBlock false/Columns ").Append(width).Append("/Rows ").Append(height)
                        .Append(">>/CCITTFaxDecode filter ");
                }
                buf.Append(bitmap.IsMaskFormat ? "iM\n" : "false 1 colorimage\n");
                WriteString(buf.ToString());
                WritePsBinary(data);
            }
            else
            {
                DibBase source = bitmap;
                switch (bitmap.Format)
                {
                    case FxDibFormat.Rgb1bpp:
                    case FxDibFormat.Bgrx:
                        source = bitmap.ConvertTo(FxDibFormat.Bgr);
                        break;
                    case FxDibFormat.Rgb8bpp:
                        if (bitmap.HasPalette) source = bitmap.ConvertTo(FxDibFormat.Bgr);
                        break;
                }
                if (source == null)
                {
                    WriteString("\nQ\n");
                    return false;
                }

                int bytesPerPixel = source.Bpp / 8;
                byte[] output;
                string filter = string.Empty;
                byte[] jpeg = null;
                if ((_level.Value == PsRenderingLevel.Level2 || options.Lossy) && _encoder != null && _encoder.JpegEncode != null)
                {
                    jpeg = _encoder.JpegEncode(source);
                }
                if (jpeg != null)
                {
                    output = jpeg;
                    filter = "/DCTDecode filter ";
                }
                else
                {
                    long size = (long)bytesPerPixel * width * height;
                    if (size > int.MaxValue)
                    {
                        WriteString("\nQ\n");
                        return false;
                    }
                    int pitch = bytesPerPixel * width;
                    output = new byte[size];
                    for (int row = 0; row < height; row++)
                    {
                        int offset;
                        byte[] scan = source.GetScanline(row, out offset);
                        int d = row * pitch;
                        if (bytesPerPixel == 3)
                        {
                            for (int col = 0; col < width; col++, offset += 3)
                            {
                                output[d++] = scan[offset + 2];
                                output[d++] = scan[offset + 1];
                                output[d++] = scan[offset];
                            }
                        }
                        else
                        {
                            Buffer.BlockCopy(scan, offset, output, d, pitch);
                        }
                    }
                    string compressFilter;
                    byte[] compressed = PsCompressData(output, out compressFilter);
                    if (compressed != null)
                    {
                        output = compressed;
                        filter = compressFilter;
                    }
                }
                buf.Append(" 8[").Append(width).Append(" 0 0 -").Append(height).Append(" 0 ").Append(height).Append(']');
                buf.Append("currentfile/ASCII85Decode filter ");
                if (filter.Length != 0) buf.Append(filter);
                buf.Append("false ").Append(bytesPerPixel).Append(" colorimage\n");
                WriteString(buf.ToString());
                WritePsBinary(output);
            }
            WriteString("\nQ\n");
            return true;
        }

        private void SetColor(uint color)
        {
            if (_colorSet && _lastColor == color) return;
            double r = ((color >> 16) & 0xFF) / 255.0, g = ((color >> 8) & 0xFF) / 255.0, b = (color & 0xFF) / 255.0;
            WriteString(Num((float)r) + " " + Num((float)g) + " " + Num((float)b) + " rg\n");
            _colorSet = true;
            _lastColor = color;
        }

        private void FindPsFontGlyph(IPsFont font, PsTextCharPos charPos, out int psFontNum, out int psGlyphIndex)
        {
            for (int i = 0; i < _psFontList.Count; ++i)
            {
                Glyph glyph = _psFontList[i];
                if (ReferenceEquals(glyph.Font, font) && glyph.GlyphIndex == charPos.GlyphIndex
                    && (glyph.AdjustMatrix != null) == charPos.GlyphAdjust)
                {
                    bool found;
                    if (glyph.AdjustMatrix != null)
                    {
                        const float epsilon = 0.01f;
                        found = Math.Abs(glyph.AdjustMatrix[0] - charPos.AdjustMatrix[0]) < epsilon
                            && Math.Abs(glyph.AdjustMatrix[1] - charPos.AdjustMatrix[1]) < epsilon
                            && Math.Abs(glyph.AdjustMatrix[2] - charPos.AdjustMatrix[2]) < epsilon
                            && Math.Abs(glyph.AdjustMatrix[3] - charPos.AdjustMatrix[3]) < epsilon;
                    }
                    else
                    {
                        found = true;
                    }
                    if (found)
                    {
                        psFontNum = i / 256;
                        psGlyphIndex = i % 256;
                        return;
                    }
                }
            }

            _psFontList.Add(new Glyph { Font = font, GlyphIndex = charPos.GlyphIndex });
            psFontNum = (_psFontList.Count - 1) / 256;
            psGlyphIndex = (_psFontList.Count - 1) % 256;
            if (psGlyphIndex == 0)
            {
                WriteString("8 dict begin/FontType 3 def/FontMatrix[1 0 0 1 0 0]def\n"
                    + "/FontBBox[0 0 0 0]def/Encoding 256 array def 0 1 255{Encoding exch/.notdef put}for\n"
                    + "/CharProcs 1 dict def CharProcs begin/.notdef {} def end\n"
                    + "/BuildGlyph{1 0 -10 -10 10 10 setcachedevice exch/CharProcs get exch 2 copy known not{pop/.notdef}if get exec}bind def\n"
                    + "/BuildChar{1 index/Encoding get exch get 1 index/BuildGlyph get exec}bind def\n"
                    + "currentdict end\n"
                    + "/X" + psFontNum.ToString(CultureInfo.InvariantCulture) + " exch definefont pop\n");
            }

            if (charPos.GlyphAdjust)
            {
                _psFontList[_psFontList.Count - 1].AdjustMatrix = new[]
                {
                    charPos.AdjustMatrix[0], charPos.AdjustMatrix[1], charPos.AdjustMatrix[2], charPos.AdjustMatrix[3]
                };
            }

            CfxMatrix matrix = CfxMatrix.Identity;
            if (charPos.GlyphAdjust)
            {
                matrix = new CfxMatrix(charPos.AdjustMatrix[0], charPos.AdjustMatrix[1], charPos.AdjustMatrix[2],
                    charPos.AdjustMatrix[3], 0, 0);
            }
            CfxPath path = font.LoadGlyphPath(charPos.GlyphIndex, charPos.FontCharWidth);
            if (path == null) return;

            CfxPath transformed = new CfxPath(path);
            if (charPos.GlyphAdjust) transformed.Transform(matrix);

            string num = psFontNum.ToString(CultureInfo.InvariantCulture);
            string idx = psGlyphIndex.ToString(CultureInfo.InvariantCulture);
            StringBuilder buf = new StringBuilder();
            buf.Append("/X").Append(num).Append(" Ff/CharProcs get begin/").Append(idx).Append("{n ");
            for (int p = 0; p < transformed.Count; p++)
            {
                CfxPointF point = transformed.GetPoint(p);
                switch (transformed.GetType(p))
                {
                    case CfxPointType.Move:
                        buf.Append(Num(point.X)).Append(' ').Append(Num(point.Y)).Append(" m\n");
                        break;
                    case CfxPointType.Line:
                        buf.Append(Num(point.X)).Append(' ').Append(Num(point.Y)).Append(" l\n");
                        break;
                    case CfxPointType.Bezier:
                    {
                        if (p + 2 >= transformed.Count) break;
                        CfxPointF point1 = transformed.GetPoint(p + 1);
                        CfxPointF point2 = transformed.GetPoint(p + 2);
                        buf.Append(Num(point.X)).Append(' ').Append(Num(point.Y)).Append(' ').Append(Num(point1.X)).Append(' ')
                            .Append(Num(point1.Y)).Append(' ').Append(Num(point2.X)).Append(' ').Append(Num(point2.Y)).Append(" c\n");
                        p += 2;
                        break;
                    }
                }
            }
            buf.Append("f}bind def end\n");
            buf.Append("/X").Append(num).Append(" Ff/Encoding get ").Append(idx).Append('/').Append(idx).Append(" put\n");
            WriteString(buf.ToString());
        }

        private void DrawTextAsType3Font(PsTextCharPos[] charPos, IPsFont font, float fontSize, StringBuilder buf)
        {
            int lastFontNum = -1;
            for (int i = 0; i < charPos.Length; i++)
            {
                int psFontNum, psGlyphIndex;
                FindPsFontGlyph(font, charPos[i], out psFontNum, out psGlyphIndex);
                if (lastFontNum != psFontNum)
                {
                    buf.Append("/X").Append(psFontNum).Append(" Ff ").Append(Num(fontSize)).Append(" Fs Sf ");
                    lastFontNum = psFontNum;
                }
                buf.Append(Num(charPos[i].OriginX)).Append(' ').Append(Num(charPos[i].OriginY)).Append(" m");
                buf.Append('<').Append(psGlyphIndex.ToString("X2", CultureInfo.InvariantCulture)).Append(">Tj\n");
            }
        }

        private bool DrawTextAsType42Font(PsTextCharPos[] charPos, IPsFont font, float fontSize, StringBuilder buf)
        {
            if (_level != PsRenderingLevel.Level3Type42) return false;
            if (!font.CanEmbedAsType42) return false;

            bool isExistingFont = _fontTracker.SeenFontObject(font);
            if (!isExistingFont)
            {
                string fontData = GenerateType42FontData(font);
                if (fontData.Length == 0) return false;
                _fontTracker.AddFontObject(font);
                WriteBytes(_preamble, fontData);
            }

            buf.Append('/').Append(font.PsName).Append(' ').Append(Num(fontSize)).Append(" selectfont\n");
            for (int i = 0; i < charPos.Length; ++i)
            {
                buf.Append(Num(charPos[i].OriginX)).Append(' ').Append(Num(charPos[i].OriginY)).Append(" m");
                int hi = (charPos[i].GlyphIndex / 256) & 0xFF;
                int lo = charPos[i].GlyphIndex % 256;
                buf.Append('<').Append(hi.ToString("X2", CultureInfo.InvariantCulture)).Append(lo.ToString("X2", CultureInfo.InvariantCulture))
                    .Append(">Tj\n");
            }
            return true;
        }

        /// <summary>Draws a run of glyphs; false (nothing written) when the colour is translucent.</summary>
        public bool DrawText(PsTextCharPos[] charPos, IPsFont font, CfxMatrix objectToDevice, float fontSize, uint color)
        {
            // Check the object to device matrix first, since it can scale the font size.
            if ((objectToDevice.A == 0 && objectToDevice.B == 0) || (objectToDevice.C == 0 && objectToDevice.D == 0)) return true;

            // Do not send near zero font sizes to printers (crbug.com/767343).
            float scale = Math.Min(objectToDevice.GetXUnit(), objectToDevice.GetYUnit());
            const float epsilon = 0.01f;
            if (Math.Abs(fontSize * scale) < epsilon) return true;

            StartRendering();
            if ((color >> 24) < 255) return false;

            SetColor(color);
            StringBuilder buf = new StringBuilder();
            buf.Append("q[").Append(Num(objectToDevice.A)).Append(' ').Append(Num(objectToDevice.B)).Append(' ')
                .Append(Num(objectToDevice.C)).Append(' ').Append(Num(objectToDevice.D)).Append(' ')
                .Append(Num(objectToDevice.E)).Append(' ').Append(Num(objectToDevice.F)).Append("]cm\n");
            if (!DrawTextAsType42Font(charPos, font, fontSize, buf))
            {
                DrawTextAsType3Font(charPos, font, fontSize, buf);
            }
            buf.Append("Q\n");
            WriteString(buf.ToString());
            return true;
        }

        private byte[] FaxCompressData(DibBase src, out bool compressed)
        {
            compressed = false;
            int width = src.Width;
            int height = src.Height;
            int pitch = (int)src.Pitch;
            long pixelCount = (long)width * height;
            if (pixelCount > 128 && _encoder != null && _encoder.FaxEncode != null)
            {
                byte[] encoded = _encoder.FaxEncode(src);
                if (encoded != null && encoded.Length != 0)
                {
                    compressed = true;
                    return encoded;
                }
            }
            // PostScript wants the rows packed to whole bytes; the bitmap pitch may be larger (a deliberate fix of the C++, which
            // copied the padded rows).
            int rowBytes = Math.Min(pitch, (width + 7) / 8);
            byte[] result = new byte[(long)rowBytes * height];
            for (int row = 0; row < height; row++)
            {
                int offset;
                byte[] scan = src.GetScanline(row, out offset);
                Buffer.BlockCopy(scan, offset, result, row * rowBytes, rowBytes);
            }
            return result;
        }

        private byte[] PsCompressData(byte[] src, out string filter)
        {
            filter = string.Empty;
            if (src.Length < 1024 || _encoder == null) return null;
            Func<byte[], byte[]> encode;
            string name;
            if (_level.Value == PsRenderingLevel.Level3 || _level.Value == PsRenderingLevel.Level3Type42)
            {
                encode = _encoder.FlateEncode;
                name = "/FlateDecode filter ";
            }
            else
            {
                encode = _encoder.RunLengthEncode;
                name = "/RunLengthDecode filter ";
            }
            if (encode == null) return null;
            byte[] result = encode(src);
            if (result == null || result.Length == 0 || result.Length >= src.Length) return null;
            filter = name;
            return result;
        }

        private void WritePsBinary(byte[] data)
        {
            byte[] encoded = _encoder != null && _encoder.A85Encode != null ? _encoder.A85Encode(data) : null;
            byte[] result = encoded == null || encoded.Length == 0 ? data : encoded;
            _output.Write(result, 0, result.Length);
        }

        private void WriteString(string str)
        {
            WriteBytes(_output, str);
        }

        private static void WriteBytes(MemoryStream stream, string str)
        {
            byte[] bytes = new byte[str.Length];
            for (int i = 0; i < str.Length; i++) bytes[i] = (byte)str[i];
            stream.Write(bytes, 0, bytes.Length);
        }

        /// <summary>A float as C++ <c>ostream &lt;&lt;</c> writes it: six significant digits, "e-05" style exponents.</summary>
        internal static string Num(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value == 0) return "0";
            string s = ((double)value).ToString("G6", CultureInfo.InvariantCulture);
            return s.IndexOf('E') >= 0 ? s.Replace('E', 'e') : s;
        }

        // ---- Type 42 ----

        /// <summary>The Type 42 sfnts array of a font program, or null for no data or data over the 64 KiB string limit.</summary>
        public static string GenerateType42SfntDataForTesting(string psName, byte[] fontData)
        {
            return GenerateType42SfntData(psName, fontData);
        }

        /// <summary>The Type 42 font dictionaries (one per group of glyphs) and the composite font that maps them.</summary>
        public static string GenerateType42FontDictionaryForTesting(string psName, FxRect bbox, int numGlyphs,
            int glyphsPerDescendantFont)
        {
            return GenerateType42FontDictionary(psName, bbox, numGlyphs, glyphsPerDescendantFont);
        }

        private static string GenerateType42SfntData(string psName, byte[] fontData)
        {
            if (fontData == null || fontData.Length == 0) return null;

            // Per Type 42 font spec.
            const int maxSfntStringSize = 65535;
            if (fontData.Length > maxSfntStringSize) return null;

            // Each byte is written as 2 ASCIIHex characters, so really 64 chars per line.
            const int maxBytesPerLine = 32;
            StringBuilder output = new StringBuilder();
            output.Append('/').Append(psName).Append("_sfnts [\n<\n");
            int bytesPerLine = 0;
            foreach (byte datum in fontData)
            {
                output.Append(datum.ToString("X2", CultureInfo.InvariantCulture));
                bytesPerLine++;
                if (bytesPerLine == maxBytesPerLine)
                {
                    output.Append('\n');
                    bytesPerLine = 0;
                }
            }

            // Pad with ASCIIHex NUL character per Type 42 font spec if needed.
            if (fontData.Length % 2 == 0) output.Append("00");

            output.Append("\n>\n] def\n");
            return output.ToString();
        }

        private static string GenerateType42FontDictionary(string psName, FxRect bbox, int numGlyphs, int glyphsPerDescendantFont)
        {
            if (glyphsPerDescendantFont <= 0 || glyphsPerDescendantFont > GlyphsPerDescendantFont)
            {
                throw new ArgumentOutOfRangeException("glyphsPerDescendantFont");
            }
            int descendantFontCount = (numGlyphs + glyphsPerDescendantFont - 1) / glyphsPerDescendantFont;
            CultureInfo ci = CultureInfo.InvariantCulture;
            StringBuilder output = new StringBuilder();
            for (int i = 0; i < descendantFontCount; ++i)
            {
                output.Append("8 dict begin\n");
                output.Append("/FontType 42 def\n");
                output.Append("/FontMatrix [1 0 0 1 0 0] def\n");
                output.Append("/FontName /").Append(psName).Append('_').Append(i.ToString(ci)).Append(" def\n");

                output.Append("/Encoding ").Append(glyphsPerDescendantFont.ToString(ci)).Append(" array\n");
                for (int j = 0, pos = i * glyphsPerDescendantFont; j < glyphsPerDescendantFont; ++j, ++pos)
                {
                    if (pos >= numGlyphs) break;
                    output.Append("dup ").Append(j.ToString(ci)).Append(" /c").Append(j.ToString("x2", ci)).Append(" put\n");
                }
                output.Append("readonly def\n");

                // Note: bbox is LTRB, while /FontBBox is LBRT. Writing it out as LTRB gets the correct values.
                output.Append("/FontBBox [").Append(bbox.Left.ToString(ci)).Append(' ').Append(bbox.Top.ToString(ci)).Append(' ')
                    .Append(bbox.Right.ToString(ci)).Append(' ').Append(bbox.Bottom.ToString(ci)).Append("] def\n");
                output.Append("/PaintType 0 def\n");

                output.Append("/CharStrings ").Append((glyphsPerDescendantFont + 1).ToString(ci)).Append(" dict dup begin\n");
                output.Append("/.notdef 0 def\n");
                for (int j = 0, pos = i * glyphsPerDescendantFont; j < glyphsPerDescendantFont; ++j, ++pos)
                {
                    if (pos >= numGlyphs) break;
                    output.Append("/c").Append(j.ToString("x2", ci)).Append(' ').Append(pos.ToString(ci)).Append(" def\n");
                }
                output.Append("end readonly def\n");

                output.Append("/sfnts ").Append(psName).Append("_sfnts def\n");
                output.Append("FontName currentdict end definefont pop\n");
            }

            output.Append("6 dict begin\n");
            output.Append("/FontName /").Append(psName).Append(" def\n");
            output.Append("/FontType 0 def\n");
            output.Append("/FontMatrix [1 0 0 1 0 0] def\n");
            output.Append("/FMapType 2 def\n");

            output.Append("/Encoding [\n");
            for (int i = 0; i < descendantFontCount; ++i) output.Append(i.ToString(ci)).Append('\n');
            output.Append("] def\n");

            output.Append("/FDepVector [\n");
            for (int i = 0; i < descendantFontCount; ++i) output.Append('/').Append(psName).Append('_').Append(i.ToString(ci)).Append(" findfont\n");
            output.Append("] def\n");

            output.Append("FontName currentdict end definefont pop\n");
            output.Append("%%EndResource\n");
            return output.ToString();
        }

        private static string GenerateType42FontData(IPsFont font)
        {
            int numGlyphs = font.GlyphCount;
            if (numGlyphs < 0) return string.Empty;
            string psName = font.PsName;
            string sfnt = GenerateType42SfntData(psName, font.FontData);
            if (sfnt == null) return string.Empty;
            string fontDict = GenerateType42FontDictionary(psName, font.RawBBox, numGlyphs, GlyphsPerDescendantFont);
            return "%%BeginResource: font " + psName + "\n" + sfnt + fontDict;
        }
    }
}
