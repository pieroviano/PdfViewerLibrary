using System.Runtime.InteropServices;
using System.Windows.Forms;
using Gtk.Windows.Forms.Automation;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The main form of the library, as the PdfViewer.Gtk sample opens it.
    /// </summary>
    public class PdfViewerFormTests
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

                        BaselineStore.InProjectDirectory().Verify(form, "main-form-" + Os);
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
