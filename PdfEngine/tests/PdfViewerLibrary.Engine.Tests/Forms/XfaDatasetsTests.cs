// Original tests (Apache-2.0) of Forms/XfaDatasets.cs, porting the specs of pdf.js test/unit/xml_spec.js and the parseXFAPath
// cases of core_utils_spec.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77). Left out: the processing-instruction spec
// (the parser has no onPi hook), SimpleDOMNode.dump and the long-component timing spec of parseXFAPath.
using System.Collections.Generic;
using System.Diagnostics;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class XfaDatasetsTests
    {
        private static string ParseText(string xml)
        {
            return new SimpleXmlParser().ParseFromString(xml).TextContent;
        }

        private static string Find(SimpleDomNode root, string path)
        {
            SimpleDomNode node = root.SearchNode(XfaDatasets.ParseXfaPath(path), 0);
            Assert.NotNull(node);
            return node.TextContent;
        }

        // The spec reads attribute values; the nodes here carry the same values as text (SimpleDomNode keeps no attributes).
        [Fact]
        public void SearchNodeFindsTheNodeOfAGivenPath()
        {
            const string xml = @"
      <a>
          <b>
              <c>123</c>
              <d/>
              <e><f><g>321</g></f></e>
              <c>456</c>
              <c>789</c>
              <h/>
              <c>101112</c>
          </b>
          <h>
              <i/>
              <j/>
              <k><g>654</g></k>
          </h>
          <b>
              <g>987</g>
              <h/>
              <g>121110</g>
          </b>
      </a>";
            SimpleDomNode root = new SimpleXmlParser().ParseFromString(xml);
            Assert.Equal("321", Find(root, "b.g"));
            Assert.Equal("321", Find(root, "e.f.g"));
            Assert.Equal("321", Find(root, "e.g"));
            Assert.Equal("321", Find(root, "g"));
            Assert.Equal("654", Find(root, "h.g"));
            Assert.Equal("321", Find(root, "b[0].g"));
            Assert.Equal("987", Find(root, "b[1].g"));
            Assert.Equal("987", Find(root, "b[1].g[0]"));
            Assert.Equal("121110", Find(root, "b[1].g[1]"));
            Assert.Equal("123", Find(root, "c"));
            Assert.Equal("456", Find(root, "c[1]"));
            Assert.Equal("789", Find(root, "c[2]"));
            Assert.Equal("101112", Find(root, "c[3]"));
            Assert.Null(root.SearchNode(XfaDatasets.ParseXfaPath("nothing"), 0));
        }

        [Fact]
        public void AttributesAreParsedAndSkipped()
        {
            Assert.Equal("x", ParseText("<a k=\"1\" l='2'><b m=\"&amp;\">x</b></a>"));
        }

        [Fact]
        public void ValidCharacterReferencesAreResolved()
        {
            Assert.Equal("AB\U0001F602\0\U0010FFFF", ParseText("<a>&#65;&#x42;&#x1F602;&#0;&#x10FFFF;</a>"));
        }

        [Fact]
        public void InvalidCharacterReferencesAreKeptAsIs()
        {
            Assert.Equal("&#xZZ;", ParseText("<a>&#xZZ;</a>"));
            Assert.Equal("&#zz;", ParseText("<a>&#zz;</a>"));
            Assert.Equal("&#x110000;", ParseText("<a>&#x110000;</a>"));
            Assert.Equal("&#1114112;", ParseText("<a>&#1114112;</a>"));
            Assert.Equal("&#-1;", ParseText("<a>&#-1;</a>"));
        }

        [Fact]
        public void EntitiesAreResolvedAndUnknownOnesKept()
        {
            Assert.Equal("<b> & \"c\" 'd'", ParseText("<a>&lt;b&gt; &amp; &quot;c&quot; &apos;d&apos;</a>"));
            Assert.Equal("AB", ParseText("<a>&#65;&#x42;</a>"));
            Assert.Equal("&unknown; a&b;c", ParseText("<a>&unknown; a&b;c</a>"));
        }

        [Fact]
        public void AnEntityAfterABareAmpersandIsResolved()
        {
            Assert.Equal("AT&T & Co", ParseText("<a>AT&T &amp; Co</a>"));
            Assert.Equal("&&", ParseText("<a>&&amp;</a>"));
        }

        [Fact]
        public void ALongRunOfAmpersandsIsFast()
        {
            string text = new string('&', 100000);
            var sw = Stopwatch.StartNew();
            Assert.Equal(text, ParseText("<a>" + text + "</a>"));
            Assert.True(sw.ElapsedMilliseconds < 1000, "took " + sw.ElapsedMilliseconds + " ms");
        }

        [Fact]
        public void DeclarationCommentCdataAndDoctypeAreSkippedOrKept()
        {
            Assert.Equal("t<&>", ParseText("<?xml version=\"1.0\"?><!-- c --><!DOCTYPE a [<!ENTITY x \"y\">]><a>t<![CDATA[<&>]]></a>"));
        }

        [Theory]
        [InlineData("</a", (int)XmlParserErrorCode.UnterminatedElement)]
        [InlineData("<?xml", (int)XmlParserErrorCode.UnterminatedXmlDeclaration)]
        [InlineData("<!-- Comment", (int)XmlParserErrorCode.UnterminatedComment)]
        [InlineData("<![CDATA[", (int)XmlParserErrorCode.UnterminatedCdata)]
        [InlineData("<!DOCTYPE foo", (int)XmlParserErrorCode.UnterminatedDoctypeDeclaration)]
        [InlineData("<!DOCTYPE foo [>", (int)XmlParserErrorCode.UnterminatedDoctypeDeclaration)]
        [InlineData("<!foo", (int)XmlParserErrorCode.MalformedElement)]
        [InlineData("<c a=/>", (int)XmlParserErrorCode.MalformedElement)]
        [InlineData("<a", (int)XmlParserErrorCode.UnterminatedElement)]
        public void MalformedXmlIsRejectedWithItsErrorCode(string xml, int code)
        {
            var parser = new SimpleXmlParser();
            Assert.Null(parser.ParseFromString(xml));
            Assert.Equal(code, (int)parser.ErrorCode);
        }

        [Fact]
        public void ParseXfaPathSplitsNamesAndPositions()
        {
            List<XfaPathComponent> r = XfaDatasets.ParseXfaPath("foo.bar[12].oof[3].rab.FOO[123].BAR[456]");
            Assert.Equal(new[] { "foo", "bar", "oof", "rab", "FOO", "BAR" }, r.ConvertAll(c => c.Name).ToArray());
            Assert.Equal(new[] { 0, 12, 3, 0, 123, 456 }, r.ConvertAll(c => c.Pos).ToArray());
        }

        [Fact]
        public void ParseXfaPathIgnoresAMalformedPosition()
        {
            List<XfaPathComponent> r = XfaDatasets.ParseXfaPath("foo[].bar[1x].oof[].[3]");
            Assert.Equal(new[] { "foo[]", "bar[1x]", "oof[]", "[3]" }, r.ConvertAll(c => c.Name).ToArray());
            Assert.All(r, c => Assert.Equal(0, c.Pos));
        }

        [Fact]
        public void ParseXfaPathKeepsTheLongestNameWithSeveralBrackets()
        {
            XfaPathComponent c = Assert.Single(XfaDatasets.ParseXfaPath("foo[1][2]"));
            Assert.Equal("foo[1]", c.Name);
            Assert.Equal(2, c.Pos);
        }

        private const string Datasets = "<xfa:datasets xmlns:xfa=\"http://www.xfa.org/schema/xfa-data/1.0/\"><xfa:data><a><b>v</b><b>w</b>"
            + "<c><value>1</value><value>&lt;2&gt;</value></c><u>\u00C3\u00A8</u></a></xfa:data></xfa:datasets>";

        [Fact]
        public void GetValueReturnsAStringAListOrEmpty()
        {
            XfaDatasets ds = XfaDatasets.Read(Datasets, false);
            Assert.Equal("v", ds.GetValue("a.b"));
            Assert.Equal("w", ds.GetValue("a.b[1]"));
            Assert.Equal(new object[] { "1", "<2>" }, Assert.IsType<List<object>>(ds.GetValue("a.c")).ToArray());
            // The text is UTF-8 decoded from its byte-per-char form.
            Assert.Equal("\u00E8", ds.GetValue("a.u"));
            Assert.Equal(string.Empty, ds.GetValue("a.missing"));
            Assert.Equal(string.Empty, ds.GetValue(""));
            Assert.Equal(string.Empty, ds.GetValue(null));
        }

        [Fact]
        public void TheXdpPathStopsAtTheEndOfTheDatasets()
        {
            XfaDatasets ds = XfaDatasets.Read("<xdp:xdp><template>t</template>" + Datasets + "<broken", true);
            Assert.Equal("v", ds.GetValue("a.b"));
            Assert.Equal(string.Empty, ds.GetValue("template"));
        }

        [Fact]
        public void AnXdpWithoutDatasetsHasNoValues()
        {
            Assert.Equal(string.Empty, XfaDatasets.Read("<xdp:xdp><a>1</a></xdp:xdp>", true).GetValue("a"));
        }

        private static Dict Form(FakeXRef xref, object xfa)
        {
            return xref.D("XFA", xfa);
        }

        [Fact]
        public void FromAcroFormReadsTheDatasetsStreamOfAnArray()
        {
            var xref = new FakeXRef();
            var list = new List<object> { "xdp:xdp", new StringStream("<xdp:xdp/>"), "datasets", new StringStream(Datasets), "/xdp:xdp", new StringStream("</xdp:xdp>") };
            XfaDatasets ds = XfaDatasets.FromAcroForm(Form(xref, list), xref);
            Assert.Equal("v", ds.GetValue("a.b"));
        }

        [Fact]
        public void FromAcroFormFallsBackToTheXdpWhenDatasetsIsNotAStream()
        {
            var xref = new FakeXRef();
            var list = new List<object> { "xdp:xdp", new StringStream("<xdp:xdp>" + Datasets + "</xdp:xdp>"), "datasets", 5, "/xdp:xdp", new StringStream("") };
            XfaDatasets ds = XfaDatasets.FromAcroForm(Form(xref, list), xref);
            Assert.Equal("v", ds.GetValue("a.b"));
        }

        [Fact]
        public void FromAcroFormReadsAnXfaStream()
        {
            var xref = new FakeXRef();
            XfaDatasets ds = XfaDatasets.FromAcroForm(Form(xref, new StringStream("<xdp:xdp>" + Datasets + "</xdp:xdp>")), xref);
            Assert.Equal("v", ds.GetValue("a.b"));
        }

        [Fact]
        public void FromAcroFormReturnsNullWithoutUsableDatasets()
        {
            var xref = new FakeXRef();
            Assert.Null(XfaDatasets.FromAcroForm(xref.D(), xref));
            Assert.Null(XfaDatasets.FromAcroForm(Form(xref, new List<object>()), xref));
            Assert.Null(XfaDatasets.FromAcroForm(Form(xref, new StringStream("")), xref));
            Assert.Null(XfaDatasets.FromAcroForm(Form(xref, new List<object> { "xdp:xdp", 1 }), xref));
        }

        [Fact]
        public void FromAcroFormReturnsNullForMalformedDatasets()
        {
            var xref = new FakeXRef();
            var list = new List<object> { "xdp:xdp", new StringStream("<xdp:xdp/>"), "datasets", new StringStream("<xfa:datasets"), "/xdp:xdp", new StringStream("</xdp:xdp>") };
            Assert.Null(XfaDatasets.FromAcroForm(Form(xref, list), xref));
        }
    }
}
