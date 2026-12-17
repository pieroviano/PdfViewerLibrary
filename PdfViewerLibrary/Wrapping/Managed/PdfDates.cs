using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// Reads the PDF date format (<c>D:YYYYMMDDHHmmSS+HH'mm'</c>) the way the native wrapper does: the date and
    /// time fields as written, without applying the time zone offset (the result has no time zone).
    /// </summary>
    internal static class PdfDates
    {
        private static readonly Regex DateRegex = new Regex(
            @"^(?:D:)?(\d{4})(\d{2})?(\d{2})?(\d{2})?(\d{2})?(\d{2})?", RegexOptions.CultureInvariant);

        /// <summary>The date, or <c>default(DateTime)</c> when the text is not a valid date.</summary>
        public static DateTime Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return default(DateTime);
            }

            var match = DateRegex.Match(text.Trim());
            if (!match.Success)
            {
                return default(DateTime);
            }

            var year = Field(match, 1, 0);
            var month = Field(match, 2, 1);
            var day = Field(match, 3, 1);
            var hour = Field(match, 4, 0);
            var minute = Field(match, 5, 0);
            var second = Field(match, 6, 0);
            if (year < 1 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month) ||
                hour > 23 || minute > 59 || second > 59)
            {
                return default(DateTime);
            }

            return new DateTime(year, month, day, hour, minute, second);
        }

        private static int Field(Match match, int group, int fallback)
        {
            return match.Groups[group].Success
                ? int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture)
                : fallback;
        }
    }
}
