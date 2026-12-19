// Test fixture code. The standard security handler setup (algorithms 2-5 of ISO 32000-1 for R2-R4, and the R6 hash of
// ISO 32000-2) follows pdf.js src/core/crypto.js (commit 79cabe36, Apache-2.0), which only implements the reading side.
// The object encryption itself goes through the engine's CipherTransform (EncryptString / EncryptStream).
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public enum FormEncryption { None, Rc4_40, Rc4_128, Aes128, Aes256 }

    /// <summary>An /Encrypt dictionary built for known passwords, and the engine factory that encrypts with it.</summary>
    internal sealed class FormEncryptionSetup
    {
        private const int Permissions = -4;

        private static readonly byte[] Pad =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
        };

        public FormEncryption Kind { get; private set; }
        public string UserPassword { get; private set; }
        public string OwnerPassword { get; private set; }
        public byte[] Id { get; private set; }
        public PDict EncryptDict { get; private set; }
        public CipherTransformFactory Factory { get; private set; }

        public static FormEncryptionSetup Create(FormEncryption kind, string userPassword, string ownerPassword, byte[] id)
        {
            var s = new FormEncryptionSetup { Kind = kind, UserPassword = userPassword, OwnerPassword = ownerPassword, Id = id };
            if (kind == FormEncryption.Aes256) s.BuildV5(); else s.BuildLegacy();
            Dict engineDict = ToEngineDict(s.EncryptDict);
            s.Factory = new CipherTransformFactory(engineDict, CoreUtils.BytesToString(id), userPassword);
            return s;
        }

        private void BuildLegacy()
        {
            int v = 2, r = 3, bits = 128;
            if (Kind == FormEncryption.Rc4_40) { v = 1; r = 2; bits = 40; }
            else if (Kind == FormEncryption.Aes128) { v = 4; r = 4; }
            int n = bits / 8;

            byte[] o = ComputeO(r, n);
            byte[] key = ComputeKey(UserPassword, o, r, n);
            byte[] u = ComputeU(key, r);

            PDict d = new PDict().Set("Filter", Name.Get("Standard")).Set("V", v).Set("R", r).Set("Length", bits)
                .Set("P", Permissions).Set("O", CoreUtils.BytesToString(o)).Set("U", CoreUtils.BytesToString(u));
            if (v == 4)
            {
                d.Set("CF", new PDict().Set("StdCF", new PDict().Set("CFM", Name.Get("AESV2")).Set("AuthEvent", Name.Get("DocOpen")).Set("Length", 16)))
                 .Set("StmF", Name.Get("StdCF")).Set("StrF", Name.Get("StdCF"));
            }
            EncryptDict = d;
        }

        private byte[] ComputeO(int r, int n)
        {
            byte[] h = Md5(PadPassword(OwnerPassword.Length == 0 ? UserPassword : OwnerPassword));
            if (r >= 3) for (int i = 0; i < 50; i++) h = Md5(h);
            byte[] key = Take(h, n);
            byte[] o = Rc4(key, PadPassword(UserPassword));
            if (r >= 3) for (int i = 1; i <= 19; i++) o = Rc4(Xor(key, i), o);
            return o;
        }

        private byte[] ComputeKey(string password, byte[] o, int r, int n)
        {
            var input = new List<byte>(PadPassword(password));
            input.AddRange(o);
            input.AddRange(BitConverter.GetBytes(Permissions));
            input.AddRange(Id);
            byte[] h = Md5(input.ToArray());
            if (r >= 3) for (int i = 0; i < 50; i++) h = Md5(Take(h, n));
            return Take(h, n);
        }

        private byte[] ComputeU(byte[] key, int r)
        {
            var u = new byte[32];
            if (r == 2)
            {
                Array.Copy(Rc4(key, Pad), u, 32);
                return u;
            }
            var input = new List<byte>(Pad);
            input.AddRange(Id);
            byte[] x = Rc4(key, Md5(input.ToArray()));
            for (int i = 1; i <= 19; i++) x = Rc4(Xor(key, i), x);
            Array.Copy(x, u, 16);
            return u;
        }

        // R6: ISO 32000-2 algorithms 8 and 9, with fixed salts and file key so the output is reproducible.
        private void BuildV5()
        {
            byte[] fileKey = Seq(32, 0x40);
            byte[] uvs = Seq(8, 0x10), uks = Seq(8, 0x20), ovs = Seq(8, 0x30), oks = Seq(8, 0x50);
            byte[] userPw = Encoding.UTF8.GetBytes(UserPassword);
            byte[] ownerPw = Encoding.UTF8.GetBytes(OwnerPassword.Length == 0 ? UserPassword : OwnerPassword);
            var empty = new byte[0];

            byte[] u = Concat(Hash2B(userPw, Concat(userPw, uvs), empty), uvs, uks);
            byte[] ue = AesCbcNoPad(Hash2B(userPw, Concat(userPw, uks), empty), new byte[16], fileKey);
            byte[] o = Concat(Hash2B(ownerPw, Concat(ownerPw, ovs, u), u), ovs, oks);
            byte[] oe = AesCbcNoPad(Hash2B(ownerPw, Concat(ownerPw, oks, u), u), new byte[16], fileKey);

            var perms = new byte[16];
            Array.Copy(BitConverter.GetBytes(Permissions), perms, 4);
            for (int i = 4; i < 8; i++) perms[i] = 0xff;
            perms[8] = (byte)'T';
            perms[9] = (byte)'a'; perms[10] = (byte)'d'; perms[11] = (byte)'b';
            byte[] permsEnc;
            using (Aes aes = Aes.Create())
            {
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = fileKey;
                permsEnc = aes.CreateEncryptor().TransformFinalBlock(perms, 0, 16);
            }

            EncryptDict = new PDict().Set("Filter", Name.Get("Standard")).Set("V", 5).Set("R", 6).Set("Length", 256)
                .Set("P", Permissions)
                .Set("O", CoreUtils.BytesToString(o)).Set("U", CoreUtils.BytesToString(u))
                .Set("OE", CoreUtils.BytesToString(oe)).Set("UE", CoreUtils.BytesToString(ue))
                .Set("Perms", CoreUtils.BytesToString(permsEnc))
                .Set("CF", new PDict().Set("StdCF", new PDict().Set("CFM", Name.Get("AESV3")).Set("AuthEvent", Name.Get("DocOpen")).Set("Length", 32)))
                .Set("StmF", Name.Get("StdCF")).Set("StrF", Name.Get("StdCF"));
        }

        private static byte[] Hash2B(byte[] password, byte[] input, byte[] userBytes)
        {
            byte[] k = Sha(256, input);
            byte[] e = { 0 };
            int i = 0;
            while (i < 64 || e[e.Length - 1] > i - 32)
            {
                byte[] block = Concat(password, k, userBytes);
                var k1 = new byte[block.Length * 64];
                for (int j = 0; j < 64; j++) Array.Copy(block, 0, k1, j * block.Length, block.Length);
                e = AesCbcNoPad(Take(k, 16), Slice(k, 16, 32), k1);
                int sum = 0;
                for (int j = 0; j < 16; j++) sum += e[j];
                k = Sha(sum % 3 == 0 ? 256 : (sum % 3 == 1 ? 384 : 512), e);
                i++;
            }
            return Take(k, 32);
        }

        private static byte[] Sha(int bits, byte[] data)
        {
            using (HashAlgorithm h = bits == 256 ? (HashAlgorithm)SHA256.Create() : bits == 384 ? SHA384.Create() : SHA512.Create())
                return h.ComputeHash(data);
        }

        private static byte[] AesCbcNoPad(byte[] key, byte[] iv, byte[] data)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                aes.IV = iv;
                return aes.CreateEncryptor().TransformFinalBlock(data, 0, data.Length);
            }
        }

        private static Dict ToEngineDict(PDict d)
        {
            var result = new Dict(null);
            foreach (KeyValuePair<string, object> kv in d)
            {
                result.Set(kv.Key, kv.Value is PDict ? ToEngineDict((PDict)kv.Value) : kv.Value);
            }
            return result;
        }

        private static byte[] PadPassword(string password)
        {
            byte[] bytes = Encoding.GetEncoding(28591).GetBytes(password);
            var padded = new byte[32];
            int count = Math.Min(32, bytes.Length);
            Array.Copy(bytes, padded, count);
            Array.Copy(Pad, 0, padded, count, 32 - count);
            return padded;
        }

        private static byte[] Md5(byte[] data) { using (MD5 m = MD5.Create()) return m.ComputeHash(data); }
        private static byte[] Rc4(byte[] key, byte[] data) { return new ARCFourCipher(key).EncryptBlock(data); }
        private static byte[] Take(byte[] a, int n) { return Slice(a, 0, n); }

        private static byte[] Slice(byte[] a, int begin, int end)
        {
            var r = new byte[end - begin];
            Array.Copy(a, begin, r, 0, r.Length);
            return r;
        }

        private static byte[] Xor(byte[] key, int value)
        {
            var r = new byte[key.Length];
            for (int i = 0; i < key.Length; i++) r[i] = (byte)(key[i] ^ value);
            return r;
        }

        private static byte[] Concat(params byte[][] parts)
        {
            var list = new List<byte>();
            foreach (byte[] p in parts) list.AddRange(p);
            return list.ToArray();
        }

        private static byte[] Seq(int n, int start)
        {
            var r = new byte[n];
            for (int i = 0; i < n; i++) r[i] = (byte)(start + i);
            return r;
        }
    }
}
