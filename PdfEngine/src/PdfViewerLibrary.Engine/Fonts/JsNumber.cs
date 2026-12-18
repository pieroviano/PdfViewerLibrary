// Helpers reproducing JavaScript number semantics needed by the CFF and Type 1 font code
// (Number.prototype.toString, parseFloat, parseInt, ToInt32, Math.round).
// Written for the port of pdf.js src/core/cff_parser.js and type1_parser.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Fonts
{
    internal static class JsNumber
    {
        private static readonly Regex FloatPrefix = new Regex(@"^[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?", RegexOptions.CultureInvariant);
        private static readonly Regex IntPrefix = new Regex(@"^[+-]?\d+", RegexOptions.CultureInvariant);

        /// <summary>JS <c>ToInt32</c>: truncation modulo 2^32.</summary>
        public static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = d < 0 ? Math.Ceiling(d) : Math.Floor(d);
            if (d >= -2147483648.0 && d <= 2147483647.0) return (int)d;
            double m = d % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(uint)m);
        }

        /// <summary>JS <c>Math.round</c> (ties toward +Infinity).</summary>
        public static double Round(double d)
        {
            return Math.Floor(d + 0.5);
        }

        /// <summary>JS <c>parseFloat</c>: the longest valid decimal prefix, NaN when there is none.</summary>
        public static double ParseFloat(string s)
        {
            if (s == null) return double.NaN;
            s = s.TrimStart(' ', '\t', '\r', '\n', '\f', '\v', '\u00a0', '\ufeff');
            if (s.StartsWith("Infinity", StringComparison.Ordinal) || s.StartsWith("+Infinity", StringComparison.Ordinal)) return double.PositiveInfinity;
            if (s.StartsWith("-Infinity", StringComparison.Ordinal)) return double.NegativeInfinity;
            Match m = FloatPrefix.Match(s);
            if (!m.Success) return double.NaN;
            double result;
            if (double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return result;
            return double.NaN;
        }

        /// <summary>JS <c>parseInt(s, 10) | 0</c>.</summary>
        public static int ParseIntTruncated(string s)
        {
            if (s == null) return 0;
            s = s.TrimStart(' ', '\t', '\r', '\n', '\f', '\v', '\u00a0', '\ufeff');
            Match m = IntPrefix.Match(s);
            if (!m.Success) return 0;
            double result;
            if (double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) return ToInt32(result);
            return 0;
        }

        /// <summary>JS <c>Number.prototype.toString()</c> (shortest round-trip digits, JS exponent rules).</summary>
        public static string ToString(double d)
        {
            if (double.IsNaN(d)) return "NaN";
            if (d == 0) return "0";
            if (double.IsPositiveInfinity(d)) return "Infinity";
            if (double.IsNegativeInfinity(d)) return "-Infinity";
            bool negative = d < 0;
            if (negative) d = -d;

            // Shortest digit string that round-trips.
            string digits = null;
            int exp10 = 0;
            for (int p = 1; p <= 17; p++)
            {
                string s = d.ToString("E" + (p - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                double back = double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (back == d || p == 17)
                {
                    int e = s.IndexOf('E');
                    exp10 = int.Parse(s.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
                    digits = s.Substring(0, e).Replace(".", "").TrimEnd('0');
                    if (digits.Length == 0) digits = "0";
                    break;
                }
            }
            int k = digits.Length;
            int n = exp10 + 1; // the value is 0.digits * 10^n
            var sb = new StringBuilder();
            if (negative) sb.Append('-');
            if (k <= n && n <= 21)
            {
                sb.Append(digits).Append('0', n - k);
            }
            else if (0 < n && n <= 21)
            {
                sb.Append(digits, 0, n).Append('.').Append(digits, n, k - n);
            }
            else if (-6 < n && n <= 0)
            {
                sb.Append("0.").Append('0', -n).Append(digits);
            }
            else
            {
                int e = n - 1;
                sb.Append(digits[0]);
                if (k > 1) sb.Append('.').Append(digits, 1, k - 1);
                sb.Append('e').Append(e < 0 ? '-' : '+').Append(Math.Abs(e).ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
