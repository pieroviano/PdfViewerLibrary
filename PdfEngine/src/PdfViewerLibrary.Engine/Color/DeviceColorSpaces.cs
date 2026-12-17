// Ported from pdf.js src/core/colorspace.js (DeviceGrayCS, DeviceRgbCS, DeviceRgbaCS, DeviceCmykCS; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    /// <summary>The default colour is {0}.</summary>
    public sealed class DeviceGrayCS : ColorSpace
    {
        public DeviceGrayCS() : base("DeviceGray", 1) { }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            byte c = JsMath.ToUint8Clamped(Sample(src, srcOffset) * 255);
            dest[destOffset] = dest[destOffset + 1] = dest[destOffset + 2] = c;
        }

        private static double Sample(double[] src, int i)
        {
            return (uint)i < (uint)src.Length ? src[i] : double.NaN;
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 255.0 / ((1 << bits) - 1);
            int j = srcOffset, q = destOffset;
            for (int i = 0; i < count; ++i)
            {
                byte c = JsMath.ToUint8Clamped(scale * Sample(src, j++));
                dest[q++] = c;
                dest[q++] = c;
                dest[q++] = c;
                q += alpha01;
            }
        }

        public override void GetRgbBuffer(byte[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 255.0 / ((1 << bits) - 1);
            int j = srcOffset, q = destOffset;
            for (int i = 0; i < count; ++i)
            {
                byte c = (uint)j < (uint)src.Length ? JsMath.ToUint8Clamped(scale * src[j]) : (byte)0;
                j++;
                dest[q++] = c;
                dest[q++] = c;
                dest[q++] = c;
                q += alpha01;
            }
        }
    }

    /// <summary>The default colour is {0, 0, 0}.</summary>
    public sealed class DeviceRgbCS : ColorSpace
    {
        public DeviceRgbCS() : base("DeviceRGB", 3) { }

        private static double Sample(double[] src, int i)
        {
            return (uint)i < (uint)src.Length ? src[i] : double.NaN;
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            dest[destOffset] = JsMath.ToUint8Clamped(Sample(src, srcOffset) * 255);
            dest[destOffset + 1] = JsMath.ToUint8Clamped(Sample(src, srcOffset + 1) * 255);
            dest[destOffset + 2] = JsMath.ToUint8Clamped(Sample(src, srcOffset + 2) * 255);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 255.0 / ((1 << bits) - 1);
            int j = srcOffset, q = destOffset;
            for (int i = 0; i < count; ++i)
            {
                dest[q++] = JsMath.ToUint8Clamped(scale * Sample(src, j++));
                dest[q++] = JsMath.ToUint8Clamped(scale * Sample(src, j++));
                dest[q++] = JsMath.ToUint8Clamped(scale * Sample(src, j++));
                q += alpha01;
            }
        }

        public override void GetRgbBuffer(byte[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            if (bits == 8 && alpha01 == 0)
            {
                int n = Math.Max(Math.Min(count * 3, src.Length - srcOffset), 0);
                if (n > 0) Buffer.BlockCopy(src, srcOffset, dest, destOffset, n);
                for (int i = n; i < count * 3; i++) dest[destOffset + i] = 0;
                return;
            }
            double scale = 255.0 / ((1 << bits) - 1);
            int j = srcOffset, q = destOffset;
            for (int i = 0; i < count; ++i)
            {
                for (int c = 0; c < 3; c++)
                {
                    dest[q++] = (uint)j < (uint)src.Length ? JsMath.ToUint8Clamped(scale * src[j]) : (byte)0;
                    j++;
                }
                q += alpha01;
            }
        }

        public override bool IsPassthrough(int bits)
        {
            return bits == 8;
        }
    }

    /// <summary>The default colour is {0, 0, 0, 1}. Only usable for image data (<see cref="FillRgb(byte[], int, int, int, int, int, int, byte[], int)"/>).</summary>
    public sealed class DeviceRgbaCS : ColorSpace
    {
        public DeviceRgbaCS() : base("DeviceRGBA", 4) { }

        public override bool IsPassthrough(int bits)
        {
            return bits == 8;
        }

        protected override void FillRgbCore(byte[] dest, int originalWidth, int originalHeight, int width, int height,
            int actualHeight, int bpc, byte[] comps8, ushort[] comps16, int alpha01)
        {
            if (comps8 == null)
            {
                comps8 = new byte[comps16.Length];
                for (int i = 0; i < comps8.Length; i++) comps8[i] = (byte)Math.Min((int)comps16[i], 255);
            }
            if (originalHeight != height || originalWidth != width)
            {
                ColorSpaceHelpers.ResizeRgbaImage(comps8, dest, originalWidth, originalHeight, width, height, alpha01);
            }
            else
            {
                ColorSpaceHelpers.CopyRgbaImage(comps8, dest, alpha01);
            }
        }
    }

    /// <summary>The default colour is {0, 0, 0, 1}. Uses pdf.js's polynomial approximation of the US Web Coated (SWOP) profile.</summary>
    public sealed class DeviceCmykCS : ColorSpace
    {
        public DeviceCmykCS() : base("DeviceCMYK", 4) { }

        private static double Sample(double[] src, int i)
        {
            return (uint)i < (uint)src.Length ? src[i] : double.NaN;
        }

        // The coefficients below was found using numerical analysis: the method of steepest descent for the
        // sum((f_i - color_value_i)^2) for r/g/b colors, where color_value is the tabular value from the table of
        // sampled RGB colors from CMYK US Web Coated (SWOP) colorspace, and f_i is the corresponding CMYK color
        // conversion using the estimation below:
        //   f(A, B,.. N) = Acc+Bcm+Ccy+Dck+c+Fmm+Gmy+Hmk+Im+Jyy+Kyk+Ly+Mkk+Nk+255
        private static void ToRgb(double c, double m, double y, double k, byte[] dest, int destOffset)
        {
            dest[destOffset] = JsMath.ToUint8Clamped(
                255 +
                c *
                    (-4.387332384609988 * c +
                     54.48615194189176 * m +
                     18.82290502165302 * y +
                     212.25662451639585 * k +
                     -285.2331026137004) +
                m *
                    (1.7149763477362134 * m -
                     5.6096736904047315 * y +
                     -17.873870861415444 * k -
                     5.497006427196366) +
                y *
                    (-2.5217340131683033 * y - 21.248923337353073 * k + 17.5119270841813) +
                k * (-21.86122147463605 * k - 189.48180835922747));

            dest[destOffset + 1] = JsMath.ToUint8Clamped(
                255 +
                c *
                    (8.841041422036149 * c +
                     60.118027045597366 * m +
                     6.871425592049007 * y +
                     31.159100130055922 * k +
                     -79.2970844816548) +
                m *
                    (-15.310361306967817 * m +
                     17.575251261109482 * y +
                     131.35250912493976 * k -
                     190.9453302588951) +
                y * (4.444339102852739 * y + 9.8632861493405 * k - 24.86741582555878) +
                k * (-20.737325471181034 * k - 187.80453709719578));

            dest[destOffset + 2] = JsMath.ToUint8Clamped(
                255 +
                c *
                    (0.8842522430003296 * c +
                     8.078677503112928 * m +
                     30.89978309703729 * y -
                     0.23883238689178934 * k +
                     -14.183576799673286) +
                m *
                    (10.49593273432072 * m +
                     63.02378494754052 * y +
                     50.606957656360734 * k -
                     112.23884253719248) +
                y *
                    (0.03296041114873217 * y +
                     115.60384449646641 * k +
                     -193.58209356861505) +
                k * (-22.33816807309886 * k - 180.12613974708367));
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            ToRgb(Sample(src, srcOffset), Sample(src, srcOffset + 1), Sample(src, srcOffset + 2), Sample(src, srcOffset + 3),
                dest, destOffset);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 1.0 / ((1 << bits) - 1);
            for (int i = 0; i < count; i++)
            {
                ToRgb(Sample(src, srcOffset) * scale, Sample(src, srcOffset + 1) * scale, Sample(src, srcOffset + 2) * scale,
                    Sample(src, srcOffset + 3) * scale, dest, destOffset);
                srcOffset += 4;
                destOffset += 3 + alpha01;
            }
        }

        public override void GetRgbBuffer(byte[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 1.0 / ((1 << bits) - 1);
            for (int i = 0; i < count; i++)
            {
                if (srcOffset >= 0 && srcOffset + 3 < src.Length)
                {
                    ToRgb(src[srcOffset] * scale, src[srcOffset + 1] * scale, src[srcOffset + 2] * scale,
                        src[srcOffset + 3] * scale, dest, destOffset);
                }
                else
                {
                    // Missing samples are NaN in pdf.js, which stores as 0.
                    dest[destOffset] = dest[destOffset + 1] = dest[destOffset + 2] = 0;
                }
                srcOffset += 4;
                destOffset += 3 + alpha01;
            }
        }
    }
}
