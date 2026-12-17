// Ported from pdf.js src/core/cff_parser.js (CFF, CFFHeader, CFFStrings, CFFIndex, CFFDict, CFFTopDict,
// CFFPrivateDict, CFFCharset, CFFEncoding, CFFFDSelect, CFFOffsetTracker)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Compact Font Format: the parsed (or to be compiled) structures of one font.</summary>
    public class CFF
    {
        public CFFHeader Header;
        public List<string> Names = new List<string>();
        public CFFTopDict TopDict;
        public CFFStrings Strings = new CFFStrings();
        public CFFIndex GlobalSubrIndex;

        // The following could really be per font, but since we only have one font store them here.
        public CFFEncoding Encoding;
        public CFFCharset Charset;
        public CFFIndex CharStrings;
        public List<CFFTopDict> FdArray = new List<CFFTopDict>();
        public CFFFDSelect FdSelect;
        public bool IsCIDFont;
        public int CharStringCount;

        /// <summary>Set by <see cref="CFFParser.Parse"/> when the charstrings were validated; glyph id to charstring seac data (adx, ady, bchar, achar).</summary>
        public Dictionary<int, double[]> Seacs;

        /// <summary>Set by <see cref="CFFParser.Parse"/> when the charstrings were validated; the advance width of each glyph.</summary>
        public List<double> Widths;

        public int RawFileLength;

        public CFF(int rawFileLength = 0)
        {
            RawFileLength = rawFileLength;
        }

        /// <summary>
        /// Copies glyph 0 to a nonzero index; cmap reserves index 0 for .notdef.
        /// </summary>
        /// <param name="replaceEmptyGlyph">Reuse an empty glyph if the font is full.</param>
        /// <returns>The copy's glyph ID, or 0 if no slot is available.</returns>
        public int DuplicateFirstGlyph(bool replaceEmptyGlyph = false)
        {
            byte[] glyphZero = CharStrings.Get(0);
            int id = CharStrings.Count;
            if (id < 65535)
            {
                CharStrings.Add(glyphZero);
            }
            else
            {
                id = replaceEmptyGlyph ? id - 1 : 0;
                while (id > 0 && ((Seacs != null && Seacs.ContainsKey(id)) || !CffUtil.IsEmptyCharString(CharStrings.Get(id))))
                {
                    id--;
                }
                if (id == 0)
                {
                    PdfLog.Warn("Not enough space in charstrings to duplicate first glyph.");
                    return 0;
                }
                CharStrings.Set(id, glyphZero);
            }
            if (Widths != null) CffUtil.SetAt(Widths, id, CffUtil.GetAt(Widths, 0));
            if (IsCIDFont) CffUtil.SetAt(FdSelect.FdSelect, id, CffUtil.GetAt(FdSelect.FdSelect, 0));
            return id;
        }

        public bool HasGlyphId(int id)
        {
            if (id < 0 || id >= CharStrings.Count) return false;
            byte[] glyph = CharStrings.Get(id);
            return glyph.Length > 0;
        }
    }

    public class CFFHeader
    {
        public int Major, Minor, HdrSize, OffSize;

        public CFFHeader(int major, int minor, int hdrSize, int offSize)
        {
            Major = major;
            Minor = minor;
            HdrSize = hdrSize;
            OffSize = offSize;
        }
    }

    public class CFFStrings
    {
        public List<string> Strings = new List<string>();

        public string Get(int index)
        {
            if (index >= 0 && index <= CffUtil.NumStandardCffStrings - 1) return CffTables.CFFStandardStrings[index];
            int i = index - CffUtil.NumStandardCffStrings;
            if (i >= 0 && i < Strings.Count) return Strings[i];
            return i <= Strings.Count ? null : CffTables.CFFStandardStrings[0];
        }

        public int GetSID(string str)
        {
            int index = Array.IndexOf(CffTables.CFFStandardStrings, str);
            if (index != -1) return index;
            index = Strings.IndexOf(str);
            return index != -1 ? index + CffUtil.NumStandardCffStrings : -1;
        }

        public void Add(string value)
        {
            Strings.Add(value);
        }

        public int Count { get { return Strings.Count; } }
    }

    /// <summary>A CFF INDEX: a list of byte arrays.</summary>
    public class CFFIndex
    {
        public List<byte[]> Objects = new List<byte[]>();
        public int Length;

        public void Add(byte[] data)
        {
            Length += data.Length;
            Objects.Add(data);
        }

        public void Set(int index, byte[] data)
        {
            Length += data.Length - Objects[index].Length;
            Objects[index] = data;
        }

        public byte[] Get(int index)
        {
            return index >= 0 && index < Objects.Count ? Objects[index] : null;
        }

        public int Count { get { return Objects.Count; } }
    }

    /// <summary>One entry of the dictionary layouts: opcode, name, operand type(s) and default value.</summary>
    internal sealed class CffDictEntry
    {
        public int Key;
        public int[] Opcode;
        public string Name;
        /// <summary>A single type name, or several for a fixed operand list.</summary>
        public string[] Types;
        public bool TypeIsList;
        public object Default;
    }

    internal sealed class CffDictTables
    {
        public Dictionary<int, string> KeyToName = new Dictionary<int, string>();
        public Dictionary<string, int> NameToKey = new Dictionary<string, int>();
        public Dictionary<int, CffDictEntry> Entries = new Dictionary<int, CffDictEntry>();
        public List<int> Order = new List<int>();

        public static CffDictTables Create(CffDictEntry[] layout)
        {
            var t = new CffDictTables();
            foreach (CffDictEntry e in layout)
            {
                int key = e.Opcode.Length == 2 ? (e.Opcode[0] << 8) + e.Opcode[1] : e.Opcode[0];
                e.Key = key;
                t.KeyToName[key] = e.Name;
                t.NameToKey[e.Name] = key;
                t.Entries[key] = e;
                t.Order.Add(key);
            }
            return t;
        }
    }

    /// <summary>
    /// A CFF DICT. Values are <c>double</c> for single operands (type num, sid, offset) and <c>double[]</c> otherwise;
    /// a null value is the "placeholder" used for offsets filled in by the compiler.
    /// </summary>
    public abstract class CFFDict
    {
        private readonly CffDictTables _tables;
        internal readonly Dictionary<int, object> ValuesMap = new Dictionary<int, object>();
        public CFFStrings Strings;

        internal CFFDict(CffDictTables tables, CFFStrings strings)
        {
            _tables = tables;
            Strings = strings;
        }

        internal CffDictTables Tables { get { return _tables; } }

        /// <summary>Operands are always an array.</summary>
        public bool SetByKey(int key, double[] value)
        {
            if (!_tables.KeyToName.ContainsKey(key)) return false;
            // ignore empty values
            if (value.Length == 0) return true;
            // Ignore invalid values (fixes bug1068432.pdf and bug1308536.pdf).
            foreach (double val in value)
            {
                if (double.IsNaN(val))
                {
                    PdfLog.Warn("Invalid CFFDict value: \"" + string.Join(",", Array.ConvertAll(value, v => JsNumber.ToString(v))) + "\" for key \"" + key + "\".");
                    return true;
                }
            }
            CffDictEntry entry = _tables.Entries[key];
            // remove the array wrapping these types of values
            if (!entry.TypeIsList && (entry.Types[0] == "num" || entry.Types[0] == "sid" || entry.Types[0] == "offset"))
            {
                ValuesMap[key] = value[0];
            }
            else
            {
                ValuesMap[key] = value;
            }
            return true;
        }

        private int KeyOf(string name)
        {
            int key;
            if (!_tables.NameToKey.TryGetValue(name, out key)) throw new FormatError("Invalid dictionary name \"" + name + "\"");
            return key;
        }

        /// <param name="value">A <c>double</c>, a <c>double[]</c>, an int (converted to double), or null.</param>
        public void SetByName(string name, object value)
        {
            int key = KeyOf(name);
            if (value is int) value = (double)(int)value;
            ValuesMap[key] = value;
        }

        public bool HasName(string name)
        {
            int key;
            return _tables.NameToKey.TryGetValue(name, out key) && ValuesMap.ContainsKey(key);
        }

        /// <summary>The value (or the default when the dict has none): <c>double</c>, <c>double[]</c> or null.</summary>
        public object GetByName(string name)
        {
            int key = KeyOf(name);
            object value;
            if (ValuesMap.TryGetValue(key, out value)) return value;
            return _tables.Entries[key].Default;
        }

        /// <summary>A numeric value, or NaN when the entry is not a number.</summary>
        public double GetNumber(string name)
        {
            object v = GetByName(name);
            return v is double ? (double)v : double.NaN;
        }

        /// <summary>An array value, or null.</summary>
        public double[] GetArray(string name)
        {
            return GetByName(name) as double[];
        }

        public void RemoveByName(string name)
        {
            int key;
            if (_tables.NameToKey.TryGetValue(name, out key)) ValuesMap.Remove(key);
        }
    }

    public class CFFTopDict : CFFDict
    {
        private static readonly CffDictTables TablesInstance = CffDictTables.Create(new CffDictEntry[]
        {
            E(new[] { 12, 30 }, "ROS", new[] { "sid", "sid", "num" }, true, null),
            E(new[] { 12, 20 }, "SyntheticBase", "num", null),
            E(new[] { 0 }, "version", "sid", null),
            E(new[] { 1 }, "Notice", "sid", null),
            E(new[] { 12, 0 }, "Copyright", "sid", null),
            E(new[] { 2 }, "FullName", "sid", null),
            E(new[] { 3 }, "FamilyName", "sid", null),
            E(new[] { 4 }, "Weight", "sid", null),
            E(new[] { 12, 1 }, "isFixedPitch", "num", 0.0),
            E(new[] { 12, 2 }, "ItalicAngle", "num", 0.0),
            E(new[] { 12, 3 }, "UnderlinePosition", "num", -100.0),
            E(new[] { 12, 4 }, "UnderlineThickness", "num", 50.0),
            E(new[] { 12, 5 }, "PaintType", "num", 0.0),
            E(new[] { 12, 6 }, "CharstringType", "num", 2.0),
            E(new[] { 12, 7 }, "FontMatrix", new[] { "num", "num", "num", "num", "num", "num" }, true, new[] { 0.001, 0, 0, 0.001, 0, 0 }),
            E(new[] { 13 }, "UniqueID", "num", null),
            E(new[] { 5 }, "FontBBox", new[] { "num", "num", "num", "num" }, true, new[] { 0.0, 0, 0, 0 }),
            E(new[] { 12, 8 }, "StrokeWidth", "num", 0.0),
            E(new[] { 14 }, "XUID", "array", null),
            E(new[] { 15 }, "charset", "offset", 0.0),
            E(new[] { 16 }, "Encoding", "offset", 0.0),
            E(new[] { 17 }, "CharStrings", "offset", 0.0),
            E(new[] { 18 }, "Private", new[] { "offset", "offset" }, true, null),
            E(new[] { 12, 21 }, "PostScript", "sid", null),
            E(new[] { 12, 22 }, "BaseFontName", "sid", null),
            E(new[] { 12, 23 }, "BaseFontBlend", "delta", null),
            E(new[] { 12, 31 }, "CIDFontVersion", "num", 0.0),
            E(new[] { 12, 32 }, "CIDFontRevision", "num", 0.0),
            E(new[] { 12, 33 }, "CIDFontType", "num", 0.0),
            E(new[] { 12, 34 }, "CIDCount", "num", 8720.0),
            E(new[] { 12, 35 }, "UIDBase", "num", null),
            // CID Fonts on DirectWrite 6.1 only seem to work if FDSelect comes before FDArray.
            E(new[] { 12, 37 }, "FDSelect", "offset", null),
            E(new[] { 12, 36 }, "FDArray", "offset", null),
            E(new[] { 12, 38 }, "FontName", "sid", null),
        });

        /// <summary>Set by the parser (or the Type 1 wrapper): this dict's Private DICT.</summary>
        public CFFPrivateDict PrivateDict;

        public CFFTopDict(CFFStrings strings = null) : base(TablesInstance, strings) { }

        internal static CffDictEntry E(int[] opcode, string name, string type, object def)
        {
            return new CffDictEntry { Opcode = opcode, Name = name, Types = new[] { type }, TypeIsList = false, Default = def };
        }

        internal static CffDictEntry E(int[] opcode, string name, string[] types, bool isList, object def)
        {
            return new CffDictEntry { Opcode = opcode, Name = name, Types = types, TypeIsList = true, Default = def };
        }
    }

    public class CFFPrivateDict : CFFDict
    {
        private static readonly CffDictTables TablesInstance = CffDictTables.Create(new CffDictEntry[]
        {
            CFFTopDict.E(new[] { 6 }, "BlueValues", "delta", null),
            CFFTopDict.E(new[] { 7 }, "OtherBlues", "delta", null),
            CFFTopDict.E(new[] { 8 }, "FamilyBlues", "delta", null),
            CFFTopDict.E(new[] { 9 }, "FamilyOtherBlues", "delta", null),
            CFFTopDict.E(new[] { 12, 9 }, "BlueScale", "num", CffUtil.DefaultBlueScale),
            CFFTopDict.E(new[] { 12, 10 }, "BlueShift", "num", CffUtil.DefaultBlueShift),
            CFFTopDict.E(new[] { 12, 11 }, "BlueFuzz", "num", CffUtil.DefaultBlueFuzz),
            CFFTopDict.E(new[] { 10 }, "StdHW", "num", null),
            CFFTopDict.E(new[] { 11 }, "StdVW", "num", null),
            CFFTopDict.E(new[] { 12, 12 }, "StemSnapH", "delta", null),
            CFFTopDict.E(new[] { 12, 13 }, "StemSnapV", "delta", null),
            CFFTopDict.E(new[] { 12, 14 }, "ForceBold", "num", 0.0),
            CFFTopDict.E(new[] { 12, 17 }, "LanguageGroup", "num", 0.0),
            CFFTopDict.E(new[] { 12, 18 }, "ExpansionFactor", "num", CffUtil.DefaultExpansionFactor),
            CFFTopDict.E(new[] { 12, 19 }, "initialRandomSeed", "num", 0.0),
            CFFTopDict.E(new[] { 20 }, "defaultWidthX", "num", 0.0),
            CFFTopDict.E(new[] { 21 }, "nominalWidthX", "num", 0.0),
            CFFTopDict.E(new[] { 19 }, "Subrs", "offset", null),
        });

        /// <summary>The Subrs INDEX of this Private DICT.</summary>
        public CFFIndex SubrsIndex;

        public CFFPrivateDict(CFFStrings strings = null) : base(TablesInstance, strings) { }
    }

    public static class CFFCharsetPredefinedTypes
    {
        public const int ISO_ADOBE = 0;
        public const int EXPERT = 1;
        public const int EXPERT_SUBSET = 2;
    }

    public class CFFCharset
    {
        public bool Predefined;
        public int Format;

        /// <summary>Glyph names (<c>string</c>) for a name keyed font, CIDs (<c>int</c>) for a CID font; indexed by glyph id.</summary>
        public List<object> Charset;

        public CFFCharset(bool predefined = false, int format = 0, IEnumerable<object> charset = null)
        {
            Predefined = predefined;
            Format = format;
            Charset = charset != null ? new List<object>(charset) : new List<object>();
        }

        /// <summary>The glyph names (null for entries that are not names), indexed by glyph id.</summary>
        public List<string> GetGlyphNames()
        {
            var names = new List<string>(Charset.Count);
            foreach (object o in Charset) names.Add(o as string);
            return names;
        }
    }

    public class CFFEncoding
    {
        public bool Predefined;
        public int Format;

        /// <summary>Character code to glyph id.</summary>
        public Dictionary<int, int> Encoding;

        /// <summary>The raw encoding data (null for a predefined encoding).</summary>
        public byte[] Raw;

        public CFFEncoding(bool predefined, int format, Dictionary<int, int> encoding, byte[] raw)
        {
            Predefined = predefined;
            Format = format;
            Encoding = encoding;
            Raw = raw;
        }
    }

    public class CFFFDSelect : ICffFdSelect
    {
        public int Format;
        public List<int> FdSelect;

        public CFFFDSelect(int format, List<int> fdSelect)
        {
            Format = format;
            FdSelect = fdSelect;
        }

        public int GetFDIndex(int glyphIndex)
        {
            return glyphIndex < 0 || glyphIndex >= FdSelect.Count ? -1 : FdSelect[glyphIndex];
        }
    }

    /// <summary>Keeps track of where an offset is within the data and helps filling in that offset once it's known.</summary>
    internal sealed class CFFOffsetTracker
    {
        private readonly Dictionary<string, int> _offsets = new Dictionary<string, int>();

        public bool IsTracking(string key)
        {
            return _offsets.ContainsKey(key);
        }

        public void Track(string key, int location)
        {
            if (_offsets.ContainsKey(key)) throw new FormatError("Already tracking location of " + key);
            _offsets[key] = location;
        }

        public void Offset(int value)
        {
            var keys = new List<string>(_offsets.Keys);
            foreach (string key in keys) _offsets[key] += value;
        }

        public void SetEntryLocation(string key, int[] values, DataBuilder output)
        {
            int dataOffset;
            if (!_offsets.TryGetValue(key, out dataOffset)) throw new FormatError("Not tracking location of " + key);
            byte[] data = output.Buffer;
            const int size = 5;
            for (int i = 0; i < values.Length; i++)
            {
                int offset0 = i * size + dataOffset;
                // It's easy to screw up offsets so perform this sanity check.
                if (data[offset0] != 0x1d || data[offset0 + 1] != 0 || data[offset0 + 2] != 0 || data[offset0 + 3] != 0 || data[offset0 + 4] != 0)
                {
                    throw new FormatError("writing to an offset that is not empty");
                }
                int value = values[i];
                data[offset0] = 0x1d;
                data[offset0 + 1] = (byte)((value >> 24) & 0xff);
                data[offset0 + 2] = (byte)((value >> 16) & 0xff);
                data[offset0 + 3] = (byte)((value >> 8) & 0xff);
                data[offset0 + 4] = (byte)(value & 0xff);
            }
        }
    }

    /// <summary>A growable output buffer (pdf.js <c>DataBuilder</c>).</summary>
    internal sealed class DataBuilder
    {
        private byte[] _buf;
        private int _pos;

        public DataBuilder(int minLength)
        {
            int len = 1024;
            while (len < minLength) len *= 2;
            _buf = new byte[len];
        }

        /// <summary>The backing buffer; only the first <see cref="Length"/> bytes are data.</summary>
        public byte[] Buffer { get { return _buf; } }

        public int Length { get { return _pos; } }

        public byte[] ToArray()
        {
            var result = new byte[_pos];
            System.Buffer.BlockCopy(_buf, 0, result, 0, _pos);
            return result;
        }

        public void SetArray(byte[] arr)
        {
            int newPos = _pos + arr.Length;
            if (newPos > _buf.Length)
            {
                int len = _buf.Length;
                while (len < newPos) len *= 2;
                Array.Resize(ref _buf, len);
            }
            System.Buffer.BlockCopy(arr, 0, _buf, _pos, arr.Length);
            _pos = newPos;
        }
    }

    internal static class CffUtil
    {
        public const int NumStandardCffStrings = 391;
        public const double DefaultBlueScale = 0.039625;
        public const double DefaultBlueShift = 7;
        public const double DefaultBlueFuzz = 1;
        public const double DefaultExpansionFactor = 0.06;

        /// <summary>A charstring with only an optional width and endchar has no outline.</summary>
        public static bool IsEmptyCharString(byte[] data)
        {
            int b0 = data.Length > 0 ? data[0] : -1;
            int pos = 0;
            if (b0 == 28) pos = 3;
            else if (b0 >= 32 && b0 <= 246) pos = 1;
            else if (b0 >= 247 && b0 <= 254) pos = 2;
            else if (b0 == 255) pos = 5;
            return pos < data.Length && data[pos] == 14;
        }

        public static T GetAt<T>(List<T> list, int index)
        {
            return index >= 0 && index < list.Count ? list[index] : default(T);
        }

        /// <summary>JS array element assignment: grows the list when needed.</summary>
        public static void SetAt<T>(List<T> list, int index, T value)
        {
            while (list.Count <= index) list.Add(default(T));
            list[index] = value;
        }
    }
}
