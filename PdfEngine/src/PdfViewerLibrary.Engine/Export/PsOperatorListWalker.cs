// Original code for PdfViewerLibrary.Engine, the C# PDF engine: an alternative backend of the evaluator's operator lists that
// writes PostScript through the PDFium CFX_PSRenderer port (PsRenderer) instead of painting a bitmap. It follows the state
// handling of the canvas renderer (Rendering/Canvas, from pdf.js src/display/canvas.js, PDF.js commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0, Copyright Mozilla Foundation) with a separate walker, because the
// canvas renderer draws through a bitmap driver.
//
// What PostScript cannot say is reported through Unsupported (translucency, blend modes, soft masks, shadings, patterns,
// isolated groups, pattern colours that paint, images with real alpha, stroked text and text clipping modes): the page
// writer then rasterises the whole page. Type 3 glyph procedures are run as ordinary content.
using System;
using System.Collections;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>A glyph source of the engine's fonts for the PostScript renderer (outlines by glyph id or, without a program, by Unicode).</summary>
    internal sealed class EnginePsFont : IPsFont
    {
        private readonly Font _font;
        private readonly bool _substitute;
        private readonly Dictionary<int, CfxPath> _cache = new Dictionary<int, CfxPath>();

        public EnginePsFont(Font font, bool substitute)
        {
            _font = font;
            _substitute = substitute;
        }

        public ulong ObjectTag { get { return 0; } }

        public string PsName { get { return "F"; } }

        public bool CanEmbedAsType42 { get { return false; } }

        public byte[] FontData { get { return null; } }

        public int GlyphCount { get { return 0; } }

        public FxRect RawBBox { get { return new FxRect(0, 0, 0, 0); } }

        public CfxPath LoadGlyphPath(int glyphIndex, int fontCharWidth)
        {
            CfxPath path;
            if (_cache.TryGetValue(glyphIndex, out path)) return path;
            try
            {
                GlyphOutline outline;
                if (_substitute)
                {
                    SubstituteFont sub = SubstituteFont.For(_font);
                    outline = sub == null ? null : sub.GetOutline(glyphIndex);
                }
                else
                {
                    outline = _font.GetGlyphOutline(glyphIndex);
                }
                path = outline == null ? null : CanvasGraphics.BuildPath(outline.GetPath());
            }
            catch (Exception)
            {
                path = null; // A corrupt glyph draws nothing.
            }
            _cache[glyphIndex] = path;
            return path;
        }
    }

    /// <summary>Walks an operator list and writes it as PostScript.</summary>
    internal sealed class PsOperatorListWalker
    {
        private sealed class State
        {
            public double[] Ctm;
            public uint FillColor = 0xFF000000;
            public uint StrokeColor = 0xFF000000;
            public bool FillPattern, StrokePattern;
            public double LineWidth = 1;
            public int LineCap;
            public int LineJoin;
            public double MiterLimit = 10;
            public double[] Dash = new double[0];
            public double DashPhase;
            public double FontSize;
            public double[] FontMatrix = { 1, 0, 0, 1, 0, 0 };
            public object Font;
            public int FontDirection = 1;
            public double CharSpacing;
            public double WordSpacing;
            public double TextHScale = 1;
            public double Leading;
            public double TextRise;
            public int TextRenderingMode;
            public double[] TextMatrix;
            public double X, Y, LineX, LineY;

            public State Clone()
            {
                return (State)MemberwiseClone();
            }
        }

        private readonly PsRenderer _renderer;
        private readonly IRenderObjectStore _objects;
        private readonly IOptionalContentVisibility _optionalContent;
        private readonly Dictionary<object, EnginePsFont> _fonts;
        private readonly List<State> _stack = new List<State>();
        private readonly List<bool> _markedContentVisible = new List<bool>();
        private State _state;
        private int _pendingClip;
        private bool _contentVisible = true;
        private int _depth;
        private int _stackFloor;
        private readonly List<int> _groupDepth = new List<int>();
        private readonly double[] _baseMatrix;

        public PsOperatorListWalker(PsRenderer renderer, IRenderObjectStore objects, IOptionalContentVisibility optionalContent,
            Dictionary<object, EnginePsFont> fontCache, double[] baseMatrix)
        {
            _renderer = renderer;
            _objects = objects;
            _optionalContent = optionalContent;
            _fonts = fontCache;
            _baseMatrix = baseMatrix;
            _state = new State { Ctm = baseMatrix };
            Errors = new List<string>();
        }

        /// <summary>True when the page uses something this writer cannot express (see the file header).</summary>
        public bool Unsupported { get; private set; }

        public string UnsupportedReason { get; private set; }

        public IList<string> Errors { get; private set; }

        private void MarkUnsupported(string reason)
        {
            if (!Unsupported) UnsupportedReason = reason;
            Unsupported = true;
        }

        public void Execute(OperatorList list)
        {
            if (list == null) return;
            if (++_depth > 32)
            {
                _depth--;
                return;
            }
            try
            {
                int count = Math.Min(list.FnArray.Count, list.ArgsArray.Count);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        Dispatch(list.FnArray[i], list.ArgsArray[i] ?? new object[0]);
                    }
                    catch (Exception ex)
                    {
                        Errors.Add("operator " + list.FnArray[i] + " at " + i + ": " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
            }
            finally
            {
                _depth--;
            }
        }

        private static object At(object[] a, int i)
        {
            return a != null && i < a.Length ? a[i] : null;
        }

        private void Dispatch(int fn, object[] a)
        {
            switch (fn)
            {
                case Ops.SetLineWidth: _state.LineWidth = CanvasUtil.Arg(a, 0); break;
                case Ops.SetLineCap: _state.LineCap = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetLineJoin: _state.LineJoin = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetMiterLimit: _state.MiterLimit = CanvasUtil.Arg(a, 0); break;
                case Ops.SetDash: SetDash(At(a, 0), CanvasUtil.Arg(a, 1)); break;
                case Ops.SetGState: SetGState(a); break;
                case Ops.Save: Save(); break;
                case Ops.Restore: Restore(); break;
                case Ops.Transform:
                {
                    double[] m = new[] { CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2), CanvasUtil.Arg(a, 3),
                        CanvasUtil.Arg(a, 4), CanvasUtil.Arg(a, 5) };
                    _state.Ctm = CanvasUtil.Mul(_state.Ctm, m);
                    break;
                }
                case Ops.ConstructPath: ConstructPath(a); break;
                case Ops.Stroke:
                case Ops.CloseStroke:
                case Ops.Fill:
                case Ops.EoFill:
                case Ops.FillStroke:
                case Ops.EoFillStroke:
                case Ops.CloseFillStroke:
                case Ops.CloseEOFillStroke:
                case Ops.EndPath:
                case Ops.RawFillPath:
                    PaintPathOp(fn, new CfxPath());
                    break;
                case Ops.Clip: _pendingClip = 1; break;
                case Ops.EoClip: _pendingClip = 2; break;
                case Ops.BeginText:
                    _state.TextMatrix = null;
                    _state.X = _state.LineX = 0;
                    _state.Y = _state.LineY = 0;
                    break;
                case Ops.EndText: break;
                case Ops.SetCharSpacing: _state.CharSpacing = CanvasUtil.Arg(a, 0); break;
                case Ops.SetWordSpacing: _state.WordSpacing = CanvasUtil.Arg(a, 0); break;
                case Ops.SetHScale: _state.TextHScale = CanvasUtil.Arg(a, 0) / 100; break;
                case Ops.SetLeading: _state.Leading = -CanvasUtil.Arg(a, 0); break;
                case Ops.SetFont: SetFont(At(a, 0) as string, CanvasUtil.Arg(a, 1)); break;
                case Ops.SetTextRenderingMode: _state.TextRenderingMode = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetTextRise: _state.TextRise = CanvasUtil.Arg(a, 0); break;
                case Ops.MoveText: MoveText(CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1)); break;
                case Ops.SetLeadingMoveText:
                    _state.Leading = -CanvasUtil.Arg(a, 1);
                    MoveText(CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1));
                    break;
                case Ops.SetTextMatrix:
                {
                    double[] tm = CanvasUtil.ToMatrix(At(a, 0));
                    if (tm != null)
                    {
                        _state.TextMatrix = tm;
                        _state.X = _state.LineX = 0;
                        _state.Y = _state.LineY = 0;
                    }
                    break;
                }
                case Ops.NextLine: MoveText(0, _state.Leading); break;
                case Ops.ShowText: ShowText(At(a, 0) as IList); break;
                case Ops.SetStrokeColorN: _state.StrokePattern = true; break;
                case Ops.SetFillColorN: _state.FillPattern = true; break;
                case Ops.SetStrokeRGBColor: _state.StrokeColor = CanvasUtil.ParseColor(At(a, 0)); _state.StrokePattern = false; break;
                case Ops.SetFillRGBColor: _state.FillColor = CanvasUtil.ParseColor(At(a, 0)); _state.FillPattern = false; break;
                case Ops.SetStrokeTransparent: _state.StrokeColor = 0; _state.StrokePattern = false; break;
                case Ops.SetFillTransparent: _state.FillColor = 0; _state.FillPattern = false; break;
                case Ops.ShadingFill:
                    if (_contentVisible) MarkUnsupported("shading");
                    break;
                case Ops.PaintFormXObjectBegin:
                {
                    Save();
                    double[] matrix = CanvasUtil.ToMatrix(At(a, 0));
                    if (matrix != null) _state.Ctm = CanvasUtil.Mul(_state.Ctm, matrix);
                    double[] bbox = CanvasUtil.ToDoubles(At(a, 1));
                    if (bbox != null && bbox.Length >= 4)
                    {
                        ClipRect(bbox);
                        _pendingClip = 0;
                    }
                    break;
                }
                case Ops.PaintFormXObjectEnd: Restore(); break;
                case Ops.BeginAnnotation: BeginAnnotation(a); break;
                case Ops.EndAnnotation: Restore(); break;
                case Ops.BeginGroup: BeginGroup(At(a, 0) as GroupOptions); break;
                case Ops.EndGroup: EndGroup(); break;
                case Ops.PaintImageMaskXObject: PaintImageMask(At(a, 0), _state.Ctm); break;
                case Ops.PaintImageMaskXObjectGroup: PaintImageMaskGroup(At(a, 0) as IList); break;
                case Ops.PaintImageXObject: PaintImageXObject(At(a, 0) as string); break;
                case Ops.PaintInlineImageXObject: PaintImage(At(a, 0) as ImageData, _state.Ctm); break;
                case Ops.PaintInlineImageXObjectGroup: PaintInlineImageGroup(At(a, 0) as ImageData, At(a, 1) as IList); break;
                case Ops.PaintImageXObjectRepeat:
                    PaintImageRepeat(At(a, 0) as string, CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2), CanvasUtil.ToDoubles(At(a, 3)));
                    break;
                case Ops.PaintImageMaskXObjectRepeat:
                    PaintImageMaskRepeat(At(a, 0), CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2), CanvasUtil.Arg(a, 3),
                        CanvasUtil.Arg(a, 4), CanvasUtil.ToDoubles(At(a, 5)));
                    break;
                case Ops.PaintSolidColorImageMask: FillUnitSquare(_state.Ctm); break;
                case Ops.BeginMarkedContent: _markedContentVisible.Add(true); break;
                case Ops.BeginMarkedContentProps:
                {
                    bool visible = true;
                    if (At(a, 0) as string == "OC" && _optionalContent != null) visible = _optionalContent.IsVisible(At(a, 1));
                    _markedContentVisible.Add(visible);
                    UpdateContentVisible();
                    break;
                }
                case Ops.EndMarkedContent:
                    if (_markedContentVisible.Count > 0) _markedContentVisible.RemoveAt(_markedContentVisible.Count - 1);
                    UpdateContentVisible();
                    break;
            }
        }

        private void UpdateContentVisible()
        {
            _contentVisible = true;
            foreach (bool v in _markedContentVisible)
            {
                if (!v)
                {
                    _contentVisible = false;
                    return;
                }
            }
        }

        // ---- State ----

        private void Save()
        {
            _stack.Add(_state);
            _renderer.SaveState();
            _state = _state.Clone();
        }

        private void Restore()
        {
            if (_stack.Count <= _stackFloor) return;
            _state = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            _renderer.RestoreState(false);
            _pendingClip = 0;
        }

        // pdf.js beginAnnotation: the annotation is drawn after the page content, on a fresh state, clipped to its rect.
        private void BeginAnnotation(object[] a)
        {
            _stackFloor = 0;
            _groupDepth.Clear();
            while (_stack.Count > 0) Restore();
            Save();
            _state = new State { Ctm = _baseMatrix };
            double[] rect = CanvasUtil.ToDoubles(At(a, 1));
            double[] transform = CanvasUtil.ToMatrix(At(a, 2));
            double[] matrix = CanvasUtil.ToMatrix(At(a, 3));
            if (rect != null && rect.Length >= 4) ClipRect(rect);
            if (transform != null) _state.Ctm = CanvasUtil.Mul(_state.Ctm, transform);
            if (matrix != null) _state.Ctm = CanvasUtil.Mul(_state.Ctm, matrix);
        }

        private void SetDash(object dashArray, double phase)
        {
            double[] dash = CanvasUtil.ToDoubles(dashArray) ?? new double[0];
            if (!double.IsNaN(phase) && !double.IsInfinity(phase)) _state.DashPhase = phase;
            foreach (double v in dash)
            {
                if (v < 0 || double.IsNaN(v) || double.IsInfinity(v)) return;
            }
            _state.Dash = dash;
        }

        private void SetGState(object[] a)
        {
            IList states = At(a, 0) as IList;
            if (states == null) return;
            foreach (object entry in states)
            {
                IList kv = entry as IList;
                if (kv == null || kv.Count < 2) continue;
                object value = kv[1];
                switch (kv[0] as string)
                {
                    case "LW": _state.LineWidth = CanvasUtil.Num(value); break;
                    case "LC": _state.LineCap = (int)CanvasUtil.Num(value); break;
                    case "LJ": _state.LineJoin = (int)CanvasUtil.Num(value); break;
                    case "ML": _state.MiterLimit = CanvasUtil.Num(value); break;
                    case "D":
                    {
                        IList l = value as IList;
                        if (l != null && l.Count >= 2) SetDash(l[0], CanvasUtil.Num(l[1]));
                        break;
                    }
                    case "Font":
                    {
                        IList l = value as IList;
                        if (l != null && l.Count >= 2) SetFont(l[0] as string, CanvasUtil.Num(l[1]));
                        break;
                    }
                    case "CA":
                        if (CanvasUtil.Num(value) < 1) MarkUnsupported("stroke alpha");
                        break;
                    case "ca":
                        if (CanvasUtil.Num(value) < 1) MarkUnsupported("fill alpha");
                        break;
                    case "BM":
                        if (CanvasUtil.ParseBlendMode(value) != BlendMode.Normal) MarkUnsupported("blend mode");
                        break;
                    case "SMask":
                        if (value != null && !(value is bool && !(bool)value)) MarkUnsupported("soft mask");
                        break;
                }
            }
        }

        private void BeginGroup(GroupOptions group)
        {
            if (!_contentVisible || group == null) return;
            bool simple = (!group.NeedsIsolation || (!group.Isolated && !group.HasSoftMask)) && !group.Knockout && !group.IsGray
                && group.SMask == null;
            if (!simple) MarkUnsupported("transparency group");
            Save();
            _groupDepth.Add(_stack.Count);
            double[] groupMatrix = group.Matrix != null && group.Matrix.Length >= 6 ? group.Matrix : CanvasUtil.Identity;
            if (group.BBox != null && group.BBox.Length >= 4)
            {
                double[] saved = _state.Ctm;
                _state.Ctm = CanvasUtil.Mul(_state.Ctm, groupMatrix);
                ClipRect(CanvasUtil.ToDoubles(group.BBox));
                _state.Ctm = saved;
            }
        }

        private void EndGroup()
        {
            if (!_contentVisible || _groupDepth.Count == 0) return;
            int depth = _groupDepth[_groupDepth.Count - 1];
            _groupDepth.RemoveAt(_groupDepth.Count - 1);
            while (_stack.Count > depth) Restore();
            Restore();
        }

        // ---- Paths ----

        private void ConstructPath(object[] a)
        {
            int op = (int)CanvasUtil.Arg(a, 0);
            float[] buffer = null;
            IList data = At(a, 1) as IList;
            if (data != null && data.Count > 0) buffer = data[0] as float[];
            PaintPathOp(op, CanvasGraphics.BuildPath(buffer));
        }

        private static CfxFillRenderOptions FillOptions(bool evenOdd)
        {
            return new CfxFillRenderOptions(evenOdd ? CfxFillType.EvenOdd : CfxFillType.Winding);
        }

        private void PaintPathOp(int op, CfxPath path)
        {
            bool fill = false, stroke = false, evenOdd = false;
            switch (op)
            {
                case Ops.Stroke:
                case Ops.CloseStroke:
                    stroke = true;
                    break;
                case Ops.Fill:
                case Ops.RawFillPath:
                    fill = true;
                    break;
                case Ops.EoFill:
                    fill = evenOdd = true;
                    break;
                case Ops.FillStroke:
                case Ops.CloseFillStroke:
                    fill = stroke = true;
                    break;
                case Ops.EoFillStroke:
                case Ops.CloseEOFillStroke:
                    fill = stroke = evenOdd = true;
                    break;
            }
            if ((fill || stroke) && _contentVisible && path.Count > 0)
            {
                if ((fill && _state.FillPattern) || (stroke && _state.StrokePattern)) MarkUnsupported("pattern colour");
                uint fillColor = fill ? _state.FillColor : 0;
                uint strokeColor = stroke ? _state.StrokeColor : 0;
                if ((fillColor >> 24) != 0 || (strokeColor >> 24) != 0)
                {
                    CfxFillRenderOptions options = FillOptions(evenOdd);
                    if (!fill) options = new CfxFillRenderOptions(CfxFillType.NoFill);
                    _renderer.DrawPath(path, CanvasUtil.ToCfx(_state.Ctm), stroke ? MakeGraphState() : null, fillColor, strokeColor, options);
                }
            }
            ConsumePath(path);
        }

        private CfxGraphStateData MakeGraphState()
        {
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = (float)_state.LineWidth;
            gs.LineCap = (CfxLineCap)Math.Max(0, Math.Min(2, _state.LineCap));
            gs.LineJoin = (CfxLineJoin)Math.Max(0, Math.Min(2, _state.LineJoin));
            gs.MiterLimit = (float)_state.MiterLimit;
            gs.DashArray = NormalizeDash(_state.Dash);
            gs.DashPhase = gs.DashArray.Length == 0 ? 0 : (float)_state.DashPhase;
            return gs;
        }

        private static float[] NormalizeDash(double[] dash)
        {
            if (dash == null || dash.Length == 0) return new float[0];
            double sum = 0;
            foreach (double v in dash)
            {
                if (v < 0 || double.IsNaN(v) || double.IsInfinity(v)) return new float[0];
                sum += v;
            }
            if (sum <= 0) return new float[0];
            int n = dash.Length % 2 == 1 ? dash.Length * 2 : dash.Length;
            float[] r = new float[n];
            for (int i = 0; i < n; i++) r[i] = (float)dash[i % dash.Length];
            return r;
        }

        private void ConsumePath(CfxPath path)
        {
            if (_pendingClip != 0)
            {
                if (path.Count > 0) _renderer.SetClipPathFill(path, CanvasUtil.ToCfx(_state.Ctm), FillOptions(_pendingClip == 2));
                _pendingClip = 0;
            }
        }

        private void ClipRect(double[] rect)
        {
            CfxPath p = new CfxPath();
            p.AppendRect((float)rect[0], (float)rect[1], (float)rect[2], (float)rect[3]);
            _renderer.SetClipPathFill(p, CanvasUtil.ToCfx(_state.Ctm), FillOptions(false));
        }

        private void FillUnitSquare(double[] m)
        {
            if (!_contentVisible || (_state.FillColor >> 24) == 0) return;
            if (_state.FillPattern) MarkUnsupported("pattern colour");
            CfxPath p = new CfxPath();
            p.AppendRect(0, 0, 1, 1);
            _renderer.DrawPath(p, CanvasUtil.ToCfx(m), null, _state.FillColor, 0, FillOptions(false));
        }

        // ---- Text ----

        private void MoveText(double x, double y)
        {
            _state.X = _state.LineX += x;
            _state.Y = _state.LineY += y;
        }

        private void SetFont(string name, double size)
        {
            object fontObj = name != null && _objects != null ? _objects.Get(name) : null;
            if (fontObj == null) throw new InvalidOperationException("Can't find font for " + name);
            double[] fm = null;
            Font font = fontObj as Font;
            Type3RenderFont type3 = fontObj as Type3RenderFont;
            if (font != null) fm = font.FontMatrix;
            else if (type3 != null) fm = type3.FontMatrix;
            _state.FontMatrix = fm != null && fm.Length >= 6 ? fm : new double[] { 1, 0, 0, 1, 0, 0 };
            if (size < 0)
            {
                size = -size;
                _state.FontDirection = -1;
            }
            else
            {
                _state.FontDirection = 1;
            }
            _state.Font = fontObj;
            _state.FontSize = size;
        }

        private EnginePsFont PsFontFor(Font font, bool substitute)
        {
            object key = substitute ? (object)new KeyValuePair<Font, bool>(font, true) : font;
            EnginePsFont result;
            if (!_fonts.TryGetValue(key, out result))
            {
                result = new EnginePsFont(font, substitute);
                _fonts[key] = result;
            }
            return result;
        }

        private void ShowText(IList glyphs)
        {
            if (glyphs == null) return;
            State s = _state;
            Type3RenderFont type3 = s.Font as Type3RenderFont;
            if (type3 != null)
            {
                ShowType3Text(type3, glyphs);
                return;
            }
            Font font = s.Font as Font;
            double fontSize = s.FontSize;
            if (font == null || fontSize == 0) return;

            int fontDirection = s.FontDirection;
            double textHScale = s.TextHScale * fontDirection;
            bool vertical = font.Vertical;
            double spacingDir = vertical ? 1 : -1;
            double widthAdvanceScale = fontSize * s.FontMatrix[0];
            int fillStroke = s.TextRenderingMode & TextRenderingMode.FillStrokeMask;
            bool draw = _contentVisible && fillStroke != TextRenderingMode.Invisible;
            if (_contentVisible && (s.TextRenderingMode & TextRenderingMode.AddToPathFlag) != 0) MarkUnsupported("text clipping");
            if (draw && (fillStroke == 1 || fillStroke == 2)) MarkUnsupported("stroked text");
            if (draw && s.FillPattern) MarkUnsupported("pattern colour");

            // The run matrix: user space of the text with the glyph y axis up (the canvas version flips it twice).
            double[] m = s.Ctm;
            if (s.TextMatrix != null) m = CanvasUtil.Mul(m, s.TextMatrix);
            m = CanvasUtil.Mul(m, new[] { 1.0, 0, 0, 1, s.X, s.Y + s.TextRise });
            m = CanvasUtil.Mul(m, new[] { textHScale, 0, 0, fontDirection > 0 ? 1.0 : -1.0, 0, 0 });

            List<IPsFont> order = new List<IPsFont>();
            Dictionary<IPsFont, List<PsTextCharPos>> runs = new Dictionary<IPsFont, List<PsTextCharPos>>();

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
                double spacing = (glyph.IsSpace ? s.WordSpacing : 0) + s.CharSpacing;
                double width = glyph.Width;
                double scaledX, scaledY;
                if (vertical)
                {
                    double[] vmetric = glyph.VMetric;
                    if (vmetric != null && vmetric.Length >= 3)
                    {
                        scaledX = -vmetric[1] * widthAdvanceScale;
                        scaledY = x + vmetric[2] * widthAdvanceScale;
                        width = -vmetric[0];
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

                if (draw)
                {
                    if (font.MissingFile)
                    {
                        string fontChar = glyph.FontChar;
                        if (!string.IsNullOrEmpty(fontChar))
                        {
                            int code = char.IsHighSurrogate(fontChar[0]) && fontChar.Length > 1 ? char.ConvertToUtf32(fontChar[0], fontChar[1]) : fontChar[0];
                            AddGlyph(runs, order, PsFontFor(font, true), code, scaledX, scaledY);
                        }
                    }
                    else if (glyph.IsInFont)
                    {
                        AddGlyph(runs, order, PsFontFor(font, false), glyph.GlyphId, scaledX, scaledY);
                        if (glyph.Accent != null && glyph.Accent.Offset != null)
                        {
                            AddGlyph(runs, order, PsFontFor(font, false), glyph.Accent.GlyphId,
                                scaledX + fontSize * glyph.Accent.Offset[0], scaledY - fontSize * glyph.Accent.Offset[1]);
                        }
                    }
                }

                x += vertical
                    ? width * widthAdvanceScale - spacing * fontDirection
                    : width * widthAdvanceScale + spacing * fontDirection;
            }

            if (draw && (s.FillColor >> 24) != 0)
            {
                foreach (IPsFont psFont in order)
                {
                    _renderer.DrawText(runs[psFont].ToArray(), psFont, CanvasUtil.ToCfx(m), (float)fontSize, s.FillColor);
                }
            }
            if (vertical) s.Y -= x;
            else s.X += x * textHScale;
        }

        private static void AddGlyph(Dictionary<IPsFont, List<PsTextCharPos>> runs, List<IPsFont> order, IPsFont font, int glyphId,
            double x, double y)
        {
            if (glyphId < 0) return;
            List<PsTextCharPos> list;
            if (!runs.TryGetValue(font, out list))
            {
                list = new List<PsTextCharPos>();
                runs[font] = list;
                order.Add(font);
            }
            list.Add(new PsTextCharPos { OriginX = (float)x, OriginY = (float)-y, GlyphIndex = glyphId });
        }

        private void ShowType3Text(Type3RenderFont font, IList glyphs)
        {
            State s = _state;
            double fontSize = s.FontSize;
            int fontDirection = s.FontDirection;
            double spacingDir = font.Vertical ? 1 : -1;
            double textHScale = s.TextHScale * fontDirection;
            double[] fontMatrix = s.FontMatrix;
            bool isTextVisible = s.TextRenderingMode != TextRenderingMode.Invisible;
            if (fontSize == 0) return;
            if (_contentVisible && (s.TextRenderingMode & TextRenderingMode.AddToPathFlag) != 0) MarkUnsupported("text clipping");

            double[] saved = s.Ctm;
            try
            {
                double[] m = s.Ctm;
                if (s.TextMatrix != null) m = CanvasUtil.Mul(m, s.TextMatrix);
                m = CanvasUtil.Mul(m, new[] { 1.0, 0, 0, 1, s.X, s.Y + s.TextRise });
                m = CanvasUtil.Mul(m, new[] { textHScale, 0, 0, (double)fontDirection, 0, 0 });
                s.Ctm = m;

                for (int i = 0; i < glyphs.Count; i++)
                {
                    object item = glyphs[i];
                    Glyph glyph = item as Glyph;
                    if (glyph == null)
                    {
                        double spacingLength = spacingDir * CanvasUtil.Num(item) * fontSize / 1000;
                        s.Ctm = CanvasUtil.Mul(s.Ctm, new[] { 1.0, 0, 0, 1, spacingLength, 0 });
                        s.X += spacingLength * textHScale;
                        continue;
                    }

                    double spacing = (glyph.IsSpace ? s.WordSpacing : 0) + s.CharSpacing;
                    OperatorList operatorList = null;
                    if (glyph.OperatorListId != null && font.CharProcOperatorLists != null)
                    {
                        font.CharProcOperatorLists.TryGetValue(glyph.OperatorListId, out operatorList);
                    }
                    if (operatorList != null && _contentVisible && isTextVisible)
                    {
                        Save();
                        int floor = _stackFloor;
                        _stackFloor = _stack.Count;
                        try
                        {
                            _state.Ctm = CanvasUtil.Mul(_state.Ctm, new[] { fontSize, 0, 0, fontSize, 0, 0 });
                            _state.Ctm = CanvasUtil.Mul(_state.Ctm, fontMatrix);
                            Execute(operatorList);
                        }
                        finally
                        {
                            while (_stack.Count > _stackFloor) Restore();
                            _stackFloor = floor;
                            Restore();
                        }
                    }

                    double width = glyph.Width * fontMatrix[0] * fontSize + spacing * fontDirection;
                    s.Ctm = CanvasUtil.Mul(s.Ctm, new[] { 1.0, 0, 0, 1, width, 0 });
                    s.X += width * textHScale;
                }
            }
            finally
            {
                s.Ctm = saved;
            }
        }

        // ---- Images ----

        private static readonly FxDibResampleOptions NoOptions = new FxDibResampleOptions();

        private void PaintImageXObject(string id)
        {
            if (!_contentVisible) return;
            object data = id != null && _objects != null ? _objects.Get(id) : null;
            if (data is ImageMaskData) PaintImageMask(data, _state.Ctm);
            else PaintImage(data as ImageData, _state.Ctm);
        }

        private void PaintImage(ImageData image, double[] m)
        {
            if (!_contentVisible || image == null) return;
            bool hasAlpha;
            DibBitmap dib = PsImageConversion.ToDib(image, out hasAlpha);
            if (dib == null) return;
            if (hasAlpha) MarkUnsupported("image with alpha");
            FxDibResampleOptions options = new FxDibResampleOptions();
            options.InterpolateBilinear = image.Interpolate;
            _renderer.DrawDIBits(dib, 0xFF000000, CanvasUtil.ToCfx(m), options);
        }

        private void PaintImageRepeat(string id, double scaleX, double scaleY, double[] positions)
        {
            if (!_contentVisible) return;
            ImageData image = id != null && _objects != null ? _objects.Get(id) as ImageData : null;
            if (image == null) return;
            bool hasAlpha;
            DibBitmap dib = PsImageConversion.ToDib(image, out hasAlpha);
            if (dib == null) return;
            if (hasAlpha) MarkUnsupported("image with alpha");
            FxDibResampleOptions options = new FxDibResampleOptions();
            options.InterpolateBilinear = image.Interpolate;
            for (int i = 0; positions != null && i + 1 < positions.Length; i += 2)
            {
                double[] m = CanvasUtil.Mul(_state.Ctm, new[] { scaleX, 0, 0, scaleY, positions[i], positions[i + 1] });
                _renderer.DrawDIBits(dib, 0xFF000000, CanvasUtil.ToCfx(m), options);
            }
        }

        private void PaintInlineImageGroup(ImageData atlas, IList map)
        {
            if (!_contentVisible || atlas == null || map == null) return;
            bool hasAlpha;
            DibBitmap whole = PsImageConversion.ToDib(atlas, out hasAlpha);
            if (whole == null) return;
            if (hasAlpha) MarkUnsupported("image with alpha");
            foreach (object o in map)
            {
                InlineImageGroupItem entry = o as InlineImageGroupItem;
                if (entry == null) continue;
                DibBitmap part = whole.ClipTo(new FxRect(entry.X, entry.Y, entry.X + entry.W, entry.Y + entry.H));
                double[] t = CanvasUtil.ToMatrix(entry.Transform);
                if (part == null || t == null) continue;
                _renderer.DrawDIBits(part, 0xFF000000, CanvasUtil.ToCfx(CanvasUtil.Mul(_state.Ctm, t)), NoOptions);
            }
        }

        private void PaintImageMask(object maskObj, double[] m)
        {
            ImageMaskData mask = maskObj as ImageMaskData;
            if (!_contentVisible || mask == null) return;
            if (mask.IsSingleOpaquePixel)
            {
                FillUnitSquare(m);
                return;
            }
            DrawMask(mask.Data, mask.Width, mask.Height, mask.Interpolate, m);
        }

        private void DrawMask(byte[] data, int width, int height, bool interpolate, double[] m)
        {
            if ((_state.FillColor >> 24) == 0) return;
            if (_state.FillPattern) MarkUnsupported("pattern colour");
            DibBitmap dib = PsImageConversion.ToMaskDib(data, width, height);
            if (dib == null) return;
            FxDibResampleOptions options = new FxDibResampleOptions();
            options.InterpolateBilinear = interpolate;
            _renderer.DrawDIBits(dib, _state.FillColor, CanvasUtil.ToCfx(m), options);
        }

        private void PaintImageMaskRepeat(object maskObj, double scaleX, double skewX, double skewY, double scaleY, double[] positions)
        {
            ImageMaskData mask = maskObj as ImageMaskData;
            if (!_contentVisible || mask == null) return;
            for (int i = 0; positions != null && i + 1 < positions.Length; i += 2)
            {
                double[] m = CanvasUtil.Mul(_state.Ctm, new[] { scaleX, skewX, skewY, scaleY, positions[i], positions[i + 1] });
                if (mask.IsSingleOpaquePixel) FillUnitSquare(m);
                else DrawMask(mask.Data, mask.Width, mask.Height, mask.Interpolate, m);
            }
        }

        private void PaintImageMaskGroup(IList images)
        {
            if (!_contentVisible || images == null) return;
            foreach (object o in images)
            {
                ImageMaskGroupItem item = o as ImageMaskGroupItem;
                if (item == null) continue;
                double[] t = CanvasUtil.ToMatrix(item.Transform);
                if (t == null) continue;
                DrawMask(item.Data, item.Width, item.Height, item.Interpolate, CanvasUtil.Mul(_state.Ctm, t));
            }
        }
    }

    /// <summary>Conversion of decoded images to the bitmaps the PostScript renderer takes.</summary>
    internal static class PsImageConversion
    {
        /// <summary>1 bit gray stays 1 bit; colour becomes 24 bit BGR (translucent pixels are laid over white).</summary>
        public static DibBitmap ToDib(ImageData img, out bool hasAlpha)
        {
            hasAlpha = false;
            int w = img.Width, h = img.Height;
            if (w <= 0 || h <= 0 || img.Data == null) return null;
            byte[] data = img.Data;
            DibBitmap dib = new DibBitmap();
            if (img.Kind == ImageKind.Grayscale1Bpp)
            {
                int rowBytes = (w + 7) >> 3;
                if (data.Length < (long)rowBytes * h || !dib.Create(w, h, FxDibFormat.Rgb1bpp)) return null;
                byte[] buf = dib.GetBuffer();
                for (int y = 0; y < h; y++) Buffer.BlockCopy(data, y * rowBytes, buf, y * (int)dib.Pitch, rowBytes);
                return dib;
            }
            int bytes = img.Kind == ImageKind.Rgba32Bpp ? 4 : img.Kind == ImageKind.Rgb24Bpp ? 3 : 0;
            if (bytes == 0 || data.Length < (long)w * h * bytes || !dib.Create(w, h, FxDibFormat.Bgr)) return null;
            byte[] bgr = dib.GetBuffer();
            for (int y = 0; y < h; y++)
            {
                int s = y * w * bytes;
                int d = y * (int)dib.Pitch;
                for (int x = 0; x < w; x++, s += bytes, d += 3)
                {
                    int r = data[s], g = data[s + 1], b = data[s + 2];
                    if (bytes == 4)
                    {
                        int a = data[s + 3];
                        if (a < 255) hasAlpha = true;
                        r = (r * a + 255 * (255 - a)) / 255;
                        g = (g * a + 255 * (255 - a)) / 255;
                        b = (b * a + 255 * (255 - a)) / 255;
                    }
                    bgr[d] = (byte)b;
                    bgr[d + 1] = (byte)g;
                    bgr[d + 2] = (byte)r;
                }
            }
            return dib;
        }

        /// <summary>A 1 bit mask (a 0 bit is painted) as a 1 bpp mask bitmap (a 1 bit is painted).</summary>
        public static DibBitmap ToMaskDib(byte[] data, int w, int h)
        {
            if (w <= 0 || h <= 0 || data == null) return null;
            int rowBytes = (w + 7) >> 3;
            DibBitmap dib = new DibBitmap();
            if (data.Length < (long)rowBytes * h || !dib.Create(w, h, FxDibFormat.Mask1bpp)) return null;
            byte[] buf = dib.GetBuffer();
            for (int y = 0; y < h; y++)
            {
                int d = y * (int)dib.Pitch;
                for (int x = 0; x < rowBytes; x++) buf[d + x] = (byte)~data[y * rowBytes + x];
            }
            return dib;
        }
    }
}
