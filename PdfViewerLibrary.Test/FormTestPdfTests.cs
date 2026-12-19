using System.Drawing;
using System.IO;
using System.Security;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The form fixtures of <see cref="TestPdfBuilder.BuildForm" /> and <see cref="EncryptedPdfBuilder.BuildForm" />
    /// open through the library and render their page; later form tests build on them.
    /// </summary>
    public class FormTestPdfTests
    {
        private static string Write(TestFiles files, byte[] data, string name)
        {
            var path = files.PathFor(name);
            File.WriteAllBytes(path, data);
            return path;
        }

        [Fact]
        public void BuildForm_Loads_AsOnePageDocument()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(Write(files, TestPdfBuilder.BuildForm(), "form.pdf")))
            {
                Assert.Equal(1, wrapper.PageCount);
                Assert.Contains("Form", wrapper.Pages[1].ExtractText(new Rectangle(0, 0, 2000, 2000)));
            }
        }

        [Fact]
        public void BuildForm_HasOneFieldOfEachKind()
        {
            var text = System.Text.Encoding.ASCII.GetString(TestPdfBuilder.BuildForm());
            foreach (var kind in new[] { "/FT /Tx", "/FT /Btn /T (check)", "/FT /Btn /Ff 65536", "/FT /Ch /Ff 131072", "/FT /Ch /T (list)", "/FT /Sig", "/Ff 49152" })
            {
                Assert.Contains(kind, text);
            }

            Assert.Contains("/V (" + TestPdfBuilder.FormTextValue + ")", text);
            Assert.Contains("/V /" + TestPdfBuilder.FormRadioOnState, text);
            Assert.Contains("/AcroForm 5 0 R", text);
        }

        [Fact]
        public void BuildFormEncrypted_NeedsThePasswordAndOpensWithIt()
        {
            using (var files = new TestFiles())
            {
                var path = Write(files, EncryptedPdfBuilder.BuildForm(), "form-encrypted.pdf");
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
                {
                    Assert.Throws<SecurityException>(() => wrapper.LoadPdf(path));
                }

                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
                {
                    wrapper.UserPassword = EncryptedPdfBuilder.UserPassword;
                    Assert.True(wrapper.LoadPdf(path));
                    Assert.Equal(1, wrapper.PageCount);
                    Assert.Contains("Form", wrapper.Pages[1].ExtractText(new Rectangle(0, 0, 2000, 2000)));
                }
            }
        }

        [Fact]
        public void BuildFormEncrypted_DoesNotStoreThePlainFieldValues()
        {
            var text = System.Text.Encoding.GetEncoding(28591).GetString(EncryptedPdfBuilder.BuildForm());
            Assert.DoesNotContain(TestPdfBuilder.FormTextValue, text);
            Assert.DoesNotContain("(" + TestPdfBuilder.FormTextField + ")", text);
            Assert.Contains("/Encrypt 22 0 R", text);
        }
    }
}
