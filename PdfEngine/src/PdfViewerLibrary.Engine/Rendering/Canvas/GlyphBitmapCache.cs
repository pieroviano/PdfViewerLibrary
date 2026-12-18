// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: a bounded, thread safe LRU cache of rendered glyph
// bitmaps and of hinted glyph outlines (the roles of PDFium's CFX_GlyphCache and FreeType's cache subsystem).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>A rendered glyph: an 8 bit coverage mask and the offset of its top left corner from the integer pen position.</summary>
    internal sealed class GlyphBitmap
    {
        /// <summary>Null for a glyph without ink (a space).</summary>
        public DibBitmap Mask;

        /// <summary>Pixels from the pen's pixel column to the mask's left edge.</summary>
        public int Left;

        /// <summary>Pixels from the pen's pixel row up to the mask's top row (FreeType's bitmap_top).</summary>
        public int Top;

        public int Width, Height;
    }

    /// <summary>What identifies a rendered glyph: font, glyph, size, transform, hinting, mode and the subpixel pen position.</summary>
    internal struct GlyphKey : IEquatable<GlyphKey>
    {
        public long Face;
        public int GlyphId;
        public int Width26, Height26;
        public int Xx, Xy, Yx, Yy;
        public int OriginX, OriginY;
        public int Mode;

        public bool Equals(GlyphKey o)
        {
            return Face == o.Face && GlyphId == o.GlyphId && Width26 == o.Width26 && Height26 == o.Height26 && Xx == o.Xx &&
                   Xy == o.Xy && Yx == o.Yx && Yy == o.Yy && OriginX == o.OriginX && OriginY == o.OriginY && Mode == o.Mode;
        }

        public override bool Equals(object obj) { return obj is GlyphKey && Equals((GlyphKey)obj); }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (int)Face * 31 + (int)(Face >> 32);
                h = h * 31 + GlyphId;
                h = h * 31 + Width26;
                h = h * 31 + Height26;
                h = h * 31 + Xx;
                h = h * 31 + Xy;
                h = h * 31 + Yx;
                h = h * 31 + Yy;
                h = h * 31 + OriginX;
                h = h * 31 + OriginY;
                return h * 31 + Mode;
            }
        }
    }

    /// <summary>
    /// A least-recently-used cache bounded by the bytes of its values. Values are created outside the lock, so two threads
    /// may build the same entry once; the first one stored wins.
    /// </summary>
    internal sealed class GlyphBitmapCache
    {
        private sealed class Node
        {
            public GlyphKey Key;
            public object Value;
            public long Bytes;
            public Node Prev, Next;
        }

        private readonly object _sync = new object();
        private readonly Dictionary<GlyphKey, Node> _map = new Dictionary<GlyphKey, Node>();
        private Node _head, _tail; // head = most recently used
        private long _bytes;
        private long _limit;
        private long _hits, _misses;

        public GlyphBitmapCache(long limitBytes)
        {
            _limit = limitBytes;
        }

        public static readonly GlyphBitmapCache Shared = new GlyphBitmapCache(32 * 1024 * 1024);

        public long Limit
        {
            get { lock (_sync) return _limit; }
            set { lock (_sync) { _limit = value; Trim(); } }
        }

        public long Bytes { get { lock (_sync) return _bytes; } }

        public int Count { get { lock (_sync) return _map.Count; } }

        public long Hits { get { lock (_sync) return _hits; } }

        public long Misses { get { lock (_sync) return _misses; } }

        public void Clear()
        {
            lock (_sync)
            {
                _map.Clear();
                _head = _tail = null;
                _bytes = 0;
            }
        }

        /// <summary>Returns the cached value or builds, stores and returns it; <paramref name="bytes"/> sizes a built value.</summary>
        public T GetOrAdd<T>(GlyphKey key, Func<T> create, Func<T, long> bytes) where T : class
        {
            lock (_sync)
            {
                Node n;
                if (_map.TryGetValue(key, out n))
                {
                    _hits++;
                    MoveToFront(n);
                    return (T)n.Value;
                }
                _misses++;
            }
            T value = create();
            long size = 64 + bytes(value);
            lock (_sync)
            {
                Node n;
                if (_map.TryGetValue(key, out n)) return (T)n.Value;
                if (size > _limit) return value; // too big to keep
                n = new Node { Key = key, Value = value, Bytes = size };
                _map[key] = n;
                _bytes += size;
                n.Next = _head;
                if (_head != null) _head.Prev = n;
                _head = n;
                if (_tail == null) _tail = n;
                Trim();
            }
            return value;
        }

        private void MoveToFront(Node n)
        {
            if (n == _head) return;
            n.Prev.Next = n.Next;
            if (n.Next != null) n.Next.Prev = n.Prev; else _tail = n.Prev;
            n.Prev = null;
            n.Next = _head;
            _head.Prev = n;
            _head = n;
        }

        private void Trim()
        {
            while (_bytes > _limit && _tail != null)
            {
                Node n = _tail;
                _tail = n.Prev;
                if (_tail != null) _tail.Next = null; else _head = null;
                _map.Remove(n.Key);
                _bytes -= n.Bytes;
            }
        }
    }
}
