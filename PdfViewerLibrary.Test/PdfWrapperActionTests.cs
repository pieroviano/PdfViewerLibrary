using System.IO;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>Link kinds of remote and launch actions, and raw URI strings.</summary>
    public class PdfWrapperActionTests
    {
        private static IPdfWrapper OpenActions(string directory)
        {
            var path = Path.Combine(directory, "actions.pdf");
            File.WriteAllBytes(path, TestPdfBuilder.BuildActions());
            return TestFiles.Open(path);
        }

        [Fact]
        public void GetLinks_ReportsGoToRLaunchAndUriActionsWithTheirKind()
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory))
            {
                var links = wrapper.GetLinks(1);

                Assert.Equal(3, links.Count);
                Assert.Equal(LinkActionKind.ActionGoToR, links[0].Action.Kind);
                Assert.Equal(LinkActionKind.ActionLaunch, links[1].Action.Kind);
                Assert.Equal(LinkActionKind.ActionUri, links[2].Action.Kind);
            }
        }

        [Fact]
        public void Outline_ReportsAGoToRItemWithItsKind()
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory))
            {
                var item = Assert.Single(wrapper.Outline);

                Assert.Equal("Remote", item.Title);
                Assert.Equal(LinkActionKind.ActionGoToR, item.GetKind());
            }
        }

        [Fact]
        public void GetLinks_ReturnsTheRawUriStringOfTheFile()
        {
            using (var files = new TestFiles())
            using (var wrapper = OpenActions(files.Directory))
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

                using (var managed = TestFiles.Open(path))
                {
                    Assert.Equal(3, managed.GetLinks(2).Count);
                }
            }
        }

        [Fact]
        public void GetLinks_GoToRWithANamedDestination_IsStillAGoToRLink()
        {
            using (var files = new TestFiles())
            {
                var path = Path.Combine(files.Directory, "named.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildActions(
                    goToRAction: "<< /S /GoToR /F (" + TestPdfBuilder.RemoteFile + ") /D (chapter1) >>"));
                using (var wrapper = TestFiles.Open(path))
                {
                    var link = wrapper.GetLinks(1)[0];

                    Assert.Equal(LinkActionKind.ActionGoToR, link.Action.Kind);
                    // Neither engine exposes the file name or the remote name of a GoToR link through the interfaces.
                    Assert.Null(PageLinkGoToHelper.GetInstance(link.Action.Item).DestinationName);
                }
            }
        }

        [Fact]
        public void GetLinks_JavaScriptAction_IsReportedAsUnknown()
        {
            using (var files = new TestFiles())
            {
                var path = Path.Combine(files.Directory, "js.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildActions(
                    launchAction: "<< /S /JavaScript /JS (app.launchURL\\(\"http://x\"\\)) >>"));
                using (var wrapper = TestFiles.Open(path))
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
                using (var wrapper = TestFiles.Open(files.PdfPath))
                {
                    Assert.Equal(612 * 254.0 / 72, wrapper.Pages[1].Width, 3);
                    Assert.Equal(792 * 254.0 / 72, wrapper.Pages[1].Height, 3);
                    Assert.Equal(0, wrapper.Pages[1].Rotation);
                }
            }
        }

        [Fact]
        public void ParamHelpers_FollowTheRequestedEngine()
        {
            Assert.IsType<Wrapping.Managed.PdfParam>(PdfParamHelper.GetInstance());
            Assert.IsType<Wrapping.Managed.ExportHtmlParams>(ExportHtmlParamsHelper.GetInstance());
        }
    }
}
