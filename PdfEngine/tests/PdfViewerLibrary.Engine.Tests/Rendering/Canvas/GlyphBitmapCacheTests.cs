// Original tests of the glyph bitmap cache: hits, LRU order, the byte bound and thread safety.
using System;
using System.Threading;
using System.Threading.Tasks;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class GlyphBitmapCacheTests
    {
        private static GlyphKey Key(int glyph) { return new GlyphKey { Face = 7, GlyphId = glyph, Width26 = 512, Height26 = 512 }; }

        private static byte[] Get(GlyphBitmapCache c, int glyph, int size, ref int created)
        {
            int n = created;
            byte[] r = c.GetOrAdd(Key(glyph), () => { n++; return new byte[size]; }, b => b.Length);
            created = n;
            return r;
        }

        [Fact]
        public void ASecondLookupIsAHitAndReturnsTheSameObject()
        {
            var c = new GlyphBitmapCache(1 << 20);
            int created = 0;
            byte[] a = Get(c, 1, 100, ref created);
            byte[] b = Get(c, 1, 100, ref created);
            Assert.Same(a, b);
            Assert.Equal(1, created);
            Assert.Equal(1, c.Hits);
            Assert.Equal(1, c.Misses);
            Assert.Equal(1, c.Count);
            Assert.Equal(164, c.Bytes); // 64 bytes of bookkeeping + 100 of data
        }

        [Fact]
        public void KeysThatDifferInAnyFieldAreDifferentEntries()
        {
            var c = new GlyphBitmapCache(1 << 20);
            GlyphKey k = Key(1);
            GlyphKey[] variants =
            {
                k, new GlyphKey { Face = 8, GlyphId = 1, Width26 = 512, Height26 = 512 },
                new GlyphKey { Face = 7, GlyphId = 2, Width26 = 512, Height26 = 512 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 513, Height26 = 512 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 512, Height26 = 513 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 512, Height26 = 512, Xy = 1 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 512, Height26 = 512, OriginX = 16 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 512, Height26 = 512, OriginY = -16 },
                new GlyphKey { Face = 7, GlyphId = 1, Width26 = 512, Height26 = 512, Mode = 1 },
            };
            foreach (GlyphKey v in variants) c.GetOrAdd(v, () => new byte[10], b => b.Length);
            Assert.Equal(variants.Length, c.Count);
            Assert.Equal(0, c.Hits);
        }

        [Fact]
        public void TheLeastRecentlyUsedEntryIsEvictedFirst()
        {
            var c = new GlyphBitmapCache(3 * (64 + 100));
            int created = 0;
            Get(c, 1, 100, ref created);
            Get(c, 2, 100, ref created);
            Get(c, 3, 100, ref created);
            Get(c, 1, 100, ref created); // 1 is now the most recent, 2 the oldest
            Get(c, 4, 100, ref created); // evicts 2
            Assert.Equal(4, created);
            Assert.Equal(3, c.Count);
            Get(c, 1, 100, ref created);
            Get(c, 3, 100, ref created);
            Get(c, 4, 100, ref created);
            Assert.Equal(4, created); // all still cached
            Get(c, 2, 100, ref created);
            Assert.Equal(5, created); // 2 had been evicted
            Assert.True(c.Bytes <= c.Limit);
        }

        [Fact]
        public void AnEntryLargerThanTheLimitIsReturnedButNotKept()
        {
            var c = new GlyphBitmapCache(100);
            int created = 0;
            Assert.Equal(1000, Get(c, 1, 1000, ref created).Length);
            Assert.Equal(0, c.Count);
            Get(c, 1, 1000, ref created);
            Assert.Equal(2, created);
        }

        [Fact]
        public void LoweringTheLimitTrims()
        {
            var c = new GlyphBitmapCache(1 << 20);
            int created = 0;
            for (int i = 0; i < 10; i++) Get(c, i, 1000, ref created);
            Assert.Equal(10, c.Count);
            c.Limit = 3 * 1064;
            Assert.Equal(3, c.Count);
            Assert.True(c.Bytes <= 3 * 1064);
            c.Clear();
            Assert.Equal(0, c.Count);
            Assert.Equal(0, c.Bytes);
        }

        [Fact]
        public void ThreadsSharingTheCacheStayWithinTheBoundAndSeeConsistentValues()
        {
            var c = new GlyphBitmapCache(50 * (64 + 256));
            int errors = 0;
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, t =>
            {
                var rnd = new Random(t);
                for (int i = 0; i < 4000; i++)
                {
                    int g = rnd.Next(120);
                    byte[] v = c.GetOrAdd(Key(g), () => { var b = new byte[256]; b[0] = (byte)g; return b; }, b => b.Length);
                    if (v[0] != (byte)g) Interlocked.Increment(ref errors);
                }
            });
            Assert.Equal(0, errors);
            Assert.True(c.Bytes <= c.Limit);
            Assert.True(c.Count <= 50);
            Assert.True(c.Hits > 0);
        }
    }
}
