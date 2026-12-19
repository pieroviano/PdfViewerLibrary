using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Following a link of the page in a <see cref="PdfViewerControl" /> on GTK, where the mouse handlers are fed
    /// from the pointer events of the page view (the Windows build gets them from a global hook).
    /// </summary>
    public class PdfViewerControlLinkTests
    {
        private static readonly BindingFlags NonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        // Loads the test document in a hosted viewer and waits for what the tests depend on: the page view has its
        // allocation and the document has stopped rendering.
        private static void WithLoadedViewer(Action<PdfViewerControl, PageViewer> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    var result = false;
                    viewer.LoadPdf(files.PdfPath, true, ref result);
                    Assert.True(result);
                    var pageView = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                    try
                    {
                        Ui.WaitForAllocation(pageView);
                        var document = viewer.PdfDocument;
                        var last = DateTime.UtcNow;
                        EventHandler onRender = (s, e) => last = DateTime.UtcNow;
                        EventHandler<Args.RenderNotifyFinishedArgs> onNotify = (s, e) => last = DateTime.UtcNow;
                        document.RenderFinished += onRender;
                        document.RenderNotifyFinished += onNotify;
                        try
                        {
                            Ui.PumpUntil(() => !document.IsBusy && DateTime.UtcNow - last > TimeSpan.FromMilliseconds(500));
                        }
                        finally
                        {
                            document.RenderFinished -= onRender;
                            document.RenderNotifyFinished -= onNotify;
                        }

                        test(viewer, pageView);
                    }
                    finally
                    {
                        form.Close();
                    }
                }
            });
        }

        // The first point of the page view (client coordinates) on a GoTo link, found with the viewer's own link search.
        private static Point FindGoToLink(PdfViewerControl viewer, PageViewer pageView)
        {
            var searchLink = typeof(PdfViewerControl).GetMethod("SearchLink", NonPublic);
            for (var y = 0; y < pageView.Height; y += 3)
            {
                for (var x = 0; x < pageView.Width; x += 3)
                {
                    var screen = pageView.PointToScreen(new Point(x, y));
                    var link = (IPageLink)searchLink.Invoke(viewer, new object[] { screen });
                    if (link != null && link.Action.Kind == PdfViewerLibrary.Enums.LinkActionKind.ActionGoTo)
                    {
                        return new Point(x, y);
                    }
                }
            }

            throw new Xunit.Sdk.XunitException("no point of the page view is on the GoTo link");
        }

        // A click the way the GTK click gesture of the control delivers it: the pressed and released handlers of the
        // control, which raise OnMouseDown / OnMouseUp (and so the PointerDown / PointerUp events of the page view).
        private static void Click(Control control, MouseButtons button, Point location)
        {
            var pressed = typeof(Control).GetMethod("HandlePointerPressed", NonPublic);
            var released = typeof(Control).GetMethod("HandlePointerReleased", NonPublic);
            Assert.True(pressed != null && released != null, "the pointer handlers of the GTK control layer were not found");
            pressed.Invoke(control, new object[] { button, 1, (double)location.X, (double)location.Y });
            released.Invoke(control, new object[] { button, false, (double)location.X, (double)location.Y });
        }

        // Waits for the destination page; on a timeout the failure says what the click did (the page right after it).
        private static void WaitForPage2(PdfViewerControl viewer)
        {
            var afterClick = viewer.PdfDocument.CurrentPage;
            try
            {
                Ui.PumpUntil(() => viewer.PdfDocument.CurrentPage == 2);
            }
            catch (TimeoutException error)
            {
                throw new Xunit.Sdk.XunitException(
                    $"the page was {afterClick} right after the click and is {viewer.PdfDocument.CurrentPage} now: {error.Message}");
            }

            Assert.Equal(2, viewer.PdfDocument.CurrentPage);
        }

        [Fact]
        public void ClickingAGoToLink_ShowsTheDestinationPage()
        {
            WithLoadedViewer((viewer, pageView) =>
            {
                var searchLink = typeof(PdfViewerControl).GetMethod("SearchLink", NonPublic);
                var mouseDown = typeof(PdfViewerControl).GetMethod("HookManager_MouseDown", NonPublic);
                var onLink = pageView.PointToScreen(FindGoToLink(viewer, pageView));
                Assert.NotNull(searchLink.Invoke(viewer, new object[] { onLink }));
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);

                mouseDown.Invoke(viewer, new object[] { viewer, new MouseEventArgs(MouseButtons.Left, 1, onLink.X, onLink.Y, 0) });

                WaitForPage2(viewer);
            });
        }

        [Fact]
        public void ClickingAGoToLink_ThroughThePointerEventsOfThePageView_ShowsTheDestinationPage()
        {
            WithLoadedViewer((viewer, pageView) =>
            {
                var onLink = FindGoToLink(viewer, pageView);
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);

                // The right button does not follow a link.
                Click(pageView, MouseButtons.Right, onLink);
                Ui.Pump();
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);

                // Neither does a left click away from the link.
                Click(pageView, MouseButtons.Left, new Point(0, 0));
                Ui.Pump();
                Assert.Equal(1, viewer.PdfDocument.CurrentPage);

                Click(pageView, MouseButtons.Left, onLink);

                WaitForPage2(viewer);
            });
        }
    }
}
