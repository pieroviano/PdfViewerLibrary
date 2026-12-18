// Port of: the CFX_AggRenderer class of core/fxge/agg/cfx_agg_devicedriver.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// The AGG-derived parts it works with (rasterizer, scanline) are in the other files of this folder, which
// carry the AGG 2.3 copyright and permission notice (Copyright (C) 2002-2005 Maxim Shemanarev).
using System;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>
    /// CFX_AggRenderer: the scanline renderer that composites a solid colour through the coverage of
    /// each span, the clip mask and (optionally) a backdrop bitmap.
    /// </summary>
    internal sealed class AggRenderer : IScanlineRenderer
    {
        private readonly int _alpha;
        private readonly int _bgrB, _bgrG, _bgrR;
        private readonly int _gray;
        private readonly uint _color;
        private readonly bool _fullCover;
        private readonly bool _rgbByteOrder;
        private readonly FxRect _clipBox;
        private readonly DibBitmap _backdropDevice;
        private readonly DibBitmap _clipMask;
        private readonly DibBitmap _device;

        public AggRenderer(DibBitmap device, DibBitmap backdropDevice, AggClipRgn clipRgn, uint color, bool fullCover,
                           bool rgbByteOrder)
        {
            _alpha = FxDib.ArgbA(color);
            _color = rgbByteOrder ? FxDib.ArgbToBgrOrderDib(color) : color;
            _fullCover = fullCover;
            _rgbByteOrder = rgbByteOrder;
            _clipBox = clipRgn != null ? clipRgn.Box : new FxRect(0, 0, device.Width, device.Height);
            _backdropDevice = backdropDevice;
            _clipMask = clipRgn != null ? clipRgn.Mask : null;
            _device = device;
            if (device.Bpp == 1)
            {
                throw new ArgumentException("A 1 bpp device is not supported.");
            }
            if (device.Bpp == 8)
            {
                _gray = device.IsMaskFormat
                    ? 255
                    : FxDib.Rgb2Gray(FxDib.ArgbR(color), FxDib.ArgbG(color), FxDib.ArgbB(color));
                return;
            }
            _bgrB = FxDib.ArgbB(color);
            _bgrG = FxDib.ArgbG(color);
            _bgrR = FxDib.ArgbR(color);
        }

        public void Prepare(uint maxSpanLen)
        {
        }

        public void Render(ScanlineU8 sl)
        {
            int y = sl.Y;
            if (y < _clipBox.Top || y >= _clipBox.Bottom)
            {
                return;
            }
            byte[] destBuf = _device.GetBuffer();
            int destScan = (int)_device.Pitch * y;
            byte[] backdropBuf = null;
            int backdropScan = 0;
            if (_backdropDevice != null)
            {
                backdropBuf = _backdropDevice.GetBuffer();
                backdropScan = (int)_backdropDevice.Pitch * y;
            }
            int bytesPerPixel = _device.Bpp / 8;
            bool destAlpha = _device.IsAlphaFormat || _device.IsMaskFormat;
            uint numSpans = sl.NumSpans;
            int span = sl.Begin;
            while (numSpans > 0)
            {
                ScanlineU8.Span s = sl.Spans[span];
                if (s.Len <= 0)
                {
                    break;
                }
                int x = s.X;
                int destPos = destScan + x * bytesPerPixel;
                int clipPos = 0;
                if (_clipMask != null)
                {
                    clipPos = (y - _clipBox.Top) * (int)_clipMask.Pitch + x - _clipBox.Left;
                }
                byte[] clipBuf = _clipMask != null ? _clipMask.GetBuffer() : null;
                int colStart = x < _clipBox.Left ? _clipBox.Left - x : 0;
                int colEnd = x + s.Len < _clipBox.Right ? s.Len : _clipBox.Right - x;
                if (backdropBuf != null)
                {
                    CompositeSpan(destBuf, destPos, backdropBuf, backdropScan + x * bytesPerPixel, bytesPerPixel,
                                  destAlpha, colStart, colEnd, sl.Covers, s.CoversOffset, clipBuf, clipPos);
                }
                else if (_device.Bpp == 8)
                {
                    CompositeSpanGray(destBuf, destPos, colStart, colEnd, sl.Covers, s.CoversOffset, clipBuf, clipPos);
                }
                else if (_device.Format == FxDibFormat.Bgra)
                {
                    CompositeSpanArgb(destBuf, destPos, bytesPerPixel, colStart, colEnd, sl.Covers, s.CoversOffset,
                                      clipBuf, clipPos);
                }
                else
                {
                    CompositeSpanRgb(destBuf, destPos, bytesPerPixel, colStart, colEnd, sl.Covers, s.CoversOffset,
                                     clipBuf, clipPos);
                }
                if (--numSpans == 0)
                {
                    break;
                }
                ++span;
            }
        }

        private int GetSrcAlpha(byte[] clip, int clipPos, int col)
        {
            return clip != null ? _alpha * clip[clipPos + col] / 255 : _alpha;
        }

        private int GetSourceAlpha(byte[] cover, int coverPos, byte[] clip, int clipPos, int col)
        {
            return clip != null
                ? _alpha * cover[coverPos + col] * clip[clipPos + col] / 255 / 255
                : _alpha * cover[coverPos + col] / 255;
        }

        private void CompositeSpan(byte[] dest, int d, byte[] backdrop, int b, int bytesPerPixel, bool destAlpha,
                                   int colStart, int colEnd, byte[] cover, int cv, byte[] clip, int cl)
        {
            if (bytesPerPixel == 0)
            {
                throw new InvalidOperationException();
            }
            d += colStart * bytesPerPixel;
            b += colStart * bytesPerPixel;
            if (_rgbByteOrder)
            {
                if (bytesPerPixel == 4 && destAlpha)
                {
                    for (int col = colStart; col < colEnd; col++)
                    {
                        int srcAlpha = GetSrcAlpha(clip, cl, col);
                        byte destAlphaValue = unchecked((byte)(backdrop[b + 3] + srcAlpha - backdrop[b + 3] * srcAlpha / 255));
                        dest[d + 3] = destAlphaValue;
                        // PDFium divides unconditionally; guard the zero case (no coverage at all).
                        int alphaRatio = destAlphaValue == 0 ? 0 : srcAlpha * 255 / destAlphaValue;
                        if (_fullCover)
                        {
                            dest[d] = (byte)FxDib.AlphaMerge(backdrop[b], _bgrR, alphaRatio);
                            dest[d + 1] = (byte)FxDib.AlphaMerge(backdrop[b + 1], _bgrG, alphaRatio);
                            dest[d + 2] = (byte)FxDib.AlphaMerge(backdrop[b + 2], _bgrB, alphaRatio);
                            d += 4;
                            b += 4;
                        }
                        else
                        {
                            int r = FxDib.AlphaMerge(backdrop[b], _bgrR, alphaRatio);
                            int g = FxDib.AlphaMerge(backdrop[b + 1], _bgrG, alphaRatio);
                            int bl = FxDib.AlphaMerge(backdrop[b + 2], _bgrB, alphaRatio);
                            b += 4;
                            dest[d] = (byte)FxDib.AlphaMerge(dest[d], r, cover[cv + col]);
                            dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], g, cover[cv + col]);
                            dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], bl, cover[cv + col]);
                            d += 4;
                        }
                    }
                    return;
                }
                if (bytesPerPixel == 3 || bytesPerPixel == 4)
                {
                    for (int col = colStart; col < colEnd; col++)
                    {
                        int srcAlpha = GetSrcAlpha(clip, cl, col);
                        int r = FxDib.AlphaMerge(backdrop[b], _bgrR, srcAlpha);
                        int g = FxDib.AlphaMerge(backdrop[b + 1], _bgrG, srcAlpha);
                        int bl = FxDib.AlphaMerge(backdrop[b + 2], _bgrB, srcAlpha);
                        b += bytesPerPixel;
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], r, cover[cv + col]);
                        dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], g, cover[cv + col]);
                        dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], bl, cover[cv + col]);
                        d += bytesPerPixel;
                    }
                }
                return;
            }
            if (bytesPerPixel == 4 && destAlpha)
            {
                for (int col = colStart; col < colEnd; col++)
                {
                    int srcAlpha = GetSrcAlpha(clip, cl, col);
                    int srcAlphaCovered = srcAlpha * cover[cv + col] / 255;
                    if (srcAlphaCovered == 0)
                    {
                        d += 4;
                        continue;
                    }
                    if (cover[cv + col] == 255 || dest[d + 3] == 0)
                    {
                        dest[d + 3] = (byte)srcAlphaCovered;
                        dest[d] = (byte)_bgrB;
                        dest[d + 1] = (byte)_bgrG;
                        dest[d + 2] = (byte)_bgrR;
                        d += 4;
                        continue;
                    }
                    byte cov = cover[cv + col];
                    dest[d + 3] = (byte)FxDib.AlphaMerge(dest[d + 3], srcAlpha, cov);
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], _bgrB, cov);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _bgrG, cov);
                    dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], _bgrR, cov);
                    d += 4;
                }
                return;
            }
            if (bytesPerPixel == 3 || bytesPerPixel == 4)
            {
                for (int col = colStart; col < colEnd; col++)
                {
                    int srcAlpha = GetSrcAlpha(clip, cl, col);
                    if (_fullCover)
                    {
                        dest[d] = (byte)FxDib.AlphaMerge(backdrop[b], _bgrB, srcAlpha);
                        dest[d + 1] = (byte)FxDib.AlphaMerge(backdrop[b + 1], _bgrG, srcAlpha);
                        dest[d + 2] = (byte)FxDib.AlphaMerge(backdrop[b + 2], _bgrR, srcAlpha);
                        d += bytesPerPixel;
                        b += bytesPerPixel;
                        continue;
                    }
                    int bl = FxDib.AlphaMerge(backdrop[b], _bgrB, srcAlpha);
                    int g = FxDib.AlphaMerge(backdrop[b + 1], _bgrG, srcAlpha);
                    int r = FxDib.AlphaMerge(backdrop[b + 2], _bgrR, srcAlpha);
                    b += bytesPerPixel;
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], bl, cover[cv + col]);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], g, cover[cv + col]);
                    dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], r, cover[cv + col]);
                    d += bytesPerPixel;
                }
                return;
            }
            if (bytesPerPixel != 1)
            {
                throw new InvalidOperationException();
            }
            for (int col = colStart; col < colEnd; col++)
            {
                int srcAlpha = GetSrcAlpha(clip, cl, col);
                if (_fullCover)
                {
                    // PDFium does not advance dest_scan on this path.
                    dest[d] = (byte)FxDib.AlphaMerge(backdrop[b++], _gray, srcAlpha);
                    continue;
                }
                int grayMerged = FxDib.AlphaMerge(backdrop[b++], _gray, srcAlpha);
                dest[d] = (byte)FxDib.AlphaMerge(dest[d], grayMerged, cover[cv + col]);
                d++;
            }
        }

        private void CompositeSpanGray(byte[] dest, int d, int colStart, int colEnd, byte[] cover, int cv, byte[] clip,
                                       int cl)
        {
            d += colStart;
            for (int col = colStart; col < colEnd; col++)
            {
                int srcAlpha = GetSourceAlpha(cover, cv, clip, cl, col);
                if (srcAlpha != 0)
                {
                    if (srcAlpha == 255)
                    {
                        dest[d] = (byte)_gray;
                    }
                    else
                    {
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], _gray, srcAlpha);
                    }
                }
                d++;
            }
        }

        private void CompositeSpanArgb(byte[] dest, int d, int bytesPerPixel, int colStart, int colEnd, byte[] cover,
                                       int cv, byte[] clip, int cl)
        {
            d += colStart * bytesPerPixel;
            if (_rgbByteOrder)
            {
                for (int col = colStart; col < colEnd; col++)
                {
                    int srcAlpha = _fullCover ? GetSrcAlpha(clip, cl, col) : GetSourceAlpha(cover, cv, clip, cl, col);
                    if (srcAlpha != 0)
                    {
                        if (srcAlpha == 255)
                        {
                            FxDib.SetDib(dest, d, _color);
                        }
                        else
                        {
                            byte destAlpha = unchecked((byte)(dest[d + 3] + srcAlpha - dest[d + 3] * srcAlpha / 255));
                            dest[d + 3] = destAlpha;
                            int alphaRatio = srcAlpha * 255 / destAlpha;
                            dest[d] = (byte)FxDib.AlphaMerge(dest[d], _bgrR, alphaRatio);
                            dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _bgrG, alphaRatio);
                            dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], _bgrB, alphaRatio);
                            d += 4;
                            continue;
                        }
                    }
                    d += 4;
                }
                return;
            }
            for (int col = colStart; col < colEnd; col++)
            {
                int srcAlpha = _fullCover ? GetSrcAlpha(clip, cl, col) : GetSourceAlpha(cover, cv, clip, cl, col);
                if (srcAlpha != 0)
                {
                    if (srcAlpha == 255)
                    {
                        FxDib.SetDib(dest, d, _color);
                    }
                    else
                    {
                        if (dest[d + 3] == 0)
                        {
                            dest[d + 3] = (byte)srcAlpha;
                            dest[d] = (byte)_bgrB;
                            dest[d + 1] = (byte)_bgrG;
                            dest[d + 2] = (byte)_bgrR;
                            d += 4;
                            continue;
                        }
                        byte destAlpha = unchecked((byte)(dest[d + 3] + srcAlpha - dest[d + 3] * srcAlpha / 255));
                        dest[d + 3] = destAlpha;
                        int alphaRatio = srcAlpha * 255 / destAlpha;
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], _bgrB, alphaRatio);
                        dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _bgrG, alphaRatio);
                        dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], _bgrR, alphaRatio);
                        d += 4;
                        continue;
                    }
                }
                d += bytesPerPixel;
            }
        }

        private void CompositeSpanRgb(byte[] dest, int d, int bytesPerPixel, int colStart, int colEnd, byte[] cover,
                                      int cv, byte[] clip, int cl)
        {
            d += colStart * bytesPerPixel;
            if (_rgbByteOrder)
            {
                for (int col = colStart; col < colEnd; col++)
                {
                    int srcAlpha = GetSourceAlpha(cover, cv, clip, cl, col);
                    if (srcAlpha != 0)
                    {
                        if (srcAlpha == 255)
                        {
                            if (bytesPerPixel == 4)
                            {
                                FxDib.SetDib(dest, d, _color);
                            }
                            else if (bytesPerPixel == 3)
                            {
                                dest[d++] = (byte)_bgrR;
                                dest[d++] = (byte)_bgrG;
                                dest[d++] = (byte)_bgrB;
                                continue;
                            }
                        }
                        else
                        {
                            dest[d] = (byte)FxDib.AlphaMerge(dest[d], _bgrR, srcAlpha);
                            dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _bgrG, srcAlpha);
                            dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], _bgrB, srcAlpha);
                            d += bytesPerPixel;
                            continue;
                        }
                    }
                    d += bytesPerPixel;
                }
                return;
            }
            for (int col = colStart; col < colEnd; col++)
            {
                int srcAlpha = _fullCover ? GetSrcAlpha(clip, cl, col) : GetSourceAlpha(cover, cv, clip, cl, col);
                if (srcAlpha != 0)
                {
                    if (srcAlpha == 255)
                    {
                        if (bytesPerPixel == 4)
                        {
                            FxDib.SetDib(dest, d, _color);
                        }
                        else if (bytesPerPixel == 3)
                        {
                            dest[d++] = (byte)_bgrB;
                            dest[d++] = (byte)_bgrG;
                            dest[d++] = (byte)_bgrR;
                            continue;
                        }
                    }
                    else
                    {
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], _bgrB, srcAlpha);
                        dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _bgrG, srcAlpha);
                        dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], _bgrR, srcAlpha);
                        d += bytesPerPixel;
                        continue;
                    }
                }
                d += bytesPerPixel;
            }
        }
    }
}
