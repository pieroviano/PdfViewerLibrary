// Oracle tables ported from pdf.js test/unit/annotation_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Left out: the Jasmine/async plumbing, the worker/XRefMock/AnnotationFactory calls (only inputs and expected values
// are kept) and the non-form annotation suites.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    /// <summary>Expected values of the widget annotation suites of pdf.js annotation_spec.js.</summary>
    public static partial class AnnotationSpecOracle
    {
        public const string Spec = "annotation_spec.js";

        private static readonly List<OracleCase> _cases = new List<OracleCase>();
        private static readonly List<OracleSetup> _setups = new List<OracleSetup>();

        static AnnotationSpecOracle()
        {
            AddWidgetCases();
            AddTextWidgetCases();
            AddButtonWidgetCases();
            AddChoiceWidgetCases();
        }

        /// <summary>Every case of the suites, in spec order.</summary>
        public static IList<OracleCase> All { get { return _cases; } }

        /// <summary>The <c>beforeEach</c> of each suite.</summary>
        public static IList<OracleSetup> Setups { get { return _setups; } }

        public static IEnumerable<OracleCase> InSuite(string suite)
        {
            foreach (OracleCase c in _cases) if (c.Suite == suite || c.Suite.StartsWith(suite + " > ", StringComparison.Ordinal)) yield return c;
        }

        private static void Setup(string suite, params string[] statements)
        {
            _setups.Add(new OracleSetup { Suite = suite, Statements = statements });
        }

        private static void Add(string suite, string test, string[] input, params object[] expected)
        {
            _cases.Add(new OracleCase
            {
                Spec = Spec, Suite = suite, Test = test, Input = input,
                Expected = OracleCase.Expect(expected),
            });
        }

        private static string[] In(params string[] statements) { return statements; }

        private const string WidgetSuite = "WidgetAnnotation";

        private static void AddWidgetCases()
        {
            Setup(WidgetSuite,
                "widgetDict = new Dict();",
                "widgetDict.set(\"Type\", Name.get(\"Annot\"));",
                "widgetDict.set(\"Subtype\", Name.get(\"Widget\"));");

            Add(WidgetSuite, "should honor scripted visibility over NoView",
                In("widgetDict.set(\"F\", AnnotationFlag.NOVIEW);",
                   "const widgetRef = Ref.get(20, 0);",
                   "const entry = {}; const storage = new Map([[annotation.data.id, entry]]);"),
                "mustBeViewed(storage, false) with empty entry", false,
                "mustBeViewed(storage, false) with entry.noView = false", true,
                "mustBeViewed(storage, false) with entry.noView = true", false,
                "mustBeViewed(storage, true) (renderForms)", true,
                "annotation.flags", 32);

            Add(WidgetSuite, "should handle unknown field names",
                In("const widgetRef = Ref.get(20, 0);"),
                "data.annotationType", "WIDGET (20)",
                "data.fieldName", "");

            Add(WidgetSuite, "should construct the field name when there are no ancestors",
                In("widgetDict.set(\"T\", \"foo\");"),
                "data.annotationType", "WIDGET (20)",
                "data.fieldName", "foo");

            Add(WidgetSuite, "should construct the field name when there are ancestors",
                In("firstParent.set(\"T\", \"foo\");",
                   "secondParent.set(\"Parent\", firstParent); secondParent.set(\"T\", \"bar\");",
                   "widgetDict.set(\"Parent\", secondParent); widgetDict.set(\"T\", \"baz\");"),
                "data.annotationType", "WIDGET (20)",
                "data.fieldName", "foo.bar.baz");

            Add(WidgetSuite, "should construct the field name if a parent is not a dictionary (issue 8143)",
                In("parentDict.set(\"Parent\", null); parentDict.set(\"T\", \"foo\");",
                   "widgetDict.set(\"Parent\", parentDict); widgetDict.set(\"T\", \"bar\");"),
                "data.annotationType", "WIDGET (20)",
                "data.fieldName", "foo.bar");
        }
    }
}
