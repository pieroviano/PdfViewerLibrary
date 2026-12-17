// Port of: core/fxge/dib/cfx_dibbase.h, cfx_dibbase.cpp, core/fxge/calculate_pitch.h/.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Notes: spans become (array, offset) pairs. Left out: Skia/libyuv/Apple paths, FlipImage (Windows/XFA
// only), SkipToScanline (progressive loading) and RealizeIfNeeded. ClipTo of a 1 bpp bitmap at a
// non-byte-aligned left edge copies bit by bit (PDFium shifts native 32-bit words, which only
// agrees with that on big-endian machines).
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>calculate_pitch.cpp.</summary>
    public static class FxPitch
    {
        public static uint? CalculatePitch8(uint bitsPerComponent, uint components, int widthInPixels)
        {
            if (widthInPixels < 0)
            {
                return null;
            }
            ulong pitch = (ulong)bitsPerComponent * components;
            // FX_SAFE_UINT32: every intermediate product must fit 32 bits.
            if (pitch > uint.MaxValue)
            {
                return null;
            }
            pitch *= (ulong)widthInPixels;
            if (pitch > uint.MaxValue)
            {
                return null;
            }
            pitch = (pitch + 7) / 8;
            if (pitch > uint.MaxValue)
            {
                return null;
            }
            return (uint)pitch;
        }

        public static uint? CalculatePitch32(int bitsPerPixel, int widthInPixels)
        {
            if (bitsPerPixel < 0 || widthInPixels < 0)
            {
                return null;
            }
            ulong pitch = (ulong)bitsPerPixel * (ulong)widthInPixels;
            if (pitch > uint.MaxValue)
            {
                return null;
            }
            pitch = (pitch + 31) / 32;
            pitch *= 4;
            if (pitch > uint.MaxValue)
            {
                return null;
            }
            return (uint)pitch;
        }
    }

    /// <summary>CFX_DIBBase: a device independent bitmap (a source of scanlines).</summary>
    public abstract class DibBase
    {
        public const uint PaletteSize = 256;

        protected uint[] palette = new uint[0];
        private FxDibFormat _format = FxDibFormat.Invalid;
        private int _width;
        private int _height;
        private uint _pitch;

        /// <summary>The whole pixel buffer, or null when the bitmap has no contiguous buffer.</summary>
        public virtual byte[] GetBuffer()
        {
            return null;
        }

        /// <summary>Returns the array holding the given scanline and the scanline's offset in it.</summary>
        public abstract byte[] GetScanline(int line, out int offset);

        public virtual long GetEstimatedImageMemoryBurden()
        {
            return (long)GetRequiredPaletteSize() * 4;
        }

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }
        public uint Pitch { get { return _pitch; } }
        public FxDibFormat Format { get { return _format; } }
        public int Bpp { get { return FxDib.GetBppFromFormat(_format); } }
        public bool IsMaskFormat { get { return FxDib.GetIsMaskFromFormat(_format); } }
        public bool IsAlphaFormat { get { return FxDib.GetIsAlphaFromFormat(_format); } }
        public bool IsOpaqueImage { get { return !IsMaskFormat && !IsAlphaFormat; } }
        public bool HasPalette { get { return palette.Length != 0; } }
        public uint[] GetPalette() { return palette; }

        protected void SetFormat(FxDibFormat format) { _format = format; }
        protected void SetWidth(int width) { _width = width; }
        protected void SetHeight(int height) { _height = height; }
        protected void SetPitch(uint pitch) { _pitch = pitch; }

        public int GetRequiredPaletteSize()
        {
            if (IsMaskFormat)
            {
                return 0;
            }
            switch (Bpp)
            {
                case 1:
                    return 2;
                case 8:
                    return 256;
                default:
                    return 0;
            }
        }

        public uint GetPaletteArgb(int index)
        {
            if (HasPalette)
            {
                return palette[index];
            }
            if (Bpp == 1)
            {
                return index != 0 ? 0xffffffff : 0xff000000;
            }
            return FxDib.ArgbEncode(0xff, (uint)index, (uint)index, (uint)index);
        }

        public void SetPaletteArgb(int index, uint color)
        {
            BuildPalette();
            palette[index] = color;
        }

        public void SetPalette(uint[] srcPalette)
        {
            TakePalette(srcPalette == null ? null : (uint[])srcPalette.Clone());
        }

        public void TakePalette(uint[] srcPalette)
        {
            if (srcPalette == null || srcPalette.Length == 0 || Bpp > 8)
            {
                palette = new uint[0];
                return;
            }
            int palSize = 1 << Bpp;
            uint[] p = new uint[palSize];
            Array.Copy(srcPalette, p, Math.Min(palSize, srcPalette.Length));
            palette = p;
        }

        protected void BuildPalette()
        {
            if (HasPalette)
            {
                return;
            }
            if (Bpp == 1)
            {
                palette = new uint[] { 0xff000000, 0xffffffff };
            }
            else if (Bpp == 8)
            {
                palette = new uint[256];
                for (int i = 0; i < 256; ++i)
                {
                    palette[i] = FxDib.ArgbEncode(0xff, (uint)i, (uint)i, (uint)i);
                }
            }
        }

        protected int FindPalette(uint color)
        {
            if (HasPalette)
            {
                int palsize = 1 << Bpp;
                for (int i = 0; i < palsize; ++i)
                {
                    if (palette[i] == color)
                    {
                        return i;
                    }
                }
                return -1;
            }
            if (Bpp == 1)
            {
                return ((byte)color == 0xff) ? 1 : 0;
            }
            return (byte)color;
        }

        public DibBitmap Realize()
        {
            return ClipToInternal(null);
        }

        public DibBitmap ClipTo(FxRect rect)
        {
            return ClipToInternal(rect);
        }

        protected DibBitmap ClipToInternal(FxRect? clip)
        {
            FxRect rect = new FxRect(0, 0, Width, Height);
            if (clip.HasValue)
            {
                rect.Intersect(clip.Value);
                if (rect.IsEmpty)
                {
                    return null;
                }
            }
            DibBitmap newBitmap = new DibBitmap();
            if (!newBitmap.Create(rect.Width, rect.Height, Format))
            {
                return null;
            }
            newBitmap.SetPalette(GetPalette());
            if (Bpp == 1 && rect.Left % 8 != 0)
            {
                for (int row = rect.Top; row < rect.Bottom; ++row)
                {
                    int so, d;
                    byte[] src = GetScanline(row, out so);
                    byte[] dst = newBitmap.GetScanline(row - rect.Top, out d);
                    for (int x = 0; x < rect.Width; x++)
                    {
                        int sx = rect.Left + x;
                        if ((src[so + sx / 8] & (1 << (7 - sx % 8))) != 0)
                        {
                            dst[d + x / 8] |= (byte)(1 << (7 - x % 8));
                        }
                    }
                }
            }
            else
            {
                uint? copyLen0 = FxPitch.CalculatePitch8((uint)newBitmap.Bpp, 1, newBitmap.Width);
                if (!copyLen0.HasValue)
                {
                    return null;
                }
                int copyLen = (int)Math.Min(Pitch, copyLen0.Value);
                long offset = (long)rect.Left * Bpp / 8;
                if (offset > uint.MaxValue)
                {
                    return null;
                }
                for (int row = rect.Top; row < rect.Bottom; ++row)
                {
                    int so, d;
                    byte[] src = GetScanline(row, out so);
                    byte[] dst = newBitmap.GetScanline(row - rect.Top, out d);
                    Buffer.BlockCopy(src, so + (int)offset, dst, d, copyLen);
                }
            }
            return newBitmap;
        }

        public DibBitmap ConvertTo(FxDibFormat destFormat)
        {
            if (destFormat != FxDibFormat.Bgr && destFormat != FxDibFormat.Rgb8bpp)
            {
                throw new ArgumentException("Unsupported destination format.");
            }
            if (destFormat == Format)
            {
                throw new ArgumentException("The destination format equals the source format.");
            }
            DibBitmap clone = new DibBitmap();
            if (!clone.Create(Width, Height, destFormat))
            {
                return null;
            }
            uint[] pal8 = ConvertBuffer(destFormat, clone.GetBuffer(), 0, (int)clone.Pitch, Width, Height, this);
            if (pal8 != null && pal8.Length != 0)
            {
                clone.TakePalette(pal8);
            }
            return clone;
        }

        public DibBitmap StretchTo(int destWidth, int destHeight, FxDibResampleOptions options, FxRect? clip)
        {
            FxRect clipRect = new FxRect(0, 0, Math.Abs(destWidth), Math.Abs(destHeight));
            if (clip.HasValue)
            {
                clipRect.Intersect(clip.Value);
            }
            if (clipRect.IsEmpty)
            {
                return null;
            }
            if (destWidth == Width && destHeight == Height)
            {
                return ClipTo(clipRect);
            }
            BitmapStorer storer = new BitmapStorer();
            ImageStretcher stretcher = new ImageStretcher(storer, this, destWidth, destHeight, clipRect, options);
            if (stretcher.Start())
            {
                stretcher.Continue();
            }
            return storer.Detach();
        }

        public DibBitmap TransformTo(CfxMatrix mtDest, out int resultLeft, out int resultTop)
        {
            ImageTransformer transformer = new ImageTransformer(this, mtDest, new FxDibResampleOptions(), null);
            transformer.Continue();
            resultLeft = transformer.Result.Left;
            resultTop = transformer.Result.Top;
            return transformer.DetachBitmap();
        }

        public DibBitmap SwapXY(bool xFlip, bool yFlip)
        {
            FxRect destClip = new FxRect(0, 0, Height, Width);
            if (destClip.IsEmpty)
            {
                return null;
            }
            DibBitmap trans = new DibBitmap();
            int resultHeight = destClip.Height;
            int resultWidth = destClip.Width;
            if (!trans.Create(resultWidth, resultHeight, Format))
            {
                return null;
            }
            trans.SetPalette(GetPalette());
            int destPitch = (int)trans.Pitch;
            byte[] destBuf = trans.GetBuffer();
            int destLastRowOffset = destPitch * (resultHeight - 1);
            int rowStart = xFlip ? Height - destClip.Right : destClip.Left;
            int rowEnd = xFlip ? Height - destClip.Left : destClip.Right;
            int colStart = yFlip ? Width - destClip.Bottom : destClip.Top;
            int colEnd = yFlip ? Width - destClip.Top : destClip.Bottom;
            int destBase = 0;
            if (Bpp == 1)
            {
                for (int i = 0; i < resultHeight * destPitch; i++)
                {
                    destBuf[i] = 0xff;
                }
                if (yFlip)
                {
                    destBase = destLastRowOffset;
                }
                int destStep1 = yFlip ? -destPitch : destPitch;
                for (int row = rowStart; row < rowEnd; ++row)
                {
                    int so;
                    byte[] src = GetScanline(row, out so);
                    int destCol = (xFlip ? destClip.Right - (row - rowStart) - 1 : row) - destClip.Left;
                    int dp = destBase;
                    for (int col = colStart; col < colEnd; ++col)
                    {
                        if ((src[so + col / 8] & (1 << (7 - col % 8))) == 0)
                        {
                            destBuf[dp + destCol / 8] &= (byte)~(1 << (7 - destCol % 8));
                        }
                        dp += destStep1;
                    }
                }
                return trans;
            }

            int bytesPerPixel = Bpp / 8;
            int destStep = yFlip ? -destPitch : destPitch;
            if (bytesPerPixel == 3)
            {
                destStep -= 2;
            }
            if (yFlip)
            {
                destBase = destLastRowOffset;
            }
            for (int row = rowStart; row < rowEnd; ++row)
            {
                int destCol = (xFlip ? destClip.Right - (row - rowStart) - 1 : row) - destClip.Left;
                int dp = destBase + destCol * bytesPerPixel;
                int so;
                byte[] src = GetScanline(row, out so);
                int sp = so + colStart * bytesPerPixel;
                for (int col = colStart; col < colEnd; ++col)
                {
                    if (bytesPerPixel == 3)
                    {
                        destBuf[dp] = src[sp];
                        destBuf[dp + 1] = src[sp + 1];
                        destBuf[dp + 2] = src[sp + 2];
                        dp += 2 + destStep;
                    }
                    else
                    {
                        for (int k = 0; k < bytesPerPixel; k++)
                        {
                            destBuf[dp + k] = src[sp + k];
                        }
                        dp += destStep;
                    }
                    sp += bytesPerPixel;
                }
            }
            return trans;
        }

        public DibBitmap CloneAlphaMask()
        {
            if (Format != FxDibFormat.Bgra)
            {
                throw new InvalidOperationException("Only BGRA bitmaps have an alpha channel.");
            }
            DibBitmap mask = new DibBitmap();
            if (!mask.Create(Width, Height, FxDibFormat.Mask8bpp))
            {
                return null;
            }
            for (int row = 0; row < Height; ++row)
            {
                int so, d;
                byte[] src = GetScanline(row, out so);
                byte[] dst = mask.GetScanline(row, out d);
                for (int col = 0; col < Width; ++col)
                {
                    dst[d + col] = src[so + col * 4 + 3];
                }
            }
            return mask;
        }

        /// <summary>CFX_DIBBase::GetOverlapRect.</summary>
        public bool GetOverlapRect(ref int destLeft, ref int destTop, ref int width, ref int height, int srcWidth,
                                   int srcHeight, ref int srcLeft, ref int srcTop, FxRect? clipRect)
        {
            if (width == 0 || height == 0)
            {
                return false;
            }
            if (destLeft > Width || destTop > Height)
            {
                return false;
            }
            long safeSrcWidth = (long)srcLeft + width;
            if (!FitsInt(safeSrcWidth))
            {
                return false;
            }
            long safeSrcHeight = (long)srcTop + height;
            if (!FitsInt(safeSrcHeight))
            {
                return false;
            }
            FxRect srcRect = new FxRect(srcLeft, srcTop, (int)safeSrcWidth, (int)safeSrcHeight);
            FxRect srcBound = new FxRect(0, 0, srcWidth, srcHeight);
            srcRect.Intersect(srcBound);

            long xOffset = (long)destLeft - srcLeft;
            if (!FitsInt(xOffset))
            {
                return false;
            }
            long yOffset = (long)destTop - srcTop;
            if (!FitsInt(yOffset))
            {
                return false;
            }
            long dl = xOffset + srcRect.Left;
            long dt = yOffset + srcRect.Top;
            long dr = xOffset + srcRect.Right;
            long db = yOffset + srcRect.Bottom;
            if (!FitsInt(dl) || !FitsInt(dt) || !FitsInt(dr) || !FitsInt(db))
            {
                return false;
            }
            FxRect destRect = new FxRect((int)dl, (int)dt, (int)dr, (int)db);
            FxRect destBound = new FxRect(0, 0, Width, Height);
            destRect.Intersect(destBound);
            if (clipRect.HasValue)
            {
                destRect.Intersect(clipRect.Value);
            }
            destLeft = destRect.Left;
            destTop = destRect.Top;

            long newSrcLeft = (long)destLeft - xOffset;
            if (!FitsInt(newSrcLeft))
            {
                return false;
            }
            srcLeft = (int)newSrcLeft;
            long newSrcTop = (long)destTop - yOffset;
            if (!FitsInt(newSrcTop))
            {
                return false;
            }
            srcTop = (int)newSrcTop;
            if (destRect.IsEmpty)
            {
                return false;
            }
            width = destRect.Width;
            height = destRect.Height;
            return true;
        }

        private static bool FitsInt(long v)
        {
            return v >= int.MinValue && v <= int.MaxValue;
        }

        // ------------------------------------------------------------------ ConvertBuffer

        /// <summary>CFX_DIBBase::ConvertBuffer. Returns a palette for 8bppRgb results, else null.</summary>
        internal static uint[] ConvertBuffer(FxDibFormat destFormat, byte[] dest, int destOff, int destPitch, int width,
                                             int height, DibBase src)
        {
            switch (destFormat)
            {
                case FxDibFormat.Invalid:
                case FxDibFormat.Rgb1bpp:
                case FxDibFormat.Mask1bpp:
                    throw new InvalidOperationException("Unsupported destination format.");
                case FxDibFormat.Mask8bpp:
                    ConvertBuffer8bppMask(dest, destOff, destPitch, width, height, src);
                    return null;
                case FxDibFormat.Rgb8bpp:
                    {
                        int srcBpp = src.Bpp;
                        if (srcBpp != 1 && srcBpp != 8)
                        {
                            throw new InvalidOperationException("Unsupported source bpp.");
                        }
                        if (src.HasPalette)
                        {
                            ConvertBufferIndexCopy(dest, destOff, destPitch, width, height, src);
                            uint[] pal = new uint[src.GetRequiredPaletteSize()];
                            Array.Copy(src.GetPalette(), pal, pal.Length);
                            return pal;
                        }
                        ConvertBuffer8bppMask(dest, destOff, destPitch, width, height, src);
                        return null;
                    }
                case FxDibFormat.Bgr:
                    ConvertBufferRgb(destFormat, dest, destOff, destPitch, width, height, src);
                    return null;
                case FxDibFormat.Bgra:
                case FxDibFormat.Bgrx:
                    ConvertBufferArgb(destFormat, dest, destOff, destPitch, width, height, src);
                    return null;
            }
            return null;
        }

        private static bool SrcBit(byte[] s, int so, int col)
        {
            return (s[so + col / 8] & (1 << (7 - col % 8))) != 0;
        }

        private static void ConvertBuffer8bppMask(byte[] dest, int destOff, int destPitch, int width, int height, DibBase src)
        {
            switch (src.Bpp)
            {
                case 1:
                    if (src.HasPalette)
                    {
                        throw new InvalidOperationException("A 1 bpp source with a palette is not supported here.");
                    }
                    for (int row = 0; row < height; ++row)
                    {
                        int d = destOff + row * destPitch;
                        int so;
                        byte[] s = src.GetScanline(row, out so);
                        for (int col = 0; col < width; ++col)
                        {
                            dest[d + col] = SrcBit(s, so, col) ? (byte)0xff : (byte)0x00;
                        }
                    }
                    break;
                case 8:
                    if (src.HasPalette)
                    {
                        uint[] pal = src.GetPalette();
                        if (pal.Length != 256)
                        {
                            throw new InvalidOperationException("Palette must have 256 entries.");
                        }
                        byte[] gray = new byte[256];
                        for (int i = 0; i < 256; i++)
                        {
                            gray[i] = (byte)FxDib.Rgb2Gray(FxDib.ArgbR(pal[i]), FxDib.ArgbG(pal[i]), FxDib.ArgbB(pal[i]));
                        }
                        for (int row = 0; row < height; ++row)
                        {
                            int d = destOff + row * destPitch;
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            for (int col = 0; col < width; ++col)
                            {
                                dest[d + col] = gray[s[so + col]];
                            }
                        }
                    }
                    else
                    {
                        for (int row = 0; row < height; ++row)
                        {
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            Buffer.BlockCopy(s, so, dest, destOff + row * destPitch, width);
                        }
                    }
                    break;
                case 24:
                case 32:
                    {
                        int bpp = src.Bpp / 8;
                        for (int row = 0; row < height; ++row)
                        {
                            int d = destOff + row * destPitch;
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            for (int col = 0; col < width; ++col)
                            {
                                int p = so + col * bpp;
                                dest[d + col] = (byte)FxDib.Rgb2Gray(s[p + 2], s[p + 1], s[p]);
                            }
                        }
                        break;
                    }
                default:
                    throw new InvalidOperationException("Unsupported source bpp.");
            }
        }

        private static void ConvertBufferIndexCopy(byte[] dest, int destOff, int destPitch, int width, int height, DibBase src)
        {
            if (src.Bpp == 1)
            {
                for (int row = 0; row < height; ++row)
                {
                    int d = destOff + row * destPitch;
                    int so;
                    byte[] s = src.GetScanline(row, out so);
                    for (int col = 0; col < width; ++col)
                    {
                        dest[d + col] = SrcBit(s, so, col) ? (byte)0 : (byte)255;
                    }
                }
            }
            else
            {
                for (int row = 0; row < height; ++row)
                {
                    int so;
                    byte[] s = src.GetScanline(row, out so);
                    Buffer.BlockCopy(s, so, dest, destOff + row * destPitch, width);
                }
            }
        }

        private static void ConvertBuffer8bppToRgb(FxDibFormat destFormat, byte[] dest, int destOff, int destPitch,
                                                   int width, int height, DibBase src)
        {
            int comps = FxDib.GetCompsFromFormat(destFormat);
            byte[] pb = null, pg = null, pr = null;
            if (src.HasPalette)
            {
                uint[] pal = src.GetPalette();
                if (pal.Length != 256)
                {
                    throw new InvalidOperationException("Palette must have 256 entries.");
                }
                pb = new byte[256];
                pg = new byte[256];
                pr = new byte[256];
                for (int i = 0; i < 256; i++)
                {
                    pb[i] = FxDib.ArgbB(pal[i]);
                    pg[i] = FxDib.ArgbG(pal[i]);
                    pr[i] = FxDib.ArgbR(pal[i]);
                }
            }
            for (int row = 0; row < height; ++row)
            {
                int d = destOff + row * destPitch;
                int so;
                byte[] s = src.GetScanline(row, out so);
                for (int col = 0; col < width; ++col, d += comps)
                {
                    byte v = s[so + col];
                    // Opaque BGRA destinations keep their alpha byte.
                    if (pb != null)
                    {
                        dest[d] = pb[v];
                        dest[d + 1] = pg[v];
                        dest[d + 2] = pr[v];
                    }
                    else
                    {
                        dest[d] = v;
                        dest[d + 1] = v;
                        dest[d + 2] = v;
                    }
                }
            }
        }

        private static void ConvertBufferRgb(FxDibFormat destFormat, byte[] dest, int destOff, int destPitch, int width,
                                             int height, DibBase src)
        {
            switch (src.Bpp)
            {
                case 1:
                    if (src.HasPalette)
                    {
                        uint[] pal = src.GetPalette();
                        for (int row = 0; row < height; ++row)
                        {
                            int d = destOff + row * destPitch;
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            for (int col = 0; col < width; ++col, d += 3)
                            {
                                uint c = pal[SrcBit(s, so, col) ? 1 : 0];
                                dest[d] = FxDib.ArgbB(c);
                                dest[d + 1] = FxDib.ArgbG(c);
                                dest[d + 2] = FxDib.ArgbR(c);
                            }
                        }
                    }
                    else
                    {
                        for (int row = 0; row < height; ++row)
                        {
                            int d = destOff + row * destPitch;
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            for (int col = 0; col < width; ++col, d += 3)
                            {
                                byte v = SrcBit(s, so, col) ? (byte)0xff : (byte)0x00;
                                dest[d] = v;
                                dest[d + 1] = v;
                                dest[d + 2] = v;
                            }
                        }
                    }
                    break;
                case 8:
                    ConvertBuffer8bppToRgb(destFormat, dest, destOff, destPitch, width, height, src);
                    break;
                case 24:
                    for (int row = 0; row < height; ++row)
                    {
                        int so;
                        byte[] s = src.GetScanline(row, out so);
                        Buffer.BlockCopy(s, so, dest, destOff + row * destPitch, width * 3);
                    }
                    break;
                case 32:
                    for (int row = 0; row < height; ++row)
                    {
                        int d = destOff + row * destPitch;
                        int so;
                        byte[] s = src.GetScanline(row, out so);
                        for (int col = 0; col < width; ++col, d += 3, so += 4)
                        {
                            dest[d] = s[so];
                            dest[d + 1] = s[so + 1];
                            dest[d + 2] = s[so + 2];
                        }
                    }
                    break;
                default:
                    throw new InvalidOperationException("Unsupported source bpp.");
            }
        }

        private static void ConvertBufferArgb(FxDibFormat destFormat, byte[] dest, int destOff, int destPitch, int width,
                                              int height, DibBase src)
        {
            switch (src.Bpp)
            {
                case 8:
                    ConvertBuffer8bppToRgb(destFormat, dest, destOff, destPitch, width, height, src);
                    break;
                case 24:
                case 32:
                    {
                        int bpp = src.Bpp / 8;
                        for (int row = 0; row < height; ++row)
                        {
                            int d = destOff + row * destPitch;
                            int so;
                            byte[] s = src.GetScanline(row, out so);
                            for (int col = 0; col < width; ++col, d += 4, so += bpp)
                            {
                                dest[d] = s[so];
                                dest[d + 1] = s[so + 1];
                                dest[d + 2] = s[so + 2];
                            }
                        }
                        break;
                    }
                default:
                    throw new InvalidOperationException("Unsupported source bpp.");
            }
        }
    }
}
