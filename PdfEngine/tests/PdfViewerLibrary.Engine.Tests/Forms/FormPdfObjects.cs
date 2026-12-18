// Test fixture code for the AcroForm work; original code, no pdf.js port.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    /// <summary>Field flags (/Ff) and annotation flags (/F) used by the fixtures.</summary>
    internal static class FormFlags
    {
        public const int ReadOnly = 1, Required = 2, NoExport = 4;
        public const int Multiline = 1 << 12, Password = 1 << 13;
        public const int NoToggleToOff = 1 << 14, Radio = 1 << 15, PushButton = 1 << 16;
        public const int Combo = 1 << 17, Edit = 1 << 18, Sort = 1 << 19, FileSelect = 1 << 20, MultiSelect = 1 << 21;
        public const int DoNotSpellCheck = 1 << 22, DoNotScroll = 1 << 23, Comb = 1 << 24, RadiosInUnison = 1 << 25;
        public const int CommitOnSelChange = 1 << 26;

        public const int AnnotHidden = 2, AnnotPrint = 4, AnnotNoView = 32;
    }

    /// <summary>A literal PDF token written as is (e.g. "true").</summary>
    internal sealed class Raw
    {
        public readonly string Text;
        public Raw(string text) { Text = text; }
    }

    /// <summary>An ordered dictionary of builder values (see <see cref="PdfWriter"/> for the accepted value types).</summary>
    internal sealed class PDict : IEnumerable<KeyValuePair<string, object>>
    {
        private readonly List<KeyValuePair<string, object>> _items = new List<KeyValuePair<string, object>>();

        /// <summary>Sets or replaces a key; a null value removes it.</summary>
        public PDict Set(string key, object value)
        {
            int i = IndexOf(key);
            if (value == null)
            {
                if (i >= 0) _items.RemoveAt(i);
            }
            else if (i >= 0) _items[i] = new KeyValuePair<string, object>(key, value);
            else _items.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        public PDict Remove(string key) { return Set(key, null); }
        public bool Has(string key) { return IndexOf(key) >= 0; }
        public object Get(string key) { int i = IndexOf(key); return i >= 0 ? _items[i].Value : null; }
        public int Count { get { return _items.Count; } }

        private int IndexOf(string key)
        {
            for (int i = 0; i < _items.Count; i++) if (_items[i].Key == key) return i;
            return -1;
        }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() { return _items.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    /// <summary>A stream object: its dictionary (without /Length and /Filter) and the unencoded data.</summary>
    internal sealed class PStream
    {
        public readonly PDict Dict;
        public readonly byte[] Data;
        public readonly bool Flate;

        public PStream(PDict dict, string latin1Data, bool flate = false)
            : this(dict, CoreUtils.StringToBytes(latin1Data), flate) { }

        public PStream(PDict dict, byte[] data, bool flate = false)
        {
            Dict = dict;
            Data = data;
            Flate = flate;
        }
    }

    /// <summary>Serializes builder values to PDF syntax (a Latin-1 string, one char per byte).</summary>
    internal static class PdfWriter
    {
        public static byte[] Latin1(string s) { return CoreUtils.StringToBytes(s); }

        /// <summary>zlib stream (RFC 1950) of <paramref name="data"/>.</summary>
        public static byte[] Zlib(byte[] data)
        {
            var ms = new MemoryStream();
            ms.WriteByte(0x78);
            ms.WriteByte(0x9c);
            using (var deflate = new DeflateStream(ms, CompressionMode.Compress, true))
            {
                deflate.Write(data, 0, data.Length);
            }
            uint a = 1, b = 0;
            foreach (byte x in data)
            {
                a = (a + x) % 65521;
                b = (b + a) % 65521;
            }
            uint adler = (b << 16) | a;
            ms.WriteByte((byte)(adler >> 24));
            ms.WriteByte((byte)(adler >> 16));
            ms.WriteByte((byte)(adler >> 8));
            ms.WriteByte((byte)adler);
            return ms.ToArray();
        }

        public static string Number(double d)
        {
            if (d == Math.Floor(d) && Math.Abs(d) < 1e9) return ((long)d).ToString(CultureInfo.InvariantCulture);
            string s = d.ToString("0.######", CultureInfo.InvariantCulture);
            return s;
        }

        public static string Hex(string latin1)
        {
            var sb = new StringBuilder("<");
            foreach (char c in latin1) sb.Append(((int)c & 0xff).ToString("x2", CultureInfo.InvariantCulture));
            return sb.Append('>').ToString();
        }

        public static string Hex(byte[] bytes) { return Hex(CoreUtils.BytesToString(bytes)); }

        /// <summary>A PDF string: literal when printable ASCII and not encrypted, else hexadecimal.</summary>
        public static string String(string s, Func<string, string> encrypt)
        {
            if (encrypt != null) return Hex(encrypt(s));
            bool plain = true;
            foreach (char c in s) if (c < 32 || c > 126) { plain = false; break; }
            if (!plain) return Hex(s);
            var sb = new StringBuilder("(");
            foreach (char c in s)
            {
                if (c == '(' || c == ')' || c == '\\') sb.Append('\\');
                sb.Append(c);
            }
            return sb.Append(')').ToString();
        }

        public static string NameToken(string name)
        {
            var sb = new StringBuilder("/");
            foreach (char c in name)
            {
                if (c < '!' || c > '~' || "()<>[]{}/%#".IndexOf(c) >= 0)
                    sb.Append('#').Append(((int)c & 0xff).ToString("X2", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <param name="encrypt">Encrypts the strings of the current object, or null.</param>
        public static void Write(StringBuilder sb, object v, Func<string, string> encrypt)
        {
            if (v == null) sb.Append("null");
            else if (v is bool) sb.Append((bool)v ? "true" : "false");
            else if (v is int || v is long) sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
            else if (v is double) sb.Append(Number((double)v));
            else if (v is string) sb.Append(String((string)v, encrypt));
            else if (v is Name) sb.Append(NameToken(((Name)v).Value));
            else if (v is Ref) sb.Append(((Ref)v).Num).Append(' ').Append(((Ref)v).Gen).Append(" R");
            else if (v is FormField) sb.Append(((FormField)v).Num).Append(" 0 R");
            else if (v is Raw) sb.Append(((Raw)v).Text);
            else if (v is PDict)
            {
                sb.Append("<<");
                foreach (KeyValuePair<string, object> kv in (PDict)v)
                {
                    sb.Append(' ').Append(NameToken(kv.Key)).Append(' ');
                    Write(sb, kv.Value, encrypt);
                }
                sb.Append(" >>");
            }
            else if (v is IEnumerable)
            {
                sb.Append('[');
                bool first = true;
                foreach (object o in (IEnumerable)v)
                {
                    if (!first) sb.Append(' ');
                    first = false;
                    Write(sb, o, encrypt);
                }
                sb.Append(']');
            }
            else throw new ArgumentException("Unsupported value " + v.GetType());
        }
    }
}
