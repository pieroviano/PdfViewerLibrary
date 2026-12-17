using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class DocumentInfoTests
    {
        [Fact]
        public void NoInfoGivesEmptyInfo()
        {
            var xref = new FakeXRef();
            DocumentInfo info = DocumentInfo.Read(xref.D());
            Assert.Null(info.Title);
            Assert.Null(info.Custom);
            Assert.Null(info.CreationDateUtc);
            Assert.NotNull(DocumentInfo.Read(null));
        }

        [Fact]
        public void StandardKeysArePdfDocEncoded()
        {
            var xref = new FakeXRef();
            Ref infoRef = xref.Add(5, xref.D(
                "Title", "Caf\u00E9 \u0080",
                "Author", "A. Author",
                "Subject", "Subj",
                "Keywords", "k1, k2",
                "Creator", "Writer",
                "Producer", "Engine 1.0",
                "Trapped", N("False")));
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal("Caf\u00E9 \u2022", info.Title);
            Assert.Equal("A. Author", info.Author);
            Assert.Equal("Subj", info.Subject);
            Assert.Equal("k1, k2", info.Keywords);
            Assert.Equal("Writer", info.Creator);
            Assert.Equal("Engine 1.0", info.Producer);
            Assert.Equal("False", info.Trapped.Value);
        }

        [Fact]
        public void Utf16StringsAreDecoded()
        {
            var xref = new FakeXRef();
            string be = "\u00FE\u00FF\u0000T\u0000i\u0000t\u0000l\u0000e\u0000 \u0065\u00E5\u0067\u002C";
            string le = "\u00FF\u00FEA\u0000u\u0000t\u0000h\u0000o\u0000r\u0000";
            string utf8 = "\u00EF\u00BB\u00BF\u00C3\u00A9";
            Ref infoRef = xref.Add(5, xref.D("Title", be, "Author", le, "Subject", utf8));
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal("Title \u65E5\u672C", info.Title);
            Assert.Equal("Author", info.Author);
            Assert.Equal("\u00E9", info.Subject);
        }

        [Fact]
        public void DatesWithAndWithoutTimeZone()
        {
            var xref = new FakeXRef();
            Ref infoRef = xref.Add(5, xref.D(
                "CreationDate", "D:20200102030405+01'00'",
                "ModDate", "D:20200102030405Z"));
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal("D:20200102030405+01'00'", info.CreationDate);
            Assert.Equal(new DateTime(2020, 1, 2, 2, 4, 5, DateTimeKind.Utc), info.CreationDateUtc.Value);
            Assert.Equal(new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc), info.ModDateUtc.Value);

            infoRef = xref.Add(6, xref.D("CreationDate", "D:20200102"));
            info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal(new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc), info.CreationDateUtc.Value);

            infoRef = xref.Add(7, xref.D("CreationDate", "yesterday"));
            info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal("yesterday", info.CreationDate);
            Assert.Null(info.CreationDateUtc);
        }

        [Fact]
        public void CustomKeysKeepOnlyAllowedTypes()
        {
            var xref = new FakeXRef();
            Ref infoRef = xref.Add(5, xref.D(
                "Custom1", "\u00E9", "Custom2", 3, "Custom3", true, "Custom4", N("X"),
                "Custom5", xref.D(), "Custom6", L(1), "Custom7", 1.5));
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Equal(5, info.Custom.Count);
            Assert.Equal("\u00E9", info.Custom["Custom1"]);
            Assert.Equal(3, info.Custom["Custom2"]);
            Assert.Equal(true, info.Custom["Custom3"]);
            Assert.Equal("X", ((Name)info.Custom["Custom4"]).Value);
            Assert.Equal(1.5, info.Custom["Custom7"]);
        }

        [Fact]
        public void StandardKeysOfTheWrongTypeAreIgnored()
        {
            var xref = new FakeXRef();
            Ref infoRef = xref.Add(5, xref.D("Title", 5, "Author", N("x"), "Trapped", "True"));
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", infoRef));
            Assert.Null(info.Title);
            Assert.Null(info.Author);
            Assert.Null(info.Trapped);
            Assert.Null(info.Custom);
        }

        [Fact]
        public void InfoThatIsNotADictionaryIsIgnored()
        {
            var xref = new FakeXRef();
            DocumentInfo info = DocumentInfo.Read(xref.D("Info", xref.Add(5, "text")));
            Assert.Null(info.Title);
        }
    }
}
