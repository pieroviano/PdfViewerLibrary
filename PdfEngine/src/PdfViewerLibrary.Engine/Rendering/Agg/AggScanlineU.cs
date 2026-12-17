// Port of: agg_scanline_u.h, agg_render_scanlines.h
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
    /// scanline_u8: an unpacked scanline (one cover byte per pixel) plus the list of spans
    /// over it. Span x and len are 16-bit, as in AGG (coord_type is int16).
    /// </summary>
    public class ScanlineU8 : IScanline
    {
        public struct Span
        {
            public short X;
            public short Len;

            /// <summary>Offset of the span's first cover in <see cref="ScanlineU8.Covers"/>.</summary>
            public int CoversOffset;
        }

        private const int LastXReset = 0x7FFFFFF0;

        private int _minX;
        private int _maxLen;
        private int _lastX;
        private int _y;
        private byte[] _covers;
        private Span[] _spans;
        private int _curSpan;

        public ScanlineU8()
        {
            _minX = 0;
            _maxLen = 0;
            _lastX = LastXReset;
            _covers = null;
            _spans = null;
            _curSpan = 0;
        }

        public void Reset(int minX, int maxX)
        {
            uint maxLen = unchecked((uint)(maxX - minX + 2));
            if (maxLen > (uint)_maxLen)
            {
                _covers = new byte[maxLen];
                _spans = new Span[maxLen];
                _maxLen = (int)maxLen;
            }
            _lastX = LastXReset;
            _minX = minX;
            _curSpan = 0;
        }

        public void AddCell(int x, uint cover)
        {
            unchecked
            {
                x -= _minX;
                _covers[x] = (byte)cover;
                if (x == _lastX + 1)
                {
                    _spans[_curSpan].Len++;
                }
                else
                {
                    _curSpan++;
                    _spans[_curSpan].X = (short)(x + _minX);
                    _spans[_curSpan].Len = 1;
                    _spans[_curSpan].CoversOffset = x;
                }
                _lastX = x;
            }
        }

        public void AddCells(int x, uint len, byte[] covers, int coversOffset)
        {
            unchecked
            {
                x -= _minX;
                Buffer.BlockCopy(covers, coversOffset, _covers, x, (int)len);
                if (x == _lastX + 1)
                {
                    _spans[_curSpan].Len += (short)len;
                }
                else
                {
                    _curSpan++;
                    _spans[_curSpan].X = (short)(x + _minX);
                    _spans[_curSpan].Len = (short)len;
                    _spans[_curSpan].CoversOffset = x;
                }
                _lastX = x + (int)len - 1;
            }
        }

        public void AddSpan(int x, uint len, uint cover)
        {
            unchecked
            {
                x -= _minX;
                byte c = (byte)cover;
                int end = x + (int)len;
                for (int i = x; i < end; i++)
                {
                    _covers[i] = c;
                }
                if (x == _lastX + 1)
                {
                    _spans[_curSpan].Len += (short)len;
                }
                else
                {
                    _curSpan++;
                    _spans[_curSpan].X = (short)(x + _minX);
                    _spans[_curSpan].Len = (short)len;
                    _spans[_curSpan].CoversOffset = x;
                }
                _lastX = x + (int)len - 1;
            }
        }

        public void Finalize(int y)
        {
            _y = y;
        }

        public void ResetSpans()
        {
            _lastX = LastXReset;
            _curSpan = 0;
        }

        public int Y
        {
            get { return _y; }
        }

        public uint NumSpans
        {
            get { return (uint)_curSpan; }
        }

        /// <summary>The cover bytes the spans point into.</summary>
        public byte[] Covers
        {
            get { return _covers; }
        }

        /// <summary>The span table; the spans of the scanline are at indexes 1..NumSpans.</summary>
        public Span[] Spans
        {
            get { return _spans; }
        }

        /// <summary>Index of the first span (AGG's begin()).</summary>
        public int Begin
        {
            get { return 1; }
        }
    }

    /// <summary>The renderer protocol used by render_scanlines (prepare / render).</summary>
    public interface IScanlineRenderer
    {
        void Prepare(uint maxSpanLen);
        void Render(ScanlineU8 sl);
    }

    public static class AggRenderScanlines
    {
        /// <summary>
        /// render_scanlines: rasterizes into scanlines and hands each one to the renderer.
        /// <paramref name="noSmooth"/> selects aliased (non anti-aliased) coverage.
        /// </summary>
        public static void RenderScanlines(RasterizerScanlineAa ras, ScanlineU8 sl, IScanlineRenderer ren, bool noSmooth)
        {
            if (ras.RewindScanlines())
            {
                sl.Reset(ras.MinX, ras.MaxX);
                ren.Prepare(unchecked((uint)(ras.MaxX - ras.MinX + 2)));
                while (ras.SweepScanline(sl, noSmooth))
                {
                    ren.Render(sl);
                }
            }
        }
    }
}
