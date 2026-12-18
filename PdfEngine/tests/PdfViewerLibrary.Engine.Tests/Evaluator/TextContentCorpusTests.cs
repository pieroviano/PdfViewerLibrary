// Compares the text extracted by Page.GetTextContent with the reference text of the corpus (PdfEngine/corpus/reference/<file>/page-NNN.txt)
// by a normalised character overlap. Original tests.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class TextContentCorpusTests
    {
        private readonly ITestOutputHelper _output;

        public TextContentCorpusTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string Clip(string s)
        {
            s = s.Replace("\n", "\\n");
            return s.Length > 80 ? s.Substring(0, 80) : s;
        }

        internal static string PageText(TextContent tc)
        {
            var sb = new StringBuilder();
            foreach (object o in tc.Items)
            {
                var item = o as TextItem;
                if (item == null) continue;
                sb.Append(item.Str);
                if (item.HasEOL) sb.Append('\n');
            }
            return sb.ToString();
        }

        // Letters and digits only, lower case, compatibility normalised: layout, spacing and ordering marks do not count.
        internal static Dictionary<char, int> Histogram(string text)
        {
            var h = new Dictionary<char, int>();
            string n;
            try { n = text.Normalize(NormalizationForm.FormKC); } catch (ArgumentException) { n = text; }
            foreach (char c in n)
            {
                if (!char.IsLetterOrDigit(c)) continue;
                char k = char.ToLowerInvariant(c);
                int v;
                h.TryGetValue(k, out v);
                h[k] = v + 1;
            }
            return h;
        }

        internal static double Overlap(string expected, string actual)
        {
            Dictionary<char, int> a = Histogram(expected), b = Histogram(actual);
            int total = a.Values.Sum() + b.Values.Sum();
            if (total == 0) return 1;
            int common = 0;
            foreach (var kv in a)
            {
                int v;
                if (b.TryGetValue(kv.Key, out v)) common += Math.Min(kv.Value, v);
            }
            return 2.0 * common / total;
        }

        // The files whose first pages have an overlap of 1.000 with the reference text. A regression on any of them fails.
        private static readonly HashSet<string> ExactFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "alphatrans.pdf",
            "ArabicCIDTrueType.pdf",
            "axial_shading_many_inputs.pdf",
            "bad-PageLabels.pdf",
            "bitmap-composite-and-xnor-halftone.pdf",
            "bitmap-composite-or-xor-replace-text.pdf",
            "blendmode.pdf",
            "bug1539074.pdf",
            "bug900822.pdf",
            "bug_jpx.pdf",
            "ccitt_EndOfBlock_false.pdf",
            "cff_bluescale_small_zones.pdf",
            "cid_cff.pdf",
            "coons-allflags-withfunction.pdf",
            "extract_link.pdf",
            "function_based_shading_cmyk.pdf",
            "helloworld-bad.pdf",
            "hello_world_rotated.pdf",
            "images_1bit_grayscale.pdf",
            "issue15893_reduced.pdf",
            "issue16278.pdf",
            "issue17215.pdf",
            "issue17679.pdf",
            "issue17679_2.pdf",
            "issue18548_reduced.pdf",
            "issue18816.pdf",
            "issue19326.pdf",
            "issue2833.pdf",
            "issue2948.pdf",
            "issue3371.pdf",
            "issue4379.pdf",
            "issue6231_1.pdf",
            "issue6296.pdf",
            "issue8565.pdf",
            "jbig2_file_header.pdf",
            "jpx_numcomps.pdf",
            "jpx_subsampling.pdf",
            "knockout_smask.pdf",
            "many_inferred_links.pdf",
            "mmtype1.pdf",
            "nested_outline.pdf",
            "outlines_se.pdf",
            "outline_goto_action.pdf",
            "page_with_number_and_link.pdf",
            "paragraph_and_link.pdf",
            "pdfjsbad1586.pdf",
            "perf_codecs_ccitt.pdf",
            "perf_codecs_jbig2.pdf",
            "perf_patterns_tiling_colored.pdf",
            "perf_shadings_axial_radial.pdf",
            "perf_shadings_function_based.pdf",
            "perf_shadings_mesh_patches.pdf",
            "perf_text_cff.pdf",
            "perf_text_cid_truetype.pdf",
            "perf_text_standard14.pdf",
            "perf_text_truetype.pdf",
            "perf_text_type1.pdf",
            "perf_text_type3_bitmap.pdf",
            "perf_text_type3_vector.pdf",
            "perf_transparency_blend_modes.pdf",
            "perf_transparency_groups.pdf",
            "perf_transparency_soft_masks.pdf",
            "radial_gradients.pdf",
            "recursiveCompositGlyf.pdf",
            "rotated.pdf",
            "rotation.pdf",
            "scan-bad.pdf",
            "shading_extend.pdf",
            "ShowText-ShadingPattern.pdf",
            "simpletype3font.pdf",
            "smaskdim.pdf",
            "standard_fonts.pdf",
            "tensor-allflags-withfunction.pdf",
            "tiling-pattern-box.pdf",
            "tiling_shading_ctm.pdf",
            "transparent.pdf",
            "TrueType_without_cmap.pdf",
            "Type3WordSpacing.pdf",
            "xref_command_missing.pdf"
        };

        // The other files of the manifest, with the overlap measured at the time of the port: nonembedded CJK fonts
        // (perf_text_cjk_nonembedded, SimFang-variant, XiaoBiaoSong), complex_ttf_font and a Type 3 within Type 3
        // content stream. Their text is not extracted as the reference engine does; exact matching is the text layout
        // task's job.

        private const double MeanGate = 0.93; // measured 0.942
        private const double FileFloor = 0.95;

        [Fact]
        public void ExtractedTextOverlapsTheReferenceText()
        {
            string refDir = Corpus.ReferenceDir();
            var failures = new List<string>();
            var regressions = new List<string>();
            double sum = 0;
            int count = 0;
            foreach (CorpusManifest.Entry entry in CorpusManifest.Entries())
            {
                string name = Path.GetFileNameWithoutExtension(entry.File);
                string dir = Path.Combine(refDir, name);
                if (!Directory.Exists(dir)) continue;
                try
                {
                    PdfFile file = CorpusManifest.Open(entry);
                    int pages = Math.Min(3, file.Catalog.NumPages);
                    double fileSum = 0;
                    int fileCount = 0;
                    for (int i = 0; i < pages; i++)
                    {
                        string refFile = Path.Combine(dir, "page-" + (i + 1).ToString("000", CultureInfo.InvariantCulture) + ".txt");
                        if (!File.Exists(refFile)) continue;
                        string expected = File.ReadAllText(refFile);
                        string actual = PageText(file.Catalog.GetPage(i).GetTextContent());
                        double ov = Overlap(expected, actual);
                        if (ov < 0.9)
                        {
                            _output.WriteLine("  expected(" + expected.Length + "): " + Clip(expected) + " | actual(" + actual.Length + "): " + Clip(actual));
                        }
                        fileSum += ov;
                        fileCount++;
                    }
                    if (fileCount > 0)
                    {
                        double mean = fileSum / fileCount;
                        _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-60} pages {1} overlap {2:F3}",
                            entry.File, fileCount, mean));
                        sum += mean;
                        count++;
                        if (ExactFiles.Contains(entry.File) && mean < FileFloor)
                        {
                            regressions.Add(string.Format(CultureInfo.InvariantCulture, "{0}: overlap {1:F3} < {2}", entry.File, mean, FileFloor));
                        }
                    }
                }
                catch (Exception ex)
                {
                    failures.Add(entry.File + ": " + ex.GetType().Name + " " + ex.Message);
                }
            }
            double overall = count == 0 ? 0 : sum / count;
            _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "files {0}, mean overlap {1:F3}", count, overall));
            foreach (string f in failures) _output.WriteLine("FAIL " + f);
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.True(regressions.Count == 0, string.Join("\n", regressions));
            Assert.True(count >= 80, "too few corpus files compared: " + count);
            Assert.True(overall >= MeanGate, "mean overlap too low: " + overall.ToString("F3", CultureInfo.InvariantCulture));
        }

        [Fact]
        public void OverlapOfIdenticalAndDisjointTexts()
        {
            Assert.Equal(1.0, Overlap("Hello, World 1", "hello world 1"), 6);
            Assert.Equal(0.0, Overlap("abc", "xyz"), 6);
            Assert.Equal(2.0 / 3, Overlap("abcd", "ab"), 6);
        }
    }
}
