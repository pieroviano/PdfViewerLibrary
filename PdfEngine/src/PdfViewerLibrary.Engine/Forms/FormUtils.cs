// Ported from pdf.js src/core/core_utils.js (numberToString, getRotationMatrix, getModificationDate, getParentToUpdate),
// src/core/string_utils.js (stringToAsciiOrUTF16BE, stringToUTF16String, stringToUTF16HexString, isAscii) and
// src/shared/util.js (LINE_FACTOR, LINE_DESCENT_FACTOR, BASELINE_FACTOR) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: nothing of the functions listed; the other helpers of the files are not needed by the form code.
using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>Small helpers shared by the form appearance and saving code (all follow the pdf.js functions of the same name).</summary>
    internal static class FormUtils
    {
        public const double LineFactor = 1.35;
        public const double LineDescentFactor = 0.35;
        public const double BaselineFactor = LineDescentFactor / LineFactor;

        /// <summary>pdf.js numberToString: integers as they are, else at most two decimals without trailing zeros.</summary>
        public static string NumberToString(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return JsNumber.ToString(value);
            if (value == Math.Floor(value)) return JsNumber.ToString(value);

            double rounded = JsNumber.Round(value * 100);
            if (rounded % 100 == 0) return JsNumber.ToString(rounded / 100);
            return rounded % 10 == 0 ? ToFixed(value, 1) : ToFixed(value, 2);
        }

        /// <summary>JS <c>Number.prototype.toFixed</c> for |value| &lt; 1e21: the exact decimal expansion rounded half up.</summary>
        public static string ToFixed(double value, int digits)
        {
            bool negative = value < 0;
            long bits = BitConverter.DoubleToInt64Bits(Math.Abs(value));
            int exp = (int)((bits >> 52) & 0x7ff);
            long man = bits & 0xfffffffffffffL;
            if (exp == 0) exp = 1; else man |= 1L << 52;
            int e = exp - 1075;
            BigInteger scale = BigInteger.Pow(10, digits);
            BigInteger n;
            if (e >= 0)
            {
                n = (new BigInteger(man) << e) * scale;
            }
            else
            {
                BigInteger num = new BigInteger(man) * scale;
                BigInteger den = BigInteger.One << -e;
                n = (num * 2 + den) / (den * 2);
            }
            string s = n.ToString(CultureInfo.InvariantCulture);
            if (s.Length < digits + 1) s = new string('0', digits + 1 - s.Length) + s;
            string result = s.Substring(0, s.Length - digits) + "." + s.Substring(s.Length - digits);
            // -0.001.toFixed(2) is "-0.00" in JS: the sign is kept for any negative value.
            return negative ? "-" + result : result;
        }

        /// <summary>pdf.js getRotationMatrix: the matrix of a 90, 180 or 270 degree rotation of a width x height box.</summary>
        public static double[] GetRotationMatrix(int rotation, double width, double height)
        {
            switch (rotation)
            {
                case 90: return new double[] { 0, 1, -1, 0, width, 0 };
                case 180: return new double[] { -1, 0, 0, -1, width, height };
                case 270: return new double[] { 0, -1, 1, 0, 0, height };
                default: throw new ArgumentException("Invalid rotation");
            }
        }

        public static readonly double[] IdentityMatrix = { 1, 0, 0, 1, 0, 0 };

        /// <summary>pdf.js getModificationDate (UTC, "yyyyMMddHHmmss").</summary>
        public static string GetModificationDate(DateTime date)
        {
            date = date.ToUniversalTime();
            return date.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        }

        public static bool IsAscii(string str)
        {
            if (str == null) return false;
            foreach (char c in str) if (c > 0x7F) return false;
            return true;
        }

        /// <summary>pdf.js stringToAsciiOrUTF16BE: ASCII text as it is, anything else as UTF-16BE with a byte order mark.</summary>
        public static string StringToAsciiOrUtf16BE(string str)
        {
            return str == null || IsAscii(str) ? str : StringToUtf16String(str, true);
        }

        public static string StringToUtf16String(string str, bool bigEndian)
        {
            var sb = new StringBuilder(str.Length * 2 + 2);
            if (bigEndian) sb.Append("\xFE\xFF");
            foreach (char c in str)
            {
                sb.Append((char)((c >> 8) & 0xff));
                sb.Append((char)(c & 0xff));
            }
            return sb.ToString();
        }

        /// <summary>pdf.js stringToUTF16HexString.</summary>
        public static string StringToUtf16HexString(string str)
        {
            var sb = new StringBuilder(str.Length * 4);
            foreach (char c in str)
            {
                sb.Append(((c >> 8) & 0xff).ToString("x2", CultureInfo.InvariantCulture));
                sb.Append((c & 0xff).ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>pdf.js getParentToUpdate: the nearest ancestor that has a /T (the field dictionary), or null for the dictionary itself.</summary>
        public static Dict GetParentToUpdate(Dict dict, Ref reference, IXRef xref, out Ref parentRef)
        {
            var visited = new RefSet();
            Dict firstDict = dict;
            parentRef = null;
            while (dict != null && !(reference != null && visited.Has(reference)))
            {
                if (reference != null) visited.Put(reference);
                if (dict.Has("T")) break;
                reference = dict.GetRaw("Parent") as Ref;
                if (reference == null) return null;
                dict = xref.Fetch(reference) as Dict;
            }
            if (dict != null && !ReferenceEquals(dict, firstDict))
            {
                parentRef = reference;
                return dict;
            }
            return null;
        }

        /// <summary>A PDF string/name array of doubles to a Latin-1 number, 0 for anything that is not a number.</summary>
        public static double[] ToDoubles(System.Collections.Generic.IList<object> args)
        {
            var result = new double[args == null ? 0 : args.Count];
            for (int i = 0; i < result.Length; i++) result[i] = PdfNumber.IsNumber(args[i]) ? PdfNumber.ToDouble(args[i]) : 0;
            return result;
        }
    }
}
