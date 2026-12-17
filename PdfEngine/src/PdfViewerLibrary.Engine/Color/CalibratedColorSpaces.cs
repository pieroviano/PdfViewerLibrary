// Ported from pdf.js src/core/colorspace.js (CalGrayCS, CalRGBCS, LabCS; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// CalRGBCS keeps pdf.js's Float32Array intermediates: values stored into them are rounded to float.
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    internal static class ColorMath
    {
        // Array element access with typed-array semantics: out of range reads give NaN.
        public static double At(double[] a, int i)
        {
            return (uint)i < (uint)a.Length ? a[i] : double.NaN;
        }

        public static double Sample(double[] src, int i)
        {
            return (uint)i < (uint)src.Length ? src[i] : double.NaN;
        }

        public static string Str(double d)
        {
            return d.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>CalGray: based on "PDF Reference, Sixth Ed", p.245. The default colour is {0}.</summary>
    public sealed class CalGrayCS : ColorSpace
    {
        private readonly double _xw, _yw, _zw;
        private readonly double _xb, _yb, _zb;
        private readonly double _g;

        /// <param name="gamma">The /Gamma value, or null / 0 / NaN when absent (pdf.js: <c>gamma || 1</c>).</param>
        public CalGrayCS(double[] whitePoint, double[] blackPoint, double? gamma)
            : base("CalGray", 1)
        {
            if (whitePoint == null)
            {
                throw new FormatError("WhitePoint missing - required for color space CalGray");
            }
            // Translate arguments to spec variables.
            _xw = ColorMath.At(whitePoint, 0);
            _yw = ColorMath.At(whitePoint, 1);
            _zw = ColorMath.At(whitePoint, 2);
            double xb = 0, yb = 0, zb = 0;
            if (blackPoint != null)
            {
                xb = ColorMath.At(blackPoint, 0);
                yb = ColorMath.At(blackPoint, 1);
                zb = ColorMath.At(blackPoint, 2);
            }
            double g = gamma.HasValue && gamma.Value != 0 && !double.IsNaN(gamma.Value) ? gamma.Value : 1;

            // Validate variables as per spec.
            if (_xw < 0 || _zw < 0 || _yw != 1)
            {
                throw new FormatError("Invalid WhitePoint components for " + Name + ", no fallback available");
            }

            if (xb < 0 || yb < 0 || zb < 0)
            {
                PdfLog.Information("Invalid BlackPoint for " + Name + ", falling back to default.");
                xb = yb = zb = 0;
            }

            if (xb != 0 || yb != 0 || zb != 0)
            {
                PdfLog.Warn(Name + ", BlackPoint: XB: " + ColorMath.Str(xb) + ", YB: " + ColorMath.Str(yb) + ", ZB: " +
                    ColorMath.Str(zb) + ", only default values are supported.");
            }

            if (g < 1)
            {
                PdfLog.Information("Invalid Gamma: " + ColorMath.Str(g) + " for " + Name + ", falling back to default.");
                g = 1;
            }
            _xb = xb;
            _yb = yb;
            _zb = zb;
            _g = g;
        }

        private void ToRgb(double src, byte[] dest, int destOffset, double scale)
        {
            // A represents a gray component of a calibrated gray space. A <---> AG in the spec.
            double a = src * scale;
            double ag = JsMath.Pow(a, _g);

            // Computes L as per spec (= YW * AG), except if other than default BlackPoint values are used.
            double l = _yw * ag;
            // http://www.poynton.com/notes/colour_and_gamma/ColorFAQ.html, Ch 4.
            // Convert values to rgb range [0, 255].
            byte val = JsMath.ToUint8Clamped(JsMath.Max(295.8 * JsMath.Pow(l, 0.3333333333333333) - 40.8, 0));
            dest[destOffset] = val;
            dest[destOffset + 1] = val;
            dest[destOffset + 2] = val;
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            ToRgb(ColorMath.Sample(src, srcOffset), dest, destOffset, 1);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 1.0 / ((1 << bits) - 1);
            for (int i = 0; i < count; ++i)
            {
                ToRgb(ColorMath.Sample(src, srcOffset), dest, destOffset, scale);
                srcOffset += 1;
                destOffset += 3 + alpha01;
            }
        }
    }

    /// <summary>CalRGB: based on "PDF Reference, Sixth Ed", p.247. The default colour is {0, 0, 0}.</summary>
    public sealed class CalRGBCS : ColorSpace
    {
        // See http://www.brucelindbloom.com/index.html?Eqn_ChromAdapt.html for these matrices.
        private static readonly float[] BradfordScaleMatrix =
        {
            0.8951f, 0.2664f, -0.1614f,
            -0.7502f, 1.7135f, 0.0367f,
            0.0389f, -0.0685f, 1.0296f
        };

        private static readonly float[] BradfordScaleInverseMatrix =
        {
            0.9869929f, -0.1470543f, 0.1599627f,
            0.4323053f, 0.5183603f, 0.0492912f,
            -0.0085287f, 0.0400428f, 0.9684867f
        };

        // See http://www.brucelindbloom.com/index.html?Eqn_RGB_XYZ_Matrix.html.
        private static readonly float[] SrgbD65XyzToRgbMatrix =
        {
            3.2404542f, -1.5371385f, -0.4985314f,
            -0.9692660f, 1.8760108f, 0.0415560f,
            0.0556434f, -0.2040259f, 1.0572252f
        };

        private static readonly double[] FlatWhitePointMatrix = { 1, 1, 1 };

        private static readonly double DecodeLConstant = Math.Pow((8.0 + 16) / 116, 3) / 8.0;

        // pdf.js keeps these as static Float32Arrays; per-thread here.
        [ThreadStatic] private static float[] _tempNormalize;
        [ThreadStatic] private static float[] _tempConvert1;
        [ThreadStatic] private static float[] _tempConvert2;

        private readonly double[] _whitePoint;
        private readonly double[] _blackPoint;
        private readonly double _gr, _gg, _gb;
        private readonly double _mxa, _mya, _mza, _mxb, _myb, _mzb, _mxc, _myc, _mzc;

        public CalRGBCS(double[] whitePoint, double[] blackPoint, double[] gamma, double[] matrix)
            : base("CalRGB", 3)
        {
            if (whitePoint == null)
            {
                throw new FormatError("WhitePoint missing - required for color space CalRGB");
            }
            // Translate arguments to spec variables.
            _whitePoint = whitePoint;
            double xw = ColorMath.At(whitePoint, 0), yw = ColorMath.At(whitePoint, 1), zw = ColorMath.At(whitePoint, 2);
            _blackPoint = blackPoint ?? new double[3];
            double xb = ColorMath.At(_blackPoint, 0), yb = ColorMath.At(_blackPoint, 1), zb = ColorMath.At(_blackPoint, 2);

            double[] g = gamma ?? new double[] { 1, 1, 1 };
            _gr = ColorMath.At(g, 0);
            _gg = ColorMath.At(g, 1);
            _gb = ColorMath.At(g, 2);
            double[] m = matrix ?? new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
            _mxa = ColorMath.At(m, 0);
            _mya = ColorMath.At(m, 1);
            _mza = ColorMath.At(m, 2);
            _mxb = ColorMath.At(m, 3);
            _myb = ColorMath.At(m, 4);
            _mzb = ColorMath.At(m, 5);
            _mxc = ColorMath.At(m, 6);
            _myc = ColorMath.At(m, 7);
            _mzc = ColorMath.At(m, 8);

            // Validate variables as per spec.
            if (xw < 0 || zw < 0 || yw != 1)
            {
                throw new FormatError("Invalid WhitePoint components for " + Name + ", no fallback available");
            }

            if (xb < 0 || yb < 0 || zb < 0)
            {
                PdfLog.Information("Invalid BlackPoint for " + Name + " [" + ColorMath.Str(xb) + ", " + ColorMath.Str(yb) +
                    ", " + ColorMath.Str(zb) + "], falling back to default.");
                _blackPoint = new double[3];
            }

            if (_gr < 0 || _gg < 0 || _gb < 0)
            {
                PdfLog.Information("Invalid Gamma [" + ColorMath.Str(_gr) + ", " + ColorMath.Str(_gg) + ", " +
                    ColorMath.Str(_gb) + "] for " + Name + ", falling back to default.");
                _gr = _gg = _gb = 1;
            }
        }

        public double[] WhitePoint { get { return _whitePoint; } }
        public double[] BlackPoint { get { return _blackPoint; } }

        // The results are stored into Float32Arrays in pdf.js: round to float.
        private static void MatrixProduct(float[] a, float[] b, float[] result)
        {
            result[0] = (float)((double)a[0] * b[0] + (double)a[1] * b[1] + (double)a[2] * b[2]);
            result[1] = (float)((double)a[3] * b[0] + (double)a[4] * b[1] + (double)a[5] * b[2]);
            result[2] = (float)((double)a[6] * b[0] + (double)a[7] * b[1] + (double)a[8] * b[2]);
        }

        private static void ToFlat(double[] sourceWhitePoint, float[] lms, float[] result)
        {
            result[0] = (float)((lms[0] * 1.0) / ColorMath.At(sourceWhitePoint, 0));
            result[1] = (float)((lms[1] * 1.0) / ColorMath.At(sourceWhitePoint, 1));
            result[2] = (float)((lms[2] * 1.0) / ColorMath.At(sourceWhitePoint, 2));
        }

        private static void ToD65(double[] sourceWhitePoint, float[] lms, float[] result)
        {
            const double D65X = 0.95047;
            const double D65Y = 1;
            const double D65Z = 1.08883;

            result[0] = (float)((lms[0] * D65X) / ColorMath.At(sourceWhitePoint, 0));
            result[1] = (float)((lms[1] * D65Y) / ColorMath.At(sourceWhitePoint, 1));
            result[2] = (float)((lms[2] * D65Z) / ColorMath.At(sourceWhitePoint, 2));
        }

        private static double SRgbTransferFunction(double color)
        {
            // See http://en.wikipedia.org/wiki/SRGB.
            if (color <= 0.0031308)
            {
                return JsMath.Clamp(12.92 * color, 0, 1);
            }
            // Optimization: if color is close enough to 1, skip calling the following transform since calling
            // Math.pow is expensive. If color is larger than the threshold, the final result is larger than 254.5.
            return color >= 0.99554525
                ? 1
                : JsMath.Clamp((1 + 0.055) * JsMath.Pow(color, 1 / 2.4) - 0.055, 0, 1);
        }

        private static double DecodeL(double l)
        {
            if (l < 0) return -DecodeL(-l);
            return l > 8.0 ? JsMath.Pow((l + 16) / 116, 3) : l * DecodeLConstant;
        }

        private static void CompensateBlackPoint(double[] sourceBlackPoint, float[] xyzFlat, float[] result)
        {
            // In case the blackPoint is already the default blackPoint then there is no need to do compensation.
            if (ColorMath.At(sourceBlackPoint, 0) == 0 && ColorMath.At(sourceBlackPoint, 1) == 0 &&
                ColorMath.At(sourceBlackPoint, 2) == 0)
            {
                result[0] = xyzFlat[0];
                result[1] = xyzFlat[1];
                result[2] = xyzFlat[2];
                return;
            }

            // For the blackPoint calculation details, please see
            // http://www.adobe.com/content/dam/Adobe/en/devnet/photoshop/sdk/AdobeBPC.pdf.
            // The destination blackPoint is the default blackPoint [0, 0, 0].
            double zeroDecodeL = DecodeL(0);

            double xDst = zeroDecodeL;
            double xSrc = DecodeL(ColorMath.At(sourceBlackPoint, 0));

            double yDst = zeroDecodeL;
            double ySrc = DecodeL(ColorMath.At(sourceBlackPoint, 1));

            double zDst = zeroDecodeL;
            double zSrc = DecodeL(ColorMath.At(sourceBlackPoint, 2));

            double xScale = (1 - xDst) / (1 - xSrc);
            double xOffset = 1 - xScale;

            double yScale = (1 - yDst) / (1 - ySrc);
            double yOffset = 1 - yScale;

            double zScale = (1 - zDst) / (1 - zSrc);
            double zOffset = 1 - zScale;

            result[0] = (float)(xyzFlat[0] * xScale + xOffset);
            result[1] = (float)(xyzFlat[1] * yScale + yOffset);
            result[2] = (float)(xyzFlat[2] * zScale + zOffset);
        }

        private static void NormalizeWhitePointToFlat(double[] sourceWhitePoint, float[] xyzIn, float[] result)
        {
            // In case the whitePoint is already flat then there is no need to do normalization.
            if (ColorMath.At(sourceWhitePoint, 0) == 1 && ColorMath.At(sourceWhitePoint, 2) == 1)
            {
                result[0] = xyzIn[0];
                result[1] = xyzIn[1];
                result[2] = xyzIn[2];
                return;
            }

            float[] lms = result;
            MatrixProduct(BradfordScaleMatrix, xyzIn, lms);

            float[] lmsFlat = _tempNormalize ?? (_tempNormalize = new float[3]);
            ToFlat(sourceWhitePoint, lms, lmsFlat);

            MatrixProduct(BradfordScaleInverseMatrix, lmsFlat, result);
        }

        private static void NormalizeWhitePointToD65(double[] sourceWhitePoint, float[] xyzIn, float[] result)
        {
            float[] lms = result;
            MatrixProduct(BradfordScaleMatrix, xyzIn, lms);

            float[] lmsD65 = _tempNormalize ?? (_tempNormalize = new float[3]);
            ToD65(sourceWhitePoint, lms, lmsD65);

            MatrixProduct(BradfordScaleInverseMatrix, lmsD65, result);
        }

        private void ToRgb(double srcA, double srcB, double srcC, byte[] dest, int destOffset, double scale)
        {
            // A, B and C represent a red, green and blue components of a calibrated rgb space.
            double a = JsMath.Clamp(srcA * scale, 0, 1);
            double b = JsMath.Clamp(srcB * scale, 0, 1);
            double c = JsMath.Clamp(srcC * scale, 0, 1);

            // A <---> AGR in the spec, B <---> BGG, C <---> CGB.
            double agr = a == 1 ? 1 : JsMath.Pow(a, _gr);
            double bgg = b == 1 ? 1 : JsMath.Pow(b, _gg);
            double cgb = c == 1 ? 1 : JsMath.Pow(c, _gb);

            // Computes intermediate variables L, M, N as per spec. To decode X, Y, Z values map L, M, N directly to them.
            double x = _mxa * agr + _mxb * bgg + _mxc * cgb;
            double y = _mya * agr + _myb * bgg + _myc * cgb;
            double z = _mza * agr + _mzb * bgg + _mzc * cgb;

            // The following calculations are based on this document:
            // http://www.adobe.com/content/dam/Adobe/en/devnet/photoshop/sdk/AdobeBPC.pdf.
            float[] xyz = _tempConvert1 ?? (_tempConvert1 = new float[3]);
            xyz[0] = (float)x;
            xyz[1] = (float)y;
            xyz[2] = (float)z;
            float[] xyzFlat = _tempConvert2 ?? (_tempConvert2 = new float[3]);

            NormalizeWhitePointToFlat(_whitePoint, xyz, xyzFlat);

            float[] xyzBlack = _tempConvert1;
            CompensateBlackPoint(_blackPoint, xyzFlat, xyzBlack);

            float[] xyzD65 = _tempConvert2;
            NormalizeWhitePointToD65(FlatWhitePointMatrix, xyzBlack, xyzD65);

            float[] srgb = _tempConvert1;
            MatrixProduct(SrgbD65XyzToRgbMatrix, xyzD65, srgb);

            // Convert the values to rgb range [0, 255].
            dest[destOffset] = JsMath.ToUint8Clamped(SRgbTransferFunction(srgb[0]) * 255);
            dest[destOffset + 1] = JsMath.ToUint8Clamped(SRgbTransferFunction(srgb[1]) * 255);
            dest[destOffset + 2] = JsMath.ToUint8Clamped(SRgbTransferFunction(srgb[2]) * 255);
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            ToRgb(ColorMath.Sample(src, srcOffset), ColorMath.Sample(src, srcOffset + 1), ColorMath.Sample(src, srcOffset + 2),
                dest, destOffset, 1);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double scale = 1.0 / ((1 << bits) - 1);
            for (int i = 0; i < count; ++i)
            {
                ToRgb(ColorMath.Sample(src, srcOffset), ColorMath.Sample(src, srcOffset + 1), ColorMath.Sample(src, srcOffset + 2),
                    dest, destOffset, scale);
                srcOffset += 3;
                destOffset += 3 + alpha01;
            }
        }
    }

    /// <summary>Lab: based on "PDF Reference, Sixth Ed", p.250. The default colour is {0, 0, 0}.</summary>
    public sealed class LabCS : ColorSpace
    {
        private readonly double _xw, _yw, _zw;
        private readonly double _amin, _amax, _bmin, _bmax;

        public LabCS(double[] whitePoint, double[] blackPoint, double[] range)
            : base("Lab", 3)
        {
            if (whitePoint == null)
            {
                throw new FormatError("WhitePoint missing - required for color space Lab");
            }
            // Translate args to spec variables.
            _xw = ColorMath.At(whitePoint, 0);
            _yw = ColorMath.At(whitePoint, 1);
            _zw = ColorMath.At(whitePoint, 2);
            double[] r = range ?? new double[] { -100, 100, -100, 100 };
            double amin = ColorMath.At(r, 0), amax = ColorMath.At(r, 1), bmin = ColorMath.At(r, 2), bmax = ColorMath.At(r, 3);

            // These are here just for completeness - the spec doesn't offer any formulas that use BlackPoint in Lab.
            double[] bp = blackPoint ?? new double[] { 0, 0, 0 };
            double xb = ColorMath.At(bp, 0), yb = ColorMath.At(bp, 1), zb = ColorMath.At(bp, 2);

            // Validate vars as per spec.
            if (_xw < 0 || _zw < 0 || _yw != 1)
            {
                throw new FormatError("Invalid WhitePoint components, no fallback available");
            }

            if (xb < 0 || yb < 0 || zb < 0)
            {
                PdfLog.Information("Invalid BlackPoint, falling back to default");
            }

            if (amin > amax || bmin > bmax)
            {
                PdfLog.Information("Invalid Range, falling back to defaults");
                amin = -100;
                amax = 100;
                bmin = -100;
                bmax = 100;
            }
            _amin = amin;
            _amax = amax;
            _bmin = bmin;
            _bmax = bmax;
        }

        // Function g(x) from spec.
        private static double FnG(double x)
        {
            return x >= 6.0 / 29 ? JsMath.Pow(x, 3) : (108.0 / 841) * (x - 4.0 / 29);
        }

        private static double Decode(double value, double high1, double low2, double high2)
        {
            return low2 + (value * (high2 - low2)) / high1;
        }

        // If decoding is needed maxVal should be 2^bits per component - 1.
        private void ToRgb(double ls, double @as, double bs, bool decode, double maxVal, byte[] dest, int destOffset)
        {
            // Lab input is in the range of [0, 100], [amin, amax], [bmin, bmax], not the usual [0, 1]. If a command
            // like setFillColor is used the src values will already be within the correct range. However, if we are
            // converting an image we have to map the values to the correct range given above.
            // Ls, as, bs <---> L*, a*, b* in the spec.
            if (decode)
            {
                ls = Decode(ls, maxVal, 0, 100);
                @as = Decode(@as, maxVal, _amin, _amax);
                bs = Decode(bs, maxVal, _bmin, _bmax);
            }

            // Adjust limits of 'as' and 'bs'.
            if (@as > _amax) @as = _amax;
            else if (@as < _amin) @as = _amin;
            if (bs > _bmax) bs = _bmax;
            else if (bs < _bmin) bs = _bmin;

            // Computes intermediate variables X, Y, Z as per spec.
            double m = (ls + 16) / 116;
            double l = m + @as / 500;
            double n = m - bs / 200;

            double x = _xw * FnG(l);
            double y = _yw * FnG(m);
            double z = _zw * FnG(n);

            double r, g, b;
            // Using different conversions for D50 and D65 white points, per http://www.color.org/srgb.pdf.
            if (_zw < 1)
            {
                // Assuming D50 (X=0.9642, Y=1.00, Z=0.8249).
                r = x * 3.1339 + y * -1.617 + z * -0.4906;
                g = x * -0.9785 + y * 1.916 + z * 0.0333;
                b = x * 0.072 + y * -0.229 + z * 1.4057;
            }
            else
            {
                // Assuming D65 (X=0.9505, Y=1.00, Z=1.0888).
                r = x * 3.2406 + y * -1.5372 + z * -0.4986;
                g = x * -0.9689 + y * 1.8758 + z * 0.0415;
                b = x * 0.0557 + y * -0.204 + z * 1.057;
            }
            // Convert the colour values to the [0, 255] range (clamping is automatic).
            dest[destOffset] = JsMath.ToUint8Clamped(Math.Sqrt(r) * 255);
            dest[destOffset + 1] = JsMath.ToUint8Clamped(Math.Sqrt(g) * 255);
            dest[destOffset + 2] = JsMath.ToUint8Clamped(Math.Sqrt(b) * 255);
        }

        public override void GetRgbItem(double[] src, int srcOffset, byte[] dest, int destOffset)
        {
            ToRgb(ColorMath.Sample(src, srcOffset), ColorMath.Sample(src, srcOffset + 1), ColorMath.Sample(src, srcOffset + 2),
                false, 0, dest, destOffset);
        }

        public override void GetRgbBuffer(double[] src, int srcOffset, int count, byte[] dest, int destOffset, int bits, int alpha01)
        {
            double maxVal = (1 << bits) - 1;
            for (int i = 0; i < count; i++)
            {
                ToRgb(ColorMath.Sample(src, srcOffset), ColorMath.Sample(src, srcOffset + 1), ColorMath.Sample(src, srcOffset + 2),
                    true, maxVal, dest, destOffset);
                srcOffset += 3;
                destOffset += 3 + alpha01;
            }
        }

        public override bool IsDefaultDecode(double[] decode, int bpc)
        {
            // Decoding is handled with the Lab conversion because of the strange ranges that are used.
            return true;
        }

        public override bool UsesZeroToOneRange
        {
            get { return false; }
        }
    }
}
