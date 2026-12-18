// Test cases ported from pdf.js test/unit/dom_utils_spec.js (PDFDateString.toDateObject) (commit 79cabe36),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Document;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class PdfDateStringTests
    {
        private static DateTime Utc(int y, int mo, int d, int h, int mi, int s)
        {
            return new DateTime(y, mo, d, h, mi, s, DateTimeKind.Utc);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("42")]
        [InlineData("2019")]
        [InlineData("D2019")]
        [InlineData("D:")]
        [InlineData("D:201")]
        public void InvalidInputGivesNull(string input)
        {
            Assert.Null(PdfDateString.ToDateObject(input));
        }

        [Theory]
        [InlineData("D:2019", 2019, 1, 1, 0, 0, 0)]
        [InlineData("D:20190", 2019, 1, 1, 0, 0, 0)]
        [InlineData("D:201900", 2019, 1, 1, 0, 0, 0)]
        [InlineData("D:201913", 2019, 1, 1, 0, 0, 0)]
        [InlineData("D:201902", 2019, 2, 1, 0, 0, 0)]
        [InlineData("D:2019020", 2019, 2, 1, 0, 0, 0)]
        [InlineData("D:20190200", 2019, 2, 1, 0, 0, 0)]
        [InlineData("D:20190232", 2019, 2, 1, 0, 0, 0)]
        [InlineData("D:20190203", 2019, 2, 3, 0, 0, 0)]
        // Invalid dates like the 31st of April roll over, as with Date.UTC.
        [InlineData("D:20190431", 2019, 5, 1, 0, 0, 0)]
        [InlineData("D:201902030", 2019, 2, 3, 0, 0, 0)]
        [InlineData("D:2019020300", 2019, 2, 3, 0, 0, 0)]
        [InlineData("D:2019020324", 2019, 2, 3, 0, 0, 0)]
        [InlineData("D:2019020304", 2019, 2, 3, 4, 0, 0)]
        [InlineData("D:20190203040", 2019, 2, 3, 4, 0, 0)]
        [InlineData("D:201902030400", 2019, 2, 3, 4, 0, 0)]
        [InlineData("D:201902030460", 2019, 2, 3, 4, 0, 0)]
        [InlineData("D:201902030405", 2019, 2, 3, 4, 5, 0)]
        [InlineData("D:2019020304050", 2019, 2, 3, 4, 5, 0)]
        [InlineData("D:20190203040500", 2019, 2, 3, 4, 5, 0)]
        [InlineData("D:20190203040560", 2019, 2, 3, 4, 5, 0)]
        [InlineData("D:20190203040506", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506F", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506Z", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506-", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+'", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+0", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+01", 2019, 2, 3, 3, 5, 6)]
        [InlineData("D:20190203040506+00'", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+24'", 2019, 2, 3, 4, 5, 6)]
        [InlineData("D:20190203040506+01'", 2019, 2, 3, 3, 5, 6)]
        [InlineData("D:20190203040506+01'0", 2019, 2, 3, 3, 5, 6)]
        [InlineData("D:20190203040506+01'00", 2019, 2, 3, 3, 5, 6)]
        [InlineData("D:20190203040506+01'60", 2019, 2, 3, 3, 5, 6)]
        [InlineData("D:20190203040506+0102", 2019, 2, 3, 3, 3, 6)]
        [InlineData("D:20190203040506+01'02", 2019, 2, 3, 3, 3, 6)]
        [InlineData("D:20190203040506+01'02'", 2019, 2, 3, 3, 3, 6)]
        // Offset that changes the day.
        [InlineData("D:20190203040506+05'07", 2019, 2, 2, 22, 58, 6)]
        // Negative offsets are added.
        [InlineData("D:20190203040506-05'07", 2019, 2, 3, 9, 12, 6)]
        [InlineData("D:20191231230000-02'30", 2020, 1, 1, 1, 30, 0)]
        public void ParsesDates(string input, int y, int mo, int d, int h, int mi, int s)
        {
            DateTime? result = PdfDateString.ToDateObject(input);
            Assert.True(result.HasValue, input);
            Assert.Equal(Utc(y, mo, d, h, mi, s), result.Value);
            Assert.Equal(DateTimeKind.Utc, result.Value.Kind);
        }

        [Fact]
        public void TwoDigitYearsMapTo1900s()
        {
            Assert.Equal(Utc(1999, 1, 1, 0, 0, 0), PdfDateString.ToDateObject("D:0099").Value);
        }
    }
}
