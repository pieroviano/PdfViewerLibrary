// Ported from pdf.js src/display/canvas.js (CanvasGraphics beginGroup, endGroup, the soft mask handling of setGState /
// checkSMaskState / compose, and #convertGroupToGray) and src/display/pattern_helper.js (TilingPattern,
// ShadingPattern.getPattern), PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// How it differs from pdf.js: groups, soft masks and blend modes are drawn on full-size transparent BGRA layers that
// are composited with ISoftMaskCompositor.CompositeGroup (the canvas drawImage with globalCompositeOperation and a
// destination-in mask). An element (one fill, stroke, image or text show) painted while a blend mode or a soft mask is
// active is drawn on a layer and composited as a unit, which is what the canvas does through the suspended context.
// Left out: knockout groups (drawn as ordinary groups) and the non-isolated backdrop copy (non-isolated groups with
// blending are drawn as isolated ones).
// Tiling patterns with few tiles are drawn by running the pattern operator list once per tile that intersects the clip;
// patterns with many tiles render one cell bitmap (capped at 3000 pixels, as pdf.js) and repeat it.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    public sealed partial class CanvasGraphics
    {
        private const int MaxTiles = 256;
        private const int MaxPatternSize = 3000;

        private sealed class GroupFrame
        {
            public DibBitmap ParentBitmap;
            public AggDeviceDriver ParentDriver;
            public DibBitmap Layer;
            public int StateDepth;
            public bool Simple;
            public GroupOptions Options;
            public int ElementDepth;
        }

        private readonly List<GroupFrame> _groupStack = new List<GroupFrame>();
        private Stack<DibBitmap> _layerPool = new Stack<DibBitmap>();
        private int _layerAllocations;
        private SoftMaskState _tempSMask;
        private int _elementDepth;
        private ISoftMaskCompositor _fallbackCompositor;

        private ISoftMaskCompositor Compositor
        {
            get
            {
                if (_services.SoftMaskCompositor != null) return _services.SoftMaskCompositor;
                if (_fallbackCompositor == null) _fallbackCompositor = new BasicSoftMaskCompositor();
                return _fallbackCompositor;
            }
        }

        // ---- Layers ----

        private DibBitmap RentLayer()
        {
            if (_layerPool.Count > 0)
            {
                DibBitmap pooled = _layerPool.Pop();
                pooled.Clear(0);
                return pooled;
            }
            DibBitmap layer = new DibBitmap();
            _layerAllocations++;
            if (!layer.Create(_width, _height, FxDibFormat.Bgra))
            {
                throw new InvalidOperationException("Cannot allocate a " + _width + "x" + _height + " layer.");
            }
            return layer;
        }

        private void ReturnLayer(DibBitmap layer)
        {
            if (layer != null) _layerPool.Push(layer);
        }

        // ---- Elements: one painting operation, composited as a unit when a blend mode or soft mask is active ----

        private sealed class ElementState
        {
            public DibBitmap ParentBitmap;
            public AggDeviceDriver ParentDriver;
            public DibBitmap Layer;
            public SoftMaskState Mask;
            public BlendMode Blend;
        }

        private readonly Stack<ElementState> _elements = new Stack<ElementState>();

        /// <summary>Starts drawing into a layer when the graphics state needs the element composited; returns true then.</summary>
        private bool BeginElement()
        {
            if (_elementDepth > 0) return false;
            if (_current.BlendMode == BlendMode.Normal && _current.ActiveSMask == null) return false;
            ElementState e = new ElementState
            {
                ParentBitmap = _bmp,
                ParentDriver = _drv,
                Layer = RentLayer(),
                Mask = _current.ActiveSMask,
                Blend = _current.BlendMode,
            };
            _elements.Push(e);
            _bmp = e.Layer;
            _drv = new AggDeviceDriver(e.Layer);
            _elementDepth++;
            return true;
        }

        private void EndElement(bool started)
        {
            if (!started) return;
            ElementState e = _elements.Pop();
            _elementDepth--;
            _bmp = e.ParentBitmap;
            _drv = e.ParentDriver;
            try
            {
                CompositeLayer(e.Layer, e.Mask, e.Blend, 1.0);
            }
            finally
            {
                ReturnLayer(e.Layer);
            }
        }

        private DibBitmap GetMask(SoftMaskState s)
        {
            if (s == null) return null;
            return s.Mask;
        }

        private void CompositeLayer(DibBitmap layer, SoftMaskState softMask, BlendMode blend, double alpha)
        {
            DibBitmap mask = GetMask(softMask);
            Compositor.CompositeGroup(_bmp, layer, 0, 0, mask, blend, alpha, _drv.GetClipRgn());
        }

        // ---- Groups ----

        private void BeginGroup(GroupOptions group)
        {
            if (!_contentVisible || group == null) return;
            Save();
            CanvasExtraState parent = _current;
            double[] groupMatrix = group.Matrix != null && group.Matrix.Length >= 6 ? group.Matrix : CanvasUtil.Identity;
            double[] clipMatrix = CanvasUtil.Mul(_ctm, groupMatrix);
            bool simple = (!group.NeedsIsolation || (!group.Isolated && !group.HasSoftMask)) && !group.Knockout
                && !group.IsGray && group.Smask == null && parent.FillAlpha == 1 && parent.BlendMode == BlendMode.Normal
                && parent.ActiveSMask == null;
            GroupFrame frame = new GroupFrame
            {
                ParentBitmap = _bmp,
                ParentDriver = _drv,
                StateDepth = _stateStack.Count,
                Simple = simple,
                Options = group,
                ElementDepth = _elementDepth,
            };
            if (simple)
            {
                if (group.BBox != null && group.BBox.Length >= 4) ClipRect(group.BBox, clipMatrix);
                _groupStack.Add(frame);
                return;
            }

            frame.Layer = RentLayer();
            _bmp = frame.Layer;
            _drv = new AggDeviceDriver(frame.Layer);
            if (group.BBox != null && group.BBox.Length >= 4) ClipRect(group.BBox, clipMatrix);
            // The transparency group inherits all of the current graphics state except the blend mode, soft mask and
            // alpha constants.
            _current.BlendMode = BlendMode.Normal;
            _current.FillAlpha = 1;
            _current.StrokeAlpha = 1;
            _current.ActiveSMask = null;
            _groupStack.Add(frame);
        }

        private void EndGroup()
        {
            if (!_contentVisible || _groupStack.Count == 0) return;
            GroupFrame frame = _groupStack[_groupStack.Count - 1];
            _groupStack.RemoveAt(_groupStack.Count - 1);
            CloseGroup(frame);
        }

        private void CloseGroup(GroupFrame frame)
        {
            UnwindStateTo(frame.StateDepth);
            if (frame.Simple)
            {
                Restore();
                return;
            }
            _bmp = frame.ParentBitmap;
            _drv = frame.ParentDriver;
            _elementDepth = frame.ElementDepth;
            Restore();
            GroupOptions group = frame.Options;
            if (group.Smask != null)
            {
                SoftMaskGroupInfo info = group.Smask;
                // Every input of the mask is known here: build it now and give the full-size layer back to the pool.
                SoftMaskState state = new SoftMaskState
                {
                    Subtype = info.Subtype,
                    Backdrop = BackdropArgb(info.Backdrop),
                    TransferMap = info.TransferMap,
                };
                try
                {
                    state.Mask = Compositor.BuildMask(frame.Layer, info.Subtype == "Luminosity", state.Backdrop, info.TransferMap);
                }
                finally
                {
                    ReturnLayer(frame.Layer);
                }
                _tempSMask = state;
                return;
            }
            try
            {
                if (group.IsGray) ConvertToGray(frame.Layer);
                CompositeLayer(frame.Layer, _current.ActiveSMask, _current.BlendMode, _current.FillAlpha);
            }
            finally
            {
                ReturnLayer(frame.Layer);
            }
        }

        /// <summary>Closes the groups left open (an unbalanced operator list, or an error).</summary>
        private void UnwindGroups()
        {
            while (_elements.Count > 0)
            {
                ElementState e = _elements.Pop();
                _bmp = e.ParentBitmap;
                _drv = e.ParentDriver;
                ReturnLayer(e.Layer);
            }
            _elementDepth = 0;
            while (_groupStack.Count > 0)
            {
                GroupFrame frame = _groupStack[_groupStack.Count - 1];
                _groupStack.RemoveAt(_groupStack.Count - 1);
                int floor = _stackFloor;
                _stackFloor = 0;
                try { CloseGroup(frame); }
                finally { _stackFloor = floor; }
            }
        }

        private static uint BackdropArgb(object backdrop)
        {
            double[] c = CanvasUtil.ToDoubles(backdrop);
            if (c == null || c.Length < 3) return 0xFF000000u;
            return CanvasUtil.ArgbEncode(255, CanvasUtil.ToByte(c[0]), CanvasUtil.ToByte(c[1]), CanvasUtil.ToByte(c[2]));
        }

        /// <summary>pdf.js #convertGroupToGray: luminance of the colour, alpha kept (issue 7998).</summary>
        private static void ConvertToGray(DibBitmap layer)
        {
            byte[] buf = layer.GetBuffer();
            for (int row = 0; row < layer.Height; row++)
            {
                int p = row * (int)layer.Pitch;
                for (int col = 0; col < layer.Width; col++, p += 4)
                {
                    int gray = (int)(buf[p + 2] * 0.2126 + buf[p + 1] * 0.7152 + buf[p] * 0.0722 + 0.5);
                    buf[p] = buf[p + 1] = buf[p + 2] = (byte)gray;
                }
            }
        }

        // ---- Patterns ----

        /// <summary>Paints a pattern over the whole current clip (the clip was set to the path to fill).</summary>
        private void PaintPattern(PatternPaint pattern, double alpha)
        {
            if (pattern.Tiling != null)
            {
                PaintTiling(pattern.Tiling, alpha);
                return;
            }
            if (pattern.ShadingIr == null) return;
            // The shading is positioned relative to the base transform (the page or form space), PDF 8.7.2.
            double[] matrix = CanvasUtil.Mul(_baseTransform, pattern.Matrix ?? CanvasUtil.Identity);
            PaintShadingNow(pattern.ShadingIr, matrix, alpha);
        }

        private void PaintTiling(TilingPatternIR t, double alpha)
        {
            OperatorList list = t.OperatorList as OperatorList;
            if (list == null || t.Bbox == null || t.Bbox.Length < 4) return;
            double[] patternToDevice = CanvasUtil.Mul(_baseTransform, t.Matrix != null && t.Matrix.Length >= 6 ? t.Matrix : CanvasUtil.Identity);
            double[] inverse = CanvasUtil.Invert(patternToDevice);
            if (inverse == null) return;
            FxRect clip = _drv.GetClipBox();
            if (clip.IsEmpty) return;
            double[] box = CanvasUtil.TransformBox(new double[] { clip.Left, clip.Top, clip.Right, clip.Bottom }, inverse);

            double[] bbox = t.Bbox;
            double xstep = t.XStep != 0 ? Math.Abs(t.XStep) : Math.Abs(bbox[2] - bbox[0]);
            double ystep = t.YStep != 0 ? Math.Abs(t.YStep) : Math.Abs(bbox[3] - bbox[1]);
            if (xstep == 0 || ystep == 0) return;
            double bx0 = Math.Min(bbox[0], bbox[2]), bx1 = Math.Max(bbox[0], bbox[2]);
            double by0 = Math.Min(bbox[1], bbox[3]), by1 = Math.Max(bbox[1], bbox[3]);
            long i0 = (long)Math.Ceiling((box[0] - bx1) / xstep);
            long i1 = (long)Math.Floor((box[2] - bx0) / xstep);
            long j0 = (long)Math.Ceiling((box[1] - by1) / ystep);
            long j1 = (long)Math.Floor((box[3] - by0) / ystep);
            if (i1 < i0 || j1 < j0) return;
            long tiles = (i1 - i0 + 1) * (j1 - j0 + 1);
            if (tiles > MaxTiles)
            {
                PaintTilingFromCell(t, list, patternToDevice, alpha, i0, i1, j0, j1, xstep, ystep, bx0, by0, bx1, by1);
                return;
            }

            bool layered = alpha < 1;
            AggDeviceDriver realDriver = _drv;
            DibBitmap realBitmap = _bmp;
            DibBitmap layer = null;
            if (layered)
            {
                layer = RentLayer();
                _bmp = layer;
                _drv = new AggDeviceDriver(layer);
                _elementDepth++;
            }
            // The tile is painted with default graphics state (a new CanvasGraphics in pdf.js).
            CanvasExtraState savedCurrent = _current;
            double[] savedCtm = _ctm;
            double[] savedBase = _baseTransform;
            int savedClip = _pendingClip;
            int floor = _stackFloor;
            try
            {
                for (long j = j0; j <= j1; j++)
                {
                    for (long i = i0; i <= i1; i++)
                    {
                        _current = new CanvasExtraState();
                        if (t.PaintType == 2)
                        {
                            uint c = CanvasUtil.ParseColor(t.Color);
                            _current.FillColor = c;
                            _current.StrokeColor = c;
                        }
                        _ctm = CanvasUtil.Mul(patternToDevice, new[] { 1.0, 0, 0, 1, i * xstep, j * ystep });
                        _baseTransform = _ctm;
                        _pendingClip = 0;
                        Save();
                        _stackFloor = _stateStack.Count;
                        try
                        {
                            ClipRect(new[] { bx0, by0, bx1, by1 }, _ctm);
                            ExecuteOperatorList(list);
                        }
                        finally
                        {
                            UnwindStateTo(_stackFloor);
                            _stackFloor = floor;
                            Restore();
                        }
                    }
                }
            }
            finally
            {
                _current = savedCurrent;
                _ctm = savedCtm;
                _baseTransform = savedBase;
                _pendingClip = savedClip;
                _stackFloor = floor;
                if (layered)
                {
                    _bmp = realBitmap;
                    _drv = realDriver;
                    _elementDepth--;
                }
            }
            if (layered)
            {
                try { CompositeLayer(layer, null, BlendMode.Normal, alpha); }
                finally { ReturnLayer(layer); }
            }
        }

        /// <summary>
        /// pdf.js TilingPattern.createPatternCanvas: the tile is drawn once into a cell bitmap (at most MAX_PATTERN_SIZE
        /// pixels a side, scaled down when larger) and the bitmap is repeated at the step lattice.
        /// </summary>
        private void PaintTilingFromCell(TilingPatternIR t, OperatorList list, double[] patternToDevice, double alpha,
            long i0, long i1, long j0, long j1, double xstep, double ystep, double bx0, double by0, double bx1, double by1)
        {
            double bw = bx1 - bx0, bh = by1 - by0;
            if (bw <= 0 || bh <= 0) return;
            double sx = Hypot(patternToDevice[0], patternToDevice[1]);
            double sy = Hypot(patternToDevice[2], patternToDevice[3]);
            if (sx <= 0 || sy <= 0 || double.IsNaN(sx) || double.IsNaN(sy)) return;
            double cw = Math.Max(1, Math.Ceiling(bw * sx)), ch = Math.Max(1, Math.Ceiling(bh * sy));
            if (cw > MaxPatternSize) cw = MaxPatternSize;
            if (ch > MaxPatternSize) ch = MaxPatternSize;
            sx = cw / bw;
            sy = ch / bh;

            DibBitmap cell = new DibBitmap();
            if (!cell.Create((int)cw, (int)ch, FxDibFormat.Bgra)) throw new InvalidOperationException("Cannot allocate the pattern cell.");
            cell.Clear(0);

            // Draw the tile into the cell: pattern space (x right, y up) onto the bitmap (row 0 at the top of the bbox).
            DibBitmap realBitmap = _bmp;
            AggDeviceDriver realDriver = _drv;
            Stack<DibBitmap> realPool = _layerPool;
            int realWidth = _width, realHeight = _height;
            CanvasExtraState savedCurrent = _current;
            double[] savedCtm = _ctm;
            double[] savedBase = _baseTransform;
            int savedClip = _pendingClip;
            int floor = _stackFloor;
            int savedElementDepth = _elementDepth;
            try
            {
                _bmp = cell;
                _drv = new AggDeviceDriver(cell);
                _layerPool = new Stack<DibBitmap>();
                _width = cell.Width;
                _height = cell.Height;
                _elementDepth = 0;
                _current = new CanvasExtraState();
                if (t.PaintType == 2)
                {
                    uint c = CanvasUtil.ParseColor(t.Color);
                    _current.FillColor = c;
                    _current.StrokeColor = c;
                }
                _ctm = new[] { sx, 0, 0, -sy, -bx0 * sx, by1 * sy };
                _baseTransform = _ctm;
                _pendingClip = 0;
                Save();
                _stackFloor = _stateStack.Count;
                try
                {
                    ClipRect(new[] { bx0, by0, bx1, by1 }, _ctm);
                    ExecuteOperatorList(list);
                }
                finally
                {
                    UnwindStateTo(_stackFloor);
                    _stackFloor = floor;
                    Restore();
                }
            }
            finally
            {
                _bmp = realBitmap;
                _drv = realDriver;
                _layerPool = realPool;
                _width = realWidth;
                _height = realHeight;
                _current = savedCurrent;
                _ctm = savedCtm;
                _baseTransform = savedBase;
                _pendingClip = savedClip;
                _stackFloor = floor;
                _elementDepth = savedElementDepth;
            }

            bool layered = alpha < 1;
            DibBitmap layer = null;
            if (layered)
            {
                layer = RentLayer();
                _bmp = layer;
                _drv = new AggDeviceDriver(layer);
                _elementDepth++;
            }
            try
            {
                FxRect clipBox = realDriver.GetClipBox();
                double[] inverse = CanvasUtil.Invert(patternToDevice);
                for (long j = j0; j <= j1; j++)
                {
                    for (long i = i0; i <= i1; i++)
                    {
                        double[] place = CanvasUtil.Mul(patternToDevice, new[] { bw, 0, 0, bh, bx0 + i * xstep, by0 + j * ystep });
                        // Cull the cells outside the clip box (device bbox of the unit square).
                        double minX = Math.Min(Math.Min(place[4], place[4] + place[0]), Math.Min(place[4] + place[2], place[4] + place[0] + place[2]));
                        double maxX = Math.Max(Math.Max(place[4], place[4] + place[0]), Math.Max(place[4] + place[2], place[4] + place[0] + place[2]));
                        double minY = Math.Min(Math.Min(place[5], place[5] + place[1]), Math.Min(place[5] + place[3], place[5] + place[1] + place[3]));
                        double maxY = Math.Max(Math.Max(place[5], place[5] + place[1]), Math.Max(place[5] + place[3], place[5] + place[1] + place[3]));
                        if (maxX < clipBox.Left || minX > clipBox.Right || maxY < clipBox.Top || minY > clipBox.Bottom) continue;
                        DrawDib(cell, place, false, false, 0, 1.0);
                    }
                }
            }
            finally
            {
                if (layered)
                {
                    _bmp = realBitmap;
                    _drv = realDriver;
                    _elementDepth--;
                }
            }
            if (layered)
            {
                try { CompositeLayer(layer, null, BlendMode.Normal, alpha); }
                finally { ReturnLayer(layer); }
            }
        }
    }

    /// <summary>
    /// A basic <see cref="ISoftMaskCompositor"/> used when none is injected: alpha and luminosity masks without the
    /// refinements of a dedicated implementation, and group compositing through the DIB compositor.
    /// </summary>
    internal sealed class BasicSoftMaskCompositor : ISoftMaskCompositor
    {
        public DibBitmap BuildMask(DibBitmap maskGroup, bool luminosity, uint backdropArgb, byte[] transfer)
        {
            DibBitmap mask = new DibBitmap();
            if (!mask.Create(maskGroup.Width, maskGroup.Height, FxDibFormat.Mask8bpp))
            {
                throw new InvalidOperationException("Cannot allocate the soft mask.");
            }
            int bdR = (int)(backdropArgb >> 16) & 0xFF, bdG = (int)(backdropArgb >> 8) & 0xFF, bdB = (int)backdropArgb & 0xFF;
            for (int row = 0; row < maskGroup.Height; row++)
            {
                int so, mo;
                byte[] src = maskGroup.GetScanline(row, out so);
                byte[] dst = mask.GetScanline(row, out mo);
                for (int col = 0; col < maskGroup.Width; col++)
                {
                    int p = so + col * 4;
                    int a = src[p + 3];
                    int v;
                    if (luminosity)
                    {
                        // Composite over the backdrop colour, then the luminosity of the result.
                        int b = (src[p] * a + bdB * (255 - a)) / 255;
                        int g = (src[p + 1] * a + bdG * (255 - a)) / 255;
                        int r = (src[p + 2] * a + bdR * (255 - a)) / 255;
                        v = (r * 30 + g * 59 + b * 11 + 50) / 100;
                    }
                    else
                    {
                        v = a;
                    }
                    if (v > 255) v = 255;
                    dst[mo + col] = transfer != null && transfer.Length >= 256 ? transfer[v] : (byte)v;
                }
            }
            return mask;
        }

        public void CompositeGroup(DibBitmap target, DibBitmap group, int left, int top, DibBitmap softMask, BlendMode blendMode,
            double alpha, AggClipRgn clip)
        {
            if (softMask != null) group.MultiplyAlphaMask(softMask);
            if (alpha < 1) group.MultiplyAlpha((float)Math.Max(0, alpha));
            FxRect? clipRect = null;
            DibBitmap clipMask = null;
            if (clip != null)
            {
                clipRect = clip.Box;
                clipMask = clip.Mask;
            }
            target.CompositeBitmap(left, top, group.Width, group.Height, group, 0, 0, blendMode, clipRect, clipMask, false);
        }
    }
}
