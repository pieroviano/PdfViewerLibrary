// Oracle tables ported from pdf.js test/unit/annotation_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Suite "ChoiceWidgetAnnotation". Left out: Jasmine/async plumbing, worker mocks and XRefMock construction.
namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    public static partial class AnnotationSpecOracle
    {
        public const string ChoiceWidgetSuite = "ChoiceWidgetAnnotation";

        /// <summary>The "options" value of the choice suites: { exportValue, displayValue } pairs.</summary>
        public sealed class ChoiceOption
        {
            public string ExportValue;
            public string DisplayValue;
            public ChoiceOption(string export, string display) { ExportValue = export; DisplayValue = display; }
            public override string ToString() { return ExportValue + "=" + DisplayValue; }
            public override bool Equals(object o)
            {
                ChoiceOption x = o as ChoiceOption;
                return x != null && x.ExportValue == ExportValue && x.DisplayValue == DisplayValue;
            }
            public override int GetHashCode() { return (ExportValue ?? "").GetHashCode() ^ (DisplayValue ?? "").GetHashCode(); }
        }

        private static string Lines(params string[] lines) { return string.Join("\n", lines); }

        private static void AddChoiceWidgetCases()
        {
            string suite = ChoiceWidgetSuite;
            Setup(suite,
                "choiceWidgetDict = new Dict(); Type /Annot, Subtype /Widget, FT /Ch",
                "helvDict: BaseFont /Helvetica, Type /Font, Subtype /Type1; fontRef = 314 0 R (fontRefObj)",
                "resourceDict = << /Font << /Helv 314 0 R >> >>",
                "choiceWidgetDict.set(\"DA\", \"/Helv 5 Tf\"); choiceWidgetDict.set(\"DR\", resourceDict); choiceWidgetDict.set(\"Rect\", [0, 0, 32, 10]);");

            Add(suite, "should handle missing option arrays",
                In("choiceWidgetRef = Ref.get(122, 0);"),
                "data.annotationType", "WIDGET",
                "data.options", new ChoiceOption[0]);

            Add(suite, "should handle option arrays with array elements",
                In("optionBarRef = 20 0 R -> \"Bar\"; optionOneRef = 10 0 R -> [\"bar_export\", optionBarRef];",
                   "choiceWidgetDict.set(\"Opt\", [[\"foo_export\", \"Foo\"], optionOneRef]);"),
                "data.annotationType", "WIDGET",
                "data.options", new[] { new ChoiceOption("foo_export", "Foo"), new ChoiceOption("bar_export", "Bar") });

            Add(suite, "should handle option arrays with string elements",
                In("optionBarRef = 10 0 R -> \"Bar\"; choiceWidgetDict.set(\"Opt\", [\"Foo\", optionBarRef]);"),
                "data.annotationType", "WIDGET",
                "data.options", new[] { new ChoiceOption("Foo", "Foo"), new ChoiceOption("Bar", "Bar") });

            Add(suite, "should handle inherited option arrays (issue 8094)",
                In("parentDict.set(\"Opt\", [[\"Value1\", \"Description1\"], [\"Value2\", \"Description2\"]]);", "choiceWidgetDict.set(\"Parent\", parentDict);"),
                "data.annotationType", "WIDGET",
                "data.options", new[] { new ChoiceOption("Value1", "Description1"), new ChoiceOption("Value2", "Description2") });

            Add(suite, "should decode form values",
                In("const encodedString = \"\\xFE\\xFF\\x00F\\x00o\\x00o\";  // UTF-16BE with BOM, \"Foo\"",
                   "choiceWidgetDict.set(\"Opt\", [encodedString]); choiceWidgetDict.set(\"V\", encodedString); choiceWidgetDict.set(\"DV\", Name.get(\"foo\"));"),
                "data.annotationType", "WIDGET",
                "data.fieldValue", new[] { "Foo" },
                "data.defaultFieldValue", "foo",
                "data.options", new[] { new ChoiceOption("Foo", "Foo") });

            Add(suite, "should convert the field value to an array [V null]",
                In("choiceWidgetDict.set(\"V\", null);"),
                "data.annotationType", "WIDGET", "data.fieldValue", new string[0]);
            Add(suite, "should convert the field value to an array [V \"Foo\"]",
                In("choiceWidgetDict.set(\"V\", \"Foo\");"),
                "data.annotationType", "WIDGET", "data.fieldValue", new[] { "Foo" });
            Add(suite, "should convert the field value to an array [V [\"Foo\", \"Bar\"]]",
                In("choiceWidgetDict.set(\"V\", [\"Foo\", \"Bar\"]);"),
                "data.annotationType", "WIDGET", "data.fieldValue", new[] { "Foo", "Bar" });

            Add(suite, "should read the indices from the parent field (issue 22720)",
                In("parentDict: T (choice), Opt [(A) (B) (A)], V (A), I [2]; choiceWidgetDict.set(\"Parent\", parentDict);"),
                "data.selectedIndices", new[] { 2 });

            Add(suite, "should handle unknown flags",
                In("(the beforeEach dictionary, nothing else)"),
                "data.annotationType", "WIDGET",
                "data.readOnly", false,
                "data.hidden", false,
                "data.combo", false,
                "data.multiSelect", false);

            Add(suite, "should not set invalid flags",
                In("choiceWidgetDict.set(\"Ff\", \"readonly\");"),
                "data.annotationType", "WIDGET",
                "data.readOnly", false,
                "data.hidden", false,
                "data.combo", false,
                "data.multiSelect", false);

            Add(suite, "should set valid flags",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.READONLY + AnnotationFieldFlag.COMBO + AnnotationFieldFlag.MULTISELECT);  // 1 + 131072 + 2097152"),
                "data.annotationType", "WIDGET",
                "data.readOnly", true,
                "data.hidden", false,
                "data.combo", true,
                "data.multiSelect", true);

            Add(suite, "should render choice for printing",
                In("annotationStorage.set(annotation.data.id, { value: \"a value\" });  // no /Opt, no /V"),
                "appearance", Lines("/Tx BMC q", "1 1 32 10 re W n", "BT", "/Helv 5 Tf", "1 0 0 1 0 10 Tm", "ET Q EMC"));

            const string optAbcd = "choiceWidgetDict.set(\"Opt\", [[\"A\", \"a\"], [\"B\", \"b\"], [\"C\", \"c\"], [\"D\", \"d\"]]);";

            Add(suite, "should render choice with multiple selections but one is visible for printing",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTISELECT);", optAbcd, "choiceWidgetDict.set(\"V\", [\"A\"]);",
                   "annotationStorage.set(annotation.data.id, { value: [\"A\", \"C\"] });"),
                "appearance",
                Lines("/Tx BMC q", "1 1 32 10 re W n", "0.600006 0.756866 0.854904 rg", "1 3.25 32 6.75 re f", "BT", "/Helv 5 Tf",
                      "1 0 0 1 0 10 Tm", "2 -5.88 Td (a) Tj", "0 -6.75 Td (b) Tj", "ET Q EMC"));

            Add(suite, "should render choice with multiple selections for printing",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTISELECT);", optAbcd, "choiceWidgetDict.set(\"V\", [\"A\"]);",
                   "annotationStorage.set(annotation.data.id, { value: [\"B\", \"C\"] });"),
                "appearance",
                Lines("/Tx BMC q", "1 1 32 10 re W n", "0.600006 0.756866 0.854904 rg", "1 3.25 32 6.75 re f", "1 -3.5 32 6.75 re f", "BT", "/Helv 5 Tf",
                      "1 0 0 1 0 10 Tm", "2 -5.88 Td (b) Tj", "0 -6.75 Td (c) Tj", "ET Q EMC"));

            Add(suite, "should save rotated choice",
                In("choiceWidgetDict.set(\"Opt\", [\"A\", \"B\", \"C\"]);", "choiceWidgetDict.set(\"V\", \"A\");", "choiceWidgetRef = Ref.get(123, 0);",
                   "annotationStorage.set(annotation.data.id, { value: \"C\", rotation: 270 });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Ch /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /Opt [(A) (B) (C)] /V (C) /MK << /R 270>> /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                Lines("2 0 obj",
                      "<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 10 32] /Matrix [0 -1 1 0 0 10] /Length 170>> stream",
                      "/Tx BMC q", "1 1 10 32 re W n", "0.600006 0.756866 0.854904 rg", "1 11.75 10 6.75 re f", "BT", "/Helv 5 Tf", "1 0 0 1 0 32 Tm",
                      "2 -5.88 Td (A) Tj", "0 -6.75 Td (B) Tj", "0 -6.75 Td (C) Tj", "ET Q EMC", "endstream", "endobj\n"));

            Add(suite, "should save choice",
                In("choiceWidgetDict.set(\"Opt\", [\"A\", \"B\", \"C\"]);", "choiceWidgetDict.set(\"V\", \"A\");", "choiceWidgetRef = Ref.get(123, 0);",
                   "annotationStorage.set(annotation.data.id, { value: \"C\" });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Ch /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /Opt [(A) (B) (C)] /V (C) /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                Lines("2 0 obj",
                      "<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 32 10] /Length 133>> stream",
                      "/Tx BMC q", "1 1 32 10 re W n", "0.600006 0.756866 0.854904 rg", "1 3.25 32 6.75 re f", "BT", "/Helv 5 Tf", "1 0 0 1 0 10 Tm",
                      "2 -5.88 Td (C) Tj", "ET Q EMC", "endstream", "endobj\n"));

            Add(suite, "should save the selected option among duplicated export values (issue 22720) [indices [2]]",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMBO);", "choiceWidgetDict.set(\"Opt\", [[\"1\", \"A\"], [\"2\", \"B\"], [\"1\", \"C\"]]);",
                   "choiceWidgetDict.set(\"V\", \"2\");", "annotationStorage.set(annotation.data.id, { value: \"1\", indices: [2] });  // stale indices which don't match the value are ignored"),
                "oldData.data contains", "/V (1) /I [2]",
                "newData.data contains", "(C) Tj");
            Add(suite, "should save the selected option among duplicated export values (issue 22720) [indices [1]]",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMBO);", "choiceWidgetDict.set(\"Opt\", [[\"1\", \"A\"], [\"2\", \"B\"], [\"1\", \"C\"]]);",
                   "choiceWidgetDict.set(\"V\", \"2\");", "annotationStorage.set(annotation.data.id, { value: \"1\", indices: [1] });  // stale indices which don't match the value are ignored"),
                "oldData.data contains", "/V (1) /AP",
                "newData.data contains", "(A) Tj");

            Add(suite, "should save choice with multiple selections",
                In("choiceWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTISELECT);", optAbcd, "choiceWidgetDict.set(\"V\", [\"A\"]);", "choiceWidgetRef = Ref.get(123, 0);",
                   "annotationStorage.set(annotation.data.id, { value: [\"B\", \"C\"] });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Ch /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /Ff 2097152 /Opt [[(A) (a)] [(B) (b)] [(C) (c)] [(D) (d)]] /V [(B) (C)] /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                Lines("2 0 obj",
                      "<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 32 10] /Length 171>> stream",
                      "/Tx BMC q", "1 1 32 10 re W n", "0.600006 0.756866 0.854904 rg", "1 3.25 32 6.75 re f", "1 -3.5 32 6.75 re f", "BT", "/Helv 5 Tf",
                      "1 0 0 1 0 10 Tm", "2 -5.88 Td (b) Tj", "0 -6.75 Td (c) Tj", "ET Q EMC", "endstream", "endobj\n"));
        }
    }
}
