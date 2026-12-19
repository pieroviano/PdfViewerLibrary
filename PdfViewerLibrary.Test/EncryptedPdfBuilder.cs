using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Builds a one-page PDF encrypted with the standard security handler, RC4 128 bit (V2, R3), the scheme the
    /// native engine opens. The user and owner passwords are known, so password handling can be asserted.
    /// </summary>
    internal static class EncryptedPdfBuilder
    {
        public const string UserPassword = "user-secret";
        public const string OwnerPassword = "owner-secret";
        public const string Title = "Encrypted Title";

        private static readonly byte[] PasswordPadding =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
        };

        private const int Permissions = -4;
        private const int KeyLength = 16;

        public static byte[] Build()
        {
            var id = Encoding.ASCII.GetBytes("0123456789abcdef");
            var owner = ComputeOwnerEntry(OwnerPassword, UserPassword);
            var key = ComputeKey(UserPassword, owner, id);
            var user = ComputeUserEntry(key, id);

            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] >>",
                "<< /Title " + Hex(Rc4(ObjectKey(key, 4), Encoding.ASCII.GetBytes(Title))) + " >>",
                "<< /Filter /Standard /V 2 /R 3 /Length 128 /P " + Permissions.ToString(CultureInfo.InvariantCulture) +
                " /O " + Hex(owner) + " /U " + Hex(user) + " >>"
            };

            var builder = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(builder.Length);
                builder.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = builder.Length;
            builder.Append("xref\n0 ").Append(objects.Count + 1).Append('\n').Append("0000000000 65535 f\r\n");
            foreach (var offset in offsets)
            {
                builder.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
            }

            builder.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R /Info 4 0 R /Encrypt 5 0 R /ID [")
                .Append(Hex(id)).Append(Hex(id)).Append("] >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(builder.ToString());
        }

        /// <summary>
        /// The <see cref="TestPdfBuilder.BuildForm" /> document encrypted like <see cref="Build" />: every string and
        /// stream is encrypted with the key of its object, the /Encrypt dictionary is the last object.
        /// </summary>
        public static byte[] BuildForm()
        {
            var id = Encoding.ASCII.GetBytes("0123456789abcdef");
            var owner = ComputeOwnerEntry(OwnerPassword, UserPassword);
            var key = ComputeKey(UserPassword, owner, id);
            var user = ComputeUserEntry(key, id);
            var latin1 = Encoding.GetEncoding(28591);

            var objects = TestPdfBuilder.FormObjects(
                (objectNumber, text) => Hex(Rc4(ObjectKey(key, objectNumber), latin1.GetBytes(text))),
                (objectNumber, content) =>
                {
                    var data = Rc4(ObjectKey(key, objectNumber), latin1.GetBytes(content));
                    return "<< /Length " + data.Length.ToString(CultureInfo.InvariantCulture) + " >>\nstream\n" +
                           latin1.GetString(data) + "\nendstream";
                });
            objects.Add("<< /Filter /Standard /V 2 /R 3 /Length 128 /P " + Permissions.ToString(CultureInfo.InvariantCulture) +
                        " /O " + Hex(owner) + " /U " + Hex(user) + " >>");

            var builder = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(builder.Length);
                builder.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = builder.Length;
            builder.Append("xref\n0 ").Append(objects.Count + 1).Append('\n').Append("0000000000 65535 f\r\n");
            foreach (var offset in offsets)
            {
                builder.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
            }

            builder.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R /Encrypt ").Append(objects.Count)
                .Append(" 0 R /ID [").Append(Hex(id)).Append(Hex(id)).Append("] >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            return latin1.GetBytes(builder.ToString());
        }

        private static byte[] ComputeOwnerEntry(string owner, string user)
        {
            var key = Md5(Pad(owner.Length == 0 ? user : owner));
            for (var i = 0; i < 50; i++)
            {
                key = Md5(key);
            }

            key = Take(key, KeyLength);
            var result = Rc4(key, Pad(user));
            for (var round = 1; round <= 19; round++)
            {
                result = Rc4(Xor(key, round), result);
            }

            return result;
        }

        private static byte[] ComputeKey(string user, byte[] owner, byte[] id)
        {
            var input = new List<byte>(Pad(user));
            input.AddRange(owner);
            input.AddRange(BitConverter.GetBytes(Permissions));
            input.AddRange(id);
            var hash = Md5(input.ToArray());
            for (var i = 0; i < 50; i++)
            {
                hash = Md5(Take(hash, KeyLength));
            }

            return Take(hash, KeyLength);
        }

        private static byte[] ComputeUserEntry(byte[] key, byte[] id)
        {
            var input = new List<byte>(PasswordPadding);
            input.AddRange(id);
            var result = Rc4(key, Md5(input.ToArray()));
            for (var round = 1; round <= 19; round++)
            {
                result = Rc4(Xor(key, round), result);
            }

            var padded = new byte[32];
            Array.Copy(result, padded, 16);
            return padded;
        }

        // Algorithm 1: the key of an object is the MD5 of the file key, the object number and the generation.
        private static byte[] ObjectKey(byte[] key, int objectNumber)
        {
            var input = new List<byte>(key)
            {
                (byte) objectNumber, (byte) (objectNumber >> 8), (byte) (objectNumber >> 16), 0, 0
            };
            return Take(Md5(input.ToArray()), Math.Min(key.Length + 5, 16));
        }

        private static byte[] Pad(string password)
        {
            var bytes = Encoding.ASCII.GetBytes(password);
            var padded = new byte[32];
            var count = Math.Min(32, bytes.Length);
            Array.Copy(bytes, padded, count);
            Array.Copy(PasswordPadding, 0, padded, count, 32 - count);
            return padded;
        }

        private static byte[] Md5(byte[] data)
        {
            using (var md5 = MD5.Create())
            {
                return md5.ComputeHash(data);
            }
        }

        private static byte[] Take(byte[] data, int count)
        {
            var result = new byte[count];
            Array.Copy(data, result, count);
            return result;
        }

        private static byte[] Xor(byte[] key, int value)
        {
            var result = new byte[key.Length];
            for (var i = 0; i < key.Length; i++)
            {
                result[i] = (byte) (key[i] ^ value);
            }

            return result;
        }

        private static byte[] Rc4(byte[] key, byte[] data)
        {
            var s = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                s[i] = (byte) i;
            }

            for (int i = 0, j = 0; i < 256; i++)
            {
                j = (j + s[i] + key[i % key.Length]) & 255;
                var t = s[i];
                s[i] = s[j];
                s[j] = t;
            }

            var output = new byte[data.Length];
            for (int n = 0, i = 0, j = 0; n < data.Length; n++)
            {
                i = (i + 1) & 255;
                j = (j + s[i]) & 255;
                var t = s[i];
                s[i] = s[j];
                s[j] = t;
                output[n] = (byte) (data[n] ^ s[(s[i] + s[j]) & 255]);
            }

            return output;
        }

        private static string Hex(byte[] data)
        {
            var builder = new StringBuilder("<");
            foreach (var b in data)
            {
                builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            }

            return builder.Append('>').ToString();
        }
    }
}
