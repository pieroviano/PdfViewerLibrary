// Ported from pdf.js src/core/core_utils.js (getInheritableProperty, toRomanNumerals, isNumberArray,
// lookupNormalRect, recoverJsURL), src/shared/util.js (_isValidExplicitDest, createValidAbsoluteUrl,
// Util.normalizeRect/intersect) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>Result of <see cref="DocumentUtils.RecoverJsUrl"/>.</summary>
    public sealed class JsUrl
    {
        public string Url { get; set; }
        public bool NewWindow { get; set; }
    }

    public static class DocumentUtils
    {
        private static readonly string[] RomanNumberMap =
        {
            "", "C", "CC", "CCC", "CD", "D", "DC", "DCC", "DCCC", "CM",
            "", "X", "XX", "XXX", "XL", "L", "LX", "LXX", "LXXX", "XC",
            "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX"
        };

        private static readonly Regex JsUrlRegex = new Regex(
            "^\\s*(app\\.launchURL|window\\.open|xfa\\.host\\.gotoURL)\\((?:'|\")([^'\"]*)(?:'|\")(?:,\\s*([A-Za-z0-9_]+)\\)|\\))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// Walks /Parent links looking for <paramref name="key"/>. With <paramref name="stopWhenFound"/> the first
        /// value is returned; otherwise a <c>List&lt;object&gt;</c> of every value found (nearest first), or null.
        /// A missing key and an explicit PDF null are indistinguishable (see <see cref="Dict"/>).
        /// </summary>
        public static object GetInheritableProperty(Dict dict, string key, bool getArray = false, bool stopWhenFound = true)
        {
            List<object> values = null;
            var visited = new RefSet();

            while (dict != null && !(dict.ObjId != null && visited.Has(dict.ObjId)))
            {
                if (dict.ObjId != null) visited.Put(dict.ObjId);
                object value = getArray ? dict.GetArray(key) : dict.Get(key);
                if (value != null)
                {
                    if (stopWhenFound) return value;
                    if (values == null) values = new List<object>();
                    values.Add(value);
                }
                dict = dict.Get("Parent") as Dict;
            }
            return values;
        }

        /// <summary>Converts a positive integer to Roman numerals.</summary>
        public static string ToRomanNumerals(int number, bool lowerCase = false)
        {
            if (number <= 0) throw new ArgumentOutOfRangeException("number", "The number should be a positive integer.");
            var sb = new StringBuilder();
            sb.Append('M', number / 1000);
            sb.Append(RomanNumberMap[(number % 1000) / 100]);
            sb.Append(RomanNumberMap[10 + (number % 100) / 10]);
            sb.Append(RomanNumberMap[20 + number % 10]);
            string roman = sb.ToString();
            return lowerCase ? roman.ToLowerInvariant() : roman;
        }

        /// <summary>True for a list holding only numbers (and having <paramref name="len"/> items, when len >= 0).</summary>
        public static bool IsNumberArray(object arr, int len)
        {
            var list = arr as List<object>;
            if (list == null) return false;
            if (len >= 0 && list.Count != len) return false;
            foreach (object o in list)
            {
                if (!PdfNumber.IsNumber(o)) return false;
            }
            return true;
        }

        /// <summary>The normalised 4-number rectangle, or <paramref name="fallback"/> when invalid.</summary>
        public static double[] LookupNormalRect(object arr, double[] fallback)
        {
            if (!IsNumberArray(arr, 4)) return fallback;
            var l = (List<object>)arr;
            return NormalizeRect(new[]
            {
                PdfNumber.ToDouble(l[0]), PdfNumber.ToDouble(l[1]), PdfNumber.ToDouble(l[2]), PdfNumber.ToDouble(l[3])
            });
        }

        public static double[] NormalizeRect(double[] rect)
        {
            var r = (double[])rect.Clone();
            if (rect[0] > rect[2])
            {
                r[0] = rect[2];
                r[2] = rect[0];
            }
            if (rect[1] > rect[3])
            {
                r[1] = rect[3];
                r[3] = rect[1];
            }
            return r;
        }

        /// <summary>Intersection of two rectangles, or null when they do not intersect.</summary>
        public static double[] Intersect(double[] rect1, double[] rect2)
        {
            double xLow = Math.Max(Math.Min(rect1[0], rect1[2]), Math.Min(rect2[0], rect2[2]));
            double xHigh = Math.Min(Math.Max(rect1[0], rect1[2]), Math.Max(rect2[0], rect2[2]));
            if (xLow > xHigh) return null;
            double yLow = Math.Max(Math.Min(rect1[1], rect1[3]), Math.Min(rect2[1], rect2[3]));
            double yHigh = Math.Min(Math.Max(rect1[1], rect1[3]), Math.Max(rect2[1], rect2[3]));
            return yLow > yHigh ? null : new[] { xLow, yLow, xHigh, yHigh };
        }

        public static bool IsArrayEqual(double[] a, double[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        /// <summary>
        /// Recovers a URL from a /JS entry of the white-listed forms <c>window.open('url')</c>,
        /// <c>app.launchURL('url', true)</c> and <c>xfa.host.gotoURL('url')</c>.
        /// </summary>
        public static JsUrl RecoverJsUrl(string str)
        {
            Match m = JsUrlRegex.Match(str);
            if (m.Success && m.Groups[2].Value.Length > 0)
            {
                return new JsUrl
                {
                    Url = m.Groups[2].Value,
                    NewWindow = string.Equals(m.Groups[1].Value, "app.launchURL", StringComparison.Ordinal)
                        && m.Groups[3].Value == "true"
                };
            }
            return null;
        }

        /// <summary>
        /// Validates an explicit destination array [page /Type args...] (pdf.js <c>_isValidExplicitDest</c> with
        /// Ref/Name validators).
        /// </summary>
        public static bool IsValidExplicitDest(object dest)
        {
            var list = dest as List<object>;
            if (list == null || list.Count < 2) return false;
            object page = list[0];
            if (!(page is Ref) && !PdfNumber.IsInteger(page)) return false;
            var zoom = list[1] as Name;
            if (zoom == null) return false;
            int argsLen = list.Count - 2;
            bool allowNull = true;
            switch (zoom.Value)
            {
                case "XYZ":
                    if (argsLen < 2 || argsLen > 3) return false;
                    break;
                case "Fit":
                case "FitB":
                    return argsLen == 0;
                case "FitH":
                case "FitBH":
                case "FitV":
                case "FitBV":
                    if (argsLen > 1) return false;
                    break;
                case "FitR":
                    if (argsLen != 4) return false;
                    allowNull = false;
                    break;
                default:
                    return false;
            }
            for (int i = 2; i < list.Count; i++)
            {
                object arg = list[i];
                if (PdfNumber.IsNumber(arg) || (allowNull && arg == null)) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Creates a validated absolute URL (only http, https, ftp, mailto and tel are accepted), or null.
        /// </summary>
        /// <remarks>
        /// Uses <see cref="Uri"/>, so the normalised form can differ from the WHATWG <c>URL.href</c> pdf.js
        /// returns in rare cases (percent-encoding of unusual characters).
        /// </remarks>
        public static string CreateValidAbsoluteUrl(string url, string baseUrl = null, bool addDefaultProtocol = false,
            bool tryConvertEncoding = false)
        {
            if (string.IsNullOrEmpty(url)) return null;
            if (addDefaultProtocol && url.StartsWith("www.", StringComparison.Ordinal))
            {
                int dots = 0;
                foreach (char c in url) if (c == '.') dots++;
                if (dots >= 2) url = "http://" + url;
            }
            if (tryConvertEncoding)
            {
                try
                {
                    url = PdfStringUtils.StringToUtf8String(url);
                }
                catch (FormatException)
                {
                }
            }

            Uri result;
            try
            {
                if (!string.IsNullOrEmpty(baseUrl))
                {
                    Uri baseUri;
                    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out baseUri)) return null;
                    if (!Uri.TryCreate(baseUri, url, out result)) return null;
                }
                else if (!Uri.TryCreate(url, UriKind.Absolute, out result))
                {
                    return null;
                }
            }
            catch (UriFormatException)
            {
                return null;
            }
            switch (result.Scheme)
            {
                case "http":
                case "https":
                case "ftp":
                case "mailto":
                case "tel":
                    return result.AbsoluteUri;
                default:
                    return null;
            }
        }

        /// <summary>JSON.stringify of a destination array (Ref and Name serialise as plain objects, as in pdf.js).</summary>
        public static string DestToJson(object value)
        {
            var sb = new StringBuilder();
            AppendJson(sb, value);
            return sb.ToString();
        }

        private static void AppendJson(StringBuilder sb, object v)
        {
            if (v == null) sb.Append("null");
            else if (v is bool) sb.Append((bool)v ? "true" : "false");
            else if (v is int) sb.Append(((int)v).ToString(CultureInfo.InvariantCulture));
            else if (v is long) sb.Append(((long)v).ToString(CultureInfo.InvariantCulture));
            else if (v is double)
            {
                double d = (double)v;
                if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null");
                else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
            }
            else if (v is string) AppendJsonString(sb, (string)v);
            else if (v is Name)
            {
                sb.Append("{\"name\":");
                AppendJsonString(sb, ((Name)v).Value);
                sb.Append('}');
            }
            else if (v is Ref)
            {
                var r = (Ref)v;
                sb.Append("{\"num\":").Append(r.Num.ToString(CultureInfo.InvariantCulture))
                  .Append(",\"gen\":").Append(r.Gen.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
            else if (v is List<object>)
            {
                sb.Append('[');
                var l = (List<object>)v;
                for (int i = 0; i < l.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    AppendJson(sb, l[i]);
                }
                sb.Append(']');
            }
            else sb.Append("{}");
        }

        private static void AppendJsonString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
