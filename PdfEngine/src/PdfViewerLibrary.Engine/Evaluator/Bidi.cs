// Ported from pdf.js src/core/bidi.js (bidi, resolveLevels, reorderByLevel, reorderBidiRuns, getBidiRunContext,
// getRunBidiType, getLogicalDirection, getSpaceBidiDir, isRtlGlyph, isLtrMarkBase, getMirroredChar) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine. The class and mirroring data is in BidiTables.cs.
//
// Left out: getVisualPositions and the returnPositions option (only used by the text selection intersector), the
// string input of bidi() (text extraction only passes glyphs), and getJoiningForms/ArabicJoiningRanges (only used to
// generate the text layer fonts).
// Note: the Unicode properties of .NET (general categories) are those of the running framework, which can be older than
// the Unicode 17 data of pdf.js on .NET Framework.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal static partial class BidiTables
    {
        private static byte[] _bmpClasses;
        private static List<int[]> _astralRanges;
        private static Dictionary<string, string> _mirrored;
        private static readonly object Sync = new object();

        private static void Init()
        {
            lock (Sync)
            {
                if (_bmpClasses != null)
                {
                    return;
                }
                var bmp = new byte[0x10000];
                var astral = new List<int[]>();
                for (int i = 1; i < ClassNames.Length; i++)
                {
                    int[] ranges = ClassRanges[i];
                    for (int j = 0; j < ranges.Length; j += 2)
                    {
                        int start = ranges[j], end = ranges[j + 1];
                        if (start <= 0xffff)
                        {
                            for (int k = start; k <= Math.Min(end, 0xffff); k++)
                            {
                                bmp[k] = (byte)i;
                            }
                        }
                        if (end > 0xffff)
                        {
                            astral.Add(new[] { Math.Max(start, 0x10000), end, i });
                        }
                    }
                }
                astral.Sort((x, y) => x[0].CompareTo(y[0]));
                _astralRanges = astral;
                var mirrored = new Dictionary<string, string>();
                for (int i = 0; i < MirroringPairs.Length; i += 2)
                {
                    string a = BidiUtil.FromCodePoint(MirroringPairs[i]), b = BidiUtil.FromCodePoint(MirroringPairs[i + 1]);
                    mirrored[a] = b;
                    mirrored[b] = a;
                }
                _mirrored = mirrored;
                _bmpClasses = bmp;
            }
        }

        public static string GetBidiClass(int cp)
        {
            if (_bmpClasses == null)
            {
                Init();
            }
            if (cp <= 0xffff)
            {
                return ClassNames[_bmpClasses[cp]];
            }
            int lo = 0, hi = _astralRanges.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                int[] r = _astralRanges[mid];
                if (cp < r[0])
                {
                    hi = mid - 1;
                }
                else if (cp > r[1])
                {
                    lo = mid + 1;
                }
                else
                {
                    return ClassNames[r[2]];
                }
            }
            return "L";
        }

        /// <summary>pdf.js getMirroredChar: the mirrored counterpart of a character, or null.</summary>
        public static string GetMirroredChar(string ch)
        {
            if (_mirrored == null)
            {
                Init();
            }
            string result;
            return _mirrored.TryGetValue(ch, out result) ? result : null;
        }

        public static bool HasMirroredChar(string ch)
        {
            return GetMirroredChar(ch) != null;
        }
    }

    internal sealed class BidiContext
    {
        public string FirstStrong;
        public string LastStrong;
        public bool HasRTL;
    }

    internal sealed class MixedTypes
    {
        public List<string> Types;
        public BidiContext BidiContext;
    }

    internal sealed class BidiResult
    {
        public string Str;
        public string Dir;
        public MixedTypes Mixed;
    }

    internal static class BidiUtil
    {
        public static string FromCodePoint(int cp)
        {
            return cp > 0xffff ? char.ConvertFromUtf32(cp) : ((char)cp).ToString();
        }

        /// <summary>JS codePointAt(index).</summary>
        public static int CodePointAt(string s, int i)
        {
            char c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                return char.ConvertToUtf32(c, s[i + 1]);
            }
            return c;
        }

        public static List<int> CodePoints(string s)
        {
            var result = new List<int>(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                int cp = CodePointAt(s, i);
                if (cp > 0xffff)
                {
                    i++;
                }
                result.Add(cp);
            }
            return result;
        }

        public static UnicodeCategory Category(int cp)
        {
            if (cp >= 0xd800 && cp <= 0xdfff)
            {
                return UnicodeCategory.Surrogate;
            }
            return CharUnicodeInfo.GetUnicodeCategory(FromCodePoint(cp), 0);
        }

        public static bool IsLetter(UnicodeCategory c)
        {
            return c == UnicodeCategory.UppercaseLetter || c == UnicodeCategory.LowercaseLetter ||
                   c == UnicodeCategory.TitlecaseLetter || c == UnicodeCategory.ModifierLetter ||
                   c == UnicodeCategory.OtherLetter;
        }

        public static bool IsMark(UnicodeCategory c)
        {
            return c == UnicodeCategory.NonSpacingMark || c == UnicodeCategory.SpacingCombiningMark ||
                   c == UnicodeCategory.EnclosingMark;
        }

        private static bool IsStrongRtlType(string type)
        {
            return type == "R" || type == "AL";
        }

        private static bool IsRtlClass(string charType)
        {
            return IsStrongRtlType(charType) || charType == "AN";
        }

        public static string GetCodePointClass(int cp)
        {
            return BidiTables.GetBidiClass(cp);
        }

        private static bool IsLtrOrNumber(string type)
        {
            return type == "L" || type == "EN" || type == "AN";
        }

        public static bool IsLtrMarkBase(int codePoint)
        {
            return IsLtrOrNumber(GetCodePointClass(codePoint));
        }

        public static bool IsStrongBidiType(string type)
        {
            return type == "L" || type == "R";
        }

        /// <summary>pdf.js isRtlGlyph.</summary>
        public static bool IsRtlGlyph(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            int first = CodePointAt(text, 0);
            if (first < 0x80 || !IsStrongRtlType(GetCodePointClass(first)))
            {
                return false;
            }
            List<int> cps = CodePoints(text);
            // /^\p{L}[\p{L}\p{M}]*$/u
            if (!IsLetter(Category(cps[0])))
            {
                return false;
            }
            for (int i = 1; i < cps.Count; i++)
            {
                UnicodeCategory c = Category(cps[i]);
                if (!IsLetter(c) && !IsMark(c))
                {
                    return false;
                }
            }
            for (int i = 1; i < cps.Count; i++)
            {
                string type = GetCodePointClass(cps[i]);
                if (!IsStrongRtlType(type) && !IsMark(Category(cps[i])))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsOdd(int i)
        {
            return (i & 1) != 0;
        }

        private static bool IsEven(int i)
        {
            return (i & 1) == 0;
        }

        private static int FindUnequal(IList<int> arr, int start, int value, int end)
        {
            for (int j = start; j < end; ++j)
            {
                if (arr[j] != value)
                {
                    return j;
                }
            }
            return end;
        }

        private static int FindUnequal(IList<string> arr, int start, string value)
        {
            int end = arr.Count;
            for (int j = start; j < end; ++j)
            {
                if (arr[j] != value)
                {
                    return j;
                }
            }
            return end;
        }

        private static bool MirrorCharacters(List<string> chars, IList<int> levels, int start, int end)
        {
            bool changed = false;
            for (int i = start; i < end; ++i)
            {
                if (!IsOdd(levels[i]))
                {
                    continue;
                }
                string mirrored = BidiTables.GetMirroredChar(chars[i]);
                if (mirrored != null)
                {
                    chars[i] = mirrored;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// pdf.js bidi() for glyphs in visual order. Each glyph's text is kept intact if all its characters resolve to
        /// the same bidi level. <paramref name="startLevel"/> is the paragraph level, or -1 to infer it.
        /// </summary>
        public static BidiResult Bidi(IList<TextRunGlyph> glyphs, int startLevel, bool vertical,
            Action<TextRunGlyph, string> onMirror = null, bool returnMixedTypes = false, bool rtlOverride = false)
        {
            var glyphTexts = new List<string>(glyphs.Count);
            var sb = new StringBuilder();
            foreach (TextRunGlyph g in glyphs)
            {
                glyphTexts.Add(g.Unicode);
                sb.Append(g.Unicode);
            }
            string str = sb.ToString();
            int strLength = str.Length;
            // ASCII can only be reordered with an explicit RTL base or override.
            if (vertical || strLength == 0 || (startLevel != 1 && !rtlOverride && IsAscii(str)))
            {
                return new BidiResult { Str = str, Dir = vertical ? "ttb" : "ltr" };
            }

            var chars = new List<string>(strLength);
            var charTypes = new List<string>(strLength);
            int numBidi = 0;
            int numChars = strLength;
            for (int i = 0; i < strLength; ++i)
            {
                int charCode = CodePointAt(str, i);
                string charType = rtlOverride ? "R" : BidiTables.GetBidiClass(charCode);
                if (IsRtlClass(charType))
                {
                    numBidi++;
                }
                charTypes.Add(charType);
                if (charCode > 0xffff)
                {
                    // Keep the surrogate pair together, the empty slot preserves indices.
                    chars.Add(str.Substring(i, 2));
                    chars.Add(string.Empty);
                    charTypes.Add(charType);
                    i++;
                    numChars--;
                }
                else
                {
                    chars.Add(str[i].ToString());
                }
            }

            // An RTL paragraph still mirrors and reverses neutral text.
            if (numBidi == 0 && startLevel != 1)
            {
                return new BidiResult { Str = str, Dir = "ltr" };
            }

            MixedTypes mixed = returnMixedTypes && numBidi > 0 && !rtlOverride ? GetMixedGlyphTypes(charTypes, glyphTexts) : null;
            bool contextual = mixed != null && mixed.BidiContext.HasRTL;
            if (startLevel == -1)
            {
                // In visual text, RTL letters can set the direction even when most characters are neutral.
                if (contextual)
                {
                    startLevel = GetLineBaseLevel(mixed.BidiContext);
                }
                else
                {
                    bool noL = !charTypes.Contains("L");
                    startLevel = numChars <= 4 || (double)numBidi / numChars >= 0.3 ||
                                 (noL && charTypes.Exists(IsStrongRtlType))
                        ? 1
                        : 0;
                }
            }
            List<int> levels = ResolveLevels(charTypes, startLevel, contextual);
            int pos = 0;
            foreach (TextRunGlyph glyph in glyphs)
            {
                string unicode = glyph.Unicode;
                int end = pos + unicode.Length;
                if (unicode.Length > 1 && FindUnequal(levels, pos + 1, levels[pos], end) == end)
                {
                    // Store the whole glyph in one slot. Empty strings in the remaining slots preserve the indices used
                    // by the character levels.
                    chars[pos] = unicode;
                    for (int k = pos + 1; k < end; k++)
                    {
                        chars[k] = string.Empty;
                    }
                }
                // Undo L4 for the glyphs whose Unicode is the shape's character.
                if (glyph.IsUnicodeVisual && MirrorCharacters(chars, levels, pos, end) && onMirror != null)
                {
                    onMirror(glyph, string.Concat(chars.GetRange(pos, end - pos).ToArray()));
                }
                pos = end;
            }

            ReorderByLevel(chars, levels);
            var result = new BidiResult { Str = string.Concat(chars.ToArray()), Dir = startLevel == 0 ? "ltr" : "rtl" };
            if (mixed != null)
            {
                result.Mixed = mixed;
            }
            return result;
        }

        private static bool IsAscii(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] >= 0x80)
                {
                    return false;
                }
            }
            return true;
        }

        // A visual run can contain both directions, including a number beside RTL text. Keep the classes in visual order
        // for the line-level resolution.
        private static MixedTypes GetMixedGlyphTypes(List<string> charTypes, List<string> glyphTexts)
        {
            if (!charTypes.Exists(IsStrongRtlType) || !charTypes.Exists(IsLtrOrNumber))
            {
                return null;
            }
            int pos = 0;
            var types = new List<string>();
            foreach (string text in glyphTexts)
            {
                string type = charTypes[pos];
                pos += text.Length;
                types.Add(type == "AL" ? "R" : type);
            }
            string firstStrong = null, lastStrong = null;
            bool hasRtl = false;
            foreach (string t in types)
            {
                if (IsStrongBidiType(t))
                {
                    if (firstStrong == null)
                    {
                        firstStrong = t;
                    }
                    lastStrong = t;
                }
                if (t == "R")
                {
                    hasRtl = true;
                }
            }
            return new MixedTypes
            {
                Types = types,
                BidiContext = new BidiContext { FirstStrong = firstStrong, LastStrong = lastStrong, HasRTL = hasRtl },
            };
        }

        public static List<int> ResolveLevels(List<string> types, int startLevel, bool keepEuropeanNumbers = false)
        {
            int strLength = types.Count;
            var levels = new List<int>(strLength);
            for (int k = 0; k < strLength; k++)
            {
                levels.Add(startLevel);
            }
            int i;

            // X1-X10: skip most of this, since we are NOT doing the embeddings.
            string e = IsOdd(startLevel) ? "R" : "L";
            string sor = e;
            string eor = sor;

            // W1. Examine each non-spacing mark (NSM) in the level run, and change the type of the NSM to the type of
            // the previous character. If the NSM is at the start of the level run, it will get the type of sor.
            string lastType = sor;
            for (i = 0; i < strLength; ++i)
            {
                if (types[i] == "NSM")
                {
                    types[i] = lastType;
                }
                else
                {
                    lastType = types[i];
                }
            }

            // W2 and W3. Fold AL into R, retaining the last strong type for W2. Text extraction keeps European numbers
            // consistent across font boundaries.
            lastType = sor;
            string t;
            for (i = 0; i < strLength; ++i)
            {
                t = types[i];
                if (t == "AL")
                {
                    lastType = keepEuropeanNumbers ? "R" : "AL";
                    types[i] = "R";
                }
                else if (t == "R" || t == "L")
                {
                    lastType = t;
                }
                else if (t == "EN" && lastType == "AL")
                {
                    types[i] = "AN";
                }
            }

            // W4. A single European separator between two European numbers changes to a European number. A single
            // common separator between two numbers of the same type changes to that type.
            for (i = 1; i < strLength - 1; ++i)
            {
                if (types[i] == "ES" && types[i - 1] == "EN" && types[i + 1] == "EN")
                {
                    types[i] = "EN";
                }
                if (types[i] == "CS" && (types[i - 1] == "EN" || types[i - 1] == "AN") && types[i + 1] == types[i - 1])
                {
                    types[i] = types[i - 1];
                }
            }

            // W5. A sequence of European terminators adjacent to European numbers changes to all European numbers.
            for (i = 0; i < strLength; ++i)
            {
                if (types[i] == "EN")
                {
                    for (int j = i - 1; j >= 0; --j)
                    {
                        if (types[j] != "ET")
                        {
                            break;
                        }
                        types[j] = "EN";
                    }
                    for (int j = i + 1; j < strLength; ++j)
                    {
                        if (types[j] != "ET")
                        {
                            break;
                        }
                        types[j] = "EN";
                    }
                }
            }

            // W6. Otherwise, separators and terminators change to Other Neutral.
            for (i = 0; i < strLength; ++i)
            {
                t = types[i];
                if (t == "WS" || t == "ES" || t == "ET" || t == "CS")
                {
                    types[i] = "ON";
                }
            }

            // W7. Search backwards from each instance of a European number until the first strong type (R, L, or sor)
            // is found. If an L is found, then change the type of the European number to L.
            lastType = sor;
            for (i = 0; i < strLength; ++i)
            {
                t = types[i];
                if (t == "EN")
                {
                    types[i] = lastType == "L" ? "L" : "EN";
                }
                else if (t == "R" || t == "L")
                {
                    lastType = t;
                }
            }

            // N1. A sequence of neutrals takes the direction of the surrounding strong text if the text on both sides
            // has the same direction. European and Arabic numbers are treated as though they were R.
            for (i = 0; i < strLength; ++i)
            {
                if (types[i] == "ON")
                {
                    int end = FindUnequal(types, i + 1, "ON");

                    string before = sor;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        string tt = types[j];
                        if (tt == "L")
                        {
                            before = "L";
                            break;
                        }
                        if (tt == "R" || tt == "EN" || tt == "AN")
                        {
                            before = "R";
                            break;
                        }
                    }

                    string after = eor;
                    for (int j = end; j < strLength; j++)
                    {
                        string tt = types[j];
                        if (tt == "L")
                        {
                            after = "L";
                            break;
                        }
                        if (tt == "R" || tt == "EN" || tt == "AN")
                        {
                            after = "R";
                            break;
                        }
                    }

                    if (before == after)
                    {
                        for (int k = i; k < end; k++)
                        {
                            types[k] = before;
                        }
                    }
                    i = end - 1;
                }
            }

            // N2. Any remaining neutrals take the embedding direction.
            for (i = 0; i < strLength; ++i)
            {
                if (types[i] == "ON")
                {
                    types[i] = e;
                }
            }

            // I1/I2. Resolve the implicit levels.
            for (i = 0; i < strLength; ++i)
            {
                t = types[i];
                if (IsEven(levels[i]))
                {
                    if (t == "R")
                    {
                        levels[i] += 1;
                    }
                    else if (t == "AN" || t == "EN")
                    {
                        levels[i] += 2;
                    }
                }
                else if (t == "L" || t == "AN" || t == "EN")
                {
                    levels[i] += 1;
                }
            }

            return levels;
        }

        public static void ReverseRange<T>(IList<T> arr, int start, int end)
        {
            for (int i = start, j = end - 1; i < j; ++i, --j)
            {
                T temp = arr[i];
                arr[i] = arr[j];
                arr[j] = temp;
            }
        }

        // L2. Reverse contiguous sequences at successively lower embedding levels. Each input is a single line.
        public static void ReorderByLevel<T>(IList<T> values, IList<int> levels)
        {
            int highestLevel = -1;
            int lowestOddLevel = int.MaxValue;
            for (int i = 0, ii = levels.Count; i < ii; ++i)
            {
                int level = levels[i];
                highestLevel = Math.Max(highestLevel, level);
                if (IsOdd(level) && level < lowestOddLevel)
                {
                    lowestOddLevel = level;
                }
            }

            for (int level = highestLevel; level >= lowestOddLevel; --level)
            {
                int start = -1;
                for (int i = 0, ii = levels.Count; i <= ii; ++i)
                {
                    if (i == ii || levels[i] < level)
                    {
                        if (start >= 0)
                        {
                            ReverseRange(values, start, i);
                            start = -1;
                        }
                    }
                    else if (start < 0)
                    {
                        start = i;
                    }
                }
            }
        }

        /// <summary>The direction of a text in logical order, from its first strong character.</summary>
        public static string GetLogicalDirection(string text)
        {
            foreach (int cp in CodePoints(text))
            {
                switch (GetCodePointClass(cp))
                {
                    case "R":
                    case "AL":
                        return "rtl";
                    case "L":
                        return "ltr";
                }
            }
            return "ltr";
        }

        // A run containing letters already has a resolved direction. Digits and punctuation alone depend on the
        // surrounding runs, even across font changes.
        public static string GetRunBidiType(string str, string dir, bool distinguishMixed = false)
        {
            string firstType = null, numberType = null, fallbackStrongType = null;
            bool mixed = false;
            string preferredStrongType = dir == "rtl" ? "R" : "L";
            foreach (int cp in CodePoints(str))
            {
                string type = GetCodePointClass(cp);
                if (type == "L" || IsStrongRtlType(type))
                {
                    // At run boundaries AL acts as R: a font change must keep a number and its terminator together.
                    string strongType = type == "L" ? "L" : "R";
                    if (strongType == preferredStrongType)
                    {
                        return strongType;
                    }
                    fallbackStrongType = strongType;
                }
                if (type == "AN" || type == "EN")
                {
                    numberType = numberType ?? type;
                }
                firstType = firstType ?? type;
                mixed = mixed || firstType != type;
            }
            if (fallbackStrongType != null)
            {
                return fallbackStrongType;
            }
            if (mixed)
            {
                return distinguishMixed ? null : (numberType ?? "ON");
            }
            // W4 only joins two numbers across a single separator.
            return str.Length > 1 && (firstType == "ES" || firstType == "CS") ? "ON" : (firstType ?? "ON");
        }

        private static string GetGlyphBidiType(TextRunGlyph glyph)
        {
            string type = GetCodePointClass(CodePointAt(glyph.Unicode, 0));
            return type == "AL" ? "R" : type;
        }

        // Weak or neutral glyphs at the edges can resolve with neighboring runs.
        public static bool HasBidiBoundaryTypes(IList<TextRunGlyph> parts, string type)
        {
            return GetGlyphBidiType(parts[0]) != type || GetGlyphBidiType(parts[parts.Count - 1]) != type;
        }

        private static bool ShouldResolveGroupChildren(LayoutEntry run)
        {
            return run.Group != null && (run.Begin.Id == null || !IsStrongBidiType(run.Type));
        }

        public static BidiContext GetBidiRunContext(IList<LayoutEntry> runs)
        {
            string firstStrong = null, lastStrong = null;
            bool hasRtl = false;
            foreach (LayoutEntry run in runs)
            {
                BidiContext ctx = run.BidiContext;
                if (ctx != null && (run.Group == null || ShouldResolveGroupChildren(run)))
                {
                    firstStrong = firstStrong ?? ctx.FirstStrong;
                    lastStrong = ctx.LastStrong ?? lastStrong;
                    hasRtl = hasRtl || ctx.HasRTL;
                }
                else if (IsStrongBidiType(run.Type))
                {
                    firstStrong = firstStrong ?? run.Type;
                    lastStrong = run.Type;
                    hasRtl = hasRtl || run.Type == "R";
                }
            }
            return new BidiContext { FirstStrong = firstStrong, LastStrong = lastStrong, HasRTL = hasRtl };
        }

        private static int GetLineBaseLevel(BidiContext ctx)
        {
            // When the outermost strong runs agree, they establish the baseline's direction. Mixed ends are ambiguous in
            // visual order; use an LTR base.
            return ctx.FirstStrong != "L" && ctx.LastStrong != "L" ? 1 : 0;
        }

        private sealed class Scope
        {
            public LayoutEntry Entry;
            public Scope Previous;
        }

        /// <summary>
        /// pdf.js reorderBidiRuns: strong runs already have a reading order. Resolve weak glyphs in the context of the
        /// whole line, including through inline marked content.
        /// </summary>
        public static List<LayoutEntry> ReorderBidiRuns(List<LayoutEntry> runs, bool rtlBase = false, bool splitAlone = false)
        {
            BidiContext context = GetBidiRunContext(runs);
            if ((!context.HasRTL || (runs.Count == 1 && !splitAlone)) && !rtlBase)
            {
                foreach (LayoutEntry run in runs)
                {
                    if (run.Group != null)
                    {
                        run.Group = ReorderBidiRuns(run.Group);
                    }
                }
                return runs;
            }
            var charTypes = new List<string>();
            foreach (LayoutEntry run in runs)
            {
                CollectTypes(run, charTypes);
            }
            int startLevel = GetLineBaseLevel(context);
            List<int> levels = ResolveLevels(charTypes, startLevel, true);
            int pos = 0;
            return Order(runs, levels, ref pos);
        }

        private static void CollectTypes(LayoutEntry run, List<string> charTypes)
        {
            if (run.BidiParts != null && run.Types == null)
            {
                run.Types = new List<string>();
                foreach (TextRunGlyph g in run.BidiParts)
                {
                    run.Types.Add(GetGlyphBidiType(g));
                }
            }
            if (run.Types != null)
            {
                charTypes.AddRange(run.Types);
            }
            else if (ShouldResolveGroupChildren(run))
            {
                if (run.SortOnBaseline != null)
                {
                    run.SortOnBaseline();
                }
                foreach (LayoutEntry child in run.Group)
                {
                    CollectTypes(child, charTypes);
                }
            }
            else
            {
                charTypes.Add(run.Type);
            }
        }

        private static List<LayoutEntry> Order(List<LayoutEntry> entries, List<int> levels, ref int pos)
        {
            var ordered = new List<LayoutEntry>();
            var entryLevels = new List<int>();
            Dictionary<LayoutEntry, Scope> parents = null;
            Scope parent = null;
            int p = pos;

            Action<LayoutEntry, int> append = (entry, level) =>
            {
                if (entry.Group == null && !IsStrongBidiType(entry.Type))
                {
                    bool rtl = IsOdd(level);
                    if (rtl && entry.Reverse != null)
                    {
                        entry.Reverse();
                    }
                    entry.Item.Dir = rtl ? "rtl" : "ltr";
                }
                ordered.Add(entry);
                entryLevels.Add(level);
                if (parent != null)
                {
                    if (parents == null)
                    {
                        parents = new Dictionary<LayoutEntry, Scope>();
                    }
                    parents[entry] = parent;
                }
            };

            Action<LayoutEntry> visit = null;
            visit = entry =>
            {
                int start = p;
                if (ShouldResolveGroupChildren(entry))
                {
                    // Anonymous content can be interrupted by another font run in reading order. Restore its markers
                    // around each contiguous part.
                    if (entry.Begin.Id == null)
                    {
                        Scope previous = parent;
                        parent = new Scope { Entry = entry, Previous = previous };
                        foreach (LayoutEntry child in entry.Group)
                        {
                            visit(child);
                        }
                        parent = previous;
                        return;
                    }
                    // Keep a structure-tree target together under its unique MCID.
                    int inner = p;
                    entry.Group = Order(entry.Group, levels, ref inner);
                    p = inner;
                    int lvl = levels[start];
                    for (int i = start + 1; i < p; i++)
                    {
                        lvl = Math.Min(lvl, levels[i]);
                    }
                    append(entry, lvl);
                    return;
                }
                p += entry.Types != null ? entry.Types.Count : 1;
                int level = levels[start];
                if (entry.Types != null && FindUnequal(levels, start + 1, level, p) < p)
                {
                    entry.Split(levels, start, append);
                }
                else
                {
                    append(entry, level);
                }
                if (entry.Group != null)
                {
                    entry.Group = ReorderBidiRuns(entry.Group, IsOdd(level));
                }
            };
            foreach (LayoutEntry entry in entries)
            {
                visit(entry);
            }
            pos = p;
            ReorderByLevel(ordered, entryLevels);
            if (parents == null)
            {
                return ordered;
            }
            var result = new List<LayoutEntry>();
            foreach (LayoutEntry entry in ordered)
            {
                Scope scope;
                parents.TryGetValue(entry, out scope);
                GetGroup(scope, result).Add(entry);
            }
            return result;
        }

        private static List<LayoutEntry> GetGroup(Scope scope, List<LayoutEntry> result)
        {
            if (scope == null)
            {
                return result;
            }
            List<LayoutEntry> container = GetGroup(scope.Previous, result);
            LayoutEntry begin = scope.Entry.Begin, end = scope.Entry.End;
            if (container.Count == 0 || container[container.Count - 1].Begin != begin)
            {
                container.Add(new LayoutEntry { Begin = begin, End = end, Group = new List<LayoutEntry>() });
            }
            return container[container.Count - 1].Group;
        }

        /// <summary>The direction of a space between two runs which aren't reordered together.</summary>
        public static string GetSpaceBidiDir(string before, string after)
        {
            return before != "L" && after != "L" && (before == "R" || after == "R") ? "rtl" : "ltr";
        }
    }
}
