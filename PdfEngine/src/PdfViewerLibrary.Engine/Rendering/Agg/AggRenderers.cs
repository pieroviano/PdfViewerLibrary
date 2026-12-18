// Port of: agg_rendering_buffer.h, agg_color_gray.h, agg_pixfmt_gray.h, agg_renderer_base.h, core/fxge/agg/cfx_agg_devicedriver.cpp (RendererScanLineAaOffset)
// Project: PdfViewerLibrary.Engine (C# port of the AGG 2.3 rasterizer as vendored by PDFium).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2,
//   third_party/agg23 (AGG 2.3 with PDFium's patches) and core/fxge/agg.
// License: Anti-Grain Geometry permission notice (below) for the AGG parts; PDFium parts:
//   Copyright The PDFium Authors, BSD-3-Clause.
//
// Anti-Grain Geometry - Version 2.3
// Copyright (C) 2002-2005 Maxim Shemanarev (http://www.antigrain.com)
//
// Permission to copy, use, modify, sell and distribute this software
// is granted provided this copyright notice appears in all copies.
// This software is provided "as is" without express or implied
// warranty, and with no claim as to its suitability for any purpose.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>
    /// rendering_buffer: a byte buffer viewed as rows. AGG keeps a table of row pointers;
    /// here rows are offsets into the array. A negative stride makes row 0 the last row in
    /// memory, as in AGG.
    /// </summary>
    public class RenderingBuffer
    {
        private byte[] _buf;
        private int[] _rows;
        private uint _width;
        private uint _height;
        private int _stride;
        private uint _maxHeight;

        public RenderingBuffer()
        {
        }

        public RenderingBuffer(byte[] buf, uint width, uint height, int stride)
        {
            Attach(buf, width, height, stride);
        }

        public void Attach(byte[] buf, uint width, uint height, int stride)
        {
            _buf = buf;
            _width = width;
            _height = height;
            _stride = stride;
            if (height > _maxHeight)
            {
                _rows = new int[_maxHeight = height];
            }
            int rowPtr = 0;
            if (stride < 0)
            {
                rowPtr = -(int)(height - 1) * stride;
            }
            for (int i = 0; i < height; i++)
            {
                _rows[i] = rowPtr;
                rowPtr += stride;
            }
        }

        public byte[] Buf
        {
            get { return _buf; }
        }

        public uint Width
        {
            get { return _width; }
        }

        public uint Height
        {
            get { return _height; }
        }

        public int Stride
        {
            get { return _stride; }
        }

        public uint StrideAbs
        {
            get { return (_stride < 0) ? (uint)(-_stride) : (uint)_stride; }
        }

        /// <summary>Offset of the first byte of row y in <see cref="Buf"/>.</summary>
        public int Row(uint y)
        {
            return _rows[y];
        }
    }

    /// <summary>gray8: an 8-bit gray value with alpha.</summary>
    public struct Gray8
    {
        public const int BaseShift = 8;
        public const int BaseSize = 1 << BaseShift;
        public const int BaseMask = BaseSize - 1;

        public byte V;
        public byte A;

        public Gray8(uint v, uint a = BaseMask)
        {
            V = (byte)v;
            A = (byte)a;
        }
    }

    /// <summary>
    /// What renderer_base needs from a pixel format: size plus clipped-to-row blends of a
    /// solid color over a horizontal line or span.
    /// </summary>
    public interface IPixelFormat<TColor>
    {
        uint Width { get; }
        uint Height { get; }
        void BlendHline(int x, int y, uint len, TColor c, byte cover);
        void BlendSolidHspan(int x, int y, uint len, TColor c, byte[] covers, int coversOffset);
    }

    /// <summary>pixfmt_gray8: blends gray8 colors into a one byte per pixel buffer.</summary>
    public class PixfmtGray8 : IPixelFormat<Gray8>
    {
        private readonly RenderingBuffer _rbuf;

        public PixfmtGray8(RenderingBuffer rb)
        {
            _rbuf = rb;
        }

        public uint Width
        {
            get { return _rbuf.Width; }
        }

        public uint Height
        {
            get { return _rbuf.Height; }
        }

        // blender_gray8::blend_pix
        private static void BlendPix(byte[] buf, int p, uint cv, uint alpha)
        {
            unchecked
            {
                uint cur = buf[p];
                buf[p] = (byte)((((cv - cur) * alpha) + (cur << Gray8.BaseShift)) >> Gray8.BaseShift);
            }
        }

        public Gray8 Pixel(int x, int y)
        {
            return new Gray8(_rbuf.Buf[_rbuf.Row((uint)y) + x]);
        }

        public void CopyPixel(int x, int y, Gray8 c)
        {
            _rbuf.Buf[_rbuf.Row((uint)y) + x] = c.V;
        }

        public void BlendPixel(int x, int y, Gray8 c, byte cover)
        {
            if (c.A != 0)
            {
                int p = _rbuf.Row((uint)y) + x;
                uint alpha = ((uint)c.A * ((uint)cover + 1)) >> 8;
                if (alpha == Gray8.BaseMask)
                {
                    _rbuf.Buf[p] = c.V;
                }
                else
                {
                    BlendPix(_rbuf.Buf, p, c.V, alpha);
                }
            }
        }

        public void CopyHline(int x, int y, uint len, Gray8 c)
        {
            int p = _rbuf.Row((uint)y) + x;
            do
            {
                _rbuf.Buf[p] = c.V;
                p++;
            } while (--len != 0);
        }

        public void BlendHline(int x, int y, uint len, Gray8 c, byte cover)
        {
            if (c.A != 0)
            {
                byte[] buf = _rbuf.Buf;
                int p = _rbuf.Row((uint)y) + x;
                uint alpha = ((uint)c.A * ((uint)cover + 1)) >> 8;
                if (alpha == Gray8.BaseMask)
                {
                    do
                    {
                        buf[p] = c.V;
                        p++;
                    } while (--len != 0);
                }
                else
                {
                    do
                    {
                        BlendPix(buf, p, c.V, alpha);
                        p++;
                    } while (--len != 0);
                }
            }
        }

        public void BlendSolidHspan(int x, int y, uint len, Gray8 c, byte[] covers, int coversOffset)
        {
            if (c.A != 0)
            {
                byte[] buf = _rbuf.Buf;
                int p = _rbuf.Row((uint)y) + x;
                do
                {
                    uint alpha = ((uint)c.A * ((uint)covers[coversOffset] + 1)) >> 8;
                    if (alpha == Gray8.BaseMask)
                    {
                        buf[p] = c.V;
                    }
                    else
                    {
                        BlendPix(buf, p, c.V, alpha);
                    }
                    p++;
                    coversOffset++;
                } while (--len != 0);
            }
        }
    }

    /// <summary>renderer_base: a pixel format plus a clip box; every blend is clipped to it.</summary>
    public class RendererBase<TPixfmt, TColor> where TPixfmt : class, IPixelFormat<TColor>
    {
        private TPixfmt _ren;
        private RectInt _clipBox;

        public RendererBase()
        {
            _ren = null;
            _clipBox = new RectInt(1, 1, 0, 0);
        }

        public RendererBase(TPixfmt ren)
        {
            Attach(ren);
        }

        public void Attach(TPixfmt ren)
        {
            _ren = ren;
            _clipBox = new RectInt(0, 0, (int)ren.Width - 1, (int)ren.Height - 1);
        }

        public TPixfmt Ren
        {
            get { return _ren; }
        }

        public uint Width
        {
            get { return _ren.Width; }
        }

        public uint Height
        {
            get { return _ren.Height; }
        }

        public RectInt ClipBox
        {
            get { return _clipBox; }
        }

        public int XMin { get { return _clipBox.X1; } }
        public int YMin { get { return _clipBox.Y1; } }
        public int XMax { get { return _clipBox.X2; } }
        public int YMax { get { return _clipBox.Y2; } }

        public void BlendHline(int x1, int y, int x2, TColor c, byte cover)
        {
            if (x1 > x2)
            {
                int t = x2;
                x2 = x1;
                x1 = t;
            }
            if (y > YMax) return;
            if (y < YMin) return;
            if (x1 > XMax) return;
            if (x2 < XMin) return;
            if (x1 < XMin) x1 = XMin;
            if (x2 > XMax) x2 = XMax;
            _ren.BlendHline(x1, y, (uint)(x2 - x1 + 1), c, cover);
        }

        public void BlendSolidHspan(int x, int y, int len, TColor c, byte[] covers, int coversOffset)
        {
            if (y > YMax) return;
            if (y < YMin) return;
            if (x < XMin)
            {
                len -= XMin - x;
                if (len <= 0)
                {
                    return;
                }
                coversOffset += XMin - x;
                x = XMin;
            }
            if (x + len > XMax)
            {
                len = XMax - x + 1;
                if (len <= 0)
                {
                    return;
                }
            }
            _ren.BlendSolidHspan(x, y, (uint)len, c, covers, coversOffset);
        }
    }

    /// <summary>
    /// RendererScanLineAaOffset (cfx_agg_devicedriver.cpp): renders scanlines in a solid
    /// color through a renderer_base, shifted by (-left, -top). PDFium uses it with gray8 to
    /// build clip masks.
    /// </summary>
    public class RendererScanLineAaOffset<TPixfmt, TColor> : IScanlineRenderer
        where TPixfmt : class, IPixelFormat<TColor>
    {
        private readonly RendererBase<TPixfmt, TColor> _ren;
        private readonly int _left;
        private readonly int _top;
        private TColor _color;

        public RendererScanLineAaOffset(RendererBase<TPixfmt, TColor> ren, uint left, uint top)
        {
            _ren = ren;
            _left = unchecked((int)left);
            _top = unchecked((int)top);
        }

        public TColor Color
        {
            get { return _color; }
            set { _color = value; }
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
}
