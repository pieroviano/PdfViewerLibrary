// Original tests for the form value store (AcroForm.SetValue/GetValue/ResetForm) and the saving of the values.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Writing;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormValueTests
    {
        private static PdfFile Open(FormPdfBuilder b) { return PdfFile.Open(b.Build(), b.Password); }

        private static PdfFile Full() { return Open(FormFixtures.BuildFull()); }

        private static PdfFile Reopen(PdfFile file)
        {
            byte[] saved = file.AcroForm.Save(file);
            return PdfFile.Open(saved);
        }

        // ---- validation ----

        [Fact]
        public void ATextFieldTakesAStringOnly()
        {
            AcroForm form = Full().AcroForm;
            Assert.Throws<ArgumentException>(() => form.SetValue("text", 5));
            Assert.Throws<ArgumentException>(() => form.SetValue("text", null));
            Assert.Throws<ArgumentException>(() => form.SetValue("text", new[] { "a" }));
            Assert.Equal("Hello", form.GetValue("text"));
            Assert.False(form.IsModified);
            form.SetValue("text", "World");
            Assert.Equal("World", form.GetValue("text"));
            Assert.True(form.IsModified);
            Assert.True(form.IsFieldModified("text"));
            Assert.False(form.IsFieldModified("comb"));
        }

        [Fact]
        public void AnUnknownFieldIsRejectedByName()
        {
            AcroForm form = Full().AcroForm;
            var e = Assert.Throws<ArgumentException>(() => form.SetValue("nope", "x"));
            Assert.Contains("nope", e.Message);
            Assert.Throws<ArgumentException>(() => form.SetValue((string)null, "x"));
            Assert.Throws<ArgumentException>(() => form.GetValue("nope"));
        }

        [Fact]
        public void MaxLenIsEnforcedAtTheBoundary()
        {
            AcroForm form = Full().AcroForm;
            form.SetValue("comb", "12345678");
            Assert.Equal("12345678", form.GetValue("comb"));
            Assert.Throws<ArgumentException>(() => form.SetValue("comb", "123456789"));
            Assert.Equal("12345678", form.GetValue("comb"));
            form.SetValue("comb", "");
            Assert.Equal("", form.GetValue("comb"));
        }

        [Fact]
        public void AReadOnlyFieldThrowsBeforeTheValueIsLookedAt()
        {
            var b = new FormPdfBuilder();
            b.Text("ro", value: "fixed", ff: FormFlags.ReadOnly);
            b.CheckBox("roCheck", onState: "Yes", on: true).With("Ff", FormFlags.ReadOnly);
            AcroForm form = Open(b).AcroForm;
            Assert.Throws<InvalidOperationException>(() => form.SetValue("ro", "x"));
            Assert.Throws<InvalidOperationException>(() => form.SetValue("ro", 5));
            Assert.Throws<InvalidOperationException>(() => form.SetValue("roCheck", "Off"));
            Assert.Equal("fixed", form.GetValue("ro"));
            Assert.False(form.IsModified);
        }

        [Fact]
        public void PushButtonsAndSignaturesHaveNoValue()
        {
            AcroForm form = Full().AcroForm;
            Assert.Throws<InvalidOperationException>(() => form.SetValue("push", "x"));
            Assert.Throws<InvalidOperationException>(() => form.SetValue("sigEmpty", "x"));
            Assert.Null(form.GetValue("push"));
        }

        [Fact]
        public void AChoiceTakesOneOfItsOptionsUnlessItIsEditable()
        {
            AcroForm form = Full().AcroForm;
            Assert.Throws<ArgumentException>(() => form.SetValue("combo", "four"));
            Assert.Throws<ArgumentException>(() => form.SetValue("combo", new[] { "one", "two" }));
            Assert.Throws<ArgumentException>(() => form.SetValue("combo", 1));
            form.SetValue("combo", "three");
            Assert.Equal("three", form.GetValue("combo"));

            form.SetValue("comboEdit", "anything at all");
            Assert.Equal("anything at all", form.GetValue("comboEdit"));
            form.SetValue("comboEdit", "e1");
            Assert.Equal("e1", form.GetValue("comboEdit"));

            Assert.Throws<ArgumentException>(() => form.SetValue("list", "purple"));
            Assert.Throws<ArgumentException>(() => form.SetValue("list", new[] { "red", "blue" }));
            form.SetValue("list", "blue");
            Assert.Equal("blue", form.GetValue("list"));
        }

        [Fact]
        public void AMultiSelectListTakesAnArrayOfOptions()
        {
            AcroForm form = Full().AcroForm;
            Assert.Equal(new[] { "b", "d" }, (string[])form.GetValue("multilist"));
            Assert.Throws<ArgumentException>(() => form.SetValue("multilist", new[] { "a", "zzz" }));
            Assert.Equal(new[] { "b", "d" }, (string[])form.GetValue("multilist"));
            form.SetValue("multilist", new[] { "a", "c" });
            Assert.Equal(new[] { "a", "c" }, (string[])form.GetValue("multilist"));
            form.SetValue("multilist", "d");
            Assert.Equal(new[] { "d" }, (string[])form.GetValue("multilist"));
            form.SetValue("multilist", new string[0]);
            Assert.Empty((string[])form.GetValue("multilist"));
        }

        [Fact]
        public void ACheckBoxTakesItsExportValueOrOff()
        {
            AcroForm form = Full().AcroForm;
            Assert.Equal("Choice1", form.GetValue("check"));
            Assert.Throws<ArgumentException>(() => form.SetValue("check", "Maybe"));
            Assert.Throws<ArgumentException>(() => form.SetValue("check", 3));
            form.SetValue("check", "Off");
            Assert.Equal("Off", form.GetValue("check"));
            Assert.True(form.IsFieldModified("check"));
            form.SetValue("check", true);
            Assert.Equal("Choice1", form.GetValue("check"));
            Assert.False(form.IsFieldModified("check"));
        }

        [Fact]
        public void RadioButtonsKeepOneSelectedAndTheKidsConsistent()
        {
            PdfFile file = Full();
            AcroForm form = file.AcroForm;
            Assert.Equal("B", form.GetValue("radio"));
            Assert.Throws<ArgumentException>(() => form.SetValue("radio", "Z"));
            form.SetValue("radio", "C");
            Assert.Equal("C", form.GetValue("radio"));

            PdfFile reopened = Reopen(file);
            AcroFormField radio = reopened.AcroForm.Fields.First(f => f.FullName == "radio");
            var states = radio.Widgets.Select(w => ((Name)w.Dict.Get("AS")).Value).ToArray();
            Assert.Equal(new[] { "Off", "Off", "C" }, states);
            Assert.Equal("C", reopened.AcroForm.GetValue("radio"));
            Assert.Equal("C", ((Name)radio.Dict.Get("V")).Value);

            form.SetValue("radio", "Off");
            reopened = Reopen(file);
            radio = reopened.AcroForm.Fields.First(f => f.FullName == "radio");
            Assert.Equal(new[] { "Off", "Off", "Off" }, radio.Widgets.Select(w => ((Name)w.Dict.Get("AS")).Value).ToArray());
            Assert.Equal("Off", reopened.AcroForm.GetValue("radio"));
        }

        [Fact]
        public void RadiosInUnisonSelectEveryWidgetWithTheValue()
        {
            PdfFile file = Full();
            AcroForm form = file.AcroForm;
            form.SetValue("unison", "Off");
            Assert.Equal("Off", form.GetValue("unison"));
            form.SetValue("unison", "Yes");
            Assert.False(form.IsFieldModified("unison"));
            form.SetValue("unison", "Off");
            PdfFile reopened = Reopen(file);
            AcroFormField unison = reopened.AcroForm.Fields.First(f => f.FullName == "unison");
            Assert.All(unison.Widgets, w => Assert.Equal("Off", ((Name)w.Dict.Get("AS")).Value));
            form.SetValue("unison", "Yes");
            Assert.All(form.Fields.First(f => f.FullName == "unison").Widgets.Select(w => (ButtonWidgetAnnotation)w.Annotation),
                w => Assert.True(form.GetEntry(w.Id) == null && w.IsChecked));
        }

        [Fact]
        public void AFailedSetValueChangesNothing()
        {
            AcroForm form = Full().AcroForm;
            Assert.Throws<ArgumentException>(() => form.SetValue("multilist", new[] { "a", "zzz" }));
            Assert.Throws<ArgumentException>(() => form.SetValue("radio", "Z"));
            Assert.False(form.IsModified);
        }

        [Fact]
        public void SettingTheDocumentValueAgainIsNotAModification()
        {
            AcroForm form = Full().AcroForm;
            form.SetValue("text", "changed");
            Assert.True(form.IsModified);
            form.SetValue("text", "Hello");
            Assert.False(form.IsModified);
            form.SetValue("combo", "two");
            form.SetValue("multilist", new[] { "b", "d" });
            Assert.False(form.IsModified);
            form.SetValue("text", "x");
            form.ClearValues();
            Assert.False(form.IsModified);
            Assert.Equal("Hello", form.GetValue("text"));
        }

        [Fact]
        public void SetValueThroughAFieldAndThroughAWidget()
        {
            AcroForm form = Full().AcroForm;
            AcroFormField field = form.Fields.First(f => f.FullName == "centered");
            form.SetValue(field, "Left");
            Assert.Equal("Left", form.GetValue(field));
            WidgetAnnotation w = form.Fields.First(f => f.FullName == "right").Widgets[0].Annotation;
            form.SetValue(w, "Mid");
            Assert.Equal("Mid", form.GetValue(w));
            Assert.Equal("Mid", form.GetValue("right"));
            Assert.Throws<ArgumentNullException>(() => form.SetValue((AcroFormField)null, "x"));
            Assert.Throws<ArgumentNullException>(() => form.SetValue((WidgetAnnotation)null, "x"));
        }

        // ---- reset ----

        private static FormPdfBuilder WithDefaults()
        {
            var b = new FormPdfBuilder();
            b.Text("name", value: "Anna").With("DV", "Default name");
            b.Text("plain", value: "Bob");
            b.Text("ro", value: "fixed", ff: FormFlags.ReadOnly).With("DV", "other");
            b.CheckBox("cb", onState: "Yes", on: false).With("DV", Name.Get("Yes"));
            b.RadioGroup("rg", new[] { "A", "B" }, selected: "A");
            b.ComboBox("cmb", new object[] { "one", "two" }, value: "two").With("DV", "one");
            b.ListBox("lst", new object[] { "a", "b", "c" }, new[] { "c" }, multiSelect: true);
            FormField g = b.Group("grp");
            g.AddKid(b.Text("a", value: "ga"));
            g.AddKid(b.Text("b", value: "gb"));
            return b;
        }

        private static void Disturb(AcroForm form)
        {
            form.SetValue("name", "Changed");
            form.SetValue("plain", "Changed");
            form.SetValue("cb", "Off");
            form.SetValue("rg", "B");
            form.SetValue("cmb", "two");
            form.SetValue("lst", new[] { "a", "b" });
            form.SetValue("grp.a", "x");
            form.SetValue("grp.b", "y");
        }

        [Fact]
        public void ResetFormRestoresTheDefaultsOrEmpty()
        {
            AcroForm form = Open(WithDefaults()).AcroForm;
            Disturb(form);
            form.ResetForm();
            Assert.Equal("Default name", form.GetValue("name"));
            Assert.Equal("", form.GetValue("plain"));
            Assert.Equal("Yes", form.GetValue("cb"));
            Assert.Equal("Off", form.GetValue("rg"));
            Assert.Equal("one", form.GetValue("cmb"));
            Assert.Empty((string[])form.GetValue("lst"));
            Assert.Equal("", form.GetValue("grp.a"));
            Assert.Equal("", form.GetValue("grp.b"));
            // Read-only guards edits through SetValue only: a reset sets the default value of a read-only field too.
            Assert.Equal("other", form.GetValue("ro"));
            Assert.True(form.IsFieldModified("ro"));
            Assert.Throws<InvalidOperationException>(() => form.SetValue("ro", "edit"));
        }

        [Fact]
        public void ResetFormIncludesTheNamedFieldsAndTheirChildren()
        {
            AcroForm form = Open(WithDefaults()).AcroForm;
            Disturb(form);
            form.ResetForm(new[] { "plain", "grp" });
            Assert.Equal("", form.GetValue("plain"));
            Assert.Equal("", form.GetValue("grp.a"));
            Assert.Equal("", form.GetValue("grp.b"));
            Assert.Equal("Changed", form.GetValue("name"));
            Assert.Equal("Off", form.GetValue("cb"));
            Assert.Equal("B", form.GetValue("rg"));
        }

        [Fact]
        public void ResetFormExcludesTheNamedFields()
        {
            AcroForm form = Open(WithDefaults()).AcroForm;
            Disturb(form);
            form.ResetForm(new[] { "name", "grp.a" }, true);
            Assert.Equal("Changed", form.GetValue("name"));
            Assert.Equal("x", form.GetValue("grp.a"));
            Assert.Equal("", form.GetValue("plain"));
            Assert.Equal("", form.GetValue("grp.b"));
            Assert.Equal("Yes", form.GetValue("cb"));
        }

        [Fact]
        public void ResetFormWithUnknownNamesDoesNothingOrEverythingWhenExcluding()
        {
            AcroForm form = Open(WithDefaults()).AcroForm;
            Disturb(form);
            form.ResetForm(new[] { "does.not.exist" });
            Assert.Equal("Changed", form.GetValue("name"));
            form.ResetForm(new string[0]);
            Assert.Equal("Changed", form.GetValue("name"));
            form.ResetForm(new[] { "does.not.exist" }, true);
            Assert.Equal("Default name", form.GetValue("name"));
            // A name is not a prefix of a longer name that is not a child ("pla" is not "plain").
            Disturb(form);
            form.ResetForm(new[] { "pla" });
            Assert.Equal("Changed", form.GetValue("plain"));
        }

        [Fact]
        public void AResetFieldThatEqualsTheDocumentIsNotModified()
        {
            AcroForm form = Open(WithDefaults()).AcroForm;
            form.SetValue("plain", "zzz");
            Assert.True(form.IsFieldModified("plain"));
            form.SetValue("plain", "Bob");
            form.ResetForm(new[] { "plain" }, false);
            Assert.True(form.IsFieldModified("plain"));
            Assert.Equal("", form.GetValue("plain"));
        }

        // ---- saving ----

        [Fact]
        public void NothingChangedMeansNoChanges()
        {
            PdfFile file = Full();
            PdfChangeSet changes = file.AcroForm.CreateChangeSet(file);
            Assert.Equal(0, changes.Count);
            file.AcroForm.SetValue("text", "Hello");
            Assert.Equal(0, file.AcroForm.CreateChangeSet(file).Count);
        }

        [Fact]
        public void AChangeSetCarriesTheFieldTheAppearanceAndTheDate()
        {
            PdfFile file = Full();
            file.AcroForm.SetValue("text", "Caf\u00e9 \u00dcber");
            PdfChangeSet changes = file.AcroForm.CreateChangeSet(file);
            Assert.Equal(2, changes.Count);
            WidgetAnnotation w = file.AcroForm.Fields.First(f => f.FullName == "text").Widgets[0].Annotation;
            var dict = (Dict)changes.Get(w.Ref).Value;
            Assert.Equal("\u00fe\u00ff" + string.Concat("Caf\u00e9 \u00dcber".Select(c => "\0" + c)), (string)dict.Get("V"));
            Assert.StartsWith("D:", (string)dict.Get("M"));
            Ref apRef = (Ref)((Dict)dict.Get("AP")).GetRaw("N");
            var stream = (BaseStream)changes.Get(apRef).Value;
            Assert.Contains("(Caf\u00e9 \u00dcber) Tj", stream.GetString());
            Assert.Equal("Form", ((Name)stream.Dict.Get("Subtype")).Value);
        }

        [Fact]
        public void TextTheFontCannotEncodeIsSavedWithNeedAppearances()
        {
            PdfFile file = Full();
            file.AcroForm.SetValue("text", "\u65e5\u672c\u8a9e");
            PdfChangeSet changes = file.AcroForm.CreateChangeSet(file);
            WidgetAnnotation w = file.AcroForm.Fields.First(f => f.FullName == "text").Widgets[0].Annotation;
            var dict = (Dict)changes.Get(w.Ref).Value;
            Assert.Null(dict.Get("AP"));
            Assert.StartsWith("\u00fe\u00ff", (string)dict.Get("V"));

            PdfFile reopened = Reopen(file);
            Assert.True(reopened.AcroForm.NeedAppearances);
            Assert.Equal("\u65e5\u672c\u8a9e", reopened.AcroForm.GetValue("text"));
        }

        [Fact]
        public void TheDisplayStillDrawsTextTheFontCannotEncode()
        {
            PdfFile file = Full();
            file.AcroForm.SetValue("text", "\u65e5\u672c\u8a9e");
            WidgetAnnotation w = file.AcroForm.Fields.First(f => f.FullName == "text").Widgets[0].Annotation;
            AppearanceResult display = w.GetAppearance(w.Form.GetEntry(w.Id), false);
            Assert.NotNull(display);
            Assert.NotNull(display.Resources);
            Assert.Contains("/InvalidPDFjsFont_sans-serif_", display.Content);
            Assert.Contains(((Dict)display.Resources.Get("Font")).GetKeys(), k => k.StartsWith("InvalidPDFjsFont_sans-serif_"));
            AppearanceResult save = w.GetAppearance(w.Form.GetEntry(w.Id), true);
            Assert.True(save.NeedAppearances);
        }

        [Fact]
        public void SavingKeepsTheOriginalBytesAndRoundTripsEveryKind()
        {
            FormPdfBuilder builder = FormFixtures.BuildFull();
            byte[] original = builder.Build();
            PdfFile file = PdfFile.Open(original, builder.Password);
            AcroForm form = file.AcroForm;
            form.SetValue("text", "New text");
            form.SetValue("check", "Off");
            form.SetValue("radio", "A");
            form.SetValue("combo", "one");
            form.SetValue("comboEdit", "typed");
            form.SetValue("list", "red");
            form.SetValue("multilist", new[] { "a", "b", "c" });
            byte[] saved = form.Save(file);
            Assert.True(saved.Take(original.Length).SequenceEqual(original));
            PdfFile reopened = PdfFile.Open(saved);
            AcroForm re = reopened.AcroForm;
            Assert.Equal("New text", re.GetValue("text"));
            Assert.Equal("Off", re.GetValue("check"));
            Assert.Equal("A", re.GetValue("radio"));
            Assert.Equal("one", re.GetValue("combo"));
            Assert.Equal("typed", re.GetValue("comboEdit"));
            Assert.Equal("red", re.GetValue("list"));
            Assert.Equal(new[] { "a", "b", "c" }, (string[])re.GetValue("multilist"));
            Assert.Equal("Hello", Full().AcroForm.GetValue("text"));
            Assert.False(re.IsModified);
        }

        [Fact]
        public void CreateChangeSetRejectsAnotherDocument()
        {
            PdfFile a = Full();
            PdfFile b = Full();
            a.AcroForm.SetValue("text", "x");
            Assert.Throws<ArgumentException>(() => a.AcroForm.CreateChangeSet(b));
            Assert.Throws<ArgumentNullException>(() => a.AcroForm.CreateChangeSet(null));
        }
    }
}
