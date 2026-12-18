// Ported from pdf.js src/core/crypto.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Common part of the AES-256 (R5/R6) password algorithms.</summary>
    public abstract class PdfBase
    {
        protected abstract byte[] Hash(byte[] password, byte[] input, byte[] userBytes);

        public bool CheckOwnerPassword(byte[] password, byte[] ownerValidationSalt, byte[] userBytes, byte[] ownerPassword)
        {
            var hashData = new byte[password.Length + 56];
            Buffer.BlockCopy(password, 0, hashData, 0, password.Length);
            Buffer.BlockCopy(ownerValidationSalt, 0, hashData, password.Length, ownerValidationSalt.Length);
            Buffer.BlockCopy(userBytes, 0, hashData, password.Length + ownerValidationSalt.Length, userBytes.Length);
            byte[] result = Hash(password, hashData, userBytes);
            return CryptoUtil.ArrayEqual(result, ownerPassword);
        }

        public bool CheckUserPassword(byte[] password, byte[] userValidationSalt, byte[] userPassword)
        {
            var hashData = new byte[password.Length + 8];
            Buffer.BlockCopy(password, 0, hashData, 0, password.Length);
            Buffer.BlockCopy(userValidationSalt, 0, hashData, password.Length, userValidationSalt.Length);
            byte[] result = Hash(password, hashData, new byte[0]);
            return CryptoUtil.ArrayEqual(result, userPassword);
        }

        public byte[] GetOwnerKey(byte[] password, byte[] ownerKeySalt, byte[] userBytes, byte[] ownerEncryption)
        {
            var hashData = new byte[password.Length + 56];
            Buffer.BlockCopy(password, 0, hashData, 0, password.Length);
            Buffer.BlockCopy(ownerKeySalt, 0, hashData, password.Length, ownerKeySalt.Length);
            Buffer.BlockCopy(userBytes, 0, hashData, password.Length + ownerKeySalt.Length, userBytes.Length);
            byte[] key = Hash(password, hashData, userBytes);
            var cipher = new AES256Cipher(key);
            return cipher.DecryptBlock(ownerEncryption, false, new byte[16]);
        }

        public byte[] GetUserKey(byte[] password, byte[] userKeySalt, byte[] userEncryption)
        {
            var hashData = new byte[password.Length + 8];
            Buffer.BlockCopy(password, 0, hashData, 0, password.Length);
            Buffer.BlockCopy(userKeySalt, 0, hashData, password.Length, userKeySalt.Length);
            // `key` is the decryption key for the UE string.
            byte[] key = Hash(password, hashData, new byte[0]);
            var cipher = new AES256Cipher(key);
            return cipher.DecryptBlock(userEncryption, false, new byte[16]);
        }
    }

    /// <summary>Revision 5 (Adobe extension level 3) hash.</summary>
    public sealed class PDF17 : PdfBase
    {
        protected override byte[] Hash(byte[] password, byte[] input, byte[] userBytes)
        {
            return CryptoHashes.CalculateSHA256(input, 0, input.Length);
        }
    }

    /// <summary>Revision 6 (ISO 32000-2) hash, algorithm 2.B.</summary>
    public sealed class PDF20 : PdfBase
    {
        protected override byte[] Hash(byte[] password, byte[] input, byte[] userBytes)
        {
            byte[] k = CryptoHashes.CalculateSHA256(input, 0, input.Length);
            byte[] e = { 0 };
            int i = 0;
            while (i < 64 || e[e.Length - 1] > i - 32)
            {
                int combinedLength = password.Length + k.Length + userBytes.Length;
                var combinedArray = new byte[combinedLength];
                int writeOffset = 0;
                Buffer.BlockCopy(password, 0, combinedArray, writeOffset, password.Length);
                writeOffset += password.Length;
                Buffer.BlockCopy(k, 0, combinedArray, writeOffset, k.Length);
                writeOffset += k.Length;
                Buffer.BlockCopy(userBytes, 0, combinedArray, writeOffset, userBytes.Length);

                var k1 = new byte[combinedLength * 64];
                for (int j = 0, pos = 0; j < 64; j++, pos += combinedLength)
                {
                    Buffer.BlockCopy(combinedArray, 0, k1, pos, combinedLength);
                }
                // AES128 CBC NO PADDING with first 16 bytes of k as the key and the second 16 as the iv.
                var cipher = new AES128Cipher(CryptoUtil.Sub(k, 0, 16));
                e = cipher.Encrypt(k1, CryptoUtil.Sub(k, 16, 32));
                // The first 16 bytes as a big endian integer modulo 3: 256 % 3 == 1, so it is the sum of the bytes % 3.
                int sum = 0;
                for (int j = 0; j < 16; j++) sum += e[j];
                int remainder = sum % 3;
                if (remainder == 0) k = CryptoHashes.CalculateSHA256(e, 0, e.Length);
                else if (remainder == 1) k = CryptoHashes.CalculateSHA384(e, 0, e.Length);
                else k = CryptoHashes.CalculateSHA512(e, 0, e.Length);
                i++;
            }
            return CryptoUtil.Sub(k, 0, 32);
        }
    }

    internal static class CryptoUtil
    {
        /// <summary>pdf.js <c>subarray(begin, end)</c> (as a copy), clamped to the array.</summary>
        internal static byte[] Sub(byte[] a, int begin, int end)
        {
            if (end > a.Length) end = a.Length;
            if (begin < 0) begin = 0;
            if (end <= begin) return new byte[0];
            var r = new byte[end - begin];
            Buffer.BlockCopy(a, begin, r, 0, r.Length);
            return r;
        }

        internal static bool ArrayEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        /// <summary>The string as UTF-8 bytes in a Latin-1 string (pdf.js <c>utf8StringToString</c>), or null if it has lone surrogates.</summary>
        internal static string Utf8StringToString(string str)
        {
            for (int i = 0; i < str.Length; i++)
            {
                if (char.IsHighSurrogate(str[i]) && i + 1 < str.Length && char.IsLowSurrogate(str[i + 1])) i++;
                else if (char.IsSurrogate(str[i])) return null;
            }
            return CoreUtils.BytesToString(Encoding.UTF8.GetBytes(str));
        }
    }

    /// <summary>pdf.js <c>CipherTransform</c>: decrypts the strings and streams of one object.</summary>
    public sealed class CipherTransform : ICipherTransform
    {
        private static readonly RandomNumberGenerator Random = RandomNumberGenerator.Create();

        private readonly Func<Name, Func<ICipher>> _resolveCipher;
        private readonly Dictionary<string, Func<ICipher>> _cipherCache = new Dictionary<string, Func<ICipher>>();

        /// <param name="resolveCipher">Resolves a cipher constructor from a crypt filter name.</param>
        /// <param name="stringFilterName">Default crypt filter for strings.</param>
        /// <param name="streamFilterName">Default crypt filter for streams.</param>
        public CipherTransform(Func<Name, Func<ICipher>> resolveCipher, Name stringFilterName = null, Name streamFilterName = null)
        {
            _resolveCipher = resolveCipher;
            StreamFilterName = streamFilterName;
            StringFilterName = stringFilterName;
        }

        public Name EmbeddedFilterName { get; set; }
        public Name StreamFilterName { get; private set; }
        public Name StringFilterName { get; private set; }

        private Func<ICipher> GetCipher(Name filterName)
        {
            string key = filterName != null ? filterName.Value : "__default__";
            Func<ICipher> cipher;
            lock (_cipherCache)
            {
                if (!_cipherCache.TryGetValue(key, out cipher))
                {
                    cipher = _resolveCipher(filterName);
                    _cipherCache[key] = cipher;
                }
            }
            return cipher;
        }

        public BaseStream CreateStream(BaseStream stream, int length, Name cryptFilterName = null)
        {
            Func<ICipher> create = GetCipher(cryptFilterName ?? GetStreamFilterName(stream.Dict));
            ICipher cipher = create();
            return new DecryptStream(stream, length, delegate(byte[] data, bool finalize) { return cipher.DecryptBlock(data, finalize); });
        }

        public string DecryptString(string s)
        {
            ICipher cipher = GetCipher(StringFilterName)();
            byte[] data = CoreUtils.StringToBytes(s);
            data = cipher.DecryptBlock(data, true);
            return CoreUtils.BytesToString(data);
        }

        public string EncryptString(string s)
        {
            return Encrypt(s, StringFilterName);
        }

        /// <summary>Encrypts stream bytes (a Latin-1 string); unchanged for Identity.</summary>
        public string EncryptStream(string s, Dict dict, Name cryptFilterName = null)
        {
            return Encrypt(s, cryptFilterName ?? GetStreamFilterName(dict));
        }

        private Name GetStreamFilterName(Dict dict)
        {
            return EmbeddedFilterName != null && Primitives.IsDict(dict, "EmbeddedFile") ? EmbeddedFilterName : StreamFilterName;
        }

        private string Encrypt(string s, Name filterName)
        {
            ICipher cipher = GetCipher(filterName)();
            if (cipher is AesBaseCipher)
            {
                // Pad with "16 - (M mod 16)" chars (also 16 bytes of 0x10 when M is a multiple of 16), prepend a random IV.
                int pad = 16 - (s.Length % 16);
                s += new string((char)pad, pad);

                var iv = new byte[16];
                Random.GetBytes(iv);

                byte[] data = cipher.Encrypt(CoreUtils.StringToBytes(s), iv);
                var buf = new byte[16 + data.Length];
                Buffer.BlockCopy(iv, 0, buf, 0, 16);
                Buffer.BlockCopy(data, 0, buf, 16, data.Length);
                return CoreUtils.BytesToString(buf);
            }
            return CoreUtils.BytesToString(cipher.Encrypt(CoreUtils.StringToBytes(s)));
        }
    }

    /// <summary>pdf.js <c>CipherTransformFactory</c>: the standard security handler.</summary>
    public sealed class CipherTransformFactory : ICipherTransformFactory
    {
        private static readonly byte[] DefaultPasswordBytes =
        {
            0x28, 0xbf, 0x4e, 0x5e, 0x4e, 0x75, 0x8a, 0x41, 0x64, 0x00, 0x4e, 0x56,
            0xff, 0xfa, 0x01, 0x08, 0x2e, 0x2e, 0x00, 0xb6, 0xd0, 0x68, 0x3e, 0x80,
            0x2f, 0x0c, 0xa9, 0xfe, 0x64, 0x53, 0x69, 0x7a,
        };

        private readonly string _fileId;

        public string FilterName { get; private set; }
        public Dict Dict { get; private set; }
        public int Algorithm { get; private set; }
        public Dict Cf { get; private set; }
        public Name Stmf { get; private set; }
        public Name Strf { get; private set; }
        public Name Eff { get; private set; }
        public bool EncryptMetadata { get; private set; }

        /// <summary>The file encryption key; null while an /EFOpen document still waits for a password.</summary>
        public byte[] EncryptionKey { get; private set; }

        private static byte[] ByteArg(Dict dict, string key)
        {
            var s = dict.Get(key) as string;
            if (s == null) throw new FormatError("invalid encryption dictionary: missing /" + key);
            return CoreUtils.StringToBytes(s);
        }

        // JavaScript ToInt32 of a PDF number.
        private static int ToInt32(object value)
        {
            if (value is int) return (int)value;
            if (!PdfNumber.IsNumber(value)) return 0;
            double d = PdfNumber.ToDouble(value);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d) % 4294967296.0;
            if (d < 0) d += 4294967296.0;
            return unchecked((int)(uint)d);
        }

        // pdf.js: value || fallback. Truthy non-Name values become null (invalid).
        private static Name FilterNameOrIdentity(object value, Name fallback)
        {
            var name = value as Name;
            if (name != null) return name;
            bool falsy = value == null || (value is bool && !(bool)value) || (value is string && ((string)value).Length == 0)
                || (PdfNumber.IsNumber(value) && (PdfNumber.ToDouble(value) == 0 || double.IsNaN(PdfNumber.ToDouble(value))));
            return falsy ? fallback : null;
        }

        private static bool IsFalsyNumber(object value)
        {
            return value == null || (PdfNumber.IsNumber(value) && PdfNumber.ToDouble(value) == 0);
        }

        private static byte At(byte[] a, int i)
        {
            return i < a.Length ? a[i] : (byte)0;
        }

        private static byte[] CreateEncryptionKey20(int revision, byte[] password, byte[] ownerPassword,
            byte[] ownerValidationSalt, byte[] ownerKeySalt, byte[] uBytes, byte[] userPassword, byte[] userValidationSalt,
            byte[] userKeySalt, byte[] ownerEncryption, byte[] userEncryption)
        {
            if (password != null) password = CryptoUtil.Sub(password, 0, Math.Min(127, password.Length));
            else password = new byte[0];
            PdfBase pdfAlgorithm = revision == 6 ? (PdfBase)new PDF20() : new PDF17();

            if (pdfAlgorithm.CheckUserPassword(password, userValidationSalt, userPassword))
            {
                return pdfAlgorithm.GetUserKey(password, userKeySalt, userEncryption);
            }
            if (password.Length > 0 && pdfAlgorithm.CheckOwnerPassword(password, ownerValidationSalt, uBytes, ownerPassword))
            {
                return pdfAlgorithm.GetOwnerKey(password, ownerKeySalt, uBytes, ownerEncryption);
            }
            return null;
        }

        private static byte[] PrepareKeyData(byte[] fileId, byte[] password, byte[] ownerPassword, byte[] userPassword,
            int flags, int revision, int keyLength, bool encryptMetadata)
        {
            int hashDataSize = 40 + ownerPassword.Length + fileId.Length;
            var hashData = new byte[hashDataSize];
            int i = 0, j, n;
            if (password != null)
            {
                n = Math.Min(32, password.Length);
                for (; i < n; ++i) hashData[i] = password[i];
            }
            j = 0;
            while (i < 32) hashData[i++] = DefaultPasswordBytes[j++];
            // as now the padded password in the hashData[0..i]
            Buffer.BlockCopy(ownerPassword, 0, hashData, i, ownerPassword.Length);
            i += ownerPassword.Length;
            hashData[i++] = (byte)(flags & 0xff);
            hashData[i++] = (byte)((flags >> 8) & 0xff);
            hashData[i++] = (byte)((flags >> 16) & 0xff);
            hashData[i++] = (byte)((int)((uint)flags >> 24) & 0xff);
            Buffer.BlockCopy(fileId, 0, hashData, i, fileId.Length);
            i += fileId.Length;
            if (revision >= 4 && !encryptMetadata)
            {
                for (int f = 0; f < 4; f++) hashData[i + f] = 0xff;
                i += 4;
            }
            byte[] hash = CryptoHashes.CalculateMD5(hashData, 0, i);
            int keyLengthInBytes = keyLength >> 3;
            if (revision >= 3)
            {
                for (j = 0; j < 50; ++j) hash = CryptoHashes.CalculateMD5(hash, 0, keyLengthInBytes);
            }
            byte[] encryptionKey = CryptoUtil.Sub(hash, 0, keyLengthInBytes);
            ARCFourCipher cipher;
            byte[] checkData;

            if (revision >= 3)
            {
                i = 0;
                Buffer.BlockCopy(DefaultPasswordBytes, 0, hashData, i, 32);
                i += 32;
                Buffer.BlockCopy(fileId, 0, hashData, i, fileId.Length);
                i += fileId.Length;

                cipher = new ARCFourCipher(encryptionKey);
                checkData = cipher.EncryptBlock(CryptoHashes.CalculateMD5(hashData, 0, i));
                n = encryptionKey.Length;
                var derivedKey = new byte[n];
                for (j = 1; j <= 19; ++j)
                {
                    for (int k = 0; k < n; ++k) derivedKey[k] = (byte)(encryptionKey[k] ^ j);
                    cipher = new ARCFourCipher(derivedKey);
                    checkData = cipher.EncryptBlock(checkData);
                }
            }
            else
            {
                cipher = new ARCFourCipher(encryptionKey);
                checkData = cipher.EncryptBlock(DefaultPasswordBytes);
            }
            for (int k = 0; k < checkData.Length; k++)
            {
                if (k >= userPassword.Length || userPassword[k] != checkData[k]) return null;
            }
            return encryptionKey;
        }

        private static byte[] DecodeUserPassword(byte[] password, byte[] ownerPassword, int revision, int keyLength)
        {
            var hashData = new byte[32];
            int i = 0;
            int n = password != null ? Math.Min(32, password.Length) : 0;
            for (; i < n; ++i) hashData[i] = password[i];
            int j = 0;
            while (i < 32) hashData[i++] = DefaultPasswordBytes[j++];
            byte[] hash = CryptoHashes.CalculateMD5(hashData, 0, i);
            int keyLengthInBytes = keyLength >> 3;
            if (revision >= 3)
            {
                for (j = 0; j < 50; ++j) hash = CryptoHashes.CalculateMD5(hash, 0, hash.Length);
            }

            ARCFourCipher cipher;
            byte[] userPassword;
            if (revision >= 3)
            {
                userPassword = ownerPassword;
                var derivedKey = new byte[keyLengthInBytes];
                for (j = 19; j >= 0; j--)
                {
                    for (int k = 0; k < keyLengthInBytes; ++k) derivedKey[k] = (byte)(At(hash, k) ^ j);
                    cipher = new ARCFourCipher(derivedKey);
                    userPassword = cipher.EncryptBlock(userPassword);
                }
            }
            else
            {
                cipher = new ARCFourCipher(CryptoUtil.Sub(hash, 0, keyLengthInBytes));
                userPassword = cipher.EncryptBlock(ownerPassword);
            }
            return userPassword;
        }

        private static byte[] BuildObjectKey(int num, int gen, byte[] encryptionKey, bool isAes)
        {
            int n = encryptionKey.Length;
            var key = new byte[n + 9];
            Buffer.BlockCopy(encryptionKey, 0, key, 0, n);
            int i = n;
            key[i++] = (byte)(num & 0xff);
            key[i++] = (byte)((num >> 8) & 0xff);
            key[i++] = (byte)((num >> 16) & 0xff);
            key[i++] = (byte)(gen & 0xff);
            key[i++] = (byte)((gen >> 8) & 0xff);
            if (isAes)
            {
                key[i++] = 0x73;
                key[i++] = 0x41;
                key[i++] = 0x6c;
                key[i++] = 0x54;
            }
            byte[] hash = CryptoHashes.CalculateMD5(key, 0, i);
            return CryptoUtil.Sub(hash, 0, Math.Min(n + 5, 16));
        }

        private static byte[] Utf8PasswordToBytes(string password)
        {
            string converted = CryptoUtil.Utf8StringToString(password);
            if (converted == null)
            {
                PdfLog.Warn("CipherTransformFactory: Unable to convert UTF8 encoded password.");
                converted = password;
            }
            return CoreUtils.StringToBytes(converted);
        }

        /// <exception cref="FormatError">The /Encrypt dictionary is not supported or malformed.</exception>
        /// <exception cref="PasswordException">The password is missing or wrong.</exception>
        public CipherTransformFactory(Dict dict, string fileId, string password)
        {
            object filter = dict.Get("Filter");
            if (!Primitives.IsName(filter, "Standard")) throw new FormatError("unknown encryption method");
            FilterName = ((Name)filter).Value;
            Dict = dict;
            _fileId = fileId;
            object algorithmValue = dict.Get("V");
            if (!PdfNumber.IsInteger(algorithmValue)) throw new FormatError("unsupported encryption algorithm");
            int algorithm = PdfNumber.ToInt(algorithmValue);
            if (algorithm != 1 && algorithm != 2 && algorithm != 4 && algorithm != 5)
            {
                throw new FormatError("unsupported encryption algorithm");
            }
            Algorithm = algorithm;
            object keyLengthValue = dict.Get("Length");
            if (IsFalsyNumber(keyLengthValue))
            {
                // Spec asks to rely on encryption dictionary's Length entry, however some PDFs don't have it.
                keyLengthValue = null;
                if (algorithm <= 3)
                {
                    // For 1 and 2 it's fixed to 40-bit, for 3 40-bit is a minimal value.
                    keyLengthValue = 40;
                }
                else
                {
                    // Trying to find default handler -- it usually has Length.
                    var cfDict = dict.Get("CF") as Dict;
                    var streamCryptoName = dict.Get("StmF") as Name;
                    if (cfDict != null && streamCryptoName != null)
                    {
                        cfDict.SuppressEncryption = true; // See comment below.
                        var handlerDict = cfDict.Get(streamCryptoName.Value) as Dict;
                        object handlerLength = handlerDict != null ? handlerDict.Get("Length") : null;
                        if (IsFalsyNumber(handlerLength)) handlerLength = 128;
                        keyLengthValue = handlerLength;
                        if (PdfNumber.IsNumber(handlerLength) && PdfNumber.ToDouble(handlerLength) < 40)
                        {
                            // Sometimes it's incorrect value of bits, generators specify bytes.
                            keyLengthValue = ToInt32(handlerLength) << 3;
                        }
                    }
                }
            }
            if (!PdfNumber.IsInteger(keyLengthValue)) throw new FormatError("invalid key length");
            int keyLength = PdfNumber.ToInt(keyLengthValue);
            // PDFium rejects keys longer than 32 bytes; the MD5 key derivation loops over the key length.
            if (keyLength < 40 || keyLength > 256 || keyLength % 8 != 0) throw new FormatError("invalid key length");

            Dict cf = null;
            Name stmf = Name.Get("Identity");
            Name strf = Name.Get("Identity");
            Name eff = stmf;

            if (algorithm >= 4)
            {
                var cfDict = dict.Get("CF") as Dict;
                if (cfDict != null)
                {
                    // The 'CF' dictionary itself should not be encrypted; suppressing it prevents an infinite loop in
                    // XRef.fetchUncompressed if the dictionary contains indirect objects (issue7665.pdf).
                    cfDict.SuppressEncryption = true;
                    cf = cfDict;
                }
                // A present but non-Name value is kept as null so that resolving it throws "Invalid crypt filter name."
                stmf = FilterNameOrIdentity(dict.Get("StmF"), Name.Get("Identity"));
                strf = FilterNameOrIdentity(dict.Get("StrF"), Name.Get("Identity"));
                eff = FilterNameOrIdentity(dict.Get("EFF"), stmf);
            }
            Cf = cf;
            Stmf = stmf;
            Strf = strf;
            Eff = eff;

            byte[] ownerBytes = ByteArg(dict, "O"), userBytes = ByteArg(dict, "U");
            // prepare keys
            byte[] ownerPassword = CryptoUtil.Sub(ownerBytes, 0, 32);
            byte[] userPassword = CryptoUtil.Sub(userBytes, 0, 32);
            int flags = ToInt32(dict.Get("P"));
            object revisionValue = dict.Get("R");
            int revision = PdfNumber.IsNumber(revisionValue) ? ToInt32(revisionValue) : 0;
            bool isRevision6 = PdfNumber.IsNumber(revisionValue) && PdfNumber.ToDouble(revisionValue) == 6;
            object encryptMetadataValue = dict.Get("EncryptMetadata");
            bool encryptMetadata = (algorithm == 4 || algorithm == 5)
                && !(encryptMetadataValue is bool && !(bool)encryptMetadataValue);
            // V=1 and V=2 ignore /EncryptMetadata (ISO 32000-2, Table 21).
            EncryptMetadata = encryptMetadata || (algorithm != 4 && algorithm != 5);

            byte[] fileIdBytes = CoreUtils.StringToBytes(fileId);
            byte[] passwordBytes = null, rawPasswordBytes = null;
            if (!string.IsNullOrEmpty(password))
            {
                if (isRevision6)
                {
                    string preppedPassword = CryptoHashes.SaslPrep(password);
                    passwordBytes = Utf8PasswordToBytes(preppedPassword);
                    if (preppedPassword != password) rawPasswordBytes = Utf8PasswordToBytes(password);
                }
                else if (algorithm == 5)
                {
                    passwordBytes = Utf8PasswordToBytes(password);
                }
                else
                {
                    passwordBytes = CoreUtils.StringToBytes(password);
                }
            }

            byte[] encryptionKey = null;
            if (algorithm != 5)
            {
                encryptionKey = PrepareKeyData(fileIdBytes, passwordBytes, ownerPassword, userPassword, flags, revision,
                    keyLength, encryptMetadata);
            }
            else
            {
                byte[] ownerValidationSalt = CryptoUtil.Sub(ownerBytes, 32, 40);
                byte[] ownerKeySalt = CryptoUtil.Sub(ownerBytes, 40, 48);
                byte[] uBytes = CryptoUtil.Sub(userBytes, 0, 48);
                byte[] userValidationSalt = CryptoUtil.Sub(userBytes, 32, 40);
                byte[] userKeySalt = CryptoUtil.Sub(userBytes, 40, 48);
                byte[] ownerEncryption = ByteArg(dict, "OE");
                byte[] userEncryption = ByteArg(dict, "UE");
                ByteArg(dict, "Perms");
                byte[][] candidates = rawPasswordBytes != null
                    ? new[] { passwordBytes, rawPasswordBytes }
                    : new[] { passwordBytes };
                foreach (byte[] candidate in candidates)
                {
                    encryptionKey = CreateEncryptionKey20(revision, candidate, ownerPassword, ownerValidationSalt,
                        ownerKeySalt, uBytes, userPassword, userValidationSalt, userKeySalt, ownerEncryption,
                        userEncryption);
                    if (encryptionKey != null) break;
                }
            }
            if (encryptionKey == null)
            {
                if (string.IsNullOrEmpty(password))
                {
                    if (Algorithm >= 4 && Primitives.IsName(Stmf, "Identity") && Primitives.IsName(Strf, "Identity"))
                    {
                        Dict effCF = Cf != null && Eff != null ? Cf.Get(Eff.Value) as Dict : null;
                        object authEvent = effCF != null ? effCF.Get("AuthEvent") : null;
                        if (Primitives.IsName(authEvent, "EFOpen"))
                        {
                            // For EFOpen with Identity as default stream/string filters, defer password prompting until
                            // an EmbeddedFile stream is actually read.
                            EncryptionKey = null;
                            return;
                        }
                    }
                    throw new PasswordException("No password given", PasswordReason.NeedPassword);
                }
                // Attempting use the password as an owner password
                byte[] decodedPassword = DecodeUserPassword(passwordBytes, ownerPassword, revision, keyLength);
                encryptionKey = PrepareKeyData(fileIdBytes, decodedPassword, ownerPassword, userPassword, flags, revision,
                    keyLength, encryptMetadata);
            }

            if (encryptionKey == null) throw new PasswordException("Incorrect Password", PasswordReason.IncorrectPassword);

            if (algorithm == 4 && encryptionKey.Length < 16)
            {
                // Extend key to 16 byte minimum (undocumented), fixes issue19484_1.pdf and issue19484_2.pdf.
                EncryptionKey = new byte[16];
                Buffer.BlockCopy(encryptionKey, 0, EncryptionKey, 0, encryptionKey.Length);
            }
            else
            {
                EncryptionKey = encryptionKey;
            }
        }

        /// <summary>Sets a new password, e.g. to unlock a deferred /EFOpen document.</summary>
        public void SetPassword(string password)
        {
            var transform = new CipherTransformFactory(Dict, _fileId, password);
            EncryptionKey = transform.EncryptionKey;
        }

        ICipherTransform ICipherTransformFactory.CreateCipherTransform(int num, int gen)
        {
            return CreateCipherTransform(num, gen);
        }

        public CipherTransform CreateCipherTransform(int num, int gen)
        {
            if (Algorithm == 4 || Algorithm == 5)
            {
                Func<Name, Func<ICipher>> resolveCipher = delegate(Name filterName)
                {
                    if (filterName == null) throw new FormatError("Invalid crypt filter name.");
                    // Without /CF, only the predefined Identity filter can be referenced.
                    Dict cryptFilter = Cf != null ? Cf.Get(filterName.Value) as Dict : null;
                    object cfm = cryptFilter != null ? cryptFilter.Get("CFM") : null;
                    var cfmName = cfm as Name;

                    if (cfm == null || (cfmName != null && cfmName.Value == "None"))
                    {
                        return delegate { return new NullCipher(); };
                    }
                    if (EncryptionKey == null) throw new PasswordException("No password given", PasswordReason.NeedPassword);
                    string cfmValue = cfmName != null ? cfmName.Value : null;
                    byte[] key = EncryptionKey;
                    if (Algorithm == 5 || cfmValue == "AESV3")
                    {
                        // V=5 always uses 256-bit AES with the file encryption key, even when a producer wrongly sets the
                        // crypt filter's CFM to AESV2 (bug 2046659).
                        return delegate { return new AES256Cipher(key); };
                    }
                    if (cfmValue == "V2")
                    {
                        byte[] objectKey = BuildObjectKey(num, gen, key, false);
                        return delegate { return new ARCFourCipher(objectKey); };
                    }
                    if (cfmValue == "AESV2")
                    {
                        byte[] objectKey = BuildObjectKey(num, gen, key, true);
                        return delegate { return new AES128Cipher(objectKey); };
                    }
                    throw new FormatError("Unknown crypto method");
                };

                return new CipherTransform(resolveCipher, Strf, Stmf) { EmbeddedFilterName = Eff };
            }

            // algorithms 1 and 2
            Func<Name, Func<ICipher>> resolveRc4 = delegate
            {
                byte[] objectKey = BuildObjectKey(num, gen, EncryptionKey, false);
                return delegate { return new ARCFourCipher(objectKey); };
            };
            return new CipherTransform(resolveRc4);
        }
    }
}
