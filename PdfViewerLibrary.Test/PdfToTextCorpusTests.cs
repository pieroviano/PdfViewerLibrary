using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CoreLibrary.StringManipulation;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>Skips a theory when the corpus outputs of the native engine are not on this machine.</summary>
    public sealed class CorpusTheoryAttribute : TheoryAttribute
    {
        public CorpusTheoryAttribute()
        {
            if (!CorpusReference.IsAvailable)
            {
                Skip = "The corpus or its reference outputs are not available (see PdfEngine/corpus/ACCEPTANCE.md).";
            }
        }
    }

    /// <summary>
    /// The text the viewer's PdfToText / <see cref="PdfToTextUtility" /> produce (page text, tabs and diacritics replaced)
    /// through the managed engine, against what the native engine produced for the same corpus files.
    /// </summary>
    public class PdfToTextCorpusTests
    {
        private static string Convert(string text)
        {
            return text?.ReplaceTabsWithSpaces().ReplaceDiacritics();
        }

        private static string FindPassword(string file)
        {
            return CorpusReference.FindManifestPassword(file);
        }

        private static IEnumerable<string> ReferencePages(string name)
        {
            var directory = Path.Combine(CorpusReference.ReferenceDir, Path.GetFileNameWithoutExtension(name));
            return Directory.GetFiles(directory, "page-*.txt").OrderBy(f => f, StringComparer.Ordinal);
        }

        [CorpusFact]
        public void PdfToText_ManagedEngine_MatchesTheNativeCorpusText()
        {
            var total = 0;
            var matching = 0;
            var different = new List<string>();
            foreach (var reference in CorpusReference.Documents())
            {
                var file = (string) reference["file"];
                var path = Path.Combine(CorpusReference.PdfsDir, file);
                if (file == "_testpdfbuilder.pdf" || !(bool) reference["loaded"] || !File.Exists(path))
                {
                    continue;
                }

                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Managed))
                {
                    var password = FindPassword(file);
                    wrapper.UserPassword = password;
                    wrapper.OwnerPassword = password;
                    if (!wrapper.LoadPdf(path))
                    {
                        continue;
                    }

                    foreach (var pageFile in ReferencePages(file))
                    {
                        var name = Path.GetFileNameWithoutExtension(pageFile);
                        var number = int.Parse(name.Substring("page-".Length));
                        if (number > wrapper.PageCount)
                        {
                            continue;
                        }

                        var expected = Convert(File.ReadAllText(pageFile, Encoding.UTF8));
                        string actual;
                        try
                        {
                            actual = Convert(wrapper.Pages[number].Text);
                        }
                        catch (Exception ex)
                        {
                            actual = "<" + ex.GetType().Name + ">";
                        }

                        total++;
                        if (expected == actual)
                        {
                            matching++;
                        }
                        else
                        {
                            different.Add(file + "/" + number);
                        }
                    }
                }
            }

            // Recorded in PdfEngine/corpus/ACCEPTANCE.md ("Text fidelity"); raise when the rate improves.
            Assert.True(total >= 120, "Too few pages were compared: " + total);
            Assert.True(matching >= 103,
                matching + " of " + total + " pages match the native text. Differing: " + string.Join(", ", different));
        }

        [CorpusTheory]
        [InlineData("alphatrans.pdf")]
        [InlineData("paragraph_and_link.pdf")]
        [InlineData("rotation.pdf")]
        public void PdfToTextUtility_ManagedEngine_ReturnsTheNativeText(string file)
        {
            var path = Path.Combine(CorpusReference.PdfsDir, file);
            var expected = string.Join("\n",
                ReferencePages(file).Select(f => Convert(File.ReadAllText(f, Encoding.UTF8))));
            var previous = PdfWrapperCreator.Engine;
            try
            {
                PdfWrapperCreator.Engine = PdfEngineKind.Managed;
                var actual = PdfToTextUtility.CreateInstance().RecognizeFile(path, 120000);
                Assert.Equal(expected, actual);
            }
            finally
            {
                PdfWrapperCreator.Engine = previous;
            }
        }
    }
}
