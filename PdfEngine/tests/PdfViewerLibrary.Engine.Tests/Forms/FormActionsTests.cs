// Original tests for Forms/FormActions.cs (the ResetForm and SubmitForm actions of widgets).
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormActionsTests
    {
        private static FormAction Action(FormPdfBuilder b, FormField button)
        {
            PdfFile file = PdfFile.Open(b.Build(), b.Password);
            foreach (AcroFormField f in file.AcroForm.Fields)
            {
                if (f.FullName == button.FullName) return FormActions.ParseWidget(f.Widgets[0].Dict);
            }
            throw new System.InvalidOperationException("field not found");
        }

        [Fact]
        public void AWidgetWithoutActionHasNone()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push");
            FormAction a = Action(b, push);
            Assert.Equal(FormActionKind.None, a.Kind);
            Assert.Null(a.Fields);
        }

        [Fact]
        public void ANonDictionaryDownActionBlocksTheMouseUpAction()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push").With("AA", new PDict()
                .Set("D", Name.Get("NotAnAction"))
                .Set("U", new PDict().Set("S", Name.Get("ResetForm"))));
            Assert.Equal(FormActionKind.None, Action(b, push).Kind);
        }

        [Fact]
        public void ADestinationWidgetHasNoAction()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push")
                .With("Dest", new List<object> { 1, Name.Get("Fit") })
                .With("AA", new PDict().Set("U", new PDict().Set("S", Name.Get("ResetForm"))));
            Assert.Equal(FormActionKind.None, Action(b, push).Kind);
        }

        [Fact]
        public void AnActionDictionaryInDestIsUsedAsTheAction()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push")
                .With("Dest", new PDict().Set("S", Name.Get("ResetForm")))
                .With("AA", new PDict().Set("U", new PDict().Set("S", Name.Get("SubmitForm"))));
            Assert.Equal(FormActionKind.ResetForm, Action(b, push).Kind);
        }

        [Fact]
        public void ResetFormWithoutFieldsAppliesToEverything()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push").With("A", new PDict().Set("S", Name.Get("ResetForm")));
            FormAction a = Action(b, push);
            Assert.Equal(FormActionKind.ResetForm, a.Kind);
            Assert.Null(a.Fields);
            Assert.True(a.Include);
            Assert.Equal(0, a.Flags);
        }

        [Fact]
        public void ResetFormResolvesNamesAndReferences()
        {
            var b = new FormPdfBuilder();
            FormField t1 = b.Text("t1", value: "a");
            FormField group = b.Group("grp");
            FormField child = b.Text("kid", value: "b");
            group.AddKid(child);
            FormField push = b.PushButton("push").With("A", new PDict().Set("S", Name.Get("ResetForm"))
                .Set("Fields", new List<object> { "by name", t1, child, 5 }).Set("Flags", 1));
            FormAction a = Action(b, push);
            Assert.Equal(FormActionKind.ResetForm, a.Kind);
            Assert.False(a.Include);
            Assert.Equal(new[] { "by name", "t1", "grp.kid" }, a.Fields.ToArray());
        }

        [Fact]
        public void SubmitFormReadsUrlFlagsAndFields()
        {
            var b = new FormPdfBuilder();
            FormField t1 = b.Text("t1", value: "a");
            FormField push = b.PushButton("push").With("A", new PDict().Set("S", Name.Get("SubmitForm"))
                .Set("F", "http://example.com/submit").Set("Fields", new List<object> { t1 }).Set("Flags", 4 | 8 | 2));
            FormAction a = Action(b, push);
            Assert.Equal(FormActionKind.SubmitForm, a.Kind);
            Assert.Equal("http://example.com/submit", a.Url);
            Assert.True(a.Include);
            Assert.True(a.IncludeNoValueFields);
            Assert.True(a.GetMethod);
            Assert.True(a.ExportFormat);
            Assert.False(a.Xfdf);
            Assert.False(a.SubmitPdf);
            Assert.Equal(new[] { "t1" }, a.Fields.ToArray());
        }

        [Fact]
        public void SubmitFormTakesTheUrlOfAFileSpecification()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push").With("A", new PDict().Set("S", Name.Get("SubmitForm"))
                .Set("F", new PDict().Set("FS", Name.Get("URL")).Set("F", "http://example.com/spec")));
            Assert.Equal("http://example.com/spec", Action(b, push).Url);
        }

        [Fact]
        public void TheMouseDownActionComesBeforeMouseUpAsInPdfJs()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push").With("AA", new PDict()
                .Set("D", new PDict().Set("S", Name.Get("SubmitForm")).Set("F", "http://down"))
                .Set("U", new PDict().Set("S", Name.Get("ResetForm"))));
            Assert.Equal(FormActionKind.SubmitForm, Action(b, push).Kind);

            var c = new FormPdfBuilder();
            FormField push2 = c.PushButton("push").With("AA", new PDict().Set("D", new PDict().Set("S", Name.Get("SubmitForm")).Set("F", "http://down")));
            FormAction a = Action(c, push2);
            Assert.Equal(FormActionKind.SubmitForm, a.Kind);
            Assert.Equal("http://down", a.Url);
        }

        [Fact]
        public void OtherActionTypesAreNone()
        {
            var b = new FormPdfBuilder();
            FormField push = b.PushButton("push").With("A", new PDict().Set("S", Name.Get("URI")).Set("URI", "http://x"));
            Assert.Equal(FormActionKind.None, Action(b, push).Kind);
            var c = new FormPdfBuilder();
            FormField push2 = c.PushButton("push").With("A", new PDict().Set("Type", Name.Get("Action")));
            Assert.Equal(FormActionKind.None, Action(c, push2).Kind);
        }

        [Fact]
        public void ANullDictionaryIsRejected()
        {
            Assert.Throws<System.ArgumentNullException>(() => FormActions.ParseWidget(null));
            Assert.Throws<System.ArgumentNullException>(() => FormActions.Parse(null));
        }
    }
}
