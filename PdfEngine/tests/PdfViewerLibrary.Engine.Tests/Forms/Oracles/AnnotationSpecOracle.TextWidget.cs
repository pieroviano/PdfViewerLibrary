// Oracle tables ported from pdf.js test/unit/annotation_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Suite "TextWidgetAnnotation". Left out: Jasmine/async plumbing, worker mocks and XRefMock construction.
using System.Text;

namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    public static partial class AnnotationSpecOracle
    {
        public const string TextWidgetSuite = "TextWidgetAnnotation";

        /// <summary>The Japanese sample text of the spec as UTF-16BE code units, one char per byte (the spec's utf16String).</summary>
        public const string Utf16Konnichiwa = "\u0030\u0053\u0030\u0093\u0030\u006b\u0030\u0061\u0030\u006f\u004e\u0016\u0075\u004c\u0030\u006e";

        /// <summary>The spec's sample text "こんにちは世界の".</summary>
        public const string Konnichiwa = "\u3053\u3093\u306b\u3061\u306f\u4e16\u754c\u306e";

        private static string Repeat(string s, int n)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++) sb.Append(s);
            return sb.ToString();
        }

        private static void AddTextWidgetCases()
        {
            string suite = TextWidgetSuite;
            Setup(suite,
                "textWidgetDict = new Dict(); Type /Annot, Subtype /Widget, FT /Tx",
                "helvDict: BaseFont /Helvetica, Type /Font, Subtype /Type1; stored as object 314 0 (helvRefObj)",
                "gothDict: BaseFont /MSGothic, Type /Font, Subtype /Type0, Encoding /UniJIS-UTF16-H, Name /MSGothic, DescendantFonts [CIDFontType2 MSGothic, CIDSystemInfo Adobe/Japan1/5, FontDescriptor FontName /MSGothic CapHeight 680]; stored as object 159 0 (gothRefObj)",
                "resourceDict = << /Font << /Helv 314 0 R >> >>",
                "textWidgetDict.set(\"DA\", \"/Helv 5 Tf\"); textWidgetDict.set(\"DR\", resourceDict); textWidgetDict.set(\"Rect\", [0, 0, 32, 10]);");

            Add(suite, "should handle unknown text alignment, maximum length and flags",
                In("(the beforeEach dictionary, nothing else)"),
                "data.annotationType", "WIDGET",
                "data.textAlignment", null,
                "data.maxLen", 0,
                "data.readOnly", false,
                "data.hidden", false,
                "data.multiLine", false,
                "data.comb", false);

            // The loop over [undefined, "", "saved"]: one case each.
            string[] keepInput =
            {
                "parent.set(\"FT\", textWidgetDict.get(\"FT\")); parent.set(\"DV\", \"default\");",
                "textWidgetDict.delete(\"FT\"); textWidgetDict.set(\"Parent\", parent);",
                "acroForm.set(\"NeedAppearances\", true);",
            };
            Add(suite, "should keep the current and default text values separate (issue 22602) [V unset]",
                In(keepInput),
                "field.value", "", "field.defaultValue", "default",
                "opList.fnArray contains beginAnnotation", true, "opList.fnArray includes showText", false);
            Add(suite, "should keep the current and default text values separate (issue 22602) [V = \"\"]",
                In(keepInput[0], keepInput[1], keepInput[2], "parent.set(\"V\", \"\");"),
                "field.value", "", "field.defaultValue", "default",
                "opList.fnArray contains beginAnnotation", true, "opList.fnArray includes showText", false);
            Add(suite, "should keep the current and default text values separate (issue 22602) [V = \"saved\"]",
                In(keepInput[0], keepInput[1], keepInput[2], "parent.set(\"V\", \"saved\");"),
                "field.value", "saved", "field.defaultValue", "default",
                "opList.fnArray contains beginAnnotation", true, "opList.fnArray includes showText", true);

            Add(suite, "should not set invalid text alignment, maximum length and flags",
                In("textWidgetDict.set(\"Q\", \"center\");", "textWidgetDict.set(\"MaxLen\", \"five\");", "textWidgetDict.set(\"Ff\", \"readonly\");"),
                "data.annotationType", "WIDGET",
                "data.textAlignment", null,
                "data.maxLen", 0,
                "data.readOnly", false,
                "data.hidden", false,
                "data.multiLine", false,
                "data.comb", false);

            Add(suite, "should set valid text alignment, maximum length and flags",
                In("textWidgetDict.set(\"Q\", 1);", "textWidgetDict.set(\"MaxLen\", 20);",
                   "textWidgetDict.set(\"Ff\", AnnotationFieldFlag.READONLY + AnnotationFieldFlag.MULTILINE);  // 1 + 4096"),
                "data.annotationType", "WIDGET",
                "data.textAlignment", 1,
                "data.maxLen", 20,
                "data.readOnly", true,
                "data.hidden", false,
                "data.multiLine", true);

            Add(suite, "should inherit text alignment from acroform",
                In("annotationGlobals.acroForm = new Dict(); annotationGlobals.acroForm.set(\"Q\", 2);"),
                "data.annotationType", "WIDGET",
                "data.textAlignment", 2);

            Add(suite, "should not inherit text alignment from acroform if field has its own",
                In("annotationGlobals.acroForm.set(\"Q\", 2);", "textWidgetDict.set(\"Q\", 0);"),
                "data.annotationType", "WIDGET",
                "data.textAlignment", 0);

            Add(suite, "should reject comb fields without a maximum length",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMB);  // 1 << 24"),
                "data.annotationType", "WIDGET",
                "data.comb", false);

            Add(suite, "should accept comb fields with a maximum length",
                In("textWidgetDict.set(\"MaxLen\", 20);", "textWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMB);"),
                "data.annotationType", "WIDGET",
                "data.comb", true);

            // The loop: flags = COMB + MULTILINE + PASSWORD + FILESELECT, then remove FILESELECT, PASSWORD, MULTILINE.
            Add(suite, "should only accept comb fields when the flags are valid [COMB+MULTILINE+PASSWORD+FILESELECT]",
                In("textWidgetDict.set(\"MaxLen\", 20);", "textWidgetDict.set(\"Ff\", (1 << 24) + (1 << 12) + (1 << 13) + (1 << 20));"),
                "data.comb", false);
            Add(suite, "should only accept comb fields when the flags are valid [COMB+MULTILINE+PASSWORD]",
                In("textWidgetDict.set(\"MaxLen\", 20);", "textWidgetDict.set(\"Ff\", (1 << 24) + (1 << 12) + (1 << 13));"),
                "data.comb", false);
            Add(suite, "should only accept comb fields when the flags are valid [COMB+MULTILINE]",
                In("textWidgetDict.set(\"MaxLen\", 20);", "textWidgetDict.set(\"Ff\", (1 << 24) + (1 << 12));"),
                "data.comb", false);
            Add(suite, "should only accept comb fields when the flags are valid [COMB]",
                In("textWidgetDict.set(\"MaxLen\", 20);", "textWidgetDict.set(\"Ff\", 1 << 24);"),
                "data.comb", true);

            Add(suite, "should render regular text for printing",
                In("annotationStorage.set(annotation.data.id, { value: \"test\\\\print\" });  // test<backslash>print"),
                "appearance", "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 3.72 Td (test\\\\print) Tj ET Q EMC");

            Add(suite, "should render fixed-size text in a narrow field for printing",
                In("textWidgetDict.set(\"Rect\", [0, 0, 4, 10]);", "annotationStorage.set(annotation.data.id, { value: \"i\" });"),
                "appearance", "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 3.72 Td (i) Tj ET Q EMC");

            Add(suite, "should render regular text in Japanese for printing",
                In("textWidgetDict.get(\"DR\").get(\"Font\").set(\"Goth\", gothRefObj.ref);", "textWidgetDict.set(\"DA\", \"/Goth 5 Tf\");",
                   "annotationStorage.set(annotation.data.id, { value: \"こんにちは世界の\" });"),
                "appearance", "/Tx BMC q BT /Goth 5 Tf 1 0 0 1 0 0 Tm 2 3.38 Td (" + Utf16Konnichiwa + ") Tj ET Q EMC");

            Add(suite, "should render regular text for printing using normal appearance",
                In("appearanceStatesDict.set(\"N\", new StringStream(\"0.1 0.2 0.3 rg\", new Dict()));", "textWidgetDict.set(\"AP\", appearanceStatesDict);",
                   "getOperatorList(partialEvaluator, task, RenderingIntentFlag.PRINT, new Map())"),
                "opList.argsArray.length", 3,
                "opList.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList.argsArray[0]", "[\"271R\", [0, 0, 32, 10], [1, 0, 0, 1, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList.argsArray[1]", "[\"#1a334c\"]");

            Add(suite, "should render auto-sized text for printing",
                In("textWidgetDict.set(\"DA\", \"/Helv 0 Tf\");", "annotationStorage.set(annotation.data.id, { value: \"test (print)\" });"),
                "appearance", "/Tx BMC q BT /Helv 5.92 Tf 0 g 1 0 0 1 0 0 Tm 2 3.49 Td (test \\(print\\)) Tj ET Q EMC");

            Add(suite, "should render auto-sized text in Japanese for printing",
                In("textWidgetDict.get(\"DR\").get(\"Font\").set(\"Goth\", gothRefObj.ref);", "textWidgetDict.set(\"DA\", \"/Goth 0 Tf\");",
                   "annotationStorage.set(annotation.data.id, { value: \"こんにちは世界の\" });"),
                "appearance", "/Tx BMC q BT /Goth 3.5 Tf 0 g 1 0 0 1 0 0 Tm 2 3.86 Td (" + Utf16Konnichiwa + ") Tj ET Q EMC");

            Add(suite, "should not render a password for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.PASSWORD);", "annotationStorage.set(annotation.data.id, { value: \"mypassword\" });"),
                "appearance", null);

            Add(suite, "should render multiline text for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);",
                   "annotationStorage.set(annotation.data.id, { value: \"a aa aaa aaaa aaaaa aaaaaa pneumonoultramicroscopicsilicovolcanoconiosis\" });"),
                "appearance",
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 10 Tm 2 -6.93 Td (a aa aaa ) Tj\n" +
                "0 -8 Td (aaaa aaaaa ) Tj\n" +
                "0 -8 Td (aaaaaa ) Tj\n" +
                "0 -8 Td (pneumonoultr) Tj\n" +
                "0 -8 Td (amicroscopi) Tj\n" +
                "0 -8 Td (csilicovolca) Tj\n" +
                "0 -8 Td (noconiosis) Tj ET Q EMC");

            Add(suite, "should not wrap a multiline text which fits with half the padding (bug 2065923)",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.set(\"DA\", \"/Helv 9 Tf\");",
                   "textWidgetDict.set(\"Rect\", [0, 0, 48, 12.25]);", "annotationStorage.set(annotation.data.id, { value: \"23.08.2026\" });"),
                "appearance", "/Tx BMC q BT /Helv 9 Tf 1 0 0 1 0 12.25 Tm 1 -8.59 Td (23.08.2026) Tj ET Q EMC");

            Add(suite, "should render multiline text in Japanese for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.get(\"DR\").get(\"Font\").set(\"Goth\", gothRefObj.ref);",
                   "textWidgetDict.set(\"DA\", \"/Goth 5 Tf\");", "annotationStorage.set(annotation.data.id, { value: \"こんにちは世界の\" });"),
                "appearance",
                "/Tx BMC q BT /Goth 5 Tf 1 0 0 1 0 10 Tm 2 -6.93 Td (\u0030\u0053\u0030\u0093\u0030\u006b\u0030\u0061\u0030\u006f) Tj\n" +
                "0 -8 Td (\u004e\u0016\u0075\u004c\u0030\u006e) Tj ET Q EMC");

            Add(suite, "should render multiline text with various EOL for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.set(\"Rect\", [0, 0, 128, 10]);",
                   "annotationStorage value: \"Lorem ipsum dolor sit amet, consectetur adipiscing elit.\\r\" + \"Aliquam vitae felis ac lectus bibendum ultricies quis non diam.\\n\" + " +
                   "\"Morbi id porttitor quam, a iaculis dui.\\r\\n\" + \"Pellentesque habitant morbi tristique senectus et netus et malesuada fames ac turpis egestas.\\n\\r\\n\\r\" + " +
                   "\"Nulla consectetur, ligula in tincidunt placerat, velit augue consectetur orci, sed mattis libero nunc ut massa.\\r\" + \"Etiam facilisis tempus interdum.\""),
                "input value",
                "Lorem ipsum dolor sit amet, consectetur adipiscing elit.\r" +
                "Aliquam vitae felis ac lectus bibendum ultricies quis non diam.\n" +
                "Morbi id porttitor quam, a iaculis dui.\r\n" +
                "Pellentesque habitant morbi tristique senectus et netus et malesuada fames ac turpis egestas.\n\r\n\r" +
                "Nulla consectetur, ligula in tincidunt placerat, velit augue consectetur orci, sed mattis libero nunc ut massa.\r" +
                "Etiam facilisis tempus interdum.",
                "appearance",
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 10 Tm " +
                "2 -6.93 Td " +
                "(Lorem ipsum dolor sit amet, consectetur adipiscing elit.) Tj\n" +
                "0 -8 Td " +
                "(Aliquam vitae felis ac lectus bibendum ultricies quis non) Tj\n" +
                "0 -8 Td " +
                "( diam.) Tj\n" +
                "0 -8 Td " +
                "(Morbi id porttitor quam, a iaculis dui.) Tj\n" +
                "0 -8 Td " +
                "(Pellentesque habitant morbi tristique senectus et netus ) Tj\n" +
                "0 -8 Td " +
                "(et malesuada fames ac turpis egestas.) Tj\n" +
                "0 -8 Td () Tj\n" +
                "0 -8 Td () Tj\n" +
                "0 -8 Td " +
                "(Nulla consectetur, ligula in tincidunt placerat, velit ) Tj\n" +
                "0 -8 Td " +
                "(augue consectetur orci, sed mattis libero nunc ut massa.) Tj\n" +
                "0 -8 Td " +
                "(Etiam facilisis tempus interdum.) Tj ET Q EMC");

            Add(suite, "should render multiline auto-sized text in a narrow field for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.set(\"DA\", \"/Helv 0 Tf\");",
                   "textWidgetDict.set(\"Rect\", [0, 0, 5, 20]);", "annotationStorage.set(annotation.data.id, { value: \"AAAAAAAAAA\" });"),
                "appearance",
                "/Tx BMC q BT /Helv 1.48 Tf 0 g 1 0 0 1 0 20 Tm " +
                "2 -2.48 Td (A) Tj\n" +
                Repeat("0 -2 Td (A) Tj\n", 8) +
                "0 -2 Td (A) Tj ET Q EMC");

            Add(suite, "should render long multiline auto-sized text in a narrow field (bug 2069428)",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.set(\"DA\", \"/Helv 0 Tf\");",
                   "textWidgetDict.set(\"Rect\", [0, 0, 5, 75000]);", "annotationStorage.set(annotation.data.id, { value: \"A\".repeat(50000) });"),
                "appearance.split(\"\\n\").length", 50000,
                "lines[0]", "/Tx BMC q BT /Helv 1.49 Tf 0 g 1 0 0 1 0 75000 Tm 2 -2.5 Td (A) Tj",
                "lines[1]", "0 -2.02 Td (A) Tj",
                "lines.at(-1)", "0 -2.02 Td (A) Tj ET Q EMC");

            // The loop over three rects: one case each.
            foreach (string rect in new[] { "[0, 0, 0, 75000]", "[0, 0, 4, 100]", "[0, 0, 200, 1]" })
            {
                Add(suite, "should not render text in a field which is too small (bug 2069428) [Rect " + rect + "]",
                    In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE);", "textWidgetDict.set(\"DA\", \"/Helv 0 Tf\");",
                       "textWidgetDict.set(\"Rect\", " + rect + ");", "annotationStorage.set(annotation.data.id, { value: \"A\".repeat(50000) });"),
                    "appearance", "/Tx BMC q Q EMC");
            }

            Add(suite, "should render the background of a small field without a default appearance",
                In("textWidgetDict.delete(\"DA\");", "textWidgetDict.set(\"Rect\", [0, 0, 4, 10]);", "mk.set(\"BG\", [1, 0, 0]); textWidgetDict.set(\"MK\", mk);",
                   "annotationStorage.set(annotation.data.id, { value: \"test\" });"),
                "opList.fnArray contains setFillRGBColor", true,
                "opList.argsArray contains", "[\"#ff0000\"]");

            Add(suite, "should not use its own canvas when the field has a zero dimension (bug 2069428)",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.MULTILINE | AnnotationFieldFlag.READONLY);", "textWidgetDict.set(\"DA\", \"/Helv 0 Tf\");",
                   "textWidgetDict.set(\"Rect\", [0, 0, 0, 75000]);", "annotationStorage.set(annotation.data.id, { value: \"A\".repeat(50000) });",
                   "getOperatorList(partialEvaluator, task, RenderingIntentFlag.DISPLAY, annotationStorage)"),
                "annotation.data.hasOwnCanvas before", true,
                "opList.length", 0,
                "separateCanvas", false,
                "annotation.data.hasOwnCanvas after", false);

            foreach (string width in new[] { "Infinity", "NaN" })
            {
                Add(suite, "should not use its own canvas when the field has a non-finite dimension [width " + width + "]",
                    In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.READONLY);", "textWidgetDict.set(\"Rect\", [0, 0, " + width + ", 75]);",
                       "annotationStorage.set(annotation.data.id, { value: \"A\" });",
                       "getOperatorList(partialEvaluator, task, RenderingIntentFlag.DISPLAY, annotationStorage)"),
                    "annotation.data.hasOwnCanvas before", true,
                    "opList.length", 0,
                    "separateCanvas", false,
                    "annotation.data.hasOwnCanvas after", false);
            }

            Add(suite, "should render comb for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMB);", "textWidgetDict.set(\"MaxLen\", 4);",
                   "annotationStorage.set(annotation.data.id, { value: \"aa(aa)a\\\\\" });  // aa(aa)a<backslash>"),
                "appearance",
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 3.72 Tm" +
                " 2.61 0 Td (a) Tj 8 0 Td (a) Tj 8.56 0 Td (\\() Tj" +
                " 7.44 0 Td (a) Tj 8 0 Td (a) Tj" +
                " 8.56 0 Td (\\)) Tj 7.44 0 Td (a) Tj" +
                " 8.7 0 Td (\\\\) Tj ET Q EMC");

            Add(suite, "should render comb with Japanese text for printing",
                In("textWidgetDict.set(\"Ff\", AnnotationFieldFlag.COMB);", "textWidgetDict.set(\"MaxLen\", 4);",
                   "textWidgetDict.get(\"DR\").get(\"Font\").set(\"Goth\", gothRefObj.ref);", "textWidgetDict.set(\"DA\", \"/Goth 5 Tf\");",
                   "textWidgetDict.set(\"Rect\", [0, 0, 32, 10]);", "annotationStorage.set(annotation.data.id, { value: \"こんにちは世界の\" });"),
                "appearance",
                "/Tx BMC q BT /Goth 5 Tf 1 0 0 1 0 3.38 Tm" +
                " 1.5 0 Td (\u0030\u0053) Tj 8 0 Td (\u0030\u0093) Tj 8 0 Td (\u0030\u006b) Tj" +
                " 8 0 Td (\u0030\u0061) Tj 8 0 Td (\u0030\u006f) Tj" +
                " 8 0 Td (\u004e\u0016) Tj 8 0 Td (\u0075\u004c) Tj" +
                " 8 0 Td (\u0030\u006e) Tj ET Q EMC");

            Add(suite, "should save text",
                In("textWidgetRef = Ref.get(123, 0);", "annotationStorage.set(annotation.data.id, { value: \"hello world\" }); annotation.save(...)"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /V (hello world) /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                "2 0 obj\n<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 32 10] /Length 74>> stream\n" +
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 3.72 Td (hello world) Tj ET Q EMC\nendstream\nendobj\n");

            Add(suite, "should save the text in two fields with the same name",
                In("textWidget1Ref = 123 0 R; textWidget2Ref = 124 0 R; parentRef = 125 0 R;", "textWidgetDict.set(\"Parent\", parentRef);",
                   "parentDict.set(\"Kids\", [textWidget1Ref, textWidget2Ref]); parentDict.set(\"T\", \"foo\"); textWidget2Dict = textWidgetDict.clone();",
                   "annotationStorage: both annotations { value: \"hello world\" }"),
                "data.length", 5,
                "data1.ref", "123 0 R", "data2.ref", "124 0 R", "parentData.ref", "125 0 R",
                "data1.data",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /Parent 125 0 R /AP << /N 4 0 R>> /M (date)>>\nendobj\n",
                "data2.data",
                "124 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /Parent 125 0 R /AP << /N 5 0 R>> /M (date)>>\nendobj\n",
                "parentData.data", "125 0 obj\n<< /Kids [123 0 R 124 0 R] /T (foo) /V (hello world)>>\nendobj\n");

            Add(suite, "should save rotated text",
                In("annotationStorage.set(annotation.data.id, { value: \"hello world\", rotation: 90 });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /V (hello world) /MK << /R 90>> /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                "2 0 obj\n<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 10 32] /Matrix [0 1 -1 0 32 0] /Length 75>> stream\n" +
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 14.72 Td (hello world) Tj ET Q EMC\nendstream\nendobj\n");

            Add(suite, "should compress and save text",
                In("const value = \"a\".repeat(256);", "annotationStorage.set(annotation.data.id, { value });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Helv 5 Tf) /DR << /Font << /Helv 314 0 R>>>> /Rect [0 0 32 10] /V (" + Repeat("a", 256) + ") /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "compressedStream.length is less than", 256 / 3.0,
                "newData.data (with <compressed> the stream data)",
                "2 0 obj\n<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 32 10] /Filter /FlateDecode /Length <compressed.length>>> stream\n<compressed>\nendstream\nendobj\n",
                "FlateStream(compressedStream).getString()",
                "/Tx BMC q BT /Helv 5 Tf 1 0 0 1 0 0 Tm 2 3.72 Td (" + Repeat("a", 256) + ") Tj ET Q EMC");

            Add(suite, "should get field object for usage in JS sandbox",
                In("textWidgetRef 123 0 R; xDict 141 0 R {JS world(), S /JavaScript, Next [314 0 R, 271 0 R, 577 0 R, 141 0 R]};",
                   "dDict 262 0 R {JS bar(), S /JavaScript, Next 262 0 R}; next0 314 0 R {JS olleh(), Next 413 0 R}; next00 413 0 R {JS foo(), Next 314 0 R};",
                   "next1 271 0 R {JS dlrow(), Next 141 0 R}; next2 577 0 R {JS oof()}; AA << /E << /JS hello() /S /JavaScript>> /D 262 0 R /X 141 0 R >>"),
                "actions[\"Mouse Enter\"]", new[] { "hello()" },
                "actions[\"Mouse Exit\"]", new[] { "world()", "olleh()", "foo()", "dlrow()", "oof()" },
                "actions[\"Mouse Down\"]", new[] { "bar()" });

            Add(suite, "should save Japanese text",
                In("textWidgetDict.get(\"DR\").get(\"Font\").set(\"Goth\", gothRefObj.ref);", "textWidgetDict.set(\"DA\", \"/Goth 5 Tf\");",
                   "annotationStorage.set(annotation.data.id, { value: \"こんにちは世界の\" });"),
                "data.length", 2,
                "oldData.ref", "123 0 R",
                "newData.ref", "2 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Tx /DA (/Goth 5 Tf) /DR << /Font << /Helv 314 0 R /Goth 159 0 R>>>> /Rect [0 0 32 10] /V (\u00fe\u00ff" + Utf16Konnichiwa + ") /AP << /N 2 0 R>> /M (date)>>\nendobj\n",
                "newData.data",
                "2 0 obj\n<< /Subtype /Form /Resources << /Font << /Helv 314 0 R /Goth 159 0 R>>>> /BBox [0 0 32 10] /Length 79>> stream\n" +
                "/Tx BMC q BT /Goth 5 Tf 1 0 0 1 0 0 Tm 2 3.38 Td (" + Utf16Konnichiwa + ") Tj ET Q EMC\nendstream\nendobj\n");

            Add(suite, "should use the field value as text content when only whitespace differs",
                In("appearance stream N = twoLines: \"BT /Helv 5 Tf 5 TL 2 5 Td (First) Tj T* (Last) Tj ET\"; leadingSpace: \"BT /Helv 5 Tf 2 5 Td ( First) Tj ET\"",
                   "getTextContent(content, value) sets textWidgetDict V, extractTextContent, returns annotation.data.textContent"),
                "twoLines, V \"First\\n\\nLast\"", new[] { "First", "", "Last" },
                "twoLines, V \" First \\n\\t\\nLast\\n\"", new[] { " First ", "\t", "Last", "" },
                "twoLines, V \"FirstLast\"", new[] { "First", "Last" },
                "leadingSpace, V \"First\"", new[] { " First" },
                "leadingSpace, V \"\\nFirst\"", new[] { "", "First" });
        }
    }
}
