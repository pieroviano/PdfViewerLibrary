// Ported from pdf.js src/core/xref.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// Left out: the async members (fetchAsync, fetchIfRefAsync, the MissingDataException resume state of
// processXRefTable/processXRefStream, which only exists for progressive loading), getNewPersistentRef,
// getNewTemporaryRef and resetNewTemporaryRef (saving/annotation editing). The CipherTransformFactory comes
// from SecurityHandlers.Standard instead of a dynamic import of crypto.js.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>The document is not a valid PDF and cannot be repaired (pdf.js <c>InvalidPDFException</c>).</summary>
    public class InvalidPdfException : PdfException
    {
        public InvalidPdfException(string message) : base(message) { }
    }

    /// <summary>One cross-reference entry (pdf.js xref entry object).</summary>
    public sealed class XRefEntry
    {
        /// <summary>Byte offset of an uncompressed object; the object stream number of a compressed one.</summary>
        public double Offset { get; set; }

        /// <summary>Generation number of an uncompressed object; the index inside the object stream otherwise.</summary>
        public int Gen { get; set; }

        public bool Free { get; set; }
        public bool Uncompressed { get; set; }
    }

    /// <summary>
    /// The cross-reference table of a document: locates, fetches and caches indirect objects (pdf.js <c>XRef</c>).
    /// </summary>
    public class XRef : IXRef
    {
        private static readonly Regex EndobjRegExp = new Regex(
            @"\b(endobj|\d+[\s\xA0]+\d+[\s\xA0]+obj|xref|trailer[\s\xA0]*<<)\b", RegexOptions.ECMAScript);
        private static readonly Regex StartxrefRegExp = new Regex(
            @"\b(startxref|\d+[\s\xA0]+\d+[\s\xA0]+obj)\b", RegexOptions.ECMAScript);
        private static readonly Regex ObjRegExp = new Regex(
            @"^(\d+)[\s\xA0]+(\d+)[\s\xA0]+obj\b", RegexOptions.ECMAScript);

        private static readonly byte[] TrailerBytes = { 116, 114, 97, 105, 108, 101, 114 };
        private static readonly byte[] StartxrefBytes = { 115, 116, 97, 114, 116, 120, 114, 101, 102 };
        private static readonly byte[] XrefBytes = { 47, 88, 82, 101, 102 };

        private readonly Dictionary<int, object> _cacheMap = new Dictionary<int, object>();
        private readonly Dictionary<int, XRefEntry> _entries = new Dictionary<int, XRefEntry>();
        private readonly RefSet _pendingRefs = new RefSet();
        private readonly HashSet<int> _xrefSectionOffsets = new HashSet<int>();
        private readonly HashSet<int> _xrefStms = new HashSet<int>();
        private readonly List<int> _startXRefQueue = new List<int>();
        private bool _parsedWithRecovery;
        private bool _xrefSectionsComplete = true;
        private bool _generationFallback;
        private Dict _topDict;

        public XRef(BaseStream stream, object pdfManager = null, string password = null)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            Stream = stream;
            PdfManager = pdfManager;
            Password = password;
        }

        public BaseStream Stream { get; private set; }

        /// <summary>Opaque document manager handed to stream decoders; may be null.</summary>
        public object PdfManager { get; private set; }

        /// <summary>The password supplied by the caller, or null.</summary>
        public string Password { get; private set; }

        /// <summary>The selected trailer dictionary, set by <see cref="Parse"/>.</summary>
        public Dict Trailer { get; private set; }

        /// <summary>The catalog dictionary (pdf.js <c>xref.root</c>/<c>getCatalogObj</c>), set by <see cref="Parse"/>.</summary>
        public Dict Root { get; private set; }

        /// <summary>The cipher factory of an encrypted document, or null.</summary>
        public ICipherTransformFactory Encrypt { get; private set; }

        /// <summary>True when the table was rebuilt by scanning the file (<see cref="IndexObjects"/>).</summary>
        public bool ParsedWithRecovery { get { return _parsedWithRecovery; } }

        /// <summary>Highest object number known to the table plus one, or 0 when empty.</summary>
        public int EntryCount
        {
            get
            {
                int max = -1;
                foreach (int k in _entries.Keys) if (k > max) max = k;
                return max + 1;
            }
        }

        /// <summary>The first (topmost) trailer or XRef stream dictionary read, or null after a rebuild (writer accessor).</summary>
        internal Dict TopDict { get { return _topDict; } }

        /// <summary>Snapshot of every entry, free ones included, ordered by object number (writer accessor).</summary>
        internal List<KeyValuePair<int, XRefEntry>> GetAllEntries()
        {
            var list = new List<KeyValuePair<int, XRefEntry>>(_entries);
            list.Sort(delegate(KeyValuePair<int, XRefEntry> a, KeyValuePair<int, XRefEntry> b) { return a.Key.CompareTo(b.Key); });
            return list;
        }

        public void SetStartXRef(int startXRef)
        {
            // Store the starting positions of xref tables as we process them.
            _startXRefQueue.Clear();
            _startXRefQueue.Add(startXRef);
        }

        /// <summary>Test hook (pdf.js <c>xrefSectionOffsetsAdd</c>).</summary>
        internal void XRefSectionOffsetsAdd(int offset) { _xrefSectionOffsets.Add(offset); }

        public void Parse(bool recoveryMode = false)
        {
            _parsedWithRecovery = recoveryMode;
            Dict trailerDict;
            if (!recoveryMode)
            {
                trailerDict = ReadXRef();
            }
            else
            {
                PdfLog.Warn("Indexing all PDF objects");
                trailerDict = IndexObjects();
            }
            trailerDict.AssignXref(this);
            Trailer = trailerDict;

            object encrypt = null;
            try
            {
                encrypt = trailerDict.Get("Encrypt");
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("XRef.parse - Invalid \"Encrypt\" reference: \"" + ex.Message + "\".");
            }
            var encryptDict = encrypt as Dict;
            if (encryptDict != null)
            {
                var ids = trailerDict.Get("ID") as List<object>;
                string fileId = ids != null && ids.Count > 0 ? ids[0] as string ?? "" : "";
                SecurityHandlerFactory handler = SecurityHandlers.Standard;
                if (handler == null)
                {
                    throw new PdfException(
                        "The document is encrypted, and opening encrypted documents needs the security handler, which is not registered.");
                }
                // The 'Encrypt' dictionary itself should not be encrypted, and by setting `SuppressEncryption` we
                // prevent an infinite loop inside of FetchUncompressed if the dictionary contains indirect objects.
                encryptDict.SuppressEncryption = true;
                Encrypt = handler(encryptDict, fileId, Password);
            }

            // Get the root dictionary (catalog) object, and do some basic validation.
            Dict root = null;
            try
            {
                root = trailerDict.Get("Root") as Dict;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("XRef.parse - Invalid \"Root\" reference: \"" + ex.Message + "\".");
            }
            if (root != null)
            {
                try
                {
                    if (root.Get("Pages") is Dict)
                    {
                        Root = root;
                        return;
                    }
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("XRef.parse - Invalid \"Pages\" reference: \"" + ex.Message + "\".");
                }
            }

            if (!recoveryMode)
            {
                throw new XRefParseException("Invalid Root reference.");
            }
            // Even recovery failed, there's nothing more we can do here.
            throw new InvalidPdfException("Invalid Root reference.");
        }

        private Dict ProcessXRefTable(Parser parser)
        {
            object obj = ReadXRefTable(parser);

            // Sanity check
            if (!Primitives.IsCmd(obj, "trailer"))
            {
                throw new FormatError("Invalid XRef table: could not find trailer dictionary");
            }
            // Read trailer dictionary. The pdflib PDF generator can generate a nested trailer dictionary.
            object dictObj = parser.GetObj();
            var stream = dictObj as BaseStream;
            if (stream != null) dictObj = stream.Dict;
            var dict = dictObj as Dict;
            if (dict == null)
            {
                throw new FormatError("Invalid XRef table: could not parse trailer dictionary");
            }
            return dict;
        }

        private object ReadXRefTable(Parser parser)
        {
            // Example of cross-reference table:
            // xref
            // 0 1                    <-- subsection header (first obj #, obj count)
            // 0000000000 65535 f     <-- actual object (offset, generation #, f/n)
            // 23 2                   <-- subsection header ... and so on ...
            // 0000025518 00002 n
            // ...trailer

            // Outer loop is over subsection headers.
            object obj;
            while (true)
            {
                obj = parser.GetObj();
                if (Primitives.IsCmd(obj, "trailer")) break;
                object firstObj = obj;
                object countObj = parser.GetObj();

                if (!PdfNumber.IsInteger(firstObj) || !PdfNumber.IsInteger(countObj))
                {
                    throw new FormatError("Invalid XRef table: wrong types in subsection header");
                }
                long first = (long)PdfNumber.ToDouble(firstObj);
                long count = (long)PdfNumber.ToDouble(countObj);

                // Inner loop is over objects themselves.
                for (long i = 0; i < count; i++)
                {
                    object offset = parser.GetObj();
                    object gen = parser.GetObj();
                    object type = parser.GetObj();
                    var entry = new XRefEntry();
                    var typeCmd = type as Cmd;
                    if (typeCmd != null)
                    {
                        switch (typeCmd.Value)
                        {
                            case "f":
                                entry.Free = true;
                                break;
                            case "n":
                                entry.Uncompressed = true;
                                break;
                        }
                    }

                    // Validate entry obj.
                    if (!PdfNumber.IsInteger(offset) || !PdfNumber.IsInteger(gen) || !(entry.Free || entry.Uncompressed))
                    {
                        throw new FormatError("Invalid entry in XRef subsection: " + first + ", " + count);
                    }
                    entry.Offset = PdfNumber.ToDouble(offset);
                    entry.Gen = PdfNumber.ToInt(gen);

                    // The first xref table entry, i.e. obj 0, should be free. Attempting to adjust an incorrect
                    // first obj # (fixes issue 3248 and 7229).
                    if (i == 0 && entry.Free && first == 1) first = 0;
                    SetEntryIfAbsent(first + i, entry);
                }
            }

            // Sanity check: as per spec, first object must be free.
            XRefEntry first0;
            if (_entries.TryGetValue(0, out first0) && !first0.Free)
            {
                throw new FormatError("Invalid XRef table: unexpected first object");
            }
            return obj;
        }

        private void SetEntryIfAbsent(long index, XRefEntry entry)
        {
            if (index < int.MinValue || index > int.MaxValue) return;
            int key = (int)index;
            if (!_entries.ContainsKey(key)) _entries[key] = entry;
        }

        private Dict ProcessXRefStream(BaseStream stream)
        {
            Dict dict = stream.Dict;
            var byteWidths = dict.Get("W") as List<object>;
            object index = dict.Get("Index");
            // pdf.js: `dict.get("Index") || [0, Size]`; a truthy non-array /Index yields no ranges.
            // Copy: the entry ranges are consumed pairwise and must not alter the dictionary's array.
            List<object> entryRanges = index == null || false.Equals(index) || 0.Equals(index) || 0.0.Equals(index) ||
                                       "".Equals(index)
                ? new List<object> { 0, dict.Get("Size") }
                : index is List<object> ? new List<object>((List<object>)index) : new List<object>();

            ReadXRefStream(stream, byteWidths, entryRanges);
            return dict;
        }

        private void ReadXRefStream(BaseStream stream, List<object> byteWidths, List<object> entryRanges)
        {
            if (byteWidths == null)
            {
                throw new FormatError("Invalid XRef entry fields length: undefined");
            }
            int typeFieldWidth, offsetFieldWidth, generationFieldWidth;
            if (!ValidWidth(byteWidths, 0, out typeFieldWidth) || !ValidWidth(byteWidths, 1, out offsetFieldWidth) ||
                !ValidWidth(byteWidths, 2, out generationFieldWidth))
            {
                throw new FormatError("Invalid XRef entry fields length: " + string.Join(",", byteWidths.ConvertAll(
                    delegate (object o) { return o == null ? "" : o.ToString(); }).ToArray()));
            }
            // Zero-width entries carry no data, so skip the entire stream.
            if (typeFieldWidth + offsetFieldWidth + generationFieldWidth == 0) return;

            int rangeIndex = 0;
            while (entryRanges.Count - rangeIndex > 0)
            {
                object firstObj = entryRanges[rangeIndex];
                object nObj = rangeIndex + 1 < entryRanges.Count ? entryRanges[rangeIndex + 1] : null;
                if (!PdfNumber.IsInteger(firstObj) || !PdfNumber.IsInteger(nObj))
                {
                    throw new FormatError("Invalid XRef range fields: " + firstObj + ", " + nObj);
                }
                long first = (long)PdfNumber.ToDouble(firstObj);
                long n = (long)PdfNumber.ToDouble(nObj);
                for (long i = 0; i < n; ++i)
                {
                    int type = 0, generation = 0;
                    double offset = 0;
                    for (int j = 0; j < typeFieldWidth; ++j)
                    {
                        int typeByte = stream.GetByte();
                        if (typeByte == -1) throw new FormatError("Invalid XRef byteWidths 'type'.");
                        type = (type << 8) | typeByte;
                    }
                    // If type field is absent, its default value is 1.
                    if (typeFieldWidth == 0) type = 1;
                    for (int j = 0; j < offsetFieldWidth; ++j)
                    {
                        int offsetByte = stream.GetByte();
                        if (offsetByte == -1) throw new FormatError("Invalid XRef byteWidths 'offset'.");
                        // Not using bitwise operations, since offsets can exceed 2^31 bytes.
                        offset = offset * 256 + offsetByte;
                    }
                    for (int j = 0; j < generationFieldWidth; ++j)
                    {
                        int generationByte = stream.GetByte();
                        if (generationByte == -1) throw new FormatError("Invalid XRef byteWidths 'generation'.");
                        generation = (generation << 8) | generationByte;
                    }
                    var entry = new XRefEntry { Offset = offset, Gen = generation };
                    switch (type)
                    {
                        case 0:
                            entry.Free = true;
                            break;
                        case 1:
                            entry.Uncompressed = true;
                            break;
                        case 2:
                            break;
                        default:
                            throw new FormatError("Invalid XRef entry type: " + type);
                    }
                    SetEntryIfAbsent(first + i, entry);
                }
                rangeIndex += 2;
            }
        }

        private static bool ValidWidth(List<object> widths, int index, out int width)
        {
            width = 0;
            if (index >= widths.Count) return false;
            object w = widths[index];
            if (!PdfNumber.IsInteger(w) || PdfNumber.ToDouble(w) < 0) return false;
            width = PdfNumber.ToInt(w);
            return true;
        }

        private static int StartOf(BaseStream stream)
        {
            var s = stream as Stream;
            return s != null ? s.Start : 0;
        }

        private static bool IsJsWhiteSpace(char c)
        {
            return c == ' ' || (c >= '\t' && c <= '\r') || c == '\xA0';
        }

        private static int SkipUntil(byte[] data, int offset, int dataLength, byte[] what)
        {
            int length = what.Length;
            int skipped = 0;
            // finding byte sequence
            while (offset < dataLength)
            {
                int i = 0;
                while (i < length && offset + i < dataLength && data[offset + i] == what[i]) ++i;
                if (i >= length) break; // sequence found
                offset++;
                skipped++;
            }
            return skipped;
        }

        private static string ReadToken(byte[] data, int dataLength, int offset)
        {
            const int LF = 0xa, CR = 0xd, LT = 0x3c;
            var token = new StringBuilder();
            int ch = data[offset];
            while (ch != LF && ch != CR && ch != LT)
            {
                if (++offset >= dataLength) break;
                token.Append((char)ch);
                ch = data[offset];
            }
            return token.ToString();
        }

        /// <summary>Rebuilds the table by scanning the whole file for objects, trailers and XRef streams.</summary>
        public Dict IndexObjects()
        {
            const int TAB = 0x9, LF = 0xa, CR = 0xd, SPACE = 0x20, PERCENT = 0x25;

            // Clear out any existing entries, since they may be bogus.
            _entries.Clear();
            _cacheMap.Clear();

            BaseStream stream = Stream;
            stream.Pos = 0;
            ArraySegment<byte> seg = stream.GetBytesSegment();
            byte[] buffer = seg.Array;
            int length = seg.Count;
            if (seg.Count == 0 || buffer == null)
            {
                buffer = new byte[0];
                length = 0;
            }
            else if (seg.Offset != 0)
            {
                buffer = BaseStream.ToArray(seg);
            }
            string bufferStr = CoreUtils.BytesToString(buffer, 0, length);
            int streamStart = StartOf(stream);
            int position = streamStart;
            var trailers = new List<int>();
            var xrefStms = new List<int>();
            while (position < length)
            {
                int ch = buffer[position];
                if (ch == TAB || ch == LF || ch == CR || ch == SPACE)
                {
                    ++position;
                    continue;
                }
                if (ch == PERCENT)
                {
                    // %-comment
                    do
                    {
                        ++position;
                        if (position >= length) break;
                        ch = buffer[position];
                    } while (ch != LF && ch != CR);
                    continue;
                }
                string token = ReadToken(buffer, length, position);
                Match m;
                if (token.StartsWith("xref", StringComparison.Ordinal) && (token.Length == 4 || IsJsWhiteSpace(token[4])))
                {
                    position += SkipUntil(buffer, position, length, TrailerBytes);
                    trailers.Add(position);
                    position += SkipUntil(buffer, position, length, StartxrefBytes);
                }
                else if ((m = ObjRegExp.Match(token)).Success)
                {
                    int num = ToInt32(m.Groups[1].Value), gen = ToInt32(m.Groups[2].Value);

                    int startPos = position + token.Length;
                    int contentLength;
                    bool updateEntries = false;
                    XRefEntry existing;
                    if (!_entries.TryGetValue(num, out existing))
                    {
                        updateEntries = true;
                    }
                    else if (existing.Gen == gen)
                    {
                        // Before overwriting an existing entry, ensure that the new one won't cause *immediate*
                        // errors when it's accessed (fixes issue13783.pdf).
                        try
                        {
                            var parser = new Parser(new Lexer(stream.MakeSubStream(startPos)), null);
                            parser.GetObj();
                            updateEntries = true;
                        }
                        catch (ParserEOFException ex)
                        {
                            PdfLog.Warn("indexObjects -- checking object (" + token + "): \"" + ex.Message + "\".");
                        }
                        catch (Exception)
                        {
                            // The error may come from the Parser being initialized without an XRef (we don't have
                            // a usable one yet).
                            updateEntries = true;
                        }
                    }
                    if (updateEntries)
                    {
                        _entries[num] = new XRefEntry
                        {
                            Offset = position - streamStart,
                            Gen = gen,
                            Free = false,
                            Uncompressed = true,
                        };
                    }

                    // Find the next "obj" string, rather than "endobj", to ensure that we won't skip over a new
                    // 'obj' operator in corrupt files where 'endobj' operators are missing.
                    Match match = startPos <= bufferStr.Length ? EndobjRegExp.Match(bufferStr, startPos) : Match.Empty;
                    if (match.Success)
                    {
                        int endPos = match.Index + match.Length + 1;
                        contentLength = endPos - position;
                        string found = match.Groups[1].Value;
                        if (found != "endobj")
                        {
                            PdfLog.Warn("indexObjects: Found \"" + found + "\" inside of another \"obj\", " +
                                        "caused by missing \"endobj\" -- trying to recover.");
                            contentLength -= found.Length + 1;
                        }
                    }
                    else
                    {
                        contentLength = length - position;
                    }
                    int contentEnd = Math.Min(position + contentLength, length);

                    // checking XRef stream suspect (it shall have '/XRef' and next char is not a letter)
                    int xrefTagOffset = SkipUntil(buffer, position, contentEnd, XrefBytes);
                    if (xrefTagOffset < contentLength && position + xrefTagOffset + 5 < contentEnd &&
                        buffer[position + xrefTagOffset + 5] < 64)
                    {
                        xrefStms.Add(position - streamStart);
                        _xrefStms.Add(position - streamStart); // Avoid recursion
                    }

                    position += contentLength;
                }
                else if (token.StartsWith("trailer", StringComparison.Ordinal) &&
                         (token.Length == 7 || IsJsWhiteSpace(token[7])))
                {
                    trailers.Add(position);

                    int startPos = position + token.Length;
                    int contentLength;
                    // Attempt to handle (some) corrupt documents, where no 'startxref' operators are present.
                    Match match = startPos <= bufferStr.Length ? StartxrefRegExp.Match(bufferStr, startPos) : Match.Empty;
                    if (match.Success)
                    {
                        int endPos = match.Index + match.Length + 1;
                        contentLength = endPos - position;
                        string found = match.Groups[1].Value;
                        if (found != "startxref")
                        {
                            PdfLog.Warn("indexObjects: Found \"" + found + "\" after \"trailer\", " +
                                        "caused by missing \"startxref\" -- trying to recover.");
                            contentLength -= found.Length + 1;
                        }
                    }
                    else
                    {
                        contentLength = length - position;
                    }
                    position += contentLength;
                }
                else
                {
                    position += token.Length + 1;
                }
            }
            // reading XRef streams
            foreach (int xrefStm in xrefStms)
            {
                _startXRefQueue.Add(xrefStm);
                ReadXRef(true);
            }

            var trailerDicts = new List<Dict>();
            // Pre-parsing the trailers to check if the document is possibly encrypted.
            bool isEncrypted = false;
            foreach (int trailer in trailers)
            {
                stream.Pos = trailer;
                var parser = new Parser(new Lexer(stream), this, true, true);
                object obj = parser.GetObj();
                if (!Primitives.IsCmd(obj, "trailer")) continue;
                // read the trailer dictionary
                var dict = parser.GetObj() as Dict;
                if (dict == null) continue;
                trailerDicts.Add(dict);
                if (dict.Has("Encrypt")) isEncrypted = true;
            }

            // finding main trailer
            Dict trailerDict = null;
            Exception trailerError = null;
            int total = trailerDicts.Count * 2 + 1;
            for (int step = 0; step < total; step++)
            {
                if (step == trailerDicts.Count)
                {
                    // "genFallback"
                    if (trailerError == null) break; // No need to fallback if there were no validation errors.
                    _generationFallback = true;
                    continue;
                }
                Dict dict = trailerDicts[step < trailerDicts.Count ? step : step - trailerDicts.Count - 1];

                // Do some basic validation of the trailer/root dictionary candidate.
                bool validPagesDict = false;
                try
                {
                    var rootDict = dict.Get("Root") as Dict;
                    if (rootDict == null) continue;
                    var pagesDict = rootDict.Get("Pages") as Dict;
                    if (pagesDict == null) continue;
                    if (PdfNumber.IsInteger(pagesDict.Get("Count"))) validPagesDict = true;
                    // The top-level /Pages dictionary isn't obviously corrupt.
                }
                catch (Exception ex)
                {
                    trailerError = ex;
                    continue;
                }
                // taking the first one with 'ID'
                if (validPagesDict && (!isEncrypted || dict.Has("Encrypt")) && dict.Has("ID")) return dict;
                // The current dictionary is a candidate, but continue searching.
                trailerDict = dict;
            }
            // No trailer with 'ID', taking last one (if exists).
            if (trailerDict != null) return trailerDict;
            // No trailer dictionary found, taking the "top"-dictionary (if exists).
            if (_topDict != null) return _topDict;

            // When no trailer dictionary candidate exists, try picking the first dictionary that contains a /Root
            // entry (fixes issue18986.pdf).
            if (trailerDicts.Count == 0)
            {
                var nums = new List<int>(_entries.Keys);
                nums.Sort();
                foreach (int num in nums)
                {
                    XRefEntry entry;
                    if (!_entries.TryGetValue(num, out entry)) continue;
                    Ref r = Ref.Get(num, entry.Gen);
                    object obj;
                    try
                    {
                        obj = Fetch(r);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    var objStream = obj as BaseStream;
                    if (objStream != null) obj = objStream.Dict;
                    var objDict = obj as Dict;
                    if (objDict != null && objDict.Has("Root")) return objDict;
                }
            }

            // nothing helps
            throw new InvalidPdfException("Invalid PDF structure.");
        }

        // JS `str | 0`: wraps modulo 2^32.
        private static int ToInt32(string digits)
        {
            uint acc = 0;
            foreach (char c in digits) acc = unchecked(acc * 10 + (uint)(c - '0'));
            return unchecked((int)acc);
        }

        /// <summary>
        /// Reads the xref sections starting at the queued offsets (following /Prev and /XRefStm) and returns the
        /// first, i.e. top, trailer dictionary.
        /// </summary>
        public Dict ReadXRef(bool recoveryMode = false)
        {
            BaseStream stream = Stream;
            int streamStart = StartOf(stream);
            // Keep track of already parsed XRef tables, to prevent an infinite loop when parsing corrupt PDF files
            // where e.g. the /Prev entries create a circular dependency between tables.
            var startXRefParsedCache = new HashSet<int>();

            while (_startXRefQueue.Count > 0)
            {
                try
                {
                    int startXRef = _startXRefQueue[0];

                    if (startXRefParsedCache.Contains(startXRef))
                    {
                        PdfLog.Warn("readXRef - skipping XRef table since it was already parsed.");
                        _startXRefQueue.RemoveAt(0);
                        continue;
                    }
                    startXRefParsedCache.Add(startXRef);

                    stream.Pos = (int)Math.Min((long)startXRef + streamStart, int.MaxValue);

                    var parser = new Parser(new Lexer(stream), this, true);
                    object obj = parser.GetObj();
                    Dict dict;

                    // Get dictionary
                    if (Primitives.IsCmd(obj, "xref"))
                    {
                        // Parse end-of-file XRef
                        dict = ProcessXRefTable(parser);
                        if (_topDict == null) _topDict = dict;

                        // Recursively get other XRefs 'XRefStm', if any
                        obj = dict.Get("XRefStm");
                        if (PdfNumber.IsInteger(obj))
                        {
                            int xrefStm = PdfNumber.ToInt(obj);
                            // ignore previously loaded xref streams (possible infinite recursion)
                            if (_xrefStms.Add(xrefStm)) _startXRefQueue.Add(xrefStm);
                        }
                    }
                    else if (PdfNumber.IsInteger(obj))
                    {
                        // Parse in-stream XRef
                        BaseStream xrefStream;
                        if (!PdfNumber.IsInteger(parser.GetObj()) || !Primitives.IsCmd(parser.GetObj(), "obj") ||
                            (xrefStream = parser.GetObj() as BaseStream) == null)
                        {
                            throw new FormatError("Invalid XRef stream");
                        }
                        dict = ProcessXRefStream(xrefStream);
                        if (_topDict == null) _topDict = dict;
                        if (dict == null) throw new FormatError("Failed to read XRef stream");
                    }
                    else
                    {
                        throw new FormatError("Invalid XRef stream header");
                    }

                    _xrefSectionOffsets.Add(startXRef);

                    // Recursively get previous dictionary, if any
                    obj = dict.Get("Prev");
                    if (PdfNumber.IsInteger(obj))
                    {
                        _startXRefQueue.Add(PdfNumber.ToInt(obj));
                    }
                    else if (obj is Ref)
                    {
                        // The spec says Prev must not be a reference, i.e. "/Prev NNN"; fallback for "/Prev NNN 0 R".
                        _startXRefQueue.Add(((Ref)obj).Num);
                    }
                }
                catch (Exception e)
                {
                    _xrefSectionsComplete = false;
                    PdfLog.Information("(while reading XRef): " + e);
                }
                _startXRefQueue.RemoveAt(0);
            }

            if (_topDict != null) return _topDict;
            if (recoveryMode) return null;
            throw new XRefParseException("Invalid XRef structure.");
        }

        /// <summary>
        /// Number of xref sections (excluding XRef streams of hybrid files) at or after <paramref name="offset"/>,
        /// or null when the table was rebuilt or is incomplete.
        /// </summary>
        public int? CountUpdatesAfter(int offset)
        {
            if (_parsedWithRecovery || !_xrefSectionsComplete) return null;
            int relativeOffset = offset - StartOf(Stream);
            int count = 0;
            foreach (int sectionOffset in _xrefSectionOffsets)
            {
                if (sectionOffset >= relativeOffset && !_xrefStms.Contains(sectionOffset)) count++;
            }
            return count;
        }

        /// <summary>The entry of an in-use object, or null when absent, free or at offset 0.</summary>
        public XRefEntry GetEntry(int i)
        {
            XRefEntry entry;
            return _entries.TryGetValue(i, out entry) && !entry.Free && entry.Offset != 0 ? entry : null;
        }

        public object FetchIfRef(object o)
        {
            return FetchIfRef(o, false);
        }

        public object FetchIfRef(object o, bool suppressEncryption)
        {
            var r = o as Ref;
            return r != null ? Fetch(r, suppressEncryption) : o;
        }

        public object Fetch(Ref r, bool suppressEncryption = false)
        {
            if (r == null) throw new ArgumentException("ref object is not a reference");
            int num = r.Num;

            // The XRef cache is populated with objects which are obtained through Parser.GetObj.
            object cacheEntry;
            if (_cacheMap.TryGetValue(num, out cacheEntry))
            {
                // In documents with Object Streams, it's possible that cached Dicts have not been assigned an
                // objId yet (see e.g. issue3115r.pdf).
                var cachedDict = cacheEntry as Dict;
                if (cachedDict != null && cachedDict.ObjId == null) cachedDict.ObjId = r.ToString();
                return cacheEntry;
            }
            XRefEntry xrefEntry = GetEntry(num);

            // The referenced entry can be free.
            if (xrefEntry == null) return null;

            // Prevent circular references, in corrupt PDF documents, from hanging.
            if (_pendingRefs.Has(r))
            {
                _pendingRefs.Remove(r);
                PdfLog.Warn("Ignoring circular reference: " + r + ".");
                return Primitives.CircularRef;
            }
            _pendingRefs.Put(r);

            object result;
            try
            {
                result = xrefEntry.Uncompressed
                    ? FetchUncompressed(r, xrefEntry, suppressEncryption)
                    : FetchCompressed(r, xrefEntry, suppressEncryption);
            }
            finally
            {
                _pendingRefs.Remove(r);
            }
            var resultDict = result as Dict;
            if (resultDict != null)
            {
                resultDict.ObjId = r.ToString();
            }
            else
            {
                var resultStream = result as BaseStream;
                if (resultStream != null && resultStream.Dict != null) resultStream.Dict.ObjId = r.ToString();
            }
            return result;
        }

        private object FetchUncompressed(Ref r, XRefEntry xrefEntry, bool suppressEncryption)
        {
            int gen = r.Gen;
            int num = r.Num;
            if (xrefEntry.Gen != gen)
            {
                string msg = "Inconsistent generation in XRef: " + r;
                // Try falling back to a *previous* generation (fixes issue15577.pdf).
                if (_generationFallback && xrefEntry.Gen < gen)
                {
                    PdfLog.Warn(msg);
                    return FetchUncompressed(Ref.Get(num, xrefEntry.Gen), xrefEntry, suppressEncryption);
                }
                throw new XRefEntryException(msg);
            }
            if (xrefEntry.Offset < 0) throw new XRefEntryException("Bad (uncompressed) XRef entry: " + r);
            double start = xrefEntry.Offset + StartOf(Stream);
            BaseStream stream = Stream.MakeSubStream(start >= int.MaxValue ? int.MaxValue : (int)start);
            var parser = new Parser(new Lexer(stream), this, true);
            object obj1 = parser.GetObj();
            object obj2 = parser.GetObj();
            object obj3 = parser.GetObj();

            if (!IsInt(obj1, num) || !IsInt(obj2, gen) || !(obj3 is Cmd))
            {
                throw new XRefEntryException("Bad (uncompressed) XRef entry: " + r);
            }
            var cmd = (Cmd)obj3;
            if (cmd.Value != "obj")
            {
                // some bad PDFs use "obj1234" and really mean 1234
                if (cmd.Value.StartsWith("obj", StringComparison.Ordinal))
                {
                    int parsed;
                    if (TryParseIntPrefix(cmd.Value.Substring(3), out parsed)) return parsed;
                }
                throw new XRefEntryException("Bad (uncompressed) XRef entry: " + r);
            }
            object result = Encrypt != null && !suppressEncryption
                ? parser.GetObj(Encrypt.CreateCipherTransform(num, gen))
                : parser.GetObj();
            if (!(result is BaseStream)) _cacheMap[num] = result;
            return result;
        }

        private static bool IsInt(object o, int value)
        {
            return PdfNumber.IsNumber(o) && PdfNumber.ToDouble(o) == value;
        }

        // JS parseInt(s, 10) restricted to what "obj1234" needs; false for NaN.
        private static bool TryParseIntPrefix(string s, out int value)
        {
            value = 0;
            int i = 0;
            while (i < s.Length && IsJsWhiteSpace(s[i])) i++;
            bool neg = false;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
            {
                neg = s[i] == '-';
                i++;
            }
            int digits = 0;
            double acc = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9')
            {
                acc = acc * 10 + (s[i] - '0');
                i++;
                digits++;
            }
            if (digits == 0) return false;
            if (neg) acc = -acc;
            value = PdfNumber.ToInt(acc);
            return true;
        }

        private object FetchCompressed(Ref r, XRefEntry xrefEntry, bool suppressEncryption)
        {
            double tableOffsetD = xrefEntry.Offset;
            int tableOffset = PdfNumber.ToInt(tableOffsetD);
            var stream = Fetch(Ref.Get(tableOffset, 0)) as BaseStream;
            if (stream == null) throw new FormatError("bad ObjStm stream");
            object firstObj = stream.Dict.Get("First");
            object nObj = stream.Dict.Get("N");
            if (!PdfNumber.IsInteger(firstObj) || !PdfNumber.IsInteger(nObj))
            {
                throw new FormatError("invalid first and n parameters for ObjStm stream");
            }
            int first = PdfNumber.ToInt(firstObj);
            int n = PdfNumber.ToInt(nObj);
            if (n < 0) throw new FormatError("invalid first and n parameters for ObjStm stream");
            var parser = new Parser(new Lexer(stream), this, true);
            var nums = new List<int>();
            var offsets = new List<int>();
            // read the object numbers to populate cache
            for (int i = 0; i < n; ++i)
            {
                object num = parser.GetObj();
                if (!PdfNumber.IsInteger(num))
                {
                    throw new FormatError("invalid object number in the ObjStm stream: " + num);
                }
                object offset = parser.GetObj();
                if (!PdfNumber.IsInteger(offset))
                {
                    throw new FormatError("invalid object offset in the ObjStm stream: " + offset);
                }
                int numValue = PdfNumber.ToInt(num);
                nums.Add(numValue);

                // The entry in the xref table is the object number followed by the index. So if index (gen number)
                // is not the same as the index (i), we fix it (fixes bug 1978317).
                XRefEntry entry = GetEntry(numValue);
                if (entry != null && entry.Offset == tableOffsetD && entry.Gen != i) entry.Gen = i;

                offsets.Add(PdfNumber.ToInt(offset));
            }

            long start = StartOf(stream) + (long)first;
            var entries = new List<object>();
            // read stream objects for cache
            for (int i = 0; i < n; ++i)
            {
                int length = -1;
                if (i < n - 1)
                {
                    length = offsets[i + 1] - offsets[i];
                    if (length < 0) throw new FormatError("Invalid offset in the ObjStm stream.");
                }
                long subStart = start + offsets[i];
                parser = new Parser(
                    new Lexer(stream.MakeSubStream((int)Math.Min(subStart, int.MaxValue), length, stream.Dict)), this, true);

                object obj = parser.GetObj();
                entries.Add(obj);
                if (obj is BaseStream) continue;
                int num = nums[i];
                XRefEntry entry;
                if (_entries.TryGetValue(num, out entry) && entry.Offset == tableOffsetD && entry.Gen == i)
                {
                    _cacheMap[num] = obj;
                }
            }
            int index = xrefEntry.Gen;
            if (index < 0 || index >= entries.Count)
            {
                throw new XRefEntryException("Bad (compressed) XRef entry: " + r);
            }
            return entries[index];
        }
    }
}
