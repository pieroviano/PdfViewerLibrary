// Test fixture code for the AcroForm work; original code, no pdf.js port.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class FormPdfBuilderTests
    {
        public static IEnumerable<object[]> Variants()
        {
            foreach (FormEncryption e in new[] { FormEncryption.None, FormEncryption.Rc4_40, FormEncryption.Rc4_128, FormEncryption.Aes128, FormEncryption.Aes256 })
            {
                yield return new object[] { false, e };
                yield return new object[] { true, e };
            }
        }

        private static FormPdfBuilder Variant(bool stream, FormEncryption e)
        {
            var b = new FormPdfBuilder();
            if (stream) b.XrefStream();
            if (e != FormEncryption.None) b.Encrypt(e);
            return FormFixtures.BuildFull(b);
        }

        private static ReadField Find(List<ReadField> fields, string name)
        {
            foreach (ReadField f in fields) if (f.FullName == name) return f;
            throw new Xunit.Sdk.XunitException("field not found: " + name);
        }

        [Theory]
        [MemberData(nameof(Variants))]
        public void EveryVariantOpensWithoutRecoveryAndReadsBack(bool stream, FormEncryption enc)
        {
            FormPdfBuilder b = Variant(stream, enc);
            byte[] bytes = b.Build();
            PdfFile file = PdfFile.Open(bytes, b.Password);

            Assert.False(file.Xref.ParsedWithRecovery);
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            Assert.Equal(stream, text.Contains("/Type /XRef"));
            Assert.Equal(!stream, text.Contains("\nxref\n0 "));
            Assert.Equal(stream, text.Contains("/Type /ObjStm"));
            Assert.Equal(enc != FormEncryption.None, text.Contains("/Filter /Standard"));
            Assert.Equal(1, file.Catalog.NumPages);

            List<ReadField> fields = FormFixtures.ReadFields(file);
            var names = new List<string>();
            foreach (ReadField f in fields) names.Add(f.FullName);
            Assert.Equal(FormFixtures.FullFieldNames, names.ToArray());

            ReadField text1 = Find(fields, "text");
            Assert.Equal("Tx", text1.FT);
            Assert.Equal("Hello", text1.V);
            Assert.Equal("/Helv 12 Tf 0 g", text1.DA);
            Assert.Equal(FormFlags.Multiline, Find(fields, "multiline").Ff);
            Assert.Equal("Line 1\rLine 2", Find(fields, "multiline").V);
            Assert.Equal(FormFlags.Password, Find(fields, "password").Ff);
            ReadField comb = Find(fields, "comb");
            Assert.Equal(FormFlags.Comb, comb.Ff);
            Assert.Equal(8, comb.Dict.Get("MaxLen"));
            Assert.Equal(1, Find(fields, "centered").Dict.Get("Q"));
            Assert.Equal(2, Find(fields, "right").Dict.Get("Q"));
            Assert.Equal("/Helv 0 Tf 0 g", Find(fields, "auto").DA);

            ReadField check = Find(fields, "check");
            Assert.Equal("Btn", check.FT);
            Assert.True(Primitives.IsName(check.V, "Choice1"));
            Dict checkN = (Dict)((Dict)check.Widgets[0].Get("AP")).Get("N");
            Assert.Equal(new[] { "Choice1", "Off" }, new List<string>(checkN.GetKeys()).ToArray());
            Assert.True(Primitives.IsName(check.Widgets[0].Get("AS"), "Choice1"));
            Assert.IsAssignableFrom<BaseStream>(checkN.Get("Choice1"));

            ReadField radio = Find(fields, "radio");
            Assert.Equal(FormFlags.Radio | FormFlags.NoToggleToOff, radio.Ff);
            Assert.Equal(3, radio.Widgets.Count);
            Assert.True(Primitives.IsName(radio.V, "B"));
            Assert.True(Primitives.IsName(radio.Widgets[1].Get("AS"), "B"));
            Assert.True(Primitives.IsName(radio.Widgets[0].Get("AS"), "Off"));
            ReadField unison = Find(fields, "unison");
            Assert.NotEqual(0, unison.Ff & FormFlags.RadiosInUnison);
            Assert.Equal(2, unison.Widgets.Count);

            Assert.Equal(FormFlags.PushButton, Find(fields, "push").Ff);

            ReadField combo = Find(fields, "combo");
            Assert.Equal("Ch", combo.FT);
            Assert.Equal(FormFlags.Combo, combo.Ff);
            Assert.Equal(new object[] { "one", "two", "three" }, ((List<object>)combo.Dict.GetArray("Opt")).ToArray());
            ReadField comboEdit = Find(fields, "comboEdit");
            Assert.Equal(FormFlags.Combo | FormFlags.Edit, comboEdit.Ff);
            var pair = (List<object>)((List<object>)comboEdit.Dict.GetArray("Opt"))[1];
            Assert.Equal(new object[] { "e2", "Second" }, pair.ToArray());
            Assert.Equal("green", Find(fields, "list").V);
            ReadField multi = Find(fields, "multilist");
            Assert.Equal(FormFlags.MultiSelect, multi.Ff);
            Assert.Equal(new object[] { "b", "d" }, ((List<object>)multi.V).ToArray());
            Assert.Equal(new object[] { 1, 3 }, ((List<object>)multi.Dict.GetArray("I")).ToArray());
            Assert.Equal(1, multi.Dict.Get("TI"));

            Assert.Equal("Sig", Find(fields, "sigEmpty").FT);
            Assert.Null(Find(fields, "sigEmpty").V);
            Dict sig = (Dict)Find(fields, "sigSigned").V;
            Assert.True(Primitives.IsName(sig.Get("SubFilter"), "adbe.pkcs7.detached"));
            Assert.Equal("Test Signer", sig.Get("Name"));

            ReadField child = Find(fields, "inh.child");
            Assert.False(child.Dict.Has("FT"));
            Assert.False(child.Dict.Has("V"));
            Assert.Equal("Tx", child.FT);
            Assert.Equal(FormFlags.Multiline, child.Ff);
            Assert.Equal("Inherited", child.V);
            Assert.Equal("/Helv 12 Tf 0 g", child.DA);

            ReadField sep = Find(fields, "separate");
            Assert.False(sep.Dict.Has("Rect"));
            Assert.Single(sep.Widgets);
            Assert.True(sep.Widgets[0].Has("Rect"));
            Assert.Equal("Kid widget", sep.V);
            Assert.False(sep.Widgets[0].Has("T"));

            Assert.False(Find(fields, "noAp").Dict.Has("AP"));
            Assert.Equal(FormFlags.AnnotHidden, Find(fields, "hidden").Dict.Get("F"));
            Assert.Equal(FormFlags.AnnotPrint | FormFlags.AnnotNoView, Find(fields, "noView").Dict.Get("F"));

            // Every widget is on the page and the page reads its annotations.
            Dict page = file.Catalog.GetPageDict(0).Dict;
            Assert.Equal(1, file.Catalog.NumPages);
            Assert.NotNull(page);
            var annots = (List<object>)page.GetArray("Annots");
            int widgets = 0;
            foreach (ReadField f in fields) widgets += f.Widgets.Count;
            Assert.Equal(widgets, annots.Count);

            Dict acro = (Dict)file.Root.Get("AcroForm");
            Assert.Equal("/Helv 0 Tf 0 g", acro.Get("DA"));
            Dict fonts = (Dict)((Dict)acro.Get("DR")).Get("Font");
            Assert.True(fonts.Has("Helv"));
            Assert.True(fonts.Has("ZaDb"));
            Assert.False(acro.Has("NeedAppearances"));
        }

        [Theory]
        [InlineData(FormEncryption.Rc4_40, 2, 1)]
        [InlineData(FormEncryption.Rc4_128, 3, 2)]
        [InlineData(FormEncryption.Aes128, 4, 4)]
        [InlineData(FormEncryption.Aes256, 6, 5)]
        public void EncryptedVariantsDeclareTheirHandler(FormEncryption enc, int revision, int version)
        {
            var b = FormFixtures.BuildFull(new FormPdfBuilder().Encrypt(enc));
            PdfFile file = PdfFile.Open(b.Build(), FormPdfBuilder.UserPassword);
            Dict encrypt = (Dict)file.Trailer.Get("Encrypt");
            Assert.Equal(revision, encrypt.Get("R"));
            Assert.Equal(version, encrypt.Get("V"));
        }

        [Theory]
        [InlineData(FormEncryption.Rc4_40)]
        [InlineData(FormEncryption.Rc4_128)]
        [InlineData(FormEncryption.Aes128)]
        [InlineData(FormEncryption.Aes256)]
        public void EncryptedVariantsRejectMissingAndWrongPasswordsAndAcceptTheOwnerPassword(FormEncryption enc)
        {
            byte[] bytes = FormFixtures.BuildFull(new FormPdfBuilder().Encrypt(enc)).Build();
            Assert.Equal(PasswordReason.NeedPassword, Assert.Throws<PasswordException>(() => PdfFile.Open(bytes)).Reason);
            Assert.Equal(PasswordReason.IncorrectPassword, Assert.Throws<PasswordException>(() => PdfFile.Open(bytes, "nope")).Reason);
            PdfFile owner = PdfFile.Open(bytes, FormPdfBuilder.OwnerPassword);
            Assert.Equal("Hello", Find(FormFixtures.ReadFields(owner), "text").V);
        }

        [Fact]
        public void StringsAndStreamsAreReallyEncrypted()
        {
            byte[] plain = FormFixtures.BuildFull(new FormPdfBuilder().FlateContent()).Build();
            byte[] aes = FormFixtures.BuildFull(new FormPdfBuilder().Encrypt(FormEncryption.Aes128)).Build();
            string t1 = Encoding.GetEncoding(28591).GetString(plain);
            string t2 = Encoding.GetEncoding(28591).GetString(aes);
            Assert.Contains("(Hello)", t1);
            Assert.DoesNotContain("(Hello)", t2);
            Assert.DoesNotContain("Hello", t2);
            Assert.DoesNotContain("Form fixture", t2);
        }

        [Fact]
        public void FlateContentRoundTripsThroughTheEngine()
        {
            var b = FormFixtures.BuildFull(new FormPdfBuilder().FlateContent().XrefStream());
            PdfFile file = PdfFile.Open(b.Build());
            Assert.False(file.Xref.ParsedWithRecovery);
            ReadField check = Find(FormFixtures.ReadFields(file), "check");
            BaseStream on = (BaseStream)((Dict)((Dict)check.Widgets[0].Get("AP")).Get("N")).Get("Choice1");
            Assert.Equal("q BT /ZaDb 12 Tf 0 g 2 2 Td (4) Tj ET Q", Encoding.ASCII.GetString(on.GetBytes()));
        }

        [Fact]
        public void BuildIsRepeatableWithoutAesEncryption()
        {
            foreach (bool xrefStream in new[] { false, true })
            {
                foreach (FormEncryption kind in new[] { FormEncryption.None, FormEncryption.Rc4_40, FormEncryption.Rc4_128 })
                {
                    FormPdfBuilder b = new FormPdfBuilder();
                    if (xrefStream) b.XrefStream();
                    if (kind != FormEncryption.None) b.Encrypt(kind);
                    FormFixtures.BuildFull(b);
                    Assert.True(b.Build().SequenceEqual(b.Build()), "xrefStream " + xrefStream + ", " + kind);
                }
            }
        }

        [Fact]
        public void AesBuildsDifferInTheirRandomIvsButReadTheSame()
        {
            foreach (FormEncryption kind in new[] { FormEncryption.Aes128, FormEncryption.Aes256 })
            {
                FormPdfBuilder b = FormFixtures.BuildFull(new FormPdfBuilder().Encrypt(kind));
                byte[] first = b.Build(), second = b.Build();
                Assert.False(first.SequenceEqual(second), kind + ": identical bytes, the IVs should be random");
                var names = new List<string>();
                foreach (ReadField f in FormFixtures.ReadFields(PdfFile.Open(first, FormPdfBuilder.UserPassword))) names.Add(f.FullName);
                var again = new List<string>();
                foreach (ReadField f in FormFixtures.ReadFields(PdfFile.Open(second, FormPdfBuilder.UserPassword))) again.Add(f.FullName);
                Assert.Equal(names, again);
                Assert.Equal(FormFixtures.FullFieldNames.Length, names.Count);
            }
        }

        [Fact]
        public void DocumentOptionsAreWritten()
        {
            var b = new FormPdfBuilder().NeedAppearances().SigFlags(3).WithoutDocumentResources();
            b.Text("t");
            PdfFile file = PdfFile.Open(b.Build());
            Dict acro = (Dict)file.Root.Get("AcroForm");
            Assert.Equal(true, acro.Get("NeedAppearances"));
            Assert.Equal(3, acro.Get("SigFlags"));
            Assert.False(acro.Has("DR"));
            Assert.False(acro.Has("DA"));
        }

        [Fact]
        public void WidgetsFollowTheCurrentPageAndFieldsGetDistinctRects()
        {
            var b = new FormPdfBuilder();
            FormField a = b.Text("a");
            FormField c = b.Text("c");
            int page2 = b.AddPage(300, 400);
            FormField d = b.Text("d");
            PdfFile file = PdfFile.Open(b.Build());
            Assert.Equal(2, file.Catalog.NumPages);
            Assert.NotEqual(((List<object>)a.Dict.Get("Rect"))[1], ((List<object>)c.Dict.Get("Rect"))[1]);
            Assert.Equal(1, page2);
            Assert.Equal(b.PageObjectNumber(1), ((Ref)d.Dict.Get("P")).Num);
            Assert.Equal(b.PageObjectNumber(0), ((Ref)a.Dict.Get("P")).Num);
        }

        [Fact]
        public void XrefOffsetsPointAtObjectHeaders()
        {
            byte[] bytes = FormFixtures.BuildFull().Build();
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            int xref = text.LastIndexOf("\nxref\n", StringComparison.Ordinal) + 1;
            string[] lines = text.Substring(xref).Split('\n');
            int count = int.Parse(lines[1].Split(' ')[1]);
            for (int n = 1; n < count; n++)
            {
                int offset = int.Parse(lines[2 + n].Substring(0, 10));
                Assert.StartsWith(n + " 0 obj", text.Substring(offset, 20));
            }
        }
    }
}
