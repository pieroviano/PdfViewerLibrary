// Ported from pdf.js src/core/colorspace.js (IndexedCS, AlternateCS, PatternCS; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    /// <summary>
    /// Alternate colour space handles both Separation and DeviceN colour spaces. A Separation colour space is
    /// actually just a DeviceN with one colour component. Both use a tinting function to convert colours to a base
    /// colour space. The default colour is 1 in every component.
    /// </summary>
    public sealed class AlternateCS : ColorSpace
    {
        public AlternateCS(int numComps, ColorSpace baseCS, PdfFunction tintFn)
            : base("Alternate", numComps)
        {
            // A Pattern (or missing) base has no components to tint into.
            if (baseCS == null || baseCS.NumComps < 1) throw new FormatError("Invalid alternate color space.");
            Base = baseCS;
            TintFn = tintFn;
        }

        public ColorSpace Base { get; private set; }
        public PdfFunction TintFn { get; private set; }

        // pdf.js stores the tinted values in Float32Arrays.
        private static void RoundToFloat(double[] a, int offset, int count)
        {
            for (int i = 0; i < count; i++) a[offset + i] = (float)a[offset + i];
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            var tmpBuf = new double[Base.NumComps];
            TintFn.Invoke(src, srcOffset, tmpBuf, 0);
            RoundToFloat(tmpBuf, 0, tmpBuf.Length);
            Base.GetRgbItem(tmpBuf, 0, dest, destOffset);
        }

        public override void GetRgbItems(double[] src, int count, byte[] dest, int destOffset, int alpha01)
        {
            int baseNumComps = Base.NumComps;
            // Tint first so the base colour space can convert the batch at once.
            var tinted = new double[count * baseNumComps];

            for (int i = 0, srcOffset = 0, tintedOffset = 0; i < count; i++)
            {
                TintFn.Invoke(src, srcOffset, tinted, tintedOffset);
                srcOffset += NumComps;
                tintedOffset += baseNumComps;
            }
            RoundToFloat(tinted, 0, tinted.Length);
            Base.GetRgbItems(tinted, count, dest, destOffset, alpha01);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 1.0 / ((1 << bits) - 1);
            int baseNumComps = Base.NumComps;
            bool usesZeroToOneRange = Base.UsesZeroToOneRange;
            bool isPassthrough = (Base.IsPassthrough(8) || !usesZeroToOneRange) && alpha01 == 0;
            int pos = isPassthrough ? destOffset : 0;
            byte[] baseBuf = isPassthrough ? dest : new byte[baseNumComps * count];
            int numComps = NumComps;

            var scaled = new double[numComps];
            var tinted = new double[baseNumComps];

            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < numComps; j++)
                {
                    scaled[j] = (float)(ColorMath.Sample(src, srcOffset++) * scale);
                }
                TintFn.Invoke(scaled, 0, tinted, 0);
                RoundToFloat(tinted, 0, baseNumComps);
                if (usesZeroToOneRange)
                {
                    for (int j = 0; j < baseNumComps; j++) baseBuf[pos++] = JsMath.ToUint8Clamped(tinted[j] * 255);
                }
                else
                {
                    Base.GetRgbItem(tinted, 0, baseBuf, pos);
                    pos += baseNumComps;
                }
            }

            if (!isPassthrough)
            {
                Base.GetRgbBuffer(baseBuf, 0, count, dest, destOffset, 8, alpha01);
            }
        }
    }

    public sealed class PatternCS : ColorSpace
    {
        /// <param name="baseCS">The underlying colour space of an uncoloured pattern, or null.</param>
        public PatternCS(ColorSpace baseCS)
            : base("Pattern", -1)
        {
            Base = baseCS;
        }

        public ColorSpace Base { get; private set; }

        public override bool IsDefaultDecode(double[] decode, int bpc)
        {
            throw new InvalidOperationException("Should not call PatternCS.IsDefaultDecode");
        }
    }

    /// <summary>The default colour is {0}.</summary>
    public sealed class IndexedCS : ColorSpace
    {
        private readonly byte[] _rgbLookup;

        /// <param name="lookup">The lookup table: a <see cref="BaseStream"/> or a Latin-1 string.</param>
        public IndexedCS(ColorSpace baseCS, int highVal, object lookup)
            : base("Indexed", 1)
        {
            // The specification allows 255; larger tables are tolerated up to the 16-bit range.
            if (baseCS == null || baseCS.NumComps < 1) throw new FormatError("Invalid Indexed base color space.");
            if (highVal < 0 || highVal > 0xFFFF) throw new FormatError("Invalid Indexed hival: " + highVal);
            HighVal = highVal;

            int count = highVal + 1;
            int length = baseCS.NumComps * count;
            var palette = new byte[length];

            var stream = lookup as BaseStream;
            var str = lookup as string;
            if (stream != null)
            {
                byte[] bytes = stream.GetBytes(length);
                Buffer.BlockCopy(bytes, 0, palette, 0, Math.Min(bytes.Length, length));
            }
            else if (str != null)
            {
                for (int i = 0; i < length && i < str.Length; ++i) palette[i] = (byte)str[i];
            }
            else
            {
                throw new FormatError("IndexedCS - unrecognized lookup table: " + (lookup == null ? "undefined" : lookup.ToString()));
            }

            _rgbLookup = new byte[count * 3];
            baseCS.GetRgbBuffer(palette, 0, count, _rgbLookup, 0, 8, 0);
        }

        public int HighVal { get; private set; }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            double idx = JsMath.Clamp(JsMath.Round(ColorMath.Sample(src, srcOffset)), 0, HighVal);
            if (double.IsNaN(idx))
            {
                dest[destOffset] = dest[destOffset + 1] = dest[destOffset + 2] = 0;
                return;
            }
            int pos = (int)idx * 3;
            dest[destOffset] = _rgbLookup[pos];
            dest[destOffset + 1] = _rgbLookup[pos + 1];
            dest[destOffset + 2] = _rgbLookup[pos + 2];
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            int highVal = HighVal;
            for (int i = 0; i < count; ++i)
            {
                double idx = JsMath.Clamp(JsMath.Round(ColorMath.Sample(src, srcOffset++)), 0, highVal);
                if (double.IsNaN(idx))
                {
                    dest[destOffset++] = 0;
                    dest[destOffset++] = 0;
                    dest[destOffset++] = 0;
                }
                else
                {
                    int pos = (int)idx * 3;
                    dest[destOffset++] = _rgbLookup[pos];
                    dest[destOffset++] = _rgbLookup[pos + 1];
                    dest[destOffset++] = _rgbLookup[pos + 2];
                }
                destOffset += alpha01;
            }
        }

        public override void GetRgbBuffer(byte[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            int highVal = HighVal;
            for (int i = 0; i < count; ++i, ++srcOffset)
            {
                if ((uint)srcOffset < (uint)src.Length)
                {
                    int pos = Math.Min((int)src[srcOffset], highVal) * 3;
                    dest[destOffset++] = _rgbLookup[pos];
                    dest[destOffset++] = _rgbLookup[pos + 1];
                    dest[destOffset++] = _rgbLookup[pos + 2];
                }
                else
                {
                    dest[destOffset++] = 0;
                    dest[destOffset++] = 0;
                    dest[destOffset++] = 0;
                }
                destOffset += alpha01;
            }
        }

        public override bool IsDefaultDecode(double[] decode, int bpc)
        {
            if (IsDefaultDecodeHelper(decode, 2)) return true;
            if (bpc < 1)
            {
                PdfLog.Warn("Bits per component is not correct");
                return true;
            }
            return decode[0] == 0 && decode[1] == (1 << bpc) - 1;
        }
    }
}
