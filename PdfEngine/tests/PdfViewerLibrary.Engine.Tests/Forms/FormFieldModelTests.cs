// Original tests (Apache-2.0) of the AcroForm model (Forms/AcroForm, the widget classes) over the generated form
// fixtures (FormFixtures.BuildFull in every xref and encryption variant), hand-built dictionaries and corpus files.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormFieldModelTests
    {
        private static PdfFile Open(bool stream, FormEncryption enc, out FormPdfBuilder builder)
        {
            builder = new FormPdfBuilder();
            if (stream) builder.XrefStream();
            if (enc != FormEncryption.None) builder.Encrypt(enc);
            FormFixtures.BuildFull(builder);
            return PdfFile.Open(builder.Build(), builder.Password);
        }

        private static AcroFormField Field(AcroForm form, string name)
        {
            AcroFormField f = form.FindField(name);
            Assert.True(f != null, "field not found: " + name);
            return f;
        }

        private static T Primary<T>(AcroForm form, string name) where T : WidgetAnnotation
        {
            Assert.IsType<T>(Field(form, name).PrimaryAnnotation);
            return (T)Field(form, name).PrimaryAnnotation;
        }

        private static List<object> L2(params object[] items) { return new List<object>(items); }

        [Theory]
        [MemberData(nameof(FormPdfBuilderTests.Variants), MemberType = typeof(FormPdfBuilderTests))]
        public void EveryFieldOfTheFullFixtureIsReadInEveryVariant(bool stream, FormEncryption enc)
        {
            FormPdfBuilder b;
            PdfFile file = Open(stream, enc, out b);
            AcroForm form = file.AcroForm;
            Assert.NotNull(form);
            Assert.Same(form, file.Catalog.AcroForm);

            // The document level entries.
            Assert.Equal("/Helv 0 Tf 0 g", form.DefaultAppearance);
            Assert.NotNull(form.DefaultResources);
            Assert.False(form.NeedAppearances);
            Assert.True(form.HasFields);
            Assert.True(form.HasAcroForm);
            Assert.False(form.HasXfa);
            Assert.False(form.HasXfaEntry);
            Assert.False(form.HasSignatures);
            Assert.Empty(form.CalculationOrder);
            Assert.Equal(enc != FormEncryption.None, form.Permissions.HasValue);
            Assert.True(form.FormFillingAllowed);

            var names = new List<string>();
            foreach (AcroFormField f in form.Fields) names.Add(f.FullName);
            Assert.Equal(FormFixtures.FullFieldNames, names.ToArray());
            foreach (AcroFormField f in form.Fields) Assert.Equal(0, f.PageIndex);

            // Text fields.
            TextWidgetAnnotation text = Primary<TextWidgetAnnotation>(form, "text");
            Assert.Equal("Tx", text.FieldType);
            Assert.Equal("Hello", text.FieldValue);
            Assert.Null(text.DefaultFieldValue);
            Assert.Equal("/Helv 12 Tf 0 g", text.DefaultAppearance);
            Assert.Equal(0, text.FieldFlags);
            Assert.Equal(0, text.MaxLen);
            Assert.Null(text.TextAlignment);
            Assert.False(text.ReadOnly || text.Required || text.Hidden || text.Password || text.MultiLine || text.Comb);
            Assert.Equal("text", text.FieldName);
            Assert.Equal(AcroFormFieldKind.Text, Field(form, "text").Kind);
            Assert.Single(Field(form, "text").Widgets);
            Assert.Same(Field(form, "text").Widgets[0].Annotation, text);
            Assert.Equal(0, text.FieldPageIndex);
            Assert.NotNull(text.MergedResources.Get("Font"));

            TextWidgetAnnotation multiline = Primary<TextWidgetAnnotation>(form, "multiline");
            Assert.True(multiline.MultiLine);
            Assert.Equal("Line 1\rLine 2", multiline.FieldValue);
            Assert.Equal(FormFlags.Multiline, multiline.FieldFlags);
            Assert.True(Primary<TextWidgetAnnotation>(form, "password").Password);
            TextWidgetAnnotation comb = Primary<TextWidgetAnnotation>(form, "comb");
            Assert.True(comb.Comb);
            Assert.Equal(8, comb.MaxLen);
            Assert.Equal(1, Primary<TextWidgetAnnotation>(form, "centered").TextAlignment);
            Assert.Equal(2, Primary<TextWidgetAnnotation>(form, "right").TextAlignment);
            Assert.Equal("/Helv 0 Tf 0 g", Primary<TextWidgetAnnotation>(form, "auto").DefaultAppearance);

            // A check box.
            ButtonWidgetAnnotation check = Primary<ButtonWidgetAnnotation>(form, "check");
            Assert.True(check.CheckBox);
            Assert.Equal(AcroFormFieldKind.CheckBox, check.Kind);
            Assert.Equal("Choice1", check.ExportValue);
            Assert.Equal("Choice1", check.FieldValue);
            Assert.Equal("Off", check.DefaultFieldValue);
            Assert.True(check.IsChecked);
            Assert.NotNull(check.AppearanceCharacteristics);
            Assert.Equal("/ZaDb 0 Tf 0 g", check.DefaultAppearance);

            // A radio group is one field with three widgets.
            AcroFormField radio = Field(form, "radio");
            Assert.Equal(AcroFormFieldKind.RadioButton, radio.Kind);
            Assert.Equal(3, radio.Widgets.Count);
            string[] states = { "A", "B", "C" };
            for (int i = 0; i < 3; i++)
            {
                var w = (ButtonWidgetAnnotation)radio.Widgets[i].Annotation;
                Assert.True(w.RadioButton);
                Assert.Equal(states[i], w.ButtonValue);
                Assert.Equal("B", w.FieldValue);
                Assert.Equal(i == 1, w.IsChecked);
                Assert.Equal("radio", w.FieldName);
                Assert.Equal(0, radio.Widgets[i].PageIndex);
                Assert.Equal(radio.Ref.ToString(), w.ParentRef.ToString());
                Assert.NotEqual(radio.Ref.ToString(), radio.Widgets[i].Ref.ToString());
            }
            AcroFormField unison = Field(form, "unison");
            Assert.Equal(2, unison.Widgets.Count);
            Assert.True(((ButtonWidgetAnnotation)unison.Widgets[0].Annotation).IsChecked);
            Assert.True(((ButtonWidgetAnnotation)unison.Widgets[1].Annotation).IsChecked);
            Assert.NotEqual(0, unison.Flags & AnnotationFieldFlag.RadiosInUnison);

            ButtonWidgetAnnotation push = Primary<ButtonWidgetAnnotation>(form, "push");
            Assert.True(push.PushButton);
            Assert.False(push.CheckBox || push.RadioButton);
            Assert.Equal(AcroFormFieldKind.PushButton, Field(form, "push").Kind);

            // Choice fields.
            ChoiceWidgetAnnotation combo = Primary<ChoiceWidgetAnnotation>(form, "combo");
            Assert.True(combo.Combo);
            Assert.False(combo.Editable || combo.MultiSelect);
            Assert.Equal(new[] { "two" }, combo.SelectedValues);
            Assert.Equal(new[] { 1 }, combo.SelectedIndices);
            Assert.Equal(new[] { new FieldOption("one", "one"), new FieldOption("two", "two"), new FieldOption("three", "three") }, combo.Options);
            Assert.False(combo.HasIndices);

            ChoiceWidgetAnnotation comboEdit = Primary<ChoiceWidgetAnnotation>(form, "comboEdit");
            Assert.True(comboEdit.Combo && comboEdit.Editable);
            Assert.Equal(new[] { new FieldOption("e1", "First"), new FieldOption("e2", "Second") }, comboEdit.Options);
            Assert.Equal(new[] { "e2" }, comboEdit.SelectedValues);

            ChoiceWidgetAnnotation list = Primary<ChoiceWidgetAnnotation>(form, "list");
            Assert.False(list.Combo);
            Assert.Equal(AcroFormFieldKind.ListBox, Field(form, "list").Kind);
            Assert.Equal(new[] { "green" }, list.SelectedValues);
            Assert.Equal(new[] { 1 }, list.SelectedIndices);

            ChoiceWidgetAnnotation multi = Primary<ChoiceWidgetAnnotation>(form, "multilist");
            Assert.True(multi.MultiSelect);
            Assert.True(multi.HasIndices);
            Assert.Equal(new[] { "b", "d" }, multi.SelectedValues);
            Assert.Equal(new[] { 1, 3 }, multi.SelectedIndices);

            // Signatures.
            SignatureWidgetAnnotation sigEmpty = Primary<SignatureWidgetAnnotation>(form, "sigEmpty");
            Assert.False(sigEmpty.HasValue);
            Assert.Null(sigEmpty.FieldValue);
            Assert.True(Primary<SignatureWidgetAnnotation>(form, "sigSigned").HasValue);
            Assert.Equal(AcroFormFieldKind.Signature, Field(form, "sigSigned").Kind);

            // Inheritance through /Parent and the other shapes.
            TextWidgetAnnotation child = Primary<TextWidgetAnnotation>(form, "inh.child");
            Assert.Equal("inh.child", child.FieldName);
            Assert.Equal("Inherited", child.FieldValue);
            Assert.True(child.MultiLine);
            Assert.Equal("/Helv 12 Tf 0 g", child.DefaultAppearance);
            Assert.Equal(AcroFormFieldKind.Text, Field(form, "inh.child").Kind);

            AcroFormField separate = Field(form, "separate");
            Assert.NotEqual(separate.Ref.ToString(), separate.Widgets[0].Ref.ToString());
            Assert.Equal("Kid widget", separate.Value);
            Assert.Equal("separate", separate.Widgets[0].Annotation.FieldName);

            Assert.Null(Primary<TextWidgetAnnotation>(form, "noAp").Appearance);
            Assert.Equal("No appearance", Field(form, "noAp").Value);
            Assert.True(Primary<TextWidgetAnnotation>(form, "hidden").Hidden);
            Assert.True(Primary<TextWidgetAnnotation>(form, "noView").Hidden);
            Assert.False(Primary<TextWidgetAnnotation>(form, "text").Hidden);
        }

        [Theory]
        [MemberData(nameof(FormPdfBuilderTests.Variants), MemberType = typeof(FormPdfBuilderTests))]
        public void PageAnnotationsAreTheWidgetSubclassesOfTheFields(bool stream, FormEncryption enc)
        {
            FormPdfBuilder b;
            PdfFile file = Open(stream, enc, out b);
            AcroForm form = file.AcroForm;
            IList<Annotation> annotations = file.Catalog.GetPage(0).GetAnnotations();
            int widgets = 0;
            foreach (AcroFormField f in form.Fields) widgets += f.Widgets.Count;
            Assert.Equal(widgets, annotations.Count);
            foreach (Annotation a in annotations) Assert.IsAssignableFrom<WidgetAnnotation>(a);
            // The widgets of the form are built over the same dictionaries as the annotations of the page.
            var dicts = new List<Dict>();
            foreach (Annotation a in annotations) dicts.Add(a.Dict);
            foreach (AcroFormField f in form.Fields)
            {
                foreach (FieldWidget w in f.Widgets) Assert.Contains(w.Annotation.Dict, dicts);
            }
            Assert.Empty(form.OrphanWidgets);
        }

        [Fact]
        public void FieldObjectsHaveThePdfJsShape()
        {
            FormPdfBuilder b;
            PdfFile file = Open(true, FormEncryption.None, out b);
            IDictionary<string, IList<FieldObject>> objects = file.AcroForm.GetFieldObjects();

            FieldObject text = Assert.Single(objects["text"]);
            Assert.Equal("text", text.Type);
            Assert.Equal("Hello", text.Value);
            Assert.Equal("", text.DefaultValue);
            Assert.Equal("text", text.Name);
            Assert.Equal(0, text.Page);
            Assert.True(text.Editable);
            Assert.Equal(4, text.Rect.Length);

            // A radio group: the container (type "") then one object per widget, all under the group name.
            IList<FieldObject> radio = objects["radio"];
            Assert.Equal(4, radio.Count);
            Assert.Equal("", radio[0].Type);
            Assert.Equal(3, radio[0].KidIds.Count);
            for (int i = 1; i < 4; i++)
            {
                Assert.Equal("radiobutton", radio[i].Type);
                Assert.Equal("B", radio[i].Value);
                Assert.Equal(new[] { "A", "B", "C" }[i - 1], radio[i].ExportValues);
                Assert.Equal("radio", radio[i].Name);
            }

            FieldObject check = Assert.Single(objects["check"]);
            Assert.Equal("checkbox", check.Type);
            Assert.Equal("Choice1", check.Value);
            Assert.Equal("Off", check.DefaultValue);
            Assert.Equal("Choice1", check.ExportValues);

            FieldObject multi = Assert.Single(objects["multilist"]);
            Assert.Equal("listbox", multi.Type);
            Assert.Equal("b", multi.Value);
            Assert.Equal(2, multi.NumItems);
            Assert.True(multi.MultipleSelection);
            Assert.Equal(4, multi.Items.Count);
            Assert.Equal("combobox", Assert.Single(objects["combo"]).Type);

            FieldObject sig = Assert.Single(objects["sigSigned"]);
            Assert.Equal("signature", sig.Type);
            Assert.Equal(0, sig.Page);

            // The group of a nested field is a container.
            FieldObject group = Assert.Single(objects["inh"]);
            Assert.Equal("", group.Type);
            Assert.Single(group.KidIds);
            Assert.Equal("text", Assert.Single(objects["inh.child"]).Type);
            Assert.Equal("button", Assert.Single(objects["push"]).Type);
        }

        [Fact]
        public void FieldsOnSeveralPagesKnowTheirPage()
        {
            var b = new FormPdfBuilder();
            b.Text("one", value: "1");
            b.AddPage();
            b.Text("two", value: "2");
            b.RadioGroup("radios", new[] { "x", "y" }, selected: "x");
            PdfFile file = PdfFile.Open(b.Build());
            AcroForm form = file.AcroForm;
            Assert.Equal(0, Field(form, "one").PageIndex);
            Assert.Equal(1, Field(form, "two").PageIndex);
            Assert.Equal(1, Field(form, "radios").Widgets[1].PageIndex);
            Assert.Equal(1, Field(form, "two").PrimaryAnnotation.FieldPageIndex);
            Assert.Single(file.Catalog.GetPage(0).GetAnnotations());
            Assert.Equal(3, file.Catalog.GetPage(1).GetAnnotations().Count);
            Assert.Equal(1, form.GetFieldObjects()["two"][0].Page);
        }

        [Fact]
        public void TheDocumentFlagsAreRead()
        {
            var b = new FormPdfBuilder().NeedAppearances().SigFlags(3).DocumentDA("/Cour 9 Tf 1 0 0 rg");
            b.Text("t", value: "x");
            AcroForm form = PdfFile.Open(b.Build()).AcroForm;
            Assert.True(form.NeedAppearances);
            Assert.Equal(3, form.SigFlags);
            Assert.True(form.HasSignatures);
            Assert.True(form.AppendOnly);
            Assert.Equal("/Cour 9 Tf 1 0 0 rg", form.DefaultAppearance);
            Assert.True(form.HasAcroForm);

            var d = new FormPdfBuilder();
            d.Text("t", value: "x", da: null);
            // /DA of the field is missing: the AcroForm one is used.
            Assert.Equal("/Helv 0 Tf 0 g", Primary<TextWidgetAnnotation>(PdfFile.Open(d.Build()).AcroForm, "t").DefaultAppearance);
        }

        [Fact]
        public void AWidgetListedInFieldsWithoutParentTakesTheListingFieldAsItsParent()
        {
            var b = new FormPdfBuilder();
            FormField field = b.Text("lone", value: "orphan", merged: false);
            field.Kids[0].Without("Parent");
            PdfFile file = PdfFile.Open(b.Build());
            AcroForm form = file.AcroForm;
            AcroFormField lone = Field(form, "lone");
            WidgetAnnotation widget = lone.Widgets[0].Annotation;
            Assert.Equal("lone", widget.FieldName);
            Assert.Equal("Tx", widget.FieldType);
            Assert.Equal("orphan", widget.FieldValue);
            Assert.Equal(lone.Ref.ToString(), widget.Dict.GetRaw("Parent").ToString());
            Assert.Equal(lone.Ref.ToString(), form.GetOrphanParent(lone.Widgets[0].Ref).ToString());
            Assert.Equal("text", form.GetFieldObjects()["lone"][form.GetFieldObjects()["lone"].Count - 1].Type);
            Assert.Empty(form.OrphanWidgets);
        }

        [Fact]
        public void AWidgetListedNextToItsParentFieldIsNotASecondField()
        {
            var b = new FormPdfBuilder();
            FormField radios = b.RadioGroup("radios", new[] { "a", "b", "c" }, selected: "b");
            radios.Kids[1].IsTop = true;
            AcroForm form = PdfFile.Open(b.Build()).AcroForm;
            AcroFormField field = Assert.Single(form.Fields);
            Assert.Equal("radios", field.FullName);
            Assert.Equal(3, field.Widgets.Count);
        }

        [Fact]
        public void WidgetsListedInFieldsFormOneFieldOfTheirParent()
        {
            var b = new FormPdfBuilder();
            FormField radios = b.RadioGroup("radios", new[] { "a", "b" }, selected: "b");
            foreach (FormField k in radios.Kids) k.IsTop = true;
            radios.IsTop = false;
            AcroForm form = PdfFile.Open(b.Build()).AcroForm;
            AcroFormField field = Assert.Single(form.Fields);
            Assert.Equal("radios", field.FullName);
            Assert.NotNull(field.Ref);
            Assert.Equal(2, field.Widgets.Count);
            Assert.Equal("b", field.Value);
        }

        [Fact]
        public void WidgetsListedInFieldsShareOneInlineParentField()
        {
            // The parent is a direct object (the same dictionary in both widgets), not a reference.
            var xref = new FakeXRef();
            Dict group = xref.D("T", "grp", "FT", N("Btn"), "Ff", AnnotationFieldFlag.Radio, "V", N("b"));
            Ref w1 = xref.Add(20, xref.D("Subtype", N("Widget"), "Parent", group, "Rect", L(0, 0, 10, 10), "AP", xref.D("N", xref.D("a", xref.D(), "Off", xref.D()))));
            Ref w2 = xref.Add(21, xref.D("Subtype", N("Widget"), "Parent", group, "Rect", L(0, 20, 10, 30), "AP", xref.D("N", xref.D("b", xref.D(), "Off", xref.D()))));
            AcroForm form = FormOf(xref, xref.D("Fields", L(w1, w2)));

            AcroFormField field = Assert.Single(form.Fields);
            Assert.Equal("grp", field.FullName);
            Assert.Equal(AcroFormFieldKind.RadioButton, field.Kind);
            Assert.Null(field.Ref);
            Assert.Equal(2, field.Widgets.Count);
            Assert.Same(group, field.Dict);
            Assert.Equal(new[] { "a", "b" }, new[] { ((ButtonWidgetAnnotation)field.Widgets[0].Annotation).ButtonValue, ((ButtonWidgetAnnotation)field.Widgets[1].Annotation).ButtonValue });

            IDictionary<string, IList<FieldObject>> objects = form.GetFieldObjects();
            Assert.Equal(new[] { "grp" }, objects.Keys.ToArray());
            Assert.Equal(new[] { "20R", "21R" }, objects["grp"].Select(o => o.Id).ToArray());
        }

        [Fact]
        public void AWidgetListedInFieldsWhoseParentHasAFieldKidIsNamedByItsParentChain()
        {
            // pdf.js names the widget "p" (the /T found up its /Parent chain) and never visits the sibling field "k",
            // which no /Fields entry reaches; the widget stays a field of its own (the parent is not its terminal field).
            var xref = new FakeXRef();
            Ref parentRef = Ref.Get(30, 0);
            Ref widgetRef = xref.Add(31, xref.D("Subtype", N("Widget"), "FT", N("Tx"), "Parent", parentRef, "Rect", L(0, 0, 10, 10)));
            Ref kidRef = xref.Add(32, xref.D("Subtype", N("Widget"), "FT", N("Tx"), "T", "k", "Parent", parentRef, "Rect", L(0, 20, 10, 30)));
            xref.Add(30, xref.D("T", "p", "Kids", L(widgetRef, kidRef)));
            AcroForm form = FormOf(xref, xref.D("Fields", L(widgetRef)));

            AcroFormField field = Assert.Single(form.Fields);
            Assert.Equal("p", field.FullName);
            Assert.Single(field.Widgets);
            Assert.Equal("31R", field.Ref.ToString());
            IDictionary<string, IList<FieldObject>> objects = form.GetFieldObjects();
            KeyValuePair<string, IList<FieldObject>> only = Assert.Single(objects);
            Assert.Equal("p", only.Key);
            Assert.Equal("31R", Assert.Single(only.Value).Id);
        }

        [Fact]
        public void ACheckBoxWithAnArrayValueKeepsItAsTheOnState()
        {
            // pdf.js: the value is the "on" state when it is set and not the string "Off", even when it is an array; an
            // array is never found in the list of state names, so it is only kept because it is the "on" state itself.
            var xref = new FakeXRef();
            Ref c = xref.Add(20, xref.D("Subtype", N("Widget"), "FT", N("Btn"), "T", "c", "V", L(N("x"), N("y")), "Rect", L(0, 0, 10, 10)));
            Ref off = xref.Add(21, xref.D("Subtype", N("Widget"), "FT", N("Btn"), "T", "o", "V", L(N("Off")), "Rect", L(0, 0, 10, 10)));
            AcroForm form = FormOf(xref, xref.D("Fields", L(c, off)));
            var array = (ButtonWidgetAnnotation)Field(form, "c").Widgets[0].Annotation;
            Assert.Equal(new object[] { "x", "y" }, Assert.IsType<List<object>>(array.FieldValue).ToArray());
            // An array holding "Off" is still an array, not the string "Off": the on state is that array too.
            var offArray = (ButtonWidgetAnnotation)Field(form, "o").Widgets[0].Annotation;
            Assert.Equal(new object[] { "Off" }, Assert.IsType<List<object>>(offArray.FieldValue).ToArray());
        }

        [Fact]
        public void TheCorpusRadioGroupListedByItsWidgetsIsOneField()
        {
            AcroForm form = PdfFile.Open(System.IO.File.ReadAllBytes(Corpus.PdfPath("opt_demo.pdf"))).AcroForm;
            AcroFormField veg = Field(form, "veg");
            Assert.Single(form.Fields, f => f.FullName == "veg");
            Assert.Equal("21R", veg.Ref.ToString());
            Assert.Equal(2, veg.Widgets.Count);
            Assert.Equal("Potato", veg.Value);
            Assert.Equal(new[] { "Carrot", "Potato" }, new[] { ((ButtonWidgetAnnotation)veg.Widgets[0].Annotation).ButtonValue, ((ButtonWidgetAnnotation)veg.Widgets[1].Annotation).ButtonValue });
        }

        // ---- hand-built forms ----

        private static AcroForm FormOf(FakeXRef xref, Dict acroForm, int? permissions = null)
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            var catalog = new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef, "AcroForm", acroForm), xref, true, null, permissions);
            return catalog.AcroForm;
        }

        [Fact]
        public void NoAcroFormGivesNull()
        {
            var xref = new FakeXRef();
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            Assert.Null(new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef), xref).AcroForm);
            Assert.Null(new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef, "AcroForm", xref.D()), xref).AcroForm);
            Assert.Null(new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef, "AcroForm", 5), xref).AcroForm);
        }

        [Fact]
        public void AMissingOrInvalidFieldsArrayGivesAnEmptyForm()
        {
            var xref = new FakeXRef();
            AcroForm noFields = FormOf(xref, xref.D("DA", "/Helv 0 Tf"));
            Assert.False(noFields.HasFields);
            Assert.False(noFields.HasAcroForm);
            Assert.Null(noFields.FieldsArray);
            Assert.Empty(noFields.Fields);
            Assert.Empty(noFields.GetFieldObjects());

            var xref2 = new FakeXRef();
            AcroForm invalid = FormOf(xref2, xref2.D("Fields", 12));
            Assert.Empty(invalid.Fields);
            var xref3 = new FakeXRef();
            Assert.Empty(FormOf(xref3, xref3.D("Fields", L())).Fields);
        }

        [Fact]
        public void BadFieldsEntriesAreSkipped()
        {
            var xref = new FakeXRef();
            Ref good = xref.Add(10, xref.D("FT", N("Tx"), "T", "good", "V", "x", "Subtype", N("Widget"), "Rect", L(0, 0, 1, 1)));
            Ref link = xref.Add(11, xref.D("Subtype", N("Link"), "T", "link"));
            Ref notDict = xref.Add(12, 5);
            var warnings = new List<string>();
            Action<string> handler = warnings.Add;
            PdfLog.Warning += handler;
            try
            {
                AcroForm form = FormOf(xref, xref.D("Fields", L(Ref.Get(99, 0), notDict, "junk", 7, link, good, good)));
                AcroFormField only = Assert.Single(form.Fields);
                Assert.Equal("good", only.FullName);
                Assert.Single(form.GetFieldObjects());
            }
            finally
            {
                PdfLog.Warning -= handler;
            }
        }

        [Fact]
        public void CyclesInTheFieldTreeTerminate()
        {
            var xref = new FakeXRef();
            xref.Add(10, xref.D("T", "a", "Kids", L(Ref.Get(11, 0))));
            xref.Add(11, xref.D("T", "b", "Parent", Ref.Get(10, 0), "Kids", L(Ref.Get(10, 0), Ref.Get(12, 0))));
            xref.Add(12, xref.D("T", "c", "FT", N("Tx"), "Subtype", N("Widget")));
            AcroForm form = FormOf(xref, xref.D("Fields", L(Ref.Get(10, 0))));
            Assert.Equal("a.b.c", Assert.Single(form.Fields).FullName);
            Assert.Equal(3, form.GetFieldObjects().Count);
        }

        [Fact]
        public void ACyclicParentChainGivesAFiniteName()
        {
            var xref = new FakeXRef();
            Dict a = xref.D("T", "a");
            Dict b = xref.D("T", "b", "Parent", a);
            a.Set("Parent", b);
            xref.Add(1, a);
            xref.Add(2, b);
            Assert.Equal("a.b.w", AcroFormNameOf(xref.D("Parent", b, "T", "w")));
        }

        private static string AcroFormNameOf(Dict d)
        {
            var xref = new FakeXRef();
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            var catalog = new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef), xref);
            d.Set("Subtype", N("Widget"));
            return ((WidgetAnnotation)new Page(catalog, xref.D("Annots", L(d)), null, 0).GetAnnotations()[0]).FieldName;
        }

        [Fact]
        public void TheFieldTreeDepthIsLimited()
        {
            int saved = PdfLimits.MaxFieldTreeDepth;
            try
            {
                PdfLimits.MaxFieldTreeDepth = 10;
                var xref = new FakeXRef();
                for (int i = 1; i <= 30; i++)
                {
                    Dict d = xref.D("T", "n");
                    if (i < 30) d.Set("Kids", L(Ref.Get(i + 1, 0)));
                    else
                    {
                        d.Set("FT", N("Tx"));
                        d.Set("Subtype", N("Widget"));
                    }
                    xref.Add(i, d);
                }
                Assert.Empty(FormOf(xref, xref.D("Fields", L(Ref.Get(1, 0)))).Fields);

                PdfLimits.MaxFieldTreeDepth = 128;
                var xref2 = new FakeXRef();
                for (int i = 1; i <= 30; i++)
                {
                    Dict d = xref2.D("T", "n");
                    if (i < 30) d.Set("Kids", L(Ref.Get(i + 1, 0)));
                    else
                    {
                        d.Set("FT", N("Tx"));
                        d.Set("Subtype", N("Widget"));
                    }
                    xref2.Add(i, d);
                }
                AcroFormField leaf = Assert.Single(FormOf(xref2, xref2.D("Fields", L(Ref.Get(1, 0)))).Fields);
                Assert.Equal(string.Join(".", System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Repeat("n", 30))), leaf.FullName);
            }
            finally
            {
                PdfLimits.MaxFieldTreeDepth = saved;
            }
        }

        [Fact]
        public void XfaAndCalculationOrderAreRecorded()
        {
            var xref = new FakeXRef();
            Ref f = xref.Add(10, xref.D("FT", N("Tx"), "T", "f", "Subtype", N("Widget")));
            AcroForm form = FormOf(xref, xref.D("Fields", L(f), "CO", L(f, 5, Ref.Get(77, 0)), "XFA", L("template", Ref.Get(5, 0)), "Q", 1));
            Assert.True(form.HasXfa);
            Assert.True(form.HasXfaEntry);
            Assert.Equal(2, form.CalculationOrder.Count);
            Assert.Equal("10R", form.CalculationOrder[0].ToString());
            Assert.Equal(1, form.DefaultAlignment);

            var xref2 = new FakeXRef();
            AcroForm empty = FormOf(xref2, xref2.D("XFA", L(), "Fields", L()));
            Assert.False(empty.HasXfa);
            Assert.True(empty.HasXfaEntry);
        }

        [Fact]
        public void InvisibleSignatureOnlyFieldsAreNotAnAcroFormWhenSigFlagsSaySo()
        {
            var xref = new FakeXRef();
            Ref sig = xref.Add(10, xref.D("FT", N("Sig"), "T", "s", "Subtype", N("Widget"), "Rect", L(0, 0, 0, 0)));
            AcroForm form = FormOf(xref, xref.D("Fields", L(sig), "SigFlags", 1, "XFA", L("a", Ref.Get(5, 0))));
            Assert.True(form.HasFields);
            Assert.True(form.HasSignatures);
            Assert.False(form.HasAcroForm);

            var xref2 = new FakeXRef();
            Ref visible = xref2.Add(10, xref2.D("FT", N("Sig"), "T", "s", "Subtype", N("Widget"), "Rect", L(0, 0, 10, 10)));
            Assert.True(FormOf(xref2, xref2.D("Fields", L(visible), "SigFlags", 1)).HasAcroForm);
        }

        [Fact]
        public void PermissionsGateFormFilling()
        {
            Func<int?, AcroForm> make = p =>
            {
                var xref = new FakeXRef();
                return FormOf(xref, xref.D("Fields", L()), p);
            };
            AcroForm open = make(null);
            Assert.Null(open.Permissions);
            Assert.True(open.FormFillingAllowed && open.FillInteractiveFormsAllowed && open.ModifyAnnotationsAllowed);

            AcroForm none = make(-3904);
            Assert.False(none.FillInteractiveFormsAllowed);
            Assert.False(none.ModifyAnnotationsAllowed);
            Assert.False(none.FormFillingAllowed);

            AcroForm fill = make(-3904 | PermissionFlag.FillInteractiveForms);
            Assert.True(fill.FillInteractiveFormsAllowed);
            Assert.False(fill.ModifyAnnotationsAllowed);
            Assert.True(fill.FormFillingAllowed);

            AcroForm annotate = make(-3904 | PermissionFlag.ModifyAnnotations);
            Assert.False(annotate.FillInteractiveFormsAllowed);
            Assert.True(annotate.ModifyAnnotationsAllowed);
            Assert.True(annotate.FormFillingAllowed);
        }

        [Fact]
        public void PdfFilePermissionsComeFromTheEncryptionDictionary()
        {
            FormPdfBuilder b;
            Assert.Null(Open(false, FormEncryption.None, out b).Permissions);
            foreach (FormEncryption enc in new[] { FormEncryption.Rc4_40, FormEncryption.Aes128, FormEncryption.Aes256 })
            {
                PdfFile file = Open(true, enc, out b);
                Assert.Equal(-4, file.Permissions);
                Assert.Equal(-4, file.AcroForm.Permissions);
                Assert.True(file.AcroForm.FillInteractiveFormsAllowed);
            }
        }
    }
}
