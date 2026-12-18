// Ported from pdf.js src/core/parser.js (Parser) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Text;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>
    /// Builds PDF objects out of the lexer's tokens. Arrays are <c>List&lt;object&gt;</c>, dictionaries
    /// <see cref="Dict"/>, streams <see cref="BaseStream"/>; see <see cref="Primitives"/> for the value model.
    /// </summary>
    public class Parser
    {
        private const int MaxLengthToCache = 1000;

        private Dictionary<string, BaseStream> _imageCache;
        private int _imageId;

        public Parser(Lexer lexer, IXRef xref, bool allowStreams = false, bool recoveryMode = false)
        {
            Lexer = lexer;
            Xref = xref;
            AllowStreams = allowStreams;
            RecoveryMode = recoveryMode;
            Refill();
        }

        public Lexer Lexer { get; private set; }
        public IXRef Xref { get; private set; }
        public bool AllowStreams { get; private set; }
        public bool RecoveryMode { get; private set; }

        /// <summary>First look-ahead token.</summary>
        public object Buf1 { get; set; }

        /// <summary>Second look-ahead token.</summary>
        public object Buf2 { get; set; }

        public void Refill()
        {
            Buf1 = Lexer.GetObj();
            Buf2 = Lexer.GetObj();
        }

        public void Shift()
        {
            if (Primitives.IsCmd(Buf2, "ID"))
            {
                Buf1 = Buf2;
                Buf2 = null;
            }
            else
            {
                Buf1 = Buf2;
                Buf2 = Lexer.GetObj();
            }
        }

        public bool TryShift()
        {
            try
            {
                Shift();
                return true;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (PdfException)
            {
                // The caller should reset Lexer.Stream.Pos to a known good state and call Shift() twice.
                return false;
            }
        }

        private int _depth;

        public object GetObj(ICipherTransform cipherTransform = null)
        {
            // Arrays and dictionaries nest through this method: bound the recursion (PDFium: kParserMaxRecursionDepth = 64).
            if (_depth >= PdfLimits.MaxNesting) throw new FormatError("Objects are nested too deeply.");
            _depth++;
            try
            {
                return GetObjCore(cipherTransform);
            }
            finally
            {
                _depth--;
            }
        }

        private object GetObjCore(ICipherTransform cipherTransform)
        {
            object buf1 = Buf1;
            Shift();

            var cmd = buf1 as Cmd;
            if (cmd != null)
            {
                switch (cmd.Value)
                {
                    case "BI": // inline image
                        return MakeInlineImage(cipherTransform);
                    case "[": // array
                    {
                        var array = new List<object>();
                        while (!Primitives.IsCmd(Buf1, "]") && Buf1 != Primitives.EOF)
                        {
                            array.Add(GetObj(cipherTransform));
                        }
                        if (Buf1 == Primitives.EOF)
                        {
                            if (RecoveryMode) return array;
                            throw new ParserEOFException("End of file inside array.");
                        }
                        Shift();
                        return array;
                    }
                    case "<<": // dictionary or stream
                    {
                        var dict = new Dict(Xref);
                        while (!Primitives.IsCmd(Buf1, ">>") && Buf1 != Primitives.EOF)
                        {
                            var key = Buf1 as Name;
                            if (key == null)
                            {
                                PdfLog.Information("Malformed dictionary: key must be a name object");
                                Shift();
                                continue;
                            }
                            Shift();
                            if (Buf1 == Primitives.EOF) break;
                            dict.Set(key.Value, GetObj(cipherTransform));
                        }
                        if (Buf1 == Primitives.EOF)
                        {
                            if (RecoveryMode) return dict;
                            throw new ParserEOFException("End of file inside dictionary.");
                        }

                        // Stream objects are not allowed inside content streams or object streams.
                        if (Primitives.IsCmd(Buf2, "stream"))
                        {
                            return AllowStreams ? MakeStream(dict, cipherTransform) : dict;
                        }
                        Shift();
                        return dict;
                    }
                    default: // simple object
                        return buf1;
                }
            }

            if (PdfNumber.IsInteger(buf1))
            {
                // indirect reference or integer
                if (PdfNumber.IsInteger(Buf1) && Primitives.IsCmd(Buf2, "R"))
                {
                    Ref r = Ref.Get(PdfNumber.ToInt(buf1), PdfNumber.ToInt(Buf1));
                    Shift();
                    Shift();
                    return r;
                }
                return buf1;
            }

            var str = buf1 as string;
            if (str != null)
            {
                return cipherTransform != null ? cipherTransform.DecryptString(str) : str;
            }
            return buf1;
        }

        /// <summary>Finds the end of an inline image by searching for /EI\s/; returns the data length.</summary>
        public int FindDefaultInlineStreamEnd(BaseStream stream)
        {
            const int E = 0x45, I = 0x49, SPACE = 0x20, LF = 0xa, CR = 0xd, NUL = 0x0;
            IDictionary<string, KnownCommand> knownCommands = Lexer.KnownCommands;
            int startPos = stream.Pos;
            const int n = 15;
            int state = 0, ch, maybeEIPos = 0;
            while ((ch = stream.GetByte()) != -1)
            {
                if (state == 0)
                {
                    state = ch == E ? 1 : 0;
                }
                else if (state == 1)
                {
                    state = ch == I ? 2 : 0;
                }
                else
                {
                    if (ch == SPACE || ch == LF || ch == CR)
                    {
                        maybeEIPos = stream.Pos;
                        // Check that the next `n` bytes are ASCII... just to be sure.
                        ArraySegment<byte> following = stream.PeekBytesSegment(n);
                        int ii = following.Count;
                        if (ii == 0) break; // end of the stream, nothing to check
                        byte[] fb = following.Array;
                        int fo = following.Offset;
                        for (int i = 0; i < ii; i++)
                        {
                            ch = fb[fo + i];
                            if (ch == NUL && (i + 1 >= ii || fb[fo + i + 1] != NUL))
                            {
                                // A single NUL byte is tolerated (issue8823.pdf); a sequence of them is binary.
                                continue;
                            }
                            if (ch != LF && ch != CR && (ch < SPACE || ch > 0x7f))
                            {
                                // Binary stuff: reset the state.
                                state = 0;
                                break;
                            }
                        }

                        if (state != 2) continue;
                        if (knownCommands == null)
                        {
                            PdfLog.Warn("findDefaultInlineStreamEnd - `lexer.KnownCommands` is undefined.");
                            continue;
                        }
                        // Check that the "EI" sequence isn't part of the image data (issue11124.pdf). Check more than
                        // the following bytes to find operators with several arguments (issue19494.pdf).
                        var tmpLexer = new Lexer(new Stream(stream.PeekBytes(5 * n)), knownCommands);
                        tmpLexer.SuppressHexStringWarnings = true;
                        int numArgs = 0;

                        while (true)
                        {
                            object nextObj = tmpLexer.GetObj();
                            if (nextObj == Primitives.EOF)
                            {
                                state = 0; // no valid command found
                                break;
                            }
                            var nextCmd = nextObj as Cmd;
                            if (nextCmd != null)
                            {
                                KnownCommand knownCommand;
                                if (!knownCommands.TryGetValue(nextCmd.Value, out knownCommand) || knownCommand == null)
                                {
                                    // Not a valid command: the image data itself contains "EI".
                                    state = 0;
                                    break;
                                }
                                else if (knownCommand.VariableArgs
                                    ? numArgs <= knownCommand.NumArgs
                                    : numArgs == knownCommand.NumArgs)
                                {
                                    break; // valid command found
                                }
                                numArgs = 0;
                                continue;
                            }
                            numArgs++;
                        }

                        if (state == 2) break; // finished
                    }
                    else
                    {
                        state = 0;
                    }
                }
            }

            if (ch == -1)
            {
                PdfLog.Warn("findDefaultInlineStreamEnd: Reached the end of the stream without finding a valid EI marker");
                if (maybeEIPos != 0)
                {
                    PdfLog.Warn("... trying to recover by using the last \"EI\" occurrence.");
                    stream.Skip(-(stream.Pos - maybeEIPos)); // reset the stream position
                }
            }

            int endOffset = 4;
            stream.Skip(-endOffset); // just before "EI"
            ch = stream.PeekByte();
            stream.Skip(endOffset); // reset the stream position

            // Don't truncate the image when the data is immediately followed by "EI" (issue10388.pdf).
            if (!CoreUtils.IsWhiteSpace(ch)) endOffset--;
            return stream.Pos - endOffset - startPos;
        }

        /// <summary>Finds the EOI marker 0xFFD9 of an inline DCT image; returns the data length.</summary>
        public int FindDCTDecodeInlineStreamEnd(BaseStream stream)
        {
            int startPos = stream.Pos;
            bool foundEOI = false;
            int b, markerLength;
            while ((b = stream.GetByte()) != -1)
            {
                if (b != 0xff) continue; // not a valid marker
                switch (stream.GetByte())
                {
                    case 0x00: // byte stuffing
                        break;
                    case 0xff: // fill byte: avoid skipping a valid marker
                        stream.Skip(-1);
                        break;
                    case 0xd9: // EOI
                        foundEOI = true;
                        break;
                    case 0xc0: case 0xc1: case 0xc2: case 0xc3: // SOF0-3
                    case 0xc5: case 0xc6: case 0xc7: // SOF5-7
                    case 0xc9: case 0xca: case 0xcb: // SOF9-11
                    case 0xcd: case 0xce: case 0xcf: // SOF13-15
                    case 0xc4: case 0xcc: // DHT, DAC
                    case 0xda: case 0xdb: case 0xdc: case 0xdd: case 0xde: case 0xdf: // SOS, DQT, DNL, DRI, DHP, EXP
                    case 0xe0: case 0xe1: case 0xe2: case 0xe3: case 0xe4: case 0xe5: case 0xe6: case 0xe7:
                    case 0xe8: case 0xe9: case 0xea: case 0xeb: case 0xec: case 0xed: case 0xee: case 0xef: // APPn
                    case 0xfe: // COM
                        // The marker is followed by the segment length (including its own 2 bytes).
                        markerLength = stream.GetUint16();
                        if (markerLength > 2) stream.Skip(markerLength - 2);
                        else stream.Skip(-2); // invalid length: reset the position
                        break;
                }
                if (foundEOI) break;
            }
            return InlineStreamSkipEI(stream, startPos, b, "DCTDecode");
        }

        /// <summary>Finds the EOD marker "~&gt;" of an inline ASCII85 image; returns the data length.</summary>
        public int FindASCII85DecodeInlineStreamEnd(BaseStream stream)
        {
            const int TILDE = 0x7e;
            int startPos = stream.Pos;
            int ch;
            while ((ch = stream.GetByte()) != -1)
            {
                if (ch == TILDE) break;
            }
            return InlineStreamSkipEI(stream, startPos, ch, "ASCII85Decode");
        }

        /// <summary>Finds the EOD marker "&gt;" of an inline ASCIIHex image; returns the data length.</summary>
        public int FindASCIIHexDecodeInlineStreamEnd(BaseStream stream)
        {
            const int GT = 0x3e;
            int startPos = stream.Pos;
            int ch;
            while ((ch = stream.GetByte()) != -1)
            {
                if (ch == GT) break;
            }
            return InlineStreamSkipEI(stream, startPos, ch, "ASCIIHexDecode");
        }

        /// <summary>Skips over the /EI/ for streams where an EOD marker is searched for.</summary>
        public int InlineStreamSkipEI(BaseStream stream, int startPos, int ch, string name)
        {
            int length = stream.Pos - startPos;
            if (ch == -1)
            {
                string type = name == "DCTDecode" ? "EOI" : "EOD";
                PdfLog.Warn("Inline " + name + " image stream: " + type + " marker not found, searching for /EI/ instead.");
                stream.Skip(-length); // reset the stream position
                return FindDefaultInlineStreamEnd(stream);
            }
            const int E = 0x45, I = 0x49;
            int state = 0;
            while ((ch = stream.GetByte()) != -1)
            {
                if (state == 0) state = ch == E ? 1 : 0;
                else if (state == 1) state = ch == I ? 2 : 0;
                else if (state == 2) break;
            }
            return length;
        }

        private static string GetInlineImageCacheKey(byte[] bytes)
        {
            int ii = bytes.Length;
            var sb = new StringBuilder(ii / 2 + 8);
            sb.Append(ii).Append('_');
            int i = 0;
            while (i < ii - 1)
            {
                sb.Append((char)((bytes[i] << 8) | bytes[i + 1]));
                i += 2;
            }
            if (i < ii) sb.Append((char)bytes[i]); // odd number of elements
            return sb.ToString();
        }

        public BaseStream MakeInlineImage(ICipherTransform cipherTransform)
        {
            Lexer lexer = Lexer;
            BaseStream stream = lexer.Stream;

            var dict = new Dict(Xref);
            int dictLength = 0;
            while (!Primitives.IsCmd(Buf1, "ID") && Buf1 != Primitives.EOF)
            {
                var key = Buf1 as Name;
                if (key == null) throw new FormatError("Dictionary key must be a name object");
                Shift();
                if (Buf1 == Primitives.EOF) break;
                dict.Set(key.Value, GetObj(cipherTransform));
            }
            if (lexer.BeginInlineImagePos != -1)
            {
                dictLength = stream.Pos - lexer.BeginInlineImagePos;
            }

            // Name of the first (i.e. the current) image filter.
            object filter = dict.Get("F", "Filter");
            string filterName = null;
            var filterNameObj = filter as Name;
            var filterList = filter as List<object>;
            if (filterNameObj != null)
            {
                filterName = filterNameObj.Value;
            }
            else if (filterList != null && filterList.Count > 0)
            {
                var filterZero = FetchIfRef(filterList[0]) as Name;
                if (filterZero != null) filterName = filterZero.Value;
            }

            // Parse image stream.
            int startPos = stream.Pos;
            int length;
            switch (filterName)
            {
                case "DCT":
                case "DCTDecode":
                    length = FindDCTDecodeInlineStreamEnd(stream);
                    break;
                case "A85":
                case "ASCII85Decode":
                    length = FindASCII85DecodeInlineStreamEnd(stream);
                    break;
                case "AHx":
                case "ASCIIHexDecode":
                    length = FindASCIIHexDecodeInlineStreamEnd(stream);
                    break;
                default:
                    length = FindDefaultInlineStreamEnd(stream);
                    break;
            }

            // Cache all images below the threshold by their content, to prevent possible hash collisions.
            string cacheKey = null;
            if (length < MaxLengthToCache && dictLength > 0)
            {
                int initialStreamPos = stream.Pos;
                // Go to the beginning of the dictionary data and fetch the bytes of the dictionary *and* the image.
                stream.Pos = lexer.BeginInlineImagePos;
                cacheKey = GetInlineImageCacheKey(stream.GetBytes(dictLength + length));
                stream.Pos = initialStreamPos;

                BaseStream cacheEntry;
                if (_imageCache != null && _imageCache.TryGetValue(cacheKey, out cacheEntry))
                {
                    Buf2 = Cmd.Get("EI");
                    Shift();
                    cacheEntry.Reset();
                    return cacheEntry;
                }
            }

            BaseStream imageStream = stream.MakeSubStream(startPos, length, dict);
            if (cipherTransform != null && !HasCryptFilter(filter))
            {
                imageStream = cipherTransform.CreateStream(imageStream, length);
            }

            imageStream = Filter(imageStream, dict, length, cipherTransform);
            imageStream.Dict = dict;
            if (cacheKey != null)
            {
                imageStream.CacheKey = "inline_img_" + (++_imageId);
                if (_imageCache == null) _imageCache = new Dictionary<string, BaseStream>();
                _imageCache[cacheKey] = imageStream;
            }

            Buf2 = Cmd.Get("EI");
            Shift();
            return imageStream;
        }

        /// <summary>Resolves indirect objects when an xref is available.</summary>
        private object FetchIfRef(object obj)
        {
            return Xref != null ? Xref.FetchIfRef(obj) : obj;
        }

        /// <summary>Whether a filter chain contains /Crypt.</summary>
        private bool HasCryptFilter(object filter)
        {
            var list = filter as List<object>;
            if (list != null)
            {
                foreach (object f in list)
                {
                    if (Primitives.IsName(FetchIfRef(f), "Crypt")) return true;
                }
                return false;
            }
            return Primitives.IsName(filter, "Crypt");
        }

        private static readonly byte[] EndSignature = { 0x65, 0x6e, 0x64 }; // "end"

        private static readonly byte[][] PartialSignature =
        {
            new byte[] { 0x73, 0x74, 0x72, 0x65, 0x61, 0x6d }, // "stream"
            new byte[] { 0x73, 0x74, 0x65, 0x61, 0x6d },       // "steam" (issue18122.pdf)
            new byte[] { 0x73, 0x74, 0x72, 0x65, 0x61 },       // "strea" (issue10004.pdf)
        };

        private int FindStreamLength(int startPos)
        {
            BaseStream stream = Lexer.Stream;
            stream.Pos = startPos;

            const int ScanBlockLength = 2048;
            const int signatureLength = 9; // "endstream"
            int endLength = EndSignature.Length;
            int normalLength = signatureLength - endLength;

            while (stream.Pos < stream.End)
            {
                ArraySegment<byte> scan = stream.PeekBytesSegment(ScanBlockLength);
                byte[] scanBytes = scan.Array;
                int so = scan.Offset;
                int limit = so + scan.Count;
                int scanLength = scan.Count - signatureLength;

                if (scanLength <= 0) break;
                int pos = 0;
                while (pos < scanLength)
                {
                    int j = 0;
                    while (j < endLength && scanBytes[so + pos + j] == EndSignature[j]) j++;
                    if (j >= endLength)
                    {
                        // "end" found, find the complete command.
                        bool found = false;
                        foreach (byte[] part in PartialSignature)
                        {
                            int partLen = part.Length;
                            int k = 0;
                            while (k < partLen && so + pos + j + k < limit && scanBytes[so + pos + j + k] == part[k]) k++;
                            if (k >= normalLength)
                            {
                                found = true; // "endstream"
                                break;
                            }
                            if (k >= partLen)
                            {
                                // "endsteam" or "endstea": the byte after the corrupt command must be a space.
                                int idx = so + pos + j + k;
                                int lastByte = idx < limit ? scanBytes[idx] : -1;
                                if (CoreUtils.IsWhiteSpace(lastByte))
                                {
                                    PdfLog.Information("Found \"end" + CoreUtils.BytesToString(part) +
                                                       "\" when searching for endstream command.");
                                    found = true;
                                }
                                break;
                            }
                        }

                        if (found)
                        {
                            stream.Pos += pos;
                            return stream.Pos - startPos;
                        }
                    }
                    pos++;
                }
                stream.Pos += scanLength;
            }
            return -1;
        }

        public BaseStream MakeStream(Dict dict, ICipherTransform cipherTransform)
        {
            Lexer lexer = Lexer;
            BaseStream stream = lexer.Stream;

            // Get the stream's start position.
            lexer.SkipToNextLine();
            int startPos = stream.Pos - 1;

            // Get the length.
            object lengthObj = dict.Get("Length");
            int length;
            if (PdfNumber.IsInteger(lengthObj))
            {
                length = PdfNumber.ToInt(lengthObj);
            }
            else
            {
                PdfLog.Information("Bad length \"" + (lengthObj != null ? lengthObj.ToString() : "") + "\" in stream.");
                length = 0;
            }

            // Skip over the stream data.
            stream.Pos = (int)Math.Min((long)startPos + length, int.MaxValue);
            lexer.NextChar();

            // Shift '>>' and check whether the new object marks the end of the stream.
            if (TryShift() && Primitives.IsCmd(Buf2, "endstream"))
            {
                Shift(); // 'stream'
            }
            else
            {
                // Bad stream length, scanning for endstream command.
                length = FindStreamLength(startPos);
                if (length < 0) throw new FormatError("Missing endstream command.");

                lexer.NextChar();
                Shift();
                Shift();
            }
            Shift(); // 'endstream'

            stream = stream.MakeSubStream(startPos, length, dict);
            object filter = dict.Get("F", "Filter");
            // Streams that explicitly use /Crypt are decrypted in the filter chain, so avoid applying the default cipher up-front.
            if (cipherTransform != null && !HasCryptFilter(filter))
            {
                stream = cipherTransform.CreateStream(stream, length);
            }
            stream = Filter(stream, dict, length, cipherTransform);
            stream.Dict = dict;
            return stream;
        }

        public BaseStream Filter(BaseStream stream, Dict dict, int? length, ICipherTransform cipherTransform = null)
        {
            object filter = dict.Get("F", "Filter");
            object @params = dict.Get("DP", "DecodeParms");

            var filterName = filter as Name;
            if (filterName != null)
            {
                if (@params is List<object>)
                {
                    PdfLog.Warn("/DecodeParms should not be an Array, when /Filter is a Name.");
                }
                return MakeFilter(stream, filterName.Value, length, @params as Dict, cipherTransform);
            }

            int? maybeLength = length;
            var filterArray = filter as List<object>;
            if (filterArray != null)
            {
                var paramsArray = @params as List<object>;
                for (int i = 0, ii = filterArray.Count; i < ii; ++i)
                {
                    var f = FetchIfRef(filterArray[i]) as Name;
                    if (f == null) throw new FormatError("Bad filter name \"" + FetchIfRef(filterArray[i]) + "\"");

                    Dict p = null;
                    if (paramsArray != null && i < paramsArray.Count)
                    {
                        p = FetchIfRef(paramsArray[i]) as Dict;
                    }
                    stream = MakeFilter(stream, f.Value, maybeLength, p, cipherTransform);
                    // After the first stream the length is invalid.
                    maybeLength = null;
                }
            }
            return stream;
        }

        /// <summary>Wraps the stream in one filter, going through <see cref="FilterFactory"/>.</summary>
        public BaseStream MakeFilter(BaseStream stream, string name, int? maybeLength, Dict @params,
            ICipherTransform cipherTransform = null)
        {
            return FilterFactory.Create(stream, name, maybeLength, @params, cipherTransform, Xref);
        }
    }
}
