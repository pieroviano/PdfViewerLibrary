using System.IO;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>Link kinds of remote and launch actions, and raw URI strings.</summary>
    public class PdfWrapperActionTests
    {
        private static IPdfWrapper OpenActions(string directory, PdfEngineKind engine)
        {
            var path = Path.Combine(directory, "actions.pdf");
            File.WriteAllBytes(path, TestPdfBuilder.BuildActions());
            return TestFiles.Open(path, engine);
        }

        [Theory]
        [AllEngines]
        public void GetLinks_ReportsGoToRLaunchAndUriActionsWithTheirKind(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory, engine))
            {
                var links = wrapper.GetLinks(1);

                Assert.Equal(3, links.Count);
                Assert.Equal(LinkActionKind.ActionGoToR, links[0].Action.Kind);
                Assert.Equal(LinkActionKind.ActionLaunch, links[1].Action.Kind);
                Assert.Equal(LinkActionKind.ActionUri, links[2].Action.Kind);
            }
        }

        [Theory]
        [AllEngines]
        public void Outline_ReportsAGoToRItemWithItsKind(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory, engine))
            {
                var item = Assert.Single(wrapper.Outline);

                Assert.Equal("Remote", item.Title);
                Assert.Equal(LinkActionKind.ActionGoToR, item.GetKind());
            }
        }

        [Theory]
        [AllEngines]
        public void GetLinks_ReturnsTheRawUriStringOfTheFile(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory, engine))
            {
                var uri = PageLinkUriHelper.GetInstance(wrapper.GetLinks(1)[2].Action.Item);

                Assert.Equal(TestPdfBuilder.SchemeLessUri, uri.Url);
            }
        }

        [Fact]
        public void GetLinks_OfTheLastPage_NativeReturnsNothingAndManagedReturnsTheLinks()
        {
            using (var files = new TestFiles())
            {
                var path = Path.Combine(files.Directory, "lastpage.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildActions(linkPageLast: true));

                using (var managed = TestFiles.Open(path, PdfEngineKind.Managed))
                {
                    Assert.Equal(3, managed.GetLinks(2).Count);
                }

                // Known native defect (PdfEngine/corpus/ACCEPTANCE.md): the last page never has links.
                using (var native = TestFiles.Open(path, PdfEngineKind.Native))
                {
                    Assert.Empty(native.GetLinks(2));
                }
            }
        }

        [Theory]
        [AllEngines]
        public void GetLinks_GoToRWithANamedDestination_IsStillAGoToRLink(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            {
                var path = Path.Combine(files.Directory, "named.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildActions(
                    goToRAction: "<< /S /GoToR /F (" + TestPdfBuilder.RemoteFile + ") /D (chapter1) >>"));
                using (var wrapper = TestFiles.Open(path, engine))
                {
                    var link = wrapper.GetLinks(1)[0];

                    Assert.Equal(LinkActionKind.ActionGoToR, link.Action.Kind);
                    // Neither engine exposes the file name or the remote name of a GoToR link through the interfaces.
                    Assert.Null(PageLinkGoToHelper.GetInstance(link.Action.Item).DestinationName);
                }
            }
        }

        [Theory]
        [AllEngines]
        public void GetLinks_JavaScriptAction_IsReportedAsUnknown(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            {
                var path = Path.Combine(files.Directory, "js.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildActions(
                    launchAction: "<< /S /JavaScript /JS (app.launchURL\\(\"http://x\"\\)) >>"));
                using (var wrapper = TestFiles.Open(path, engine))
                {
                    Assert.Equal(LinkActionKind.ActionUnknown, wrapper.GetLinks(1)[1].Action.Kind);
                }
            }
        }

        [Fact]
        public void Managed_InvalidMediaBox_FallsBackToLetterSize()
        {
            using (var files = new TestFiles())
            {
                // Same length, so the cross-reference offsets stay valid.
                var text = System.Text.Encoding.ASCII.GetString(TestPdfBuilder.BuildActions())
                    .Replace("/MediaBox [0 0 612 792]", "/MediaBox [0 0 abc 792]");
                var path = Path.Combine(files.Directory, "badbox.pdf");
                File.WriteAllBytes(path, System.Text.Encoding.ASCII.GetBytes(text));
                using (var wrapper = TestFiles.Open(path, PdfEngineKind.Managed))
                {
                    Assert.Equal(612 * 254.0 / 72, wrapper.Pages[1].Width, 3);
                    Assert.Equal(792 * 254.0 / 72, wrapper.Pages[1].Height, 3);
                    Assert.Equal(0, wrapper.Pages[1].Rotation);
                }
            }
        }

        [Fact]
        public void ExportHtmlParams_DefaultsAreTheSameOnBothEngines()
        {
            var managed = ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Managed);
            var native = ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Native);

            Assert.Equal(native.ImageExtension, managed.ImageExtension);
            Assert.Equal(native.EncodeName, managed.EncodeName);
            Assert.Equal(native.OutputHiddenText, managed.OutputHiddenText);
            Assert.Equal(native.IgnoreImages, managed.IgnoreImages);
            Assert.Equal(native.HtmlLinks, managed.HtmlLinks);
            Assert.Equal(native.ComplexMode, managed.ComplexMode);
            Assert.Equal(native.NoFrames, managed.NoFrames);
            Assert.Equal(native.Zoom, managed.Zoom);
            Assert.Equal(native.JpegQuality, managed.JpegQuality);
        }

        [Fact]
        public void ParamHelpers_FollowTheRequestedEngine()
        {
            Assert.IsType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance(PdfEngineKind.Managed));
            Assert.IsType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Managed));
            Assert.IsNotType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance(PdfEngineKind.Native));
            Assert.IsNotType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Native));
        }
    }
}
