// Ported from pdf.js src/display/canvas.js (CanvasGraphics beginGroup, endGroup, the soft mask handling of setGState /
// checkSMaskState / compose, and #convertGroupToGray) and src/display/pattern_helper.js (TilingPattern,
// ShadingPattern.getPattern), PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// How it differs from pdf.js: groups, soft masks and blend modes are drawn on full-size transparent BGRA layers that
// are composited with ISoftMaskCompositor.CompositeGroup (the canvas drawImage with globalCompositeOperation and a
// destination-in mask). An element (one fill, stroke, image or text show) painted while a blend mode or a soft mask is
// active is drawn on a layer and composited as a unit, which is what the canvas does through the suspended context.
// Knockout groups (pdf.js #beginKnockoutElement / #endKnockoutElement / #compositeKnockoutSurface): every element of a
// knockout group is drawn on its own layer; its shape (coverage, the layer alpha divided by the element alpha) is cut out
// of the group layer and the element is composited into the hole, so it composites against the group backdrop and not
// against the previous elements. Left out: the non-isolated backdrop copy (non-isolated groups with blending and
// non-isolated knockout groups are drawn as isolated ones).
// Tiling patterns with few tiles are drawn by running the pattern operator list once per tile that intersects the clip;
// patterns with many tiles render one cell bitmap (capped at 3000 pixels, as pdf.js) and repeat it.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    public sealed partial class CanvasGraphics
    {
        private sealed class GroupFrame
        {
            public DibBitmap ParentBitmap;
            public AggDeviceDriver ParentDriver;
            public DibBitmap Layer;
            public AggDeviceDriver LayerDriver;
            public int StateDepth;
            public bool Simple;
            public GroupOptions Options;
            public int ElementDepth;
            public int SavedKnockoutLevel;
        }

        private int _knockoutLevel;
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
                // Pooled layers are clear: ReturnLayer clears what was drawn.
                return _layerPool.Pop();
            }
            DibBitmap layer = new DibBitmap();
            _layerAllocations++;
            if (!layer.Create(_width, _height, FxDibFormat.Bgra))
            {
                throw new InvalidOperationException("Cannot allocate a " + _width + "x" + _height + " layer.");
            }
            return layer;
        }

        /// <summary>Gives the layer back clear; <paramref name="dirty"/> is the part that may have been drawn on (null: all).</summary>
        private void ReturnLayer(DibBitmap layer, FxRect? dirty = null)
        {
            if (layer == null) return;
            if (dirty.HasValue) layer.ClearRegion(dirty.Value);
            else layer.Clear(0);
            _layerPool.Push(layer);
        }

        // ---- Elements: one painting operation, composited as a unit when a blend mode or soft mask is active ----

        private sealed class ElementState
        {
            public DibBitmap ParentBitmap;
            public AggDeviceDriver ParentDriver;
            public DibBitmap Layer;
            public SoftMaskState Mask;
            public BlendMode Blend;
            public bool Knockout;
            public double Alpha;
            public FxRect Region;
        }

        private readonly Stack<ElementState> _elements = new Stack<ElementState>();

        /// <summary>Starts drawing into a layer when the graphics state needs the element composited; returns true then.</summary>
        private bool BeginElement()
        {
            return BeginElement(_current.FillAlpha);
        }

        private bool BeginElement(double alpha)
        {
            if (_elementDepth > 0) return false;
            bool knockout = _knockoutLevel > 0 && _contentVisible;
            if (!knockout && _current.BlendMode == BlendMode.Normal && _current.ActiveSMask == null) return false;
            ElementState e = new ElementState
            {
                ParentBitmap = _bmp,
                ParentDriver = _drv,
                Layer = RentLayer(),
                Mask = _current.ActiveSMask,
                Blend = _current.BlendMode,
                Knockout = knockout,
                Alpha = alpha,
            };
            // The element is composited through the clip box of the parent only: draw nothing outside it.
            e.Region = e.ParentDriver.GetClipBox();
            e.Region.Intersect(new FxRect(0, 0, e.Layer.Width, e.Layer.Height));
            _elements.Push(e);
            _bmp = e.Layer;
            _drv = new AggDeviceDriver(e.Layer);
            _drv.SetBaseClipBox(e.Region);
            _elementDepth++;
            return true;
        }

        private void EndElement(bool started)
        {
            if (!started) return;
            ElementState e = _elements.Pop();
            _elementDepth--;
            // Only the part of the layer that was drawn on needs cutting out, compositing and clearing.
            FxRect region = e.Region;
            region.Intersect(_drv.DirtyBox);
            _bmp = e.ParentBitmap;
            _drv = e.ParentDriver;
            try
            {
                if (e.Knockout) CutOutShape(_bmp, e.Layer, e.Alpha, region);
                CompositeLayer(e.Layer, e.Mask, e.Blend, 1.0, region);
            }
            finally
            {
                ReturnLayer(e.Layer, region);
            }
        }

        // Removes the element's shape from the group layer (the knockout mask of pdf.js destination-out).
        private void CutOutShape(DibBitmap target, DibBitmap element, double alpha)
        {
            CutOutShape(target, element, alpha, new FxRect(0, 0, element.Width, element.Height));
        }

        private void CutOutShape(DibBitmap target, DibBitmap element, double alpha, FxRect region)
        {
            if (!(alpha > 0)) return;
            int height = Math.Min(target.Height, element.Height), width = Math.Min(target.Width, element.Width);
            region.Intersect(new FxRect(0, 0, width, height));
            for (int row = region.Top; row < region.Bottom; row++)
            {
                int eo, to;
                byte[] src = element.GetScanline(row, out eo);
                byte[] dst = target.GetScanline(row, out to);
                for (int col = region.Left; col < region.Right; col++)
                {
                    int a = src[eo + col * 4 + 3];
                    if (a == 0) continue;
                    int shape = alpha >= 1 ? a : (int)Math.Min(255, Math.Floor(a / alpha + 0.5));
                    int p = to + col * 4 + 3;
                    dst[p] = (byte)((dst[p] * (255 - shape) + 127) / 255);
                }
            }
        }

        private void CompositeLayer(DibBitmap layer, SoftMaskState softMask, BlendMode blend, double alpha, FxRect region)
        {
            DibBitmap mask = softMask != null ? softMask.Mask : null;
            AggClipRgn clip = _drv.GetClipRgn();
            FxRect box = clip.Box;
            box.Intersect(region);
            if (box.IsEmpty) return;
            clip.IntersectRect(box);
            _drv.MarkDirty(box);
            Compositor.CompositeGroup(_bmp, layer, 0, 0, mask, blend, alpha, clip);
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
                && _knockoutLevel == 0 && !group.IsGray && group.SMask == null && parent.FillAlpha == 1 && parent.BlendMode == BlendMode.Normal
                && parent.ActiveSMask == null;
            GroupFrame frame = new GroupFrame
            {
                ParentBitmap = _bmp,
                ParentDriver = _drv,
                StateDepth = _stateStack.Count,
                Simple = simple,
                Options = group,
                ElementDepth = _elementDepth,
                SavedKnockoutLevel = _knockoutLevel,
            };
            if (simple)
            {
                if (group.BBox != null && group.BBox.Length >= 4) ClipRect(CanvasUtil.ToDoubles(group.BBox), clipMatrix);
                _groupStack.Add(frame);
                return;
            }

            frame.Layer = RentLayer();
            _bmp = frame.Layer;
            _drv = new AggDeviceDriver(frame.Layer);
            frame.LayerDriver = _drv;
            if (group.BBox != null && group.BBox.Length >= 4) ClipRect(CanvasUtil.ToDoubles(group.BBox), clipMatrix);
            // The transparency group inherits all of the current graphics state except the blend mode, soft mask and
            // alpha constants.
            _current.BlendMode = BlendMode.Normal;
            _current.FillAlpha = 1;
            _current.StrokeAlpha = 1;
            _current.ActiveSMask = null;
            _knockoutLevel = group.Knockout ? _knockoutLevel + 1 : 0;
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
            FxRect dirty = frame.LayerDriver != null ? frame.LayerDriver.DirtyBox : new FxRect(0, 0, _width, _height);
            _bmp = frame.ParentBitmap;
            _drv = frame.ParentDriver;
            _elementDepth = frame.ElementDepth;
            _knockoutLevel = frame.SavedKnockoutLevel;
            Restore();
            GroupOptions group = frame.Options;
            if (group.SMask != null)
            {
                SoftMaskOptions info = group.SMask;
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
                    ReturnLayer(frame.Layer, dirty);
                }
                _tempSMask = state;
                return;
            }
            try
            {
                if (group.IsGray) ConvertToGray(frame.Layer);
                if (_knockoutLevel > 0 && _elementDepth == 0) CutOutShape(_bmp, frame.Layer, 1.0, dirty);
                CompositeLayer(frame.Layer, _current.ActiveSMask, _current.BlendMode, _current.FillAlpha, dirty);
            }
            finally
            {
                ReturnLayer(frame.Layer, dirty);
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
            _knockoutLevel = 0;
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
            if (backdrop is string) return CanvasUtil.ParseColor(backdrop);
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
        private void PaintPattern(PatternPaint pattern, double alpha, bool isFill = false)
        {
            if (pattern.Tiling != null)
            {
                PaintTiling(pattern.Tiling, alpha, isFill);
                return;
            }
            if (pattern.ShadingIr == null) return;
            // The shading is positioned relative to the base transform (the page or form space), PDF 8.7.2.
            double[] matrix = CanvasUtil.Mul(_baseTransform, pattern.Matrix ?? CanvasUtil.Identity);
            PaintShadingNow(pattern.ShadingIr, matrix, alpha, true);
        }

        /// <summary>
        /// pdf.js TilingPattern (Paint/TilingPatternPainter): one xstep x ystep tile is rendered by
        /// <see cref="RenderPatternCell"/> and repeated over the clip. The cost depends on the clip area, never on the
        /// number of tiles.
        /// </summary>
        private void PaintTiling(TilingPatternIR t, double alpha, bool isFill)
        {
            if (!(t.OperatorList is OperatorList) || t.Bbox == null || t.Bbox.Length < 4) return;
            if (t.PaintType != TilingPatternPainter.ColoredPaintType && t.PaintType != TilingPatternPainter.UncoloredPaintType) return;
            if (_drv.GetClipBox().IsEmpty) return;
            if (isFill && TryPaintTilingDirect(t, alpha)) return;
            _drv.MarkDirty(_drv.GetClipBox());
            new TilingPatternPainter(RenderPatternCell).Paint(_bmp, t, CanvasUtil.ToCfx(_baseTransform), _drv.GetClipRgn(), alpha, _antiAlias);
        }

        /// <summary>
        /// pdf.js canSkipPatternCanvas + drawPattern: when the area to fill lies within one tile and no isolation is needed
        /// (opaque, normal blend mode, no soft mask), the tile's operators are drawn straight onto the target through the
        /// clip, in exact vector form, instead of through a tile bitmap. Returns false when the bitmap path must be used
        /// (pdf.js also renders a bitmap tile for the isolated case; that case uses the repeating bitmap here).
        /// </summary>
        private bool TryPaintTilingDirect(TilingPatternIR t, double alpha)
        {
            if (alpha != 1 || t.NeedsIsolation || _current.BlendMode != BlendMode.Normal || _current.ActiveSMask != null) return false;
            double[] matrix = t.Matrix != null && t.Matrix.Length >= 6 ? t.Matrix : CanvasUtil.Identity;
            double[] patternToDevice = CanvasUtil.Mul(_baseTransform, matrix);
            double[] inverse = CanvasUtil.Invert(patternToDevice);
            if (inverse == null) return false;
            double[] bbox = t.Bbox;
            double absX = Math.Abs(t.XStep), absY = Math.Abs(t.YStep);
            if (!(absX > 0) || !(absY > 0)) return false;
            FxRect clip = _drv.GetClipBox();
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            double[] cx = { clip.Left, clip.Right, clip.Left, clip.Right }, cy = { clip.Top, clip.Top, clip.Bottom, clip.Bottom };
            for (int i = 0; i < 4; i++)
            {
                double px = inverse[0] * cx[i] + inverse[2] * cy[i] + inverse[4];
                double py = inverse[1] * cx[i] + inverse[3] * cy[i] + inverse[5];
                minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
                minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
            }
            double width = maxX - minX, height = maxY - minY;
            if (double.IsNaN(width) || double.IsNaN(height)) return false;
            if (width > absX + 1e-6 || height > absY + 1e-6) return false;
            double nXFirst = Math.Floor((minX - bbox[2]) / absX) + 1, nXLast = Math.Ceiling((minX + width - bbox[0]) / absX) - 1;
            double nYFirst = Math.Floor((minY - bbox[3]) / absY) + 1, nYLast = Math.Ceiling((minY + height - bbox[1]) / absY) - 1;
            if (!(nXLast <= nXFirst && nYLast <= nYFirst)) return false;

            double[] shifted = CanvasUtil.Mul(patternToDevice, new[] { 1, 0, 0, 1, nXFirst * t.XStep, nYFirst * t.YStep });
            OperatorList list = (OperatorList)t.OperatorList;
            CanvasExtraState savedCurrent = _current;
            double[] savedCtm = _ctm;
            double[] savedBase = _baseTransform;
            int savedClip = _pendingClip;
            int floor = _stackFloor;
            try
            {
                _current = new CanvasExtraState();
                uint c = CanvasUtil.ParseColor(TilingPatternPainter.FillColorOf(t));
                _current.FillColor = c;
                _current.StrokeColor = c;
                _ctm = shifted;
                _baseTransform = shifted;
                _pendingClip = 0;
                Save();
                _stackFloor = _stateStack.Count;
                try
                {
                    ClipRect(new[] { Math.Min(bbox[0], bbox[2]), Math.Min(bbox[1], bbox[3]), Math.Max(bbox[0], bbox[2]), Math.Max(bbox[1], bbox[3]) }, _ctm);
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
                _current = savedCurrent;
                _ctm = savedCtm;
                _baseTransform = savedBase;
                _pendingClip = savedClip;
                _stackFloor = floor;
            }
            return true;
        }

        /// <summary>The cell renderer of the tiling painter: runs the pattern operator list on the cell bitmap.</summary>
        private void RenderPatternCell(object operatorList, DibBitmap cell, CfxMatrix cellMatrix, double[] bbox, string fillColor)
        {
            OperatorList list = (OperatorList)operatorList;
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
            int savedKnockoutLevel = _knockoutLevel;
            try
            {
                _knockoutLevel = 0;
                _bmp = cell;
                _drv = new AggDeviceDriver(cell);
                _layerPool = new Stack<DibBitmap>();
                _width = cell.Width;
                _height = cell.Height;
                _elementDepth = 0;
                _current = new CanvasExtraState();
                uint c = CanvasUtil.ParseColor(fillColor);
                _current.FillColor = c;
                _current.StrokeColor = c;
                _ctm = new double[] { cellMatrix.A, cellMatrix.B, cellMatrix.C, cellMatrix.D, cellMatrix.E, cellMatrix.F };
                _baseTransform = _ctm;
                _pendingClip = 0;
                Save();
                _stackFloor = _stateStack.Count;
                try
                {
                    ClipRect(bbox, _ctm);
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
                _knockoutLevel = savedKnockoutLevel;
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
            FxRect? clipRect = null;
            DibBitmap clipMask = null;
            FxRect region = new FxRect(0, 0, group.Width, group.Height);
            if (clip != null)
            {
                clipRect = clip.Box;
                clipMask = clip.Mask;
                region = new FxRect(Math.Max(0, clip.Box.Left - left), Math.Max(0, clip.Box.Top - top),
                    Math.Min(group.Width, clip.Box.Right - left), Math.Min(group.Height, clip.Box.Bottom - top));
            }
            if (softMask != null) group.MultiplyAlphaMask(softMask, region);
            if (alpha < 1) group.MultiplyAlpha((float)Math.Max(0, alpha), region);
            target.CompositeBitmap(left, top, group.Width, group.Height, group, 0, 0, blendMode, clipRect, clipMask, false);
        }
    }
}
