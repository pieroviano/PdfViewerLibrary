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

        [Fact]
        public void ClickingAGoToLink_ShowsTheDestinationPage()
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
                    Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                    Ui.Pump();
                    try
                    {
                        var pageView = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                        var searchLink = typeof(PdfViewerControl).GetMethod("SearchLink", NonPublic);
                        var mouseDown = typeof(PdfViewerControl).GetMethod("HookManager_MouseDown", NonPublic);

                        Point? onLink = null;
                        for (var y = 0; y < pageView.Height && onLink == null; y += 3)
                        {
                            for (var x = 0; x < pageView.Width && onLink == null; x += 3)
                            {
                                var screen = pageView.PointToScreen(new Point(x, y));
                                var link = (IPageLink)searchLink.Invoke(viewer, new object[] { screen });
                                if (link != null && link.Action.Kind == PdfViewerLibrary.Enums.LinkActionKind.ActionGoTo)
                                {
                                    onLink = screen;
                                }
                            }
                        }

                        Assert.True(onLink.HasValue, "no point of the page view is on the GoTo link");
                        Assert.Equal(1, viewer.PdfDocument.CurrentPage);

                        mouseDown.Invoke(viewer, new object[] { viewer, new MouseEventArgs(MouseButtons.Left, 1, onLink.Value.X, onLink.Value.Y, 0) });

                        Assert.Equal(2, viewer.PdfDocument.CurrentPage);
                    }
                    finally
                    {
                        form.Close();
                    }
                }
            });
        }
    }
}
