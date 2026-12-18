// Rewrites a parsed document as a classic, unencrypted file whose streams are stored without the simple filters
// (Flate, LZW, ASCII85, ASCIIHex, RunLength), so byte mutations reach the font, CMap, function and content parsers
// instead of dying in the decompressor. Image codecs (DCT, JPX, JBIG2, CCITT) stay encoded.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using Stream = System.IO.Stream;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    /// <summary>Builds small classic PDF files object by object.</summary>
    internal sealed class MiniPdf
    {
        private readonly List<KeyValuePair<int, byte[]>> _objects = new List<KeyValuePair<int, byte[]>>();
        private readonly Dictionary<int, int> _gens = new Dictionary<int, int>();
        public string Version = "1.7";

        public MiniPdf Add(int num, string body)
        {
            return Add(num, 0, Encoding.ASCII.GetBytes(body));
        }

        public MiniPdf Add(int num, int gen, byte[] body)
        {
            _objects.Add(new KeyValuePair<int, byte[]>(num, body));
            _gens[num] = gen;
            return this;
        }

        /// <summary>Adds a stream object; <paramref name="dictEntries"/> is the dictionary content without /Length.</summary>
        public MiniPdf AddStream(int num, string dictEntries, byte[] data)
        {
            var ms = new MemoryStream();
            Write(ms, "<< " + dictEntries + " /Length " + data.Length.ToString(CultureInfo.InvariantCulture) + " >>\nstream\n");
            ms.Write(data, 0, data.Length);
            Write(ms, "\nendstream");
            return Add(num, 0, ms.ToArray());
        }

        public byte[] Build(string trailerEntries)
        {
            var ms = new MemoryStream();
            Write(ms, "%PDF-" + Version + "\n%\u00e2\u00e3\u00cf\u00d3\n");
            var offsets = new Dictionary<int, long>();
            int max = 0;
            foreach (var o in _objects)
            {
                offsets[o.Key] = ms.Position;
                if (o.Key > max) max = o.Key;
                Write(ms, o.Key.ToString(CultureInfo.InvariantCulture) + " " + _gens[o.Key].ToString(CultureInfo.InvariantCulture) + " obj\n");
                ms.Write(o.Value, 0, o.Value.Length);
                Write(ms, "\nendobj\n");
            }
            long xref = ms.Position;
            Write(ms, "xref\n0 " + (max + 1).ToString(CultureInfo.InvariantCulture) + "\n");
            for (int i = 0; i <= max; i++)
            {
                long off;
                if (i > 0 && offsets.TryGetValue(i, out off))
                {
                    Write(ms, off.ToString("D10", CultureInfo.InvariantCulture) + " " + _gens[i].ToString("D5", CultureInfo.InvariantCulture) + " n \n");
                }
                else
                {
                    Write(ms, "0000000000 65535 f \n");
                }
            }
            Write(ms, "trailer\n<< /Size " + (max + 1).ToString(CultureInfo.InvariantCulture) + " " + trailerEntries + " >>\nstartxref\n"
                + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
            return ms.ToArray();
        }

        private static void Write(Stream s, string text)
        {
            byte[] b = Encoding.GetEncoding(28591).GetBytes(text);
            s.Write(b, 0, b.Length);
        }
    }

    internal static class PdfNormalizer
    {
        private const int MaxObjects = 6000;
        private const int MaxOutput = 6 * 1024 * 1024;

        private static readonly HashSet<string> SimpleFilters = new HashSet<string>
        {
            "FlateDecode", "LZWDecode", "ASCII85Decode", "ASCIIHexDecode", "RunLengthDecode",
        };

        /// <summary>Returns the normalised file, or null when the document cannot (or should not) be rewritten.</summary>
        public static byte[] Normalize(byte[] original)
        {
            return Normalize(original, true);
        }

        [ThreadStatic] private static bool _keepFilters;

        /// <param name="decodeSimple">False keeps every stream raw with its original filters (focused seeds of the decoders).</param>
        public static byte[] Normalize(byte[] original, bool decodeSimple)
        {
            _keepFilters = !decodeSimple;
            PdfFile file;
            try
            {
                file = PdfFile.Open(original);
            }
            catch (Exception)
            {
                return null;
            }
            try
            {
                if (file.Trailer == null || file.Trailer.Has("Encrypt")) return null;
                var pdf = new MiniPdf();
                if (file.Version != null) pdf.Version = file.Version;
                int count = Math.Min(file.Xref.EntryCount, MaxObjects);
                int total = 0;
                int written = 0;
                for (int i = 1; i < count; i++)
                {
                    XRefEntry entry = file.Xref.GetEntry(i);
                    if (entry == null) continue;
                    object obj;
                    try
                    {
                        obj = file.Xref.Fetch(Ref.Get(i, entry.Gen));
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    var dict = obj as Dict ?? (obj is BaseStream ? ((BaseStream)obj).Dict : null);
                    if (dict != null)
                    {
                        var type = dict.Get("Type") as Name;
                        if (type != null && (type.Value == "ObjStm" || type.Value == "XRef")) continue;
                    }
                    byte[] body;
                    try
                    {
                        var ms = new MemoryStream();
                        WriteObject(ms, obj, 0);
                        body = ms.ToArray();
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    total += body.Length;
                    if (total > MaxOutput) return null;
                    pdf.Add(i, entry.Gen, body);
                    written++;
                }
                if (written == 0) return null;
                var trailer = new StringBuilder();
                foreach (string key in new[] { "Root", "Info" })
                {
                    var r = file.Trailer.GetRaw(key) as Ref;
                    if (r != null) trailer.Append("/" + key + " " + r.Num + " " + r.Gen + " R ");
                }
                var id = file.Trailer.GetRaw("ID") as List<object>;
                if (id != null)
                {
                    var ms = new MemoryStream();
                    ms.WriteByte((byte)'/');
                    Raw(ms, "ID ");
                    WriteObject(ms, id, 0);
                    trailer.Append(Encoding.GetEncoding(28591).GetString(ms.ToArray()));
                }
                return pdf.Build(trailer.ToString());
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static byte[] RawBytes(BaseStream stream)
        {
            BaseStream orig = stream.GetOriginalStream();
            orig.Reset();
            return orig.GetBytes();
        }

        /// <summary>
        /// Focused seeds: for every font, image, shading, colour space, function and CMap object of the file, a tiny document
        /// holding that object and everything it references.
        /// </summary>
        public static List<byte[]> ExtractFocused(byte[] original, bool decodeSimple, int maxSeeds, int maxSize)
        {
            var result = new List<byte[]>();
            _keepFilters = !decodeSimple;
            PdfFile file;
            try { file = PdfFile.Open(original); }
            catch (Exception) { return result; }
            if (file.Trailer == null || file.Trailer.Has("Encrypt")) return result;
            int count = Math.Min(file.Xref.EntryCount, MaxObjects);
            var seen = new HashSet<string>();
            for (int i = 1; i < count && result.Count < maxSeeds; i++)
            {
                XRefEntry entry;
                object obj;
                try
                {
                    entry = file.Xref.GetEntry(i);
                    if (entry == null) continue;
                    obj = file.Xref.Fetch(Ref.Get(i, entry.Gen));
                }
                catch (Exception) { continue; }
                string kind = FocusKind(obj);
                if (kind == null) continue;
                byte[] doc = null;
                try { doc = BuildFocused(file, i, entry.Gen, maxSize); }
                catch (Exception) { }
                if (doc == null) continue;
                // One seed per distinct shape (kind + size bucket) keeps the set varied rather than repetitive.
                string key = kind + (doc.Length / 64);
                if (!seen.Add(key)) continue;
                result.Add(doc);
            }
            return result;
        }

        private static string FocusKind(object obj)
        {
            var stream = obj as BaseStream;
            Dict dict = obj as Dict ?? (stream != null ? stream.Dict : null);
            if (dict != null)
            {
                var type = dict.Get("Type") as Name;
                var sub = dict.Get("Subtype") as Name;
                if (type != null && (type.Value == "ObjStm" || type.Value == "XRef" || type.Value == "Catalog" || type.Value == "Pages" || type.Value == "Page")) return null;
                if (type != null && type.Value == "Font") return "font";
                if (sub != null && sub.Value == "Image") return "image";
                if (dict.Has("ShadingType")) return "shading";
                if (dict.Has("FunctionType")) return "function";
                if (dict.Has("CMapName") || (type != null && type.Value == "CMap")) return "cmap";
                if (type != null && type.Value == "FontDescriptor") return "descriptor";
                if (stream != null && dict.Has("N") && dict.Has("Alternate")) return "icc";
                if (stream != null && dict.Has("Length1")) return "fontfile";
                if (stream != null && sub != null && (sub.Value == "Type1C" || sub.Value == "CIDFontType0C" || sub.Value == "OpenType")) return "fontfile";
                if (stream != null && sub != null && sub.Value == "Form") return "form";
            }
            var list = obj as List<object>;
            if (list != null && list.Count > 0 && list.Count < 12 && list[0] is Name)
            {
                string n = ((Name)list[0]).Value;
                if (n == "ICCBased" || n == "Indexed" || n == "Separation" || n == "DeviceN" || n == "CalRGB" || n == "CalGray" || n == "Lab" || n == "Pattern") return "colorspace";
            }
            return null;
        }

        private static byte[] BuildFocused(PdfFile file, int rootNum, int rootGen, int maxSize)
        {
            var order = new List<Ref>();
            var seen = new HashSet<string>();
            var queue = new Queue<Ref>();
            queue.Enqueue(Ref.Get(rootNum, rootGen));
            var pdf = new MiniPdf();
            int total = 0;
            int max = 0;
            while (queue.Count > 0 && order.Count < 60)
            {
                Ref r = queue.Dequeue();
                if (!seen.Add(r.Num + " " + r.Gen)) continue;
                object obj = file.Xref.Fetch(r);
                var refs = new List<Ref>();
                CollectRefs(obj, refs, 0);
                foreach (Ref c in refs) queue.Enqueue(c);
                var ms = new MemoryStream();
                WriteObject(ms, obj, 0);
                total += (int)ms.Length;
                if (total > maxSize) return null;
                pdf.Add(r.Num, r.Gen, ms.ToArray());
                order.Add(r);
                if (r.Num > max) max = r.Num;
            }
            int cat = max + 1, pages = max + 2, page = max + 3;
            pdf.Add(cat, "<< /Type /Catalog /Pages " + pages + " 0 R >>");
            pdf.Add(pages, "<< /Type /Pages /Kids [ " + page + " 0 R ] /Count 1 >>");
            pdf.Add(page, "<< /Type /Page /Parent " + pages + " 0 R /MediaBox [ 0 0 100 100 ] >>");
            return pdf.Build("/Root " + cat + " 0 R");
        }

        private static void CollectRefs(object o, List<Ref> into, int depth)
        {
            if (depth > 30 || into.Count > 200) return;
            var r = o as Ref;
            if (r != null) { into.Add(r); return; }
            var list = o as List<object>;
            if (list != null) { foreach (object e in list) CollectRefs(e, into, depth + 1); return; }
            var stream = o as BaseStream;
            Dict dict = o as Dict ?? (stream != null ? stream.Dict : null);
            if (dict != null)
            {
                foreach (KeyValuePair<string, object> kv in dict.GetRawEntries())
                {
                    if (kv.Key == "Parent" || kv.Key == "P" || kv.Key == "Prev" || kv.Key == "Next") continue;
                    CollectRefs(kv.Value, into, depth + 1);
                }
            }
        }

        private static void Raw(Stream s, string t)
        {
            byte[] b = Encoding.GetEncoding(28591).GetBytes(t);
            s.Write(b, 0, b.Length);
        }

        private static void WriteObject(Stream s, object o, int depth)
        {
            if (depth > 40) { Raw(s, "null"); return; }
            if (o == null || o is Marker || o is Cmd) { Raw(s, "null"); return; }
            if (o is bool) { Raw(s, (bool)o ? "true" : "false"); return; }
            if (o is int) { Raw(s, ((int)o).ToString(CultureInfo.InvariantCulture)); return; }
            if (o is long) { Raw(s, ((long)o).ToString(CultureInfo.InvariantCulture)); return; }
            if (o is double)
            {
                double d = (double)o;
                if (double.IsNaN(d) || double.IsInfinity(d)) d = 0;
                string t = d.ToString("0.#######", CultureInfo.InvariantCulture);
                Raw(s, t == "-0" ? "0" : t);
                return;
            }
            if (o is string)
            {
                var sb = new StringBuilder("<");
                foreach (char c in (string)o) sb.Append(((int)c & 0xff).ToString("x2"));
                sb.Append('>');
                Raw(s, sb.ToString());
                return;
            }
            var name = o as Name;
            if (name != null)
            {
                var sb = new StringBuilder("/");
                foreach (char c in name.Value)
                {
                    int v = c & 0xff;
                    if (v <= 0x20 || v >= 0x7f || "()<>[]{}/%#".IndexOf(c) >= 0) sb.Append('#').Append(v.ToString("x2"));
                    else sb.Append(c);
                }
                Raw(s, sb.ToString());
                return;
            }
            var r = o as Ref;
            if (r != null) { Raw(s, r.Num + " " + r.Gen + " R"); return; }
            var list = o as List<object>;
            if (list != null)
            {
                Raw(s, "[");
                foreach (object e in list) { Raw(s, " "); WriteObject(s, e, depth + 1); }
                Raw(s, " ]");
                return;
            }
            var stream = o as BaseStream;
            if (stream != null) { WriteStream(s, stream, depth); return; }
            var dict = o as Dict;
            if (dict != null) { WriteDict(s, dict, depth, null); return; }
            Raw(s, "null");
        }

        private static void WriteDict(Stream s, Dict dict, int depth, HashSet<string> skip)
        {
            Raw(s, "<<");
            foreach (KeyValuePair<string, object> kv in dict.GetRawEntries())
            {
                if (skip != null && skip.Contains(kv.Key)) continue;
                Raw(s, " ");
                WriteObject(s, Name.Get(kv.Key), depth + 1);
                Raw(s, " ");
                WriteObject(s, kv.Value, depth + 1);
            }
            Raw(s, " >>");
        }

        private static void WriteStream(Stream s, BaseStream stream, int depth)
        {
            Dict dict = stream.Dict ?? new Dict();
            if (_keepFilters)
            {
                WriteStreamWith(s, dict, new HashSet<string> { "Length" }, null, null, RawBytes(stream), depth);
                return;
            }
            byte[] data;
            List<string> names = new List<string>();
            List<object> parms = new List<object>();
            try
            {
                BaseStream orig = stream.GetOriginalStream();
                orig.Reset();
                data = orig.GetBytes();
                var filter = dict.Get("F", "Filter");
                var fparams = dict.Get("DP", "DecodeParms");
                var fname = filter as Name;
                var flist = filter as List<object>;
                if (fname != null) { names.Add(fname.Value); parms.Add(fparams as Dict); }
                else if (flist != null)
                {
                    var plist = fparams as List<object>;
                    for (int i = 0; i < flist.Count; i++)
                    {
                        var n = dict.Xref != null ? dict.Xref.FetchIfRef(flist[i]) as Name : flist[i] as Name;
                        if (n == null) throw new FormatException();
                        names.Add(n.Value);
                        object p = plist != null && i < plist.Count ? plist[i] : null;
                        parms.Add(dict.Xref != null ? dict.Xref.FetchIfRef(p) as Dict : p as Dict);
                    }
                }
                int skipped = 0;
                BaseStream cur = new PdfViewerLibrary.Engine.Core.Stream(data);
                while (skipped < names.Count)
                {
                    string n = FilterFactory.Canonicalize(names[skipped]);
                    if (!SimpleFilters.Contains(n)) break;
                    BaseStream next = FilterFactory.Create(cur, n, skipped == 0 ? (int?)data.Length : null, parms[skipped] as Dict,
                        null, dict.Xref);
                    byte[] decoded = next.GetBytes();
                    if (decoded.Length > 4 * 1024 * 1024) break;
                    cur = new PdfViewerLibrary.Engine.Core.Stream(decoded);
                    skipped++;
                }
                if (skipped > 0)
                {
                    cur.Reset();
                    data = cur.GetBytes();
                    names.RemoveRange(0, skipped);
                    parms.RemoveRange(0, skipped);
                }
            }
            catch (Exception)
            {
                // Keep the raw bytes and the original filters.
                data = RawBytes(stream);
                names.Clear();
                parms.Clear();
                var skipAll = new HashSet<string> { "Length" };
                WriteStreamWith(s, dict, skipAll, null, null, data, depth);
                return;
            }
            var skip = new HashSet<string> { "Length", "Filter", "F", "DecodeParms", "DP" };
            WriteStreamWith(s, dict, skip, names, parms, data, depth);
        }

        private static void WriteStreamWith(Stream s, Dict dict, HashSet<string> skip, List<string> names, List<object> parms,
            byte[] data, int depth)
        {
            Raw(s, "<<");
            foreach (KeyValuePair<string, object> kv in dict.GetRawEntries())
            {
                if (skip.Contains(kv.Key)) continue;
                Raw(s, " ");
                WriteObject(s, Name.Get(kv.Key), depth + 1);
                Raw(s, " ");
                WriteObject(s, kv.Value, depth + 1);
            }
            if (names != null && names.Count > 0)
            {
                Raw(s, " /Filter [");
                foreach (string n in names) { Raw(s, " "); WriteObject(s, Name.Get(n), depth + 1); }
                Raw(s, " ] /DecodeParms [");
                foreach (object p in parms) { Raw(s, " "); WriteObject(s, p, depth + 1); }
                Raw(s, " ]");
            }
            Raw(s, " /Length " + data.Length.ToString(CultureInfo.InvariantCulture) + " >>\nstream\n");
            s.Write(data, 0, data.Length);
            Raw(s, "\nendstream");
        }
    }
}
