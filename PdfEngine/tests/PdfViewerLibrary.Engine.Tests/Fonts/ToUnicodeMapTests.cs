// Test cases ported from pdf.js test/unit/to_unicode_map_spec.js and src/core/char_code_map.js
// (commit 79cabe36), Apache-2.0, Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class ToUnicodeMapTests
    {
        [Fact]
        public void ForEach_MapsExtensionBCharactersUsingCodePointAt()
        {
            var cmap = new CharCodeMap();
            cmap.Set(0x20, "\uD840\uDC00"); // U+20000
            var map = new ToUnicodeMap(cmap);
            var seen = new List<KeyValuePair<int, int>>();
            map.ForEach((c, u) => seen.Add(new KeyValuePair<int, int>(c, u)));
            Assert.Single(seen);
            Assert.Equal(0x20, seen[0].Key);
            Assert.Equal(0x20000, seen[0].Value);
        }

        [Fact]
        public void ToUnicodeMap_GetHasSizeCharCodeOf()
        {
            var cmap = new CharCodeMap();
            cmap.Set(1, "a");
            cmap.Set(2, "b");
            cmap.Set(0x12345, "a");
            var map = new ToUnicodeMap(cmap);
            Assert.Equal(3, map.Size);
            Assert.True(map.Has(2));
            Assert.False(map.Has(3));
            Assert.Equal("b", map.Get(2));
            Assert.Null(map.Get(3));
            Assert.Equal(1, map.CharCodeOf("a"));
            Assert.Equal(-1, map.CharCodeOf("z"));
            Assert.Throws<ArgumentNullException>(() => new ToUnicodeMap(null));
        }

        [Fact]
        public void ToUnicodeMap_AmendOverridesAndAdds()
        {
            var cmap = new CharCodeMap();
            cmap.Set(1, "a");
            var map = new ToUnicodeMap(cmap);
            var extra = new CharCodeMap();
            extra.Set(1, "x");
            extra.Set(2, "y");
            map.Amend(extra);
            Assert.Equal(2, map.Size);
            Assert.Equal("x", map.Get(1));
            Assert.Equal("y", map.Get(2));
        }

        [Fact]
        public void IdentityToUnicodeMap_Behaviour()
        {
            var map = new IdentityToUnicodeMap(0x20, 0x24);
            Assert.Equal(5, map.Size);
            Assert.True(map.Has(0x20));
            Assert.True(map.Has(0x24));
            Assert.False(map.Has(0x1f));
            Assert.False(map.Has(0x25));
            Assert.Equal("A", new IdentityToUnicodeMap(0, 0xffff).Get(0x41));
            Assert.Equal(" ", map.Get(0x20));
            Assert.Null(map.Get(0x25));
            Assert.Equal(0x22, map.CharCodeOf(0x22));
            Assert.Equal(0x22, map.CharCodeOf(34.0));
            Assert.Equal(-1, map.CharCodeOf(34.5));
            Assert.Equal(-1, map.CharCodeOf(0x30));
            Assert.Equal(-1, map.CharCodeOf("\""));
            var seen = new List<int>();
            map.ForEach((c, u) => { Assert.Equal(c, u); seen.Add(c); });
            Assert.Equal(new[] { 0x20, 0x21, 0x22, 0x23, 0x24 }, seen);
            Assert.Throws<InvalidOperationException>(() => map.Amend(new CharCodeMap()));
        }

        [Fact]
        public void CharCodeMap_InsertionOrderDenseAndSparse()
        {
            var m = new CharCodeMap();
            m.Set(70000, "s");
            m.Set(5, "d");
            m.Set(-1, "neg");
            m.Set(5, "d2"); // overwrite keeps position and size
            Assert.Equal(3, m.Size);
            var order = new List<int>();
            m.ForEach((c, v) => order.Add(c));
            Assert.Equal(new[] { 70000, 5, -1 }, order);
            Assert.Equal("d2", m.Get(5));
            Assert.Equal("neg", m.Get(-1));
            Assert.Null(m.Get(6));
            Assert.Null(m.Get(0xffff));
            Assert.Throws<ArgumentNullException>(() => m.Set(1, null));
        }

        [Fact]
        public void CharCodeMap_CharCodeOf_FirstInsertedWinsAlsoAfterReverseMapIsBuilt()
        {
            var m = new CharCodeMap();
            for (int i = 0; i < 10; i++) m.Set(i, "v" + (i % 5)); // v0 at 0 and 5
            for (int n = 0; n < 200; n++) Assert.Equal(0, m.CharCodeOf("v0")); // crosses the reverse-map threshold
            Assert.Equal(4, m.CharCodeOf("v4"));
            Assert.Equal(-1, m.CharCodeOf("nope"));
            m.Set(100, "fresh"); // invalidates the reverse map
            Assert.Equal(100, m.CharCodeOf("fresh"));
        }

        [Fact]
        public void CharCodeMap_Clone_IsIndependent()
        {
            var m = new CharCodeMap();
            m.Set(1, "a");
            m.Set(100000, "b");
            var c = m.Clone();
            c.Set(1, "z");
            c.Set(2, "y");
            Assert.Equal("a", m.Get(1));
            Assert.Equal(2, m.Size);
            Assert.Equal("z", c.Get(1));
            Assert.Equal("b", c.Get(100000));
            Assert.Equal(3, c.Size);
        }
    }
}
