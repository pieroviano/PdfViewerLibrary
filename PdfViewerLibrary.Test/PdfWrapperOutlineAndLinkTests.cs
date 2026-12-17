using System.Drawing;
using System.Linq;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of bookmarks (outline), link annotations and named destinations.
    /// </summary>
    public class PdfWrapperOutlineAndLinkTests
    {
        [Theory]
        [AllEngines]
        public void Outline_ListsTheTopLevelBookmarksWithTheirChildren(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var outline = wrapper.Outline;

                Assert.Equal(new[] { TestPdfBuilder.OutlineIntroduction, TestPdfBuilder.OutlineChapterTwo },
                    outline.Select(o => o.Title));
                Assert.Equal(1, outline[0].KidsCount);
                Assert.Equal(TestPdfBuilder.OutlineDetails, outline[0].Children.Single().Title);
                Assert.Equal(0, outline[1].KidsCount);
                Assert.Empty(outline[1].Children);
            }
        }

        [Theory]
        [AllEngines]
        public void Outline_ItemsAreGoToActionsWithTheirTargetPage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var outline = wrapper.Outline;

                Assert.All(outline, o => Assert.Equal(LinkActionKind.ActionGoTo, o.GetKind()));
                Assert.Equal(1, outline[0].Destination.Page);
                Assert.Equal(1, outline[0].Children[0].Destination.Page);
                // "Chapter Two" points at the named destination on page 2.
                Assert.Equal(2, outline[1].Destination.Page);
            }
        }

        [Theory]
        [AllEngines]
        public void Outline_DoActionDoesNotReportAnErrorOrMoveThePage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                // OutlineItem.DoAction returns -1 when the native action throws.
                Assert.NotEqual(-1, wrapper.Outline[0].DoAction());
                Assert.NotEqual(-1, wrapper.Outline[1].DoAction());
                // The action only reports; it does not navigate.
                Assert.Equal(1, wrapper.CurrentPage);
            }
        }

        [Theory]
        [AllEngines]
        public void OutlineItemHelper_WrapsTheSameNativeItem(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var copy = OutlineItemHelper.GetInstance(wrapper.Outline[0]);

                Assert.Equal(TestPdfBuilder.OutlineIntroduction, copy.Title);
                Assert.Equal(1, copy.KidsCount);
            }
        }

        [Theory]
        [AllEngines]
        public void GetLinks_ReturnsTheLinkAnnotationsOfThePage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var links = wrapper.GetLinks(1);

                Assert.Equal(2, links.Count);
                Assert.Equal(new Rectangle(72, 600, 228, 30), links[0].Bounds);
                Assert.Equal(LinkActionKind.ActionUri, links[0].Action.Kind);
                Assert.Equal(new Rectangle(72, 550, 228, 30), links[1].Bounds);
                Assert.Equal(LinkActionKind.ActionGoTo, links[1].Action.Kind);
                Assert.Empty(wrapper.GetLinks(2));
            }
        }

        [Theory]
        [AllEngines]
        public void PageLinkUriHelper_ExposesTheUrl(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var uri = PageLinkUriHelper.GetInstance(wrapper.GetLinks(1)[0].Action.Item);

                Assert.Equal(TestPdfBuilder.Uri, uri.Url);
                Assert.Equal(LinkActionKind.ActionUri, uri.Kind);
            }
        }

        [Theory]
        [AllEngines]
        public void PageLinkGoToHelper_ExposesTheNamedDestination(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var goTo = PageLinkGoToHelper.GetInstance(wrapper.GetLinks(1)[1].Action.Item);

                Assert.Equal(TestPdfBuilder.NamedDestination, goTo.DestinationName);
                Assert.Equal(2, goTo.Destination.Page);
                Assert.Equal(LinkActionKind.ActionGoTo, goTo.Kind);
            }
        }

        [Theory]
        [AllEngines]
        public void PageLinkAction_ItemCanBeReplaced(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var links = wrapper.GetLinks(1);
                var action = links[0].Action;

                action.Item = links[1].Action.Item;

                Assert.Equal(LinkActionKind.ActionGoTo, action.Kind);
            }
        }

        [Theory]
        [AllEngines]
        public void FindDestination_ResolvesANamedDestination(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var destination = wrapper.FindDestination(TestPdfBuilder.NamedDestination);

                // [page2 /XYZ 0 800 0]
                Assert.Equal(2, destination.Page);
                Assert.Equal(800, destination.Top);
                Assert.Equal(0, destination.Left);
                Assert.True(destination.ChangeTop);
                Assert.True(destination.ChangeLeft);
                Assert.True(destination.ChangeZoom);
                Assert.Equal(0, destination.Zoom);
                Assert.Equal(0, destination.Bottom);
                Assert.Equal(0, destination.Right);
            }
        }

        [Theory]
        [AllEngines]
        public void FindDestination_ForAnUnknownName_ReturnsNoPage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(0, wrapper.FindDestination("does-not-exist").Page);
            }
        }
    }
}
