// Oracle tables ported from pdf.js test/unit/annotation_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Suite "ButtonWidgetAnnotation". Left out: Jasmine/async plumbing, worker mocks and XRefMock construction.
namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    public static partial class AnnotationSpecOracle
    {
        public const string ButtonWidgetSuite = "ButtonWidgetAnnotation";
        public const string ButtonConstructedSuite = "ButtonWidgetAnnotation > constructed appearances";

        private static readonly string[] CheckedUncheckedStreams =
        {
            "checkedStream = StringStream(\"0.1 0.2 0.3 rg\", { BBox [0 0 8 8], FormType 1, Matrix [1 0 0 1 0 0] }); uncheckedStream = StringStream(\"0.3 0.2 0.1 rg\", {}); ",
            "normalAppearanceDict: /Checked checkedStream, /Off uncheckedStream; buttonWidgetDict.set(\"AP\", << /N normalAppearanceDict >>)",
        };

        private static string[] WithStreams(params string[] more)
        {
            var all = new string[CheckedUncheckedStreams.Length + more.Length];
            CheckedUncheckedStreams.CopyTo(all, 0);
            more.CopyTo(all, CheckedUncheckedStreams.Length);
            return all;
        }

        private static void AddButtonWidgetCases()
        {
            string suite = ButtonWidgetSuite;
            Setup(suite,
                "buttonWidgetDict = new Dict(); Type /Annot, Subtype /Widget, FT /Btn");

            Add(suite, "should handle checkboxes with export value",
                In("buttonWidgetDict.set(\"V\", Name.get(\"Checked\"));", "buttonWidgetDict.set(\"DV\", Name.get(\"Off\"));",
                   "AP << /N << /Off 0 /Checked 1 >> >>", "buttonWidgetRef = 124 0 R"),
                "data.annotationType", "WIDGET",
                "data.checkBox", true,
                "data.fieldValue", "Checked",
                "data.defaultFieldValue", "Off",
                "data.radioButton", false,
                "data.exportValue", "Checked");

            Add(suite, "should handle checkboxes with an Opt export value",
                In("// The appearance state is the index \"0\"; the real export value lives in the \"Opt\" array.",
                   "buttonWidgetDict.set(\"V\", Name.get(\"0\"));", "buttonWidgetDict.set(\"DV\", Name.get(\"0\"));",
                   "buttonWidgetDict.set(\"Opt\", [\"I Agree to terms\"]);", "AP << /N << /Off 0 /0 1 >> >>"),
                "data.annotationType", "WIDGET",
                "data.checkBox", true,
                "data.radioButton", false,
                "data.exportValue", "I Agree to terms",
                "data.fieldValue", "I Agree to terms",
                "data.defaultFieldValue", "I Agree to terms");

            Add(suite, "should handle checkboxes with an Opt export value in the parent",
                In("parentDict (125 0 R): V /CheckedState, DV /CheckedState, Kids [124 0 R], T (CheckboxGroup), Opt [(I Agree to terms)]",
                   "AP << /N << /Off 0 /CheckedState 1 >> >>", "buttonWidgetDict.set(\"Parent\", parentRef);"),
                "data.annotationType", "WIDGET",
                "data.checkBox", true,
                "data.radioButton", false,
                "data.exportValue", "I Agree to terms",
                "data.fieldValue", "I Agree to terms",
                "data.defaultFieldValue", "I Agree to terms");

            Add(suite, "should handle checkboxes without export value",
                In("buttonWidgetDict.set(\"V\", Name.get(\"Checked\"));", "buttonWidgetDict.set(\"DV\", Name.get(\"Off\"));  // no /AP"),
                "data.annotationType", "WIDGET",
                "data.checkBox", true,
                "data.fieldValue", "Checked",
                "data.defaultFieldValue", "Off",
                "data.radioButton", false);

            Add(suite, "should handle checkboxes without /Off appearance",
                In("buttonWidgetDict.set(\"V\", Name.get(\"Checked\"));", "buttonWidgetDict.set(\"DV\", Name.get(\"Off\"));",
                   "AP << /N << /Checked 1 >> >>"),
                "data.annotationType", "WIDGET",
                "data.checkBox", true,
                "data.fieldValue", "Checked",
                "data.defaultFieldValue", "Off",
                "data.radioButton", false,
                "data.exportValue", "Checked");

            Add(suite, "should render checkbox with fallback font for printing",
                In("checkedStream = StringStream(\"/ 12 Tf (4) Tj\", { BBox [0 0 8 8], FormType 1, Matrix [1 0 0 1 0 0] }); uncheckedStream = StringStream(\"\", {});",
                   "normalAppearanceDict: /Checked checkedStream, /Off uncheckedStream; AP << /N normalAppearanceDict >>",
                   "partialEvaluator.clone({ ignoreErrors: true }); annotationStorage.set(annotation.data.id, { value: true });",
                   "getOperatorList(checkboxEvaluator, task, RenderingIntentFlag.PRINT, annotationStorage)"),
                "opList.argsArray.length", 5,
                "opList.fnArray", "beginAnnotation,dependency,setFont,showText,endAnnotation",
                "opList.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [0, 0, 0, 0, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList.argsArray[3][0][0].unicode", "\u2714");

            Add(suite, "should synthesize a checked appearance for checkboxes without an /AP",
                In("buttonWidgetDict.set(\"V\", Name.get(\"Checked\"));", "buttonWidgetDict.set(\"Rect\", [0, 0, 20, 20]);  // no /AP entry",
                   "getOperatorList(checkboxEvaluator, task, RenderingIntentFlag.DISPLAY | RenderingIntentFlag.ANNOTATIONS_FORMS, new Map())"),
                "annotation.data.checkBox", true,
                "annotation.data.exportValue", "Checked",
                "opList.fnArray[0]", "beginAnnotation",
                "opList.fnArray.at(-1)", "endAnnotation",
                "opList.fnArray contains showText", true,
                "opList.argsArray[0].id", "124R",
                "opList.argsArray[0] isUsingOwnCanvas", true,
                "opList.argsArray[0] canvasName", "checked");

            AddButtonConstructedCases();

            // The shared print cases: "Checked" and "Off" streams, 124R (1249R for the twice case), PRINT intent.
            Add(suite, "should render checkboxes for printing",
                In(WithStreams("annotationStorage.set(annotation.data.id, { value: true }); getOperatorList(PRINT) -> opList1",
                               "annotationStorage.set(annotation.data.id, { value: false }); getOperatorList(PRINT) -> opList2")),
                "opList1.argsArray.length", 3,
                "opList1.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList1.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [0, 0, 0, 0, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList1.argsArray[1]", "[\"#1a334c\"]",
                "opList2.argsArray.length", 3,
                "opList2.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList2.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [1, 0, 0, 1, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList2.argsArray[1]", "[\"#4c331a\"]");

            Add(suite, "should render checkboxes for printing twice",
                In(WithStreams("buttonWidgetDict.set(\"AS\", Name.get(\"Off\")); buttonWidgetRef = Ref.get(1249, 0);",
                               "twice: annotationStorage.set(annotation.data.id, { value: true }); getOperatorList(PRINT)")),
                "opList.argsArray.length (both times)", 3,
                "opList.fnArray (both times)", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList.argsArray[0] (both times)", "[\"1249R\", [0, 0, 0, 0], [0, 0, 0, 0, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList.argsArray[1] (both times)", "[\"#1a334c\"]");

            Add(suite, "should render checkboxes for printing using normal appearance",
                In(WithStreams("buttonWidgetDict.set(\"AS\", Name.get(\"Checked\")); empty annotationStorage")),
                "opList.argsArray.length", 3,
                "opList.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [0, 0, 0, 0, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList.argsArray[1]", "[\"#1a334c\"]");

            Add(suite, "should save checkboxes",
                In("AP << /N << /Checked 314 0 R /Off 271 0 R >> >>", "buttonWidgetDict.set(\"V\", Name.get(\"Off\")); buttonWidgetRef = Ref.get(123, 0);",
                   "annotationStorage.set(annotation.data.id, { value: true }); then { value: false }"),
                "oldData.ref", "123 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /AP << /N << /Checked 314 0 R /Off 271 0 R>>>> /V /Checked /AS /Checked /M (date)>>\nendobj\n",
                "changes.size after value false", 0);

            Add(suite, "should save rotated checkboxes",
                In("AP << /N << /Checked 314 0 R /Off 271 0 R >> >>", "buttonWidgetDict.set(\"V\", Name.get(\"Off\"));",
                   "annotationStorage.set(annotation.data.id, { value: true, rotation: 180 }); then { value: false }"),
                "oldData.ref", "123 0 R",
                "oldData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /AP << /N << /Checked 314 0 R /Off 271 0 R>>>> /V /Checked /AS /Checked /M (date) /MK << /R 180>>>>\nendobj\n",
                "changes.size after value false", 0);

            Add(suite, "should handle radio buttons with a field value",
                In("parentDict.set(\"V\", Name.get(\"1\"));", "normalAppearanceStateDict.set(\"2\", null); AP << /N normalAppearanceStateDict >>",
                   "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); buttonWidgetDict.set(\"Parent\", parentDict);"),
                "data.annotationType", "WIDGET",
                "data.checkBox", false,
                "data.radioButton", true,
                "data.fieldValue", "1",
                "data.buttonValue", "2");

            Add(suite, "should handle radio buttons with an Opt export value",
                In("parentDict.set(\"V\", Name.get(\"1\")); parentDict.set(\"Opt\", [\"Apple\", \"Banane\", \"Cherry\"]);",
                   "normalAppearanceStateDict.set(\"2\", null); AP << /N normalAppearanceStateDict >>",
                   "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); buttonWidgetDict.set(\"Parent\", parentDict);"),
                "data.annotationType", "WIDGET",
                "data.radioButton", true,
                "data.fieldValue", "Banane",
                "data.buttonValue", "Cherry");

            Add(suite, "should not map non-canonical numeric radio states through Opt",
                In("parentDict.set(\"V\", Name.get(\"02\")); parentDict.set(\"Opt\", [\"Apple\", \"Banane\", \"Cherry\"]);",
                   "normalAppearanceStateDict.set(\"02\", null); AP << /N normalAppearanceStateDict >>",
                   "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); buttonWidgetDict.set(\"Parent\", parentDict);"),
                "data.annotationType", "WIDGET",
                "data.radioButton", true,
                "data.fieldValue", "02",
                "data.buttonValue", "02");

            Add(suite, "should handle radio buttons with non-numeric Opt export values",
                In("appleRef 122 0 R, bananaRef 123 0 R, cherryRef 124 0 R, parentRef 125 0 R",
                   "parentDict: V /BananaState, Kids [122 0 R 123 0 R 124 0 R], T (Fruits), Opt [(Apple) (Banane) (Cherry)]",
                   "each radio: buttonWidgetDict.clone() with Ff RADIO, Parent parentRef, AP << /N << /<state> null >> >>; states AppleState, BananaState, CherryState",
                   "AnnotationFactory.create(xref, cherryRef, ...)"),
                "data.annotationType", "WIDGET",
                "data.radioButton", true,
                "data.fieldValue", "Banane",
                "data.buttonValue", "Cherry");

            const string nonAscii = "\u0091I=\u0091\u00f0\u0093\u00e0\u0097e3";
            Add(suite, "should handle radio buttons with a field value that's not an ASCII string",
                In("const name = \"\\x91I=\\x91\\xf0\\x93\\xe0\\x97e3\";", "parentDict.set(\"V\", Name.get(name));",
                   "normalAppearanceStateDict.set(name, null); AP << /N normalAppearanceStateDict >>",
                   "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); buttonWidgetDict.set(\"Parent\", parentDict);"),
                "data.annotationType", "WIDGET",
                "data.checkBox", false,
                "data.radioButton", true,
                "data.fieldValue", nonAscii,
                "data.buttonValue", nonAscii);

            Add(suite, "should handle radio buttons without a field value",
                In("normalAppearanceStateDict.set(\"2\", null); AP << /N normalAppearanceStateDict >>", "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO);"),
                "data.annotationType", "WIDGET",
                "data.checkBox", false,
                "data.radioButton", true,
                "data.fieldValue", null,
                "data.buttonValue", "2");

            Add(suite, "should render radio buttons for printing",
                In(WithStreams("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO);",
                               "annotationStorage.set(annotation.data.id, { value: true }); getOperatorList(PRINT) -> opList1",
                               "annotationStorage.set(annotation.data.id, { value: false }); getOperatorList(PRINT) -> opList2")),
                "opList1.argsArray.length", 3,
                "opList1.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList1.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [0, 0, 0, 0, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList1.argsArray[1]", "[\"#1a334c\"]",
                "opList2.argsArray.length", 3,
                "opList2.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList2.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [1, 0, 0, 1, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList2.argsArray[1]", "[\"#4c331a\"]");

            Add(suite, "should render radio buttons for printing using normal appearance",
                In(WithStreams("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); buttonWidgetDict.set(\"AS\", Name.get(\"Off\")); empty annotationStorage")),
                "opList.argsArray.length", 3,
                "opList.fnArray", "beginAnnotation,setFillRGBColor,endAnnotation",
                "opList.argsArray[0]", "[\"124R\", [0, 0, 0, 0], [1, 0, 0, 1, 0, 0], [1, 0, 0, 1, 0, 0], false]",
                "opList.argsArray[1]", "[\"#4c331a\"]");

            Add(suite, "should save radio buttons",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); AP << /N << /Checked 314 0 R /Off 271 0 R >> >>",
                   "buttonWidgetRef 123 0 R; parentRef 456 0 R; parentDict: V /Off, Kids [123 0 R], T (RadioGroup); buttonWidgetDict.set(\"Parent\", parentRef);",
                   "annotationStorage.set(annotation.data.id, { value: true }); then { value: false }"),
                "data.length", 2,
                "radioData.ref", "123 0 R",
                "radioData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 32768 /AP << /N << /Checked 314 0 R /Off 271 0 R>>>> /Parent 456 0 R /AS /Checked /M (date)>>\nendobj\n",
                "parentData.ref", "456 0 R",
                "parentData.data", "456 0 obj\n<< /V /Checked /Kids [123 0 R] /T (RadioGroup)>>\nendobj\n",
                "changes.size after value false", 0);

            Add(suite, "should save radio buttons with Opt export values",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); AP << /N << /CheckedState 314 0 R /Off 271 0 R >> >>",
                   "parentDict: V /Off, Kids [123 0 R], T (RadioGroup), Opt [(I Agree to terms)]; parentRef 456 0 R",
                   "annotationStorage.set(annotation.data.id, { value: true });"),
                "annotation.data.buttonValue", "I Agree to terms",
                "data.length", 2,
                "radioData.ref", "123 0 R",
                "radioData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 32768 /AP << /N << /CheckedState 314 0 R /Off 271 0 R>>>> /Parent 456 0 R /AS /CheckedState /M (date)>>\nendobj\n",
                "parentData.ref", "456 0 R",
                "parentData.data", "456 0 obj\n<< /V /CheckedState /Kids [123 0 R] /T (RadioGroup) /Opt [(I Agree to terms)]>>\nendobj\n");

            Add(suite, "should save checkboxes with Opt export values",
                In("AP << /N << /CheckedState 314 0 R /Off 271 0 R >> >>", "buttonWidgetDict.set(\"V\", Name.get(\"Off\")); buttonWidgetDict.set(\"Opt\", [\"I Agree to terms\"]);",
                   "annotationStorage.set(annotation.data.id, { value: true });"),
                "annotation.data.exportValue", "I Agree to terms",
                "data.ref", "123 0 R",
                "data.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /AP << /N << /CheckedState 314 0 R /Off 271 0 R>>>> /V /CheckedState /Opt [(I Agree to terms)] /AS /CheckedState /M (date)>>\nendobj\n");

            Add(suite, "should save radio buttons without a field value",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO); AP << /N << /Checked 314 0 R /Off 271 0 R >> >>",
                   "parentDict: Kids [123 0 R], T (RadioGroup) (no /V); parentRef 456 0 R", "annotationStorage.set(annotation.data.id, { value: true });"),
                "data.length", 2,
                "radioData.ref", "123 0 R",
                "radioData.data (the /M date replaced by (date))",
                "123 0 obj\n<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 32768 /AP << /N << /Checked 314 0 R /Off 271 0 R>>>> /Parent 456 0 R /AS /Checked /M (date)>>\nendobj\n",
                "parentData.ref", "456 0 R",
                "parentData.data", "456 0 obj\n<< /Kids [123 0 R] /T (RadioGroup) /V /Checked>>\nendobj\n");

            Add(suite, "should save nothing",
                In("empty annotationStorage; annotation.save(...)"),
                "changes.size", 0);

            Add(suite, "should handle push buttons",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.PUSHBUTTON);", "actionDict: S /JavaScript, JS \"do_something();\"; buttonWidgetDict.set(\"A\", actionDict);"),
                "data.annotationType", "WIDGET",
                "data.pushButton", true,
                "data.actions.get(\"Action\")", new[] { "do_something();" });

            Add(suite, "should handle push buttons that act as a tooltip only",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.PUSHBUTTON);", "buttonWidgetDict.set(\"TU\", \"An alternative text\");"),
                "data.annotationType", "WIDGET",
                "data.pushButton", true,
                "data.alternativeText", "An alternative text");

            Add(suite, "should handle URL in A dict in push buttons",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.PUSHBUTTON);",
                   "actionDict: S /JavaScript, JS \"app.launchURL('https://developer.mozilla.org/en-US/', true)\"; buttonWidgetDict.set(\"A\", actionDict);"),
                "data.url", "https://developer.mozilla.org/en-US/");

            Add(suite, "should handle URL in AA dict in push buttons",
                In("buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.PUSHBUTTON);",
                   "dDict (MouseDown): S /JavaScript, JS \"app.launchURL('https://developer.mozilla.org/en-US/', true)\"; buttonWidgetDict.set(\"AA\", << /D dDict >>);"),
                "data.url", "https://developer.mozilla.org/en-US/");
        }

        private static void AddButtonConstructedCases()
        {
            string suite = ButtonConstructedSuite;
            Setup(suite,
                "buttonWidgetRef = Ref.get(124, 0); mkDict = new Dict();",
                "buttonWidgetDict.set(\"Rect\", [0, 0, 20, 20]); buttonWidgetDict.set(\"V\", Name.get(\"Checked\")); buttonWidgetDict.set(\"MK\", mkDict);",
                "annotationGlobals = { ...annotationGlobalsMock, acroForm: <Dict with NeedAppearances true> }",
                "setAppearances(checked, unchecked): AP << /N << /Checked StringStream(checked, {BBox [0 0 8 8]}) /Off StringStream(unchecked, {BBox [0 0 8 8]}) >> >>",
                "getOpList(annotation, value): getOperatorList(evaluator, task, RenderingIntentFlag.PRINT, storage with { value } when defined)",
                "getMarks(opList): the unicode of each glyph of the first showText");

            Add(suite, "should use the /MK /CA mark for checkboxes without an /AP",
                In("mkDict.set(\"CA\", \"8\");", "createButton(annotationGlobalsMock)  // NeedAppearances not set"),
                "getMarks(await getOpList(annotation))", new[] { "\u2718" });

            Add(suite, "should construct the appearances when NeedAppearances is set (bug 2084610)",
                In("setAppearances(\"0.1 0.2 0.3 rg\", \"0.3 0.2 0.1 rg\");  // draw #1a334c (checked) and #4c331a (unchecked)",
                   "mkDict.set(\"CA\", \"H\"); mkDict.set(\"BG\", [1, 1, 0]);", "buttonWidgetDict.set(\"DA\", \"/ZaDb 0 Tf 1 0 0 rg\"); buttonWidgetDict.set(\"AS\", Name.get(\"Checked\"));",
                   "for flags of [0, AnnotationFieldFlag.RADIO]: buttonWidgetDict.set(\"Ff\", flags); createButton() with NeedAppearances"),
                "opList.argsArray contains [\"#1a334c\"] (both flags)", false,
                "opList.argsArray contains [\"#ffff00\"] (/MK /BG) (both flags)", true,
                "opList.argsArray contains [\"#ff0000\"] (/DA mark color) (both flags)", true,
                "getMarks(opList) (both flags)", new[] { "\u2605" },
                "uncheckedOpList (value false) contains [\"#4c331a\"] (both flags)", false,
                "uncheckedOpList (value false) contains [\"#ffff00\"] (both flags)", true,
                "uncheckedOpList (value false) fnArray contains showText (both flags)", false,
                "without NeedAppearances: opList.fnArray contains showText", false,
                "without NeedAppearances: opList.argsArray contains [\"#1a334c\"]", true);

            Add(suite, "should not draw a zero width border in a constructed appearance",
                In("mkDict.set(\"BC\", [1, 0, 0]);  // /MK /BC without border entries still draws a border",
                   "then bsDict.set(\"W\", 0); buttonWidgetDict.set(\"BS\", bsDict);"),
                "default: opList.argsArray contains [\"#ff0000\"]", true,
                "W 0: opList.argsArray contains [\"#ff0000\"]", false,
                "W 0: opList.fnArray contains showText (only the border is dropped)", true);

            Add(suite, "should construct round radio buttons with the circle style",
                In("setAppearances();", "mkDict.set(\"BG\", [0, 0, 1]);", "buttonWidgetDict.set(\"Ff\", AnnotationFieldFlag.RADIO);",
                   "getBackgroundPathOps: DrawOPS of the first constructPath's path; then mkDict.set(\"CA\", \"H\") for the star mark"),
                "default disc mark, value true and false: path ops contain DrawOPS.curveTo", true,
                "star mark (CA H), value true and false: path ops contain DrawOPS.curveTo", false);

            Add(suite, "should keep the /MK /CA mark when saving and reloading checkboxes",
                In("AP << /N << /Checked 314 0 R /Off 271 0 R >> >>", "buttonWidgetDict.set(\"V\", Name.get(\"Off\"));", "mkDict.set(\"CA\", \"H\"); mkDict.set(\"BG\", [1]);",
                   "annotation.save(evaluator, task, new Map([[annotation.data.id, { value: true }]]), changes); reload the saved dictionary"),
                "saved data contains", "/MK << /CA (H) /BG [1 1 1]>>",
                "getMarks(await getOpList(savedAnnotation))", new[] { "\u2605" });
        }
    }
}
