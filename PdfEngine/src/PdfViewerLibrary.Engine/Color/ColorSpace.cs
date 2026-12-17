// Ported from pdf.js src/core/colorspace.js (ColorSpace base class, resize/copy helpers; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// Typed arrays map as follows: the Uint8ClampedArray RGB output is a byte[] (stores go through
// JsMath.ToUint8Clamped); sample input is byte[] / ushort[] (image data) or double[] (colour components, where
// pdf.js passes Float32Array or plain arrays). Where pdf.js stores into a Float32Array the value is rounded to float.
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    /// <summary>
    /// Base class of all colour spaces. Converts colour values to RGB; every output channel is in [0, 255].
    /// </summary>
    public abstract class ColorSpace
    {
        // Pixels converted per batch when image samples (byte/ushort) go through the double-based converters.
        private const int ChunkPixels = 4096;

        private static readonly string[] HexNums = BuildHexNums();

        /// <param name="numComps">Number of colour components; -1 for the Pattern space (pdf.js: null).</param>
        protected ColorSpace(string name, int numComps)
        {
            Name = name;
            NumComps = numComps;
        }

        public string Name { get; private set; }
        public int NumComps { get; private set; }

        private static string[] BuildHexNums()
        {
            var hex = new string[256];
            for (int i = 0; i < 256; i++) hex[i] = i.ToString("x2", System.Globalization.CultureInfo.InvariantCulture);
            return hex;
        }

        /// <summary>
        /// Converts the colour value at <c>src[srcOffset...]</c> to RGB (three bytes, each in [0, 255]).
        /// </summary>
        public byte[] GetRgb(double[] src, int srcOffset, byte[] output = null)
        {
            if (output == null) output = new byte[3];
            GetRgbItem(src, srcOffset, output, 0);
            return output;
        }

        /// <summary>The colour as "#rrggbb".</summary>
        public string GetRgbHex(double[] src, int srcOffset)
        {
            var buffer = new byte[3];
            GetRgb(src, srcOffset, buffer);
            return "#" + HexNums[buffer[0]] + HexNums[buffer[1]] + HexNums[buffer[2]];
        }

        /// <summary>Like <see cref="GetRgb"/>; the result is placed into <paramref name="dest"/> at <paramref name="destOffset"/>.</summary>
        public virtual void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            throw new InvalidOperationException("Should not call ColorSpace.GetRgbItem");
        }

        /// <summary>
        /// Converts <paramref name="count"/> colours to RGB. The source items are in [0, 2^bits), the destination
        /// items in [0, 255]. <paramref name="alpha01"/> is the number of alpha components in the destination
        /// (0 for RGB, 1 for RGBA); the alpha bytes are left untouched.
        /// </summary>
        public virtual void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            throw new InvalidOperationException("Should not call ColorSpace.GetRgbBuffer");
        }

        public virtual void GetRgbBuffer(byte[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            if (NumComps < 1) throw new InvalidOperationException("Should not call ColorSpace.GetRgbBuffer");
            int nc = NumComps;
            int stride = 3 + alpha01;
            if (count <= 0) return;
            var tmp = new double[Math.Min(count, ChunkPixels) * nc];
            for (int done = 0; done < count; done += ChunkPixels)
            {
                int n = Math.Min(ChunkPixels, count - done);
                long s0 = srcOffset + (long)done * nc;
                int m = n * nc;
                for (int i = 0; i < m; i++)
                {
                    long idx = s0 + i;
                    tmp[i] = idx >= 0 && idx < src.Length ? src[idx] : double.NaN;
                }
                GetRgbBuffer(tmp, 0, n, dest, destOffset + done * stride, bits, alpha01);
            }
        }

        public virtual void GetRgbBuffer(ushort[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            if (NumComps < 1) throw new InvalidOperationException("Should not call ColorSpace.GetRgbBuffer");
            int nc = NumComps;
            int stride = 3 + alpha01;
            if (count <= 0) return;
            var tmp = new double[Math.Min(count, ChunkPixels) * nc];
            for (int done = 0; done < count; done += ChunkPixels)
            {
                int n = Math.Min(ChunkPixels, count - done);
                long s0 = srcOffset + (long)done * nc;
                int m = n * nc;
                for (int i = 0; i < m; i++)
                {
                    long idx = s0 + i;
                    tmp[i] = idx >= 0 && idx < src.Length ? src[idx] : double.NaN;
                }
                GetRgbBuffer(tmp, 0, n, dest, destOffset + done * stride, bits, alpha01);
            }
        }

        /// <summary>
        /// Converts <paramref name="count"/> unscaled colours (native component ranges, as for <see cref="GetRgbItem"/>)
        /// to RGB starting at <paramref name="destOffset"/>; each output has a <c>3 + alpha01</c> byte stride.
        /// </summary>
        public virtual void GetRgbItems(double[] src, int count, byte[] dest, int destOffset, int alpha01)
        {
            int numComps = NumComps;
            for (int i = 0, srcOffset = 0; i < count; i++, srcOffset += numComps)
            {
                GetRgbItem(src, srcOffset, dest, destOffset);
                destOffset += 3 + alpha01;
            }
        }

        /// <summary>True if the source data equals the result data.</summary>
        public virtual bool IsPassthrough(int bits)
        {
            return false;
        }

        /// <summary>The RGB lookup table (3 bytes per entry) of all <paramref name="bpc"/>-bit samples of a one-component space.</summary>
        public byte[] GetColorMap(int bpc)
        {
            int count = 1 << bpc;
            var colorMap = new byte[count * 3];
            if (bpc <= 8)
            {
                var allColors = new byte[count];
                for (int i = 0; i < count; i++) allColors[i] = (byte)i;
                GetRgbBuffer(allColors, 0, count, colorMap, 0, bpc, 0);
            }
            else
            {
                var allColors = new ushort[count];
                for (int i = 0; i < count; i++) allColors[i] = (ushort)i;
                GetRgbBuffer(allColors, 0, count, colorMap, 0, bpc, 0);
            }
            return colorMap;
        }

        /// <summary>See the static <see cref="IsDefaultDecodeMap"/>.</summary>
        public virtual bool IsDefaultDecode(double[] decode, int bpc)
        {
            return IsDefaultDecodeMap(decode, NumComps);
        }

        /// <summary>
        /// Fills the RGB colours of an image into <paramref name="dest"/>. <paramref name="alpha01"/> is the number of
        /// alpha components in the destination (0 or 1).
        /// </summary>
        public void FillRgb(byte[] dest, int originalWidth, int originalHeight, int width, int height, int actualHeight,
            int bpc, byte[] comps, int alpha01)
        {
            FillRgbCore(dest, originalWidth, originalHeight, width, height, actualHeight, bpc, comps, null, alpha01);
        }

        public void FillRgb(byte[] dest, int originalWidth, int originalHeight, int width, int height, int actualHeight,
            int bpc, ushort[] comps, int alpha01)
        {
            FillRgbCore(dest, originalWidth, originalHeight, width, height, actualHeight, bpc, null, comps, alpha01);
        }

        // Exactly one of comps8 / comps16 is set.
        protected virtual void FillRgbCore(byte[] dest, int originalWidth, int originalHeight, int width, int height,
            int actualHeight, int bpc, byte[] comps8, ushort[] comps16, int alpha01)
        {
            int count = originalWidth * originalHeight;
            byte[] rgbBuf = null;
            int numComponentColors = 1 << bpc;
            bool needsResizing = originalHeight != height || originalWidth != width;

            if (IsPassthrough(bpc))
            {
                rgbBuf = comps8;
                if (rgbBuf == null)
                {
                    rgbBuf = new byte[comps16.Length];
                    for (int i = 0; i < rgbBuf.Length; i++) rgbBuf[i] = (byte)Math.Min((int)comps16[i], 255);
                }
            }
            else if (NumComps == 1 && count > numComponentColors && Name != "DeviceGray" && Name != "DeviceRGB")
            {
                // Optimization: create a colour map when there is just one component and we are converting more
                // colours than the size of the colour map. We don't build the map if the colour space is gray or rgb
                // since those methods are faster than building a map. This mainly offers big speed ups for indexed
                // and alternate colour spaces.
                byte[] colorMap = GetColorMap(bpc);
                int srcLen = comps8 != null ? comps8.Length : comps16.Length;

                if (!needsResizing)
                {
                    // Fill in the RGB values directly into dest.
                    int destPos = 0;
                    for (int i = 0; i < count; ++i)
                    {
                        int key = (i < srcLen ? (comps8 != null ? comps8[i] : comps16[i]) : -1) * 3;
                        if (key >= 0 && key + 2 < colorMap.Length)
                        {
                            dest[destPos++] = colorMap[key];
                            dest[destPos++] = colorMap[key + 1];
                            dest[destPos++] = colorMap[key + 2];
                        }
                        else
                        {
                            dest[destPos++] = 0;
                            dest[destPos++] = 0;
                            dest[destPos++] = 0;
                        }
                        destPos += alpha01;
                    }
                }
                else
                {
                    rgbBuf = new byte[count * 3];
                    int rgbPos = 0;
                    for (int i = 0; i < count; ++i)
                    {
                        int key = (i < srcLen ? (comps8 != null ? comps8[i] : comps16[i]) : -1) * 3;
                        if (key >= 0 && key + 2 < colorMap.Length)
                        {
                            rgbBuf[rgbPos++] = colorMap[key];
                            rgbBuf[rgbPos++] = colorMap[key + 1];
                            rgbBuf[rgbPos++] = colorMap[key + 2];
                        }
                        else
                        {
                            rgbPos += 3;
                        }
                    }
                }
            }
            else if (!needsResizing)
            {
                // Fill in the RGB values directly into dest.
                if (comps8 != null) GetRgbBuffer(comps8, 0, width * actualHeight, dest, 0, bpc, alpha01);
                else GetRgbBuffer(comps16, 0, width * actualHeight, dest, 0, bpc, alpha01);
            }
            else
            {
                rgbBuf = new byte[count * 3];
                if (comps8 != null) GetRgbBuffer(comps8, 0, count, rgbBuf, 0, bpc, 0);
                else GetRgbBuffer(comps16, 0, count, rgbBuf, 0, bpc, 0);
            }

            if (rgbBuf != null)
            {
                if (needsResizing)
                {
                    ColorSpaceHelpers.ResizeRgbImage(rgbBuf, dest, originalWidth, originalHeight, width, height, alpha01);
                }
                else
                {
                    int destPos = 0, rgbPos = 0;
                    for (int i = 0, ii = width * actualHeight; i < ii; i++)
                    {
                        if (rgbPos + 2 < rgbBuf.Length)
                        {
                            dest[destPos++] = rgbBuf[rgbPos++];
                            dest[destPos++] = rgbBuf[rgbPos++];
                            dest[destPos++] = rgbBuf[rgbPos++];
                        }
                        else
                        {
                            dest[destPos++] = 0;
                            dest[destPos++] = 0;
                            dest[destPos++] = 0;
                            rgbPos += 3;
                        }
                        destPos += alpha01;
                    }
                }
            }
        }

        /// <summary>
        /// True if the colour space has components in the default range [0, 1]: all spaces except Lab
        /// ([0,100], [-128,127], [-128,127]).
        /// </summary>
        public virtual bool UsesZeroToOneRange
        {
            get { return true; }
        }

        /// <summary>
        /// Checks if a decode map matches the default decode map for a colour space: two values per component, e.g.
        /// [0, 1, 0, 1, 0, 1] for RGB. Does not handle Lab, Indexed or Pattern decode maps. A null decode map, or one
        /// that is too short, counts as the default; a too long one is compared up to the expected length.
        /// </summary>
        /// <param name="decode">Decode map (usually from an image).</param>
        /// <param name="numComps">Number of components of the colour space.</param>
        public static bool IsDefaultDecodeMap(double[] decode, int numComps)
        {
            if (IsDefaultDecodeHelper(decode, numComps * 2)) return true;
            int len = numComps * 2;
            for (int i = 0; i < len; i += 2)
            {
                if (decode[i] != 0 || decode[i + 1] != 1) return false;
            }
            return true;
        }

        internal static bool IsDefaultDecodeHelper(double[] decode, int expectedLen)
        {
            if (decode == null) return true;
            int decodeLen = decode.Length;
            if (decodeLen < expectedLen)
            {
                PdfLog.Warn("Decode map length is too short.");
                return true;
            }
            if (decodeLen > expectedLen) PdfLog.Information("Truncating too long decode map.");
            return false;
        }
    }

    internal static class ColorSpaceHelpers
    {
        /// <summary>Resizes an RGB image with 3 components (nearest neighbour). <paramref name="alpha01"/> is the size reserved for alpha.</summary>
        internal static void ResizeRgbImage(byte[] src, byte[] dest, int w1, int h1, int w2, int h2, int alpha01)
        {
            const int Components = 3;
            alpha01 = alpha01 != 1 ? 0 : alpha01;
            double xRatio = (double)w1 / w2;
            double yRatio = (double)h1 / h2;
            int newIndex = 0;
            var xScaled = new int[w2];
            long w1Scanline = (long)w1 * Components;

            for (int i = 0; i < w2; i++) xScaled[i] = (int)Math.Floor(i * xRatio) * Components;
            for (int i = 0; i < h2; i++)
            {
                long py = (long)Math.Floor(i * yRatio) * w1Scanline;
                for (int j = 0; j < w2; j++)
                {
                    long oldIndex = py + xScaled[j];
                    if (oldIndex >= 0 && oldIndex + 2 < src.Length)
                    {
                        dest[newIndex++] = src[oldIndex];
                        dest[newIndex++] = src[oldIndex + 1];
                        dest[newIndex++] = src[oldIndex + 2];
                    }
                    else
                    {
                        dest[newIndex++] = 0;
                        dest[newIndex++] = 0;
                        dest[newIndex++] = 0;
                    }
                    newIndex += alpha01;
                }
            }
        }

        /// <summary>Resizes an RGBA image (4 components); with <paramref name="alpha01"/> == 1 the RGB bytes are ORed into <paramref name="dest"/>.</summary>
        internal static void ResizeRgbaImage(byte[] src, byte[] dest, int w1, int h1, int w2, int h2, int alpha01)
        {
            double xRatio = (double)w1 / w2;
            double yRatio = (double)h1 / h2;
            int newIndex = 0;
            var xScaled = new int[w2];
            const int Components = 4;
            long w1Scanline = (long)w1 * Components;

            for (int i = 0; i < w2; i++) xScaled[i] = (int)Math.Floor(i * xRatio) * Components;
            if (alpha01 == 1)
            {
                // pdf.js ORs the 32-bit pixels masked to RGB (0x00ffffff on little-endian machines).
                for (int i = 0; i < h2; i++)
                {
                    long row = (long)Math.Floor(i * yRatio) * w1Scanline;
                    for (int j = 0; j < w2; j++)
                    {
                        long oldIndex = row + xScaled[j];
                        if (oldIndex >= 0 && oldIndex + 2 < src.Length)
                        {
                            dest[newIndex] |= src[oldIndex];
                            dest[newIndex + 1] |= src[oldIndex + 1];
                            dest[newIndex + 2] |= src[oldIndex + 2];
                        }
                        newIndex += 4;
                    }
                }
            }
            else
            {
                for (int i = 0; i < h2; i++)
                {
                    long row = (long)Math.Floor(i * yRatio) * w1Scanline;
                    for (int j = 0; j < w2; j++)
                    {
                        long oldIndex = row + xScaled[j];
                        if (oldIndex >= 0 && oldIndex + 2 < src.Length)
                        {
                            dest[newIndex++] = src[oldIndex];
                            dest[newIndex++] = src[oldIndex + 1];
                            dest[newIndex++] = src[oldIndex + 2];
                        }
                        else
                        {
                            newIndex += 3;
                        }
                    }
                }
            }
        }

        internal static void CopyRgbaImage(byte[] src, byte[] dest, int alpha01)
        {
            if (alpha01 == 1)
            {
                int n = Math.Min(src.Length, dest.Length) / 4 * 4;
                for (int i = 0; i < n; i += 4)
                {
                    dest[i] |= src[i];
                    dest[i + 1] |= src[i + 1];
                    dest[i + 2] |= src[i + 2];
                }
            }
            else
            {
                int j = 0;
                for (int i = 0, ii = src.Length; i + 2 < ii; i += 4)
                {
                    dest[j++] = src[i];
                    dest[j++] = src[i + 1];
                    dest[j++] = src[i + 2];
                }
            }
        }
    }
}
