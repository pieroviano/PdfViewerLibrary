// Port of: core/fxge/agg/cfx_agg_devicedriver.h/.cpp (without text drawing and the platform parts),
//          core/fxge/agg/cfx_agg_imagerenderer.h/.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// The AGG-derived parts it works with (rasterizer, scanline) are in the other files of this folder, which
// carry the AGG 2.3 copyright and permission notice (Copyright (C) 2002-2005 Maxim Shemanarev).
// Left out: DrawDeviceText, the render-capability queries other than the ones below, the pause
// indicator of the progressive image renderer, and the Apple/Win32/Skia drivers.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>CFX_AggImageRenderer: draws a bitmap through a matrix onto a device bitmap.</summary>
    public sealed class AggImageRenderer
    {
        private enum State { Initial, Stretching, Transforming }

        private readonly DibBitmap _device;
        private readonly AggClipRgn _clipRgn;
        private readonly CfxMatrix _matrix;
        private readonly ImageTransformer _transformer;
        private readonly ImageStretcher _stretcher;
        private readonly AggBitmapComposer _composer = new AggBitmapComposer();
        private FxRect _clipBox;
        private readonly float _alpha;
        private uint _maskColor;
        private State _state = State.Initial;
        private readonly bool _rgbByteOrder;

        public AggImageRenderer(DibBitmap device, AggClipRgn clipRgn, DibBase source, float alpha, uint maskColor,
                                CfxMatrix matrix, FxDibResampleOptions options, bool rgbByteOrder)
        {
            _device = device;
            _clipRgn = clipRgn;
            _matrix = matrix;
            _alpha = alpha;
            _maskColor = maskColor;
            _rgbByteOrder = rgbByteOrder;

            FxRect imageRect = _matrix.GetUnitRect().GetOuterRect();
            bool upright = !((Math.Abs(_matrix.B) >= 0.5f || _matrix.A == 0) || (Math.Abs(_matrix.C) >= 0.5f || _matrix.D == 0));
            if (upright && options.ReferenceMapping)
            {
                imageRect = _matrix.GetUnitRect().GetReferenceRect();
            }
            else
            {
                options.ReferenceMapping = false;
            }
            _clipBox = clipRgn != null ? clipRgn.Box : new FxRect(0, 0, device.Width, device.Height);
            _clipBox.Intersect(imageRect);
            if (_clipBox.IsEmpty)
            {
                return;
            }

            if ((Math.Abs(_matrix.B) >= 0.5f || _matrix.A == 0) || (Math.Abs(_matrix.C) >= 0.5f || _matrix.D == 0))
            {
                if (Math.Abs(_matrix.A) < Math.Abs(_matrix.B) / 20 && Math.Abs(_matrix.D) < Math.Abs(_matrix.C) / 20 &&
                    Math.Abs(_matrix.A) < 0.5f && Math.Abs(_matrix.D) < 0.5f)
                {
                    int destWidth = imageRect.Width;
                    int destHeight = imageRect.Height;
                    FxRect bitmapClip = _clipBox;
                    bitmapClip.Offset(-imageRect.Left, -imageRect.Top);
                    bitmapClip = bitmapClip.SwappedClipBox(destWidth, destHeight, _matrix.C > 0, _matrix.B < 0);
                    bool flipX = _matrix.C > 0;
                    bool flipY = _matrix.B < 0;
                    _composer.Compose(device, clipRgn, alpha, maskColor, _clipBox, true, flipX, flipY, _rgbByteOrder,
                                      BlendMode.Normal);
                    _stretcher = new ImageStretcher(_composer, source, destHeight, destWidth, bitmapClip, options);
                    if (_stretcher.Start())
                    {
                        _state = State.Stretching;
                    }
                    return;
                }
                _state = State.Transforming;
                _transformer = new ImageTransformer(source, _matrix, options, _clipBox);
                return;
            }

            int dw = imageRect.Width;
            if (_matrix.A < 0)
            {
                dw = -dw;
            }
            int dh = imageRect.Height;
            if (_matrix.D > 0)
            {
                dh = -dh;
            }
            if (dw == 0 || dh == 0)
            {
                return;
            }
            FxRect clip = _clipBox;
            clip.Offset(-imageRect.Left, -imageRect.Top);
            _composer.Compose(device, clipRgn, alpha, maskColor, _clipBox, false, false, false, _rgbByteOrder,
                              BlendMode.Normal);
            _state = State.Stretching;
            _stretcher = new ImageStretcher(_composer, source, dw, dh, clip, options);
            _stretcher.Start();
        }

        /// <summary>Runs the rendering to completion; returns true while more work remains (never, here).</summary>
        public bool Continue()
        {
            if (_state == State.Stretching)
            {
                return _stretcher.Continue();
            }
            if (_state != State.Transforming)
            {
                return false;
            }
            if (_transformer.Continue())
            {
                return true;
            }
            DibBitmap bitmap = _transformer.DetachBitmap();
            if (bitmap == null || bitmap.GetBuffer() == null)
            {
                return false;
            }
            FxRect? clipRect = null;
            DibBitmap clipMask = null;
            if (_clipRgn != null)
            {
                clipRect = _clipRgn.Box;
                clipMask = _clipRgn.Mask;
            }
            if (bitmap.IsMaskFormat)
            {
                if (_alpha != 1.0f)
                {
                    _maskColor = FxDib.ArgbMulAlpha(_maskColor, (uint)CfxMath.RoundF(_alpha * 255));
                }
                _device.CompositeMask(_transformer.Result.Left, _transformer.Result.Top, bitmap.Width, bitmap.Height,
                                      bitmap, _maskColor, 0, 0, BlendMode.Normal, clipRect, clipMask, _rgbByteOrder);
            }
            else
            {
                bitmap.MultiplyAlpha(_alpha);
                _device.CompositeBitmap(_transformer.Result.Left, _transformer.Result.Top, bitmap.Width, bitmap.Height,
                                        bitmap, 0, 0, BlendMode.Normal, clipRect, clipMask, _rgbByteOrder);
            }
            return false;
        }
    }

    /// <summary>
    /// CFX_AggDeviceDriver: draws paths and bitmaps into a <see cref="DibBitmap"/> (Bgr, Bgrx, Bgra, 8 bpp
    /// gray or 8 bpp mask) with anti-aliasing, clipping to paths and blend modes.
    /// </summary>
    public sealed class AggDeviceDriver
    {
        private readonly DibBitmap _bitmap;
        private readonly bool _rgbByteOrder;
        private readonly DibBitmap _backdropBitmap;
        private AggClipRgn _clipRgn;
        private readonly List<AggClipRgn> _stateStack = new List<AggClipRgn>();
        private CfxFillRenderOptions _fillOptions;

        public AggDeviceDriver(DibBitmap bitmap, bool rgbByteOrder, DibBitmap backdropBitmap)
        {
            if (bitmap == null)
            {
                throw new ArgumentNullException("bitmap");
            }
            if (bitmap.Format == FxDibFormat.Mask1bpp || bitmap.Format == FxDibFormat.Rgb1bpp)
            {
                throw new ArgumentException("1 bpp devices are not supported.", "bitmap");
            }
            _bitmap = bitmap;
            _rgbByteOrder = rgbByteOrder;
            _backdropBitmap = backdropBitmap;
        }

        public AggDeviceDriver(DibBitmap bitmap)
            : this(bitmap, false, null)
        {
        }

        public DibBitmap Bitmap { get { return _bitmap; } }

        public int PixelWidth { get { return _bitmap.Width; } }

        public int PixelHeight { get { return _bitmap.Height; } }

        public int BitsPerPixel { get { return _bitmap.Bpp; } }

        public bool RenderCapAlphaOutput { get { return _bitmap.IsAlphaFormat; } }

        public bool RenderCapByteMaskOutput { get { return _bitmap.IsMaskFormat; } }

        public DibBitmap GetBackDrop() { return _backdropBitmap; }

        public void SaveState()
        {
            _stateStack.Add(_clipRgn != null ? new AggClipRgn(_clipRgn) : null);
        }

        public void RestoreState(bool keepSaved)
        {
            _clipRgn = null;
            if (_stateStack.Count == 0)
            {
                return;
            }
            AggClipRgn back = _stateStack[_stateStack.Count - 1];
            if (keepSaved)
            {
                if (back != null)
                {
                    _clipRgn = new AggClipRgn(back);
                }
            }
            else
            {
                _clipRgn = back;
                _stateStack.RemoveAt(_stateStack.Count - 1);
            }
        }

        /// <summary>
        /// A copy of the current clip (a full-device clip when none is set), for painters that composite through it.
        /// </summary>
        public AggClipRgn GetClipRgn()
        {
            return _clipRgn != null ? new AggClipRgn(_clipRgn) : new AggClipRgn(PixelWidth, PixelHeight);
        }

        public FxRect GetClipBox()
        {
            return _clipRgn != null ? _clipRgn.Box : new FxRect(0, 0, PixelWidth, PixelHeight);
        }

        private RasterizerScanlineAa NewRasterizer()
        {
            RasterizerScanlineAa rasterizer = new RasterizerScanlineAa();
            rasterizer.ClipBox(0.0f, 0.0f, (float)PixelWidth, (float)PixelHeight);
            return rasterizer;
        }

        private void SetClipMask(RasterizerScanlineAa rasterizer)
        {
            FxRect pathRect = new FxRect(rasterizer.MinX, rasterizer.MinY, rasterizer.MaxX + 1, rasterizer.MaxY + 1);
            pathRect.Intersect(_clipRgn.Box);
            DibBitmap thisLayer = new DibBitmap();
            if (!pathRect.IsEmpty)
            {
                if (!thisLayer.Create(pathRect.Width, pathRect.Height, FxDibFormat.Mask8bpp))
                {
                    throw new InvalidOperationException("Cannot allocate the clip mask.");
                }
                RenderingBuffer rawBuf = new RenderingBuffer(thisLayer.GetBuffer(), (uint)thisLayer.Width,
                                                             (uint)thisLayer.Height, (int)thisLayer.Pitch);
                PixfmtGray8 pixelBuf = new PixfmtGray8(rawBuf);
                RendererBase<PixfmtGray8, Gray8> baseBuf = new RendererBase<PixfmtGray8, Gray8>(pixelBuf);
                OffsetGrayRenderer finalRender = new OffsetGrayRenderer(baseBuf, pathRect.Left, pathRect.Top, new Gray8(255));
                AggRenderScanlines.RenderScanlines(rasterizer, new ScanlineU8(), finalRender, _fillOptions.AliasedPath);
            }
            _clipRgn.IntersectMask(pathRect.Left, pathRect.Top, thisLayer);
        }

        /// <summary>RendererScanLineAaOffset over a gray8 renderer.</summary>
        private sealed class OffsetGrayRenderer : IScanlineRenderer
        {
            private readonly RendererBase<PixfmtGray8, Gray8> _ren;
            private readonly int _left, _top;
            private readonly Gray8 _color;

            public OffsetGrayRenderer(RendererBase<PixfmtGray8, Gray8> ren, int left, int top, Gray8 color)
            {
                _ren = ren;
                _left = left;
                _top = top;
                _color = color;
            }

            public void Prepare(uint maxSpanLen)
            {
            }

            public void Render(ScanlineU8 sl)
            {
                int y = sl.Y;
                uint numSpans = sl.NumSpans;
                int span = sl.Begin;
                while (true)
                {
                    ScanlineU8.Span s = sl.Spans[span];
                    int x = s.X;
                    if (s.Len > 0)
                    {
                        _ren.BlendSolidHspan(x - _left, y - _top, s.Len, _color, sl.Covers, s.CoversOffset);
                    }
                    else
                    {
                        _ren.BlendHline(x - _left, y - _top, x - s.Len - 1, _color, sl.Covers[s.CoversOffset]);
                    }
                    if (--numSpans == 0)
                    {
                        break;
                    }
                    ++span;
                }
            }
        }

        private void EnsureClip()
        {
            if (_clipRgn == null)
            {
                _clipRgn = new AggClipRgn(PixelWidth, PixelHeight);
            }
        }

        private static PathStorage BuildPath(CfxPath path, CfxMatrix? object2Device)
        {
            return AggPathHelpers.BuildAggPath(path.ToAggPoints(),
                                               object2Device.HasValue ? object2Device.Value.ToAggMatrix() : null);
        }

        private FxRect _dirty;

        /// <summary>
        /// The union of the areas this driver (and callers that report through <see cref="MarkDirty"/>) may have drawn on;
        /// empty when nothing was drawn. Used to composite and clear layers only where something was drawn.
        /// </summary>
        public FxRect DirtyBox { get { return _dirty; } }

        /// <summary>Adds <paramref name="rect"/> (clipped to the device) to <see cref="DirtyBox"/>.</summary>
        public void MarkDirty(FxRect rect)
        {
            rect.Intersect(new FxRect(0, 0, PixelWidth, PixelHeight));
            if (rect.IsEmpty)
            {
                return;
            }
            if (_dirty.IsEmpty)
            {
                _dirty = rect;
                return;
            }
            _dirty = new FxRect(Math.Min(_dirty.Left, rect.Left), Math.Min(_dirty.Top, rect.Top),
                Math.Max(_dirty.Right, rect.Right), Math.Max(_dirty.Bottom, rect.Bottom));
        }

        /// <summary>Restricts all drawing of this driver to <paramref name="box"/> (a base clip below the saved states).</summary>
        public void SetBaseClipBox(FxRect box)
        {
            EnsureClip();
            _clipRgn.IntersectRect(box);
        }

        public bool SetClipPathFill(CfxPath path, CfxMatrix? object2Device, CfxFillRenderOptions fillOptions)
        {
            if (fillOptions.FillType == CfxFillType.NoFill)
            {
                throw new ArgumentException("The fill type must not be NoFill.", "fillOptions");
            }
            _fillOptions = fillOptions;
            EnsureClip();
            CfxFloatRect? maybeRect = path.GetRect(object2Device);
            if (maybeRect.HasValue)
            {
                CfxFloatRect rectf = maybeRect.Value;
                rectf.Intersect(new CfxFloatRect(0, 0, (float)PixelWidth, (float)PixelHeight));
                FxRect rect = rectf.GetOuterRect();
                _clipRgn.IntersectRect(rect);
                return true;
            }
            PathStorage pathData = BuildPath(path, object2Device);
            pathData.EndPoly();
            RasterizerScanlineAa rasterizer = NewRasterizer();
            rasterizer.AddPath(pathData);
            rasterizer.FillingRule = AggPathHelpers.GetAlternateOrWindingFillType(fillOptions.FillType == CfxFillType.Winding);
            SetClipMask(rasterizer);
            return true;
        }

        public bool SetClipPathStroke(CfxPath path, CfxMatrix? object2Device, CfxGraphStateData graphState)
        {
            EnsureClip();
            PathStorage pathData = BuildPath(path, null);
            RasterizerScanlineAa rasterizer = NewRasterizer();
            AggPathHelpers.RasterizeStroke(rasterizer, pathData,
                                           object2Device.HasValue ? object2Device.Value.ToAggMatrix() : null,
                                           graphState.ToAggStrokeState(), 1.0f, false);
            rasterizer.FillingRule = FillingRule.NonZero;
            SetClipMask(rasterizer);
            return true;
        }

        public bool MultiplyAlpha(float alpha)
        {
            MarkDirty(new FxRect(0, 0, PixelWidth, PixelHeight));
            return _bitmap.MultiplyAlpha(alpha);
        }

        public bool MultiplyAlphaMask(DibBitmap mask)
        {
            MarkDirty(new FxRect(0, 0, PixelWidth, PixelHeight));
            return _bitmap.MultiplyAlphaMask(mask);
        }

        public void Clear(uint color)
        {
            MarkDirty(new FxRect(0, 0, PixelWidth, PixelHeight));
            _bitmap.Clear(color);
        }

        private void RenderRasterizer(RasterizerScanlineAa rasterizer, uint color, bool fullCover, bool groupKnockout)
        {
            DibBitmap pt = groupKnockout ? _backdropBitmap : null;
            if (rasterizer.MinX <= rasterizer.MaxX && rasterizer.MinY <= rasterizer.MaxY)
            {
                MarkDirty(new FxRect(rasterizer.MinX, rasterizer.MinY, rasterizer.MaxX + 1, rasterizer.MaxY + 1));
            }
            AggRenderer render = new AggRenderer(_bitmap, pt, _clipRgn, color, fullCover, _rgbByteOrder);
            AggRenderScanlines.RenderScanlines(rasterizer, new ScanlineU8(), render, _fillOptions.AliasedPath);
        }

        public bool DrawPath(CfxPath path, CfxMatrix? object2Device, CfxGraphStateData graphState, uint fillColor,
                             uint strokeColor, bool groupKnockout, CfxFillRenderOptions fillOptions)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return true;
            }
            _fillOptions = fillOptions;
            if (fillOptions.FillType != CfxFillType.NoFill && fillColor != 0)
            {
                PathStorage pathData = BuildPath(path, object2Device);
                RasterizerScanlineAa rasterizer = NewRasterizer();
                rasterizer.AddPath(pathData);
                rasterizer.FillingRule = AggPathHelpers.GetAlternateOrWindingFillType(fillOptions.FillType == CfxFillType.Winding);
                RenderRasterizer(rasterizer, fillColor, fillOptions.FullCover, false);
            }
            int strokeAlpha = FxDib.ArgbA(strokeColor);
            if (graphState == null || strokeAlpha == 0)
            {
                return true;
            }
            AggStrokeState strokeState = graphState.ToAggStrokeState();
            if (fillOptions.ZeroArea)
            {
                PathStorage pathData = BuildPath(path, object2Device);
                RasterizerScanlineAa rasterizer = NewRasterizer();
                AggPathHelpers.RasterizeStroke(rasterizer, pathData, null, strokeState, 1, fillOptions.StrokeTextMode);
                RenderRasterizer(rasterizer, strokeColor, fillOptions.FullCover, groupKnockout);
                return true;
            }
            CfxMatrix matrix1 = CfxMatrix.Identity;
            CfxMatrix matrix2 = CfxMatrix.Identity;
            if (object2Device.HasValue)
            {
                CfxMatrix o2d = object2Device.Value;
                matrix1.A = Math.Max(Math.Abs(o2d.A), Math.Abs(o2d.B));
                matrix1.D = matrix1.A;
                matrix2 = new CfxMatrix(o2d.A / matrix1.A, o2d.B / matrix1.A, o2d.C / matrix1.D, o2d.D / matrix1.D, 0, 0);
                matrix1 = o2d * matrix2.GetInverse();
            }
            PathStorage strokePath = BuildPath(path, matrix1);
            RasterizerScanlineAa strokeRasterizer = NewRasterizer();
            AggPathHelpers.RasterizeStroke(strokeRasterizer, strokePath, matrix2.ToAggMatrix(), strokeState, matrix1.A,
                                           fillOptions.StrokeTextMode);
            RenderRasterizer(strokeRasterizer, strokeColor, fillOptions.FullCover, groupKnockout);
            return true;
        }

        public bool FillRect(FxRect rect, uint fillColor)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return true;
            }
            FxRect clipRect = GetClipBox();
            FxRect drawRect = clipRect;
            drawRect.Intersect(rect);
            if (drawRect.IsEmpty)
            {
                return true;
            }
            MarkDirty(drawRect);
            if (_clipRgn != null && _clipRgn.Mask != null)
            {
                _bitmap.CompositeMask(drawRect.Left, drawRect.Top, drawRect.Width, drawRect.Height, _clipRgn.Mask,
                                      fillColor, drawRect.Left - clipRect.Left, drawRect.Top - clipRect.Top,
                                      BlendMode.Normal, null, null, _rgbByteOrder);
            }
            else if (_rgbByteOrder)
            {
                RgbByteOrderCompositeRect(_bitmap, drawRect.Left, drawRect.Top, drawRect.Width, drawRect.Height, fillColor);
            }
            else
            {
                _bitmap.CompositeRect(drawRect.Left, drawRect.Top, drawRect.Width, drawRect.Height, fillColor);
            }
            return true;
        }

        public bool GetDIBits(DibBitmap bitmap, int left, int top)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return true;
            }
            FxRect rect = new FxRect(left, top, left + bitmap.Width, top + bitmap.Height);
            DibBitmap back;
            if (_backdropBitmap != null)
            {
                back = _backdropBitmap.ClipTo(rect);
                if (back == null)
                {
                    return true;
                }
                back.CompositeBitmap(0, 0, back.Width, back.Height, _bitmap, 0, 0, BlendMode.Normal);
            }
            else
            {
                back = _bitmap.ClipTo(rect);
                if (back == null)
                {
                    return true;
                }
            }
            left = Math.Min(left, 0);
            top = Math.Min(top, 0);
            if (_rgbByteOrder)
            {
                RgbByteOrderTransferBitmap(bitmap, rect.Width, rect.Height, back, left, top);
                return true;
            }
            return bitmap.TransferBitmap(rect.Width, rect.Height, back, left, top);
        }

        public bool SetDIBits(DibBase bitmap, uint argb, FxRect srcRect, int left, int top, BlendMode blendType)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return true;
            }
            FxRect? clipRect = null;
            DibBitmap clipMask = null;
            if (_clipRgn != null)
            {
                clipRect = _clipRgn.Box;
                clipMask = _clipRgn.Mask;
            }
            MarkDirty(new FxRect(left, top, left + srcRect.Width, top + srcRect.Height));
            if (bitmap.IsMaskFormat)
            {
                return _bitmap.CompositeMask(left, top, srcRect.Width, srcRect.Height, bitmap, argb, srcRect.Left,
                                             srcRect.Top, blendType, clipRect, clipMask, _rgbByteOrder);
            }
            return _bitmap.CompositeBitmap(left, top, srcRect.Width, srcRect.Height, bitmap, srcRect.Left, srcRect.Top,
                                           blendType, clipRect, clipMask, _rgbByteOrder);
        }

        public bool StretchDIBits(DibBase bitmap, uint argb, int destLeft, int destTop, int destWidth, int destHeight,
                                  FxRect clipRect, FxDibResampleOptions options, BlendMode blendType)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return true;
            }
            if (destWidth == bitmap.Width && destHeight == bitmap.Height)
            {
                FxRect rect = new FxRect(0, 0, destWidth, destHeight);
                return SetDIBits(bitmap, argb, rect, destLeft, destTop, blendType);
            }
            FxRect destRect = new FxRect(destLeft, destTop, destLeft + destWidth, destTop + destHeight);
            destRect.Normalize();
            MarkDirty(destRect);
            FxRect destClip = destRect;
            destClip.Intersect(clipRect);
            AggBitmapComposer composer = new AggBitmapComposer();
            composer.Compose(_bitmap, _clipRgn, 1.0f, argb, destClip, false, false, false, _rgbByteOrder, blendType);
            destClip.Offset(-destRect.Left, -destRect.Top);
            ImageStretcher stretcher = new ImageStretcher(composer, bitmap, destWidth, destHeight, destClip, options);
            if (stretcher.Start())
            {
                stretcher.Continue();
            }
            return true;
        }

        /// <summary>StartDIBits: returns null when the device has no buffer (nothing to draw).</summary>
        public AggImageRenderer StartDIBits(DibBase bitmap, float alpha, uint argb, CfxMatrix matrix,
                                            FxDibResampleOptions options, BlendMode blendType)
        {
            if (_bitmap.GetBuffer() == null)
            {
                return null;
            }
            MarkDirty(matrix.GetUnitRect().GetOuterRect());
            return new AggImageRenderer(_bitmap, _clipRgn, bitmap, alpha, argb, matrix, options, _rgbByteOrder);
        }

        public bool ContinueDIBits(AggImageRenderer continuation)
        {
            return _bitmap.GetBuffer() == null || continuation.Continue();
        }

        private static void DoAlphaMerge(byte[] buf, int p, int r, int g, int b, int alpha)
        {
            buf[p] = (byte)FxDib.AlphaMerge(buf[p], r, alpha);
            buf[p + 1] = (byte)FxDib.AlphaMerge(buf[p + 1], g, alpha);
            buf[p + 2] = (byte)FxDib.AlphaMerge(buf[p + 2], b, alpha);
        }

        /// <summary>RgbByteOrderCompositeRect: pixels are stored R, G, B(, A).</summary>
        internal static void RgbByteOrderCompositeRect(DibBitmap bitmap, int left, int top, int width, int height,
                                                       uint srcArgb)
        {
            int srcAlpha = FxDib.ArgbA(srcArgb);
            if (srcAlpha == 0)
            {
                return;
            }
            FxRect rect = new FxRect(left, top, left + width, top + height);
            rect.Intersect(0, 0, bitmap.Width, bitmap.Height);
            width = rect.Width;
            int srcR = FxDib.ArgbR(srcArgb);
            int srcG = FxDib.ArgbG(srcArgb);
            int srcB = FxDib.ArgbB(srcArgb);
            int bytesPerPixel = bitmap.Bpp / 8;
            byte[] buf = bitmap.GetBuffer();
            if (srcAlpha == 255)
            {
                if (bytesPerPixel == 4)
                {
                    uint srcAbgr = FxDib.ArgbToBgrOrderDib(srcArgb);
                    for (int row = rect.Top; row < rect.Bottom; row++)
                    {
                        int p = row * (int)bitmap.Pitch + rect.Left * 4;
                        for (int i = 0; i < width; i++, p += 4)
                        {
                            FxDib.SetDib(buf, p, srcAbgr);
                        }
                    }
                    return;
                }
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int p = row * (int)bitmap.Pitch + rect.Left * 3;
                    for (int i = 0; i < width; i++, p += 3)
                    {
                        buf[p] = (byte)srcR;
                        buf[p + 1] = (byte)srcG;
                        buf[p + 2] = (byte)srcB;
                    }
                }
                return;
            }
            if (bitmap.IsAlphaFormat)
            {
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int p = row * (int)bitmap.Pitch + rect.Left * 4;
                    for (int i = 0; i < width; i++, p += 4)
                    {
                        if (buf[p + 3] == 0)
                        {
                            buf[p] = (byte)srcR;
                            buf[p + 1] = (byte)srcG;
                            buf[p + 2] = (byte)srcB;
                            buf[p + 3] = (byte)srcAlpha;
                            continue;
                        }
                        byte destAlpha = unchecked((byte)(buf[p + 3] + srcAlpha - buf[p + 3] * srcAlpha / 255));
                        int alphaRatio = srcAlpha * 255 / destAlpha;
                        DoAlphaMerge(buf, p, srcR, srcG, srcB, alphaRatio);
                    }
                }
                return;
            }
            for (int row = rect.Top; row < rect.Bottom; row++)
            {
                int p = row * (int)bitmap.Pitch + rect.Left * bytesPerPixel;
                for (int i = 0; i < width; i++, p += bytesPerPixel)
                {
                    DoAlphaMerge(buf, p, srcR, srcG, srcB, srcAlpha);
                }
            }
        }

        /// <summary>RgbByteOrderTransferBitmap: copies a BGR-ordered bitmap into an RGB-ordered one.</summary>
        internal static void RgbByteOrderTransferBitmap(DibBitmap bitmap, int width, int height, DibBase srcBitmap,
                                                        int srcLeft, int srcTop)
        {
            int destLeft = 0;
            int destTop = 0;
            if (!bitmap.GetOverlapRect(ref destLeft, ref destTop, ref width, ref height, srcBitmap.Width,
                                       srcBitmap.Height, ref srcLeft, ref srcTop, null))
            {
                return;
            }
            FxDibFormat destFormat = bitmap.Format;
            FxDibFormat srcFormat = srcBitmap.Format;
            int destBpp = bitmap.Bpp / 8;
            int srcBpp = srcBitmap.Bpp / 8;
            bool copyAlpha = destFormat == srcFormat && bitmap.Bpp == 32;
            if (destFormat == srcFormat)
            {
                if (bitmap.Bpp != 32 && srcFormat != FxDibFormat.Bgr)
                {
                    throw new InvalidOperationException();
                }
            }
            else if (destFormat == FxDibFormat.Bgr)
            {
                if (srcFormat != FxDibFormat.Bgrx)
                {
                    throw new InvalidOperationException();
                }
            }
            else
            {
                if (destFormat != FxDibFormat.Bgra && destFormat != FxDibFormat.Bgrx)
                {
                    throw new InvalidOperationException();
                }
                if (srcFormat != FxDibFormat.Bgr && srcFormat != FxDibFormat.Bgrx)
                {
                    return;
                }
            }
            bool setOpaqueAlpha = !copyAlpha && destBpp == 4;
            for (int row = 0; row < height; row++)
            {
                int dOff, sOff;
                byte[] dest = bitmap.GetScanline(destTop + row, out dOff);
                byte[] src = srcBitmap.GetScanline(srcTop + row, out sOff);
                int d = dOff + destLeft * destBpp;
                int s = sOff + srcLeft * srcBpp;
                for (int i = 0; i < width; i++, d += destBpp, s += srcBpp)
                {
                    byte blue = src[s];
                    byte green = src[s + 1];
                    byte red = src[s + 2];
                    dest[d] = red;
                    dest[d + 1] = green;
                    dest[d + 2] = blue;
                    if (copyAlpha)
                    {
                        dest[d + 3] = src[s + 3];
                    }
                    else if (setOpaqueAlpha)
                    {
                        dest[d + 3] = 255;
                    }
                }
            }
        }
    }
}
