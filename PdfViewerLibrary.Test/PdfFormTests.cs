using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Wrapping.Managed;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>Marks tests that need the engine's flatten support (parallel branch); skipped while the engine lacks it.</summary>
    public sealed class FlattenFactAttribute : FactAttribute
    {
        public FlattenFactAttribute()
        {
            if (!FlattenAvailable)
            {
                Skip = "Needs the engine FormSaveOptions (flatten) from the af/flatten branch; run after the merge.";
            }
        }

        public static bool FlattenAvailable => FormFlattenSeam.IsAvailable;
    }

    /// <summary>Marks tests that only apply while the engine lacks flatten support; skipped once it is merged.</summary>
    public sealed class NoFlattenFactAttribute : FactAttribute
    {
        public NoFlattenFactAttribute()
        {
            if (FlattenFactAttribute.FlattenAvailable)
            {
                Skip = "The engine supports flatten.";
            }
        }
    }

    /// <summary>The form API (<see cref="IPdfForm" />) of the managed wrapper over the form fixtures of <see cref="TestPdfBuilder" />.</summary>
    public class PdfFormTests : IDisposable
    {
        private const string PushHead = "/FT /Btn /Ff 65536 /T (push)";

        private readonly TestFiles _files = new TestFiles();
        private readonly List<IPdfWrapper> _open = new List<IPdfWrapper>();

        public void Dispose()
        {
            foreach (var wrapper in _open)
            {
                wrapper.Dispose();
            }

            _files.Dispose();
        }

        private IPdfWrapper Open(byte[] data, string name = "form.pdf", string password = null)
        {
            var path = _files.PathFor(name);
            File.WriteAllBytes(path, data);
            return OpenFile(path, password);
        }

        private IPdfWrapper OpenFile(string path, string password = null)
        {
            var wrapper = new PdfWrapperCreator().GetPdfWrapper();
            if (password != null)
            {
                wrapper.UserPassword = password;
            }

            Assert.True(wrapper.LoadPdf(path));
            _open.Add(wrapper);
            return wrapper;
        }

        private static IPdfForm FormOf(IPdfWrapper wrapper)
        {
            return ((IPdfFormDocument) wrapper).Form;
        }

        private IPdfForm Form(byte[] data = null)
        {
            return FormOf(Open(data ?? TestPdfBuilder.BuildForm()));
        }

        private static byte[] SaveToBytes(IPdfForm form, PdfFormSaveOptions options = null)
        {
            using (var stream = new MemoryStream())
            {
                form.Save(stream, options);
                return stream.ToArray();
            }
        }

        private static KeyValuePair<int, string[]> Replace(int objectNumber, string from, string to)
        {
            return new KeyValuePair<int, string[]>(objectNumber, new[] { from, to });
        }

        // The form fixture with a part of some objects replaced (object number n, the first occurrence).
        private static byte[] Fixture(params KeyValuePair<int, string[]>[] edits)
        {
            return TestPdfBuilder.BuildForm(objects =>
            {
                foreach (var edit in edits)
                {
                    var original = objects[edit.Key - 1];
                    Assert.Contains(edit.Value[0], original);
                    objects[edit.Key - 1] = original.Replace(edit.Value[0], edit.Value[1]);
                }
            });
        }

        // The fixture whose push button has the action given as the content of its action dictionary.
        private static byte[] FixtureWithAction(string action, params KeyValuePair<int, string[]>[] more)
        {
            var edits = new List<KeyValuePair<int, string[]>> { Replace(13, PushHead, PushHead + " /A << " + action + " >>") };
            edits.AddRange(more);
            return Fixture(edits.ToArray());
        }

        // ---- enumeration ----

        [Fact]
        public void Form_IsNeverNull_AndEmptyWithoutDocument()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                var form = FormOf(wrapper);
                Assert.NotNull(form);
                Assert.False(form.HasForm);
                Assert.False(form.IsModified);
                Assert.False(form.HasXfa);
                Assert.Empty(form.Fields);
                Assert.Null(form.GetField("text"));
                Assert.Empty(form.GetWidgets(1));
                form.Reset();
                Assert.Throws<InvalidOperationException>(() => SaveToBytes(form));
            }
        }

        [Fact]
        public void Wrapper_ImplementsFormDocument_AndKeepsTheSameFormObject()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            Assert.IsAssignableFrom<IPdfFormDocument>(wrapper);
            var form = FormOf(wrapper);
            Assert.Same(form, FormOf(wrapper));
            Assert.True(form.HasForm);
            Assert.True(wrapper.LoadPdf(_files.PdfPath));
            Assert.Same(form, FormOf(wrapper));
            Assert.False(form.HasForm);
        }

        [Fact]
        public void DocumentWithoutForm_HasEmptyForm()
        {
            var form = FormOf(OpenFile(_files.PdfPath));
            Assert.False(form.HasForm);
            Assert.False(form.IsModified);
            Assert.False(form.HasXfa);
            Assert.Empty(form.Fields);
            Assert.Null(form.GetField("text"));
            Assert.Empty(form.GetWidgets(1));
            Assert.Empty(form.GetWidgets(0));
            form.Reset();
            form.Reset(new[] { "a" }, true);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void DocumentWithoutForm_SavesTheOriginalBytes()
        {
            var original = File.ReadAllBytes(_files.PdfPath);
            var form = FormOf(OpenFile(_files.PdfPath));
            Assert.Equal(original, SaveToBytes(form));
        }

        [Fact]
        public void Fields_AreListedInDocumentOrderWithTheirKinds()
        {
            var form = Form();
            Assert.True(form.HasForm);
            Assert.False(form.HasXfa);
            Assert.Equal(
                new[] { "text", "check", "radio", "push", "combo", "list", "signature" },
                form.Fields.Select(f => f.FullName).ToArray());
            Assert.Equal(
                new[]
                {
                    PdfFormFieldKind.Text, PdfFormFieldKind.CheckBox, PdfFormFieldKind.RadioGroup, PdfFormFieldKind.PushButton,
                    PdfFormFieldKind.ComboBox, PdfFormFieldKind.ListBox, PdfFormFieldKind.Signature
                },
                form.Fields.Select(f => f.Kind).ToArray());
            Assert.All(form.Fields, f => Assert.Equal(f.FullName, f.PartialName));
            Assert.All(form.Fields, f => Assert.Equal(string.Empty, f.AlternateName));
        }

        [Fact]
        public void GetField_FindsByFullName_AndListsAreCopies()
        {
            var form = Form();
            Assert.Equal("combo", form.GetField("combo").FullName);
            Assert.Null(form.GetField("nope"));
            Assert.Null(form.GetField(null));
            Assert.Same(form.GetField("combo"), form.GetField("combo"));
            Assert.Equal(7, form.Fields.Count);
            form.Fields.Clear();
            Assert.Equal(7, form.Fields.Count);
        }

        [Fact]
        public void InitialValues_AreReadFromTheDocument()
        {
            var form = Form();
            Assert.Equal(TestPdfBuilder.FormTextValue, form.GetField("text").Value);
            Assert.Equal(new[] { TestPdfBuilder.FormTextValue }, form.GetField("text").Values.ToArray());
            Assert.Equal(TestPdfBuilder.FormCheckOnState, form.GetField("check").Value);
            Assert.True(form.GetField("check").Checked);
            Assert.Equal(TestPdfBuilder.FormRadioOnState, form.GetField("radio").Value);
            Assert.True(form.GetField("radio").Checked);
            Assert.Equal(TestPdfBuilder.FormComboValue, form.GetField("combo").Value);
            Assert.Equal(TestPdfBuilder.FormListValue, form.GetField("list").Value);
            Assert.Null(form.GetField("push").Value);
            Assert.Empty(form.GetField("push").Values);
            Assert.False(form.GetField("push").Checked);
            Assert.Null(form.GetField("signature").Value);
            Assert.False(form.GetField("text").Checked);
            Assert.Equal(string.Empty, form.GetField("text").DefaultValue);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void Flags_MaxLength_AndAlternateName_AreReported()
        {
            var form = Form(Fixture(
                Replace(8, "/FT /Tx", "/FT /Tx /Ff 12294 /MaxLen 12 /TU (Your text)"),
                Replace(15, "/FT /Ch", "/FT /Ch /Ff 2097152")));
            var text = form.GetField("text");
            Assert.Equal(PdfFormFieldFlags.Required | PdfFormFieldFlags.NoExport | PdfFormFieldFlags.Multiline | PdfFormFieldFlags.Password, text.Flags);
            Assert.False(text.IsReadOnly);
            Assert.Equal(12, text.MaxLength);
            Assert.Equal("Your text", text.AlternateName);
            Assert.Equal(PdfFormFieldFlags.MultiSelect, form.GetField("list").Flags);
            Assert.Equal(0, form.GetField("combo").MaxLength);
            Assert.Equal(PdfFormFieldFlags.NoToggleToOff, form.GetField("radio").Flags);
            Assert.Equal(PdfFormFieldFlags.None, form.GetField("check").Flags);
            Assert.Equal(PdfFormFieldFlags.None, form.GetField("combo").Flags);
        }

        [Fact]
        public void FlagValues_AreThePdfBits()
        {
            Assert.Equal(1, (int) PdfFormFieldFlags.ReadOnly);
            Assert.Equal(2, (int) PdfFormFieldFlags.Required);
            Assert.Equal(4, (int) PdfFormFieldFlags.NoExport);
            Assert.Equal(1 << 12, (int) PdfFormFieldFlags.Multiline);
            Assert.Equal(1 << 13, (int) PdfFormFieldFlags.Password);
            Assert.Equal(1 << 14, (int) PdfFormFieldFlags.NoToggleToOff);
            Assert.Equal(1 << 18, (int) PdfFormFieldFlags.Edit);
            Assert.Equal(1 << 19, (int) PdfFormFieldFlags.Sort);
            Assert.Equal(1 << 20, (int) PdfFormFieldFlags.FileSelect);
            Assert.Equal(1 << 21, (int) PdfFormFieldFlags.MultiSelect);
            Assert.Equal(1 << 22, (int) PdfFormFieldFlags.DoNotSpellCheck);
            Assert.Equal(1 << 23, (int) PdfFormFieldFlags.DoNotScroll);
            Assert.Equal(1 << 24, (int) PdfFormFieldFlags.Comb);
            Assert.Equal(1 << 25, (int) PdfFormFieldFlags.RichText);
            Assert.Equal(1 << 25, (int) PdfFormFieldFlags.RadiosInUnison);
            Assert.Equal(1 << 26, (int) PdfFormFieldFlags.CommitOnSelChange);
        }

        [Fact]
        public void ComboFlags_EditIsReported()
        {
            var form = Form(Fixture(Replace(14, "/Ff 131072", "/Ff 393216")));
            Assert.Equal(PdfFormFieldFlags.Edit, form.GetField("combo").Flags);
        }

        [Fact]
        public void Options_ComeWithExportValueAndDisplayText()
        {
            var form = Form();
            var combo = form.GetField("combo").Options;
            Assert.Equal(new[] { "one", "two", "three" }, combo.Select(o => o.ExportValue).ToArray());
            Assert.Equal(new[] { "one", "two", "three" }, combo.Select(o => o.DisplayText).ToArray());
            Assert.Equal(new[] { "red", "green", "blue" }, form.GetField("list").Options.Select(o => o.ExportValue).ToArray());
            Assert.Empty(form.GetField("text").Options);
            Assert.Empty(form.GetField("check").Options);

            var split = Form(Fixture(
                Replace(14, "/Opt [(one) (two) (three)]", "/Opt [[(a) (Alpha)] [(b) (Beta)]]"),
                Replace(14, "/V (two)", "/V (b)"))).GetField("combo");
            Assert.Equal(new[] { "a", "b" }, split.Options.Select(o => o.ExportValue).ToArray());
            Assert.Equal(new[] { "Alpha", "Beta" }, split.Options.Select(o => o.DisplayText).ToArray());
            Assert.Equal("Beta", split.Options[1].ToString());
            Assert.Equal("b", split.Value);
            split.Value = "a";
            Assert.Equal("a", split.Value);
        }

        [Fact]
        public void Widgets_HaveKindSpecificExportValuesPagesAndRectangles()
        {
            var form = Form();
            var text = form.GetField("text").Widgets.Single();
            Assert.Same(form.GetField("text"), text.Field);
            Assert.Equal(1, text.Page);
            Assert.Equal(new RectangleF(72, 680, 200, 24), text.Rectangle);
            Assert.Null(text.ExportValue);
            Assert.False(text.IsHidden);

            Assert.Equal(new RectangleF(72, 640, 20, 20), form.GetField("check").Widgets.Single().Rectangle);
            Assert.Equal("Yes", form.GetField("check").Widgets.Single().ExportValue);

            var radios = form.GetField("radio").Widgets;
            Assert.Equal(new[] { "First", "Second" }, radios.Select(w => w.ExportValue).ToArray());
            Assert.Equal(new RectangleF(112, 600, 20, 20), radios[1].Rectangle);
            Assert.Null(form.GetField("push").Widgets.Single().ExportValue);
            Assert.Equal(new RectangleF(72, 380, 200, 40), form.GetField("signature").Widgets.Single().Rectangle);
        }

        [Fact]
        public void Widget_IsHidden_ForHiddenAndNoViewFlags()
        {
            var form = Form(Fixture(Replace(8, "/F 4", "/F 6"), Replace(9, "/F 4", "/F 36")));
            Assert.True(form.GetField("text").Widgets.Single().IsHidden);
            Assert.True(form.GetField("check").Widgets.Single().IsHidden);
            Assert.False(form.GetField("combo").Widgets.Single().IsHidden);
        }

        [Fact]
        public void GetWidgets_ListsThePageWidgetsInAnnotationOrder()
        {
            var form = Form();
            var widgets = form.GetWidgets(1);
            Assert.Equal(
                new[] { "text", "check", "radio", "radio", "push", "combo", "list", "signature" },
                widgets.Select(w => w.Field.FullName).ToArray());
            Assert.All(widgets, w => Assert.Equal(1, w.Page));
            Assert.Equal("First", widgets[2].ExportValue);
            Assert.Equal("Second", widgets[3].ExportValue);
            Assert.Empty(form.GetWidgets(0));
            Assert.Empty(form.GetWidgets(2));
            Assert.Empty(form.GetWidgets(-3));
        }

        [Fact]
        public void GetWidgets_FollowsTheAnnotsOrderOfThePage()
        {
            var data = Fixture(Replace(3, "/Annots [8 0 R 9 0 R 11 0 R 12 0 R 13 0 R 14 0 R 15 0 R 16 0 R]", "/Annots [16 0 R 15 0 R 14 0 R 13 0 R 12 0 R 11 0 R 9 0 R 8 0 R]"));
            Assert.Equal(
                new[] { "signature", "list", "combo", "push", "radio", "radio", "check", "text" },
                Form(data).GetWidgets(1).Select(w => w.Field.FullName).ToArray());
        }

        [Fact]
        public void GetWidgets_ReturnsTheSameObjectsAsTheFieldWidgets()
        {
            var form = Form();
            var viaPage = form.GetWidgets(1).First(w => w.Field.FullName == "radio" && w.ExportValue == "Second");
            Assert.Same(viaPage, form.GetField("radio").Widgets[1]);
        }

        // ---- values ----

        [Fact]
        public void SetValue_Text_ChangesTheValueAndRaisesFieldChanged()
        {
            var form = Form();
            var events = new List<PdfFormFieldChangedArgs>();
            form.FieldChanged += (s, e) => events.Add(e);
            var text = form.GetField("text");
            text.Value = "Changed";
            Assert.Equal("Changed", text.Value);
            Assert.True(form.IsModified);
            var change = Assert.Single(events);
            Assert.Same(text, change.Field);
            Assert.Equal(TestPdfBuilder.FormTextValue, change.OldValue);
            Assert.Equal("Changed", change.NewValue);
            Assert.Equal(new[] { "Changed" }, change.NewValues.ToArray());
        }

        [Fact]
        public void SetValue_SameValue_RaisesNoEventAndIsNotAModification()
        {
            var form = Form();
            var count = 0;
            form.FieldChanged += (s, e) => count++;
            form.GetField("text").Value = TestPdfBuilder.FormTextValue;
            Assert.Equal(0, count);
            Assert.False(form.IsModified);
            form.GetField("text").Value = "x";
            form.GetField("text").Value = TestPdfBuilder.FormTextValue;
            Assert.Equal(2, count);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void SetValue_Text_AcceptsEmptyAndTheMaxLengthBoundary()
        {
            var form = Form(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /MaxLen 5")));
            var text = form.GetField("text");
            text.Value = "12345";
            Assert.Equal("12345", text.Value);
            Assert.Throws<ArgumentException>(() => text.Value = "123456");
            Assert.Equal("12345", text.Value);
            text.Value = string.Empty;
            Assert.Equal(string.Empty, text.Value);
            Assert.Empty(text.Values);
        }

        [Fact]
        public void SetValue_Combo_AcceptsOptionsOnly()
        {
            var form = Form();
            var combo = form.GetField("combo");
            combo.Value = "three";
            Assert.Equal("three", combo.Value);
            Assert.Throws<ArgumentException>(() => combo.Value = "nine");
            Assert.Equal("three", combo.Value);
            combo.Value = string.Empty;
            Assert.Equal(string.Empty, combo.Value);
            Assert.Throws<ArgumentException>(() => combo.Value = null);
        }

        [Fact]
        public void SetValue_EditableCombo_AcceptsAnyText()
        {
            var form = Form(Fixture(Replace(14, "/Ff 131072", "/Ff 393216")));
            form.GetField("combo").Value = "free text";
            Assert.Equal("free text", form.GetField("combo").Value);
        }

        [Fact]
        public void SetValue_List_SingleSelection()
        {
            var form = Form();
            var list = form.GetField("list");
            list.Value = "blue";
            Assert.Equal("blue", list.Value);
            Assert.Equal(new[] { "blue" }, list.Values.ToArray());
            Assert.Throws<ArgumentException>(() => list.Value = "purple");
            Assert.Throws<ArgumentException>(() => list.Values = new[] { "red", "blue" });
            list.Values = new string[0];
            Assert.Equal(string.Empty, list.Value);
            Assert.Empty(list.Values);
        }

        [Fact]
        public void SetValue_List_MultiSelect()
        {
            var form = Form(Fixture(Replace(15, "/FT /Ch", "/FT /Ch /Ff 2097152"), Replace(15, "/V (green)", "/V [(green) (blue)]")));
            var events = new List<PdfFormFieldChangedArgs>();
            form.FieldChanged += (s, e) => events.Add(e);
            var list = form.GetField("list");
            Assert.Equal(new[] { "green", "blue" }, list.Values.ToArray());
            Assert.Equal("green", list.Value);

            list.Values = new[] { "red", "blue" };
            Assert.Equal(new[] { "red", "blue" }, list.Values.ToArray());
            Assert.Equal("red", list.Value);
            var change = Assert.Single(events);
            Assert.Equal(new[] { "green", "blue" }, change.OldValues.ToArray());
            Assert.Equal(new[] { "red", "blue" }, change.NewValues.ToArray());
            Assert.Equal("green", change.OldValue);
            Assert.Equal("red", change.NewValue);

            Assert.Throws<ArgumentException>(() => list.Values = new[] { "red", "purple" });
            list.Value = "green";
            Assert.Equal(new[] { "green" }, list.Values.ToArray());
            list.Values = new string[0];
            Assert.Empty(list.Values);
            Assert.Throws<ArgumentNullException>(() => list.Values = null);
        }

        [Fact]
        public void SetValue_CheckBox_ByValueAndByChecked()
        {
            var form = Form();
            var check = form.GetField("check");
            check.Checked = false;
            Assert.False(check.Checked);
            Assert.Equal("Off", check.Value);
            Assert.True(form.IsModified);
            check.Checked = true;
            Assert.Equal("Yes", check.Value);
            Assert.True(check.Checked);
            Assert.False(form.IsModified);
            check.Value = "Off";
            Assert.False(check.Checked);
            Assert.Throws<ArgumentException>(() => check.Value = "Maybe");
            Assert.Equal("Off", check.Value);
            check.Value = "Yes";
            Assert.True(check.Checked);
        }

        [Fact]
        public void SetValue_RadioGroup_SelectsOneButton()
        {
            var form = Form();
            var radio = form.GetField("radio");
            radio.Value = "First";
            Assert.Equal("First", radio.Value);
            Assert.True(radio.Checked);
            Assert.Throws<ArgumentException>(() => radio.Value = "Third");
            Assert.Equal("First", radio.Value);
            radio.Value = "Second";
            Assert.Equal("Second", radio.Value);
            radio.Checked = false;
            Assert.Equal("Off", radio.Value);
            Assert.False(radio.Checked);
            radio.Checked = true;
            Assert.Equal("First", radio.Value);
        }

        [Fact]
        public void SetValue_WrongTypeOfValue_IsAnArgumentException()
        {
            var form = Form();
            Assert.Throws<ArgumentException>(() => form.GetField("text").Checked = true);
            Assert.Throws<ArgumentException>(() => form.GetField("text").Value = null);
            Assert.Throws<ArgumentException>(() => form.GetField("text").Values = new[] { "a", "b" });
            Assert.Throws<ArgumentException>(() => form.GetField("combo").Checked = true);
            Assert.Throws<ArgumentException>(() => form.GetField("push").Checked = true);
            Assert.Throws<ArgumentException>(() => form.GetField("signature").Checked = true);
            Assert.Throws<ArgumentException>(() => form.GetField("check").Value = null);
            Assert.Equal(TestPdfBuilder.FormTextValue, form.GetField("text").Value);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void SetValue_PushButtonAndSignature_AreInvalidOperations()
        {
            var form = Form();
            Assert.Throws<InvalidOperationException>(() => form.GetField("push").Value = "x");
            Assert.Throws<InvalidOperationException>(() => form.GetField("signature").Value = "x");
            Assert.False(form.GetField("signature").IsSigned);
            Assert.False(form.GetField("text").IsSigned);
        }

        [Fact]
        public void SetValue_ReadOnlyField_IsAnInvalidOperation()
        {
            var form = Form(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 1")));
            var text = form.GetField("text");
            Assert.True(text.IsReadOnly);
            Assert.Equal(PdfFormFieldFlags.ReadOnly, text.Flags);
            Assert.Throws<InvalidOperationException>(() => text.Value = "x");
            Assert.Throws<InvalidOperationException>(() => text.Values = new[] { "x" });
            Assert.Equal(TestPdfBuilder.FormTextValue, text.Value);
            Assert.False(form.GetField("combo").IsReadOnly);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void SetValue_RaisesNoEventWhenItThrows()
        {
            var form = Form();
            var count = 0;
            form.FieldChanged += (s, e) => count++;
            Assert.Throws<ArgumentException>(() => form.GetField("combo").Value = "nine");
            Assert.Equal(0, count);
        }

        [Fact]
        public void Field_AfterAnotherDocumentIsLoaded_IsInvalid()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            var field = FormOf(wrapper).GetField("text");
            Assert.True(wrapper.LoadPdf(_files.PdfPath));
            Assert.Throws<InvalidOperationException>(() => field.Value);
            Assert.Throws<InvalidOperationException>(() => field.Value = "x");
            Assert.Throws<InvalidOperationException>(() => field.Widgets);
        }

        // ---- reset ----

        private static void ChangeAll(IPdfForm form)
        {
            form.GetField("text").Value = "T";
            form.GetField("combo").Value = "one";
            form.GetField("list").Value = "red";
            form.GetField("check").Checked = false;
        }

        [Fact]
        public void Reset_ReturnsEveryFieldToItsDefault()
        {
            var form = Form();
            ChangeAll(form);
            var changed = new List<string>();
            form.FieldChanged += (s, e) => changed.Add(e.Field.FullName);
            form.Reset();
            Assert.Equal(new[] { "combo", "list", "radio", "text" }, changed.OrderBy(x => x, StringComparer.Ordinal).ToArray());
            Assert.Equal(string.Empty, form.GetField("text").Value);
            Assert.Equal("Off", form.GetField("check").Value);
            Assert.Equal(string.Empty, form.GetField("combo").Value);
            Assert.Equal(string.Empty, form.GetField("list").Value);
            Assert.Equal("Off", form.GetField("radio").Value);
        }

        [Fact]
        public void Reset_DefaultValueIsUsedWhenThereIsOne()
        {
            var form = Form(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /DV (default)")));
            Assert.Equal("default", form.GetField("text").DefaultValue);
            form.Reset();
            Assert.Equal("default", form.GetField("text").Value);
        }

        [Fact]
        public void Reset_SelectedFields_OnlyThose()
        {
            var form = Form();
            ChangeAll(form);
            form.Reset(new[] { "text", "unknown" }, false);
            Assert.Equal(string.Empty, form.GetField("text").Value);
            Assert.Equal("one", form.GetField("combo").Value);
            Assert.Equal("red", form.GetField("list").Value);
            Assert.Equal("Off", form.GetField("check").Value);
        }

        [Fact]
        public void Reset_Exclude_ResetsTheOthers()
        {
            var form = Form();
            ChangeAll(form);
            form.Reset(new[] { "text" }, true);
            Assert.Equal("T", form.GetField("text").Value);
            Assert.Equal(string.Empty, form.GetField("combo").Value);
            Assert.Equal(string.Empty, form.GetField("list").Value);
            Assert.Equal("Off", form.GetField("radio").Value);
        }

        [Fact]
        public void Reset_NullNames_IsRejected_AndReadOnlyFieldsAreKept()
        {
            var form = Form(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 1")));
            Assert.Throws<ArgumentNullException>(() => form.Reset(null, false));
            form.Reset();
            Assert.Equal(TestPdfBuilder.FormTextValue, form.GetField("text").Value);
            Assert.Equal("Off", form.GetField("radio").Value);
        }

        [Fact]
        public void IsModified_TracksChangesAndReset()
        {
            var form = Form();
            Assert.False(form.IsModified);
            form.GetField("text").Value = "x";
            Assert.True(form.IsModified);
            form.Reset();
            Assert.True(form.IsModified);
            form.GetField("text").Value = TestPdfBuilder.FormTextValue;
            form.GetField("check").Checked = true;
            form.GetField("radio").Value = "Second";
            form.GetField("combo").Value = "two";
            form.GetField("list").Value = "green";
            Assert.False(form.IsModified);
        }

        // ---- saving ----

        [Fact]
        public void Save_ToStream_AppendsAnIncrementalUpdate_AndKeepsTheOriginalBytes()
        {
            var original = TestPdfBuilder.BuildForm();
            var form = Form(original);
            form.GetField("text").Value = "Saved text";
            form.GetField("combo").Value = "three";
            form.GetField("check").Checked = false;
            form.GetField("radio").Value = "First";
            form.GetField("list").Value = "blue";
            var saved = SaveToBytes(form);
            Assert.True(saved.Length > original.Length);
            Assert.Equal(original, saved.Take(original.Length).ToArray());
            Assert.False(form.IsModified);

            var reopened = FormOf(Open(saved, "saved.pdf"));
            Assert.Equal("Saved text", reopened.GetField("text").Value);
            Assert.Equal("three", reopened.GetField("combo").Value);
            Assert.Equal("Off", reopened.GetField("check").Value);
            Assert.Equal("First", reopened.GetField("radio").Value);
            Assert.Equal("blue", reopened.GetField("list").Value);
        }

        [Fact]
        public void Save_WithoutChanges_WritesTheOriginalBytes_AndNullOptionsAreTheDefaults()
        {
            var original = TestPdfBuilder.BuildForm();
            var form = Form(original);
            Assert.Equal(original, SaveToBytes(form, null));
            Assert.Equal(original, SaveToBytes(form, new PdfFormSaveOptions()));
            Assert.Equal(TestPdfBuilder.FormTextValue, form.GetField("text").Value);
        }

        [Fact]
        public void Save_Stream_IsNotClosed_AndNullStreamIsRejected()
        {
            var form = Form();
            Assert.Throws<ArgumentNullException>(() => form.Save((Stream) null, null));
            using (var stream = new MemoryStream())
            {
                form.Save(stream, null);
                Assert.True(stream.CanWrite);
                Assert.True(stream.Length > 0);
            }
        }

        [Fact]
        public void Save_ToAnotherFile_LeavesTheLoadedFileAlone()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            var form = FormOf(wrapper);
            var before = File.ReadAllBytes(_files.PathFor("form.pdf"));
            form.GetField("text").Value = "Elsewhere";
            var target = _files.PathFor("other.pdf");
            form.Save(target, null);
            Assert.Equal(before, File.ReadAllBytes(_files.PathFor("form.pdf")));
            Assert.Equal("Elsewhere", FormOf(OpenFile(target)).GetField("text").Value);
            Assert.Empty(Directory.GetFiles(_files.Directory, "*.tmp"));
        }

        [Fact]
        public void Save_OverTheLoadedFile_ReloadsAndSubsequentEditsBuildOnTheNewRevision()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            var form = FormOf(wrapper);
            var path = _files.PathFor("form.pdf");
            var field = form.GetField("text");
            wrapper.Zoom = 100;
            field.Value = "First save";
            form.Save(path, null);
            var firstLength = new FileInfo(path).Length;
            Assert.False(form.IsModified);
            Assert.Equal(1, wrapper.CurrentPage);
            Assert.Equal(100, wrapper.Zoom);
            Assert.Equal(1, wrapper.PageCount);
            Assert.Same(form, FormOf(wrapper));

            // The field object handed out before the save still works, on the reloaded document.
            Assert.Equal("First save", field.Value);
            field.Value = "Second save";
            form.GetField("combo").Value = "one";
            Assert.True(form.IsModified);
            form.Save(path, null);
            Assert.True(new FileInfo(path).Length > firstLength);

            var reopened = FormOf(OpenFile(path));
            Assert.Equal("Second save", reopened.GetField("text").Value);
            Assert.Equal("one", reopened.GetField("combo").Value);
            Assert.Equal("Second save", form.GetField("text").Value);
            Assert.Empty(Directory.GetFiles(_files.Directory, "*.tmp"));
        }

        [Fact]
        public void Save_OverTheLoadedFile_KeepsTheCurrentPage()
        {
            var data = TestPdfBuilder.BuildForm(objects =>
            {
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>");
                objects[1] = "<< /Type /Pages /Kids [3 0 R " + objects.Count + " 0 R] /Count 2 >>";
            });
            var wrapper = Open(data);
            Assert.Equal(2, wrapper.PageCount);
            wrapper.CurrentPage = 2;
            var form = FormOf(wrapper);
            form.GetField("text").Value = "Saved on page two";
            form.Save(_files.PathFor("form.pdf"), null);
            Assert.Equal(2, wrapper.PageCount);
            Assert.Equal(2, wrapper.CurrentPage);
            Assert.True(wrapper.RenderPage(IntPtr.Zero));
            Assert.Equal(2, ((PdfWrapper) wrapper).RenderedPageNumber);
            Assert.Equal("Saved on page two", form.GetField("text").Value);
        }

        [Fact]
        public void Save_Twice_ToStreams_AppendsTwoRevisions()
        {
            var original = TestPdfBuilder.BuildForm();
            var form = Form(original);
            form.GetField("text").Value = "r1";
            var first = SaveToBytes(form);
            form.GetField("text").Value = "r2";
            var second = SaveToBytes(form);
            Assert.Equal(first, second.Take(first.Length).ToArray());
            Assert.Equal(original, second.Take(original.Length).ToArray());
            Assert.Equal("r2", FormOf(Open(second, "r2.pdf")).GetField("text").Value);
            Assert.Equal("r1", FormOf(Open(first, "r1.pdf")).GetField("text").Value);
        }

        [Fact]
        public void Save_EventsAndWidgetsSurviveTheReload()
        {
            var form = Form();
            var events = 0;
            form.FieldChanged += (s, e) => events++;
            var widget = form.GetField("radio").Widgets[1];
            form.GetField("text").Value = "a";
            SaveToBytes(form);
            Assert.Equal(1, events);
            form.GetField("text").Value = "b";
            Assert.Equal(2, events);
            Assert.Equal("Second", widget.ExportValue);
            Assert.Equal(1, widget.Page);
            Assert.Equal(new RectangleF(112, 600, 20, 20), widget.Rectangle);
        }

        [Fact]
        public void Save_ToAnUnwritableTarget_FailsAndKeepsTheFormModified()
        {
            var form = Form();
            form.GetField("text").Value = "x";
            Assert.ThrowsAny<IOException>(() => form.Save(Path.Combine(_files.Directory, "missing-folder", "x.pdf"), null));
            Assert.Throws<ArgumentException>(() => form.Save((string) null, null));
            Assert.True(form.IsModified);
            Assert.Equal("x", form.GetField("text").Value);
        }

        [Fact]
        public void Save_Encrypted_StaysEncrypted_AndNeedsThePasswordToReopen()
        {
            var encrypted = EncryptedPdfBuilder.BuildForm();
            var wrapper = Open(encrypted, "enc.pdf", EncryptedPdfBuilder.UserPassword);
            var form = FormOf(wrapper);
            Assert.True(form.HasForm);
            Assert.Equal(TestPdfBuilder.FormTextValue, form.GetField("text").Value);
            form.GetField("text").Value = "Secret edit";
            form.GetField("combo").Value = "three";
            var saved = SaveToBytes(form);
            Assert.Equal(encrypted, saved.Take(encrypted.Length).ToArray());
            var latin1 = Encoding.GetEncoding(28591).GetString(saved);
            Assert.DoesNotContain("Secret edit", latin1);
            Assert.Contains("/Encrypt", latin1);

            var path = _files.PathFor("enc-saved.pdf");
            File.WriteAllBytes(path, saved);
            using (var plain = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.Throws<SecurityException>(() => plain.LoadPdf(path));
            }

            var reopened = FormOf(OpenFile(path, EncryptedPdfBuilder.UserPassword));
            Assert.Equal("Secret edit", reopened.GetField("text").Value);
            Assert.Equal("three", reopened.GetField("combo").Value);
        }

        [Fact]
        public void Save_Encrypted_OverTheLoadedFile_KeepsWorking()
        {
            var path = _files.PathFor("enc.pdf");
            var wrapper = Open(EncryptedPdfBuilder.BuildForm(), "enc.pdf", EncryptedPdfBuilder.UserPassword);
            var form = FormOf(wrapper);
            form.GetField("text").Value = "one";
            form.Save(path, null);
            form.GetField("text").Value = "two";
            form.Save(path, null);
            Assert.Equal("two", FormOf(OpenFile(path, EncryptedPdfBuilder.UserPassword)).GetField("text").Value);
            Assert.Equal("two", form.GetField("text").Value);
        }

        // Needs the engine flatten support of the af/flatten branch: skipped until both branches are merged.
        [FlattenFact]
        [Trait("Needs", "EngineFlatten")]
        public void Save_Flatten_RemovesTheFormAndKeepsTheLook()
        {
            var form = Form();
            form.GetField("text").Value = "Flattened text";
            var saved = SaveToBytes(form, new PdfFormSaveOptions { Flatten = true, IncludeSignatures = true });
            var flat = Open(saved, "flat.pdf");
            Assert.False(FormOf(flat).HasForm);
            Assert.Contains("Flattened text", flat.Pages[1].ExtractText(new Rectangle(0, 0, 2000, 2000)));
        }

        // Needs the engine flatten support of the af/flatten branch: skipped until both branches are merged.
        [FlattenFact]
        [Trait("Needs", "EngineFlatten")]
        public void Save_Flatten_KeepsSignatureFieldsUnlessAsked()
        {
            var keep = FormOf(Open(SaveToBytes(Form(), new PdfFormSaveOptions { Flatten = true }), "keep.pdf"));
            Assert.Equal(new[] { "signature" }, keep.Fields.Select(f => f.FullName).ToArray());
            var all = FormOf(Open(SaveToBytes(Form(), new PdfFormSaveOptions { Flatten = true, IncludeSignatures = true }), "all.pdf"));
            Assert.False(all.HasForm);
        }

        [Fact]
        public void SaveOptions_DefaultToNoFlatten()
        {
            var options = new PdfFormSaveOptions();
            Assert.False(options.Flatten);
            Assert.False(options.IncludeSignatures);
        }

        [NoFlattenFact]
        public void Save_Flatten_WithoutEngineSupport_ThrowsNotSupported_AndKeepsTheChanges()
        {
            var form = Form();
            form.GetField("text").Value = "kept";
            Assert.Throws<NotSupportedException>(() => SaveToBytes(form, new PdfFormSaveOptions { Flatten = true }));
            Assert.True(form.IsModified);
            Assert.Equal("kept", form.GetField("text").Value);
        }

        // ---- rendering ----

        private static int DarkPixelsOfTextField(IPdfWrapper wrapper)
        {
            using (var bitmap = wrapper.Pages[1].GetBitmap(72))
            {
                return ImageAssert.CountDarkPixels(bitmap, new Rectangle(72, 88, 200, 24));
            }
        }

        [Fact]
        public void Render_ShowsTheChangedValue()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            Assert.True(DarkPixelsOfTextField(wrapper) > 0);
            FormOf(wrapper).GetField("text").Value = string.Empty;
            Assert.Equal(0, DarkPixelsOfTextField(wrapper));
            FormOf(wrapper).GetField("text").Value = "Hello form";
            Assert.True(DarkPixelsOfTextField(wrapper) > 0);
        }

        [Fact]
        public void Render_AfterSave_ShowsTheSavedValue()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            var form = FormOf(wrapper);
            form.GetField("text").Value = string.Empty;
            form.Save(_files.PathFor("form.pdf"), null);
            Assert.Equal(0, DarkPixelsOfTextField(wrapper));
        }

        [Fact]
        public void ChangingAValue_InvalidatesTheRenderedPage()
        {
            var wrapper = (PdfWrapper) Open(TestPdfBuilder.BuildForm());
            Assert.True(wrapper.RenderPage(IntPtr.Zero));
            Assert.Equal(1, wrapper.RenderedPageNumber);
            wrapper.Form.GetField("text").Value = "other";
            Assert.Equal(0, wrapper.RenderedPageNumber);
            Assert.True(wrapper.RenderPage(IntPtr.Zero));
            Assert.Equal(1, wrapper.RenderedPageNumber);
            wrapper.Form.GetField("text").Value = "other";
            Assert.Equal(1, wrapper.RenderedPageNumber);
        }

        [Fact]
        public void Reset_InvalidatesTheRenderedPage()
        {
            var wrapper = (PdfWrapper) Open(TestPdfBuilder.BuildForm());
            Assert.True(wrapper.RenderPage(IntPtr.Zero));
            wrapper.Form.Reset();
            Assert.Equal(0, wrapper.RenderedPageNumber);
        }

        private static Bitmap WaitForThumbnail(IPdfPage page, Size size)
        {
            using (var done = new ManualResetEvent(false))
            {
                EventHandler<RenderNotifyFinishedArgs> handler = (s, e) => done.Set();
                page.RenderThumbnailFinished += handler;
                try
                {
                    page.LoadThumbnail(size.Width, size.Height);
                    Assert.True(done.WaitOne(TimeSpan.FromSeconds(30)), "The thumbnail was not rendered.");
                    return page.LoadThumbnail(size.Width, size.Height);
                }
                finally
                {
                    page.RenderThumbnailFinished -= handler;
                }
            }
        }

        [Fact]
        public void ChangingAValue_InvalidatesTheThumbnails()
        {
            var wrapper = Open(TestPdfBuilder.BuildForm());
            var page = wrapper.Pages[1];
            var size = new Size(306, 396);
            var first = WaitForThumbnail(page, size);
            var area = new Rectangle(36, 44, 100, 12);
            Assert.True(ImageAssert.CountDarkPixels(first, area) > 0);
            Assert.Same(first, page.LoadThumbnail(size.Width, size.Height));

            FormOf(wrapper).GetField("text").Value = string.Empty;
            var second = WaitForThumbnail(page, size);
            Assert.NotSame(first, second);
            Assert.Equal(0, ImageAssert.CountDarkPixels(second, area));
        }

        // ---- actions ----

        [Fact]
        public void ActivateWidget_ResetFormAction_ResetsTheFields()
        {
            var form = Form(FixtureWithAction("/S /ResetForm"));
            form.GetField("text").Value = "typed";
            form.GetField("combo").Value = "one";
            var changed = new List<string>();
            form.FieldChanged += (s, e) => changed.Add(e.Field.FullName);
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.Equal(string.Empty, form.GetField("text").Value);
            Assert.Equal(string.Empty, form.GetField("combo").Value);
            Assert.Equal(string.Empty, form.GetField("list").Value);
            Assert.Contains("text", changed);
            Assert.Contains("combo", changed);
        }

        [Fact]
        public void ActivateWidget_ResetFormAction_WithFieldsAndExclude()
        {
            var only = Form(FixtureWithAction("/S /ResetForm /Fields [(text)]"));
            only.GetField("text").Value = "typed";
            only.GetField("combo").Value = "one";
            Assert.True(only.ActivateWidget(only.GetField("push").Widgets.Single()));
            Assert.Equal(string.Empty, only.GetField("text").Value);
            Assert.Equal("one", only.GetField("combo").Value);

            var except = Form(FixtureWithAction("/S /ResetForm /Fields [(text)] /Flags 1"));
            except.GetField("text").Value = "typed";
            except.GetField("combo").Value = "one";
            Assert.True(except.ActivateWidget(except.GetField("push").Widgets.Single()));
            Assert.Equal("typed", except.GetField("text").Value);
            Assert.Equal(string.Empty, except.GetField("combo").Value);
        }

        [Fact]
        public void ActivateWidget_ResetFormAction_FieldsGivenAsReferences()
        {
            var form = Form(FixtureWithAction("/S /ResetForm /Fields [14 0 R]"));
            form.GetField("text").Value = "typed";
            form.GetField("combo").Value = "one";
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.Equal("typed", form.GetField("text").Value);
            Assert.Equal(string.Empty, form.GetField("combo").Value);
        }

        [Fact]
        public void ActivateWidget_SubmitFormAction_RaisesSubmitRequestedWithTheValues()
        {
            var form = Form(FixtureWithAction("/S /SubmitForm /F (http://example.test/submit) /Fields [(text) (check) (combo)] /Flags 4"));
            var requests = new List<PdfFormSubmitArgs>();
            form.SubmitRequested += (s, e) => requests.Add(e);
            form.GetField("combo").Value = "three";
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            var request = Assert.Single(requests);
            Assert.Equal("http://example.test/submit", request.Url);
            Assert.Equal(4, request.Flags);
            Assert.False(request.UseGetMethod);
            Assert.False(request.AsXfdf);
            Assert.False(request.AsPdf);
            Assert.Equal(3, request.Fields.Count);
            Assert.Equal(TestPdfBuilder.FormTextValue, request.Fields["text"]);
            Assert.Equal("Yes", request.Fields["check"]);
            Assert.Equal("three", request.Fields["combo"]);
            Assert.Equal(new[] { "three" }, request.FieldValues["combo"].ToArray());
        }

        [Fact]
        public void ActivateWidget_SubmitFormAction_WithoutFieldsSendsAllValueFields()
        {
            var form = Form(FixtureWithAction("/S /SubmitForm /F (http://example.test/all) /Flags 8"));
            PdfFormSubmitArgs request = null;
            form.SubmitRequested += (s, e) => request = e;
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.True(request.UseGetMethod);
            Assert.Equal(
                new[] { "check", "combo", "list", "radio", "text" },
                request.Fields.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.Equal("Second", request.Fields["radio"]);
            Assert.Equal("green", request.Fields["list"]);
        }

        [Fact]
        public void ActivateWidget_SubmitFormAction_ExcludeNoExportAndNoValueFields()
        {
            PdfFormSubmitArgs request = null;
            var exclude = Form(FixtureWithAction("/S /SubmitForm /F (http://x/) /Fields [(text) (list)] /Flags 1"));
            exclude.SubmitRequested += (s, e) => request = e;
            exclude.ActivateWidget(exclude.GetField("push").Widgets.Single());
            Assert.Equal(new[] { "check", "combo", "radio" }, request.Fields.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

            var noExport = Form(FixtureWithAction("/S /SubmitForm /F (http://x/)", Replace(8, "/FT /Tx", "/FT /Tx /Ff 4")));
            noExport.SubmitRequested += (s, e) => request = e;
            noExport.ActivateWidget(noExport.GetField("push").Widgets.Single());
            Assert.False(request.Fields.ContainsKey("text"));

            var emptyText = Replace(8, "/V (" + TestPdfBuilder.FormTextValue + ")", "/V ()");
            var without = Form(FixtureWithAction("/S /SubmitForm /F (http://x/)", emptyText));
            without.SubmitRequested += (s, e) => request = e;
            without.ActivateWidget(without.GetField("push").Widgets.Single());
            Assert.False(request.Fields.ContainsKey("text"));
            var with = Form(FixtureWithAction("/S /SubmitForm /F (http://x/) /Flags 2", emptyText));
            with.SubmitRequested += (s, e) => request = e;
            with.ActivateWidget(with.GetField("push").Widgets.Single());
            Assert.Equal(string.Empty, request.Fields["text"]);
        }

        [Fact]
        public void ActivateWidget_SubmitFormAction_MultiSelectValuesAndFileSpecUrl()
        {
            var form = Form(FixtureWithAction(
                "/S /SubmitForm /F << /FS /URL /F (http://example.test/spec) >> /Fields [(list)]",
                Replace(15, "/FT /Ch", "/FT /Ch /Ff 2097152"),
                Replace(15, "/V (green)", "/V [(green) (blue)]")));
            PdfFormSubmitArgs request = null;
            form.SubmitRequested += (s, e) => request = e;
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.Equal("http://example.test/spec", request.Url);
            Assert.Equal("green", request.Fields["list"]);
            Assert.Equal(new[] { "green", "blue" }, request.FieldValues["list"].ToArray());
        }

        [Fact]
        public void ActivateWidget_SubmitForm_SendsNothingAndChangesNothing()
        {
            var form = Form(FixtureWithAction("/S /SubmitForm /F (http://localhost:1/never)"));
            var changed = 0;
            form.FieldChanged += (s, e) => changed++;
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.Equal(0, changed);
            Assert.False(form.IsModified);
        }

        [Fact]
        public void ActivateWidget_WithoutActionOrOnAnotherKind_DoesNothing()
        {
            var form = Form();
            var raised = 0;
            form.SubmitRequested += (s, e) => raised++;
            form.FieldChanged += (s, e) => raised++;
            Assert.False(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.False(form.ActivateWidget(form.GetField("text").Widgets.Single()));
            Assert.Equal(0, raised);

            var other = Form(FixtureWithAction("/S /URI /URI (http://example.test)"));
            Assert.False(other.ActivateWidget(other.GetField("push").Widgets.Single()));

            var onText = Form(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /A << /S /ResetForm >>")));
            onText.GetField("text").Value = "x";
            Assert.False(onText.ActivateWidget(onText.GetField("text").Widgets.Single()));
            Assert.Equal("x", onText.GetField("text").Value);
        }

        [Fact]
        public void ActivateWidget_RejectsNullAndForeignWidgets()
        {
            var form = Form();
            Assert.Throws<ArgumentNullException>(() => form.ActivateWidget(null));
            var foreign = Form().GetField("push").Widgets.Single();
            Assert.Throws<ArgumentException>(() => form.ActivateWidget(foreign));
            Assert.Throws<ArgumentException>(() => form.ActivateWidget(NSubstitute.Substitute.For<IPdfFormWidget>()));
        }

        [Fact]
        public void ActivateWidget_AfterASave_StillWorks()
        {
            var form = Form(FixtureWithAction("/S /ResetForm"));
            form.GetField("text").Value = "typed";
            SaveToBytes(form);
            form.GetField("text").Value = "again";
            Assert.True(form.ActivateWidget(form.GetField("push").Widgets.Single()));
            Assert.Equal(string.Empty, form.GetField("text").Value);
        }

        // ---- event data ----

        [Fact]
        public void EventArgs_CarryTheirData()
        {
            var values = new Dictionary<string, IList<string>> { { "a", new List<string> { "1", "2" } }, { "b", new List<string>() } };
            var submit = new PdfFormSubmitArgs("http://x", 8 | 32 | 256, values);
            Assert.True(submit.UseGetMethod);
            Assert.True(submit.AsXfdf);
            Assert.True(submit.AsPdf);
            Assert.Equal("1", submit.Fields["a"]);
            Assert.Equal(string.Empty, submit.Fields["b"]);
            Assert.Equal(2, submit.FieldValues["a"].Count);
            Assert.Empty(new PdfFormSubmitArgs(null, 0, null).Fields);

            var changed = new PdfFormFieldChangedArgs(null, null, new[] { "x" });
            Assert.Equal(string.Empty, changed.OldValue);
            Assert.Equal("x", changed.NewValue);
        }
    }
}
