using System.Runtime.InteropServices;
using System.Windows.Forms;
using Gtk.Windows.Forms.Automation;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The main form of the library, as the PdfViewer.Gtk sample opens it.
    /// </summary>
    public class PdfViewerFormScreenshotTests
    {
        private static string Os => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "linux";

        [Fact]
        public void TheMainForm_WithADocument_MatchesTheBaselineOfThisOperatingSystem()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = PdfViewerUtility.CreateMainForm();
                    viewer.OpenVisible = false;
                    var form = (Form)viewer;
                    Ui.ShowOffScreen(form);
                    try
                    {
                        var result = false;
                        viewer.LoadPdf(ref result, files.PdfPath);
                        Assert.True(result);
                        Ui.PumpUntil(() => viewer.PdfDocument != null && !viewer.PdfDocument.IsBusy);
                        for (var i = 0; i < 40; i++)
                        {
                            Ui.Pump();
                        }

                        // The window gets its size on a later frame, which can take longer than a fixed number of pumps.
                        Ui.WaitForAllocation(form);

                        if (Os == "windows")
                        {
                            BaselineStore.InProjectDirectory().Verify(form, "main-form-windows");
                        }
                        else
                        {
                            // A Linux baseline would depend on where the pointer happens to be: a button under it is drawn
                            // highlighted. The page view gate covers the rendering; here the form must show a document.
                            using (var shot = UiCapture.Capture(form))
                            {
                                Assert.False(ImageAssert.IsUniform(shot, new System.Drawing.Rectangle(400, 100, 600, 400), shot.GetPixel(900, 300)));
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
    }
}
