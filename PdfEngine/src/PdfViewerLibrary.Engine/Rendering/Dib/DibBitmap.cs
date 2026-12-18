// Port of: core/fxge/dib/cfx_dibitmap.h, cfx_dibitmap.cpp (scalar parts of cfx_dibitmap_hwy.cpp)
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Notes: the buffer is a byte[] owned by the bitmap (or supplied by the caller with Create(..., buffer, pitch));
// Skia-only members (premultiplication, GetPixelForTesting) are left out.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>CFX_DIBitmap.</summary>
    public sealed class DibBitmap : DibBase
    {
        private byte[] _buffer;

        public bool Create(int width, int height, FxDibFormat format)
        {
            return Create(width, height, format, null, 0);
        }

        /// <summary>Creates the bitmap; with a caller supplied buffer the pitch must be given.</summary>
        public bool Create(int width, int height, FxDibFormat format, byte[] buffer, uint pitch)
        {
            _buffer = null;
            SetFormat(format);
            SetWidth(0);
            SetHeight(0);
            SetPitch(0);

            uint outPitch;
            long size;
            if (!CalculatePitchAndSize(width, height, format, pitch, out outPitch, out size))
            {
                return false;
            }
            if (buffer != null)
            {
                if (buffer.Length < size)
                {
                    return false;
                }
                _buffer = buffer;
            }
            else
            {
                if (size == 0 || size + 4 > int.MaxValue)
                {
                    return false;
                }
                try
                {
                    _buffer = new byte[size + 4];
                }
                catch (OutOfMemoryException)
                {
                    return false;
                }
            }
            SetWidth(width);
            SetHeight(height);
            SetPitch(outPitch);
            return true;
        }

        public bool Copy(DibBase source)
        {
            if (_buffer != null)
            {
                return false;
            }
            if (!Create(source.Width, source.Height, source.Format))
            {
                return false;
            }
            SetPalette(source.GetPalette());
            for (int row = 0; row < source.Height; row++)
            {
                int so, d;
                byte[] s = source.GetScanline(row, out so);
                byte[] dst = GetScanline(row, out d);
                Buffer.BlockCopy(s, so, dst, d, (int)Math.Min(Pitch, source.Pitch));
            }
            return true;
        }

        /// <summary>The pixel buffer (Height * Pitch bytes are in use), or null before Create.</summary>
        public override byte[] GetBuffer()
        {
            return _buffer;
        }

        public override byte[] GetScanline(int line, out int offset)
        {
            offset = line * (int)Pitch;
            return _buffer;
        }

        public override long GetEstimatedImageMemoryBurden()
        {
            long result = base.GetEstimatedImageMemoryBurden();
            if (_buffer != null)
            {
                result += (long)Height * Pitch;
            }
            return result;
        }

        public void Clear(uint color)
        {
            if (_buffer == null)
            {
                return;
            }
            int total = Height * (int)Pitch;
            switch (Format)
            {
                case FxDibFormat.Invalid:
                    break;
                case FxDibFormat.Mask1bpp:
                    Fill(_buffer, 0, total, (color & 0xff000000) != 0 ? (byte)0xff : (byte)0);
                    break;
                case FxDibFormat.Rgb1bpp:
                    Fill(_buffer, 0, total, FindPalette(color) != 0 ? (byte)0xff : (byte)0);
                    break;
                case FxDibFormat.Mask8bpp:
                    Fill(_buffer, 0, total, (byte)(color >> 24));
                    break;
                case FxDibFormat.Rgb8bpp:
                    Fill(_buffer, 0, total, (byte)FindPalette(color));
                    break;
                case FxDibFormat.Bgr:
                    {
                        byte b = FxDib.ArgbB(color), g = FxDib.ArgbG(color), r = FxDib.ArgbR(color);
                        if (r == g && g == b)
                        {
                            Fill(_buffer, 0, total, r);
                        }
                        else
                        {
                            for (int row = 0; row < Height; row++)
                            {
                                int p = row * (int)Pitch;
                                for (int col = 0; col < Width; col++, p += 3)
                                {
                                    _buffer[p] = b;
                                    _buffer[p + 1] = g;
                                    _buffer[p + 2] = r;
                                }
                            }
                        }
                        break;
                    }
                case FxDibFormat.Bgrx:
                case FxDibFormat.Bgra:
                    {
                        // First row pixel by pixel, the other rows are copies of it.
                        int p0 = 0;
                        for (int col = 0; col < Width; col++, p0 += 4)
                        {
                            FxDib.SetDib(_buffer, p0, color);
                        }
                        int pitch = (int)Pitch;
                        for (int row = 1; row < Height; row++)
                        {
                            Buffer.BlockCopy(_buffer, 0, _buffer, row * pitch, Width * 4);
                        }
                    }
                    break;
            }
        }

        /// <summary>Sets the pixels of <paramref name="region"/> to zero (any format with whole bytes per pixel).</summary>
        public void ClearRegion(FxRect region)
        {
            if (_buffer == null || Bpp < 8)
            {
                return;
            }
            region.Intersect(new FxRect(0, 0, Width, Height));
            if (region.IsEmpty)
            {
                return;
            }
            int bytesPerPixel = Bpp / 8;
            for (int row = region.Top; row < region.Bottom; row++)
            {
                Array.Clear(_buffer, row * (int)Pitch + region.Left * bytesPerPixel, region.Width * bytesPerPixel);
            }
        }

        private static void Fill(byte[] a, int start, int count, byte v)
        {
            if (count <= 0)
            {
                return;
            }
            int filled = Math.Min(count, 16);
            for (int i = 0; i < filled; i++)
            {
                a[start + i] = v;
            }
            while (filled < count)
            {
                int n = Math.Min(filled, count - filled);
                Buffer.BlockCopy(a, start, a, start + filled, n);
                filled += n;
            }
        }

        public bool TransferBitmap(int width, int height, DibBase source, int srcLeft, int srcTop)
        {
            if (_buffer == null)
            {
                return false;
            }
            int destLeft = 0;
            int destTop = 0;
            if (!GetOverlapRect(ref destLeft, ref destTop, ref width, ref height, source.Width, source.Height,
                                ref srcLeft, ref srcTop, null))
            {
                return true;
            }
            FxDibFormat destFormat = Format;
            FxDibFormat srcFormat = source.Format;
            if (destFormat != srcFormat)
            {
                if (srcLeft != 0 || srcTop != 0)
                {
                    throw new InvalidOperationException("Unequal formats require a zero source offset.");
                }
                return TransferWithUnequalFormats(destFormat, destLeft, destTop, width, height, source);
            }
            if (Bpp != 1)
            {
                int bytesPerPixel = Bpp / 8;
                int destRowOffset = destLeft * bytesPerPixel;
                int srcRowOffset = srcLeft * bytesPerPixel;
                int bytesToCopy = width * bytesPerPixel;
                for (int row = 0; row < height; ++row)
                {
                    int d, so;
                    byte[] dst = GetScanline(destTop + row, out d);
                    byte[] src = source.GetScanline(srcTop + row, out so);
                    Buffer.BlockCopy(src, so + srcRowOffset, dst, d + destRowOffset, bytesToCopy);
                }
                return true;
            }
            for (int row = 0; row < height; ++row)
            {
                int d, so;
                byte[] dst = GetScanline(destTop + row, out d);
                byte[] src = source.GetScanline(srcTop + row, out so);
                for (int col = 0; col < width; ++col)
                {
                    int srcIdx = srcLeft + col;
                    int destIdx = destLeft + col;
                    if ((src[so + srcIdx / 8] & (1 << (7 - srcIdx % 8))) != 0)
                    {
                        dst[d + destIdx / 8] |= (byte)(1 << (7 - destIdx % 8));
                    }
                    else
                    {
                        dst[d + destIdx / 8] &= (byte)~(1 << (7 - destIdx % 8));
                    }
                }
            }
            return true;
        }

        private bool TransferWithUnequalFormats(FxDibFormat destFormat, int destLeft, int destTop, int width, int height,
                                                DibBase source)
        {
            if (HasPalette)
            {
                return false;
            }
            if (Bpp == 8)
            {
                destFormat = FxDibFormat.Mask8bpp;
            }
            long offset = (long)destLeft * Bpp / 8;
            if (offset > uint.MaxValue)
            {
                return false;
            }
            uint[] destPalette = ConvertBuffer(destFormat, _buffer, destTop * (int)Pitch + (int)offset, (int)Pitch, width,
                                               height, source);
            if (destPalette != null && destPalette.Length != 0)
            {
                throw new InvalidOperationException("Unexpected palette.");
            }
            return true;
        }

        public void SetRedFromAlpha()
        {
            RequireBgra();
            for (int row = 0; row < Height; row++)
            {
                int p = row * (int)Pitch;
                for (int col = 0; col < Width; col++, p += 4)
                {
                    _buffer[p + 2] = _buffer[p + 3];
                }
            }
        }

        public void SetUniformOpaqueAlpha()
        {
            RequireBgra();
            for (int row = 0; row < Height; row++)
            {
                int p = row * (int)Pitch;
                for (int col = 0; col < Width; col++, p += 4)
                {
                    _buffer[p + 3] = 0xff;
                }
            }
        }

        private void RequireBgra()
        {
            if (Format != FxDibFormat.Bgra || _buffer == null)
            {
                throw new InvalidOperationException("A BGRA bitmap with a buffer is required.");
            }
        }

        public bool MultiplyAlphaMask(DibBitmap mask)
        {
            return MultiplyAlphaMask(mask, new FxRect(0, 0, Width, Height));
        }

        /// <summary>As <see cref="MultiplyAlphaMask(DibBitmap)"/> for the pixels of <paramref name="region"/> only.</summary>
        public bool MultiplyAlphaMask(DibBitmap mask, FxRect region)
        {
            if (Width != mask.Width || Height != mask.Height || mask.Format != FxDibFormat.Mask8bpp || _buffer == null)
            {
                throw new ArgumentException("The mask must be an 8 bpp mask of the same size.");
            }
            region.Intersect(new FxRect(0, 0, Width, Height));
            if (Format == FxDibFormat.Bgrx)
            {
                if (!ConvertFormat(FxDibFormat.Bgra))
                {
                    return false;
                }
                for (int row = region.Top; row < region.Bottom; row++)
                {
                    int d, m;
                    byte[] dest = GetScanline(row, out d);
                    byte[] ms = mask.GetScanline(row, out m);
                    for (int col = region.Left; col < region.Right; col++)
                    {
                        dest[d + col * 4 + 3] = ms[m + col];
                    }
                }
                return true;
            }
            if (Format != FxDibFormat.Bgra)
            {
                throw new InvalidOperationException("A BGRA or BGRx bitmap is required.");
            }
            for (int row = region.Top; row < region.Bottom; row++)
            {
                int d, m;
                byte[] dest = GetScanline(row, out d);
                byte[] ms = mask.GetScanline(row, out m);
                for (int col = region.Left; col < region.Right; col++)
                {
                    int a = d + col * 4 + 3;
                    dest[a] = (byte)(dest[a] * ms[m + col] / 255);
                }
            }
            return true;
        }

        public bool MultiplyAlpha(float alpha)
        {
            return MultiplyAlpha(alpha, new FxRect(0, 0, Width, Height));
        }

        /// <summary>As <see cref="MultiplyAlpha(float)"/> for the pixels of <paramref name="region"/> only.</summary>
        public bool MultiplyAlpha(float alpha, FxRect region)
        {
            if (!(alpha >= 0.0f && alpha <= 1.0f) || IsMaskFormat)
            {
                throw new ArgumentException("Alpha must be in [0, 1] and the bitmap must not be a mask.");
            }
            if (alpha == 1.0f)
            {
                return true;
            }
            if (_buffer == null)
            {
                return false;
            }
            if (!ConvertFormat(FxDibFormat.Bgra))
            {
                return false;
            }
            byte bitmapAlpha = (byte)(alpha * 255.0f);
            region.Intersect(new FxRect(0, 0, Width, Height));
            for (int row = region.Top; row < region.Bottom; row++)
            {
                int p = row * (int)Pitch + region.Left * 4 + 3;
                for (int col = region.Left; col < region.Right; col++, p += 4)
                {
                    _buffer[p] = (byte)(_buffer[p] * bitmapAlpha / 255);
                }
            }
            return true;
        }

        public void ConvertColorScale(bool isWhiteOnBlack)
        {
            if (_buffer == null || IsMaskFormat)
            {
                return;
            }
            if (Bpp <= 8)
            {
                if (!isWhiteOnBlack && !HasPalette)
                {
                    return;
                }
                BuildPalette();
                int size = 1 << Bpp;
                for (int i = 0; i < size; ++i)
                {
                    int gray = FxDib.Rgb2Gray(FxDib.ArgbR(palette[i]), FxDib.ArgbG(palette[i]), FxDib.ArgbB(palette[i]));
                    if (!isWhiteOnBlack)
                    {
                        gray = 255 - gray;
                    }
                    palette[i] = FxDib.ArgbEncode(0xff, (uint)gray, (uint)gray, (uint)gray);
                }
                return;
            }
            int bpp = Bpp / 8;
            for (int row = 0; row < Height; ++row)
            {
                int p = row * (int)Pitch;
                for (int col = 0; col < Width; ++col, p += bpp)
                {
                    byte gray = (byte)FxDib.Rgb2Gray(_buffer[p + 2], _buffer[p + 1], _buffer[p]);
                    _buffer[p] = gray;
                    _buffer[p + 1] = gray;
                    _buffer[p + 2] = gray;
                }
            }
        }

        internal static bool CalculatePitchAndSize(int width, int height, FxDibFormat format, uint pitch,
                                                  out uint outPitch, out long size)
        {
            outPitch = 0;
            size = 0;
            if (width <= 0 || height <= 0)
            {
                return false;
            }
            int bpp = FxDib.GetBppFromFormat(format);
            if (bpp == 0)
            {
                return false;
            }
            if (pitch == 0)
            {
                uint? pitch32 = FxPitch.CalculatePitch32(bpp, width);
                if (!pitch32.HasValue)
                {
                    return false;
                }
                pitch = pitch32.Value;
            }
            else
            {
                uint? actual = FxPitch.CalculatePitch8((uint)bpp, 1, width);
                if (!actual.HasValue || pitch < actual.Value)
                {
                    return false;
                }
            }
            long s = (long)pitch * height;
            if (s > uint.MaxValue)
            {
                return false;
            }
            outPitch = pitch;
            size = s;
            return true;
        }

        public bool CompositeBitmap(int destLeft, int destTop, int width, int height, DibBase source, int srcLeft,
                                    int srcTop, BlendMode blendType)
        {
            return CompositeBitmap(destLeft, destTop, width, height, source, srcLeft, srcTop, blendType, null, null, false);
        }

        public bool CompositeBitmap(int destLeft, int destTop, int width, int height, DibBase source, int srcLeft,
                                    int srcTop, BlendMode blendType, FxRect? clipRect, DibBitmap clipMask,
                                    bool rgbByteOrder)
        {
            if (source.IsMaskFormat)
            {
                throw new ArgumentException("The source must not be a mask.");
            }
            if (_buffer == null)
            {
                return false;
            }
            if (Bpp < 8)
            {
                return false;
            }
            if (!GetOverlapRect(ref destLeft, ref destTop, ref width, ref height, source.Width, source.Height,
                                ref srcLeft, ref srcTop, clipRect))
            {
                return true;
            }
            FxRect clipBox = new FxRect();
            if (clipMask != null)
            {
                clipBox = clipRect.Value;
            }
            ScanlineCompositor compositor = new ScanlineCompositor();
            if (!compositor.Init(Format, source.Format, source.GetPalette(), 0, blendType, rgbByteOrder))
            {
                return false;
            }
            int destBytesPerPixel = Bpp / 8;
            int srcBytesPerPixel = source.Bpp / 8;
            bool rgb = srcBytesPerPixel > 1;
            if (!rgb && !source.HasPalette)
            {
                return false;
            }
            for (int row = 0; row < height; row++)
            {
                int d, so, co = 0;
                byte[] dest = GetScanline(destTop + row, out d);
                d += destLeft * destBytesPerPixel;
                byte[] src = source.GetScanline(srcTop + row, out so);
                so += srcLeft * srcBytesPerPixel;
                byte[] clip = null;
                if (clipMask != null)
                {
                    clip = clipMask.GetScanline(destTop + row - clipBox.Top, out co);
                    co += destLeft - clipBox.Left;
                }
                if (rgb)
                {
                    compositor.CompositeRgbBitmapLine(dest, d, src, so, width, clip, co);
                }
                else
                {
                    compositor.CompositePalBitmapLine(dest, d, src, so, srcLeft, width, clip, co);
                }
            }
            return true;
        }

        public bool CompositeMask(int destLeft, int destTop, int width, int height, DibBase mask, uint color,
                                  int srcLeft, int srcTop, BlendMode blendType)
        {
            return CompositeMask(destLeft, destTop, width, height, mask, color, srcLeft, srcTop, blendType, null, null, false);
        }

        public bool CompositeMask(int destLeft, int destTop, int width, int height, DibBase mask, uint color,
                                  int srcLeft, int srcTop, BlendMode blendType, FxRect? clipRect, DibBitmap clipMask,
                                  bool rgbByteOrder)
        {
            if (!mask.IsMaskFormat)
            {
                throw new ArgumentException("The source must be a mask.");
            }
            if (_buffer == null)
            {
                return false;
            }
            if (Bpp < 8)
            {
                return false;
            }
            if (!GetOverlapRect(ref destLeft, ref destTop, ref width, ref height, mask.Width, mask.Height,
                                ref srcLeft, ref srcTop, clipRect))
            {
                return true;
            }
            int srcAlpha = FxDib.ArgbA(color);
            if (srcAlpha == 0)
            {
                return true;
            }
            FxRect clipBox = new FxRect();
            if (clipMask != null)
            {
                clipBox = clipRect.Value;
            }
            int srcBpp = mask.Bpp;
            int bytesPerPixel = Bpp / 8;
            ScanlineCompositor compositor = new ScanlineCompositor();
            if (!compositor.Init(Format, mask.Format, null, color, blendType, rgbByteOrder))
            {
                return false;
            }
            for (int row = 0; row < height; row++)
            {
                int d, so, co = 0;
                byte[] dest = GetScanline(destTop + row, out d);
                d += destLeft * bytesPerPixel;
                byte[] src = mask.GetScanline(srcTop + row, out so);
                byte[] clip = null;
                if (clipMask != null)
                {
                    clip = clipMask.GetScanline(destTop + row - clipBox.Top, out co);
                    co += destLeft - clipBox.Left;
                }
                if (srcBpp == 1)
                {
                    compositor.CompositeBitMaskLine(dest, d, src, so, srcLeft, width, clip, co);
                }
                else
                {
                    compositor.CompositeByteMaskLine(dest, d, src, so + srcLeft, width, clip, co);
                }
            }
            return true;
        }

        public void CompositeOneBPPMask(int destLeft, int destTop, int width, int height, DibBase source, int srcLeft,
                                        int srcTop)
        {
            if (Bpp != 1)
            {
                return;
            }
            if (!GetOverlapRect(ref destLeft, ref destTop, ref width, ref height, source.Width, source.Height,
                                ref srcLeft, ref srcTop, null))
            {
                return;
            }
            for (int row = 0; row < height; ++row)
            {
                int d, so;
                byte[] dst = GetScanline(destTop + row, out d);
                byte[] src = source.GetScanline(srcTop + row, out so);
                for (int col = 0; col < width; ++col)
                {
                    int srcIdx = srcLeft + col;
                    int destIdx = destLeft + col;
                    if ((src[so + srcIdx / 8] & (1 << (7 - srcIdx % 8))) != 0)
                    {
                        dst[d + destIdx / 8] |= (byte)(1 << (7 - destIdx % 8));
                    }
                }
            }
        }

        /// <summary>CFX_DIBitmap::CompositeRect: composites a solid colour over a rectangle.</summary>
        public bool CompositeRect(int left, int top, int width, int height, uint color)
        {
            if (_buffer == null)
            {
                return false;
            }
            int srcAlpha = FxDib.ArgbA(color);
            if (srcAlpha == 0)
            {
                return true;
            }
            FxRect rect = new FxRect(left, top, left + width, top + height);
            rect.Intersect(0, 0, Width, Height);
            if (rect.IsEmpty)
            {
                return true;
            }
            width = rect.Width;
            // color_p is the colour in memory (little-endian) order: B, G, R, A.
            byte cb = FxDib.ArgbB(color), cg = FxDib.ArgbG(color), cr = FxDib.ArgbR(color);
            if (Bpp == 8)
            {
                byte gray = IsMaskFormat ? (byte)255 : (byte)FxDib.Rgb2Gray(cr, cg, cb);
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int d;
                    byte[] dest = GetScanline(row, out d);
                    d += rect.Left;
                    for (int i = 0; i < width; i++)
                    {
                        dest[d + i] = srcAlpha == 255 ? gray : (byte)FxDib.AlphaMerge(dest[d + i], gray, srcAlpha);
                    }
                }
                return true;
            }
            if (Bpp == 1)
            {
                int leftShift = rect.Left % 8;
                int rightShift = rect.Right % 8;
                int newWidth = rect.Right / 8 - rect.Left / 8;
                int index = 0;
                if (HasPalette)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        if (palette[i] == color)
                        {
                            index = i;
                        }
                    }
                }
                else
                {
                    index = ((byte)color == 0xff) ? 1 : 0;
                }
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int d;
                    byte[] dest = GetScanline(row, out d);
                    int top0 = d + rect.Left / 8;
                    int topR = d + rect.Right / 8;
                    byte leftFlag = (byte)(dest[top0] & (255 << (8 - leftShift)));
                    byte rightFlag = (byte)(dest[topR] & (255 >> rightShift));
                    if (newWidth != 0)
                    {
                        for (int i = 1; i < newWidth; i++)
                        {
                            dest[top0 + i] = index != 0 ? (byte)255 : (byte)0;
                        }
                        if (index == 0)
                        {
                            dest[top0] &= leftFlag;
                            dest[topR] &= rightFlag;
                        }
                        else
                        {
                            dest[top0] |= (byte)~leftFlag;
                            dest[topR] |= (byte)~rightFlag;
                        }
                    }
                    else
                    {
                        if (index == 0)
                        {
                            dest[top0] &= (byte)(leftFlag | rightFlag);
                        }
                        else
                        {
                            dest[top0] |= (byte)~(leftFlag | rightFlag);
                        }
                    }
                }
                return true;
            }

            int bytesPerPixel = Bpp / 8;
            bool alphaFormat = IsAlphaFormat;
            if (srcAlpha == 255)
            {
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int d;
                    byte[] dest = GetScanline(row, out d);
                    d += rect.Left * bytesPerPixel;
                    for (int col = 0; col < width; col++, d += bytesPerPixel)
                    {
                        dest[d] = cb;
                        dest[d + 1] = cg;
                        dest[d + 2] = cr;
                        if (bytesPerPixel == 4)
                        {
                            dest[d + 3] = (byte)srcAlpha;
                        }
                    }
                }
                return true;
            }
            if (alphaFormat)
            {
                for (int row = rect.Top; row < rect.Bottom; row++)
                {
                    int d;
                    byte[] dest = GetScanline(row, out d);
                    d += rect.Left * 4;
                    for (int col = 0; col < width; col++, d += 4)
                    {
                        byte backAlpha = dest[d + 3];
                        if (backAlpha == 0)
                        {
                            dest[d] = cb;
                            dest[d + 1] = cg;
                            dest[d + 2] = cr;
                            dest[d + 3] = (byte)srcAlpha;
                            continue;
                        }
                        byte destAlpha = (byte)(backAlpha + srcAlpha - backAlpha * srcAlpha / 255);
                        int alphaRatio = srcAlpha * 255 / destAlpha;
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], cb, alphaRatio);
                        dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], cg, alphaRatio);
                        dest[d + 2] = (byte)FxDib.AlphaMerge(dest[d + 2], cr, alphaRatio);
                        dest[d + 3] = destAlpha;
                    }
                }
                return true;
            }
            for (int row = rect.Top; row < rect.Bottom; row++)
            {
                int d;
                byte[] dest = GetScanline(row, out d);
                d += rect.Left * bytesPerPixel;
                for (int col = 0; col < width; col++)
                {
                    for (int comps = 0; comps < bytesPerPixel; comps++)
                    {
                        if (comps == 3)
                        {
                            dest[d++] = 255;
                            continue;
                        }
                        byte c = comps == 0 ? cb : (comps == 1 ? cg : cr);
                        dest[d] = (byte)FxDib.AlphaMerge(dest[d], c, srcAlpha);
                        d++;
                    }
                }
            }
            return true;
        }

        public void Populate8bppMaskFrom1bppSpan(byte[] srcSpan, int srcOffset, uint srcPitch)
        {
            if (Format != FxDibFormat.Mask8bpp)
            {
                throw new InvalidOperationException("An 8 bpp mask is required.");
            }
            int dp = 0;
            for (int i = 0; i < Height; i++)
            {
                for (int n = 0; n < Width; n++)
                {
                    _buffer[dp + n] = (srcSpan[srcOffset + n / 8] & (0x80 >> (n % 8))) != 0 ? (byte)255 : (byte)0;
                }
                dp += (int)Pitch;
                srcOffset += (int)srcPitch;
            }
        }

        public void PopulateFromSpan(byte[] srcSpan, int srcOffset, uint srcPitch)
        {
            int total = Height * (int)Pitch;
            Fill(_buffer, 0, total, 0);
            uint rowBytes = Math.Min(srcPitch, Pitch);
            int dp = 0;
            for (int row = 0; row < Height; row++)
            {
                Buffer.BlockCopy(srcSpan, srcOffset, _buffer, dp, (int)rowBytes);
                dp += (int)Pitch;
                srcOffset += (int)srcPitch;
            }
        }

        public bool ConvertFormat(FxDibFormat destFormat)
        {
            if (destFormat != FxDibFormat.Mask8bpp && destFormat != FxDibFormat.Bgra && destFormat != FxDibFormat.Bgr)
            {
                throw new ArgumentException("Unsupported destination format.");
            }
            if (destFormat == Format)
            {
                return true;
            }
            switch (destFormat)
            {
                case FxDibFormat.Mask8bpp:
                    if (Format == FxDibFormat.Rgb8bpp && !HasPalette)
                    {
                        SetFormat(FxDibFormat.Mask8bpp);
                        return true;
                    }
                    break;
                case FxDibFormat.Bgra:
                    if (Format == FxDibFormat.Bgrx)
                    {
                        SetFormat(FxDibFormat.Bgra);
                        SetUniformOpaqueAlpha();
                        return true;
                    }
                    break;
            }
            uint destPitch;
            long size;
            if (!CalculatePitchAndSize(Width, Height, destFormat, 0, out destPitch, out size))
            {
                return false;
            }
            if (size == 0 || size + 4 > int.MaxValue)
            {
                return false;
            }
            byte[] destBuf = new byte[size + 4];
            if (destFormat == FxDibFormat.Bgra)
            {
                for (int i = 0; i < destBuf.Length; i++)
                {
                    destBuf[i] = 0xff;
                }
            }
            palette = ConvertBuffer(destFormat, destBuf, 0, (int)destPitch, Width, Height, this) ?? new uint[0];
            _buffer = destBuf;
            SetFormat(destFormat);
            SetPitch(destPitch);
            return true;
        }
    }
}
