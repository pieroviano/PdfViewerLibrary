// Round trips of the incremental writer over encrypted files of the pdf.js corpus (test/pdfs), pdf.js commit 79cabe36,
// Apache-2.0, Copyright Mozilla Foundation. Passwords come from pdf.js test/test_manifest.json.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Writing.RoundTripHelpers;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public class EncryptedRoundTripTests
    {
        // file, password
        public static IEnumerable<object[]> Files()
        {
            yield return new object[] { "bug900822.pdf", "" };                  // RC4 40 bit (V1)
            yield return new object[] { "issue17215.pdf", "" };                 // RC4 128 bit (V2)
            yield return new object[] { "issue15893_reduced.pdf", "test" };    // RC4, opened through xref recovery
            yield return new object[] { "issue3371.pdf", "ELXRTQWS" };         // V4 crypt filters, xref stream
            yield return new object[] { "bug1782186.pdf", "Hello" };           // V4 crypt filters
            yield return new object[] { "crypt_filters.pdf", "" };             // V4 crypt filters, several
            yield return new object[] { "issue9972-1.pdf", "" };               // V4
            yield return new object[] { "bug1815476.pdf", "" };                // V4, xref stream
            yield return new object[] { "issue17069.pdf", "" };                // V4, xref stream
            yield return new object[] { "issue6010_1.pdf", "abc" };            // AES-256 R5/R6
            yield return new object[] { "issue6010_2.pdf", "\u00E6\u00F8\u00E5" };
            yield return new object[] { "issue21579.pdf", "p\u00e4ssw\u00f6rt" };
            yield return new object[] { "saslprep-r6.pdf", "S\u00AASL\u00ADprep" };
            yield return new object[] { "empty_protected.pdf", "" };           // AES-256, xref stream
            yield return new object[] { "issue7665.pdf", "" };                 // AES-256
            yield return new object[] { "secHandler.pdf", "" };                // AES-256, xref stream
            yield return new object[] { "pr6531_1.pdf", "asdfasdf" };          // AES-256, xref stream
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void EncryptedValuesRoundTrip(string name, string password)
        {
            byte[] original = Corpus.ReadPdf(name);
            PdfFile file = PdfFile.Open(original, password);
            Assert.NotNull(file.Xref.Encrypt);

            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

            // The new strings and the stream data are encrypted, never written in clear.
            // (Unless the file's /StrF is /Identity, like bug1782186.pdf.)
            var factory = (CipherTransformFactory)file.Xref.Encrypt;
            bool stringsEncrypted = factory.Strf == null || factory.Strf.Value != "Identity";
            string tail = Tail(original, saved);
            if (stringsEncrypted) Assert.DoesNotContain(Secret, tail);

            Assert.Throws<PasswordException>(() => PdfFile.Open(saved, "definitely wrong password"));
            PdfFile reopened = PdfFile.Open(saved, password);
            AssertStandardChanges(reopened, extraRef);
            AssertStructure(original, saved, reopened, changes);

            // The /Encrypt entry and the first /ID element (which the keys derive from) are kept as they were.
            Assert.Equal(file.Trailer.GetRaw("Encrypt") is Ref, reopened.Trailer.GetRaw("Encrypt") is Ref);
            var idsBefore = file.Trailer.Get("ID") as List<object>;
            var idsAfter = reopened.Trailer.Get("ID") as List<object>;
            if (idsBefore != null) Assert.Equal(idsBefore[0], idsAfter[0]);

            // A second update on top of the first still decrypts.
            Ref secondRef;
            PdfChangeSet second = StandardChanges(reopened, out secondRef, "Second");
            byte[] saved2 = PdfDocumentWriter.SaveIncremental(reopened, saved, second);
            PdfFile final = PdfFile.Open(saved2, password);
            AssertStandardChanges(final, secondRef, "Second");
            Assert.Equal(Secret, ((Dict)final.Xref.Fetch(extraRef)).Get("Text"));
        }

        [Theory]
        [InlineData("bug900822.pdf", "")]
        [InlineData("issue17215.pdf", "")]
        [InlineData("issue3371.pdf", "ELXRTQWS")]
        [InlineData("issue6010_1.pdf", "abc")]
        [InlineData("secHandler.pdf", "")]
        public void UncompressedStreamDataIsEncrypted(string name, string password)
        {
            byte[] original = Corpus.ReadPdf(name);
            PdfFile file = PdfFile.Open(original, password);
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            // A filter that is never recompressed, so the clear text would show if it were not encrypted.
            var dict = new Dict();
            dict.Set("Filter", Name.Get("LZWDecode"));
            Ref r = changes.PutNew(new StringStream(StreamText(), dict));
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

            Assert.DoesNotContain(Secret, Tail(original, saved));
            PdfFile reopened = PdfFile.Open(saved, password);
            var stream = (BaseStream)reopened.Xref.Fetch(r);
            // /Length is the encrypted length: with AES the IV and the padding add to it.
            Assert.True(PdfNumber.ToInt(stream.Dict.Get("Length")) >= StreamText().Length);
            Assert.Equal(StreamText(), CoreUtils.BytesToString(stream.GetOriginalStream().GetBytes()));
        }

        [Fact]
        public void EveryCipherFlavourIsCovered()
        {
            var seen = new HashSet<string>();
            foreach (object[] f in Files())
            {
                PdfFile file = PdfFile.Open(Corpus.ReadPdf((string)f[0]), (string)f[1]);
                var factory = (CipherTransformFactory)file.Xref.Encrypt;
                if (factory.Algorithm == 1) seen.Add("RC4-40");
                else if (factory.Algorithm == 2) seen.Add("RC4-128");
                else
                {
                    foreach (var kv in factory.Cf.GetRawEntries())
                    {
                        var cf = factory.Cf.Get(kv.Key) as Dict;
                        var cfm = cf != null ? cf.Get("CFM") as Name : null;
                        if (cfm != null && (factory.Strf != null && factory.Strf.Value == kv.Key || factory.Stmf != null && factory.Stmf.Value == kv.Key))
                            seen.Add(factory.Algorithm == 5 ? "AESV3" : cfm.Value);
                    }
                }
            }
            Assert.Contains("RC4-40", seen);
            Assert.Contains("RC4-128", seen);
            Assert.Contains("AESV2", seen);
            Assert.Contains("AESV3", seen);
        }

        [Fact]
        public void EncryptedStringsDifferBetweenSavesWithAes()
        {
            // AES uses a random IV: the same string encrypts to different bytes each time, and both decrypt.
            byte[] original = Corpus.ReadPdf("issue6010_1.pdf");
            PdfFile file = PdfFile.Open(original, "abc");
            Ref r1, r2;
            byte[] a = PdfDocumentWriter.SaveIncremental(file, original, StandardChanges(file, out r1));
            byte[] b = PdfDocumentWriter.SaveIncremental(file, original, StandardChanges(file, out r2));
            Assert.Equal(r1, r2);
            Assert.NotEqual(Tail(original, a), Tail(original, b));
            AssertStandardChanges(PdfFile.Open(a, "abc"), r1);
            AssertStandardChanges(PdfFile.Open(b, "abc"), r2);
        }

        [Fact]
        public void TheEncryptDictionaryItselfIsNotEncrypted()
        {
            // Rewriting an indirect /Encrypt dictionary must leave it readable with the same key.
            byte[] original = Corpus.ReadPdf("issue17215.pdf");
            PdfFile file = PdfFile.Open(original, "");
            var encryptRef = file.Trailer.GetRaw("Encrypt") as Ref;
            if (encryptRef == null) return;
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            changes.Put(encryptRef, file.Trailer.Get("Encrypt"));
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);
            PdfFile reopened = PdfFile.Open(saved, "");
            Assert.True(DeepEqual(file.Trailer.Get("Encrypt"), reopened.Trailer.Get("Encrypt")));
        }

        [Fact]
        public void ChangedExistingEncryptedObjectsKeepTheirValues()
        {
            byte[] original = Corpus.ReadPdf("issue6010_1.pdf");
            PdfFile file = PdfFile.Open(original, "abc");
            // Rewrite the first pages' objects unchanged: strings and streams are decrypted on read and re-encrypted on write.
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            var rewritten = new List<int>();
            for (int num = 1; num < 40 && rewritten.Count < 12; num++)
            {
                object v = TryFetch(file, num);
                if (v == null || v is string && ((string)v).StartsWith("ERR:")) continue;
                changes.Put(Ref.Get(num, 0), v);
                rewritten.Add(num);
            }
            Assert.NotEmpty(rewritten);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);
            PdfFile reopened = PdfFile.Open(saved, "abc");
            foreach (int num in rewritten)
            {
                Assert.True(DeepEqual(TryFetch(file, num), TryFetch(reopened, num)), "object " + num);
            }
        }
    }
}
