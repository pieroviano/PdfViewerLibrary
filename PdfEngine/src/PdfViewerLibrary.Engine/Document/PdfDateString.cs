// Ported from pdf.js src/display/dom_utils.js (PDFDateString) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>Parser for PDF date strings ("D:YYYYMMDDHHmmSSOHH'mm").</summary>
    public static class PdfDateString
    {
        private static readonly Regex DateRegex = new Regex(
            "^D:" +
            "([0-9]{4})" +
            "([0-9]{2})?" +
            "([0-9]{2})?" +
            "([0-9]{2})?" +
            "([0-9]{2})?" +
            "([0-9]{2})?" +
            "([Z|+\\-])?" +
            "([0-9]{2})?" +
            "'?" +
            "([0-9]{2})?" +
            "'?", RegexOptions.CultureInvariant);

        /// <summary>
        /// Converts a PDF date string to a UTC <see cref="DateTime"/>; <c>null</c> when it is not a date.
        /// Out-of-range optional fields fall back to their defaults and the time zone offset is applied,
        /// exactly as in pdf.js (overflowing days/hours roll over like <c>Date.UTC</c>).
        /// </summary>
        public static DateTime? ToDateObject(string input)
        {
            if (string.IsNullOrEmpty(input)) return null;
            Match m = DateRegex.Match(input);
            if (!m.Success) return null;

            int year = Parse(m.Groups[1]);
            int month = Parse(m.Groups[2]);
            month = month >= 1 && month <= 12 ? month - 1 : 0;
            int day = Parse(m.Groups[3]);
            day = day >= 1 && day <= 31 ? day : 1;
            int hour = Parse(m.Groups[4]);
            hour = hour >= 0 && hour <= 23 ? hour : 0;
            int minute = Parse(m.Groups[5]);
            minute = minute >= 0 && minute <= 59 ? minute : 0;
            int second = Parse(m.Groups[6]);
            second = second >= 0 && second <= 59 ? second : 0;
            string relation = m.Groups[7].Success ? m.Groups[7].Value : "Z";
            int offsetHour = Parse(m.Groups[8]);
            offsetHour = offsetHour >= 0 && offsetHour <= 23 ? offsetHour : 0;
            int offsetMinute = Parse(m.Groups[9]);
            offsetMinute = offsetMinute >= 0 && offsetMinute <= 59 ? offsetMinute : 0;

            if (relation == "-")
            {
                hour += offsetHour;
                minute += offsetMinute;
            }
            else if (relation == "+")
            {
                hour -= offsetHour;
                minute -= offsetMinute;
            }

            // Date.UTC maps years 0..99 to 1900..1999.
            if (year <= 99) year += 1900;
            try
            {
                return new DateTime(year, month + 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    .AddDays(day - 1).AddHours(hour).AddMinutes(minute).AddSeconds(second);
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        private static int Parse(Group g)
        {
            // parseInt(undefined) is NaN, which fails every range check, so -1 stands in for it.
            return g.Success ? int.Parse(g.Value, CultureInfo.InvariantCulture) : -1;
        }
    }
}
