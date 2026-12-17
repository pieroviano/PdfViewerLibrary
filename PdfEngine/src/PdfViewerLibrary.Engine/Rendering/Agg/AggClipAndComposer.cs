// Port of: core/fxge/agg/cfx_agg_cliprgn.h/.cpp, core/fxge/agg/cfx_agg_bitmapcomposer.h/.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
using System;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>CFX_AggClipRgn: a clip box with an optional 8 bpp coverage mask over it.</summary>
    public sealed class AggClipRgn
    {
        private FxRect _box;
        private DibBitmap _mask;

        public AggClipRgn(int deviceWidth, int deviceHeight)
        {
            _box = new FxRect(0, 0, deviceWidth, deviceHeight);
        }

        public AggClipRgn(AggClipRgn src)
        {
            _box = src._box;
            _mask = src._mask;
        }

        public FxRect Box { get { return _box; } }

        public DibBitmap Mask { get { return _mask; } }

        public void IntersectRect(FxRect rect)
        {
            if (_mask == null)
            {
                _box.Intersect(rect);
                return;
            }
            IntersectMaskAndRect(rect, _box, _mask);
        }

        public void IntersectMask(int left, int top, DibBitmap mask)
        {
            FxRect maskBox = new FxRect(left, top, left + mask.Width, top + mask.Height);
            if (!maskBox.IsEmpty && mask.Format != FxDibFormat.Mask8bpp)
            {
                throw new ArgumentException("The clip mask must be an 8 bpp mask.");
            }
            if (_mask == null)
            {
                IntersectMaskAndRect(_box, maskBox, mask);
                return;
            }
            FxRect newBox = _box;
            newBox.Intersect(maskBox);
            if (newBox.IsEmpty)
            {
                _mask = null;
                _box = newBox;
                return;
            }
            int width = newBox.Width;
            DibBitmap newDib = new DibBitmap();
            if (!newDib.Create(width, newBox.Height, FxDibFormat.Mask8bpp))
            {
                throw new InvalidOperationException("Cannot allocate the clip mask.");
            }
            int oldOffset = newBox.Left - _box.Left;
            int maskOffset = newBox.Left - left;
            for (int row = newBox.Top; row < newBox.Bottom; row++)
            {
                int oo, mo, no;
                byte[] oldScan = _mask.GetScanline(row - _box.Top, out oo);
                byte[] maskScan = mask.GetScanline(row - top, out mo);
                byte[] newScan = newDib.GetScanline(row - newBox.Top, out no);
                for (int i = 0; i < width; i++)
                {
                    newScan[no + i] = (byte)(oldScan[oo + oldOffset + i] * maskScan[mo + maskOffset + i] / 255);
                }
            }
            _box = newBox;
            _mask = newDib;
        }

        private void IntersectMaskAndRect(FxRect rect, FxRect maskRect, DibBitmap oldMask)
        {
            _box = rect;
            _box.Intersect(maskRect);
            if (_box.IsEmpty)
            {
                _mask = null;
                return;
            }
            if (_box == maskRect)
            {
                _mask = oldMask;
                return;
            }
            _mask = new DibBitmap();
            if (!_mask.Create(_box.Width, _box.Height, FxDibFormat.Mask8bpp))
            {
                throw new InvalidOperationException("Cannot allocate the clip mask.");
            }
            int offset = _box.Left - maskRect.Left;
            for (int row = _box.Top; row < _box.Bottom; row++)
            {
                int d, s;
                byte[] dest = _mask.GetScanline(row - _box.Top, out d);
                byte[] src = oldMask.GetScanline(row - maskRect.Top, out s);
                Buffer.BlockCopy(src, s + offset, dest, d, _box.Width);
            }
        }
    }

    /// <summary>CFX_AggBitmapComposer: composes stretched/transformed scanlines onto a device bitmap.</summary>
    public sealed class AggBitmapComposer : IScanlineComposer
    {
        private DibBitmap _bitmap;
        private AggClipRgn _clipRgn;
        private FxDibFormat _srcFormat;
        private int _destLeft, _destTop, _destWidth, _destHeight;
        private float _alpha;
        private uint _maskColor;
        private DibBitmap _clipMask;
        private readonly ScanlineCompositor _compositor = new ScanlineCompositor();
        private bool _vertical, _flipX, _flipY;
        private bool _rgbByteOrder;
        private BlendMode _blendMode = BlendMode.Normal;
        private byte[] _scanlineV = new byte[0];
        private byte[] _clipScanV = new byte[0];
        private byte[] _addClipScan = new byte[0];

        public void Compose(DibBitmap dest, AggClipRgn clipRgn, float alpha, uint maskColor, FxRect destRect,
                            bool vertical, bool flipX, bool flipY, bool rgbByteOrder, BlendMode blendMode)
        {
            _bitmap = dest;
            _clipRgn = clipRgn;
            _destLeft = destRect.Left;
            _destTop = destRect.Top;
            _destWidth = destRect.Width;
            _destHeight = destRect.Height;
            _alpha = alpha;
            _maskColor = maskColor;
            _clipMask = clipRgn != null ? clipRgn.Mask : null;
            _vertical = vertical;
            _flipX = flipX;
            _flipY = flipY;
            _rgbByteOrder = rgbByteOrder;
            _blendMode = blendMode;
        }

        public bool SetInfo(int width, int height, FxDibFormat srcFormat, uint[] srcPalette)
        {
            _srcFormat = srcFormat;
            if (!_compositor.Init(_bitmap.Format, srcFormat, srcPalette, _maskColor, _blendMode, _rgbByteOrder))
            {
                return false;
            }
            if (_vertical)
            {
                _scanlineV = new byte[_bitmap.Bpp / 8 * width + 4];
                _clipScanV = new byte[_bitmap.Height];
            }
            if (_alpha != 1.0f)
            {
                _addClipScan = new byte[_vertical ? _bitmap.Height : _bitmap.Width];
            }
            return true;
        }

        private void DoCompose(byte[] destScan, int destOff, byte[] srcScan, int srcOff, int destWidth, byte[] clipScan,
                               int clipOff)
        {
            if (_alpha != 1.0f)
            {
                if (clipScan != null)
                {
                    for (int i = 0; i < destWidth; ++i)
                    {
                        _addClipScan[i] = (byte)(clipScan[clipOff + i] * _alpha);
                    }
                }
                else
                {
                    byte v = unchecked((byte)CfxMath.RoundF(_alpha * 255));
                    for (int i = 0; i < destWidth; ++i)
                    {
                        _addClipScan[i] = v;
                    }
                }
                clipScan = _addClipScan;
                clipOff = 0;
            }
            if (_srcFormat == FxDibFormat.Mask8bpp)
            {
                _compositor.CompositeByteMaskLine(destScan, destOff, srcScan, srcOff, destWidth, clipScan, clipOff);
            }
            else if (_srcFormat == FxDibFormat.Rgb8bpp)
            {
                _compositor.CompositePalBitmapLine(destScan, destOff, srcScan, srcOff, 0, destWidth, clipScan, clipOff);
            }
            else
            {
                _compositor.CompositeRgbBitmapLine(destScan, destOff, srcScan, srcOff, destWidth, clipScan, clipOff);
            }
        }

        public void ComposeScanline(int line, byte[] scanline, int offset)
        {
            if (_vertical)
            {
                ComposeScanlineV(line, scanline, offset);
                return;
            }
            byte[] clipScan = null;
            int clipOff = 0;
            if (_clipMask != null)
            {
                int co;
                clipScan = _clipMask.GetScanline(_destTop + line - _clipRgn.Box.Top, out co);
                clipOff = co + (_destLeft - _clipRgn.Box.Left);
            }
            int d;
            byte[] destScan = _bitmap.GetScanline(line + _destTop, out d);
            if (destScan == null)
            {
                return;
            }
            long off = (long)_destLeft * _bitmap.Bpp / 8;
            if (off > uint.MaxValue)
            {
                return;
            }
            DoCompose(destScan, d + (int)off, scanline, offset, _destWidth, clipScan, clipOff);
        }

        private void ComposeScanlineV(int line, byte[] scanline, int offset)
        {
            int bytesPerPixel = _bitmap.Bpp / 8;
            int destPitch = (int)_bitmap.Pitch;
            int destX = _destLeft + (_flipX ? (_destWidth - line - 1) : line);
            byte[] destBuf = _bitmap.GetBuffer();
            if (destBuf == null)
            {
                return;
            }
            int destBase = _destTop * destPitch + destX * bytesPerPixel;
            if (_flipY)
            {
                destBase += destPitch * (_destHeight - 1);
            }
            int yStep = _flipY ? -destPitch : destPitch;
            int srcScan = 0;
            int destScan = destBase;
            for (int i = 0; i < _destHeight; ++i)
            {
                for (int j = 0; j < bytesPerPixel; ++j)
                {
                    _scanlineV[srcScan++] = destBuf[destScan + j];
                }
                destScan += yStep;
            }
            byte[] clipScan = null;
            if (_clipMask != null)
            {
                clipScan = _clipScanV;
                int clipPitch = (int)_clipMask.Pitch;
                int co;
                byte[] clipBuf = _clipMask.GetScanline(_destTop - _clipRgn.Box.Top, out co);
                int srcClip = co + (destX - _clipRgn.Box.Left);
                if (_flipY)
                {
                    srcClip += clipPitch * (_destHeight - 1);
                    clipPitch = -clipPitch;
                }
                for (int i = 0; i < _destHeight; ++i)
                {
                    clipScan[i] = clipBuf[srcClip];
                    srcClip += clipPitch;
                }
            }
            DoCompose(_scanlineV, 0, scanline, offset, _destHeight, clipScan, 0);
            srcScan = 0;
            destScan = destBase;
            for (int i = 0; i < _destHeight; ++i)
            {
                for (int j = 0; j < bytesPerPixel; ++j)
                {
                    destBuf[destScan + j] = _scanlineV[srcScan++];
                }
                destScan += yStep;
            }
        }
    }
}
