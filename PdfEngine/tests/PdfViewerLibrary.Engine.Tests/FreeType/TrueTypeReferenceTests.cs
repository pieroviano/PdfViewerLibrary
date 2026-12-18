// Differential tests: the C# TrueType loader against values produced by the real FreeType 2.4.3 (see Reference/truetype/README.txt).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.TrueType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class TrueTypeReferenceTests
    {
        public static IEnumerable<object[]> Fonts()
        {
            foreach (string f in TtReferenceData.Fonts) yield return new object[] { f };
        }

        [Theory]
        [MemberData(nameof(Fonts))]
        public void HashesMatchFreeType(string entry)
        {
            string[] p = entry.Split('|');
            string name = p[0];
            var sets = new List<int>();
            if (p[2] == "all") { for (int i = 0; i < TtRefDump.NSets; i++) sets.Add(i); }
            else foreach (string s in p[2].Split(',')) sets.Add(int.Parse(s));

            byte[] data = TtCorpusFonts.Get(p[1], name);
            var actual = new List<string>();
            foreach (int s in sets) TtRefDump.HashSet(name, data, s, actual);
            var actualSet = new HashSet<string>(actual);

            int compared = 0;
            foreach (string line in TtReferenceData.Lines)
            {
                string[] f = line.Split(' ');
                if (f[1] != name) continue;
                Assert.True(actualSet.Contains(line), "No match for FreeType's \"" + line + "\" in " + string.Join(" / ", actual.FindAll(a => a.StartsWith(f[0] + " " + name + " " + f[2] + " "))));
                compared++;
            }
            Assert.True(compared >= sets.Count, "expected at least one reference line per flag set");
        }

        [Fact]
        public void FontsThatFreeTypeRejectsAreRejectedWithTheSameError()
        {
            int n = 0;
            foreach (string f in TtReferenceData.Fonts)
            {
                string[] p = f.Split('|');
                string expected = "R " + p[0] + " 0 - OPEN 2";
                if (Array.IndexOf(TtReferenceData.Lines, expected) < 0) continue;
                TtFace face;
                Assert.Equal(FtErr.Unknown_File_Format, TtFace.Open(TtCorpusFonts.Get(p[1], p[0]), out face));
                Assert.Null(face);
                n++;
            }
            Assert.Equal(4, n);
        }

        [Fact]
        public void CompositeFontDumpsMatchFreeType()
        {
            byte[] data = TtCorpusFonts.Get("recursiveCompositGlyf.pdf", "ef097807375d");
            Assert.Equal(TtReferenceData.CompositeFontDump0, TtRefDump.Dump(data, 0, 16, 0, 3).TrimEnd('\n').Split('\n'));
            Assert.Equal(TtReferenceData.CompositeFontDump6, TtRefDump.Dump(data, 6, 16, 0, 3).TrimEnd('\n').Split('\n'));
        }
    }
}
