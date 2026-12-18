// Ported from pdf.js src/shared/image_utils.js (convertToRGBA, convertBlackAndWhiteToRGBA, convertRGBToRGBA,
// grayToRGBA), part of PdfViewerLibrary.Engine (pdf.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
// pdf.js writes 32-bit words into a Uint32Array over the RGBA bytes; on its (little-endian) default the word
// 0xAABBGGRR is the byte sequence R, G, B, A. Here the destination is a byte array and colours are such
// little-endian words, so the output does not depend on the machine.
namespace PdfViewerLibrary.Engine.Images
{
    /// <summary>Source and destination positions after a conversion (destination in pixels).</summary>
    public struct ConversionResult
    {
        public int SrcPos;
        public int DestPos;
    }

    public static class ImageUtils
    {
        public const uint Black = 0xff000000;
        public const uint White = 0xffffffff;

        /// <summary>Converts the pixels of a <see cref="ImageKind.Grayscale1Bpp"/> or <see cref="ImageKind.Rgb24Bpp"/> image to RGBA; null for other kinds.</summary>
        public static ConversionResult? ConvertToRgba(ImageKind kind, byte[] src, int srcPos, byte[] dest, int destPos,
            int width, int height, bool inverseDecode = false)
        {
            switch (kind)
            {
                case ImageKind.Grayscale1Bpp:
                    return ConvertBlackAndWhiteToRgba(src, srcPos, dest, width, height, White, inverseDecode);
                case ImageKind.Rgb24Bpp:
                    return ConvertRgbToRgba(src, srcPos, dest, destPos, width, height);
            }
            return null;
        }

        private static void Put(byte[] dest, int pixel, uint color)
        {
            int i = pixel * 4;
            dest[i] = (byte)color;
            dest[i + 1] = (byte)(color >> 8);
            dest[i + 2] = (byte)(color >> 16);
            dest[i + 3] = (byte)(color >> 24);
        }

        /// <summary>
        /// 1 bit per pixel to RGBA: a 0 bit becomes black, a 1 bit <paramref name="nonBlackColor"/> (swapped with
        /// <paramref name="inverseDecode"/>). A missing last byte of a row counts as 0xff.
        /// </summary>
        public static ConversionResult ConvertBlackAndWhiteToRgba(byte[] src, int srcPos, byte[] dest, int width, int height,
            uint nonBlackColor = White, bool inverseDecode = false)
        {
            uint zeroMapping = inverseDecode ? nonBlackColor : Black;
            uint oneMapping = inverseDecode ? Black : nonBlackColor;
            int widthInSource = width >> 3;
            int widthRemainder = width & 7;
            int srcLength = src.Length;
            int destPos = 0;

            for (int i = 0; i < height; ++i)
            {
                for (int max = srcPos + widthInSource; srcPos < max; ++srcPos)
                {
                    int elem = srcPos >= 0 && srcPos < srcLength ? src[srcPos] : 0;
                    for (int bit = 7; bit >= 0; bit--, destPos++)
                    {
                        Put(dest, destPos, ((elem >> bit) & 1) != 0 ? oneMapping : zeroMapping);
                    }
                }
                if (widthRemainder == 0) continue;
                int last = srcPos >= 0 && srcPos < srcLength ? src[srcPos++] : 255;
                for (int j = 0; j < widthRemainder; ++j, ++destPos)
                {
                    Put(dest, destPos, ((last >> (7 - j)) & 1) != 0 ? oneMapping : zeroMapping);
                }
            }
            return new ConversionResult { SrcPos = srcPos, DestPos = destPos };
        }

        /// <summary>RGB triplets to RGBA with opaque alpha; bytes missing from the source count as 0.</summary>
        public static ConversionResult ConvertRgbToRgba(byte[] src, int srcPos, byte[] dest, int destPos, int width, int height)
        {
            long len = (long)width * height * 3;
            int pixels = (int)(len / 3);
            int j = srcPos;
            for (int p = 0; p < pixels; p++, j += 3)
            {
                int o = (destPos + p) * 4;
                dest[o] = j >= 0 && j < src.Length ? src[j] : (byte)0;
                dest[o + 1] = j + 1 >= 0 && j + 1 < src.Length ? src[j + 1] : (byte)0;
                dest[o + 2] = j + 2 >= 0 && j + 2 < src.Length ? src[j + 2] : (byte)0;
                dest[o + 3] = 255;
            }
            return new ConversionResult { SrcPos = srcPos + (int)len, DestPos = destPos + pixels };
        }

        /// <summary>Gray values to opaque RGBA pixels.</summary>
        public static void GrayToRgba(byte[] src, byte[] dest)
        {
            for (int i = 0, o = 0; i < src.Length; i++, o += 4)
            {
                dest[o] = dest[o + 1] = dest[o + 2] = src[i];
                dest[o + 3] = 255;
            }
        }
    }
}
