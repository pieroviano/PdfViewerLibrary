// Sanity checks of the oracle tables (see AnnotationSpecOracle and WriterSpecOracle).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    public class OracleSanityTests
    {
        private static IEnumerable<OracleCase> Everything()
        {
            foreach (OracleCase c in AnnotationSpecOracle.All) yield return c;
            foreach (OracleCase c in WriterSpecOracle.All) yield return c;
        }

        [Fact]
        public void TheTablesLoadWithTheExpectedSuites()
        {
            Assert.Equal(5, Count(AnnotationSpecOracle.InSuite("WidgetAnnotation")));
            Assert.True(Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.TextWidgetSuite)) >= 38, "count " + Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.TextWidgetSuite)));
            Assert.True(Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.ButtonWidgetSuite)) >= 34, "count " + Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.ButtonWidgetSuite)));
            Assert.True(Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.ChoiceWidgetSuite)) >= 20, "count " + Count(AnnotationSpecOracle.InSuite(AnnotationSpecOracle.ChoiceWidgetSuite)));
            Assert.True(WriterSpecOracle.All.Count >= 16, "writer " + WriterSpecOracle.All.Count);
            Assert.Equal(5, AnnotationSpecOracle.Setups.Count);
        }

        private static int Count(IEnumerable<OracleCase> e)
        {
            int n = 0;
            foreach (OracleCase c in e) n++;
            return n;
        }

        [Fact]
        public void EveryCaseHasNameInputAndExpectedValuesAndNamesAreUniquePerSuite()
        {
            var seen = new HashSet<string>();
            foreach (OracleCase c in Everything())
            {
                Assert.False(string.IsNullOrEmpty(c.Spec));
                Assert.False(string.IsNullOrEmpty(c.Suite));
                Assert.False(string.IsNullOrEmpty(c.Test));
                Assert.NotEmpty(c.Input);
                Assert.NotEmpty(c.Expected);
                foreach (string s in c.Input) Assert.False(string.IsNullOrEmpty(s), c.Test);
                Assert.True(seen.Add(c.Spec + "|" + c.Suite + "|" + c.Test), "duplicate case " + c);
            }
        }

        [Fact]
        public void SpotChecksOfKnownSpecValues()
        {
            OracleCase c = Find(AnnotationSpecOracle.All, "should render regular text for printing");
            Assert.Equal("/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 3.72 Td (test\\\\print) Tj ET Q EMC", c.Get("appearance"));
            c = Find(AnnotationSpecOracle.All, "should render checkbox with fallback font for printing");
            Assert.Equal("\u2714", c.Get("opList.argsArray[3][0][0].unicode"));
            c = Find(AnnotationSpecOracle.All, "should not render a password for printing");
            Assert.Null(c.Get("appearance"));
            c = Find(AnnotationSpecOracle.All, "should set valid flags");
            Assert.Equal(true, c.Get("data.combo"));
            c = Find(WriterSpecOracle.All, "should not compress a metadata stream");
            Assert.StartsWith("<< /Type /Metadata /Subtype /XML /Length 300>> stream\n", (string)c.Get("buffer.join(\"\")"));
            c = Find(WriterSpecOracle.All, "should not use scientific notation for very large numbers");
            Assert.Equal(101, c.Get("serialize(1e100).length"));
        }

        [Fact]
        public void KeyValuePairsAreWellFormed()
        {
            foreach (OracleCase c in Everything())
            {
                var keys = new HashSet<string>();
                foreach (KeyValuePair<string, object> kv in c.Expected)
                {
                    Assert.False(string.IsNullOrEmpty(kv.Key), c.Test);
                    Assert.True(keys.Add(kv.Key), "duplicate key '" + kv.Key + "' in " + c);
                }
            }
        }

        // The spec's own consistency: a "/Length N>> stream" in an expected string covers exactly N bytes before "endstream",
        // which catches a mistranscribed string.
        [Fact]
        public void DeclaredStreamLengthsMatchTheExpectedStreamData()
        {
            int checkedStreams = 0;
            var rx = new Regex(@"/Length (\d+)>> stream\n");
            foreach (OracleCase c in Everything())
            {
                foreach (KeyValuePair<string, object> kv in c.Expected)
                {
                    string s = kv.Value as string;
                    if (s == null) continue;
                    foreach (Match m in rx.Matches(s))
                    {
                        int start = m.Index + m.Length;
                        int end = s.IndexOf("\nendstream", start, StringComparison.Ordinal);
                        if (end < 0) continue;
                        if (s.Contains("<compressed>")) continue;
                        Assert.True(int.Parse(m.Groups[1].Value) == end - start, c + " / " + kv.Key + ": declared " + m.Groups[1].Value + " but " + (end - start));
                        checkedStreams++;
                    }
                }
            }
            Assert.True(checkedStreams >= 10, "streams checked: " + checkedStreams);
        }

        // startxref of the writer outputs is the offset of the xref section / xref stream object.
        [Fact]
        public void StartXRefOffsetsPointAtTheXRefSection()
        {
            int checkedOutputs = 0;
            foreach (OracleCase c in WriterSpecOracle.All)
            {
                foreach (KeyValuePair<string, object> kv in c.Expected)
                {
                    string s = kv.Value as string;
                    if (s == null || !s.Contains("startxref\n")) continue;
                    Match m = Regex.Match(s, @"startxref\n(\d+)\n%%EOF\n$");
                    Assert.True(m.Success, c + " / " + kv.Key);
                    int offset = int.Parse(m.Groups[1].Value);
                    string at = s.Substring(offset);
                    Assert.True(at.StartsWith("xref\n", StringComparison.Ordinal) || Regex.IsMatch(at, @"^\d+ 0 obj\n<< /Prev 314"), c + " / " + kv.Key + ": " + at.Substring(0, Math.Min(30, at.Length)));
                    checkedOutputs++;
                }
            }
            Assert.Equal(6, checkedOutputs);
        }

        // The table output's entries are 20 bytes each and their offsets point at the written objects.
        [Fact]
        public void XRefTableEntriesAreTwentyBytes()
        {
            foreach (OracleCase c in WriterSpecOracle.All)
            {
                foreach (KeyValuePair<string, object> kv in c.Expected)
                {
                    string s = kv.Value as string;
                    if (s == null || !s.Contains("\nxref\n")) continue;
                    foreach (Match m in Regex.Matches(s, @"(\d{10}) (\d{5}) ([nf])\r\n")) Assert.Equal(20, m.Length);
                    Assert.Equal(3, Regex.Matches(s, @"\d{10} \d{5} [nf]\r\n").Count);
                }
            }
        }

        private static OracleCase Find(IList<OracleCase> all, string test)
        {
            foreach (OracleCase c in all) if (c.Test == test) return c;
            throw new Xunit.Sdk.XunitException("case not found: " + test);
        }
    }
}
