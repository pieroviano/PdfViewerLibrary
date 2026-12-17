// Ported from pdf.js src/core/cff_parser.js (CFFCompiler) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Takes a CFF and converts it to the binary representation.</summary>
    public class CFFCompiler
    {
        private static readonly Regex EncodeFloatRegExp = new Regex(@"\.(\d*?)(?:9{5,20}|0{5,20})\d{0,2}(?:e(.+)|$)", RegexOptions.CultureInvariant);

        private readonly CFF _cff;

        public CFFCompiler(CFF cff = null)
        {
            _cff = cff;
        }

        private sealed class CompiledTopDicts
        {
            public List<CFFOffsetTracker> Trackers;
            public byte[] Output;
        }

        public byte[] Compile()
        {
            CFF cff = _cff;
            var output = new DataBuilder(cff.RawFileLength);

            // Compile the five entries that must be in order.
            output.SetArray(CompileHeader(cff.Header));
            output.SetArray(CompileNameIndex(cff.Names));

            if (cff.IsCIDFont)
            {
                // The spec is unclear on how font matrices should relate to each other when there is one in the main top
                // dict and the sub top dicts. Windows handles this differently than linux and osx so we have to normalize
                // to work on all.
                // Rules based off of some mailing list discussions:
                // - If main font has a matrix and subfont doesn't, use the main matrix.
                // - If no main font matrix and there is a subfont matrix, use the subfont matrix.
                // - If both have matrices, concat together.
                // - If neither have matrices, use default.
                // To make this work on all platforms we move the top matrix into each sub top dict and concat if necessary.
                if (cff.TopDict.HasName("FontMatrix"))
                {
                    double[] baseMatrix = cff.TopDict.GetArray("FontMatrix");
                    cff.TopDict.RemoveByName("FontMatrix");
                    foreach (CFFTopDict subDict in cff.FdArray)
                    {
                        double[] matrix = (double[])baseMatrix.Clone();
                        if (subDict.HasName("FontMatrix")) matrix = TransformMatrix(matrix, subDict.GetArray("FontMatrix"));
                        subDict.SetByName("FontMatrix", matrix);
                    }
                }
            }

            double[] xuid = cff.TopDict.GetArray("XUID");
            if (xuid != null && xuid.Length > 16)
            {
                // Length of XUID array must not be greater than 16 (issue #12399).
                cff.TopDict.RemoveByName("XUID");
            }

            cff.TopDict.SetByName("charset", 0.0);
            CompiledTopDicts compiled = CompileTopDicts(new List<CFFTopDict> { cff.TopDict }, output.Length, cff.IsCIDFont);
            output.SetArray(compiled.Output);
            CFFOffsetTracker topDictTracker = compiled.Trackers[0];

            output.SetArray(CompileStringIndex(cff.Strings.Strings));

            output.SetArray(CompileIndex(cff.GlobalSubrIndex));

            // Now start on the other entries that have no specific order.
            if (cff.Encoding != null && cff.TopDict.HasName("Encoding"))
            {
                if (cff.Encoding.Predefined)
                {
                    topDictTracker.SetEntryLocation("Encoding", new[] { cff.Encoding.Format }, output);
                }
                else
                {
                    byte[] encoding = CompileEncoding(cff.Encoding);
                    topDictTracker.SetEntryLocation("Encoding", new[] { output.Length }, output);
                    output.SetArray(encoding);
                }
            }
            byte[] charset = CompileCharset(cff.Charset, cff.CharStrings.Count, cff.Strings, cff.IsCIDFont);
            topDictTracker.SetEntryLocation("charset", new[] { output.Length }, output);
            output.SetArray(charset);

            byte[] charStrings = CompileCharStrings(cff.CharStrings);
            topDictTracker.SetEntryLocation("CharStrings", new[] { output.Length }, output);
            output.SetArray(charStrings);

            if (cff.IsCIDFont)
            {
                // For some reason FDSelect must be in front of FDArray on windows. OSX and linux don't seem to care.
                topDictTracker.SetEntryLocation("FDSelect", new[] { output.Length }, output);
                byte[] fdSelect = CompileFDSelect(cff.FdSelect);
                output.SetArray(fdSelect);
                // It is unclear if the sub font dictionary can have CID related dictionary keys, but the sanitizer
                // doesn't like them so remove them.
                compiled = CompileTopDicts(cff.FdArray, output.Length, true);
                topDictTracker.SetEntryLocation("FDArray", new[] { output.Length }, output);
                output.SetArray(compiled.Output);
                List<CFFOffsetTracker> fontDictTrackers = compiled.Trackers;

                CompilePrivateDicts(cff.FdArray, fontDictTrackers, output);
            }

            CompilePrivateDicts(new List<CFFTopDict> { cff.TopDict }, new List<CFFOffsetTracker> { topDictTracker }, output);

            // If the font data ends with INDEX whose object data is zero-length, the sanitizer will bail out. Add a
            // dummy byte to avoid that.
            output.SetArray(new byte[] { 0 });

            return output.ToArray();
        }

        /// <summary>pdf.js <c>Util.transform</c>.</summary>
        private static double[] TransformMatrix(double[] m1, double[] m2)
        {
            return new[]
            {
                m1[0] * m2[0] + m1[2] * m2[1],
                m1[1] * m2[0] + m1[3] * m2[1],
                m1[0] * m2[2] + m1[2] * m2[3],
                m1[1] * m2[2] + m1[3] * m2[3],
                m1[0] * m2[4] + m1[2] * m2[5] + m1[4],
                m1[1] * m2[4] + m1[3] * m2[5] + m1[5],
            };
        }

        public byte[] EncodeNumber(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value == Math.Floor(value) ? EncodeInteger(value) : EncodeFloat(value);
        }

        public byte[] EncodeFloat(double num)
        {
            string value = JsNumber.ToString(num);

            // Rounding inaccurate doubles.
            Match m = EncodeFloatRegExp.Match(value);
            if (m.Success)
            {
                double exp = m.Groups[2].Success ? JsNumber.ParseFloat(m.Groups[2].Value) : 0;
                double epsilon = JsNumber.ParseFloat("1e" + JsNumber.ToString(exp + m.Groups[1].Length));
                value = JsNumber.ToString(JsNumber.Round(num * epsilon) / epsilon);
            }

            var nibbles = new System.Text.StringBuilder();
            for (int i = 0, ii = value.Length; i < ii; ++i)
            {
                char a = value[i];
                if (a == 'e')
                {
                    ++i;
                    nibbles.Append(i < ii && value[i] == '-' ? 'c' : 'b');
                }
                else if (a == '.')
                {
                    nibbles.Append('a');
                }
                else if (a == '-')
                {
                    nibbles.Append('e');
                }
                else
                {
                    nibbles.Append(a);
                }
            }
            nibbles.Append((nibbles.Length & 1) != 0 ? "f" : "ff");
            var output = new List<byte>();
            output.Add(30);
            string n = nibbles.ToString();
            for (int i = 0; i < n.Length; i += 2)
            {
                int b;
                // JS parseInt semantics: a non-hex pair (from Infinity/NaN) yields 0.
                if (!int.TryParse(n.Substring(i, 2), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out b)) b = 0;
                output.Add((byte)b);
            }
            return output.ToArray();
        }

        public byte[] EncodeInteger(double dvalue)
        {
            int value = JsNumber.ToInt32(dvalue);
            if (dvalue >= -107 && dvalue <= 107) return new[] { (byte)(value + 139) };
            if (dvalue >= 108 && dvalue <= 1131)
            {
                value -= 108;
                return new[] { (byte)((value >> 8) + 247), (byte)(value & 0xff) };
            }
            if (dvalue >= -1131 && dvalue <= -108)
            {
                value = -value - 108;
                return new[] { (byte)((value >> 8) + 251), (byte)(value & 0xff) };
            }
            if (dvalue >= -32768 && dvalue <= 32767)
            {
                return new byte[] { 0x1c, (byte)((value >> 8) & 0xff), (byte)(value & 0xff) };
            }
            return new byte[] { 0x1d, (byte)((value >> 24) & 0xff), (byte)((value >> 16) & 0xff), (byte)((value >> 8) & 0xff), (byte)(value & 0xff) };
        }

        public byte[] CompileHeader(CFFHeader header)
        {
            // `header.hdrSize` can be any value but we only write 4 values so header size is 4 (prevents OTS from
            // rejecting the font).
            return new[] { (byte)header.Major, (byte)header.Minor, (byte)4, (byte)header.OffSize };
        }

        public byte[] CompileNameIndex(IList<string> names)
        {
            var nameIndex = new CFFIndex();
            foreach (string name in names)
            {
                // OTS doesn't allow names to be over 127 characters.
                int length = Math.Min(name.Length, 127);
                var sanitized = new char[length];
                for (int j = 0; j < length; j++)
                {
                    // OTS requires chars to be between a range and not certain other chars.
                    char ch = name[j];
                    if (ch < '!' || ch > '~' || ch == '[' || ch == ']' || ch == '(' || ch == ')' || ch == '{' || ch == '}' ||
                        ch == '<' || ch == '>' || ch == '/' || ch == '%')
                    {
                        ch = '_';
                    }
                    sanitized[j] = ch;
                }
                string sanitizedName = new string(sanitized);

                if (sanitizedName == "") sanitizedName = "Bad_Font_Name";
                nameIndex.Add(CoreUtils.StringToBytes(sanitizedName));
            }
            return CompileIndex(nameIndex);
        }

        private CompiledTopDicts CompileTopDicts(IList<CFFTopDict> dicts, int length, bool removeCidKeys)
        {
            var fontDictTrackers = new List<CFFOffsetTracker>();
            var fdArrayIndex = new CFFIndex();
            foreach (CFFTopDict fontDict in dicts)
            {
                if (removeCidKeys)
                {
                    fontDict.RemoveByName("CIDFontVersion");
                    fontDict.RemoveByName("CIDFontRevision");
                    fontDict.RemoveByName("CIDFontType");
                    fontDict.RemoveByName("CIDCount");
                    fontDict.RemoveByName("UIDBase");
                }
                var fontDictTracker = new CFFOffsetTracker();
                byte[] fontDictData = CompileDict(fontDict, fontDictTracker);
                fontDictTrackers.Add(fontDictTracker);
                fdArrayIndex.Add(fontDictData);
                fontDictTracker.Offset(length);
            }
            return new CompiledTopDicts { Trackers = fontDictTrackers, Output = CompileIndex(fdArrayIndex, fontDictTrackers) };
        }

        private void CompilePrivateDicts(IList<CFFTopDict> dicts, IList<CFFOffsetTracker> trackers, DataBuilder output)
        {
            var locations = new Dictionary<CFFPrivateDict, int[]>();
            var subrs = new Dictionary<CFFIndex, List<KeyValuePair<CFFOffsetTracker, int>>>();
            var subrsOrder = new List<CFFIndex>();
            for (int i = 0, ii = dicts.Count; i < ii; ++i)
            {
                CFFTopDict fontDict = dicts[i];
                CFFPrivateDict privateDict = fontDict.PrivateDict;
                if (privateDict == null || !fontDict.HasName("Private")) throw new FormatError("There must be a private dictionary.");
                int[] location;
                if (locations.TryGetValue(privateDict, out location))
                {
                    trackers[i].SetEntryLocation("Private", location, output);
                    continue;
                }
                var privateDictTracker = new CFFOffsetTracker();
                byte[] privateDictData = CompileDict(privateDict, privateDictTracker);

                int outputLength = output.Length;
                privateDictTracker.Offset(outputLength);
                if (privateDictData.Length == 0)
                {
                    // The private dictionary was empty, set the output length to zero to ensure the offset length isn't
                    // out of bounds in the eyes of the sanitizer.
                    outputLength = 0;
                }

                location = new[] { privateDictData.Length, outputLength };
                locations[privateDict] = location;
                trackers[i].SetEntryLocation("Private", location, output);
                output.SetArray(privateDictData);

                if (privateDict.SubrsIndex != null && privateDict.HasName("Subrs"))
                {
                    List<KeyValuePair<CFFOffsetTracker, int>> users;
                    if (!subrs.TryGetValue(privateDict.SubrsIndex, out users))
                    {
                        users = new List<KeyValuePair<CFFOffsetTracker, int>>();
                        subrs[privateDict.SubrsIndex] = users;
                        subrsOrder.Add(privateDict.SubrsIndex);
                    }
                    users.Add(new KeyValuePair<CFFOffsetTracker, int>(privateDictTracker, outputLength));
                }
            }
            // Write Subrs last to keep relative offsets positive.
            foreach (CFFIndex subrsIndex in subrsOrder)
            {
                int subrsStart = output.Length;
                foreach (KeyValuePair<CFFOffsetTracker, int> user in subrs[subrsIndex])
                {
                    user.Key.SetEntryLocation("Subrs", new[] { subrsStart - user.Value }, output);
                }
                output.SetArray(CompileIndex(subrsIndex));
            }
        }

        internal byte[] CompileDict(CFFDict dict, CFFOffsetTracker offsetTracker)
        {
            var output = new List<byte>();
            // The dictionary keys must be in a certain order.
            foreach (int key in dict.Tables.Order)
            {
                object stored;
                if (!dict.ValuesMap.TryGetValue(key, out stored)) continue;
                CffDictEntry entry = dict.Tables.Entries[key];
                string[] types = entry.Types;
                object[] values;
                var asArray = stored as double[];
                if (asArray != null)
                {
                    values = new object[asArray.Length];
                    for (int i = 0; i < asArray.Length; i++) values[i] = asArray[i];
                }
                else
                {
                    values = new object[] { stored };
                }

                // Remove any empty dict values.
                if (values.Length == 0) continue;

                for (int j = 0, jj = types.Length; j < jj; ++j)
                {
                    string type = types[j];
                    object value = j < values.Length ? values[j] : null;
                    switch (type)
                    {
                        case "num":
                        case "sid":
                            output.AddRange(EncodeNumber(RequireNumber(value)));
                            break;
                        case "offset":
                            // For offsets we just insert a 32bit integer so we don't have to deal with figuring out the
                            // length of the offset when it gets replaced later on by the compiler.
                            string name = entry.Name;
                            // Some offsets have the offset and the length, so just record the position of the first one.
                            if (!offsetTracker.IsTracking(name)) offsetTracker.Track(name, output.Count);
                            output.AddRange(new byte[] { 0x1d, 0, 0, 0, 0 });
                            break;
                        case "array":
                        case "delta":
                            output.AddRange(EncodeNumber(RequireNumber(value)));
                            for (int k = 1, kk = values.Length; k < kk; ++k) output.AddRange(EncodeNumber(RequireNumber(values[k])));
                            break;
                        default:
                            throw new FormatError("Unknown data type of " + type);
                    }
                }
                foreach (int op in entry.Opcode) output.Add((byte)op);
            }
            return output.ToArray();
        }

        private static double RequireNumber(object value)
        {
            if (value is double) return (double)value;
            throw new FormatError("Invalid CFF dictionary operand.");
        }

        public byte[] CompileStringIndex(IList<string> strings)
        {
            var stringIndex = new CFFIndex();
            foreach (string s in strings) stringIndex.Add(CoreUtils.StringToBytes(s));
            return CompileIndex(stringIndex);
        }

        public byte[] CompileCharStrings(CFFIndex charStrings)
        {
            var charStringsIndex = new CFFIndex();
            for (int i = 0; i < charStrings.Count; i++)
            {
                byte[] glyph = charStrings.Get(i);
                // If the CharString outline is empty, replace it with .notdef to prevent OTS from rejecting the font
                // (fixes bug1252420.pdf).
                if (glyph.Length == 0)
                {
                    charStringsIndex.Add(new byte[] { 0x8b, 0x0e });
                    continue;
                }
                charStringsIndex.Add(glyph);
            }
            return CompileIndex(charStringsIndex);
        }

        public byte[] CompileCharset(CFFCharset charset, int numGlyphs, CFFStrings strings, bool isCIDFont)
        {
            // Freetype requires the number of charset strings be correct and MacOS requires a valid mapping for printing.
            byte[] output;
            int numGlyphsLessNotDef = numGlyphs - 1;
            if (isCIDFont)
            {
                // In a CID font, the charset is a mapping of CIDs not SIDs so just create an identity mapping.
                // nLeft: Glyphs left in range (excluding first) (see the CFF specs).
                // The first CID must be 1 in order to avoid a print issue on mac (see https://bugzilla.mozilla.org/1961423).
                int nLeft = numGlyphsLessNotDef - 1;
                output = new byte[]
                {
                    2, // format
                    0, // first CID upper byte
                    1, // first CID lower byte
                    (byte)((nLeft >> 8) & 0xff),
                    (byte)(nLeft & 0xff),
                };
            }
            else
            {
                int length = 1 + numGlyphsLessNotDef * 2;
                if (length < 0) throw new FormatError("Invalid glyph count.");
                output = new byte[length];
                // format 0, skip redundant `out[0] = 0;` assignment.
                int charsetIndex = 0;
                int numCharsets = charset.Charset.Count;
                bool warned = false;
                for (int i = 1; i < output.Length; i += 2)
                {
                    int sid = 0;
                    if (charsetIndex < numCharsets)
                    {
                        string name = charset.Charset[charsetIndex++] as string;
                        sid = strings.GetSID(name);
                        if (sid == -1)
                        {
                            sid = 0;
                            if (!warned)
                            {
                                warned = true;
                                PdfLog.Warn("Couldn't find " + name + " in CFF strings");
                            }
                        }
                    }
                    output[i] = (byte)((sid >> 8) & 0xff);
                    output[i + 1] = (byte)(sid & 0xff);
                }
            }
            return output;
        }

        public byte[] CompileEncoding(CFFEncoding encoding)
        {
            return encoding.Raw;
        }

        public byte[] CompileFDSelect(CFFFDSelect fdSelect)
        {
            int format = fdSelect.Format;
            switch (format)
            {
                case 0:
                {
                    var output = new byte[1 + fdSelect.FdSelect.Count];
                    output[0] = (byte)format;
                    for (int k = 0; k < fdSelect.FdSelect.Count; k++) output[1 + k] = (byte)fdSelect.FdSelect[k];
                    return output;
                }
                case 3:
                {
                    const int start = 0;
                    int lastFD = fdSelect.FdSelect[0];
                    var ranges = new List<byte>
                    {
                        (byte)format,
                        0, // nRanges place holder
                        0, // nRanges place holder
                        (byte)((start >> 8) & 0xff),
                        (byte)(start & 0xff),
                        (byte)lastFD,
                    };
                    int i;
                    for (i = 1; i < fdSelect.FdSelect.Count; i++)
                    {
                        int currentFD = fdSelect.FdSelect[i];
                        if (currentFD != lastFD)
                        {
                            ranges.Add((byte)((i >> 8) & 0xff));
                            ranges.Add((byte)(i & 0xff));
                            ranges.Add((byte)currentFD);
                            lastFD = currentFD;
                        }
                    }
                    // 3 bytes are pushed for every range and there are 3 header bytes.
                    int numRanges = (ranges.Count - 3) / 3;
                    ranges[1] = (byte)((numRanges >> 8) & 0xff);
                    ranges[2] = (byte)(numRanges & 0xff);
                    // sentinel
                    ranges.Add((byte)((i >> 8) & 0xff));
                    ranges.Add((byte)(i & 0xff));
                    return ranges.ToArray();
                }
                default:
                    throw new FormatError("Unsupported FDSelect format " + format);
            }
        }

        public byte[] CompileIndex(CFFIndex index)
        {
            return CompileIndex(index, null);
        }

        internal byte[] CompileIndex(CFFIndex index, IList<CFFOffsetTracker> trackers)
        {
            List<byte[]> objects = index.Objects;
            // First 2 bytes contains the number of objects contained into this index
            int count = objects.Count;

            // If there is no object, just create an index.
            if (count == 0) return new byte[2];

            int lastOffset = 1;
            int i;
            for (i = 0; i < count; ++i) lastOffset += objects[i].Length;

            int offsetSize;
            if (lastOffset < 0x100) offsetSize = 1;
            else if (lastOffset < 0x10000) offsetSize = 2;
            else if (lastOffset < 0x1000000) offsetSize = 3;
            else offsetSize = 4;

            var data = new byte[2 + offsetSize * (count + 1) + lastOffset];
            int pos = 0;

            data[pos++] = (byte)((count >> 8) & 0xff);
            data[pos++] = (byte)(count & 0xff);

            // Next byte contains the offset size use to reference object in the file
            data[pos++] = (byte)offsetSize;

            // Add another offset after this one because we need a new offset
            int relativeOffset = 1;
            for (i = 0; i < count + 1; i++)
            {
                if (offsetSize == 1)
                {
                    data[pos++] = (byte)(relativeOffset & 0xff);
                }
                else if (offsetSize == 2)
                {
                    data[pos++] = (byte)((relativeOffset >> 8) & 0xff);
                    data[pos++] = (byte)(relativeOffset & 0xff);
                }
                else if (offsetSize == 3)
                {
                    data[pos++] = (byte)((relativeOffset >> 16) & 0xff);
                    data[pos++] = (byte)((relativeOffset >> 8) & 0xff);
                    data[pos++] = (byte)(relativeOffset & 0xff);
                }
                else
                {
                    data[pos++] = (byte)((relativeOffset >> 24) & 0xff);
                    data[pos++] = (byte)((relativeOffset >> 16) & 0xff);
                    data[pos++] = (byte)((relativeOffset >> 8) & 0xff);
                    data[pos++] = (byte)(relativeOffset & 0xff);
                }

                if (i < count) relativeOffset += objects[i].Length;
            }

            for (i = 0; i < count; i++)
            {
                // Notify the tracker where the object will be offset in the data.
                if (trackers != null && i < trackers.Count && trackers[i] != null) trackers[i].Offset(pos);

                Buffer.BlockCopy(objects[i], 0, data, pos, objects[i].Length);
                pos += objects[i].Length;
            }
            return data;
        }
    }
}
