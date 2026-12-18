using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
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
        private const string ButtonSuite = AnnotationSpecOracle.ButtonWidgetSuite;
        private const string ConstructedSuite = AnnotationSpecOracle.ButtonConstructedSuite;
        private static readonly Ref ButtonRef = Ref.Get(124, 0);

        private static Dict ButtonDict(FakeXRef xref)
        {
            return xref.D("Type", N("Annot"), "Subtype", N("Widget"), "FT", N("Btn"));
        }

        private static StringStream Form(string content, params object[] kv)
        {
            return new StringStream(content, new Dict());
        }

        // The "Checked" (0.1 0.2 0.3 rg) and "Off" (0.3 0.2 0.1 rg) streams of the print cases.
        private static void CheckedUnchecked(FakeXRef xref, Dict d)
        {
            Dict checkedDict = xref.D("BBox", L(0, 0, 8, 8), "FormType", 1, "Matrix", L(1, 0, 0, 1, 0, 0));
            var checkedStream = new StringStream("0.1 0.2 0.3 rg", checkedDict);
            var uncheckedStream = new StringStream("0.3 0.2 0.1 rg", new Dict());
            d.Set("AP", xref.D("N", xref.D("Checked", checkedStream, "Off", uncheckedStream)));
        }

        private static ButtonWidgetAnnotation ButtonWith(FakeXRef xref, Action<FakeXRef, Dict> setup, Ref widgetRef = null, Dict acroForm = null)
        {
            Dict d = ButtonDict(xref);
            if (setup != null) setup(xref, d);
            return Build<ButtonWidgetAnnotation>(xref, d, acroForm, widgetRef ?? ButtonRef);
        }

        private static string ArgsJson(object[] args)
        {
            return Json(args);
        }

        private static void AssertThreeOps(OracleCase c, string prefix, OperatorList list, string annotationId, bool unchecked_)
        {
            Assert.Equal((int)c.Get(prefix + ".argsArray.length"), list.ArgsArray.Count);
            Assert.Equal((string)c.Get(prefix + ".fnArray"), OpNames(list));
            string expected0 = (string)c.Get(prefix + ".argsArray[0]");
            // The engine has no own-canvas flag: compare the id, the rect and the matrices.
            object[] a0 = list.ArgsArray[0];
            Assert.Equal(expected0, Json(new object[] { a0[0], a0[1], a0[2], a0[3], a0[4] }));
            Assert.Equal((string)c.Get(prefix + ".argsArray[1]"), ArgsJson(list.ArgsArray[1]));
        }

        private static void RegisterButtonCases()
        {
            const string old = "oldData.data (the /M date replaced by (date))";

            Register(ButtonSuite, "should render checkbox with fallback font for printing", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    Dict checkedDict = x.D("BBox", L(0, 0, 8, 8), "FormType", 1, "Matrix", L(1, 0, 0, 1, 0, 0));
                    d.Set("AP", x.D("N", x.D("Checked", new StringStream("/ 12 Tf (4) Tj", checkedDict), "Off", new StringStream("", new Dict()))));
                });
                Entry(w, true);
                OperatorList list = OpList(w);
                Assert.Equal((int)c.Get("opList.argsArray.length"), list.ArgsArray.Count);
                Assert.Equal((string)c.Get("opList.fnArray"), OpNames(list));
                Assert.Equal((string)c.Get("opList.argsArray[0]"), Json(list.ArgsArray[0].Take(5).ToArray()));
                var glyphs = (System.Collections.IList)list.ArgsArray[3][0];
                Assert.Equal((string)c.Get("opList.argsArray[3][0][0].unicode"), UnicodeOf(glyphs[0]));
            });

            Register(ButtonSuite, "should synthesize a checked appearance for checkboxes without an /AP", c =>
            {
                ButtonWidgetAnnotation w = ButtonWith(new FakeXRef(), (x, d) =>
                {
                    d.Set("V", N("Checked"));
                    d.Set("Rect", L(0, 0, 20, 20));
                });
                Assert.Equal((bool)c.Get("annotation.data.checkBox"), w.CheckBox);
                Assert.Equal((string)c.Get("annotation.data.exportValue"), w.ExportValue);
                OperatorList list = OpList(w, RenderingIntent.Display);
                Assert.Equal((string)c.Get("opList.fnArray[0]"), OpName(list.FnArray[0]));
                Assert.Equal((string)c.Get("opList.fnArray.at(-1)"), OpName(list.FnArray[list.FnArray.Count - 1]));
                Assert.Equal((bool)c.Get("opList.fnArray contains showText"), HasFn(list, Ops.ShowText));
                Assert.Equal((string)c.Get("opList.argsArray[0].id"), (string)list.ArgsArray[0][0]);
            });

            foreach (bool radio in new[] { false, true })
            {
                bool isRadio = radio;
                string kind = isRadio ? "radio buttons" : "checkboxes";
                string key = isRadio ? "should render radio buttons for printing" : "should render checkboxes for printing";
                Register(ButtonSuite, key, c =>
                {
                    ButtonWidgetAnnotation w = ButtonWith(new FakeXRef(), (x, d) =>
                    {
                        CheckedUnchecked(x, d);
                        if (isRadio) d.Set("Ff", AnnotationFieldFlag.Radio);
                    });
                    Entry(w, true);
                    AssertThreeOps(c, "opList1", OpList(w), "124R", false);
                    Entry(w, false);
                    AssertThreeOps(c, "opList2", OpList(w), "124R", true);
                });
                string keyNormal = isRadio ? "should render radio buttons for printing using normal appearance" : "should render checkboxes for printing using normal appearance";
                Register(ButtonSuite, keyNormal, c =>
                {
                    ButtonWidgetAnnotation w = ButtonWith(new FakeXRef(), (x, d) =>
                    {
                        CheckedUnchecked(x, d);
                        if (isRadio)
                        {
                            d.Set("Ff", AnnotationFieldFlag.Radio);
                            d.Set("AS", N("Off"));
                        }
                        else d.Set("AS", N("Checked"));
                    });
                    AssertThreeOps(c, "opList", OpList(w), "124R", isRadio);
                });
            }

            Register(ButtonSuite, "should render checkboxes for printing twice", c =>
            {
                ButtonWidgetAnnotation w = ButtonWith(new FakeXRef(), (x, d) => { CheckedUnchecked(x, d); d.Set("AS", N("Off")); }, Ref.Get(1249, 0));
                Entry(w, true);
                for (int i = 0; i < 2; i++)
                {
                    OperatorList list = OpList(w);
                    Assert.Equal((int)c.Get("opList.argsArray.length (both times)"), list.ArgsArray.Count);
                    Assert.Equal((string)c.Get("opList.fnArray (both times)"), OpNames(list));
                    Assert.Equal((string)c.Get("opList.argsArray[0] (both times)"), Json(list.ArgsArray[0].Take(5).ToArray()));
                    Assert.Equal((string)c.Get("opList.argsArray[1] (both times)"), ArgsJson(list.ArgsArray[1]));
                }
            });

            RegisterButtonSaveCases(old);
            RegisterConstructedCases();

            Skip(ButtonSuite, "should handle push buttons", "field data");
        }

        private static void RegisterButtonSaveCases(string old)
        {
            Register(ButtonSuite, "should save checkboxes", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    d.Set("AP", x.D("N", x.D("Checked", Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                    d.Set("V", N("Off"));
                }, WidgetRef);
                PdfChangeSet changes = SaveWidget(w, true, xref);
                Assert.Equal((string)c.Get(old), Serialize(changes, WidgetRef));
                changes = SaveWidget(w, false, xref);
                Assert.Equal((int)c.Get("changes.size after value false"), changes.Count);
            });

            Register(ButtonSuite, "should save rotated checkboxes", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    d.Set("AP", x.D("N", x.D("Checked", Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                    d.Set("V", N("Off"));
                }, WidgetRef);
                PdfChangeSet changes = SaveWidget(w, true, xref, 180);
                Assert.Equal((string)c.Get(old), Serialize(changes, WidgetRef));
                changes = SaveWidget(w, false, xref);
                Assert.Equal((int)c.Get("changes.size after value false"), changes.Count);
            });

            Register(ButtonSuite, "should save checkboxes with Opt export values", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    d.Set("AP", x.D("N", x.D("CheckedState", Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                    d.Set("V", N("Off"));
                    d.Set("Opt", L("I Agree to terms"));
                }, WidgetRef);
                Assert.Equal((string)c.Get("annotation.data.exportValue"), w.ExportValue);
                PdfChangeSet changes = SaveWidget(w, true, xref);
                Assert.Equal((string)c.Get("data.data (the /M date replaced by (date))"), Serialize(changes, WidgetRef));
            });

            Action<Action<FakeXRef, Dict, Dict>, OracleCase, string> radio = (setup, c, parentKey) =>
            {
                var xref = new FakeXRef();
                Ref parentRef = Ref.Get(456, 0);
                Dict parent = xref.D();
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Radio);
                    d.Set("AP", x.D("N", x.D(parentKey, Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                    d.Set("Parent", parentRef);
                    setup(x, d, parent);
                }, WidgetRef);
                xref.Add(456, parent);
                var changes = new PdfChangeSet(2);
                w.SaveInto(changes, Entry(w, true), xref);
                Assert.Equal((int)c.Get("data.length"), changes.Count);
                Assert.Equal((string)c.Get("radioData.data (the /M date replaced by (date))"), Serialize(changes, WidgetRef, 2, 123, 456));
                Assert.Equal((string)c.Get("parentData.data"), Serialize(changes, parentRef, 2, 123, 456));
            };

            Register(ButtonSuite, "should save radio buttons", c =>
            {
                radio((x, d, p) =>
                {
                    p.Set("V", N("Off"));
                    p.Set("Kids", L(WidgetRef));
                    p.Set("T", "RadioGroup");
                }, c, "Checked");
                // After the value false nothing changes.
                var xref = new FakeXRef();
                Ref parentRef = Ref.Get(456, 0);
                Dict parent = xref.D("V", N("Off"), "Kids", L(WidgetRef), "T", "RadioGroup");
                ButtonWidgetAnnotation w = ButtonWith(xref, (x, d) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Radio);
                    d.Set("Parent", parentRef);
                    d.Set("AP", x.D("N", x.D("Checked", Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                }, WidgetRef);
                xref.Add(456, parent);
                Assert.Equal((int)c.Get("changes.size after value false"), SaveWidget(w, false, xref).Count);
            });

            Register(ButtonSuite, "should save radio buttons with Opt export values", c =>
            {
                radio((x, d, p) =>
                {
                    p.Set("V", N("Off"));
                    p.Set("Kids", L(WidgetRef));
                    p.Set("T", "RadioGroup");
                    p.Set("Opt", L("I Agree to terms"));
                }, c, "CheckedState");
            });

            Register(ButtonSuite, "should save radio buttons without a field value", c =>
            {
                radio((x, d, p) =>
                {
                    p.Set("Kids", L(WidgetRef));
                    p.Set("T", "RadioGroup");
                }, c, "Checked");
            });

            Register(ButtonSuite, "should save nothing", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = ButtonWith(xref, null, WidgetRef);
                var changes = new PdfChangeSet(2);
                w.SaveInto(changes, null, xref);
                Assert.Equal((int)c.Get("changes.size"), changes.Count);
            });
        }

        private static void RegisterConstructedCases()
        {
            Func<FakeXRef, Action<Dict, Dict>, Dict, ButtonWidgetAnnotation> make = (xref, setup, acroForm) =>
            {
                Dict mk = xref.D();
                return ButtonWith(xref, (x, d) =>
                {
                    d.Set("Rect", L(0, 0, 20, 20));
                    d.Set("V", N("Checked"));
                    d.Set("MK", mk);
                    setup(d, mk);
                }, ButtonRef, acroForm);
            };

            Action<FakeXRef, Dict> setAppearances = (x, d) =>
            {
                Dict box = x.D("BBox", L(0, 0, 8, 8));
                Dict box2 = x.D("BBox", L(0, 0, 8, 8));
                d.Set("AP", x.D("N", x.D("Checked", new StringStream("0.1 0.2 0.3 rg", box), "Off", new StringStream("0.3 0.2 0.1 rg", box2))));
            };

            Register(ConstructedSuite, "should use the /MK /CA mark for checkboxes without an /AP", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = make(xref, (d, mk) => mk.Set("CA", "8"), null);
                Assert.Equal((string[])c.Get("getMarks(await getOpList(annotation))"), MarkOf(OpList(w)).ToArray());
            });

            Register(ConstructedSuite, "should construct the appearances when NeedAppearances is set (bug 2084610)", c =>
            {
                foreach (int flags in new[] { 0, AnnotationFieldFlag.Radio })
                {
                    var xref = new FakeXRef();
                    int ff = flags;
                    ButtonWidgetAnnotation w = make(xref, (d, mk) =>
                    {
                        setAppearances(xref, d);
                        mk.Set("CA", "H");
                        mk.Set("BG", L(1, 1, 0));
                        d.Set("DA", "/ZaDb 0 Tf 1 0 0 rg");
                        d.Set("AS", N("Checked"));
                        d.Set("Ff", ff);
                    }, xref.D("Fields", L(), "NeedAppearances", true));
                    OperatorList list = OpList(w);
                    Assert.Equal((bool)c.Get("opList.argsArray contains [\"#1a334c\"] (both flags)"), HasColor(list, "#1a334c"));
                    Assert.Equal((bool)c.Get("opList.argsArray contains [\"#ffff00\"] (/MK /BG) (both flags)"), HasColor(list, "#ffff00"));
                    Assert.Equal((bool)c.Get("opList.argsArray contains [\"#ff0000\"] (/DA mark color) (both flags)"), HasColor(list, "#ff0000"));
                    Assert.Equal((string[])c.Get("getMarks(opList) (both flags)"), MarkOf(list).ToArray());

                    Entry(w, false);
                    OperatorList off = OpList(w);
                    Assert.Equal((bool)c.Get("uncheckedOpList (value false) contains [\"#4c331a\"] (both flags)"), HasColor(off, "#4c331a"));
                    Assert.Equal((bool)c.Get("uncheckedOpList (value false) contains [\"#ffff00\"] (both flags)"), HasColor(off, "#ffff00"));
                    Assert.Equal((bool)c.Get("uncheckedOpList (value false) fnArray contains showText (both flags)"), HasFn(off, Ops.ShowText));

                    var xref2 = new FakeXRef();
                    ButtonWidgetAnnotation plain = make(xref2, (d, mk) =>
                    {
                        setAppearances(xref2, d);
                        mk.Set("CA", "H");
                        mk.Set("BG", L(1, 1, 0));
                        d.Set("DA", "/ZaDb 0 Tf 1 0 0 rg");
                        d.Set("AS", N("Checked"));
                        d.Set("Ff", ff);
                    }, null);
                    OperatorList stored = OpList(plain);
                    Assert.Equal((bool)c.Get("without NeedAppearances: opList.fnArray contains showText"), HasFn(stored, Ops.ShowText));
                    Assert.Equal((bool)c.Get("without NeedAppearances: opList.argsArray contains [\"#1a334c\"]"), HasColor(stored, "#1a334c"));
                }
            });

            Register(ConstructedSuite, "should not draw a zero width border in a constructed appearance", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = make(xref, (d, mk) => mk.Set("BC", L(1, 0, 0)), xref.D("Fields", L(), "NeedAppearances", true));
                Assert.Equal((bool)c.Get("default: opList.argsArray contains [\"#ff0000\"]"), HasColor(OpList(w), "#ff0000"));

                var xref2 = new FakeXRef();
                ButtonWidgetAnnotation zero = make(xref2, (d, mk) =>
                {
                    mk.Set("BC", L(1, 0, 0));
                    d.Set("BS", xref2.D("W", 0));
                }, xref2.D("Fields", L(), "NeedAppearances", true));
                OperatorList list = OpList(zero);
                Assert.Equal((bool)c.Get("W 0: opList.argsArray contains [\"#ff0000\"]"), HasColor(list, "#ff0000"));
                Assert.Equal((bool)c.Get("W 0: opList.fnArray contains showText (only the border is dropped)"), HasFn(list, Ops.ShowText));
            });

            Register(ConstructedSuite, "should construct round radio buttons with the circle style", c =>
            {
                foreach (bool star in new[] { false, true })
                {
                    foreach (bool value in new[] { true, false })
                    {
                        var xref = new FakeXRef();
                        ButtonWidgetAnnotation w = make(xref, (d, mk) =>
                        {
                            setAppearances(xref, d);
                            mk.Set("BG", L(0, 0, 1));
                            if (star) mk.Set("CA", "H");
                            d.Set("Ff", AnnotationFieldFlag.Radio);
                        }, xref.D("Fields", L(), "NeedAppearances", true));
                        Entry(w, value);
                        OperatorList list = OpList(w);
                        bool curved = HasCurve(list);
                        Assert.Equal((bool)c.Get(star ? "star mark (CA H), value true and false: path ops contain DrawOPS.curveTo" : "default disc mark, value true and false: path ops contain DrawOPS.curveTo"), curved);
                    }
                }
            });

            Register(ConstructedSuite, "should keep the /MK /CA mark when saving and reloading checkboxes", c =>
            {
                var xref = new FakeXRef();
                ButtonWidgetAnnotation w = make(xref, (d, mk) =>
                {
                    d.Set("AP", xref.D("N", xref.D("Checked", Ref.Get(314, 0), "Off", Ref.Get(271, 0))));
                    d.Set("V", N("Off"));
                    mk.Set("CA", "H");
                    mk.Set("BG", L(1));
                }, null);
                // make() works on ref 124; the saved dictionary is reloaded as a new widget.
                var changes = new PdfChangeSet(2);
                w.SaveInto(changes, Entry(w, true), xref);
                string saved = Serialize(changes, ButtonRef, 2, 124);
                Assert.Contains((string)c.Get("saved data contains"), saved);

                var xref2 = new FakeXRef();
                Dict reloaded = (Dict)changes.Get(ButtonRef).Value;
                Dict copy = xref2.D();
                foreach (KeyValuePair<string, object> kv in reloaded.GetRawEntries()) copy.Set(kv.Key, kv.Value);
                copy.Set("AP", null);
                copy.Delete("AP");
                copy.Delete("AS");
                ButtonWidgetAnnotation again = Build<ButtonWidgetAnnotation>(xref2, copy, null, ButtonRef);
                Assert.Equal((string[])c.Get("getMarks(await getOpList(savedAnnotation))"), MarkOf(OpList(again)).ToArray());
            });
        }

        private static bool HasCurve(OperatorList list)
        {
            for (int i = 0; i < list.FnArray.Count; i++)
            {
                if (list.FnArray[i] != Ops.ConstructPath) continue;
                var outer = (System.Collections.IList)list.ArgsArray[i][1];
                var path = (System.Collections.IList)outer[0];
                int[] argsCount = { 2, 2, 6, 4, 0 };
                for (int p = 0; p < path.Count; p += 1 + argsCount[Convert.ToInt32(path[p])])
                {
                    if (Convert.ToInt32(path[p]) == DrawOps.CurveTo) return true;
                }
                return false;
            }
            return false;
        }
    }
}
