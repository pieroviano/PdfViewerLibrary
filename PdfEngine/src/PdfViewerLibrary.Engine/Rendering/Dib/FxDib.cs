// Port of: core/fxge/dib/fx_dib.h, fx_dib.cpp, blend.h, blend.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Left out: the Skia-only parts (kBgraPremul, GetSkiaBlendMode) and the templated colour structs
// (FX_*_STRUCT), which only serve pointer casts in C++.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>FXDIB_Format.</summary>
    public enum FxDibFormat : ushort
    {
        Invalid = 0,
        Rgb1bpp = 0x001,
        Rgb8bpp = 0x008,
        Bgr = 0x018,
        Bgrx = 0x020,
        Mask1bpp = 0x101,
        Mask8bpp = 0x108,
        Bgra = 0x220
    }

    /// <summary>BlendMode.</summary>
    public enum BlendMode
    {
        Normal = 0,
        Multiply,
        Screen,
        Overlay,
        Darken,
        Lighten,
        ColorDodge,
        ColorBurn,
        HardLight,
        SoftLight,
        Difference,
        Exclusion,
        Hue,
        Saturation,
        Color,
        Luminosity,
        Last = Luminosity
    }

    /// <summary>FXDIB_ResampleOptions.</summary>
    public struct FxDibResampleOptions
    {
        public bool InterpolateBilinear;
        public bool Halftone;
        public bool NoSmoothing;
        public bool Lossy;
        /// <summary>
        /// The mapping of the engine this port replaces (see ACCEPTANCE.md, image scaling): the destination
        /// rectangle of an upright image is [ceil(left) - 1, floor(right) + 1) and destination pixel d averages the
        /// source pixels [floor(d * s), floor((d + 1) * s)) (at least one), s = source / destination size.
        /// </summary>
        public bool ReferenceMapping;

        public bool HasAnyOptions()
        {
            return InterpolateBilinear || Halftone || NoSmoothing || Lossy || ReferenceMapping;
        }
    }

    /// <summary>Colour and format helpers of fx_dib.h. FX_ARGB is a uint (A in the high byte).</summary>
    public static class FxDib
    {
        public static uint Bgr(byte b, byte g, byte r)
        {
            return ((uint)b << 16) | ((uint)g << 8) | r;
        }

        public static byte GetRValue(uint bgr) { return (byte)(bgr & 0xff); }
        public static byte GetGValue(uint bgr) { return (byte)((bgr >> 8) & 0xff); }
        public static byte GetBValue(uint bgr) { return (byte)((bgr >> 16) & 0xff); }

        public static uint GetUnsignedAlpha(float alpha)
        {
            return (uint)(alpha * 255.0f + 0.5f);
        }

        public static int GetBppFromFormat(FxDibFormat format) { return (int)format & 0xff; }
        public static int GetCompsFromFormat(FxDibFormat format) { return ((int)format & 0xff) / 8; }
        public static bool GetIsMaskFromFormat(FxDibFormat format) { return ((int)format & 0x100) != 0; }
        public static bool GetIsAlphaFromFormat(FxDibFormat format) { return ((int)format & 0x200) != 0; }

        public static uint ArgbToColorRef(uint argb)
        {
            return Bgr(ArgbB(argb), ArgbG(argb), ArgbR(argb));
        }

        public static uint AlphaAndColorRefToArgb(int a, uint colorref)
        {
            return ArgbEncode((uint)a, GetRValue(colorref), GetGValue(colorref), GetBValue(colorref));
        }

        public static uint ArgbEncode(uint a, uint r, uint g, uint b)
        {
            return (a << 24) | (r << 16) | (g << 8) | b;
        }

        public static uint CmykEncode(uint c, uint m, uint y, uint k)
        {
            return (c << 24) | (m << 16) | (y << 8) | k;
        }

        public static byte ArgbA(uint argb) { return (byte)(argb >> 24); }
        public static byte ArgbR(uint argb) { return (byte)(argb >> 16); }
        public static byte ArgbG(uint argb) { return (byte)(argb >> 8); }
        public static byte ArgbB(uint argb) { return (byte)argb; }

        /// <summary>FXARGB_MUL_ALPHA.</summary>
        public static uint ArgbMulAlpha(uint argb, uint alpha)
        {
            return (((argb >> 24) * alpha / 255) << 24) | (argb & 0xffffff);
        }

        /// <summary>FXRGB2GRAY.</summary>
        public static int Rgb2Gray(int r, int g, int b)
        {
            return (b * 11 + g * 59 + r * 30) / 100;
        }

        public static int AlphaMerge(int backdrop, int source, int sourceAlpha)
        {
            return (backdrop * (255 - sourceAlpha) + source * sourceAlpha) / 255;
        }

        /// <summary>FXCMYK_TODIB.</summary>
        public static uint CmykToDib(uint cmyk)
        {
            return (uint)((byte)(cmyk >> 24) | ((byte)(cmyk >> 16)) << 8 | ((byte)(cmyk >> 8)) << 16 | (byte)cmyk << 24);
        }

        /// <summary>FXARGB_TOBGRORDERDIB.</summary>
        public static uint ArgbToBgrOrderDib(uint argb)
        {
            return (uint)((byte)(argb >> 16) | ((byte)(argb >> 8)) << 8 | ((byte)argb) << 16 | (byte)(argb >> 24) << 24);
        }

        /// <summary>FXARGB_GetDIB: reads B, G, R, A bytes.</summary>
        public static uint GetDib(byte[] p, int offset)
        {
            return ArgbEncode(p[offset + 3], p[offset + 2], p[offset + 1], p[offset]);
        }

        /// <summary>FXARGB_SetDIB: writes B, G, R, A bytes.</summary>
        public static void SetDib(byte[] p, int offset, uint argb)
        {
            p[offset] = ArgbB(argb);
            p[offset + 1] = ArgbG(argb);
            p[offset + 2] = ArgbR(argb);
            p[offset + 3] = ArgbA(argb);
        }
    }

    /// <summary>blend.cpp: separable blend functions.</summary>
    public static class FxBlend
    {
        private static readonly byte[] ColorSqrt = new byte[]
        {
                0x00, 0x03, 0x07, 0x0B, 0x0F, 0x12, 0x16, 0x19, 0x1D, 0x20, 0x23, 0x26,    0x29, 0x2C, 0x2F, 0x32, 0x35, 0x37, 0x3A, 0x3C, 0x3F, 0x41, 0x43, 0x46,    0x48, 0x4A, 0x4C, 0x4E, 0x50, 0x52, 0x54, 0x56, 0x57, 0x59, 0x5B, 0x5C,    0x5E, 0x60, 0x61, 0x63, 0x64, 0x65, 0x67, 0x68, 0x69, 0x6B, 0x6C, 0x6D,    0x6E, 0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77, 0x78, 0x79, 0x7A,    0x7B, 0x7C, 0x7D, 0x7E, 0x80, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86, 0x87,    0x87, 0x88, 0x89, 0x8A, 0x8B, 0x8C, 0x8D, 0x8E, 0x8F, 0x90, 0x91, 0x91,    0x92, 0x93, 0x94, 0x95, 0x96, 0x97, 0x97, 0x98, 0x99, 0x9A, 0x9B, 0x9C,    0x9C, 0x9D, 0x9E, 0x9F, 0xA0, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA4, 0xA5,    0xA6, 0xA7, 0xA7, 0xA8, 0xA9, 0xAA, 0xAA, 0xAB, 0xAC, 0xAD, 0xAD, 0xAE,    0xAF, 0xB0, 0xB0, 0xB1, 0xB2, 0xB3, 0xB3, 0xB4, 0xB5, 0xB5, 0xB6, 0xB7,    0xB7, 0xB8, 0xB9, 0xBA, 0xBA, 0xBB, 0xBC, 0xBC, 0xBD, 0xBE, 0xBE, 0xBF,    0xC0, 0xC0, 0xC1, 0xC2, 0xC2, 0xC3, 0xC4, 0xC4, 0xC5, 0xC6, 0xC6, 0xC7,    0xC7, 0xC8, 0xC9, 0xC9, 0xCA, 0xCB, 0xCB, 0xCC, 0xCC, 0xCD, 0xCE, 0xCE,    0xCF, 0xD0, 0xD0, 0xD1, 0xD1, 0xD2, 0xD3, 0xD3, 0xD4, 0xD4, 0xD5, 0xD6,    0xD6, 0xD7, 0xD7, 0xD8, 0xD9, 0xD9, 0xDA, 0xDA, 0xDB, 0xDC, 0xDC, 0xDD,    0xDD, 0xDE, 0xDE, 0xDF, 0xE0, 0xE0, 0xE1, 0xE1, 0xE2, 0xE2, 0xE3, 0xE4,    0xE4, 0xE5, 0xE5, 0xE6, 0xE6, 0xE7, 0xE7, 0xE8, 0xE9, 0xE9, 0xEA, 0xEA,    0xEB, 0xEB, 0xEC, 0xEC, 0xED, 0xED, 0xEE, 0xEE, 0xEF, 0xF0, 0xF0, 0xF1,    0xF1, 0xF2, 0xF2, 0xF3, 0xF3, 0xF4, 0xF4, 0xF5, 0xF5, 0xF6, 0xF6, 0xF7,    0xF7, 0xF8, 0xF8, 0xF9, 0xF9, 0xFA, 0xFA, 0xFB, 0xFB, 0xFC, 0xFC, 0xFD,    0xFD, 0xFE, 0xFE, 0xFF
        };

        public static int Blend(BlendMode blendMode, int backColor, int srcColor)
        {
            switch (blendMode)
            {
                case BlendMode.Normal:
                    return srcColor;
                case BlendMode.Multiply:
                    return srcColor * backColor / 255;
                case BlendMode.Screen:
                    return srcColor + backColor - srcColor * backColor / 255;
                case BlendMode.Overlay:
                    return Blend(BlendMode.HardLight, srcColor, backColor);
                case BlendMode.Darken:
                    return Math.Min(srcColor, backColor);
                case BlendMode.Lighten:
                    return Math.Max(srcColor, backColor);
                case BlendMode.ColorDodge:
                    if (srcColor == 255)
                    {
                        return 255;
                    }
                    return Math.Min(backColor * 255 / (255 - srcColor), 255);
                case BlendMode.ColorBurn:
                    if (srcColor == 0)
                    {
                        return 0;
                    }
                    return 255 - Math.Min((255 - backColor) * 255 / srcColor, 255);
                case BlendMode.HardLight:
                    if (srcColor < 128)
                    {
                        return (srcColor * backColor * 2) / 255;
                    }
                    return Blend(BlendMode.Screen, backColor, 2 * srcColor - 255);
                case BlendMode.SoftLight:
                    if (srcColor < 128)
                    {
                        return backColor - (255 - 2 * srcColor) * backColor * (255 - backColor) / 255 / 255;
                    }
                    return backColor + (2 * srcColor - 255) * (ColorSqrt[(byte)backColor] - backColor) / 255;
                case BlendMode.Difference:
                    return Math.Abs(backColor - srcColor);
                case BlendMode.Exclusion:
                    return backColor + srcColor - 2 * backColor * srcColor / 255;
                default:
                    // This function does not handle non-separable blend modes.
                    throw new InvalidOperationException("Not a separable blend mode.");
            }
        }
    }
}
