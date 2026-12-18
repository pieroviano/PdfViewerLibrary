using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Tests.Forms.Oracles;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;
using static PdfViewerLibrary.Engine.Tests.Forms.AppearanceTestKit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public partial class AppearanceSpecTests
    {
        private const string ChoiceSuite = AnnotationSpecOracle.ChoiceWidgetSuite;

        private static ChoiceWidgetAnnotation ChoiceWith(FakeXRef xref, Action<FakeXRef, Dict> setup, Ref widgetRef = null)
        {
            Dict fonts;
            Dict d = WidgetDict(xref, "Ch", out fonts);
            if (setup != null) setup(xref, d);
            return Build<ChoiceWidgetAnnotation>(xref, d, null, widgetRef);
        }

        private static List<object> OptAbcd()
        {
            return L(L("A", "a"), L("B", "b"), L("C", "c"), L("D", "d"));
        }

        private static void RegisterChoiceCases()
        {
            const string old = "oldData.data (the /M date replaced by (date))";

            Register(ChoiceSuite, "should render choice for printing", c =>
            {
                ChoiceWidgetAnnotation w = ChoiceWith(new FakeXRef(), null);
                Assert.Equal((string)c.Get("appearance"), Norm(Appearance(w, "a value")));
            });

            Register(ChoiceSuite, "should render choice with multiple selections but one is visible for printing", c =>
            {
                ChoiceWidgetAnnotation w = ChoiceWith(new FakeXRef(), (x, d) => { d.Set("Ff", AnnotationFieldFlag.MultiSelect); d.Set("Opt", OptAbcd()); d.Set("V", L("A")); });
                Assert.Equal((string)c.Get("appearance"), Norm(Appearance(w, new[] { "A", "C" })));
            });

            Register(ChoiceSuite, "should render choice with multiple selections for printing", c =>
            {
                ChoiceWidgetAnnotation w = ChoiceWith(new FakeXRef(), (x, d) => { d.Set("Ff", AnnotationFieldFlag.MultiSelect); d.Set("Opt", OptAbcd()); d.Set("V", L("A")); });
                Assert.Equal((string)c.Get("appearance"), Norm(Appearance(w, new[] { "B", "C" })));
            });

            Register(ChoiceSuite, "should save rotated choice", c =>
            {
                var xref = new FakeXRef();
                ChoiceWidgetAnnotation w = ChoiceWith(xref, (x, d) => { d.Set("Opt", L("A", "B", "C")); d.Set("V", "A"); }, WidgetRef);
                PdfChangeSet changes = SaveWidget(w, "C", xref, 270);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            Register(ChoiceSuite, "should save choice", c =>
            {
                var xref = new FakeXRef();
                ChoiceWidgetAnnotation w = ChoiceWith(xref, (x, d) => { d.Set("Opt", L("A", "B", "C")); d.Set("V", "A"); }, WidgetRef);
                PdfChangeSet changes = SaveWidget(w, "C", xref);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            Register(ChoiceSuite, "should save choice with multiple selections", c =>
            {
                var xref = new FakeXRef();
                ChoiceWidgetAnnotation w = ChoiceWith(xref, (x, d) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.MultiSelect);
                    d.Set("Opt", OptAbcd());
                    d.Set("V", L("A"));
                }, WidgetRef);
                PdfChangeSet changes = SaveWidget(w, new[] { "B", "C" }, xref);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            foreach (int index in new[] { 2, 1 })
            {
                int idx = index;
                Register(ChoiceSuite, "should save the selected option among duplicated export values (issue 22720) [indices [" + idx + "]]", c =>
                {
                    var xref = new FakeXRef();
                    ChoiceWidgetAnnotation w = ChoiceWith(xref, (x, d) =>
                    {
                        d.Set("Ff", AnnotationFieldFlag.Combo);
                        d.Set("Opt", L(L("1", "A"), L("2", "B"), L("1", "C")));
                        d.Set("V", "2");
                    }, WidgetRef);
                    FormValueEntry entry = Entry(w, "1", null, new[] { idx });
                    var changes = new PdfChangeSet(2);
                    w.SaveInto(changes, entry, xref);
                    Assert.Contains((string)c.Get("oldData.data contains"), Serialize(changes, WidgetRef));
                    Assert.Contains((string)c.Get("newData.data contains"), Serialize(changes, FreshRef(changes)));
                });
            }
        }
    }
}
