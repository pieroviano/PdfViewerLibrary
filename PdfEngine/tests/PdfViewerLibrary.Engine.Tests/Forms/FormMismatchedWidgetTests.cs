// Original tests (Apache-2.0): a widget whose own type disagrees with the one of its field (damaged /FT) must not make
// SetValue, GetValue or ResetForm throw anything but their documented exceptions (found by the form fuzzer).
using System;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormMismatchedWidgetTests
    {
        private static PdfFile OpenMismatched(string fieldType, string kidType)
        {
            var b = new FormPdfBuilder();
            FormField g = b.RadioGroup("g", new[] { "A", "B" }, selected: "A");
            if (fieldType != "Btn") g.Dict.Set("FT", Name.Get(fieldType));
            g.Kids[1].With("FT", Name.Get(kidType));
            return PdfFile.Open(b.Build(), b.Password);
        }

        [Theory]
        [InlineData("Btn", "Tx")]
        [InlineData("Btn", "Ch")]
        [InlineData("Tx", "Btn")]
        [InlineData("Ch", "Btn")]
        public void ValueOperationsOnAFieldWithAMismatchedWidgetOnlyRaiseDocumentedErrors(string fieldType, string kidType)
        {
            PdfFile file = OpenMismatched(fieldType, kidType);
            AcroForm form = file.AcroForm;
            foreach (AcroFormField field in form.Fields)
            {
                foreach (object value in new object[] { "A", "B", "Off", "text" })
                {
                    try { form.SetValue(field, value); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                }
                form.GetValue(field);
                foreach (FieldWidget w in field.Widgets)
                {
                    if (w.Annotation == null) continue;
                    try { form.SetValue(w.Annotation, "B"); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                }
            }
            form.ResetForm();
            form.Save(file);
            form.Save(file, new FormSaveOptions { Flatten = true });
        }
        [Fact]
        public void AHugePageCountDoesNotMakeTheFormScansLoopForBillionsOfPages()
        {
            var b = new FormPdfBuilder();
            b.Text("t", value: "x");
            string text = System.Text.Encoding.GetEncoding(28591).GetString(b.Build());
            var count = new System.Text.RegularExpressions.Regex(@"/Count \d+");
            string patched = count.Replace(text, "/Count 99999999999", 1);
            Assert.NotEqual(text, patched);
            PdfFile file = PdfFile.Open(System.Text.Encoding.GetEncoding(28591).GetBytes(patched), b.Password);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.Empty(file.AcroForm.OrphanWidgets);
            file.AcroForm.SetValue("t", "changed");
            file.AcroForm.Save(file, new FormSaveOptions { Flatten = true });
            Assert.True(watch.ElapsedMilliseconds < 10000, "took " + watch.ElapsedMilliseconds + " ms");
        }
    }
}
