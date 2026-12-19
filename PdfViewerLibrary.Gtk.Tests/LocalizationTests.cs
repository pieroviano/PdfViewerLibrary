using System;
using System.Globalization;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Resources;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The forms and controls are localised through satellite resources (it, es, fr, de, pt, and the neutral English, which is also the fallback of a culture without satellite). Switching
    /// <see cref="CultureInfo.CurrentUICulture" /> before a form is created must give its translated strings on the GTK
    /// layer too.
    /// </summary>
    public class LocalizationTests
    {
        private static void WithUiCulture(string name, Action action)
        {
            var saved = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo culture;
                try
                {
                    culture = new CultureInfo(name);
                }
                catch (CultureNotFoundException)
                {
                    // A host without ICU only knows the invariant culture unless creating any culture name is allowed.
                    throw new InvalidOperationException(
                        "Culture " + name + " cannot be created: set DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false without ICU.");
                }

                CultureInfo.CurrentUICulture = culture;
                action();
            }
            finally
            {
                CultureInfo.CurrentUICulture = saved;
            }
        }

        [Theory]
        [InlineData("it", "&Cerca primo", "Maiuscolo/minuscolo")]
        [InlineData("es", "&Buscar", "Coincidir Mayusculas")]
        [InlineData("en", "&Search first", "Match upper/lower case")]
        [InlineData("ja", "&Search first", "Match upper/lower case")]
        public void SearchDialog_ShowsTheStringsOfTheUiCulture(string culture, string search, string matchCase)
        {
            WithUiCulture(culture, () => Ui.Run(() =>
            {
                using (var dialog = new Search((s, e) => { }))
                {
                    Assert.Equal(search, Ui.Find<Button>(dialog, "btnSearch").Text);
                    Assert.Equal(matchCase, Ui.Find<CheckBox>(dialog, "chkMatchCase").Text);
                }
            }));
        }

        [Theory]
        [InlineData("it", "Esporta tutto", "Esportazione Jpeg")]
        [InlineData("es", "Imprimir todo", "Exportar a Jpeg")]
        [InlineData("en", "Export all", "Jpeg Export")]
        public void ExportJpgDialog_ShowsTheStringsOfTheUiCulture(string culture, string all, string title)
        {
            WithUiCulture(culture, () => Ui.Run(() =>
            {
                using (var files = new TestFiles())
                using (var document = TestFiles.Open(files.PdfPath))
                using (var dialog = new ExportJpg(document, files.PathFor("page.jpg")))
                {
                    Assert.Equal(all, Ui.Find<RadioButton>(dialog, "optPrintAll").Text);
                    Assert.Equal(title, dialog.Text);
                }
            }));
        }

        [Theory]
        [InlineData("it", "Informazioni")]
        [InlineData("es", "Acerca de")]
        [InlineData("en", "About")]
        public void AboutDialog_ShowsTheTitleOfTheUiCulture(string culture, string title)
        {
            WithUiCulture(culture, () => Ui.Run(() =>
            {
                using (var about = new About())
                {
                    Assert.Equal(title, about.Text);
                }
            }));
        }

        [Theory]
        [InlineData("it", "&Stampa")]
        [InlineData("es", "Im&primir")]
        [InlineData("en", "&Print")]
        public void ViewerControl_ShowsTheToolbarStringsOfTheUiCulture(string culture, string print)
        {
            WithUiCulture(culture, () => Ui.Run(() =>
            {
                using (var viewer = new PdfViewerControl())
                {
                    var strip = Ui.Find<ToolStrip>(viewer, "toolStrip1");
                    Assert.Equal(print, Ui.FindItem(strip, "tsbPrint").Text);
                }
            }));
        }

        [Theory]
        [InlineData("it", "Il processo di esportazione")]
        [InlineData("en", "The current export process")]
        public void MessageStrings_FollowTheUiCulture(string culture, string start)
        {
            WithUiCulture(culture, () =>
            {
                Assert.StartsWith(start, UIStrings.InformationCurrentExportCancelled);
            });
        }
    }
}
