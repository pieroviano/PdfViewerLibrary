// Oracle tables ported from pdf.js test/unit (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Left out: the Jasmine/async plumbing, mocks of the worker and the XRefMock/AnnotationFactory calls (only their inputs
// and expected values are kept), and the non-form annotation suites (links, markup, line, ink, ...).
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    /// <summary>
    /// One test case of a pdf.js unit spec: the spec name, the input as the spec builds it (verbatim JavaScript
    /// statements of the case, on top of the suite's <c>beforeEach</c>) and the expected values by key.
    /// </summary>
    public sealed class OracleCase
    {
        /// <summary>The spec file, e.g. "annotation_spec.js".</summary>
        public string Spec;
        /// <summary>The enclosing describe() blocks, outermost first, joined with " > ".</summary>
        public string Suite;
        /// <summary>The it() name.</summary>
        public string Test;
        /// <summary>The spec's input statements, verbatim, in order.</summary>
        public string[] Input;
        /// <summary>The expected values, in the order of the spec's expect() calls. Keys name what is checked.</summary>
        public KeyValuePair<string, object>[] Expected;

        public object Get(string key)
        {
            foreach (KeyValuePair<string, object> kv in Expected) if (kv.Key == key) return kv.Value;
            throw new KeyNotFoundException(key + " in " + Test);
        }

        public bool Has(string key)
        {
            foreach (KeyValuePair<string, object> kv in Expected) if (kv.Key == key) return true;
            return false;
        }

        public override string ToString() { return Suite + " > " + Test; }

        public static KeyValuePair<string, object>[] Expect(params object[] keyValues)
        {
            if (keyValues.Length % 2 != 0) throw new ArgumentException("key/value pairs expected");
            var r = new KeyValuePair<string, object>[keyValues.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new KeyValuePair<string, object>((string)keyValues[2 * i], keyValues[2 * i + 1]);
            return r;
        }
    }

    /// <summary>The context a suite's cases share: its <c>beforeEach</c> statements and shared helpers.</summary>
    public sealed class OracleSetup
    {
        public string Suite;
        public string[] Statements;
    }
}
