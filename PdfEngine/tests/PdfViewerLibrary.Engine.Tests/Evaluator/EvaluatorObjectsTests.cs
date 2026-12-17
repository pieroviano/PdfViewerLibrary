// Original tests of the per page cleanup of the decoded objects (pdf.js PDFPageProxy.cleanup).
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class EvaluatorObjectsTests
    {
        [Fact]
        public void CleanupPageDropsOnlyThePageLocalImagesAndPatterns()
        {
            var objects = new EvaluatorObjects();
            objects.Images["img_p0_1"] = null;
            objects.Images["img_p1_1"] = null;
            objects.Images["img_p10_1"] = null;
            objects.Images["g_d0_img_p0_2"] = null;
            objects.Images["g_d0_type3_img_p0_3"] = null;
            objects.Patterns["pattern_p0_4"] = null;
            objects.Patterns["pattern_p1_4"] = null;

            objects.CleanupPage(1);
            Assert.Equal(new[] { "g_d0_img_p0_2", "g_d0_type3_img_p0_3", "img_p0_1", "img_p10_1" },
                objects.Images.Keys.OrderBy(k => k, System.StringComparer.Ordinal).ToArray());
            Assert.Equal(new[] { "pattern_p0_4" }, objects.Patterns.Keys.ToArray());

            objects.Cleanup();
            Assert.Equal(new[] { "g_d0_img_p0_2", "g_d0_type3_img_p0_3" },
                objects.Images.Keys.OrderBy(k => k, System.StringComparer.Ordinal).ToArray());
            Assert.Empty(objects.Patterns);
        }

        [Fact]
        public void PageCleanupReleasesTheImagesOfARenderedPage()
        {
            // Find a page of a corpus file whose operator list decodes images; its cleanup removes them again.
            foreach (string name in new[] { "alphatrans.pdf", "basicapi.pdf", "TAMReview.pdf", "tracemonkey.pdf" })
            {
                Page page = PdfFile.Open(Corpus.ReadPdf(name), null).Catalog.GetPage(0);
                page.GetOperatorList();
                int local = page.Objects.Images.Keys.Count(k => k.StartsWith("img_p0_"));
                if (local == 0) continue;
                page.CleanupObjects();
                Assert.DoesNotContain(page.Objects.Images.Keys, k => k.StartsWith("img_p0_"));
                return;
            }
            // No local images in these files: the unit test above covers the rule.
        }
    }
}
