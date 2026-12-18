// Original code written for the PdfViewerLibrary.Engine port; not derived from a PDFium file.
// Project: PdfViewerLibrary.Engine. Companion to the AGG 2.3 port of PDFium (commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2).
// Licensed under the same terms as the AGG port (see the other files of this folder).
using System;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>
    /// A simple solid-colour renderer over a BGRA (B, G, R, A byte order, straight alpha)
    /// buffer. It composites the colour "over" the destination, weighted by the coverage of
    /// each span, and clips to the buffer. It is a convenience for tests and simple
    /// consumers; PDFium's own compositing (CFX_AggRenderer) is part of the device driver.
    /// </summary>
    public class BgraSolidRenderer : IScanlineRenderer
    {
        private readonly byte[] _buffer;
        private readonly int _width;
        private readonly int _height;
        private readonly int _stride;
        private byte _r, _g, _b, _a;

        public BgraSolidRenderer(byte[] buffer, int width, int height, int stride)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException("buffer");
            }
            if (width < 0 || height < 0 || stride < width * 4 ||
                (long)stride * height > buffer.Length)
            {
                throw new ArgumentException("The buffer is too small for the given size and stride.");
            }
            _buffer = buffer;
            _width = width;
            _height = height;
            _stride = stride;
            _a = 255;
        }

        public BgraSolidRenderer(byte[] buffer, int width, int height)
            : this(buffer, width, height, width * 4)
        {
        }

        public int Width
        {
            get { return _width; }
        }

        public int Height
        {
            get { return _height; }
        }

        public void SetColor(byte r, byte g, byte b, byte a)
        {
            _r = r;
            _g = g;
            _b = b;
            _a = a;
        }

        /// <summary>Fills the whole buffer with a colour (no blending).</summary>
        public void Clear(byte r, byte g, byte b, byte a)
        {
            for (int y = 0; y < _height; y++)
            {
                int p = y * _stride;
                for (int x = 0; x < _width; x++, p += 4)
                {
                    _buffer[p] = b;
                    _buffer[p + 1] = g;
                    _buffer[p + 2] = r;
                    _buffer[p + 3] = a;
                }
            }
        }

        public void Prepare(uint maxSpanLen)
        {
        }

        public void Render(ScanlineU8 sl)
        {
            int y = sl.Y;
            if (y < 0 || y >= _height)
            {
                return;
            }
            uint numSpans = sl.NumSpans;
            int span = sl.Begin;
            for (uint n = 0; n < numSpans; n++, span++)
            {
                ScanlineU8.Span s = sl.Spans[span];
                int x = s.X;
                if (s.Len > 0)
                {
                    for (int i = 0; i < s.Len; i++)
                    {
                        BlendPixel(x + i, y, sl.Covers[s.CoversOffset + i]);
                    }
                }
                else
                {
                    int len = -s.Len;
                    byte cover = sl.Covers[s.CoversOffset];
                    for (int i = 0; i < len; i++)
                    {
                        BlendPixel(x + i, y, cover);
                    }
                }
            }
        }

        private void BlendPixel(int x, int y, byte cover)
        {
            if (x < 0 || x >= _width)
            {
                return;
            }
            int sa = (_a * cover + 127) / 255;
            if (sa == 0)
            {
                return;
            }
            int p = y * _stride + x * 4;
            int da = _buffer[p + 3];
            if (sa == 255 || da == 0)
            {
                _buffer[p] = _b;
                _buffer[p + 1] = _g;
                _buffer[p + 2] = _r;
                _buffer[p + 3] = (byte)sa;
                return;
            }
            // Straight-alpha "over".
            int dstWeight = (da * (255 - sa) + 127) / 255;
            int outA = sa + dstWeight;
            _buffer[p] = (byte)((_b * sa + _buffer[p] * dstWeight + outA / 2) / outA);
            _buffer[p + 1] = (byte)((_g * sa + _buffer[p + 1] * dstWeight + outA / 2) / outA);
            _buffer[p + 2] = (byte)((_r * sa + _buffer[p + 2] * dstWeight + outA / 2) / outA);
            _buffer[p + 3] = (byte)outA;
        }
    }
}
