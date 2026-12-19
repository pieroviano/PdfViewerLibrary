using System;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Platform;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// What the sample application does with a real document: exports to JPEG and to a printed file, and the zoom
    /// rubber band on the page view.
    /// </summary>
    public class Phase4ExitTests
    {
        private static readonly BindingFlags NonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void ExportJpgDialog_ExportsEveryPageOfARealDocument()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                using (var document = TestFiles.Open(files.PdfPath))
                using (var dialog = new ExportJpg(document, files.PathFor("page.jpg")))
                {
                    Ui.ShowOffScreen(dialog);
                    Ui.Find<NumericUpDown>(dialog, "udResolution").Value = 72;
                    Ui.Find<NumericUpDown>(dialog, "udQuality").Value = 80;

                    Ui.Find<Button>(dialog, "btnExport").PerformClick();
                    // The dialog stays open and says that the export is finished (the scripted message box records it).
                    Ui.PumpUntil(() => Ui.Find<Button>(dialog, "btnExport").Enabled);
                    Assert.Contains(Gtk.Windows.Forms.Automation.UiAutomation.MessageBoxes.Calls, c => c.Caption == dialog.Text);

                    var jpegs = Directory.GetFiles(files.Directory, "*.jpg").OrderBy(f => f).ToArray();
                    Assert.Equal(new[] { "page-page1.jpg", "page-page2.jpg" }, jpegs.Select(Path.GetFileName));
                    foreach (var file in jpegs)
                    {
                        var bytes = File.ReadAllBytes(file);
                        Assert.True(bytes.Length > 1000, file + " is too small");
                        Assert.Equal(new byte[] { 0xFF, 0xD8 }, bytes.Take(2));
                        Assert.Equal(new byte[] { 0xFF, 0xD9 }, bytes.Skip(bytes.Length - 2));
                        using (var bitmap = new Bitmap(file))
                        {
                            Assert.True(bitmap.Width > 300 && bitmap.Height > 300);
                            Assert.False(ImageAssert.IsUniform(bitmap, new Rectangle(Point.Empty, bitmap.Size), Color.White),
                                file + " is blank");
                        }
                    }
                }
            });
        }

        [Fact]
        public void Print_ThroughPrintDocumentToAFile_WritesAPdfWithEveryPage()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                using (var document = TestFiles.Open(files.PdfPath))
                using (var owner = new Panel())
                {
                    var output = files.PathFor("printed.pdf");
                    var settings = new PrinterSettings { PrintToFile = true, PrintFileName = output };

                    Assert.True(PlatformServices.Current.Print(owner, document, settings));

                    var bytes = File.ReadAllBytes(output);
                    Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));

                    // The printed file is a document of its own: open it again and look at the pages.
                    using (var printed = TestFiles.Open(output))
                    {
                        Assert.Equal(2, printed.PageCount);
                        using (var page = printed.Pages[1].GetBitmap(60))
                        {
                            Assert.False(ImageAssert.IsUniform(page, new Rectangle(Point.Empty, page.Size), Color.White),
                                "the printed first page is blank");
                        }
                    }
                }
            });
        }

        [Fact]
        public void ZoomRubberBand_IsShownWhileDraggingAndGoneAfterTheButtonIsReleased()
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
                        // The Zoom cursor status is fixed to Move in the library; select it to exercise the rubber band.
                        typeof(PageViewer).GetField("_pageViewerCursorStatus", NonPublic)
                            .SetValue(pageView, PageViewerCursorStatus.Zoom);
                        var down = typeof(PageViewer).GetMethod("OnMouseDown", NonPublic);
                        var move = typeof(PageViewer).GetMethod("OnMouseMove", NonPublic);
                        var up = typeof(PageViewer).GetMethod("OnMouseUp", NonPublic);
                        var centre = new Point(pageView.PageBounds.X + pageView.PageBounds.Width / 2,
                            pageView.PageBounds.Y + pageView.PageBounds.Height / 2);
                        var area = new Rectangle(centre.X - 60, centre.Y - 3, 120, 6);
                        using (var before = Ui.Capture(pageView))
                        {
                            down.Invoke(pageView, new object[] { new MouseEventArgs(MouseButtons.Left, 1, centre.X - 50, centre.Y, 0) });
                            move.Invoke(pageView, new object[] { new MouseEventArgs(MouseButtons.Left, 0, centre.X + 50, centre.Y, 0) });
                            Ui.Pump();
                            using (var during = Ui.Capture(pageView))
                            {
                                Assert.True(Changed(before, during, area) > 60,
                                    "the rubber band is not drawn over the page");
                            }

                            up.Invoke(pageView, new object[] { new MouseEventArgs(MouseButtons.Left, 1, centre.X + 50, centre.Y, 0) });
                            Ui.Pump();
                            using (var after = Ui.Capture(pageView))
                            {
                                Assert.Equal(0, Changed(before, after, area));
                            }
                        }
                    }
                    finally
                    {
                        form.Close();
                    }
                }
            });
        }

        private static int Changed(Bitmap a, Bitmap b, Rectangle area)
        {
            var count = 0;
            for (var y = area.Top; y < area.Bottom; y++)
            {
                for (var x = area.Left; x < area.Right; x++)
                {
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb())
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
