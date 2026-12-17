// Opens real files of the pdf.js corpus (test/pdfs) from bytes down to pages, outline, links and metadata, and
// compares a few of them with the recorded outputs of the current engine (corpus/ACCEPTANCE.md).
// Original tests; the corpus files are Apache-2.0, Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class PdfFileCatalogCorpusTests
    {
        private static object[] F(string name, string password = null)
        {
            return new object[] { name, password };
        }

        public static IEnumerable<object[]> Files
        {
            get
            {
                return new[]
                {
                    // plain, classic xref tables
                    F("alphatrans.pdf"), F("rotation.pdf"), F("hello_world_rotated.pdf"), F("nested_outline.pdf"),
                    F("many_inferred_links.pdf"), F("standard_fonts.pdf"), F("issue6231_1.pdf"),
                    // object streams / xref streams
                    F("bug1539074.pdf"), F("bug_jpx.pdf"), F("extract_link.pdf"), F("outlines_se.pdf"),
                    F("page_with_number_and_link.pdf"), F("paragraph_and_link.pdf"), F("smaskdim.pdf"),
                    F("issue16278.pdf"), F("160F-2019.pdf"), F("annotation-link-text-popup.pdf"),
                    // linearized
                    F("freeculture.pdf"), F("bug816075.pdf"),
                    // broken, repaired by scanning
                    F("helloworld-bad.pdf"), F("issue9105_reduced.pdf"), F("xref_command_missing.pdf"),
                    F("issue9418.pdf"), F("issue17147.pdf"), F("bug1250079.pdf"), F("issue18986.pdf"), F("outline_goto_action.pdf"),
                    // encrypted (passwords from pdf.js test/test_manifest.json and test/unit/api_spec.js)
                    F("bug900822.pdf"), F("issue17215.pdf"), F("issue15893_reduced.pdf", "test"),
                    F("bug1782186.pdf", "Hello"), F("issue3371.pdf", "ELXRTQWS"), F("issue6010_1.pdf", "abc"),
                    F("issue6010_2.pdf", "\u00e6\u00f8\u00e5"), F("issue21579.pdf", "p\u00e4ssw\u00f6rt"),
                    F("saslprep-r6.pdf", "S\u00aaSL\u00adprep"), F("empty_protected.pdf"),
                    F("encrypted-attachment.pdf", "000000"),
                };
            }
        }

        private static PdfFile Open(string name, string password)
        {
            return PdfFile.Open(Corpus.ReadPdf(name), password);
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void FromBytesToPagesOutlineLinksAndMetadata(string name, string password)
        {
            PdfFile file = Open(name, password);
            Catalog catalog = file.Catalog;
            Assert.Same(catalog, file.Catalog);

            int numPages = catalog.NumPages;
            Assert.True(numPages > 0, "page count " + numPages);
            for (int i = 0; i < numPages; i++)
            {
                PageDictResult r = catalog.GetPageDict(i);
                Assert.NotNull(r.Dict);
                Page page = catalog.GetPage(i);
                double[] box = page.MediaBox;
                Assert.Equal(4, box.Length);
                Assert.True(box[2] > box[0] && box[3] > box[1], "page " + i + " MediaBox is empty");
                Assert.NotNull(page.GetLinks());
            }

            List<OutlineItem> outline = catalog.DocumentOutline;
            if (outline != null) foreach (OutlineItem item in outline) Assert.NotNull(item);
            byte[] metadata = catalog.Metadata;
            Assert.True(metadata == null || metadata.Length > 0);

            DocumentInfo info = file.DocumentInfo;
            Assert.NotNull(info);
            Assert.Same(info, file.DocumentInfo);
        }

        [Fact]
        public void CatalogIsRebuiltAfterRecovery()
        {
            PdfFile file = Open("alphatrans.pdf", null);
            Catalog first = file.Catalog;
            file.Recover();
            Assert.NotSame(first, file.Catalog);
            Assert.Equal(first.NumPages, file.Catalog.NumPages);
        }

        [Fact]
        public void DocumentInfoReadsTheTrailerInfoDictionary()
        {
            DocumentInfo info = Open("rotation.pdf", null).DocumentInfo;
            Assert.Equal("Microsoft Word - Document1", info.Title);
        }

        // ---- comparison with the recorded outputs of the current engine -------------------------------------

        private static JObject Reference(string name)
        {
            string path = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(name), "document.json");
            Assert.True(File.Exists(path), "No reference output at " + path);
            return JObject.Parse(File.ReadAllText(path));
        }

        private static List<string> TitleList(IEnumerable<OutlineItem> items)
        {
            var result = new List<string>();
            if (items == null) return result;
            foreach (OutlineItem item in items)
            {
                result.Add(item.Title);
                result.AddRange(TitleList(item.Items));
            }
            return result;
        }

        private static List<string> TitleList(JToken outline)
        {
            var result = new List<string>();
            if (outline == null || outline.Type != JTokenType.Array) return result;
            foreach (JToken item in outline)
            {
                result.Add((string)item["title"]);
                result.AddRange(TitleList(item["children"]));
            }
            return result;
        }

        [Theory]
        [InlineData("nested_outline.pdf")]
        [InlineData("outlines_se.pdf")]
        [InlineData("extract_link.pdf")]
        [InlineData("page_with_number_and_link.pdf")]
        [InlineData("rotation.pdf")]
        [InlineData("hello_world_rotated.pdf")]
        [InlineData("helloworld-bad.pdf")]
        [InlineData("xref_command_missing.pdf")]
        [InlineData("bug900822.pdf")]
        public void AgreesWithTheReferenceEngine(string name)
        {
            JObject reference = Reference(name);
            Assert.True((bool)reference["loaded"]);
            PdfFile file = Open(name, null);
            Catalog catalog = file.Catalog;

            Assert.Equal((int)reference["pageCount"], catalog.NumPages);

            JArray pages = (JArray)reference["pages"];
            for (int i = 0; i < pages.Count; i++)
            {
                Page page = catalog.GetPage(i);
                double[] view = page.View;
                Assert.Equal((double)pages[i]["widthPoints"], (view[2] - view[0]) * page.UserUnit, 0);
                Assert.Equal((double)pages[i]["heightPoints"], (view[3] - view[1]) * page.UserUnit, 0);
                Assert.Equal((int)pages[i]["rotation"], page.Rotate);
                JToken links = pages[i]["links"];
                int expectedLinks = links == null || links.Type != JTokenType.Array ? 0 : links.Count();
                Assert.Equal(expectedLinks, page.GetLinks().Count);
            }

            Assert.Equal(TitleList(reference["outline"]), TitleList(catalog.DocumentOutline));

            JToken meta = reference["metadata"];
            if (meta != null && meta.Type == JTokenType.Object)
            {
                string title = (string)meta["title"];
                if (!string.IsNullOrEmpty(title)) Assert.Equal(title, file.DocumentInfo.Title);
            }
        }
    }
}
