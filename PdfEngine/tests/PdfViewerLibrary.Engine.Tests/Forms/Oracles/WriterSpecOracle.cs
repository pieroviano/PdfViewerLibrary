// Oracle tables ported from pdf.js test/unit/writer_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Left out: the Jasmine/async plumbing, the mocked clock (the spec fixes the date at epoch 0, which matters only for
// the /ID hash of the trailer) and the XRefMock. Only the inputs and the expected output strings are kept.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Tests.Forms.Oracles
{
    /// <summary>Expected serializer and incremental-update output of pdf.js writer_spec.js.</summary>
    public static class WriterSpecOracle
    {
        public const string Spec = "writer_spec.js";

        private static readonly List<OracleCase> _cases = new List<OracleCase>();

        static WriterSpecOracle()
        {
            AddIncrementalUpdateCases();
            AddWriteDictCases();
            AddXfaCases();
            AddNumberCases();
            AddDeletedObjectCases();
        }

        public static IList<OracleCase> All { get { return _cases; } }

        private static void Add(string suite, string test, string[] input, params object[] expected)
        {
            _cases.Add(new OracleCase { Spec = Spec, Suite = suite, Test = test, Input = input, Expected = OracleCase.Expect(expected) });
        }

        private static string[] In(params string[] statements) { return statements; }

        private const string Id = "\u00eb\u004b\u002a\u00e7\u0031\u0036\u00f0\u00cd\u0083\u0035\u0094\u002a\u0036\u00cf\u00aa\u00b0";
        private const string DeletedId = "\u005f\u00d1\u0043\u008e\u00f8\u0062\u0079\u0080\u00bb\u00d6\u00f7\u00b6\u00d2\u00b5\u006f\u00d8";

        private static void AddIncrementalUpdateCases()
        {
            string suite = "Writer > Incremental update";

            Add(suite, "should update a file with new objects",
                In("originalData = new Uint8Array();",
                   "changes.put(Ref.get(123, 0x2d), { data: \"abc\\n\" }); changes.put(Ref.get(456, 0x4e), { data: \"defg\\n\" });",
                   "xrefInfo = { newRef: Ref.get(789, 0), startXRef: 314, fileIds: [\"id\", \"\"], rootRef: null, infoRef: null, encryptRef: null, filename: \"foo.pdf\", infoMap: new Map() };",
                   "incrementalUpdate({ originalData, xrefInfo, changes, xref: {}, useXrefStream: true }), then the same with useXrefStream: false"),
                "useXrefStream: true",
                "\nabc\n" +
                "defg\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 456 1 789 1] " +
                "/W [1 1 1] /ID [(id) (" + Id + ")] " +
                "/Length 9>> stream\n" +
                "\u0001\u0001\u002d" +
                "\u0001\u0005\u004e" +
                "\u0001\u000a\u0000\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "10\n" +
                "%%EOF\n",
                "useXrefStream: false",
                "\nabc\n" +
                "defg\n" +
                "xref\n" +
                "123 1\n" +
                "0000000001 00045 n\r\n" +
                "456 1\n" +
                "0000000005 00078 n\r\n" +
                "789 1\n" +
                "0000000010 00000 n\r\n" +
                "trailer\n" +
                "<< /Prev 314 /Size 789 " +
                "/ID [(id) (" + Id + ")]>>\n" +
                "startxref\n" +
                "10\n" +
                "%%EOF\n");

            Add(suite, "should update a file, missing the /ID-entry, with new objects",
                In("originalData = new Uint8Array();", "changes.put(Ref.get(123, 0x2d), { data: \"abc\\n\" });",
                   "xrefInfo = { newRef: Ref.get(789, 0), startXRef: 314, fileIds: null, rootRef: null, infoRef: null, encryptRef: null, filename: \"foo.pdf\", infoMap: new Map() };",
                   "incrementalUpdate({ originalData, xrefInfo, changes, xref: {}, useXrefStream: true })"),
                "useXrefStream: true",
                "\nabc\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 789 1] " +
                "/W [1 1 1] /Length 6>> stream\n" +
                "\u0001\u0001\u002d" +
                "\u0001\u0005\u0000\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n");
        }

        private static void AddWriteDictCases()
        {
            string suite = "Writer > writeDict";

            Add(suite, "should write a Dict",
                In("dict.set(\"A\", Name.get(\"B\")); dict.set(\"B\", Ref.get(123, 456)); dict.set(\"C\", 789); dict.set(\"D\", \"hello world\");",
                   "dict.set(\"E\", \"(hello\\\\world)\"); dict.set(\"F\", [1.23001, 4.50001, 6]);",
                   "gdict.set(\"H\", 123.00001); stream = new StringStream(\"a stream\", new Dict()); stream.dict.set(\"Length\", 8); gdict.set(\"I\", stream); dict.set(\"G\", gdict);",
                   "dict.set(\"J\", true); dict.set(\"K\", false); dict.set(\"NullArr\", [null, 10]); dict.set(\"NullVal\", null);",
                   "writeDict(dict, buffer, null)"),
                "buffer.join(\"\")",
                "<< /A /B /B 123 456 R /C 789 /D (hello world) " +
                "/E (\\(hello\\\\world\\)) /F [1.23001 4.50001 6] " +
                "/G << /H 123.00001 /I << /Length 8>> stream\n" +
                "a stream\n" +
                "endstream>> /J true /K false " +
                "/NullArr [null 10] /NullVal null>>");

            Add(suite, "should write a Dict in escaping PDF names",
                In("dict.set(\"\\xfeA#\", Name.get(\"hello\")); dict.set(\"B\", Name.get(\"#hello\")); dict.set(\"C\", Name.get(\"he\\xfello\\xff\"));",
                   "writeDict(dict, buffer, null)"),
                "buffer.join(\"\")", "<< /#feA#23 /hello /B /#23hello /C /he#fello#ff>>");

            // /Name defaults to /Identity (ISO 32000-1, Table 14).
            Add(suite, "should encrypt a stream with its Crypt filter [cryptFilterName null]",
                In("string = \"a\".repeat(300); transform = { encryptString: s => s, encryptStream: s => s.toUpperCase() };",
                   "stream = new StringStream(string, new Dict()); stream.dict.set(\"Filter\", Name.get(\"Crypt\")); writeValue(stream, buffer, transform)"),
                "buffer.join(\"\")", "<< /Filter /Crypt /Length 300>> stream\n" + new string('A', 300) + "\nendstream",
                "encryptStream.calls.mostRecent().args[2]", "/Identity");
            // /Crypt must stay first, even for long streams.
            Add(suite, "should encrypt a stream with its Crypt filter [cryptFilterName \"StdCF\"]",
                In("string = \"a\".repeat(300); transform = { encryptString: s => s, encryptStream: s => s.toUpperCase() };",
                   "stream.dict.set(\"Filter\", Name.get(\"Crypt\")); params.set(\"Name\", Name.get(\"StdCF\")); stream.dict.set(\"DecodeParms\", params); writeValue(stream, buffer, transform)"),
                "buffer.join(\"\")", "<< /Filter /Crypt /DecodeParms << /Name /StdCF>> /Length 300>> stream\n" + new string('A', 300) + "\nendstream",
                "encryptStream.calls.mostRecent().args[2]", "/StdCF");

            Add(suite, "should remove a Crypt filter when the stream isn't encrypted [single filter]",
                In("string = \"616263>\"; cryptParams.set(\"Name\", Name.get(\"Identity\"));",
                   "stream.dict.set(\"Filter\", Name.get(\"Crypt\")); stream.dict.set(\"DecodeParms\", cryptParams); writeValue(stream, buffer, null)"),
                "buffer.join(\"\")", "<< /Length 7>> stream\n616263>\nendstream");
            Add(suite, "should remove a Crypt filter when the stream isn't encrypted [array of filters]",
                In("string = \"616263>\"; cryptParams.set(\"Name\", Name.get(\"Identity\"));",
                   "stream.dict.set(\"Filter\", [Name.get(\"Crypt\"), Name.get(\"ASCIIHexDecode\")]); stream.dict.set(\"DecodeParms\", [cryptParams, null]); writeValue(stream, buffer, null)"),
                "buffer.join(\"\")", "<< /Filter [/ASCIIHexDecode] /DecodeParms [null] /Length 7>> stream\n616263>\nendstream");

            Add(suite, "should not compress a metadata stream",
                In("string = \"a\".repeat(300);  // above the compression threshold",
                   "stream.dict.setIfName(\"Type\", \"Metadata\"); stream.dict.setIfName(\"Subtype\", \"XML\"); writeValue(stream, buffer, null)"),
                "buffer.join(\"\")", "<< /Type /Metadata /Subtype /XML /Length 300>> stream\n" + new string('a', 300) + "\nendstream");
        }

        private static void AddXfaCases()
        {
            Add("Writer > XFA", "should update AcroForm when no datasets in XFA array",
                In("originalData = new Uint8Array(); changes = new RefMap();",
                   "acroForm.set(\"XFA\", [\"preamble\", Ref.get(123, 0), \"postamble\", Ref.get(456, 0)]); acroFormRef = Ref.get(789, 0); xfaDatasetsRef = Ref.get(101112, 0); xfaData = \"<hello>world</hello>\";",
                   "xrefInfo = { newRef: Ref.get(131415, 0), startXRef: 314, fileIds: null, rootRef: null, infoRef: null, encryptRef: null, filename: \"foo.pdf\", infoMap: new Map() };",
                   "incrementalUpdate({ originalData, xrefInfo, changes, hasXfa: true, xfaDatasetsRef, hasXfaDatasetsEntry: false, acroFormRef, acroForm, xfaData, xref: {}, useXrefStream: true })"),
                "data",
                "\n" +
                "789 0 obj\n" +
                "<< /XFA [(preamble) 123 0 R (datasets) 101112 0 R (postamble) 456 0 R]>>\n" +
                "endobj\n" +
                "101112 0 obj\n" +
                "<< /Type /EmbeddedFile /Length 20>> stream\n" +
                "<hello>world</hello>\n" +
                "endstream\n" +
                "endobj\n" +
                "131415 0 obj\n" +
                "<< /Prev 314 /Size 131416 /Type /XRef /Index [789 1 101112 1 131415 1] /W [1 1 0] /Length 6>> stream\n" +
                "\u0001\u0001\u0001[\u0001\u00b9\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "185\n" +
                "%%EOF\n");
        }

        private static void AddNumberCases()
        {
            string suite = "Writer > writeValue numbers";
            Add(suite, "should write integers unchanged",
                In("serialize(value) = writeValue(value, buffer, null); buffer.join(\"\")"),
                "serialize(0)", "0", "serialize(1)", "1", "serialize(-42)", "-42", "serialize(123456789)", "123456789");
            Add(suite, "should write normal floats without trailing zeros",
                In("serialize(value)"),
                "serialize(1.5)", "1.5", "serialize(-3.14)", "-3.14", "serialize(1.23001)", "1.23001",
                "serialize(1.1)", "1.1", "serialize(2.0)", "2");
            Add(suite, "should not use scientific notation for very small numbers",
                In("serialize(value)  // JavaScript's toString() would produce e.g. \"8e-6\", which is invalid PDF"),
                "serialize(0.000008)", "0.000008", "serialize(0.000001)", "0.000001", "serialize(0.0000001)", "0.0000001", "serialize(-0.000008)", "-0.000008");
            Add(suite, "should not use scientific notation for very large numbers",
                In("serialize(value)  // JavaScript's toString() and toFixed() produce scientific notation from 1e21 on; the exact digits of the double are written"),
                "serialize(1e10)", "10000000000",
                "serialize(1.5e6)", "1500000",
                "serialize(1e20)", "100000000000000000000",
                "serialize(1e21)", "1000000000000000000000",
                "serialize(1e30)", "1000000000000000019884624838656",
                "serialize(-1e30)", "-1000000000000000019884624838656",
                "serialize(1e100).length", 101);
            Add(suite, "should round to at most 10 decimal places",
                In("serialize(1 / 3)  // 1/3 has infinite decimals; must be capped at 10 places"),
                "serialize(1 / 3) matches", "^0\\.\\d{1,10}$",
                "decimals of serialize(1 / 3) at most", 10);
            Add(suite, "should handle zero and negative zero",
                In("serialize(value)"),
                "serialize(0)", "0", "serialize(-0)", "0");
        }

        private static void AddDeletedObjectCases()
        {
            string suite = "Writer";
            Add(suite, "should update a file with a deleted object",
                In("originalData = new Uint8Array(); changes.put(Ref.get(123, 0x2d), { data: null }); changes.put(Ref.get(456, 0x4e), { data: \"abc\\n\" });",
                   "xrefInfo = { newRef: Ref.get(789, 0), startXRef: 314, fileIds: [\"id\", \"\"], rootRef: null, infoRef: null, encryptRef: null, filename: \"foo.pdf\", infoMap: new Map() };",
                   "incrementalUpdate({ originalData, xrefInfo, changes, xref: {}, useXrefStream: true }), then the same with useXrefStream: false"),
                "useXrefStream: true",
                "\nabc\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 456 1 789 1] " +
                "/W [1 1 1] /ID [(id) (" + DeletedId + ")] " +
                "/Length 9>> stream\n" +
                "\u0000\u0000\u002e" +
                "\u0001\u0001\u004e" +
                "\u0001\u0005\u0000\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n",
                "useXrefStream: false",
                "\nabc\n" +
                "xref\n" +
                "123 1\n" +
                "0000000000 00046 f\r\n" +
                "456 1\n" +
                "0000000001 00078 n\r\n" +
                "789 1\n" +
                "0000000005 00000 n\r\n" +
                "trailer\n" +
                "<< /Prev 314 /Size 789 " +
                "/ID [(id) (" + DeletedId + ")]>>\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n");
        }
    }
}
