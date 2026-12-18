// Ported from pdf.js src/display/canvas.js (class CanvasGraphics: executeOperatorList and the operator methods),
// PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0, Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What is kept: the operator dispatch over an OperatorList, the graphics state and its save/restore stack, the current
// transformation matrix, constructPath, fill/eoFill/stroke/fillStroke/endPath, the pending clip applied at the next
// paint (clip, eoClip), the pdf.js minimum line width rescaling (getScaleForStroking/rescaleAndStroke), colours,
// alphas, dash, setGState, images, text, Type 3 glyphs, form XObjects, groups, soft masks, blend modes, patterns and
// marked content / optional content visibility (see the other partial files).
//
// What is left out: everything that exists only because the target is an HTML canvas or a worker: the dependency
// tracker, the canvas factory and filter factory, the knockout group machinery, the dirty-box compose() steps,
// pageColors / high contrast filters, the transfer function (TR) maps, annotation canvases, WebGPU and the progressive
// chunked execution (continueCallback, steppers). Drawing goes to the PDFium AGG device driver (Rendering/Agg) instead of
// a CanvasRenderingContext2D, so the 2D context state (current transform, clip, line style) is kept by this class and
// the AGG driver (clip stack).
using System;
using System.Collections;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>Executes an <see cref="OperatorList"/> and draws it into a <see cref="DibBitmap"/>.</summary>
    public sealed partial class CanvasGraphics
    {
        private const int MaxNesting = 64;

        private struct StateFrame
        {
            public CanvasExtraState State;
            public double[] Ctm;
            public AggDeviceDriver Driver;
        }

        private readonly CanvasRenderServices _services;
        private readonly bool _antiAlias;
        private int _width;
        private int _height;
        private readonly List<StateFrame> _stateStack = new List<StateFrame>();
        private readonly Stack<double[]> _baseTransformStack = new Stack<double[]>();
        private readonly List<bool> _markedContentVisible = new List<bool>();

        private DibBitmap _bmp;
        private AggDeviceDriver _drv;
        private double[] _ctm = CanvasUtil.Identity;
        private double[] _baseTransform = CanvasUtil.Identity;
        private double[] _initialTransform = CanvasUtil.Identity;
        private CanvasExtraState _current = new CanvasExtraState();
        private int _stackFloor;
        private int _pendingClip; // 0 none, 1 non-zero, 2 even-odd.
        private bool _contentVisible = true;
        private int _nesting;

        /// <summary>Creates the graphics for a target bitmap (BGRA or BGRx).</summary>
        public CanvasGraphics(DibBitmap target, CanvasRenderServices services, bool antiAlias)
        {
            if (target == null) throw new ArgumentNullException("target");
            _bmp = target;
            _width = target.Width;
            _height = target.Height;
            _services = services ?? new CanvasRenderServices();
            _antiAlias = antiAlias;
            _drv = new AggDeviceDriver(target);
        }

        /// <summary>The bitmap being drawn into.</summary>
        public DibBitmap Bitmap { get { return _bmp; } }

        /// <summary>pdf.js beginDrawing: clears the bitmap with the background and sets the page transform.</summary>
        public void BeginDrawing(double[] viewportTransform, uint background)
        {
            _bmp.Clear(background);
            _ctm = (double[])viewportTransform.Clone();
            _baseTransform = _ctm;
            _initialTransform = _ctm;
            _stackFloor = 0;
        }

        /// <summary>pdf.js endDrawing: unwinds the graphics state and open groups.</summary>
        public void EndDrawing()
        {
            UnwindGroups();
            _stackFloor = 0;
            while (_stateStack.Count > 0) Restore();
            _current.ActiveSMask = null;
            _tempSMask = null;
        }

        /// <summary>Executes the operators of the list.</summary>
        public void ExecuteOperatorList(OperatorList list)
        {
            if (list == null) return;
            if (_nesting >= MaxNesting) throw new InvalidOperationException("Operator lists are nested too deeply.");
            _nesting++;
            try
            {
                List<int> fnArray = list.FnArray;
                List<object[]> argsArray = list.ArgsArray;
                int count = Math.Min(fnArray.Count, argsArray.Count);
                for (int i = 0; i < count; i++)
                {
                    int fn = fnArray[i];
                    try
                    {
                        Dispatch(fn, argsArray[i] ?? new object[0]);
                    }
                    catch (Exception ex)
                    {
                        if (_services.ThrowOnError) throw;
                        _services.Errors.Add("operator " + fn + " at " + i + ": " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
            }
            finally
            {
                _nesting--;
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
                case Ops.Dependency:
                    break;
                case Ops.SetLineWidth: _current.LineWidth = CanvasUtil.Arg(a, 0); break;
                case Ops.SetLineCap: _current.LineCap = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetLineJoin: _current.LineJoin = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetMiterLimit: _current.MiterLimit = CanvasUtil.Arg(a, 0); break;
                case Ops.SetDash: SetDash(At(a, 0), CanvasUtil.Arg(a, 1)); break;
                case Ops.SetRenderingIntent:
                case Ops.SetFlatness:
                    break;
                case Ops.SetGState: SetGState(a); break;
                case Ops.Save: Save(); break;
                case Ops.Restore: Restore(); break;
                case Ops.Transform:
                    _ctm = CanvasUtil.Mul(_ctm, new[]
                    {
                        CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2),
                        CanvasUtil.Arg(a, 3), CanvasUtil.Arg(a, 4), CanvasUtil.Arg(a, 5),
                    });
                    break;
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
                case Ops.BeginText: BeginText(); break;
                case Ops.EndText: EndText(); break;
                case Ops.SetCharSpacing: _current.CharSpacing = CanvasUtil.Arg(a, 0); break;
                case Ops.SetWordSpacing: _current.WordSpacing = CanvasUtil.Arg(a, 0); break;
                case Ops.SetHScale: _current.TextHScale = CanvasUtil.Arg(a, 0) / 100; break;
                case Ops.SetLeading: _current.Leading = -CanvasUtil.Arg(a, 0); break;
                case Ops.SetFont: SetFont(At(a, 0) as string, CanvasUtil.Arg(a, 1)); break;
                case Ops.SetTextRenderingMode: _current.TextRenderingMode = (int)CanvasUtil.Arg(a, 0); break;
                case Ops.SetTextRise: _current.TextRise = CanvasUtil.Arg(a, 0); break;
                case Ops.MoveText: MoveText(CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1)); break;
                case Ops.SetLeadingMoveText:
                    _current.Leading = CanvasUtil.Arg(a, 1);
                    MoveText(CanvasUtil.Arg(a, 0), CanvasUtil.Arg(a, 1));
                    break;
                case Ops.SetTextMatrix: SetTextMatrix(CanvasUtil.ToMatrix(At(a, 0))); break;
                case Ops.NextLine: MoveText(0, _current.Leading); break;
                case Ops.ShowText: ShowText(At(a, 0) as IList); break;
                case Ops.SetCharWidth: break;
                case Ops.SetCharWidthAndBounds:
                    SetCharWidthAndBounds(CanvasUtil.Arg(a, 2), CanvasUtil.Arg(a, 3), CanvasUtil.Arg(a, 4), CanvasUtil.Arg(a, 5));
                    break;
                case Ops.SetStrokeColorN: SetColorN(a, true); break;
                case Ops.SetFillColorN: SetColorN(a, false); break;
                case Ops.SetStrokeRGBColor:
                    _current.StrokeColor = CanvasUtil.ParseColor(At(a, 0));
                    _current.PatternStroke = false;
                    break;
                case Ops.SetFillRGBColor:
                    _current.FillColor = CanvasUtil.ParseColor(At(a, 0));
                    _current.PatternFill = false;
                    break;
                case Ops.SetStrokeTransparent:
                    _current.StrokeColor = 0;
                    _current.PatternStroke = false;
                    break;
                case Ops.SetFillTransparent:
                    _current.FillColor = 0;
                    _current.PatternFill = false;
                    break;
                case Ops.ShadingFill: ShadingFill(At(a, 0) as string); break;
                case Ops.PaintFormXObjectBegin: PaintFormXObjectBegin(CanvasUtil.ToMatrix(At(a, 0)), CanvasUtil.ToDoubles(At(a, 1))); break;
                case Ops.PaintFormXObjectEnd: PaintFormXObjectEnd(); break;
                case Ops.BeginGroup: BeginGroup(At(a, 0) as GroupOptions); break;
                case Ops.EndGroup: EndGroup(); break;
                case Ops.BeginAnnotation: BeginAnnotation(a); break;
                case Ops.EndAnnotation: EndAnnotation(); break;
                case Ops.PaintImageMaskXObject: PaintImageMaskXObject(At(a, 0)); break;
                case Ops.PaintImageMaskXObjectGroup: PaintImageMaskXObjectGroup(At(a, 0) as IList); break;
                case Ops.PaintImageXObject: PaintImageXObject(At(a, 0) as string); break;
                case Ops.PaintInlineImageXObject: PaintInlineImageXObject(At(a, 0)); break;
                case Ops.PaintInlineImageXObjectGroup: PaintInlineImageXObjectGroup(At(a, 0), At(a, 1) as IList); break;
                case Ops.PaintImageXObjectRepeat:
                    PaintImageXObjectRepeat(At(a, 0) as string, CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2), CanvasUtil.ToDoubles(At(a, 3)));
                    break;
                case Ops.PaintImageMaskXObjectRepeat:
                    PaintImageMaskXObjectRepeat(At(a, 0), CanvasUtil.Arg(a, 1), CanvasUtil.Arg(a, 2), CanvasUtil.Arg(a, 3),
                        CanvasUtil.Arg(a, 4), CanvasUtil.ToDoubles(At(a, 5)));
                    break;
                case Ops.PaintSolidColorImageMask: PaintSolidColorImageMask(); break;
                case Ops.MarkPoint:
                case Ops.MarkPointProps:
                case Ops.BeginCompat:
                case Ops.EndCompat:
                    break;
                case Ops.BeginMarkedContent: _markedContentVisible.Add(true); break;
                case Ops.BeginMarkedContentProps: BeginMarkedContentProps(At(a, 0) as string, At(a, 1)); break;
                case Ops.EndMarkedContent:
                    if (_markedContentVisible.Count > 0) _markedContentVisible.RemoveAt(_markedContentVisible.Count - 1);
                    UpdateContentVisible();
                    break;
                default:
                    // Operators the canvas has no method for (the evaluator resolves them): ignored.
                    break;
            }
        }

        // ---- Graphics state ----

        private void SetDash(object dashArray, double phase)
        {
            double[] dash = CanvasUtil.ToDoubles(dashArray) ?? new double[0];
            if (!double.IsNaN(phase) && !double.IsInfinity(phase)) _current.DashPhase = phase;
            // Canvas setLineDash ignores a list with a negative or non-finite entry and keeps the previous dash.
            foreach (double v in dash)
            {
                if (v < 0 || double.IsNaN(v) || double.IsInfinity(v)) return;
            }
            _current.Dash = dash;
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
                    case "LW": _current.LineWidth = CanvasUtil.Num(value); break;
                    case "LC": _current.LineCap = (int)CanvasUtil.Num(value); break;
                    case "LJ": _current.LineJoin = (int)CanvasUtil.Num(value); break;
                    case "ML": _current.MiterLimit = CanvasUtil.Num(value); break;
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
                    case "CA": _current.StrokeAlpha = CanvasUtil.Num(value); break;
                    case "ca": _current.FillAlpha = CanvasUtil.Num(value); break;
                    case "BM": _current.BlendMode = CanvasUtil.ParseBlendMode(value); break;
                    case "SMask":
                        _current.ActiveSMask = IsTruthy(value) ? _tempSMask : null;
                        _tempSMask = null;
                        break;
                    default:
                        // RI, FL and TR are ignored (the transfer function is not applied).
                        break;
                }
            }
        }

        private static bool IsTruthy(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            return true;
        }

        private void Save()
        {
            _stateStack.Add(new StateFrame { State = _current, Ctm = _ctm, Driver = _drv });
            _drv.SaveState();
            _current = _current.Clone();
        }

        private void Restore()
        {
            if (_stateStack.Count <= _stackFloor) return;
            StateFrame f = _stateStack[_stateStack.Count - 1];
            _stateStack.RemoveAt(_stateStack.Count - 1);
            _current = f.State;
            _ctm = f.Ctm;
            f.Driver.RestoreState(false);
            // Ensure that the clipping path is reset (fixes issue6413.pdf).
            _pendingClip = 0;
        }

        private void UnwindStateTo(int depth)
        {
            while (_stateStack.Count > depth && _stateStack.Count > _stackFloor) Restore();
        }

        // ---- Paths ----

        /// <summary>Builds a path from a constructPath buffer of <see cref="DrawOps"/> codes.</summary>
        internal static CfxPath BuildPath(float[] buf)
        {
            CfxPath path = new CfxPath();
            if (buf == null) return path;
            CfxPointF start = default(CfxPointF);
            CfxPointF cur = default(CfxPointF);
            // True at the start and after a closePath: the next segment starts a new subpath (as on a canvas, a
            // segment without a current point starts at its own first point).
            bool needMove = true;
            int i = 0;
            int n = buf.Length;
            while (i < n)
            {
                int op = (int)buf[i++];
                switch (op)
                {
                    case DrawOps.MoveTo:
                        if (i + 2 > n) return path;
                        cur = start = new CfxPointF(buf[i], buf[i + 1]);
                        path.AppendPoint(cur, CfxPointType.Move);
                        needMove = false;
                        i += 2;
                        break;
                    case DrawOps.LineTo:
                        if (i + 2 > n) return path;
                        if (needMove)
                        {
                            if (path.Count == 0)
                            {
                                cur = start = new CfxPointF(buf[i], buf[i + 1]);
                                path.AppendPoint(cur, CfxPointType.Move);
                                needMove = false;
                                i += 2;
                                break;
                            }
                            path.AppendPoint(start, CfxPointType.Move);
                            needMove = false;
                        }
                        cur = new CfxPointF(buf[i], buf[i + 1]);
                        path.AppendPoint(cur, CfxPointType.Line);
                        i += 2;
                        break;
                    case DrawOps.CurveTo:
                    {
                        if (i + 6 > n) return path;
                        if (needMove)
                        {
                            if (path.Count == 0) start = new CfxPointF(buf[i], buf[i + 1]);
                            cur = start;
                            path.AppendPoint(start, CfxPointType.Move);
                            needMove = false;
                        }
                        path.AppendPoint(new CfxPointF(buf[i], buf[i + 1]), CfxPointType.Bezier);
                        path.AppendPoint(new CfxPointF(buf[i + 2], buf[i + 3]), CfxPointType.Bezier);
                        cur = new CfxPointF(buf[i + 4], buf[i + 5]);
                        path.AppendPoint(cur, CfxPointType.Bezier);
                        i += 6;
                        break;
                    }
                    case DrawOps.QuadraticCurveTo:
                    {
                        if (i + 4 > n) return path;
                        float cx = buf[i], cy = buf[i + 1], x = buf[i + 2], y = buf[i + 3];
                        if (needMove)
                        {
                            if (path.Count == 0) start = new CfxPointF(cx, cy);
                            cur = start;
                            path.AppendPoint(start, CfxPointType.Move);
                            needMove = false;
                        }
                        path.AppendPoint(new CfxPointF(cur.X + 2f / 3f * (cx - cur.X), cur.Y + 2f / 3f * (cy - cur.Y)), CfxPointType.Bezier);
                        path.AppendPoint(new CfxPointF(x + 2f / 3f * (cx - x), y + 2f / 3f * (cy - y)), CfxPointType.Bezier);
                        cur = new CfxPointF(x, y);
                        path.AppendPoint(cur, CfxPointType.Bezier);
                        i += 4;
                        break;
                    }
                    case DrawOps.ClosePath:
                        path.ClosePath();
                        cur = start;
                        needMove = true;
                        break;
                    default:
                        return path;
                }
            }
            return path;
        }

        private void ConstructPath(object[] a)
        {
            int op = (int)CanvasUtil.Arg(a, 0);
            float[] buffer = null;
            IList data = At(a, 1) as IList;
            if (data != null && data.Count > 0) buffer = data[0] as float[];
            PaintPathOp(op, BuildPath(buffer));
        }

        private void PaintPathOp(int op, CfxPath path)
        {
            switch (op)
            {
                case Ops.Stroke:
                case Ops.CloseStroke:
                    Stroke(path, true);
                    break;
                case Ops.Fill:
                    Fill(path, false, true);
                    break;
                case Ops.EoFill:
                    Fill(path, true, true);
                    break;
                case Ops.FillStroke:
                case Ops.CloseFillStroke:
                    FillStroke(path, false);
                    break;
                case Ops.EoFillStroke:
                case Ops.CloseEOFillStroke:
                    FillStroke(path, true);
                    break;
                case Ops.RawFillPath:
                {
                    bool started = BeginElement();
                    try { DrawFill(path, _ctm, false); }
                    finally { EndElement(started); }
                    break;
                }
                default:
                    ConsumePath(path);
                    break;
            }
        }

        private static CfxFillRenderOptions FillOptions(bool evenOdd, bool antiAlias)
        {
            CfxFillRenderOptions o = new CfxFillRenderOptions(evenOdd ? CfxFillType.EvenOdd : CfxFillType.Winding);
            o.AliasedPath = !antiAlias;
            return o;
        }

        private void Fill(CfxPath path, bool evenOdd, bool consume)
        {
            bool started = BeginElement();
            try
            {
                if (_contentVisible) DrawFill(path, _ctm, evenOdd);
            }
            finally
            {
                EndElement(started);
            }
            if (consume) ConsumePath(path);
        }

        private void Stroke(CfxPath path, bool consume)
        {
            bool started = BeginElement(_current.StrokeAlpha);
            try
            {
                if (_contentVisible) DrawStroke(path, _ctm, true);
            }
            finally
            {
                EndElement(started);
            }
            if (consume) ConsumePath(path);
        }

        private void FillStroke(CfxPath path, bool evenOdd)
        {
            bool started = BeginElement(Math.Min(_current.FillAlpha, _current.StrokeAlpha));
            try
            {
                if (_contentVisible)
                {
                    DrawFill(path, _ctm, evenOdd);
                    DrawStroke(path, _ctm, true);
                }
            }
            finally
            {
                EndElement(started);
            }
            ConsumePath(path);
        }

        /// <summary>pdf.js consumePath: applies the pending clip with the path just painted.</summary>
        private void ConsumePath(CfxPath path)
        {
            if (_pendingClip != 0)
            {
                // An empty path leaves the clip alone (pdf.js skips ctx.clip when nothing was accumulated; it also collapses its
                // clipBox culling box, which is not mirrored here).
                if (path.Count > 0)
                {
                    _drv.SetClipPathFill(path, CanvasUtil.ToCfx(_ctm), FillOptions(_pendingClip == 2, _antiAlias));
                }
                _pendingClip = 0;
            }
        }

        /// <summary>Intersects the clip with a rectangle [x0 y0 x1 y1] in the space of <paramref name="matrix"/>.</summary>
        private void ClipRect(double[] rect, double[] matrix)
        {
            CfxPath p = new CfxPath();
            p.AppendRect((float)rect[0], (float)rect[1], (float)rect[2], (float)rect[3]);
            _drv.SetClipPathFill(p, CanvasUtil.ToCfx(matrix), FillOptions(false, _antiAlias));
        }

        // ---- Painting a path with the current fill / stroke ----

        private uint FillArgb { get { return CanvasUtil.WithAlpha(_current.FillColor, _current.FillAlpha); } }

        private uint StrokeArgb { get { return CanvasUtil.WithAlpha(_current.StrokeColor, _current.StrokeAlpha); } }

        private void DrawFill(CfxPath path, double[] m, bool evenOdd)
        {
            if (path.Count == 0) return;
            CfxMatrix cm = CanvasUtil.ToCfx(m);
            if (_current.PatternFill)
            {
                PatternPaint p = _current.FillPattern;
                if (p == null) return;
                AggDeviceDriver drv = _drv;
                drv.SaveState();
                try
                {
                    drv.SetClipPathFill(path, cm, FillOptions(evenOdd, _antiAlias));
                    PaintPattern(p, _current.FillAlpha, true);
                }
                finally
                {
                    drv.RestoreState(false);
                }
                return;
            }
            uint color = FillArgb;
            if ((color >> 24) == 0) return;
            _drv.DrawPath(path, cm, null, color, 0, false, FillOptions(evenOdd, _antiAlias));
        }

        /// <summary>pdf.js getSinglePixelWidth: the user space length of one device pixel.</summary>
        internal static double SinglePixelWidth(double[] m)
        {
            if (m[1] == 0 && m[2] == 0)
            {
                return 1 / Math.Min(Math.Abs(m[0]), Math.Abs(m[3]));
            }
            double absDet = Math.Abs(m[0] * m[3] - m[2] * m[1]);
            double normX = Hypot(m[0], m[2]);
            double normY = Hypot(m[1], m[3]);
            return Math.Max(normX, normY) / absDet;
        }

        internal static double Hypot(double x, double y)
        {
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>pdf.js getScaleForStroking: the scales that keep both thicknesses of a stroke at least one pixel.</summary>
        internal static void GetScaleForStroking(double[] t, double lineWidth, out double scaleX, out double scaleY)
        {
            double a = t[0], b = t[1], c = t[2], d = t[3];
            if (b == 0 && c == 0)
            {
                double normX = Math.Abs(a);
                double normY = Math.Abs(d);
                if (normX == normY)
                {
                    if (lineWidth == 0)
                    {
                        scaleX = scaleY = 1 / normX;
                    }
                    else
                    {
                        double scaledLineWidth = normX * lineWidth;
                        scaleX = scaleY = scaledLineWidth < 1 ? 1 / scaledLineWidth : 1;
                    }
                }
                else if (lineWidth == 0)
                {
                    scaleX = 1 / normX;
                    scaleY = 1 / normY;
                }
                else
                {
                    double scaledXLineWidth = normX * lineWidth;
                    double scaledYLineWidth = normY * lineWidth;
                    scaleX = scaledXLineWidth < 1 ? 1 / scaledXLineWidth : 1;
                    scaleY = scaledYLineWidth < 1 ? 1 / scaledYLineWidth : 1;
                }
            }
            else
            {
                double absDet = Math.Abs(a * d - b * c);
                double normX = Hypot(a, b);
                double normY = Hypot(c, d);
                if (lineWidth == 0)
                {
                    scaleX = normY / absDet;
                    scaleY = normX / absDet;
                }
                else
                {
                    double baseArea = lineWidth * absDet;
                    scaleX = normY > baseArea ? normY / baseArea : 1;
                    scaleY = normX > baseArea ? normX / baseArea : 1;
                }
            }
            if (double.IsNaN(scaleX) || double.IsInfinity(scaleX)) scaleX = 1;
            if (double.IsNaN(scaleY) || double.IsInfinity(scaleY)) scaleY = 1;
        }

        /// <summary>The canvas dash rules: an odd list is repeated, negative or all-zero lists are ignored.</summary>
        private static float[] NormalizeDash(double[] dash, double divisor)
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
            for (int i = 0; i < n; i++) r[i] = (float)(dash[i % dash.Length] / divisor);
            return r;
        }

        private CfxGraphStateData MakeGraphState(double lineWidth, double dashDivisor)
        {
            CfxGraphStateData gs = new CfxGraphStateData();
            gs.LineWidth = (float)lineWidth;
            gs.LineCap = (CfxLineCap)Math.Max(0, Math.Min(2, _current.LineCap));
            gs.LineJoin = (CfxLineJoin)Math.Max(0, Math.Min(2, _current.LineJoin));
            gs.MiterLimit = (float)_current.MiterLimit;
            gs.DashArray = NormalizeDash(_current.Dash, dashDivisor);
            gs.DashPhase = gs.DashArray.Length == 0 ? 0 : (float)(_current.DashPhase / dashDivisor);
            return gs;
        }

        /// <summary>pdf.js stroke + rescaleAndStroke: strokes a user space path with the current stroke state.</summary>
        private void DrawStroke(CfxPath path, double[] m, bool minWidth)
        {
            if (path.Count == 0) return;
            double lineWidth = _current.LineWidth;
            double scaleX = 1, scaleY = 1;
            if (minWidth) GetScaleForStroking(m, lineWidth, out scaleX, out scaleY);
            double[] matrix = m;
            CfxPath p = path;
            double width;
            double dashDivisor = 1;
            if (scaleX == scaleY)
            {
                width = (lineWidth == 0 ? 1 : lineWidth) * scaleX;
            }
            else
            {
                matrix = CanvasUtil.Mul(m, new[] { scaleX, 0, 0, scaleY, 0, 0 });
                p = new CfxPath(path);
                p.Transform(new CfxMatrix((float)(1 / scaleX), 0, 0, (float)(1 / scaleY), 0, 0));
                width = lineWidth == 0 ? 1 : lineWidth;
                dashDivisor = Math.Max(scaleX, scaleY);
            }
            DrawStrokeCore(p, matrix, MakeGraphState(width, dashDivisor));
        }

        private void DrawStrokeCore(CfxPath path, double[] matrix, CfxGraphStateData gs)
        {
            CfxMatrix cm = CanvasUtil.ToCfx(matrix);
            if (_current.PatternStroke)
            {
                PatternPaint pp = _current.StrokePattern;
                if (pp == null) return;
                AggDeviceDriver drv = _drv;
                drv.SaveState();
                try
                {
                    drv.SetClipPathStroke(path, cm, gs);
                    PaintPattern(pp, _current.StrokeAlpha);
                }
                finally
                {
                    drv.RestoreState(false);
                }
                return;
            }
            uint color = StrokeArgb;
            if ((color >> 24) == 0) return;
            CfxFillRenderOptions noFill = new CfxFillRenderOptions(CfxFillType.NoFill);
            noFill.AliasedPath = !_antiAlias;
            _drv.DrawPath(path, cm, gs, 0, color, false, noFill);
        }

        // ---- Marked content ----

        private void BeginMarkedContentProps(string tag, object properties)
        {
            bool visible = true;
            if (tag == "OC" && _services.OptionalContent != null)
            {
                visible = _services.OptionalContent.IsVisible(properties);
            }
            _markedContentVisible.Add(visible);
            UpdateContentVisible();
        }

        private void UpdateContentVisible()
        {
            for (int i = _markedContentVisible.Count - 1; i >= 0; i--)
            {
                if (!_markedContentVisible[i])
                {
                    _contentVisible = false;
                    return;
                }
            }
            _contentVisible = true;
        }

        // ---- Colours and patterns ----

        private void SetColorN(object[] args, bool stroke)
        {
            PatternPaint pattern = ParsePattern(args);
            if (stroke)
            {
                _current.StrokePattern = pattern;
                _current.PatternStroke = true;
            }
            else
            {
                _current.FillPattern = pattern;
                _current.PatternFill = true;
            }
        }

        /// <summary>
        /// pdf.js getColorN_Pattern. The arguments are either a <see cref="Shading.TilingPatternIR"/> (or the IR array
        /// "TilingPattern", color, operatorList, matrix, bbox, xstep, ystep, paintType, tilingType, needsIsolation), or
        /// "Shading", objectId, matrix (also accepted: a <see cref="Shading.ShadingIR"/> in place of the object id).
        /// </summary>
        private PatternPaint ParsePattern(object[] args)
        {
            if (args == null || args.Length == 0) return null;
            Shading.TilingPatternIR tiling = args[0] as Shading.TilingPatternIR;
            if (tiling != null) return new PatternPaint { Tiling = tiling };
            string kind = args[0] as string;
            if (kind == "TilingPattern" && args.Length >= 9)
            {
                return new PatternPaint
                {
                    Tiling = new Shading.TilingPatternIR
                    {
                        Color = args[1],
                        OperatorList = args[2],
                        Matrix = CanvasUtil.ToDoubles(args[3]),
                        Bbox = CanvasUtil.ToDoubles(args[4]),
                        XStep = CanvasUtil.Num(args[5]),
                        YStep = CanvasUtil.Num(args[6]),
                        PaintType = (int)CanvasUtil.Num(args[7]),
                        TilingType = (int)CanvasUtil.Num(args[8]),
                        NeedsIsolation = args.Length < 10 || !(args[9] is bool) || (bool)args[9],
                    },
                };
            }
            Shading.ShadingIR ir = args[0] as Shading.ShadingIR;
            double[] matrix = null;
            if (ir != null)
            {
                matrix = args.Length > 1 ? CanvasUtil.ToMatrix(args[1]) : null;
            }
            else if (args.Length > 1)
            {
                string id = args[1] as string;
                ir = id != null && _services.Objects != null ? _services.Objects.Get(id) as Shading.ShadingIR : null;
                matrix = args.Length > 2 ? CanvasUtil.ToMatrix(args[2]) : null;
            }
            if (ir == null) return null;
            return new PatternPaint { ShadingIr = ir, Matrix = matrix };
        }

        private void ShadingFill(string objId)
        {
            if (!_contentVisible || objId == null || _services.Objects == null) return;
            Shading.ShadingIR ir = _services.Objects.Get(objId) as Shading.ShadingIR;
            if (ir == null || _services.ShadingPainter == null) return;
            bool started = BeginElement();
            try
            {
                PaintShadingNow(ir, _ctm, _current.FillAlpha);
            }
            finally
            {
                EndElement(started);
            }
        }

        private void PaintShadingNow(Shading.ShadingIR ir, double[] userToDevice, double alpha, bool paintBackground = false)
        {
            if (ir == null || ir is Shading.DummyShadingIR || _services.ShadingPainter == null) return;
            // A shading pattern fill (not the sh operator) also paints the mesh /Background.
            Paint.IPatternShadingPainter patternPainter = _services.ShadingPainter as Paint.IPatternShadingPainter;
            if (paintBackground && patternPainter != null)
            {
                _drv.MarkDirty(_drv.GetClipBox());
                patternPainter.PaintShading(_bmp, ir, CanvasUtil.ToCfx(userToDevice), _drv.GetClipRgn(), alpha, _antiAlias, true);
                return;
            }
            _drv.MarkDirty(_drv.GetClipBox());
            _services.ShadingPainter.PaintShading(_bmp, ir, CanvasUtil.ToCfx(userToDevice), _drv.GetClipRgn(), alpha, _antiAlias);
        }

        private void PaintFormXObjectBegin(double[] matrix, double[] bbox)
        {
            Save();
            _baseTransformStack.Push(_baseTransform);
            if (matrix != null) _ctm = CanvasUtil.Mul(_ctm, matrix);
            _baseTransform = _ctm;
            if (bbox != null && bbox.Length >= 4)
            {
                ClipRect(bbox, _ctm);
                _pendingClip = 0;
            }
        }

        private void PaintFormXObjectEnd()
        {
            Restore();
            if (_baseTransformStack.Count > 0) _baseTransform = _baseTransformStack.Pop();
        }

        private void BeginAnnotation(object[] a)
        {
            // pdf.js beginAnnotation, without the separate annotation canvas.
            UnwindGroups();
            _stackFloor = 0;
            while (_stateStack.Count > 0) Restore();
            _ctm = _initialTransform;
            Save();
            _current = new CanvasExtraState();
            double[] rect = CanvasUtil.ToDoubles(At(a, 1));
            double[] transform = CanvasUtil.ToMatrix(At(a, 2));
            double[] matrix = CanvasUtil.ToMatrix(At(a, 3));
            if (rect != null && rect.Length >= 4) ClipRect(rect, _ctm);
            _baseTransformStack.Push(_baseTransform);
            if (transform != null) _ctm = CanvasUtil.Mul(_ctm, transform);
            if (matrix != null) _ctm = CanvasUtil.Mul(_ctm, matrix);
            _baseTransform = _ctm;
        }

        private void EndAnnotation()
        {
            Restore();
            if (_baseTransformStack.Count > 0) _baseTransform = _baseTransformStack.Pop();
        }
    }
}
