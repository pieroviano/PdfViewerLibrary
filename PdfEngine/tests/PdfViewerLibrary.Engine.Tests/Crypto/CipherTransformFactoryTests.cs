// Ported from pdf.js test/unit/crypto_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Crypto
{
    public class CipherTransformFactoryTests
    {
        private static Dict Build(IDictionary<string, object> map)
        {
            var dict = new Dict();
            foreach (var kv in map) dict.Set(kv.Key, kv.Value);
            return dict;
        }

        private static Dict Cf(string cfm)
        {
            var inner = new Dict();
            inner.Set("CFM", Name.Get(cfm));
            var cf = new Dict();
            cf.Set("Identity", inner);
            return cf;
        }

        private static readonly string FileId1 = H.Unescape("%F6%C6%AF%17%F3rR%8DRM%9A%80%D1%EF%DF%18");
        private static readonly string FileId2 = H.Unescape("%3CL_%3AD%96%AF@%9A%9D%B3%3Cx%1Cv%AC");

        private static readonly Dictionary<string, object> Dict1Map = new Dictionary<string, object>
        {
            { "Filter", Name.Get("Standard") },
            { "V", 2 },
            { "Length", 128 },
            { "O", H.Unescape("%80%C3%04%96%91o%20sl%3A%E6%1B%13T%91%F2%0DV%12%E3%FF%5E%B" + "B%E9VO%D8k%9A%CA%7C%5D") },
            { "U", H.Unescape("j%0C%8D%3EY%19%00%BCjd%7D%91%BD%AA%00%18%00%00%00%00%00%00" + "%00%00%00%00%00%00%00%00%00%00") },
            { "P", -1028 },
            { "R", 3 },
        };

        private static readonly Dictionary<string, object> Dict2Map = new Dictionary<string, object>
        {
            { "Filter", Name.Get("Standard") },
            { "V", 4 },
            { "Length", 128 },
            { "O", H.Unescape("sF%14v.y5%27%DB%97%0A5%22%B3%E1%D4%AD%BD%9B%3C%B4%A5%89u%1" + "5%B2Y%F1h%D9%E9%F4") },
            { "U", H.Unescape("%93%04%89%A9%BF%8AE%A6%88%A2%DB%C2%A0%A8gn%00%00%00%00%00%" + "00%00%00%00%00%00%00%00%00%00%00") },
            { "P", -1084 },
            { "R", 4 },
        };

        private static Dictionary<string, object> Dict3Map()
        {
            return new Dictionary<string, object>
            {
                { "Filter", Name.Get("Standard") },
                { "V", 5 },
                { "Length", 256 },
                { "O", H.Unescape("%3Cb%89%233e%C8%98%D2%B2%E2%E4%86%CD%A3%18%CC%7E%B1%24j2%2" + "4%7D%D2%AC%ABx%DEl%8Bs%F3vG%99%80%11e%3E%C8%F5%F2%0C%DA%7B" + "%18x") },
                { "U", H.Unescape("%83%F2%8F%A0W%02%8A%86O%FD%BD%AD%E0I%90%F1%BEQ%C5%0F%F9i%9" + "1%97%0F%C2A%03%01%7E%BB%DDu%A9%04%20%9Fe%16%DC%A8%5E%D7%C0" + "d%26%BC%28") },
                { "OE", H.Unescape("%D5%CA%0E%BDnLF%BF%06%C3%0A%BE%9Dd%90U%08%3E%7B%B2%9C%E52" + "%28%E5%D86%DE%22%26j%DF") },
                { "UE", H.Unescape("%23%96%C3%A9%F533%FF%9E%9E%21%F2%E7K%7D%BE%19%7E%ACr%C3%F" + "4%89%F5%EA%A5*J%3C%26%11%11") },
                { "Perms", H.Unescape("%D8%FC%844%E5e%0DB%5D%7Ff%FD%3COMM") },
                { "P", -1084 },
                { "R", 5 },
            };
        }

        private static Dict Dict1 { get { return Build(Dict1Map); } }
        private static Dict Dict2 { get { return Build(Dict2Map); } }
        private static Dict Aes256Dict { get { return Build(Dict3Map()); } }

        private static Dict Aes256IsoDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("X%E8%3E6%F5%1A%F5%D1%89%7B%DDH%C71%25%D9%1FJs%A7%7F%9E%B0M" + "-%A3W/%27Z%D9%8D%8E%E8%A9%D0%CA%D6%05%B9%1D%D0%B9.%0BL%87%" + "95") },
                    { "U", H.Unescape("%5E%E6%CDK%A6c%FAL%DB%80%11U9%11%21%A4%96.g%B0%A0%9C%BB%E9" + "%A6%DF%A3%FD%93%EB_%B8S%F5%92e%C6%F7%22%C6%BF%0B%10%5E%ED%" + "D8%14%AF") },
                    { "OE", H.Unescape("%D1I%E0Mg%9B%C9%B5%BED%DF%14%3EZ8%D2%05%F0%B2%80%EE%7CD%F" + "E%FD%F4%3El%D0%87%0A%FB") },
                    { "UE", H.Unescape("y%D0%02%B5%E6Y%9C%3C%FD%8F%D4%1CT%B4%C4%B1%AD%80%DDk.%14%" + "5E%BA%873_%18%14%DF%FE%24") },
                    { "Perms", H.Unescape("l%AD%0F%A0%EBM%86WM%3E%CB%B5%E0X%C97") },
                    { "P", -1084 }, { "R", 6 },
                });
            }
        }

        private static Dict Aes256BlankDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("%B8p%04%C3g%26%FCW%CCN%D4%16%A1%E8%950YZ%C9%9E%B1-%97%F3%F" + "E%03%13%19ffZn%8F%F5%EB%EC%CC5sV%10e%CEl%B5%E9G%C1") },
                    { "U", H.Unescape("%83%D4zi%F1O0%961%12%CC%82%CB%CA%BF5y%FD%21%EB%E4%D1%B5%1D" + "%D6%FA%14%F3%BE%8Fqs%EF%88%DE%E2%E8%DC%F55%E4%B8%16%C8%14%" + "8De%1E") },
                    { "OE", H.Unescape("%8F%19%E8%D4%27%D5%07%CA%C6%A1%11%A6a%5Bt%F4%DF%0F%84%29%" + "0F%E4%EFF7%5B%5B%11%A0%8F%17e") },
                    { "UE", H.Unescape("%81%F5%5D%B0%28%81%E4%7F_%7C%8F%85b%A0%7E%10%D0%88lx%7B%7" + "EJ%5E%912%B6d%12%27%05%F6") },
                    { "Perms", H.Unescape("%86%1562%0D%AE%A2%FB%5D%3B%22%3Dq%12%B2H") },
                    { "P", -1084 }, { "R", 5 },
                });
            }
        }

        private static Dict Aes256IsoBlankDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("%F7%DB%99U%A6M%ACk%AF%CF%D7AFw%E9%C1%91%CBDgI%23R%CF%0C%15" + "r%D74%0D%CE%E9%91@%E4%98QF%BF%88%7Ej%DE%AD%8F%F4@%C1") },
                    { "U", H.Unescape("%1A%A9%DC%918%83%93k%29%5B%117%B16%DB%E8%8E%FE%28%E5%89%D4" + "%0E%AD%12%3B%7DN_6fez%8BG%18%05YOh%7DZH%A3Z%87%17*") },
                    { "OE", H.Unescape("%A4a%88%20h%1B%7F%CD%D5%CAc%D8R%83%E5%D6%1C%D2%98%07%984%" + "BA%AF%1B%B4%7FQ%F8%1EU%7D") },
                    { "UE", H.Unescape("%A0%0AZU%27%1D%27%2C%0B%FE%0E%A2L%F9b%5E%A1%B9%D6v7b%B26%" + "A9N%99%F1%A4Deq") },
                    { "Perms", H.Unescape("%03%F2i%07%0D%C3%F9%F2%28%80%B7%F5%DD%D1c%EB") },
                    { "P", -1084 }, { "R", 6 },
                });
            }
        }

        private static Dict Aes256UnicodeDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("%07%E7%C3%30%6B%EE%F5%54%BD%69%11%AC%82%48%76%0C%9D%F0%5A%5C" + "%9E%63%29%9A%24%A0%C2%A1%5B%22%90%30%33%33%33%33%33%33%33%33" + "%44%44%44%44%44%44%44%44") },
                    { "U", H.Unescape("%B0%B5%E1%DA%16%13%4D%FE%F0%0C%4D%09%F2%EE%F2%6A%38%67%49%85" + "%81%10%8D%A0%4F%3E%5D%24%B9%B5%F3%78%11%11%11%11%11%11%11%11" + "%22%22%22%22%22%22%22%22") },
                    { "OE", H.Unescape("%7A%2C%97%53%F5%6C%7C%7C%CA%2F%83%3E%2D%32%33%90%57%DB%21%B9" + "%ED%D2%4B%6F%7D%D9%71%9B%4B%9B%65%42") },
                    { "UE", H.Unescape("%8C%EE%2C%8A%D2%16%82%DC%BB%DF%65%52%72%96%07%C4%AB%6C%99%54" + "%A7%42%BE%BA%43%9F%66%47%F2%68%66%B8") },
                    { "Perms", H.Unescape("%E9%4D%1D%8D%96%BE%D3%A9%8D%BD%A6%BE%3E%1A%2A%AD") },
                    { "P", -1084 }, { "R", 5 },
                });
            }
        }

        private static Dict Aes256SaslPrepDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("%21%14%DF%F5%89%2A%5F%97%B6%B7%EB%F8P%02%7DY%FD%95%82%CA%BD" + "%1C%A6T%5E%8Bq%01%FC%9D%D2%00%84z%F4%89%E8%3EX%DFq%CF%CE%F2F" + "%A6%B2%95") },
                    { "U", H.Unescape("%98%1E%80%12%14Y%93D%0By%2F%07q%5E%CC%7B%D1%CDg%2C%5B2%DD%B7" + "%C0%7D%C7%D5%1F5Q%23%BD%CA1%FDm%7B%B7%D1%60%29v%91%D23%E1%B4") },
                    { "OE", H.Unescape("A%F1%BF%91%AA%8B%F03%D8m%CF%0B%14%19%D6%BF%8B%2AO%FAln%AAb%85" + "%F2SB%7C%CF%FBX") },
                    { "UE", H.Unescape("w%20v%EF%AD%EC%02%AD%C6%1B%06%DEP%DE%BE8%DD%A5%DB%C77%8E%035L" + "%1D%FD%DD%13%83%AC%9B") },
                    { "Perms", H.Unescape("%0E%FE%02%22%FB5f%A68t%0Ca%11%17Jf") },
                    { "P", -4 }, { "R", 6 },
                });
            }
        }

        private static Dict Aes256SaslPrepFallbackDict
        {
            get
            {
                return Build(new Dictionary<string, object>
                {
                    { "Filter", Name.Get("Standard") }, { "V", 5 }, { "Length", 256 },
                    { "O", H.Unescape("%B1O%A6A%BD%E9%19%09%EC%FFuG%3C%BEWZ%2CN%F6%C7Cz%9A%E1%84%15" + "%0C66%AE%B4%E6%C0%C1%C2%C3%C4%C5%C6%C7%D0%D1%D2%D3%D4%D5%D6%D7") },
                    { "U", H.Unescape("i%0C%B0%B9%B7%90%AAXN%C916E%2E%C2%CF%BEG%DE%1Dqf%8F%3A%BF%92" + "%FB%FA%C8o%23%11%A0%A1%A2%A3%A4%A5%A6%A7%B0%B1%B2%B3%B4%B5%B6" + "%B7") },
                    { "OE", H.Unescape("%0BE%22%A4%AAX%DA%C5%D4%DAL%A0%91Q%3E%3AE%EE%B7%97W%CFm%B8%AC" + "%8Ak%80%B4%5D%EB%0F") },
                    { "UE", H.Unescape("%D0%C0%E4rM%F7%E7%D2%FA%A0%90%7B%BC%BE%86p5%B5%27%A1%10%8A%86" + "%86%95%2B%92%B4%E1%F4%A5%9A") },
                    { "Perms", H.Unescape("%ED%D4%5FM%ED%9E%DE%F9%82%C8%A9%7F%C1%CC%C4%B4") },
                    { "P", -4 }, { "R", 6 },
                });
            }
        }

        private static CipherTransformFactory Ok(Dict dict, string fileId, string password = null)
        {
            return new CipherTransformFactory(dict, fileId, password);
        }

        private static void Needed(Dict dict, string fileId, string password = null)
        {
            var ex = Assert.Throws<PasswordException>(() => new CipherTransformFactory(dict, fileId, password));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
        }

        private static void Incorrect(Dict dict, string fileId, string password)
        {
            var ex = Assert.Throws<PasswordException>(() => new CipherTransformFactory(dict, fileId, password));
            Assert.Equal(PasswordReason.IncorrectPassword, ex.Reason);
        }

        // ---- constructor / password checks

        [Fact] public void Aes256R5_UserPassword() { Assert.NotNull(Ok(Aes256Dict, FileId1, "user").EncryptionKey); }
        [Fact] public void Aes256R5_OwnerPassword() { Assert.NotNull(Ok(Aes256Dict, FileId1, "owner").EncryptionKey); }
        [Fact] public void Aes256R5_BlankPasswordNeeded() { Needed(Aes256Dict, FileId1); }
        [Fact] public void Aes256R5_WrongPassword() { Incorrect(Aes256Dict, FileId1, "wrong"); }
        [Fact] public void Aes256R5_BlankPasswordAccepted() { Assert.NotNull(Ok(Aes256BlankDict, FileId1).EncryptionKey); }

        [Fact] public void Aes256R5Unicode_UserPassword() { Assert.NotNull(Ok(Aes256UnicodeDict, FileId1, "p\u00E4ssw\u00F6rt")); }
        [Fact] public void Aes256R5Unicode_OwnerPassword() { Assert.NotNull(Ok(Aes256UnicodeDict, FileId1, "\u00D6wner")); }

        [Fact]
        public void Aes256R5Unicode_Utf8BytesAsLatin1Rejected()
        {
            Incorrect(Aes256UnicodeDict, FileId1, H.Unescape("p%C3%A4ssw%C3%B6rt"));
        }

        [Fact] public void Aes256R5Unicode_WrongPassword() { Incorrect(Aes256UnicodeDict, FileId1, "wrong"); }

        [Fact] public void Aes256R6_UserPassword() { Assert.NotNull(Ok(Aes256IsoDict, FileId1, "user")); }
        [Fact] public void Aes256R6_OwnerPassword() { Assert.NotNull(Ok(Aes256IsoDict, FileId1, "owner")); }
        [Fact] public void Aes256R6_BlankPasswordNeeded() { Needed(Aes256IsoDict, FileId1); }
        [Fact] public void Aes256R6_WrongPassword() { Incorrect(Aes256IsoDict, FileId1, "wrong"); }
        [Fact] public void Aes256R6_BlankPasswordAccepted() { Assert.NotNull(Ok(Aes256IsoBlankDict, FileId1)); }

        [Fact] public void SaslPrep_RequiringPassword() { Assert.NotNull(Ok(Aes256SaslPrepDict, FileId1, "S\u00AASL\u00ADprep")); }
        [Fact] public void SaslPrep_AlreadyPrepared() { Assert.NotNull(Ok(Aes256SaslPrepDict, FileId1, "SaSLprep")); }
        [Fact] public void SaslPrep_WrongPassword() { Incorrect(Aes256SaslPrepDict, FileId1, "wrong"); }
        [Fact] public void SaslPrep_FallsBackToRawPassword() { Assert.NotNull(Ok(Aes256SaslPrepFallbackDict, FileId1, "pass\u00ADword")); }

        [Fact] public void V2_UserPassword() { Assert.NotNull(Ok(Dict1, FileId1, "123456")); }
        [Fact] public void V2_OwnerPassword() { Assert.NotNull(Ok(Dict1, FileId1, "654321")); }
        [Fact] public void V2_BlankPasswordNeeded() { Needed(Dict1, FileId1); }
        [Fact] public void V2_WrongPassword() { Incorrect(Dict1, FileId1, "wrong"); }
        [Fact] public void V4_BlankPasswordAccepted() { Assert.NotNull(Ok(Dict2, FileId2)); }

        [Fact]
        public void UnknownFilterIsFormatError()
        {
            Dict d = Dict1;
            d.Set("Filter", Name.Get("Other"));
            Assert.Throws<FormatError>(() => Ok(d, FileId1, "123456"));
        }

        [Fact]
        public void UnsupportedAlgorithmIsFormatError()
        {
            Dict d = Dict1;
            d.Set("V", 3);
            Assert.Throws<FormatError>(() => Ok(d, FileId1, "123456"));
        }

        [Fact]
        public void InvalidKeyLengthIsFormatError()
        {
            Dict d = Dict1;
            d.Set("Length", 44);
            Assert.Throws<FormatError>(() => Ok(d, FileId1, "123456"));
            d.Set("Length", 32);
            Assert.Throws<FormatError>(() => Ok(d, FileId1, "123456"));
        }

        [Fact]
        public void MissingLengthDefaultsTo40BitForV1V2()
        {
            Dict d = Dict1;
            d.Delete("Length");
            // The fixture is a 128-bit key, so the 40-bit key does not match: only the key length is under test.
            Incorrect(d, FileId1, "123456");
        }

        [Fact]
        public void SetPasswordUnlocksTheKey()
        {
            CipherTransformFactory f = Ok(Dict1, FileId1, "123456");
            byte[] key = f.EncryptionKey;
            f.SetPassword("654321");
            Assert.Equal(key, f.EncryptionKey);
        }

        // ---- encrypt / decrypt

        private static CipherTransform Transform(Dict dict, string fileId, string password)
        {
            return Ok(dict, fileId, password).CreateCipherTransform(123, 0);
        }

        private static void EncryptDecryptIsIdentity(Dict dict, string fileId, string password, string s)
        {
            CipherTransform cipher = Transform(dict, fileId, password);
            Assert.Equal(s, cipher.DecryptString(cipher.EncryptString(s)));
        }

        private static void AesLengthIsCorrect(Dict dict, string fileId, string password, string s)
        {
            string encrypted = Transform(dict, fileId, password).EncryptString(s);
            Assert.Equal(16 + 16 * (int)Math.Ceiling((s.Length + 1) / 16.0), encrypted.Length);
        }

        private static Dict WithCf(string cfm)
        {
            Dict d = Aes256Dict;
            d.Set("CF", Cf(cfm));
            return d;
        }

        [Fact]
        public void EncryptDecrypt_ArcFour()
        {
            EncryptDecryptIsIdentity(WithCf("V2"), FileId1, "user", "hello world");
        }

        [Fact]
        public void EncryptDecrypt_Aes128()
        {
            // Algorithm 5 forces AES-256; for a genuine AESV2 filter use a V=4 document.
            foreach (string s in new[] { "", "a", "aa", "aaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaa" })
            {
                EncryptDecryptIsIdentity(WithCf("AESV2"), FileId1, "user", s);
            }
        }

        [Fact]
        public void EncryptDecrypt_Aes256()
        {
            foreach (string s in new[] { "", "aaaa", "aaaaa", "aaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaaaaa" })
            {
                EncryptDecryptIsIdentity(WithCf("AESV3"), FileId1, "user", s);
            }
        }

        [Fact]
        public void V5WithAesV2FilterUsesAes256()
        {
            foreach (string s in new[] { "", "aaaa", "aaaaa", "aaaaaaaaaaaaaaaa" })
            {
                string e3 = Transform(WithCf("AESV3"), FileId1, "user").EncryptString(s);
                Assert.Equal(s, Transform(WithCf("AESV2"), FileId1, "user").DecryptString(e3));
                string e2 = Transform(WithCf("AESV2"), FileId1, "user").EncryptString(s);
                Assert.Equal(s, Transform(WithCf("AESV3"), FileId1, "user").DecryptString(e2));
            }
        }

        [Fact]
        public void V4Aes128StringsRoundTripAndUseTheObjectKey()
        {
            Dict d = Dict2;
            d.Set("CF", Cf("AESV2"));
            CipherTransform t = Ok(d, FileId2).CreateCipherTransform(7, 0);
            string enc = t.EncryptString("secret text!");
            Assert.Equal(32, enc.Length);
            Assert.Equal("secret text!", t.DecryptString(enc));
            // A different object number derives a different key, so decrypting fails to give the text back.
            string other = Ok(d, FileId2).CreateCipherTransform(8, 0).DecryptString(enc);
            Assert.NotEqual("secret text!", other);
        }

        [Fact]
        public void EncryptedStringLengths_Aes128()
        {
            foreach (string s in new[] { "", "a", "aa", "aaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaa" })
            {
                AesLengthIsCorrect(WithCf("AESV2"), FileId1, "user", s);
            }
        }

        [Fact]
        public void EncryptedStringLengths_Aes256()
        {
            foreach (string s in new[] { "", "aaaa", "aaaaa", "aaaaaaaaaaaaaaaa", "aaaaaaaaaaaaaaaaaaaaaa" })
            {
                AesLengthIsCorrect(WithCf("AESV3"), FileId1, "user", s);
            }
        }

        private static Dict StdCfDict(string cfm, string stmf, string strf, string eff)
        {
            Dict d = Aes256Dict;
            var inner = new Dict();
            inner.Set("CFM", Name.Get(cfm));
            var cf = new Dict();
            cf.Set("StdCF", inner);
            d.Set("CF", cf);
            d.Set("StmF", Name.Get(stmf));
            d.Set("StrF", Name.Get(strf));
            d.Set("EFF", Name.Get(eff));
            return d;
        }

        [Fact]
        public void StreamsUseTheirCryptFilter()
        {
            CipherTransform cipher = Ok(StdCfDict("AESV3", "StdCF", "Identity", "Identity"), FileId1, "user").CreateCipherTransform(123, 0);
            const string s = "hello world";
            var streamDict = new Dict();
            var embedded = new Dict();
            embedded.Set("Type", Name.Get("EmbeddedFile"));

            Assert.Equal(s, cipher.EncryptString(s));
            string encrypted = cipher.EncryptStream(s, streamDict);
            Assert.Equal(32, encrypted.Length);
            byte[] bytes = H.Bytes(encrypted);
            BaseStream decrypted = cipher.CreateStream(new Stream(bytes, 0, bytes.Length, streamDict), bytes.Length);
            Assert.Equal(H.Bytes(s), decrypted.GetBytes());
            Assert.Equal(s, cipher.EncryptStream(s, embedded));
            Assert.Equal(s, cipher.EncryptStream(s, streamDict, Name.Get("Identity")));
            Assert.Equal(32, cipher.EncryptStream(s, embedded, Name.Get("StdCF")).Length);
        }

        [Fact]
        public void LargeStreamsDecryptAcrossChunksWithAes256()
        {
            CipherTransform cipher = Ok(StdCfDict("AESV3", "StdCF", "Identity", "Identity"), FileId1, "user").CreateCipherTransform(5, 0);
            foreach (int n in new[] { 0, 1, 15, 16, 17, 495, 496, 497, 511, 512, 513, 1000, 2048, 5000 })
            {
                var plain = new char[n];
                for (int i = 0; i < n; i++) plain[i] = (char)((i * 31 + 7) & 0xff);
                string text = new string(plain);
                byte[] enc = H.Bytes(cipher.EncryptStream(text, new Dict()));
                BaseStream stream = cipher.CreateStream(new Stream(enc, 0, enc.Length, new Dict()), enc.Length);
                Assert.Equal(H.Bytes(text), stream.GetBytes());
            }
        }

        [Fact]
        public void LargeStreamsDecryptThroughFactoryWithRc4V2()
        {
            // V=2 R=3: RC4 with a per-object key; a stream longer than one 512 byte chunk.
            CipherTransform cipher = Ok(Dict1, FileId1, "123456").CreateCipherTransform(12, 0);
            var plain = new char[3000];
            for (int i = 0; i < plain.Length; i++) plain[i] = (char)(i & 0xff);
            string text = new string(plain);
            byte[] enc = H.Bytes(cipher.EncryptStream(text, new Dict()));
            Assert.NotEqual(H.Bytes(text), enc);
            Assert.Equal(text.Length, enc.Length);
            BaseStream stream = cipher.CreateStream(new Stream(enc, 0, enc.Length, new Dict()), enc.Length);
            Assert.Equal(H.Bytes(text), stream.GetBytes());
        }

        [Fact]
        public void DecryptStreamKeepsTheSourceDictAndReadsBytewise()
        {
            CipherTransform cipher = Ok(StdCfDict("AESV3", "StdCF", "Identity", "Identity"), FileId1, "user").CreateCipherTransform(5, 0);
            var dict = new Dict();
            dict.Set("Length", 99);
            byte[] enc = H.Bytes(cipher.EncryptStream("abc", dict));
            BaseStream stream = cipher.CreateStream(new Stream(enc, 0, enc.Length, dict), enc.Length);
            Assert.Same(dict, stream.Dict);
            Assert.Equal('a', stream.GetByte());
            Assert.Equal('b', stream.GetByte());
            Assert.Equal('c', stream.GetByte());
            Assert.Equal(-1, stream.GetByte());
            stream.Reset();
            Assert.Equal('a', stream.GetByte());
        }

        [Fact]
        public void CorruptStreamPaddingIsKept()
        {
            // Unpadded data (a multiple of 16 whose last byte is not valid padding) is returned whole.
            CipherTransform cipher = Ok(StdCfDict("AESV3", "StdCF", "Identity", "Identity"), FileId1, "user").CreateCipherTransform(5, 0);
            byte[] key = Ok(StdCfDict("AESV3", "StdCF", "Identity", "Identity"), FileId1, "user").EncryptionKey;
            var plain = new byte[32];
            for (int i = 0; i < 32; i++) plain[i] = (byte)(i + 100);
            byte[] iv = new byte[16];
            byte[] body = new AES256Cipher(key).Encrypt(plain, iv);
            var enc = new byte[48];
            Array.Copy(body, 0, enc, 16, 32);
            BaseStream stream = cipher.CreateStream(new Stream(enc, 0, enc.Length, new Dict()), enc.Length);
            Assert.Equal(plain, stream.GetBytes());
        }

        [Fact]
        public void EncryptMetadataOnlyForV4OrV5()
        {
            Assert.True(Ok(Dict1, FileId1, "123456").EncryptMetadata);
            Dict v2 = Dict1;
            v2.Set("EncryptMetadata", false);
            Assert.True(Ok(v2, FileId1, "123456").EncryptMetadata);

            Assert.True(Ok(Dict2, FileId2).EncryptMetadata);
            Dict v4 = Dict2;
            v4.Set("EncryptMetadata", false);
            v4.Set("U", H.Unescape("5%9B%19%97%A5%84%C3D%8C%D9%9B%FAi%0D%F9%09%00%00%00%00%00%00%00" + "%00%00%00%00%00%00%00%00%00"));
            Assert.False(Ok(v4, FileId2).EncryptMetadata);

            Assert.True(Ok(Aes256Dict, FileId1, "user").EncryptMetadata);
            Dict v5 = Aes256Dict;
            v5.Set("EncryptMetadata", false);
            Assert.False(Ok(v5, FileId1, "user").EncryptMetadata);
        }

        [Fact]
        public void IdentityCryptFilterWithoutCf()
        {
            foreach (object cf in new object[] { null, 123 })
            {
                foreach (var tc in new[] { Tuple.Create(Dict2, FileId2, (string)null), Tuple.Create(Aes256Dict, FileId1, "user") })
                {
                    Dict encryptDict = tc.Item1.Clone();
                    if (cf != null) encryptDict.Set("CF", cf);
                    CipherTransform cipher = Ok(encryptDict, tc.Item2, tc.Item3).CreateCipherTransform(123, 0);
                    const string s = "Hello";
                    Assert.Equal(s, cipher.DecryptString(s));
                    Assert.Equal(s, cipher.EncryptString(s));
                    var streamDict = new Dict();
                    Assert.Equal(s, cipher.EncryptStream(s, streamDict));
                    byte[] bytes = H.Bytes(s);
                    Assert.Equal(bytes, cipher.CreateStream(new Stream(bytes, 0, bytes.Length, streamDict), bytes.Length).GetBytes());
                }
            }
        }

        [Fact]
        public void UnknownCryptMethodIsFormatError()
        {
            Dict d = Dict2;
            d.Set("CF", Cf("Bogus"));
            CipherTransform t4 = Ok(d, FileId2).CreateCipherTransform(1, 0);
            Assert.Throws<FormatError>(() => t4.DecryptString("0123456789abcdef"));
        }

        [Fact]
        public void CfmNoneMeansNoEncryption()
        {
            Dict d = Dict2;
            d.Set("CF", Cf("None"));
            Assert.Equal("plain", Ok(d, FileId2).CreateCipherTransform(1, 0).DecryptString("plain"));
        }

        [Fact]
        public void EfOpenDefersThePasswordUntilAnEmbeddedFileIsRead()
        {
            Dict d = StdCfDict("AESV3", "Identity", "Identity", "StdCF");
            ((Dict)d.Get("CF")).Get("StdCF");
            ((Dict)((Dict)d.Get("CF")).Get("StdCF")).Set("AuthEvent", Name.Get("EFOpen"));
            CipherTransformFactory f = Ok(d, FileId1);
            Assert.Null(f.EncryptionKey);
            CipherTransform t = f.CreateCipherTransform(1, 0);
            Assert.Equal("abc", t.DecryptString("abc"));
            var embedded = new Dict();
            embedded.Set("Type", Name.Get("EmbeddedFile"));
            var bytes = new byte[32];
            var ex = Assert.Throws<PasswordException>(() => t.CreateStream(new Stream(bytes, 0, 32, embedded), 32));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
            f.SetPassword("user");
            Assert.NotNull(f.EncryptionKey);
        }

        // ---- registration

        [Fact]
        public void StandardSecurityHandlerIsRegistered()
        {
            Assert.NotNull(SecurityHandlers.Standard);
            ICipherTransformFactory factory = SecurityHandlers.Standard(Dict1, FileId1, "123456");
            Assert.IsType<CipherTransformFactory>(factory);
            ICipherTransform transform = factory.CreateCipherTransform(1, 0);
            Assert.IsType<CipherTransform>(transform);
            var ex = Assert.Throws<PasswordException>(() => SecurityHandlers.Standard(Dict1, FileId1, null));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
        }
    }
}
