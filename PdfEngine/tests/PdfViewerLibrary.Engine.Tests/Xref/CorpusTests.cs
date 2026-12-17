// Opens real files of the pdf.js corpus (test/pdfs) through PdfFile. Original tests of the ports of pdf.js
// src/core/xref.js and src/core/document.js (commit 79cabe36); the corpus files are Apache-2.0, Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Xref
{
    /// <summary>A theory that is reported as skipped (not passed) when the Flate decoder is not registered.</summary>
    public sealed class FlateTheoryAttribute : TheoryAttribute
    {
        public FlateTheoryAttribute()
        {
            if (!FilterFactory.IsRegistered("FlateDecode")) Skip = "FlateDecode not registered";
        }
    }

    [Collection("SecurityHandlers")]
    public class CorpusTests
    {
        internal static string PdfsDir()
        {
            string root = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(root)) root = @"C:\CommonLibrary\_PortSources\pdf.js";
            string dir = Path.Combine(Path.Combine(root, "test"), "pdfs");
            Assert.True(Directory.Exists(dir),
                "The pdf.js corpus was not found at '" + dir + "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout.");
            return dir;
        }

        private static PdfFile OpenCorpus(string name)
        {
            string path = Path.Combine(PdfsDir(), name);
            Assert.True(File.Exists(path), "Missing corpus file " + path);
            return PdfFile.Open(File.ReadAllBytes(path));
        }

        private static void AssertValidCatalog(PdfFile file, bool requireCount = true)
        {
            Assert.NotNull(file.Xref.Trailer);
            Dict root = file.Root;
            Assert.NotNull(root);
            Assert.True(Primitives.IsName(root.Get("Type"), "Catalog"), "/Root /Type is not /Catalog");
            var pages = root.Get("Pages") as Dict;
            Assert.NotNull(pages);
            if (requireCount)
            {
                object count = pages.Get("Count");
                Assert.True(PdfNumber.IsInteger(count) && PdfNumber.ToDouble(count) > 0, "/Pages /Count is " + count);
            }
        }

        private static IEnumerable<object[]> Names(params string[] names)
        {
            return names.Select(n => new object[] { n });
        }

        // Classic tables and incremental updates.
        public static IEnumerable<object[]> PlainFiles
        {
            get
            {
                return Names("22060_A1_01_Plans.pdf", "axial_shading_many_inputs.pdf", "bitmap-halftone-template2.pdf",
                    "bitmap-symbol-symbolrefine-textrefine.pdf", "bitmap-symbol-textrefine.pdf", "bug1027533.pdf",
                    "bug1727053.pdf", "bug2035197_1.pdf", "bug921409.pdf", "extractPages_null_in_array.pdf",
                    "issue10402.pdf", "issue11878_reduced.pdf", "issue13372.pdf", "issue15441.pdf",
                    "issue17871_top_right.pdf", "issue19389.pdf", "issue21570.pdf", "issue3025.pdf", "issue4668.pdf",
                    "issue5599.pdf", "issue6231_1.pdf", "issue7180.pdf", "issue8125.pdf", "issue9458.pdf",
                    "multimedia_annotations.pdf", "perf_codecs_jbig2.pdf", "perf_patterns_tiling_uncolored.pdf",
                    "perf_text_type3_bitmap.pdf", "sci-notation.pdf", "tiling_pattern_cell_state.pdf",
                    "xfa_filled_imm1344e.pdf");
            }
        }

        [Theory]
        [MemberData(nameof(PlainFiles))]
        public void OpensPlainFile(string name)
        {
            PdfFile file = OpenCorpus(name);
            Assert.False(file.IsLinearized);
            Assert.False(file.Xref.ParsedWithRecovery, "needed recovery");
            Assert.NotNull(file.Version);
            AssertValidCatalog(file);
        }

        public static IEnumerable<object[]> LinearizedFiles
        {
            get
            {
                return Names("bug1057544.pdf", "bug1919513.pdf", "bug816075.pdf", "freeculture.pdf", "issue10529.pdf",
                    "issue12823.pdf", "rotation.pdf", "issue5475.pdf");
            }
        }

        [Theory]
        [MemberData(nameof(LinearizedFiles))]
        public void OpensLinearizedFile(string name)
        {
            PdfFile file = OpenCorpus(name);
            Assert.True(file.IsLinearized);
            Assert.True(file.Linearization.NumPages > 0);
            Assert.False(file.Xref.ParsedWithRecovery, "needed recovery");
            AssertValidCatalog(file);
        }

        // Cross-reference streams and object streams are Flate compressed, so these need the Flate decoder.
        public static IEnumerable<object[]> CompressedStructureFiles
        {
            get
            {
                return Names("160F-2019.pdf", "annotation-button-widget.pdf", "annotation-caret-ink.pdf",
                    "annotation-choice-widget.pdf", "annotation-fileattachment.pdf", "annotation-freetext.pdf",
                    "annotation-highlight.pdf", "annotation-line.pdf", "annotation-link-text-popup.pdf",
                    "annotation-polyline-polygon.pdf", "annotation-square-circle.pdf", "annotation-squiggly.pdf");
            }
        }

        [FlateTheory]
        [MemberData(nameof(CompressedStructureFiles))]
        public void OpensFileWithCompressedXrefStream(string name)
        {
            PdfFile file = OpenCorpus(name);
            Assert.False(file.Xref.ParsedWithRecovery, "needed recovery");
            AssertValidCatalog(file);
            // Compressed objects (object stream members) must resolve too.
            var trailerRoot = file.Trailer.GetRaw("Root") as Ref;
            Assert.NotNull(trailerRoot);
            XRefEntry entry = file.Xref.GetEntry(trailerRoot.Num);
            Assert.NotNull(entry);
        }

        // Damaged cross-reference data that is repaired by scanning the file.
        public static IEnumerable<object[]> BrokenFiles
        {
            get
            {
                return Names("helloworld-bad.pdf", "issue9105_reduced.pdf", "issue9418.pdf", "xref_command_missing.pdf",
                    "issue18986.pdf", "issue6069.pdf", "GHOSTSCRIPT-698804-1-fuzzed.pdf", "poppler-742-0-fuzzed.pdf",
                    "poppler-937-0-fuzzed.pdf", "PDFBOX-4352-0.pdf", "issue10438_reduced.pdf", "issue17147.pdf",
                    "issue17554.pdf", "outline_goto_action.pdf", "bug1250079.pdf", "bug1606566.pdf", "bug1795263.pdf",
                    "bug1980958.pdf", "close-path-bug.pdf", "poppler-85140-0.pdf", "issue9252.pdf",
                    "mesh_shading_empty.pdf", "operator_list_cycle.pdf", "named_dest_collision_for_editor.pdf");
            }
        }

        [Theory]
        [MemberData(nameof(BrokenFiles))]
        public void RepairsBrokenFile(string name)
        {
            PdfFile file = OpenCorpus(name);
            Assert.True(file.Xref.ParsedWithRecovery, "expected the table to be rebuilt");
            AssertValidCatalog(file);
        }

        [Theory]
        [InlineData("issue15590.pdf")]
        [InlineData("issue9105_other.pdf")]
        public void RepairsFileWithoutUsablePageCount(string name)
        {
            PdfFile file = OpenCorpus(name);
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(file.Root.Get("Pages") is Dict);
        }

        [Fact]
        public void EveryCorpusFileOpensOrFailsWithAPdfException()
        {
            int opened = 0, total = 0;
            var unexpected = new List<string>();
            foreach (string path in Directory.GetFiles(PdfsDir(), "*.pdf"))
            {
                total++;
                try
                {
                    PdfFile file = PdfFile.Open(File.ReadAllBytes(path));
                    Assert.True(file.Root.Get("Pages") is Dict);
                    opened++;
                }
                catch (PdfException)
                {
                    // Encrypted files without a handler, unsupported filters, hopeless damage.
                }
                catch (Exception ex)
                {
                    unexpected.Add(Path.GetFileName(path) + ": " + ex.GetType().Name + " " + ex.Message);
                }
            }
            Assert.True(unexpected.Count == 0, string.Join("\n", unexpected.ToArray()));
            Assert.True(total > 1000, "corpus unexpectedly small: " + total);
            Assert.True(opened >= 850, "only " + opened + " of " + total + " files opened");
        }
    }
}
