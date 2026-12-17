// Tests over encrypted files of the pdf.js corpus (test/pdfs), pdf.js commit 79cabe36, Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Crypto
{
    public class CryptoCorpusTests
    {
        private sealed class Doc : IXRef
        {
            public readonly byte[] Data;
            public readonly string Text;
            public Dict EncryptDict;
            public string FileId;

            public Doc(string path)
            {
                Data = File.ReadAllBytes(path);
                Text = Encoding.GetEncoding(28591).GetString(Data);
                Dict trailer;
                int t = Text.LastIndexOf("trailer", StringComparison.Ordinal);
                if (t >= 0)
                {
                    trailer = (Dict)ParserAt(t + "trailer".Length).GetObj();
                }
                else
                {
                    // Cross-reference stream: the /Encrypt entry sits in the stream dictionary.
                    int e = Text.IndexOf("/Encrypt", StringComparison.Ordinal);
                    Assert.True(e >= 0, "no /Encrypt in " + path);
                    int obj = Text.LastIndexOf("obj", e, StringComparison.Ordinal);
                    trailer = (Dict)ParserAt(obj + 3).GetObj();
                }
                EncryptDict = (Dict)trailer.Get("Encrypt");
                FileId = (string)((List<object>)trailer.Get("ID"))[0];
            }

            private Parser ParserAt(int pos)
            {
                return new Parser(new Lexer(new Core.Stream(Data, pos, Data.Length - pos)), this, false);
            }

            public int FindObject(int num)
            {
                Match m = Regex.Match(Text, @"(?<![0-9])" + num + @" 0 obj");
                Assert.True(m.Success, "object " + num + " not found");
                return m.Index + m.Length;
            }

            public object Fetch(Ref r, bool suppressEncryption = false)
            {
                return ParserAt(FindObject(r.Num)).GetObj();
            }

            public object FetchIfRef(object o)
            {
                var r = o as Ref;
                return r != null ? Fetch(r) : o;
            }

            public object PdfManager { get { return null; } }

            public Dict ReadDict(int num, ICipherTransform cipher = null)
            {
                return (Dict)ParserAt(FindObject(num)).GetObj(cipher);
            }

            /// <summary>Raw (still encrypted) stream bytes of object <paramref name="num"/> as a stream carrying its dict.</summary>
            public BaseStream RawStream(int num, out Dict dict)
            {
                int start = FindObject(num);
                dict = (Dict)ParserAt(start).GetObj();
                int s = Text.IndexOf("stream", start, StringComparison.Ordinal) + "stream".Length;
                if (Data[s] == 0x0D) s++;
                if (Data[s] == 0x0A) s++;
                int length = (int)dict.Get("Length");
                return new Core.Stream(Data, s, length, dict);
            }

            public byte[] DecryptStreamBytes(CipherTransformFactory factory, int num)
            {
                Dict dict;
                BaseStream raw = RawStream(num, out dict);
                ICipherTransform transform = factory.CreateCipherTransform(num, 0);
                return transform.CreateStream(raw, raw.Length).GetBytes();
            }
        }

        private static string CorpusDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortSources\pdf.js";
            string pdfs = Path.Combine(dir, "test", "pdfs");
            Assert.True(Directory.Exists(pdfs),
                "pdf.js corpus not found at '" + pdfs + "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout.");
            return pdfs;
        }

        private static Doc Open(string file)
        {
            string path = Path.Combine(CorpusDir(), file);
            Assert.True(File.Exists(path), "corpus file missing: " + path);
            return new Doc(path);
        }

        private static byte[] Inflate(byte[] zlib)
        {
            // zlib header: deflate method, valid check bits.
            Assert.Equal(8, zlib[0] & 0x0F);
            Assert.Equal(0, ((zlib[0] << 8) | zlib[1]) % 31);
            using (var input = new MemoryStream(zlib, 2, zlib.Length - 2))
            using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                var buf = new byte[4096];
                int n;
                while ((n = deflate.Read(buf, 0, buf.Length)) > 0) output.Write(buf, 0, n);
                return output.ToArray();
            }
        }

        private static string Latin1(byte[] b)
        {
            return Encoding.GetEncoding(28591).GetString(b);
        }

        [Theory]
        [InlineData("issue19484_1.pdf", 39)]
        [InlineData("issue19484_2.pdf", 39)]
        public void V4ShortKeyIsExtendedTo16Bytes(string file, int hintStreamNum)
        {
            Doc doc = Open(file);
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, "");
            Assert.Equal(4, factory.Algorithm);
            Assert.NotNull(factory.EncryptionKey);
            Assert.Equal(16, factory.EncryptionKey.Length);
            // A wrong key would not yield a valid zlib stream.
            byte[] plain = Inflate(doc.DecryptStreamBytes(factory, hintStreamNum));
            Assert.True(plain.Length > 0);
        }

        [Fact]
        public void V4ShortKeyObjectStreamDecryptsToObjectHeader()
        {
            Doc doc = Open("issue19484_2.pdf");
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, "");
            byte[] plain = Inflate(doc.DecryptStreamBytes(factory, 20));
            // /N 10 /First 76: ten "objNum offset" integer pairs precede the objects.
            string[] tokens = Latin1(plain).Substring(0, 76).Trim().Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(20, tokens.Length);
            foreach (string token in tokens) Assert.Matches("^[0-9]+$", token);
        }

        [Fact]
        public void EmptyProtectedDecryptsWithAes256()
        {
            Doc doc = Open("empty_protected.pdf");
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, "");
            Assert.Equal(5, factory.Algorithm);
            Assert.Equal(32, factory.EncryptionKey.Length);
            byte[] plain = Inflate(doc.DecryptStreamBytes(factory, 1));
            // /N 3 /First 14: three "objNum offset" pairs.
            string[] tokens = Latin1(plain).Substring(0, 14).Trim().Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(6, tokens.Length);
        }

        [Theory]
        [InlineData("issue7665.pdf", "")]
        [InlineData("saslprep-r6.pdf", "S\u00AASL\u00ADprep")]
        public void Aes256ContentStreamDecrypts(string file, string password)
        {
            Doc doc = Open(file);
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, password);
            Assert.Equal(32, factory.EncryptionKey.Length);
            string content = Latin1(Inflate(doc.DecryptStreamBytes(factory, 4)));
            Assert.Contains("BT", content);
            Assert.Contains("ET", content);
            Assert.Contains("Tj", content);
        }

        [Fact]
        public void SaslPrepR6RejectsTheUnpreparedWrongPassword()
        {
            Doc doc = Open("saslprep-r6.pdf");
            var ex = Assert.Throws<PasswordException>(() => new CipherTransformFactory(doc.EncryptDict, doc.FileId, "wrong"));
            Assert.Equal(PasswordReason.IncorrectPassword, ex.Reason);
            ex = Assert.Throws<PasswordException>(() => new CipherTransformFactory(doc.EncryptDict, doc.FileId, ""));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
        }

        [Fact]
        public void CryptFiltersDecryptsStringsAndStreams()
        {
            Doc doc = Open("crypt_filters.pdf");
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, "");
            Assert.Equal(4, factory.Algorithm);
            Assert.Equal(16, factory.EncryptionKey.Length);

            Dict info = doc.ReadDict(17, factory.CreateCipherTransform(17, 0));
            string title = (string)info.Get("Title");
            Assert.Matches("^[\\x20-\\x7e]+$", title);

            string content = Latin1(doc.DecryptStreamBytes(factory, 4));
            Assert.Contains("BT", content);
            Assert.Contains("Tj", content);
        }

        [Fact]
        public void EfOpenDefersTheKeyAndLeavesIdentityStringsReadable()
        {
            Doc doc = Open("auth-event-ef-open.pdf");
            var factory = new CipherTransformFactory(doc.EncryptDict, doc.FileId, "");
            Assert.Null(factory.EncryptionKey);
            Dict info = doc.ReadDict(1, factory.CreateCipherTransform(1, 0));
            Assert.Equal("pypdf", info.Get("Producer"));
            // Embedded files still need the password.
            Assert.Throws<PasswordException>(() =>
            {
                Dict dict;
                BaseStream raw = doc.RawStream(8, out dict);
                factory.CreateCipherTransform(8, 0).CreateStream(raw, raw.Length, Name.Get("StdCF")).GetBytes();
            });
        }

        [Fact]
        public void EncryptedAttachmentWithoutAuthEventNeedsPassword()
        {
            Doc doc = Open("encrypted-attachment.pdf");
            var ex = Assert.Throws<PasswordException>(() => new CipherTransformFactory(doc.EncryptDict, doc.FileId, ""));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
        }
    }
}
