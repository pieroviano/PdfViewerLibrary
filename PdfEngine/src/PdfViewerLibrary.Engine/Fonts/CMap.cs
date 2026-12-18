// Ported from pdf.js src/core/cmap.js (project pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>
    /// CMap, not to be confused with TrueType's cmap. Entries are either cids (boxed <c>int</c>) or
    /// bf chars (<c>string</c>, one byte per char).
    /// </summary>
    public class CMap
    {
        // Heuristic to avoid hanging on CMap data with ridiculously large ranges, such as 0xFFFFFFFF.
        // The entry limit applies across all ranges, including overlapping ones.
        // pdf.js MAX_MAP_RANGE (2^24 - 1 by default, see PdfLimits.MaxCMapEntries).
        private static long MaxMapRange { get { return PdfLimits.MaxCMapEntries; } }

        private readonly CharCodeMap _map = new CharCodeMap();
        private long _mappedEntries;

        public CMap(bool builtInCMap = false)
        {
            // [[1BytePairs], [2BytePairs], [3BytePairs], [4BytePairs]] with pairs [low1, high1, low2, high2, ...].
            CodespaceRanges = new List<uint>[] { new List<uint>(), new List<uint>(), new List<uint>(), new List<uint>() };
            NumCodespaceRanges = 0;
            Name = "";
            Vertical = false;
            UseCMap = null;
            BuiltInCMap = builtInCMap;
        }

        public List<uint>[] CodespaceRanges { get; private set; }
        public int NumCodespaceRanges { get; set; }
        public string Name { get; set; }
        public bool Vertical { get; set; }
        public CMap UseCMap { get; set; }
        public bool BuiltInCMap { get; private set; }

        public void AddCodespaceRange(int n, uint low, uint high)
        {
            if (n < 1 || n > CodespaceRanges.Length)
            {
                throw new FormatError("Invalid codespace range length.");
            }
            CodespaceRanges[n - 1].Add(low);
            CodespaceRanges[n - 1].Add(high);
            NumCodespaceRanges++;
        }

        private void ConsumeBudget(long count, string name)
        {
            if (count <= 0) return;
            if (_mappedEntries + count > MaxMapRange)
            {
                throw new PdfException(name + " - ignoring data above MAX_MAP_RANGE.");
            }
            _mappedEntries += count;
        }

        public virtual void MapCidRange(uint low, uint high, int dstLow)
        {
            ConsumeBudget((long)high - low + 1, "mapCidRange");
            long l = low;
            while (l <= high)
            {
                _map.Set((uint)l++, dstLow++);
            }
        }

        public virtual void MapBfRange(uint low, uint high, string dstLow)
        {
            ConsumeBudget((long)high - low + 1, "mapBfRange");
            int lastByte = dstLow.Length - 1;
            long l = low;
            while (l <= high)
            {
                _map.Set((uint)l++, dstLow);
                // Only the last byte has to be incremented (in the normal case).
                if (lastByte < 0)
                {
                    dstLow = "\0"; // JS: NaN char code
                    continue;
                }
                int nextCharCode = dstLow[lastByte] + 1;
                if (nextCharCode > 0xff)
                {
                    string prefix = dstLow.Substring(0, Math.Max(lastByte - 1, 0));
                    char carry = lastByte >= 1 ? (char)(dstLow[lastByte - 1] + 1) : '\0';
                    dstLow = prefix + carry + "\0";
                    continue;
                }
                dstLow = dstLow.Substring(0, lastByte) + (char)nextCharCode;
            }
        }

        public virtual void MapBfRangeToArray(uint low, uint high, List<object> array)
        {
            int ii = array.Count;
            ConsumeBudget(Math.Min((long)high - low + 1, ii), "mapBfRangeToArray");
            int i = 0;
            long l = low;
            while (l <= high && i < ii)
            {
                _map.Set((uint)l++, array[i++]);
            }
        }

        /// <summary>Used for both bf and cid chars; <paramref name="dst"/> is an <c>int</c> or a <c>string</c>.</summary>
        public virtual void MapOne(uint src, object dst)
        {
            _map.Set(src, dst);
        }

        /// <summary>The mapped value, or null when absent.</summary>
        public virtual object Lookup(uint code) { return _map.Get(code); }

        public virtual bool Contains(uint code) { return _map.Has(code); }

        public virtual void ForEach(Action<uint, object> callback) { _map.ForEach(callback); }

        /// <summary>First code mapping to <paramref name="value"/>, or -1.</summary>
        public virtual long CharCodeOf(object value) { return _map.CharCodeOf(value); }

        public virtual CharCodeMap GetMap() { return _map.Clone(); }

        /// <summary>9.7.6.2 CMap Mapping. Characters past the end of <paramref name="str"/> read as 0; chars above 255 are not masked, as in pdf.js (the form appearances pass unicode text).</summary>
        public void ReadCharCode(string str, int offset, out uint charcode, out int length)
        {
            uint c = 0;
            List<uint>[] codespaceRanges = CodespaceRanges;
            // The code length is at most 4.
            for (int n = 0, nn = codespaceRanges.Length; n < nn; n++)
            {
                int idx = offset + n;
                c = (c << 8) | (idx >= 0 && idx < str.Length ? (uint)str[idx] : 0u);
                // Check each codespace range to see if it falls within.
                List<uint> codespaceRange = codespaceRanges[n];
                for (int k = 0, kk = codespaceRange.Count; k < kk;)
                {
                    uint low = codespaceRange[k++];
                    uint high = codespaceRange[k++];
                    if (c >= low && c <= high)
                    {
                        charcode = c;
                        length = n + 1;
                        return;
                    }
                }
            }
            charcode = 0;
            length = 1;
        }

        public int GetCharCodeLength(uint charCode)
        {
            List<uint>[] codespaceRanges = CodespaceRanges;
            for (int n = 0, nn = codespaceRanges.Length; n < nn; n++)
            {
                List<uint> codespaceRange = codespaceRanges[n];
                for (int k = 0, kk = codespaceRange.Count; k < kk;)
                {
                    uint low = codespaceRange[k++];
                    uint high = codespaceRange[k++];
                    if (charCode >= low && charCode <= high) return n + 1;
                }
            }
            return 1;
        }

        public virtual int Size { get { return _map.Size; } }

        public virtual bool IsIdentityCMap
        {
            get
            {
                if (!(Name == "Identity-H" || Name == "Identity-V")) return false;
                if (_map.Size != 0x10000) return false;
                for (uint i = 0; i < 0x10000; i++)
                {
                    object v = _map.Get(i);
                    if (!(v is int) || (int)v != i) return false;
                }
                return true;
            }
        }
    }

    /// <summary>A CMap whose map implicitly has 65536 entries, each equal to its index.</summary>
    public sealed class IdentityCMap : CMap
    {
        public IdentityCMap(bool vertical, int n)
        {
            Vertical = vertical;
            AddCodespaceRange(n, 0, 0xffff);
        }

        public override void MapCidRange(uint low, uint high, int dstLow) { throw Unreachable("mapCidRange"); }
        public override void MapBfRange(uint low, uint high, string dstLow) { throw Unreachable("mapBfRange"); }
        public override void MapBfRangeToArray(uint low, uint high, List<object> array) { throw Unreachable("mapBfRangeToArray"); }
        public override void MapOne(uint src, object dst) { throw Unreachable("mapCidOne"); }

        public override object Lookup(uint code) { return code <= 0xffff ? (object)(int)code : null; }
        public override bool Contains(uint code) { return code <= 0xffff; }

        public override void ForEach(Action<uint, object> callback)
        {
            for (int i = 0; i <= 0xffff; i++) callback((uint)i, i);
        }

        public override long CharCodeOf(object value)
        {
            if (value is int)
            {
                int v = (int)value;
                return v >= 0 && v <= 0xffff ? v : -1;
            }
            return -1;
        }

        public override CharCodeMap GetMap() { throw Unreachable("getMap"); }
        public override int Size { get { return 0x10000; } }

        public override bool IsIdentityCMap
        {
            get { throw new InvalidOperationException("should not access .isIdentityCMap"); }
        }

        private static Exception Unreachable(string what)
        {
            return new InvalidOperationException("should not call " + what);
        }
    }
}
