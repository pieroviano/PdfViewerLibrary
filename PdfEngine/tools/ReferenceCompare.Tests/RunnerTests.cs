// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NSubstitute;
using Xunit;

namespace PdfEngine.ReferenceCompare.Tests
{
    public class RunnerTests
    {
        [Fact]
        public void FilterAcceptsAlternativesAndIgnoresEmptyOnes()
        {
            Assert.True(CompareRunner.MatchesFilter("Alpha.pdf", "beta|alpha"));
            Assert.True(CompareRunner.MatchesFilter("beta.pdf", "alpha||beta"));
            Assert.False(CompareRunner.MatchesFilter("gamma.pdf", "alpha||beta"));
            Assert.False(CompareRunner.MatchesFilter("gamma.pdf", "|"));
        }

        static RunConfig Setup(string root, out string refDir)
        {
            string pdfs = Path.Combine(root, "pdfs"); Directory.CreateDirectory(pdfs);
            refDir = Path.Combine(root, "reference", "doc"); Directory.CreateDirectory(refDir);
            File.WriteAllBytes(Path.Combine(pdfs, "doc.pdf"), new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(root, "manifest.json"), "{ \"files\": [ { \"file\": \"doc.pdf\", \"password\": \"pw\" } ] }");
            File.WriteAllText(Path.Combine(refDir, "document.json"),
                "{ \"loaded\": true, \"pageCount\": 1, \"metadata\": {}, \"outline\": [], \"pages\": [ { \"index\": 1, \"widthPoints\": 10, \"heightPoints\": 10, \"rotation\": 0, \"links\": [] } ] }");
            File.WriteAllText(Path.Combine(refDir, "page-001.txt"), "hello\n");
            TestUtil.Noise(20, 20, 1).SavePng(Path.Combine(refDir, "render-001-72-aa.png"));
            return new RunConfig
            {
                ManifestPath = Path.Combine(root, "manifest.json"), PdfsDir = pdfs,
                ReferenceDir = Path.Combine(root, "reference"), OutDir = Path.Combine(root, "out")
            };
        }

        static DocumentData MatchingData()
        {
            var d = new DocumentData { Loaded = true, PageCount = 1 };
            d.Pages.Add(new PageData { Index = 1, WidthPoints = 10, HeightPoints = 10 });
            return d;
        }

