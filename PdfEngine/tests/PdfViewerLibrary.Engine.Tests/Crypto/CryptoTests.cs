// Ported from pdf.js test/unit/crypto_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Crypto
{
    internal static class H
    {
        public static byte[] Hex(string hex)
        {
            var r = new byte[hex.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return r;
        }

        public static byte[] Bytes(string s) { return CoreUtils.StringToBytes(s); }

        /// <summary>JavaScript <c>unescape</c> for %XX sequences.</summary>
        public static string Unescape(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '%' && i + 2 < s.Length + 0 && Uri.IsHexDigit(s[i + 1]) && Uri.IsHexDigit(s[i + 2]))
                {
                    sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 2), 16));
                    i += 2;
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public static byte[] B(params int[] values)
        {
            var r = new byte[values.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (byte)values[i];
            return r;
        }
    }

    public class HashTests
    {
        private static void Md5(string input, string expected)
        {
            byte[] b = H.Bytes(input);
            Assert.Equal(H.Hex(expected), CryptoHashes.CalculateMD5(b, 0, b.Length));
        }

        // RFC 1321, A.5 Test suite
        [Fact] public void Md5_1() { Md5("", "d41d8cd98f00b204e9800998ecf8427e"); }
        [Fact] public void Md5_2() { Md5("a", "0cc175b9c0f1b6a831c399e269772661"); }
        [Fact] public void Md5_3() { Md5("abc", "900150983cd24fb0d6963f7d28e17f72"); }
        [Fact] public void Md5_4() { Md5("message digest", "f96b697d7cb7938d525a2f31aaf161d0"); }
        [Fact] public void Md5_5() { Md5("abcdefghijklmnopqrstuvwxyz", "c3fcd3d76192e4007dfb496cca67e13b"); }

        [Fact]
        public void Md5_6()
        {
            Md5("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789", "d174ab98d277d9f5a5611c2c9f419d9f");
        }

        [Fact]
        public void Md5_7()
        {
            Md5("12345678901234567890123456789012345678901234567890123456789012345678901234567890",
                "57edf4a22be3c955ac49da2e2107b67a");
        }

        [Fact]
        public void Md5_HonoursOffsetAndBoundaryLengths()
        {
            // Lengths around the 55/56/64 byte padding boundaries must agree with the BCL.
            using (var bcl = System.Security.Cryptography.MD5.Create())
            {
                for (int len = 0; len <= 130; len++)
                {
                    var data = new byte[len + 3];
                    for (int i = 0; i < data.Length; i++) data[i] = (byte)(i * 7 + 1);
                    Assert.Equal(bcl.ComputeHash(data, 3, len), CryptoHashes.CalculateMD5(data, 3, len));
                }
            }
        }

        [Fact]
        public void Sha256_Abc()
        {
            byte[] i = H.Bytes("abc");
            Assert.Equal(H.Hex("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"), CryptoHashes.CalculateSHA256(i, 0, i.Length));
        }

        [Fact]
        public void Sha256_MultiBlock()
        {
            byte[] i = H.Bytes("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq");
            Assert.Equal(H.Hex("248D6A61D20638B8E5C026930C3E6039A33CE45964FF2167F6ECEDD419DB06C1"), CryptoHashes.CalculateSHA256(i, 0, i.Length));
        }

        private const string Long512 = "abcdefghbcdefghicdefghijdefghijkefghijklfghijklm" +
            "ghijklmnhijklmnoijklmnopjklmnopqklmnopqrlmnopqrs" + "mnopqrstnopqrstu";

        [Fact]
        public void Sha384_Abc()
        {
            byte[] i = H.Bytes("abc");
            Assert.Equal(H.Hex("CB00753F45A35E8BB5A03D699AC65007272C32AB0EDED1631A8B605A43FF5BED8086072BA1E7CC2358BAECA134C825A7"),
                CryptoHashes.CalculateSHA384(i, 0, i.Length));
        }

        [Fact]
        public void Sha384_MultiBlock()
        {
            byte[] i = H.Bytes(Long512);
            Assert.Equal(H.Hex("09330C33F71147E83D192FC782CD1B4753111B173B3B05D22FA08086E3B0F712FCC7C71A557E2DB966C3E9FA91746039"),
                CryptoHashes.CalculateSHA384(i, 0, i.Length));
        }

        [Fact]
        public void Sha512_Abc()
        {
            byte[] i = H.Bytes("abc");
            Assert.Equal(H.Hex("DDAF35A193617ABACC417349AE20413112E6FA4E89A97EA20A9EEEE64B55D39A2192992A274FC1A836BA3C23A3FEEBBD454D4423643CE80E2A9AC94FA54CA49F"),
                CryptoHashes.CalculateSHA512(i, 0, i.Length));
        }

        [Fact]
        public void Sha512_MultiBlock()
        {
            byte[] i = H.Bytes(Long512);
            Assert.Equal(H.Hex("8E959B75DAE313DA8CF4F72814FC143F8F7779C6EB9F7FA17299AEADB6889018501D289E4900F7E4331B99DEC4B5433AC7D329EEB6DD26545E96E55B874BE909"),
                CryptoHashes.CalculateSHA512(i, 0, i.Length));
        }
    }

    public class ARCFourTests
    {
        private static void Check(string key, string input, string expected)
        {
            var cipher = new ARCFourCipher(H.Hex(key));
            Assert.Equal(H.Hex(expected), cipher.EncryptBlock(H.Hex(input)));
        }

        // http://www.freemedialibrary.com/index.php/RC4_test_vectors are used
        [Fact] public void Test1() { Check("0123456789abcdef", "0123456789abcdef", "75b7878099e0c596"); }
        [Fact] public void Test2() { Check("0123456789abcdef", "0000000000000000", "7494c2e7104b0879"); }
        [Fact] public void Test3() { Check("0000000000000000", "0000000000000000", "de188941a3375d3a"); }
        [Fact] public void Test4() { Check("ef012345", "00000000000000000000", "d6a141a7ec3c38dfbd61"); }

        [Fact]
        public void Test5()
        {
            string input = new StringBuilder().Insert(0, "01", 512).ToString();
            Check("0123456789abcdef", input,
                "7595c3e6114a09780c4ad452338e1ffd9a1be9498f813d76" +
                "533449b6778dcad8c78a8d2ba9ac66085d0e53d59c26c2d1c490c1ebbe0ce66d1b6b" +
                "1b13b6b919b847c25a91447a95e75e4ef16779cde8bf0a95850e32af9689444fd377" +
                "108f98fdcbd4e726567500990bcc7e0ca3c4aaa304a387d20f3b8fbbcd42a1bd311d" +
                "7a4303dda5ab078896ae80c18b0af66dff319616eb784e495ad2ce90d7f772a81747" +
                "b65f62093b1e0db9e5ba532fafec47508323e671327df9444432cb7367cec82f5d44" +
                "c0d00b67d650a075cd4b70dedd77eb9b10231b6b5b741347396d62897421d43df9b4" +
                "2e446e358e9c11a9b2184ecbef0cd8e7a877ef968f1390ec9b3d35a5585cb009290e" +
                "2fcde7b5ec66d9084be44055a619d9dd7fc3166f9487f7cb272912426445998514c1" +
                "5d53a18c864ce3a2b7555793988126520eacf2e3066e230c91bee4dd5304f5fd0405" +
                "b35bd99c73135d3d9bc335ee049ef69b3867bf2d7bd1eaa595d8bfc0066ff8d31509" +
                "eb0c6caa006c807a623ef84c3d33c195d23ee320c40de0558157c822d4b8c569d849" +
                "aed59d4e0fd7f379586b4b7ff684ed6a189f7486d49b9c4bad9ba24b96abf924372c" +
                "8a8fffb10d55354900a77a3db5f205e1b99fcd8660863a159ad4abe40fa48934163d" +
                "dde542a6585540fd683cbfd8c00f12129a284deacc4cdefe58be7137541c047126c8" +
                "d49e2755ab181ab7e940b0c0");
        }

        [Fact]
        public void Test6()
        {
            Check("fb029e3031323334",
                "aaaa0300000008004500004e661a00008011be640a0001220af" +
                "fffff00890089003a000080a601100001000000000000204543454a4548454346434" +
                "550464545494546464343414341434143414341414100002000011bd0b604",
                "f69c5806bd6ce84626bcbefb9474650aad1f7909b0f64d5f" +
                "58a503a258b7ed22eb0ea64930d3a056a55742fcce141d485f8aa836dea18df42c53" +
                "80805ad0c61a5d6f58f41040b24b7d1a693856ed0d4398e7aee3bf0e2a2ca8f7");
        }

        [Fact]
        public void Test7()
        {
            Check("0123456789abcdef", "123456789abcdef0123456789abcdef0123456789abcdef012345678",
                "66a0949f8af7d6891f7f832ba833c00c892ebe30143ce28740011ecf");
        }

        [Fact]
        public void StateCarriesOverBetweenBlocks()
        {
            byte[] key = H.Hex("0123456789abcdef");
            byte[] all = new ARCFourCipher(key).EncryptBlock(new byte[20]);
            var c = new ARCFourCipher(key);
            byte[] a = c.EncryptBlock(new byte[7]);
            byte[] b = c.EncryptBlock(new byte[13]);
            var joined = new byte[20];
            Array.Copy(a, joined, 7);
            Array.Copy(b, 0, joined, 7, 13);
            Assert.Equal(all, joined);
        }
    }

    public class AesTests
    {
        private const string Key128 = "000102030405060708090a0b0c0d0e0f";
        private const string Key256 = "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f";
        private const string Plain = "00112233445566778899aabbccddeeff";
        private const string Zero16 = "00000000000000000000000000000000";

        [Fact]
        public void Aes128_EncryptBlock()
        {
            var cipher = new AES128Cipher(H.Hex(Key128));
            Assert.Equal(H.Hex("69c4e0d86a7b0430d8cdb78070b4c55a"), cipher.Encrypt(H.Hex(Plain), H.Hex(Zero16)));
        }

        [Fact]
        public void Aes128_DecryptBlockWithIvInStream()
        {
            var cipher = new AES128Cipher(H.Hex(Key128));
            Assert.Equal(H.Hex(Plain), cipher.DecryptBlock(H.Hex(Zero16 + "69c4e0d86a7b0430d8cdb78070b4c55a")));
        }

        [Fact]
        public void Aes256_EncryptBlock()
        {
            var cipher = new AES256Cipher(H.Hex(Key256));
            Assert.Equal(H.Hex("8ea2b7ca516745bfeafc49904b496089"), cipher.Encrypt(H.Hex(Plain), H.Hex(Zero16)));
        }

        [Fact]
        public void Aes256_DecryptBlockWithSpecifiedIv()
        {
            var cipher = new AES256Cipher(H.Hex(Key256));
            Assert.Equal(H.Hex(Plain), cipher.DecryptBlock(H.Hex("8ea2b7ca516745bfeafc49904b496089"), false, H.Hex(Zero16)));
        }

        [Fact]
        public void Aes256_DecryptBlockWithIvInStream()
        {
            var cipher = new AES256Cipher(H.Hex(Key256));
            Assert.Equal(H.Hex(Plain), cipher.DecryptBlock(H.Hex(Zero16 + "8ea2b7ca516745bfeafc49904b496089"), false));
        }

        [Fact]
        public void Aes128_StreamingDecryptionStripsPaddingOnFinalChunkOnly()
        {
            byte[] key = H.Hex(Key128);
            var iv = new byte[16];
            for (int i = 0; i < 16; i++) iv[i] = (byte)(0xa0 + i);
            // 40 bytes + 8 bytes of PKCS padding = 48 bytes.
            var plain = new byte[48];
            for (int i = 0; i < 40; i++) plain[i] = (byte)i;
            for (int i = 40; i < 48; i++) plain[i] = 8;
            byte[] enc = new AES128Cipher(key).Encrypt(plain, iv);
            var stream = new byte[16 + enc.Length];
            Array.Copy(iv, stream, 16);
            Array.Copy(enc, 0, stream, 16, enc.Length);

            var dec = new AES128Cipher(key);
            byte[] first = dec.DecryptBlock(CryptoUtil_Slice(stream, 0, 32), false);
            byte[] second = dec.DecryptBlock(CryptoUtil_Slice(stream, 32, stream.Length), true);
            Assert.Equal(CryptoUtil_Slice(plain, 0, 16), first);
            Assert.Equal(CryptoUtil_Slice(plain, 16, 40), second);
        }

        [Fact]
        public void InvalidPaddingIsKeptAsData()
        {
            byte[] key = H.Hex(Key128);
            var plain = new byte[16];
            for (int i = 0; i < 16; i++) plain[i] = (byte)(i + 1); // last byte 16 but the others are not 16
            byte[] enc = new AES128Cipher(key).Encrypt(plain, new byte[16]);
            byte[] stream = new byte[32];
            Array.Copy(enc, 0, stream, 16, 16);
            Assert.Equal(plain, new AES128Cipher(key).DecryptBlock(stream, true));
        }

        [Fact]
        public void ShortInputWithoutFullIvYieldsNothing()
        {
            var cipher = new AES128Cipher(H.Hex(Key128));
            Assert.Empty(cipher.DecryptBlock(new byte[10], true));
        }

        private static byte[] CryptoUtil_Slice(byte[] a, int from, int to)
        {
            var r = new byte[to - from];
            Array.Copy(a, from, r, 0, r.Length);
            return r;
        }
    }

    public class PdfAlgorithmTests
    {
        private static readonly byte[] User = H.B(117, 115, 101, 114);
        private static readonly byte[] Owner = H.B(111, 119, 110, 101, 114);

        private static readonly byte[] UBytes17 = H.B(
            131, 242, 143, 160, 87, 2, 138, 134, 79, 253, 189, 173, 224, 73, 144, 241, 190, 81, 197, 15, 249, 105, 145, 151,
            15, 194, 65, 3, 1, 126, 187, 221, 117, 169, 4, 32, 159, 101, 22, 220, 168, 94, 215, 192, 100, 38, 188, 40);

        private static readonly byte[] UBytes20 = H.B(
            94, 230, 205, 75, 166, 99, 250, 76, 219, 128, 17, 85, 57, 17, 33, 164, 150, 46, 103, 176, 160, 156, 187, 233,
            166, 223, 163, 253, 147, 235, 95, 184, 83, 245, 146, 101, 198, 247, 34, 198, 191, 11, 16, 94, 237, 216, 20, 175);

        private static readonly byte[] Key17 = H.B(
            63, 114, 136, 209, 87, 61, 12, 30, 249, 1, 186, 144, 254, 248, 163, 153, 151, 51, 133, 10, 80, 152, 206, 15, 72,
            187, 231, 33, 224, 239, 13, 213);

        private static readonly byte[] Key20 = H.B(
            42, 218, 213, 39, 73, 91, 72, 79, 67, 38, 248, 133, 18, 189, 61, 34, 107, 79, 29, 56, 59, 181, 213, 118, 113, 34,
            65, 210, 87, 174, 22, 239);

        private static byte[] Head(byte[] a, int n)
        {
            var r = new byte[n];
            Array.Copy(a, r, n);
            return r;
        }

        [Fact]
        public void Pdf17_CheckUserKey()
        {
            Assert.True(new PDF17().CheckUserPassword(User, H.B(117, 169, 4, 32, 159, 101, 22, 220), Head(UBytes17, 32)));
        }

        [Fact]
        public void Pdf17_RejectsWrongUserKey()
        {
            Assert.False(new PDF17().CheckUserPassword(Owner, H.B(117, 169, 4, 32, 159, 101, 22, 220), Head(UBytes17, 32)));
        }

        [Fact]
        public void Pdf17_CheckOwnerKey()
        {
            byte[] ownerPassword = H.B(60, 98, 137, 35, 51, 101, 200, 152, 210, 178, 226, 228, 134, 205, 163, 24, 204, 126,
                177, 36, 106, 50, 36, 125, 210, 172, 171, 120, 222, 108, 139, 115);
            Assert.True(new PDF17().CheckOwnerPassword(Owner, H.B(243, 118, 71, 153, 128, 17, 101, 62), UBytes17, ownerPassword));
        }

        [Fact]
        public void Pdf17_UserKey()
        {
            byte[] salt = H.B(168, 94, 215, 192, 100, 38, 188, 40);
            byte[] ue = H.B(35, 150, 195, 169, 245, 51, 51, 255, 158, 158, 33, 242, 231, 75, 125, 190, 25, 126, 172, 114, 195,
                244, 137, 245, 234, 165, 42, 74, 60, 38, 17, 17);
            Assert.Equal(Key17, new PDF17().GetUserKey(User, salt, ue));
        }

        [Fact]
        public void Pdf17_OwnerKey()
        {
            byte[] salt = H.B(200, 245, 242, 12, 218, 123, 24, 120);
            byte[] oe = H.B(213, 202, 14, 189, 110, 76, 70, 191, 6, 195, 10, 190, 157, 100, 144, 85, 8, 62, 123, 178, 156, 229,
                50, 40, 229, 216, 54, 222, 34, 38, 106, 223);
            Assert.Equal(Key17, new PDF17().GetOwnerKey(Owner, salt, UBytes17, oe));
        }

        [Fact]
        public void Pdf20_CheckUserKey()
        {
            Assert.True(new PDF20().CheckUserPassword(User, H.B(83, 245, 146, 101, 198, 247, 34, 198), Head(UBytes20, 32)));
        }

        [Fact]
        public void Pdf20_CheckOwnerKey()
        {
            byte[] ownerPassword = H.B(88, 232, 62, 54, 245, 26, 245, 209, 137, 123, 221, 72, 199, 49, 37, 217, 31, 74, 115,
                167, 127, 158, 176, 77, 45, 163, 87, 47, 39, 90, 217, 141);
            Assert.True(new PDF20().CheckOwnerPassword(Owner, H.B(142, 232, 169, 208, 202, 214, 5, 185), UBytes20, ownerPassword));
        }

        [Fact]
        public void Pdf20_UserKey()
        {
            byte[] salt = H.B(191, 11, 16, 94, 237, 216, 20, 175);
            byte[] ue = H.B(121, 208, 2, 181, 230, 89, 156, 60, 253, 143, 212, 28, 84, 180, 196, 177, 173, 128, 221, 107, 46,
                20, 94, 186, 135, 51, 95, 24, 20, 223, 254, 36);
            Assert.Equal(Key20, new PDF20().GetUserKey(User, salt, ue));
        }

        [Fact]
        public void Pdf20_OwnerKey()
        {
            byte[] salt = H.B(29, 208, 185, 46, 11, 76, 135, 149);
            byte[] oe = H.B(209, 73, 224, 77, 103, 155, 201, 181, 190, 68, 223, 20, 62, 90, 56, 210, 5, 240, 178, 128, 238, 124,
                68, 254, 253, 244, 62, 108, 208, 135, 10, 251);
            Assert.Equal(Key20, new PDF20().GetOwnerKey(Owner, salt, UBytes20, oe));
        }
    }

    public class SaslPrepTests
    {
        [Fact]
        public void NormalizesWithRuntimeUnicodeVersion()
        {
            Assert.Equal("A", CryptoHashes.SaslPrep("\u1D2C"));
        }

        [Fact]
        public void NormalizesAroundLoneSurrogates()
        {
            Assert.Equal("a\uD800", CryptoHashes.SaslPrep("\u00AA\uD800"));
            Assert.Equal("\uDC00a\uD800b", CryptoHashes.SaslPrep("\uDC00\u00AA\uD800b"));
        }

        [Fact]
        public void LeavesAsciiUnchanged()
        {
            Assert.Equal("", CryptoHashes.SaslPrep(""));
            Assert.Equal("password", CryptoHashes.SaslPrep("password"));
        }

        [Fact]
        public void MapsNonAsciiSpaces()
        {
            Assert.Equal("a b", CryptoHashes.SaslPrep("a\u00A0b"));
            Assert.Equal("a b", CryptoHashes.SaslPrep("a\u2003b"));
            Assert.Equal("a b", CryptoHashes.SaslPrep("a\u3000b"));
        }

        [Fact]
        public void RemovesCharactersMappedToNothing()
        {
            Assert.Equal("password", CryptoHashes.SaslPrep("pass\u00ADword"));
            Assert.Equal("ab", CryptoHashes.SaslPrep("a\u200Db"));
            Assert.Equal("ab", CryptoHashes.SaslPrep("a\uFEFFb"));
        }

        [Fact]
        public void AppliesNfkc()
        {
            Assert.Equal("a", CryptoHashes.SaslPrep("\u00AA"));
            Assert.Equal("IX", CryptoHashes.SaslPrep("\u2168"));
            Assert.Equal("fi", CryptoHashes.SaslPrep("\uFB01"));
        }

        [Fact]
        public void ToleratesBidirectionalText()
        {
            Assert.Equal("\u0627\u0031", CryptoHashes.SaslPrep("\u0627\u0031"));
        }

        [Fact]
        public void PreparesSaslPrepPassword()
        {
            Assert.Equal("SaSLprep", CryptoHashes.SaslPrep("S\u00AASL\u00ADprep"));
        }

        [Fact]
        public void LoneSurrogateDoesNotThrow()
        {
            Assert.Equal("a\uD800b", CryptoHashes.SaslPrep("a\uD800b"));
        }
    }
}
