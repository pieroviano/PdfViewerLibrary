// Port of: core/fxge/dib/cfx_scanlinecompositor.h, cfx_scanlinecompositor.cpp
//   (scalar paths of cfx_scanlinecompositor_hwy.cpp)
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Notes: spans become (array, offset) pairs; a null clip array means "no clip". The RGB-byte-order
// variants of PDFium are the BGR ones with the red/blue byte offsets swapped (they are folded into
// the same routines through the _bi/_ri channel offsets). The Highway SIMD paths and the Skia
// premultiplied-alpha paths are left out; the scalar tails they fall back to are ported.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>CFX_ScanlineCompositor.</summary>
    public class ScanlineCompositor
    {
        private struct RgbI
        {
            public int R, G, B;
        }

        private FxDibFormat _srcFormat;
        private FxDibFormat _destFormat;
        private byte[] _pal8;
        private uint[] _pal32;
        private byte _maskB, _maskG, _maskR, _maskA;
        private byte _maskGray;
        private BlendMode _blendType = BlendMode.Normal;
        private bool _rgbByteOrder;
        // Offsets of the blue and red channels in a destination pixel (BGR order, or RGB byte order).
        private int _bi = 0, _ri = 2;

        public bool Init(FxDibFormat destFormat, FxDibFormat srcFormat, uint[] srcPalette, uint maskColor,
                         BlendMode blendType, bool rgbByteOrder)
        {
            _srcFormat = srcFormat;
            _destFormat = destFormat;
            _blendType = blendType;
            _rgbByteOrder = rgbByteOrder;
            _bi = rgbByteOrder ? 2 : 0;
            _ri = rgbByteOrder ? 0 : 2;
            if (_destFormat == FxDibFormat.Invalid || _destFormat == FxDibFormat.Mask1bpp ||
                _destFormat == FxDibFormat.Rgb1bpp)
            {
                return false;
            }
            if (_rgbByteOrder && (_destFormat == FxDibFormat.Mask8bpp || _destFormat == FxDibFormat.Rgb8bpp))
            {
                return false;
            }
            if (_srcFormat == FxDibFormat.Mask1bpp || _srcFormat == FxDibFormat.Mask8bpp)
            {
                InitSourceMask(maskColor);
                return true;
            }
            if ((_srcFormat == FxDibFormat.Rgb1bpp || _srcFormat == FxDibFormat.Rgb8bpp) &&
                _destFormat != FxDibFormat.Mask8bpp)
            {
                InitSourcePalette(srcPalette);
            }
            return true;
        }

        private void InitSourceMask(uint maskColor)
        {
            if (_destFormat == FxDibFormat.Rgb8bpp)
            {
                _maskGray = (byte)FxDib.Rgb2Gray(FxDib.ArgbR(maskColor), FxDib.ArgbG(maskColor), FxDib.ArgbB(maskColor));
                _maskA = FxDib.ArgbA(maskColor);
            }
            else if (_destFormat == FxDibFormat.Mask8bpp)
            {
                _maskA = FxDib.ArgbA(maskColor);
            }
            else
            {
                _maskB = FxDib.ArgbB(maskColor);
                _maskG = FxDib.ArgbG(maskColor);
                _maskR = FxDib.ArgbR(maskColor);
                _maskA = FxDib.ArgbA(maskColor);
            }
        }

        private void InitSourcePalette(uint[] srcPalette)
        {
            _pal8 = null;
            _pal32 = null;
            bool destBpp8 = _destFormat == FxDibFormat.Rgb8bpp;
            int palCount = 1 << FxDib.GetBppFromFormat(_srcFormat);
            if (srcPalette != null && srcPalette.Length != 0)
            {
                if (destBpp8)
                {
                    _pal8 = new byte[palCount];
                    for (int i = 0; i < palCount; ++i)
                    {
                        uint argb = srcPalette[i];
                        _pal8[i] = (byte)FxDib.Rgb2Gray(FxDib.ArgbR(argb), FxDib.ArgbG(argb), FxDib.ArgbB(argb));
                    }
                    return;
                }
                _pal32 = new uint[palCount];
                Array.Copy(srcPalette, _pal32, palCount);
                return;
            }
            if (destBpp8)
            {
                _pal8 = new byte[palCount];
                if (palCount == 2)
                {
                    _pal8[0] = 0;
                    _pal8[1] = 255;
                }
                else
                {
                    for (int i = 0; i < palCount; ++i)
                    {
                        _pal8[i] = (byte)i;
                    }
                }
                return;
            }
            _pal32 = new uint[palCount];
            if (palCount == 2)
            {
                _pal32[0] = 0xff000000;
                _pal32[1] = 0xffffffff;
            }
            else
            {
                for (int i = 0; i < palCount; ++i)
                {
                    _pal32[i] = FxDib.ArgbEncode(0, (uint)i, (uint)i, (uint)i);
                }
            }
        }

        // ---------------------------------------------------------------- helpers

        private static byte AlphaUnion(int dest, int src)
        {
            return (byte)(dest + src - dest * src / 255);
        }

        private static int Lum(RgbI c)
        {
            return (c.R * 30 + c.G * 59 + c.B * 11) / 100;
        }

        private static RgbI ClipColor(RgbI color)
        {
            int l = Lum(color);
            int n = Math.Min(color.R, Math.Min(color.G, color.B));
            int x = Math.Max(color.R, Math.Max(color.G, color.B));
            if (n < 0)
            {
                color.R = l + ((color.R - l) * l / (l - n));
                color.G = l + ((color.G - l) * l / (l - n));
                color.B = l + ((color.B - l) * l / (l - n));
            }
            if (x > 255)
            {
                color.R = l + ((color.R - l) * (255 - l) / (x - l));
                color.G = l + ((color.G - l) * (255 - l) / (x - l));
                color.B = l + ((color.B - l) * (255 - l) / (x - l));
            }
            return color;
        }

        private static RgbI SetLum(RgbI color, int l)
        {
            int d = l - Lum(color);
            color.R += d;
            color.G += d;
            color.B += d;
            return ClipColor(color);
        }

        private static int Sat(RgbI c)
        {
            return Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
        }

        private static RgbI SetSat(RgbI color, int s)
        {
            int min = Math.Min(color.R, Math.Min(color.G, color.B));
            int max = Math.Max(color.R, Math.Max(color.G, color.B));
            if (min == max)
            {
                return new RgbI();
            }
            color.R = (color.R - min) * s / (max - min);
            color.G = (color.G - min) * s / (max - min);
            color.B = (color.B - min) * s / (max - min);
            return color;
        }

        private static RgbI RgbBlend(BlendMode blendType, RgbI src, RgbI back)
        {
            RgbI result = new RgbI();
            switch (blendType)
            {
                case BlendMode.Hue:
                    result = SetLum(SetSat(src, Sat(back)), Lum(back));
                    break;
                case BlendMode.Saturation:
                    result = SetLum(SetSat(back, Sat(src)), Lum(back));
                    break;
                case BlendMode.Color:
                    result = SetLum(src, Lum(back));
                    break;
                case BlendMode.Luminosity:
                    result = SetLum(back, Lum(src));
                    break;
            }
            return result;
        }

        /// <summary>Public for tests: the non-separable blend of two colours (components 0..255).</summary>
        internal static void NonSeparableBlend(BlendMode mode, int srcR, int srcG, int srcB,
                                               int backR, int backG, int backB, out int r, out int g, out int b)
        {
            RgbI res = RgbBlend(mode, new RgbI { R = srcR, G = srcG, B = srcB }, new RgbI { R = backR, G = backG, B = backB });
            r = res.R;
            g = res.G;
            b = res.B;
        }

        private static bool IsNonSeparableBlendMode(BlendMode mode)
        {
            return mode == BlendMode.Hue || mode == BlendMode.Saturation ||
                   mode == BlendMode.Color || mode == BlendMode.Luminosity;
        }

        private static int GetAlpha(int srcAlpha, byte[] clip, int clipOff, int col)
        {
            return clip != null ? clip[clipOff + col] * srcAlpha / 255 : srcAlpha;
        }

        private static int GetAlphaWithSrc(int srcAlpha, byte[] clip, int clipOff, byte[] src, int srcOff, int col)
        {
            int result = srcAlpha * src[srcOff + col];
            if (clip != null)
            {
                result *= clip[clipOff + col];
                result /= 255;
            }
            return result / 255;
        }

        // Reads the colour of a destination pixel as RGB ints.
        private RgbI DestRgb(byte[] d, int p)
        {
            return new RgbI { R = d[p + _ri], G = d[p + 1], B = d[p + _bi] };
        }

        private static RgbI SrcBgr(byte[] s, int p)
        {
            return new RgbI { B = s[p], G = s[p + 1], R = s[p + 2] };
        }

        private static byte GetGrayWithBlend(int r, int g, int b, byte outputValue, BlendMode blendType)
        {
            byte gray = (byte)FxDib.Rgb2Gray(r, g, b);
            if (IsNonSeparableBlendMode(blendType))
            {
                return blendType == BlendMode.Luminosity ? gray : outputValue;
            }
            if (blendType != BlendMode.Normal)
            {
                return (byte)FxBlend.Blend(blendType, outputValue, gray);
            }
            return gray;
        }

        // ------------------------------------------------------- BGRA source -> 8 bit

        private static void CompositeRowBgra2Mask(byte[] src, int so, byte[] clip, int co, byte[] dest, int d, int width)
        {
            for (int i = 0; i < width; i++, so += 4, d++)
            {
                int c = clip == null ? 255 : clip[co + i];
                byte srcAlpha = (byte)(src[so + 3] * c / 255);
                if (dest[d] == 0)
                {
                    dest[d] = srcAlpha;
                    continue;
                }
                if (srcAlpha == 0)
                {
                    continue;
                }
                dest[d] = AlphaUnion(dest[d], srcAlpha);
            }
        }

        private static void CompositeRow_Rgb2Mask(byte[] dest, int d, int width, byte[] clip, int co)
        {
            if (clip == null)
            {
                for (int i = 0; i < width; i++)
                {
                    dest[d + i] = 0xff;
                }
                return;
            }
            for (int i = 0; i < width; i++)
            {
                dest[d + i] = AlphaUnion(dest[d + i], clip[co + i]);
            }
        }

        private static void CompositeRowBgra2Gray(byte[] src, int so, byte[] clip, int co, byte[] dest, int d,
                                                  int width, BlendMode blendType)
        {
            for (int i = 0; i < width; i++, so += 4, d++)
            {
                int c = clip == null ? 255 : clip[co + i];
                byte srcAlpha = (byte)(src[so + 3] * c / 255);
                if (srcAlpha == 0)
                {
                    continue;
                }
                byte gray = GetGrayWithBlend(src[so + 2], src[so + 1], src[so], dest[d], blendType);
                dest[d] = (byte)FxDib.AlphaMerge(dest[d], gray, srcAlpha);
            }
        }

        private static void CompositeRow_Rgb2Gray(byte[] dest, int d, byte[] src, int so, int srcBpp, int pixelCount,
                                                  BlendMode blendType, byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; ++col)
            {
                byte gray = GetGrayWithBlend(src[so + 2], src[so + 1], src[so], dest[d], blendType);
                if (clip != null && clip[co + col] < 255)
                {
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], gray, clip[co + col]);
                }
                else
                {
                    dest[d] = gray;
                }
                ++d;
                so += srcBpp;
            }
        }

        // ---------------------------------------------------------- BGR(x) source -> BGRA dest

        private void CompositeRow_Bgr2Bgra_Blend_NoClip(byte[] dest, int d, byte[] src, int so, int width, int srcBpp)
        {
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            for (int i = 0; i < width; i++, d += 4, so += srcBpp)
            {
                RgbI s = SrcBgr(src, so);
                byte backAlpha = dest[d + 3];
                dest[d + 3] = 255;
                if (backAlpha == 0)
                {
                    dest[d + _bi] = (byte)s.B;
                    dest[d + 1] = (byte)s.G;
                    dest[d + _ri] = (byte)s.R;
                    continue;
                }
                RgbI blended;
                if (nonSeparable)
                {
                    blended = RgbBlend(_blendType, s, DestRgb(dest, d));
                }
                else
                {
                    blended = new RgbI
                    {
                        R = FxBlend.Blend(_blendType, dest[d + _ri], s.R),
                        G = FxBlend.Blend(_blendType, dest[d + 1], s.G),
                        B = FxBlend.Blend(_blendType, dest[d + _bi], s.B)
                    };
                }
                dest[d + _bi] = (byte)FxDib.AlphaMerge(s.B, blended.B, backAlpha);
                dest[d + 1] = (byte)FxDib.AlphaMerge(s.G, blended.G, backAlpha);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(s.R, blended.R, backAlpha);
            }
        }

        private void CompositeRow_Bgr2Bgra_Blend_Clip(byte[] dest, int d, byte[] src, int so, int width, int srcBpp,
                                                      byte[] clip, int co)
        {
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            for (int col = 0; col < width; col++, d += 4, so += srcBpp)
            {
                int srcAlpha = clip[co + col];
                byte backAlpha = dest[d + 3];
                if (backAlpha == 0)
                {
                    dest[d + _bi] = src[so];
                    dest[d + 1] = src[so + 1];
                    dest[d + _ri] = src[so + 2];
                    continue;
                }
                if (srcAlpha == 0)
                {
                    continue;
                }
                byte destAlpha = AlphaUnion(backAlpha, srcAlpha);
                dest[d + 3] = destAlpha;
                int alphaRatio = srcAlpha * 255 / destAlpha;
                RgbI blendedColors = new RgbI();
                if (nonSeparable)
                {
                    blendedColors = RgbBlend(_blendType, SrcBgr(src, so), DestRgb(dest, d));
                }
                for (int color = 0; color < 3; color++)
                {
                    int di = d + (color == 0 ? _bi : (color == 1 ? 1 : _ri));
                    int srcColor = src[so + color];
                    int blended = nonSeparable ? (color == 0 ? blendedColors.B : (color == 1 ? blendedColors.G : blendedColors.R))
                                               : FxBlend.Blend(_blendType, dest[di], srcColor);
                    blended = FxDib.AlphaMerge(srcColor, blended, backAlpha);
                    dest[di] = (byte)FxDib.AlphaMerge(dest[di], blended, alphaRatio);
                }
            }
        }

        private void CompositeRow_Bgr2Bgra_NoBlend_Clip(byte[] dest, int d, byte[] src, int so, int width, int srcBpp,
                                                        byte[] clip, int co)
        {
            for (int col = 0; col < width; col++, d += 4, so += srcBpp)
            {
                int srcAlpha = clip[co + col];
                if (srcAlpha == 255)
                {
                    dest[d + _bi] = src[so];
                    dest[d + 1] = src[so + 1];
                    dest[d + _ri] = src[so + 2];
                    dest[d + 3] = 255;
                    continue;
                }
                if (srcAlpha == 0)
                {
                    continue;
                }
                int backAlpha = dest[d + 3];
                byte destAlpha = AlphaUnion(backAlpha, srcAlpha);
                dest[d + 3] = destAlpha;
                int alphaRatio = srcAlpha * 255 / destAlpha;
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], src[so], alphaRatio);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], src[so + 1], alphaRatio);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], src[so + 2], alphaRatio);
            }
        }

        private void CompositeRow_Bgr2Bgra_NoBlend_NoClip(byte[] dest, int d, byte[] src, int so, int width, int srcBpp)
        {
            for (int i = 0; i < width; i++, d += 4, so += srcBpp)
            {
                dest[d + _bi] = src[so];
                dest[d + 1] = src[so + 1];
                dest[d + _ri] = src[so + 2];
                dest[d + 3] = 255;
            }
        }

        // ---------------------------------------------------------- BGRA source -> BGR/BGRx/BGRA dest

        private void CompositeRowBgra2Bgr(byte[] src, int so, byte[] clip, int co, byte[] dest, int d, int destBpp, int width)
        {
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            for (int i = 0; i < width; i++, so += 4, d += destBpp)
            {
                int c = clip == null ? 255 : clip[co + i];
                byte srcAlpha = (byte)(src[so + 3] * c / 255);
                if (nonSeparable)
                {
                    if (srcAlpha == 0)
                    {
                        continue;
                    }
                    RgbI blended = RgbBlend(_blendType, SrcBgr(src, so), DestRgb(dest, d));
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], blended.B, srcAlpha);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], blended.G, srcAlpha);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], blended.R, srcAlpha);
                }
                else if (_blendType != BlendMode.Normal)
                {
                    if (srcAlpha == 0)
                    {
                        continue;
                    }
                    int rr = FxBlend.Blend(_blendType, dest[d + _ri], src[so + 2]);
                    int gg = FxBlend.Blend(_blendType, dest[d + 1], src[so + 1]);
                    int bb = FxBlend.Blend(_blendType, dest[d + _bi], src[so]);
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], bb, srcAlpha);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], gg, srcAlpha);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], rr, srcAlpha);
                }
                else
                {
                    if (srcAlpha == 255)
                    {
                        dest[d + _bi] = src[so];
                        dest[d + 1] = src[so + 1];
                        dest[d + _ri] = src[so + 2];
                        continue;
                    }
                    if (srcAlpha == 0)
                    {
                        continue;
                    }
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], src[so], srcAlpha);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], src[so + 1], srcAlpha);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], src[so + 2], srcAlpha);
                }
            }
        }

        private unsafe void CompositeRowBgra2Bgra(byte[] src, int so, byte[] clip, int co, byte[] dest, int d, int width)
        {
            if (width <= 0)
            {
                return;
            }
            if (so < 0 || d < 0 || (long)so + (long)width * 4 > src.Length || (long)d + (long)width * 4 > dest.Length ||
                (clip != null && (co < 0 || (long)co + width > clip.Length)))
            {
                throw new ArgumentException("The row is outside the buffers.");
            }
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            bool blendIt = nonSeparable || _blendType != BlendMode.Normal;
            BlendMode blendType = _blendType;
            int bi = _bi, ri = _ri;
            fixed (byte* srcBase = src, destBase = dest, clipBase = clip)
            {
                byte* ps = srcBase + so;
                byte* pd = destBase + d;
                byte* pc = clip == null ? null : clipBase + co;
                for (int i = 0; i < width; i++, ps += 4, pd += 4)
                {
                    int c = pc == null ? 255 : pc[i];
                    byte srcAlpha = c == 255 ? ps[3] : (byte)(ps[3] * c / 255);
                    // CompositePixelBgra2BgraCommon
                    if (pd[3] == 0)
                    {
                        pd[bi] = ps[0];
                        pd[1] = ps[1];
                        pd[ri] = ps[2];
                        pd[3] = srcAlpha;
                        continue;
                    }
                    if (srcAlpha == 0)
                    {
                        continue;
                    }
                    if (blendIt)
                    {
                        byte destAlpha = AlphaUnion(pd[3], srcAlpha);
                        int alphaRatio = srcAlpha * 255 / destAlpha;
                        int blendedR, blendedG, blendedB;
                        if (nonSeparable)
                        {
                            RgbI blended = RgbBlend(blendType, new RgbI { B = ps[0], G = ps[1], R = ps[2] },
                                new RgbI { B = pd[bi], G = pd[1], R = pd[ri] });
                            blendedR = blended.R;
                            blendedG = blended.G;
                            blendedB = blended.B;
                        }
                        else
                        {
                            blendedR = FxBlend.Blend(blendType, pd[ri], ps[2]);
                            blendedG = FxBlend.Blend(blendType, pd[1], ps[1]);
                            blendedB = FxBlend.Blend(blendType, pd[bi], ps[0]);
                        }
                        int backAlpha = pd[3];
                        blendedB = FxDib.AlphaMerge(ps[0], blendedB, backAlpha);
                        blendedG = FxDib.AlphaMerge(ps[1], blendedG, backAlpha);
                        blendedR = FxDib.AlphaMerge(ps[2], blendedR, backAlpha);
                        pd[bi] = (byte)FxDib.AlphaMerge(pd[bi], blendedB, alphaRatio);
                        pd[1] = (byte)FxDib.AlphaMerge(pd[1], blendedG, alphaRatio);
                        pd[ri] = (byte)FxDib.AlphaMerge(pd[ri], blendedR, alphaRatio);
                        pd[3] = destAlpha;
                        continue;
                    }
                    if (srcAlpha == 255)
                    {
                        pd[bi] = ps[0];
                        pd[1] = ps[1];
                        pd[ri] = ps[2];
                        pd[3] = 255;
                    }
                    else
                    {
                        byte destAlpha = AlphaUnion(pd[3], srcAlpha);
                        int alphaRatio = srcAlpha * 255 / destAlpha;
                        pd[bi] = (byte)FxDib.AlphaMerge(pd[bi], ps[0], alphaRatio);
                        pd[1] = (byte)FxDib.AlphaMerge(pd[1], ps[1], alphaRatio);
                        pd[ri] = (byte)FxDib.AlphaMerge(pd[ri], ps[2], alphaRatio);
                        pd[3] = destAlpha;
                    }
                }
            }
        }

        // ---------------------------------------------------------- RGB source -> RGB dest

        private void CompositeRow_Rgb2Rgb_Blend_NoClip(byte[] dest, int d, byte[] src, int so, int width, int destBpp, int srcBpp)
        {
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            for (int col = 0; col < width; col++, d += destBpp, so += srcBpp)
            {
                RgbI bl = new RgbI();
                if (nonSeparable)
                {
                    bl = RgbBlend(_blendType, SrcBgr(src, so), DestRgb(dest, d));
                }
                dest[d + _bi] = (byte)(nonSeparable ? bl.B : FxBlend.Blend(_blendType, dest[d + _bi], src[so]));
                dest[d + 1] = (byte)(nonSeparable ? bl.G : FxBlend.Blend(_blendType, dest[d + 1], src[so + 1]));
                dest[d + _ri] = (byte)(nonSeparable ? bl.R : FxBlend.Blend(_blendType, dest[d + _ri], src[so + 2]));
            }
        }

        private void CompositeRow_Rgb2Rgb_Blend_Clip(byte[] dest, int d, byte[] src, int so, int width, int destBpp,
                                                     int srcBpp, byte[] clip, int co)
        {
            bool nonSeparable = IsNonSeparableBlendMode(_blendType);
            for (int col = 0; col < width; col++, d += destBpp, so += srcBpp)
            {
                byte srcAlpha = clip[co + col];
                if (srcAlpha == 0)
                {
                    continue;
                }
                RgbI bl = new RgbI();
                if (nonSeparable)
                {
                    bl = RgbBlend(_blendType, SrcBgr(src, so), DestRgb(dest, d));
                }
                int backB = dest[d + _bi], backG = dest[d + 1], backR = dest[d + _ri];
                int blB = nonSeparable ? bl.B : FxBlend.Blend(_blendType, backB, src[so]);
                int blG = nonSeparable ? bl.G : FxBlend.Blend(_blendType, backG, src[so + 1]);
                int blR = nonSeparable ? bl.R : FxBlend.Blend(_blendType, backR, src[so + 2]);
                dest[d + _bi] = (byte)FxDib.AlphaMerge(backB, blB, srcAlpha);
                dest[d + 1] = (byte)FxDib.AlphaMerge(backG, blG, srcAlpha);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(backR, blR, srcAlpha);
            }
        }

        private void CompositeRow_Rgb2Rgb_NoBlend_NoClip(byte[] dest, int d, byte[] src, int so, int width, int destBpp, int srcBpp)
        {
            if (!_rgbByteOrder && destBpp == srcBpp)
            {
                Buffer.BlockCopy(src, so, dest, d, width * destBpp);
                return;
            }
            for (int col = 0; col < width; col++, d += destBpp, so += srcBpp)
            {
                dest[d + _bi] = src[so];
                dest[d + 1] = src[so + 1];
                dest[d + _ri] = src[so + 2];
            }
        }

        private void CompositeRow_Rgb2Rgb_NoBlend_Clip(byte[] dest, int d, byte[] src, int so, int width, int destBpp,
                                                       int srcBpp, byte[] clip, int co)
        {
            for (int col = 0; col < width; col++, d += destBpp, so += srcBpp)
            {
                int srcAlpha = clip[co + col];
                if (srcAlpha == 255)
                {
                    dest[d + _bi] = src[so];
                    dest[d + 1] = src[so + 1];
                    dest[d + _ri] = src[so + 2];
                }
                else if (srcAlpha != 0)
                {
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], src[so], srcAlpha);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], src[so + 1], srcAlpha);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], src[so + 2], srcAlpha);
                }
            }
        }

        // ---------------------------------------------------------- palette sources

        private static void CompositeRow_8bppPal2Gray(byte[] dest, int d, byte[] src, int so, byte[] pal, int pixelCount,
                                                      BlendMode blendType, byte[] clip, int co)
        {
            bool nonSeparable = IsNonSeparableBlendMode(blendType);
            for (int col = 0; col < pixelCount; col++, d++, so++)
            {
                byte gray = pal[src[so]];
                if (blendType != BlendMode.Normal)
                {
                    if (nonSeparable)
                    {
                        gray = blendType == BlendMode.Luminosity ? gray : dest[d];
                    }
                    else
                    {
                        gray = (byte)FxBlend.Blend(blendType, dest[d], gray);
                    }
                }
                if (clip != null && clip[co + col] < 255)
                {
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], gray, clip[co + col]);
                }
                else
                {
                    dest[d] = gray;
                }
            }
        }

        private static bool Bit(byte[] src, int so, int index)
        {
            return (src[so + index / 8] & (1 << (7 - index % 8))) != 0;
        }

        private static void CompositeRow_1bppPal2Gray(byte[] dest, int d, byte[] src, int so, int srcLeft, byte[] pal,
                                                      int pixelCount, BlendMode blendType, byte[] clip, int co)
        {
            int resetGray = pal[0];
            int setGray = pal[1];
            bool nonSeparable = IsNonSeparableBlendMode(blendType);
            for (int col = 0; col < pixelCount; col++, d++)
            {
                byte gray = (byte)(Bit(src, so, col + srcLeft) ? setGray : resetGray);
                if (blendType != BlendMode.Normal)
                {
                    if (nonSeparable)
                    {
                        gray = blendType == BlendMode.Luminosity ? gray : dest[d];
                    }
                    else
                    {
                        gray = (byte)FxBlend.Blend(blendType, dest[d], gray);
                    }
                }
                if (clip != null && clip[co + col] < 255)
                {
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], gray, clip[co + col]);
                }
                else
                {
                    dest[d] = gray;
                }
            }
        }

        private void CompositeRow_8bppRgb2Rgb_NoBlend(byte[] dest, int d, byte[] src, int so, uint[] pal, int pixelCount,
                                                      int destBpp, byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d += destBpp, so++)
            {
                uint argb = pal[src[so]];
                int srcR = FxDib.ArgbR(argb), srcG = FxDib.ArgbG(argb), srcB = FxDib.ArgbB(argb);
                if (clip != null && clip[co + col] < 255)
                {
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], srcB, clip[co + col]);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], srcG, clip[co + col]);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], srcR, clip[co + col]);
                }
                else
                {
                    dest[d + _bi] = (byte)srcB;
                    dest[d + 1] = (byte)srcG;
                    dest[d + _ri] = (byte)srcR;
                }
            }
        }

        private void CompositeRow_1bppRgb2Rgb_NoBlend(byte[] dest, int d, byte[] src, int so, int srcLeft, uint[] pal,
                                                      int pixelCount, int destBpp, byte[] clip, int co)
        {
            int resetR = FxDib.ArgbR(pal[0]), resetG = FxDib.ArgbG(pal[0]), resetB = FxDib.ArgbB(pal[0]);
            int setR = FxDib.ArgbR(pal[1]), setG = FxDib.ArgbG(pal[1]), setB = FxDib.ArgbB(pal[1]);
            for (int col = 0; col < pixelCount; col++, d += destBpp)
            {
                int srcR, srcG, srcB;
                if (Bit(src, so, col + srcLeft))
                {
                    srcR = setR; srcG = setG; srcB = setB;
                }
                else
                {
                    srcR = resetR; srcG = resetG; srcB = resetB;
                }
                if (clip != null && clip[co + col] < 255)
                {
                    dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], srcB, clip[co + col]);
                    dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], srcG, clip[co + col]);
                    dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], srcR, clip[co + col]);
                }
                else
                {
                    dest[d + _bi] = (byte)srcB;
                    dest[d + 1] = (byte)srcG;
                    dest[d + _ri] = (byte)srcR;
                }
            }
        }

        private void PutOver(byte[] dest, int d, int srcR, int srcG, int srcB, byte[] clip, int co, int col)
        {
            if (clip == null || clip[co + col] == 255)
            {
                dest[d + _bi] = (byte)srcB;
                dest[d + 1] = (byte)srcG;
                dest[d + _ri] = (byte)srcR;
                dest[d + 3] = 255;
                return;
            }
            int srcAlpha = clip[co + col];
            if (srcAlpha == 0)
            {
                return;
            }
            int backAlpha = dest[d + 3];
            byte destAlpha = AlphaUnion(backAlpha, srcAlpha);
            dest[d + 3] = destAlpha;
            int alphaRatio = srcAlpha * 255 / destAlpha;
            dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], srcB, alphaRatio);
            dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], srcG, alphaRatio);
            dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], srcR, alphaRatio);
        }

        private void CompositeRow_8bppBgr2Bgra_NoBlend(byte[] dest, int d, byte[] src, int so, int width, uint[] pal,
                                                       byte[] clip, int co)
        {
            for (int col = 0; col < width; col++, d += 4, so++)
            {
                uint argb = pal[src[so]];
                PutOver(dest, d, FxDib.ArgbR(argb), FxDib.ArgbG(argb), FxDib.ArgbB(argb), clip, co, col);
            }
        }

        private void CompositeRow_1bppBgr2Bgra_NoBlend(byte[] dest, int d, byte[] src, int so, int srcLeft, int width,
                                                       uint[] pal, byte[] clip, int co)
        {
            int resetR = FxDib.ArgbR(pal[0]), resetG = FxDib.ArgbG(pal[0]), resetB = FxDib.ArgbB(pal[0]);
            int setR = FxDib.ArgbR(pal[1]), setG = FxDib.ArgbG(pal[1]), setB = FxDib.ArgbB(pal[1]);
            for (int col = 0; col < width; col++, d += 4)
            {
                if (Bit(src, so, col + srcLeft))
                {
                    PutOver(dest, d, setR, setG, setB, clip, co, col);
                }
                else
                {
                    PutOver(dest, d, resetR, resetG, resetB, clip, co, col);
                }
            }
        }

        // ---------------------------------------------------------- mask sources

        private void CompositeRow_ByteMask2Bgra(byte[] dest, int d, byte[] src, int so, int pixelCount, byte[] clip, int co)
        {
            RgbI mask = new RgbI { R = _maskR, G = _maskG, B = _maskB };
            for (int col = 0; col < pixelCount; col++, d += 4)
            {
                int srcAlpha = GetAlphaWithSrc(_maskA, clip, co, src, so, col);
                byte backAlpha = dest[d + 3];
                if (backAlpha == 0)
                {
                    dest[d + _bi] = _maskB;
                    dest[d + 1] = _maskG;
                    dest[d + _ri] = _maskR;
                    dest[d + 3] = (byte)srcAlpha;
                    continue;
                }
                if (srcAlpha == 0)
                {
                    continue;
                }
                byte destAlpha = AlphaUnion(backAlpha, srcAlpha);
                int alphaRatio = srcAlpha * 255 / destAlpha;
                dest[d + 3] = destAlpha;
                MergeMaskColor(dest, d, mask, alphaRatio, backAlpha);
            }
        }

        // Shared tail of the Bgra mask routines: blends the mask colour into a BGRA destination pixel.
        private void MergeMaskColor(byte[] dest, int d, RgbI mask, int alphaRatio, int backAlpha)
        {
            if (IsNonSeparableBlendMode(_blendType))
            {
                RgbI blended = RgbBlend(_blendType, mask, DestRgb(dest, d));
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], blended.B, alphaRatio);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], blended.G, alphaRatio);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], blended.R, alphaRatio);
            }
            else if (_blendType != BlendMode.Normal)
            {
                RgbI blended = new RgbI
                {
                    B = FxBlend.Blend(_blendType, dest[d + _bi], mask.B),
                    G = FxBlend.Blend(_blendType, dest[d + 1], mask.G),
                    R = FxBlend.Blend(_blendType, dest[d + _ri], mask.R)
                };
                blended.B = FxDib.AlphaMerge(mask.B, blended.B, backAlpha);
                blended.G = FxDib.AlphaMerge(mask.G, blended.G, backAlpha);
                blended.R = FxDib.AlphaMerge(mask.R, blended.R, backAlpha);
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], blended.B, alphaRatio);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], blended.G, alphaRatio);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], blended.R, alphaRatio);
            }
            else
            {
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], mask.B, alphaRatio);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], mask.G, alphaRatio);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], mask.R, alphaRatio);
            }
        }

        // Blends the mask colour into a BGR/BGRx pixel with a single alpha (no alpha channel update).
        private void MergeMaskRgb(byte[] dest, int d, int srcAlpha)
        {
            if (IsNonSeparableBlendMode(_blendType))
            {
                RgbI blended = RgbBlend(_blendType, new RgbI { R = _maskR, G = _maskG, B = _maskB }, DestRgb(dest, d));
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], blended.B, srcAlpha);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], blended.G, srcAlpha);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], blended.R, srcAlpha);
            }
            else if (_blendType != BlendMode.Normal)
            {
                int blended = FxBlend.Blend(_blendType, dest[d + _bi], _maskB);
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], blended, srcAlpha);
                blended = FxBlend.Blend(_blendType, dest[d + 1], _maskG);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], blended, srcAlpha);
                blended = FxBlend.Blend(_blendType, dest[d + _ri], _maskR);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], blended, srcAlpha);
            }
            else
            {
                dest[d + _bi] = (byte)FxDib.AlphaMerge(dest[d + _bi], _maskB, srcAlpha);
                dest[d + 1] = (byte)FxDib.AlphaMerge(dest[d + 1], _maskG, srcAlpha);
                dest[d + _ri] = (byte)FxDib.AlphaMerge(dest[d + _ri], _maskR, srcAlpha);
            }
        }

        private void CompositeRow_ByteMask2Rgb(byte[] dest, int d, byte[] src, int so, int pixelCount, int bpp, byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d += bpp)
            {
                int srcAlpha = GetAlphaWithSrc(_maskA, clip, co, src, so, col);
                if (srcAlpha == 0)
                {
                    continue;
                }
                MergeMaskRgb(dest, d, srcAlpha);
            }
        }

        private void CompositeRow_ByteMask2Mask(byte[] dest, int d, byte[] src, int so, int pixelCount, byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d++)
            {
                int srcAlpha = GetAlphaWithSrc(_maskA, clip, co, src, so, col);
                byte backAlpha = dest[d];
                if (backAlpha == 0)
                {
                    dest[d] = (byte)srcAlpha;
                }
                else if (srcAlpha != 0)
                {
                    dest[d] = AlphaUnion(backAlpha, srcAlpha);
                }
            }
        }

        private void CompositeRow_ByteMask2Gray(byte[] dest, int d, byte[] src, int so, int pixelCount, byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d++)
            {
                int srcAlpha = GetAlphaWithSrc(_maskA, clip, co, src, so, col);
                if (srcAlpha != 0)
                {
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], _maskGray, srcAlpha);
                }
            }
        }

        private void CompositeRow_BitMask2Bgra(byte[] dest, int d, byte[] src, int so, int srcLeft, int pixelCount,
                                               byte[] clip, int co)
        {
            RgbI mask = new RgbI { R = _maskR, G = _maskG, B = _maskB };
            if (_blendType == BlendMode.Normal && clip == null && _maskA == 255)
            {
                for (int col = 0; col < pixelCount; col++)
                {
                    if (Bit(src, so, srcLeft + col))
                    {
                        int p = d + col * 4;
                        dest[p + _bi] = _maskB;
                        dest[p + 1] = _maskG;
                        dest[p + _ri] = _maskR;
                        dest[p + 3] = 255;
                    }
                }
                return;
            }
            for (int col = 0; col < pixelCount; col++)
            {
                int p = d + col * 4;
                if (!Bit(src, so, srcLeft + col))
                {
                    continue;
                }
                int srcAlpha = GetAlpha(_maskA, clip, co, col);
                byte backAlpha = dest[p + 3];
                if (backAlpha == 0)
                {
                    dest[p + _bi] = _maskB;
                    dest[p + 1] = _maskG;
                    dest[p + _ri] = _maskR;
                    dest[p + 3] = (byte)srcAlpha;
                    continue;
                }
                byte destAlpha = AlphaUnion(backAlpha, srcAlpha);
                dest[p + 3] = destAlpha;
                int alphaRatio = srcAlpha * 255 / destAlpha;
                MergeMaskColor(dest, p, mask, alphaRatio, backAlpha);
            }
        }

        private void CompositeRow_BitMask2Rgb(byte[] dest, int d, byte[] src, int so, int srcLeft, int pixelCount, int bpp,
                                              byte[] clip, int co)
        {
            if (_blendType == BlendMode.Normal && clip == null && _maskA == 255)
            {
                for (int col = 0; col < pixelCount; col++, d += bpp)
                {
                    if (Bit(src, so, srcLeft + col))
                    {
                        dest[d + _ri] = _maskR;
                        dest[d + 1] = _maskG;
                        dest[d + _bi] = _maskB;
                    }
                }
                return;
            }
            for (int col = 0; col < pixelCount; col++, d += bpp)
            {
                if (!Bit(src, so, srcLeft + col))
                {
                    continue;
                }
                int srcAlpha = GetAlpha(_maskA, clip, co, col);
                if (srcAlpha == 0)
                {
                    continue;
                }
                MergeMaskRgb(dest, d, srcAlpha);
            }
        }

        private void CompositeRow_BitMask2Mask(byte[] dest, int d, byte[] src, int so, int srcLeft, int pixelCount,
                                               byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d++)
            {
                if (!Bit(src, so, srcLeft + col))
                {
                    continue;
                }
                int srcAlpha = GetAlpha(_maskA, clip, co, col);
                byte backAlpha = dest[d];
                if (backAlpha == 0)
                {
                    dest[d] = (byte)srcAlpha;
                }
                else if (srcAlpha != 0)
                {
                    dest[d] = AlphaUnion(backAlpha, srcAlpha);
                }
            }
        }

        private void CompositeRow_BitMask2Gray(byte[] dest, int d, byte[] src, int so, int srcLeft, int pixelCount,
                                               byte[] clip, int co)
        {
            for (int col = 0; col < pixelCount; col++, d++)
            {
                if (!Bit(src, so, srcLeft + col))
                {
                    continue;
                }
                int srcAlpha = GetAlpha(_maskA, clip, co, col);
                if (srcAlpha != 0)
                {
                    dest[d] = (byte)FxDib.AlphaMerge(dest[d], _maskGray, srcAlpha);
                }
            }
        }

        // ---------------------------------------------------------------- public entry points

        /// <summary>CompositeRgbBitmapLine. clip may be null.</summary>
        public void CompositeRgbBitmapLine(byte[] dest, int destOff, byte[] src, int srcOff, int width, byte[] clip, int clipOff)
        {
            if (_srcFormat == FxDibFormat.Bgr || _srcFormat == FxDibFormat.Bgrx)
            {
                CompositeRgbBitmapLineSrcBgrx(dest, destOff, src, srcOff, width, clip, clipOff);
                return;
            }
            CompositeRgbBitmapLineSrcBgra(dest, destOff, src, srcOff, width, clip, clipOff);
        }

        private void CompositeRgbBitmapLineSrcBgrx(byte[] dest, int d, byte[] src, int so, int width, byte[] clip, int co)
        {
            int srcBpp = FxDib.GetCompsFromFormat(_srcFormat);
            switch (_destFormat)
            {
                case FxDibFormat.Rgb8bpp:
                    CompositeRow_Rgb2Gray(dest, d, src, so, srcBpp, width, _blendType, clip, co);
                    return;
                case FxDibFormat.Mask8bpp:
                    CompositeRow_Rgb2Mask(dest, d, width, clip, co);
                    return;
                case FxDibFormat.Bgr:
                case FxDibFormat.Bgrx:
                    {
                        int destBpp = FxDib.GetCompsFromFormat(_destFormat);
                        if (_blendType == BlendMode.Normal)
                        {
                            if (clip != null)
                            {
                                CompositeRow_Rgb2Rgb_NoBlend_Clip(dest, d, src, so, width, destBpp, srcBpp, clip, co);
                            }
                            else
                            {
                                CompositeRow_Rgb2Rgb_NoBlend_NoClip(dest, d, src, so, width, destBpp, srcBpp);
                            }
                            return;
                        }
                        if (clip != null)
                        {
                            CompositeRow_Rgb2Rgb_Blend_Clip(dest, d, src, so, width, destBpp, srcBpp, clip, co);
                        }
                        else
                        {
                            CompositeRow_Rgb2Rgb_Blend_NoClip(dest, d, src, so, width, destBpp, srcBpp);
                        }
                        return;
                    }
                case FxDibFormat.Bgra:
                    if (_blendType == BlendMode.Normal)
                    {
                        if (clip != null)
                        {
                            CompositeRow_Bgr2Bgra_NoBlend_Clip(dest, d, src, so, width, srcBpp, clip, co);
                        }
                        else
                        {
                            CompositeRow_Bgr2Bgra_NoBlend_NoClip(dest, d, src, so, width, srcBpp);
                        }
                        return;
                    }
                    if (clip != null)
                    {
                        CompositeRow_Bgr2Bgra_Blend_Clip(dest, d, src, so, width, srcBpp, clip, co);
                    }
                    else
                    {
                        CompositeRow_Bgr2Bgra_Blend_NoClip(dest, d, src, so, width, srcBpp);
                    }
                    return;
                default:
                    throw new InvalidOperationException("Disallowed by Init().");
            }
        }

        private void CompositeRgbBitmapLineSrcBgra(byte[] dest, int d, byte[] src, int so, int width, byte[] clip, int co)
        {
            switch (_destFormat)
            {
                case FxDibFormat.Rgb8bpp:
                    CompositeRowBgra2Gray(src, so, clip, co, dest, d, width, _blendType);
                    return;
                case FxDibFormat.Mask8bpp:
                    CompositeRowBgra2Mask(src, so, clip, co, dest, d, width);
                    return;
                case FxDibFormat.Bgr:
                    CompositeRowBgra2Bgr(src, so, clip, co, dest, d, 3, width);
                    return;
                case FxDibFormat.Bgrx:
                    CompositeRowBgra2Bgr(src, so, clip, co, dest, d, 4, width);
                    return;
                case FxDibFormat.Bgra:
                    CompositeRowBgra2Bgra(src, so, clip, co, dest, d, width);
                    return;
                default:
                    throw new InvalidOperationException("Disallowed by Init().");
            }
        }

        /// <summary>CompositePalBitmapLine.</summary>
        public void CompositePalBitmapLine(byte[] dest, int d, byte[] src, int so, int srcLeft, int width, byte[] clip, int co)
        {
            if (_srcFormat == FxDibFormat.Rgb1bpp)
            {
                switch (_destFormat)
                {
                    case FxDibFormat.Rgb8bpp:
                        CompositeRow_1bppPal2Gray(dest, d, src, so, srcLeft, _pal8, width, _blendType, clip, co);
                        return;
                    case FxDibFormat.Mask8bpp:
                        CompositeRow_Rgb2Mask(dest, d, width, clip, co);
                        return;
                    case FxDibFormat.Bgr:
                    case FxDibFormat.Bgrx:
                        CompositeRow_1bppRgb2Rgb_NoBlend(dest, d, src, so, srcLeft, _pal32, width,
                                                         FxDib.GetCompsFromFormat(_destFormat), clip, co);
                        return;
                    case FxDibFormat.Bgra:
                        CompositeRow_1bppBgr2Bgra_NoBlend(dest, d, src, so, srcLeft, width, _pal32, clip, co);
                        return;
                    default:
                        throw new InvalidOperationException("Disallowed by Init().");
                }
            }
            switch (_destFormat)
            {
                case FxDibFormat.Rgb8bpp:
                    CompositeRow_8bppPal2Gray(dest, d, src, so, _pal8, width, _blendType, clip, co);
                    return;
                case FxDibFormat.Mask8bpp:
                    CompositeRow_Rgb2Mask(dest, d, width, clip, co);
                    return;
                case FxDibFormat.Bgr:
                case FxDibFormat.Bgrx:
                    CompositeRow_8bppRgb2Rgb_NoBlend(dest, d, src, so, _pal32, width,
                                                     FxDib.GetCompsFromFormat(_destFormat), clip, co);
                    return;
                case FxDibFormat.Bgra:
                    CompositeRow_8bppBgr2Bgra_NoBlend(dest, d, src, so, width, _pal32, clip, co);
                    return;
                default:
                    throw new InvalidOperationException("Disallowed by Init().");
            }
        }

        /// <summary>CompositeByteMaskLine (the source is an 8 bit mask; src already offset by src_left).</summary>
        public void CompositeByteMaskLine(byte[] dest, int d, byte[] src, int so, int width, byte[] clip, int co)
        {
            switch (_destFormat)
            {
                case FxDibFormat.Rgb8bpp:
                    CompositeRow_ByteMask2Gray(dest, d, src, so, width, clip, co);
                    return;
                case FxDibFormat.Mask8bpp:
                    CompositeRow_ByteMask2Mask(dest, d, src, so, width, clip, co);
                    return;
                case FxDibFormat.Bgr:
                case FxDibFormat.Bgrx:
                    CompositeRow_ByteMask2Rgb(dest, d, src, so, width, FxDib.GetCompsFromFormat(_destFormat), clip, co);
                    return;
                case FxDibFormat.Bgra:
                    CompositeRow_ByteMask2Bgra(dest, d, src, so, width, clip, co);
                    return;
                default:
                    throw new InvalidOperationException("Disallowed by Init().");
            }
        }

        /// <summary>CompositeBitMaskLine.</summary>
        public void CompositeBitMaskLine(byte[] dest, int d, byte[] src, int so, int srcLeft, int width, byte[] clip, int co)
        {
            switch (_destFormat)
            {
                case FxDibFormat.Rgb8bpp:
                    CompositeRow_BitMask2Gray(dest, d, src, so, srcLeft, width, clip, co);
                    return;
                case FxDibFormat.Mask8bpp:
                    CompositeRow_BitMask2Mask(dest, d, src, so, srcLeft, width, clip, co);
                    return;
                case FxDibFormat.Bgr:
                case FxDibFormat.Bgrx:
                    CompositeRow_BitMask2Rgb(dest, d, src, so, srcLeft, width, FxDib.GetCompsFromFormat(_destFormat), clip, co);
                    return;
                case FxDibFormat.Bgra:
                    CompositeRow_BitMask2Bgra(dest, d, src, so, srcLeft, width, clip, co);
                    return;
                default:
                    throw new InvalidOperationException("Disallowed by Init().");
            }
        }
    }
}