        [Fact]
        public void UnsupportedFeaturesAreSkippedAndDocumentDataIsCompared()
        {
            string root = TestUtil.TempDir();
            try
            {
                string refDir;
                var config = Setup(root, out refDir);
                var engine = Substitute.For<IEngineUnderTest>();
                engine.Name.Returns("fake");
                engine.GetDocumentData().Returns(MatchingData());
                engine.GetPageText(1).Returns(x => { throw new EngineFeatureNotSupportedException("text"); });
                engine.RenderPage(1, 72, true).Returns(x => { throw new EngineFeatureNotSupportedException("rendering"); });

                var report = CompareRunner.Run(config, () => engine, null);
                var doc = report.Documents.Single();
                engine.Received(1).Load(Arg.Any<byte[]>(), "pw");
                Assert.Equal(CheckStatus.Pass, doc.Status);
                Assert.Equal(CheckStatus.Pass, doc.Checks.Single(c => c.Kind == "document").Status);
                Assert.Equal(CheckStatus.Skip, doc.Checks.Single(c => c.Kind == "text").Status);
                var image = doc.Checks.Single(c => c.Kind == "image" && c.Variant == "72-aa");
                Assert.Equal(CheckStatus.Skip, image.Status);
                Assert.Contains("not supported", image.Message);
                // Variants without a reference image are skipped as well.
                Assert.Equal("no reference image", doc.Checks.Single(c => c.Kind == "image" && c.Variant == "150-aa").Message);
                Assert.Equal(0, report.Count(CheckStatus.Fail));
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void FailingImageWritesDiffImageAndReports()
        {
            string root = TestUtil.TempDir();
            try
            {
                string refDir;
                var config = Setup(root, out refDir);
                var engine = Substitute.For<IEngineUnderTest>();
                engine.Name.Returns("fake");
                engine.GetDocumentData().Returns(MatchingData());
                engine.GetPageText(1).Returns("hello\r\n");
                engine.RenderPage(1, 72, true).Returns(TestUtil.Noise(20, 20, 2));
                engine.RenderPage(1, 150, true).Returns(x => { throw new EngineFeatureNotSupportedException("rendering"); });
                engine.RenderPage(1, 150, false).Returns(x => { throw new EngineFeatureNotSupportedException("rendering"); });

                var report = CompareRunner.Run(config, () => engine, null);
                var doc = report.Documents.Single();
                Assert.Equal(CheckStatus.Fail, doc.Status);
                Assert.Equal(CheckStatus.Pass, doc.Checks.Single(c => c.Kind == "text").Status);
                var image = doc.Checks.Single(c => c.Kind == "image" && c.Variant == "72-aa");
                Assert.Equal(CheckStatus.Fail, image.Status);
                Assert.True(image.Metrics["overTolerancePercent"] > 50);
                Assert.True(File.Exists(Path.Combine(config.OutDir, image.DiffImage)));
                Assert.Equal(1, report.Distributions.Count(d => d.StartsWith("ssim: n=1")));

                ReportWriter.Write(report, config.OutDir);
                var json = JObject.Parse(File.ReadAllText(Path.Combine(config.OutDir, "report.json")));
                Assert.Equal("fail", (string)json["documents"][0]["status"]);
                Assert.Equal(1, (int)json["totals"]["documentsFail"]);
                Assert.Equal(16, (int)json["thresholds"]["pixelTolerance"]);
                string html = File.ReadAllText(Path.Combine(config.OutDir, "report.html"));
                Assert.Contains("doc.pdf", html);
                Assert.Contains("diff/doc/render-001-72-aa-diff.png", html);
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void EngineThatCannotOpenIsAFailureUnlessNoPasswordAndReferenceFailed()
        {
            string root = TestUtil.TempDir();
            try
            {
                string refDir;
                var config = Setup(root, out refDir);
                var engine = Substitute.For<IEngineUnderTest>();
                engine.When(e => e.Load(Arg.Any<byte[]>(), Arg.Any<string>())).Do(x => { throw new InvalidOperationException("boom"); });
                var report = CompareRunner.Run(config, () => engine, null);
                var open = report.Documents.Single().Checks.Single();
                Assert.Equal(CheckStatus.Fail, open.Status);
                Assert.Contains("boom", open.Message);

                // The reference did not load it and the manifest has no password: skipped, not failed.
                File.WriteAllText(Path.Combine(refDir, "document.json"), "{ \"loaded\": false, \"pageCount\": 0 }");
                File.WriteAllText(config.ManifestPath, "{ \"files\": [ { \"file\": \"doc.pdf\", \"password\": null } ] }");
                report = CompareRunner.Run(config, () => engine, null);
                Assert.Equal(CheckStatus.Skip, report.Documents.Single().Status);

                // With a password the new engine is expected to open it.
                File.WriteAllText(config.ManifestPath, "{ \"files\": [ { \"file\": \"doc.pdf\", \"password\": \"pw\" } ] }");
                report = CompareRunner.Run(config, () => engine, null);
                Assert.Equal(CheckStatus.Fail, report.Documents.Single().Status);
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void CrashedMetadataStepInSummaryMakesMetadataDifferencesKnown()
        {
            string root = TestUtil.TempDir();
            try
            {
                string refDir;
                var config = Setup(root, out refDir);
                File.WriteAllText(Path.Combine(config.ReferenceDir, "summary.json"),
                    "{ \"documents\": [ { \"file\": \"doc.pdf\", \"status\": \"ok\", \"crashedSteps\": [ \"metadata.*\" ] } ] }");
                var data = MatchingData(); data.Metadata["title"] = "T";
                var engine = Substitute.For<IEngineUnderTest>();
                engine.GetDocumentData().Returns(data);
                engine.GetPageText(1).Returns("hello\n");
                engine.RenderPage(1, 72, true).Returns(x => { throw new EngineFeatureNotSupportedException("rendering"); });
                var check = CompareRunner.Run(config, () => engine, null).Documents.Single().Checks.Single(c => c.Kind == "document");
                Assert.Equal(CheckStatus.Pass, check.Status);
                Assert.Equal(new[] { KnownDefects.MetadataCrash }, check.KnownDefects.ToArray());
            }
            finally { Directory.Delete(root, true); }
        }
    }

    public class ReferenceSetTests
    {
        // Observed on the reference set itself (see ACCEPTANCE.md): identical images pass; aa against noaa of the
        // same page has few pixels over tolerance but a high SSIM.
        [Fact]
        public void ReferenceImagesAgainstThemselvesAndAaAgainstNoAa()
        {
            var rows = ReferenceValidator.Run(TestUtil.ReferenceDir(), new ComparisonOptions(), "alphatrans", 10, 1);
            Assert.Equal(2, rows.Count);
            var identity = rows.Single(r => r.Case == "identity-150-aa").Result;
            Assert.True(identity.Passed);
            Assert.Equal(1.0, identity.Ssim);
            Assert.Equal(1275 == identity.ReferenceWidth ? 1275 : identity.ReferenceWidth, identity.ActualWidth);

            var diff = rows.Single(r => r.Case == "aa-vs-noaa-150").Result;
            Assert.True(diff.SizeMatches);
            Assert.Equal(0.18277, diff.OverTolerancePercent, 4);
            Assert.Equal(0.99832, diff.Ssim, 4);
            Assert.Equal(255, diff.MaxChannelDifference);
        }
    }
}
